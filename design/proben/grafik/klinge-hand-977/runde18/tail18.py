# ---------------------------------------------------------------- Runde 14: Ausgabe fuer das Spiel (Probe-Zweig, nicht fuer main)
# Spiel-Dateiraum: die Manschette (Pc0, Pa0) ist schon im Manschetten-Dateiraum; Waffe, Klinge und Hand liegen im Hand-Dateiraum (F)
# und kommen mit inv(Fm) in den Manschetten-Dateiraum. Beide haengen im Spiel an derselben Pose Sl[0] = G = Blade(0) * T(GripShift).
G_SPIEL = Sl[0]
FmI = np.linalg.inv(Fm)
HAND0 = (Pc0[IDX_MUND] @ Sl[0][:3, :3] + Sl[0][3, :3]).mean(0)
print('MESS HAND0 (Kameraraum)', np.round(HAND0, 5), 'SCH', np.round(SCH, 3))
print('MESS G', np.round(G_SPIEL, 5).tolist())


def kopie(o, P, name, pivot=None):
    me = o.data.copy()
    me.name = name
    Q = P - (pivot if pivot is not None else 0.0)
    b = np.stack([Q[:, 0], -Q[:, 2], Q[:, 1]], 1)
    me.vertices.foreach_set('co', b.astype('f').ravel())
    me.update()
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    ob.rotation_mode = 'XYZ'
    if pivot is not None:
        ob.location = (pivot[0], -pivot[2], pivot[1])
    me.materials.clear()
    me.materials.append(mat)
    return ob


def exportiere(objs, pfad):
    for o in bpy.data.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(filepath=str(pfad), export_format='GLB', use_selection=True, export_apply=False,
                              export_yup=True, export_materials='EXPORT', export_image_format='AUTO', export_cameras=False, export_lights=False)



# Atlas fuer die Waffendatei: oben (Klinge, Griff) der Atlas von blade_whole, unten (Zeilen ab y=84) der Astra-Atlas mit den Handfarben.
_orig = next(n for n in sword.active_material.node_tree.nodes if n.type == 'TEX_IMAGE').image
_a = np.array(_orig.pixels[:], dtype='f').reshape(128, 128, 4)
_b = np.array(atlas.pixels[:], dtype='f').reshape(128, 128, 4)
_m = _a.copy()
_m[:44] = _b[:44]
_nb = bpy.data.images.new('leder', 128, 128, alpha=True)
_nb.pixels.foreach_set(_m.ravel())
_nb.pack()
for _n in mat.node_tree.nodes:
    if _n.type == 'TEX_IMAGE':
        _n.image = _nb
        _n.interpolation = 'Closest'
for _o in (sword, hilt):
    _v = np.array([l.uv[1] for l in _o.data.uv_layers.active.data])
    print('MESS UV-v Waffe', _o.name, round(float(_v.min()) * 128, 1), round(float(_v.max()) * 128, 1))
AUS = Path(os.environ.get('AUS', str(OUT / 'modelle')))
AUS.mkdir(exist_ok=True)
for o in list(bpy.data.objects):
    if o.name in ('sword', 'arm_cuff', 'arm_forearm'):
        o.name = 'alt_' + o.name
        o.data.name = 'alt_' + o.data.name
teile = [kopie(o, P @ FmI[:3, :3] + FmI[3, :3], 'w_' + o.name) for o, P in F.items()]
# ---------------------------------------------------------------- Runde 18: Handschuh an der Manschetten-Oeffnung abschneiden
import bmesh
from mathutils import Vector
S_CUT = float(os.environ.get("S_CUT", "0.010"))
_cmB = Vector((_cm[0], -_cm[2], _cm[1])); _chB = Vector((CH[0], -CH[2], CH[1])).normalized()
_ptB = _cmB + _chB * S_CUT
for o in teile:
    if o.name not in ('w_hilt', 'w_Ruecken'):
        continue
    bm = bmesh.new(); bm.from_mesh(o.data)
    n0 = len(bm.verts)
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=_ptB, plane_no=_chB, clear_outer=True, clear_inner=False)
    bm.to_mesh(o.data); bm.free(); o.data.update()
    print('MESS Schnitt', o.name, 'Ecken', n0, '->', len(o.data.vertices))
# Pruefung: kein Handschuh-Eckpunkt zwischen Muendung und Schnitt liegt ausserhalb der Manschettenhuelle (Strahl von der Achse nach aussen trifft die Manschette hinter dem Punkt)
from mathutils.bvhtree import BVHTree
bvh = BVHTree.FromObject(cu_chk := kopie(cuff, Pc0, 'chk_cuff'), bpy.context.evaluated_depsgraph_get())
bad = 0; tot = 0; maxr = 0
for o in teile:
    for v in o.data.vertices:
        d = Vector(v.co) - _cmB; s = d.dot(_chB)
        if s < 0.0 or s > S_CUT + 1e-6: continue
        lat = d - _chB * s; r = lat.length
        tot += 1; maxr = max(maxr, r)
        if r < 1e-5: continue
        hit = bvh.ray_cast(Vector(v.co) + lat.normalized() * 1e-4, lat.normalized())
        if hit[0] is None: bad += 1
print('MESS Pruefung Handschuh-Ecken im Manschettenbereich', tot, 'ausserhalb der Huelle', bad, 'groesster Radius', round(maxr, 3))
bpy.data.objects.remove(cu_chk)
for o in bpy.data.objects:
    o.select_set(False)
for o in teile:
    o.select_set(True)
bpy.context.view_layer.objects.active = teile[0]
bpy.ops.object.join()
waffe = bpy.context.view_layer.objects.active
waffe.name = 'sword'
waffe.data.name = 'sword'
print('MESS Waffe: Ecken', len(waffe.data.vertices), 'Dreiecke', sum(len(p.vertices) - 2 for p in waffe.data.polygons))
exportiere([waffe], AUS / 'blade_fist.glb')
cu = kopie(cuff, Pc0, 'arm_cuff')
fo = kopie(arm, Pa0, 'arm_forearm', pivot=PIV0)
cuff_mat = cuff.active_material
for o in (cu, fo):
    o.data.materials.clear()
    o.data.materials.append(cuff_mat)
print('MESS Manschette Dreiecke', sum(len(p.vertices) - 2 for p in cu.data.polygons), 'Unterarm', sum(len(p.vertices) - 2 for p in fo.data.polygons), 'PIV0', np.round(PIV0, 5))
exportiere([cu, fo], AUS / 'blade_fist_hand.glb')
print('FERTIG')
