"""Prueft die Anbauteile: zerlegt das Modell in zusammenhaengende Teile (Netz-Inseln) und meldet je Teil den kleinsten
Abstand seiner Ecken zu den uebrigen Teilen und ob es sie durchdringt (also fest sitzt).
Aufruf: blender --background --python anbauteile.py -- <modell.glb>
"""
import sys
import bmesh
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
bm = bmesh.new()
for o in bpy.data.objects:
    if o.type == "MESH":
        m = o.data.copy()
        m.transform(o.matrix_world)
        bm.from_mesh(m)
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0005)
bm.verts.ensure_lookup_table()
seen, islands = set(), []
for v in bm.verts:
    if v.index in seen:
        continue
    stack, isl = [v], []
    seen.add(v.index)
    while stack:
        a = stack.pop()
        isl.append(a)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b.index not in seen:
                seen.add(b.index)
                stack.append(b)
    islands.append(isl)
print("TEILE", len(islands))
for n, isl in enumerate(islands):
    ids = {v.index for v in isl}
    bm2 = bmesh.new()
    mp = {}
    for f in bm.faces:
        if f.verts[0].index not in ids:
            vs = [bm2.verts.new(v.co) for v in f.verts]
            bm2.faces.new(vs)
    bvh = BVHTree.FromBMesh(bm2)
    dmin, inside = 9.0, 0
    for v in isl:
        hit = bvh.find_nearest(v.co)
        if hit[0] is not None:
            dmin = min(dmin, hit[3])
        # innen? Strahlen nach +x zaehlen die Durchstoesse
        cnt, o, d = 0, v.co.copy(), Vector((1, 0.0001, 0.0002))
        for _ in range(12):
            r = bvh.ray_cast(o, d)
            if r[0] is None:
                break
            cnt += 1
            o = r[0] + d * 1e-4
        if cnt % 2 == 1:
            inside += 1
    lo = Vector((min(v.co.x for v in isl), min(v.co.y for v in isl), min(v.co.z for v in isl)))
    hi = Vector((max(v.co.x for v in isl), max(v.co.y for v in isl), max(v.co.z for v in isl)))
    flag = "SCHWEBT?" if (inside == 0 and dmin > 0.004) else "ok"
    if len(isl) < 12:
        continue
    print("TEIL", n, "Ecken", len(isl), "Abstand_min %.4f" % dmin, "innen", inside, flag,
          "x %.2f..%.2f y(up) %.2f..%.2f" % (lo.x, hi.x, lo.z, hi.z))
    bm2.free()
