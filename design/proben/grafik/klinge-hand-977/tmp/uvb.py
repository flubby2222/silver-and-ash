import bpy,sys,numpy as np
for f in ("blade","blade_hand"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath="D:/Game/.claude/worktrees/grafik-977/assets/models/%s.glb"%f)
    for o in bpy.data.objects:
        if o.type!="MESH": continue
        uv=np.array([l.uv[:] for l in o.data.uv_layers[0].data])
        im=[n.image for m in o.data.materials for n in m.node_tree.nodes if n.type=="TEX_IMAGE"]
        print("P",f,o.name,len(o.data.polygons),np.round(uv.min(0)*128,1),np.round(uv.max(0)*128,1),[i.name for i in im],[i.size[:] for i in im])
