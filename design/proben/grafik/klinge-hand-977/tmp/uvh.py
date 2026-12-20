import bpy, numpy as np
bpy.ops.import_scene.gltf(filepath=r"D:/Game/.claude/worktrees/grafik-977/design/proben/grafik/klinge-hand-977/modelle/klinge_hand_H2.glb")
ob = bpy.data.objects["arm_cuff"]
uv = np.array([l.uv[:] for l in ob.data.uv_layers[0].data])
m = (uv[:,1]>0.2)&(uv[:,1]<0.3)
print("P layers", [l.name for l in ob.data.uv_layers], "n", len(uv), "rampzeilen", m.sum())
print("P u", np.unique(np.round(uv[m][:,0]*128,1)))
print("P v", np.unique(np.round(uv[m][:,1]*128,1)))
print("P polys", len(ob.data.polygons))
