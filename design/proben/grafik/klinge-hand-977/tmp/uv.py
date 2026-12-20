import bpy,numpy as np
bpy.ops.wm.read_factory_settings(use_empty=True)
for f in ("blade","blade_hand"):
    bpy.ops.import_scene.gltf(filepath="D:/Game/.claude/worktrees/grafik-977/assets/models/%s.glb"%f)
m=np.zeros((128,128),int)
for o in bpy.data.objects:
    if o.type!="MESH":continue
    uv=o.data.uv_layers[0].data
    for p in o.data.polygons:
        u=np.array([uv[l].uv for l in p.loop_indices])
        x0,x1=int(np.floor(u[:,0].min()*128)),int(np.ceil(u[:,0].max()*128));y0,y1=int(np.floor(u[:,1].min()*128)),int(np.ceil(u[:,1].max()*128))
        m[max(y0,0):y1,max(x0,0):x1]+=1
# free rows (y from bottom) per x block
for y in range(0,128,8):
    print("UV y%3d"%y," ".join("#" if m[y:y+8,x:x+8].any() else "." for x in range(0,128,8)))
