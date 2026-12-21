import os, sys
HERE0 = os.path.dirname(os.path.abspath(__file__))
_s = open(os.path.join(HERE0, "griff_runde3.py"), encoding="utf-8").read()
exec(compile(_s[:_s.rindex("main3()")], "griff_runde3.py", "exec"), globals())
bpy.ops.wm.read_factory_settings(use_empty=True)
coll = bpy.data.collections.new("P"); bpy.context.scene.collection.children.link(coll)
tex = NS["paint_atlas"](NS["RECTS"], NS["PAINTERS"], NS["TEX"], colors=32, seed=5)
image = NS["save_image"]("pistol", tex, os.path.join(OUT, "D3", "pistol.png"))
mat = NS["export_material"]("pistol", image)
parts = {"stock": build_stock_v("D3"), "barrel": NS["build_barrel"](), "fittings": build_fittings_v("D3"), "cock": NS["build_cock"]()}
objs = {k: v.build(coll, mat, smooth=False) for k, v in parts.items()}
import numpy as np
for k, o in objs.items():
    V_ = np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices])  # game axes (x,y up,z fwd)
    print("DUMP", k, "n", len(V_), "lo", V_.min(0).round(4), "hi", V_.max(0).round(4))
# guard: fittings verts with y < -0.01 and z > 0.0
F = np.array([[v.co.x, v.co.z, -v.co.y] for v in objs["fittings"].data.vertices])
g = F[(F[:,1] < -0.012) & (F[:,2] > 0.0)]
print("DUMP guard-ish", len(g), g.min(0).round(4), g.max(0).round(4))
for z in np.arange(0.0, 0.1, 0.01):
    s = F[(abs(F[:,2]-z) < 0.005) & (F[:,1] < -0.005)]
    if len(s): print("DUMP guard z", round(z,3), "y", s[:,1].min().round(4), s[:,1].max().round(4), "x", s[:,0].min().round(4), s[:,0].max().round(4))
S = np.array([[v.co.x, v.co.z, -v.co.y] for v in objs["stock"].data.vertices])
for y in np.arange(0.0, -0.075, -0.01):
    s = S[abs(S[:,1]-y) < 0.004]
    if len(s): print("DUMP stock y", round(y,3), "z", s[:,2].min().round(4), s[:,2].max().round(4), "x", s[:,0].min().round(4), s[:,0].max().round(4))
C = np.array([[v.co.x, v.co.z, -v.co.y] for v in objs["cock"].data.vertices])
print("DUMP cock lo", C.min(0).round(4), "hi", C.max(0).round(4))
from mathutils.bvhtree import BVHTree
def bvh(o):
    me=o.data; me.calc_loop_triangles()
    return BVHTree.FromPolygons([tuple(o.matrix_world@v.co) for v in me.vertices],[tuple(t.vertices) for t in me.loop_triangles])
bt={k:bvh(objs[k]) for k in ("fittings","stock","barrel")}
c=objs["cock"]
ds={k:min((bt[k].find_nearest(c.matrix_world@v.co)[3]) for v in c.data.vertices) for k in bt}
print("DUMP cock loc", tuple(c.location), "min dist to", {k:round(d,5) for k,d in ds.items()})
import numpy as _np
fo=objs["fittings"]; fv=_np.array([[v.co.x,v.co.z,-v.co.y] for v in fo.data.vertices])
cv=_np.array([[(c.matrix_world@v.co).x,(c.matrix_world@v.co).z,-(c.matrix_world@v.co).y] for v in c.data.vertices])
print("DUMP cock world lo",cv.min(0).round(4),"hi",cv.max(0).round(4))
d=_np.linalg.norm(cv[:,None]-fv[None],axis=2); i,j=_np.unravel_index(d.argmin(),d.shape)
print("DUMP nearest verts cock",cv[i].round(4),"fit",fv[j].round(4),"d",d.min().round(4))
sv=_np.array([[v.co.x,v.co.z,-v.co.y] for v in objs["stock"].data.vertices])
for z in (0.01,0.02,0.03):
    s=sv[abs(sv[:,2]-z)<0.003]; print("DUMP stock z",z,"y max",s[:,1].max().round(4),"x",s[:,0].min().round(4),s[:,0].max().round(4))
    s=fv[abs(fv[:,2]-z)<0.003]; print("DUMP fit z",z,"y max",s[:,1].max().round(4),"x",s[:,0].min().round(4),s[:,0].max().round(4))
