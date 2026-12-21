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
S_CUT = float(os.environ.get("S_CUT", "0.002"))
_cmB = Vector((_cm[0], -_cm[2], _cm[1])); _chB = Vector((CH[0], -CH[2], CH[1])).normalized()
_ptB = _cmB + _chB * S_CUT
NOCUT = os.environ.get('NOCUT') == '1'
S_TAPER = [-0.016, -0.006, 0.0, 0.01]; R_TAPER = [0.09, 0.05, 0.028, 0.028]
if not NOCUT:
    for o in teile:
        if o.name not in ('w_hilt', 'w_Ruecken'):
            continue
        for v in o.data.vertices:
            d = Vector(v.co) - _cmB; s = d.dot(_chB); lat = d - _chB * s; r = lat.length
            if s > S_TAPER[0] and r > 1e-9:
                k = min(1.0, float(np.interp(s, S_TAPER, R_TAPER)) / r)
                v.co = _cmB + _chB * s + lat * k
        o.data.update()
for o in teile:
    if NOCUT or o.name not in ('w_hilt', 'w_Ruecken'):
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

# ---------------------------------------------------------------- Runde 19: Ansichten Ich-Sicht, Seite, oben (gleiche Kamera fuer vorher und nachher)
import json
MODUS = os.environ.get('MODUS', 'neu')
BILD = Path(os.environ['BILD']); BILD.mkdir(exist_ok=True, parents=True)
Sr = Sl[0]
def welt(o):
    return np.array([tuple(o.matrix_world @ v.co) for v in o.data.vertices])
def kam(Pb):
    Q = np.stack([Pb[:, 0], Pb[:, 2], -Pb[:, 1]], 1)       # zurueck in Dateiraum
    return Q @ Sr[:3, :3] + Sr[3, :3]
rend = []
for o in (waffe, cu, fo):
    W = kam(welt(o))
    me = o.data.copy(); me.name = 'r_' + o.name
    me.vertices.foreach_set('co', W[:, [0, 2, 1]].astype('f').ravel()); me.update()
    ob = bpy.data.objects.new('r_' + o.name, me); sc.collection.objects.link(ob); rend.append(ob)
    o.hide_render = True
for o in list(bpy.data.objects):
    if not o.name.startswith('r_') and o.type == 'MESH':
        o.hide_render = True
M = (np.array(_cm) @ Sr[:3, :3] + Sr[3, :3])
Mb = np.array([M[0], M[2], M[1]])
eye.rotation_mode = 'XYZ'
def richte(pos, ziel):
    d = Vector(ziel - pos).normalized()
    eye.location = Vector(pos); eye.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
cam.angle_y = math.radians(28)
ANS = {'ich': (np.array([0, 0, 0.0]), None), 'seite': (Mb + np.array([0.30, 0, 0]), None), 'oben': (Mb + np.array([0, 0, 0.30]), None)}
for name, (pos, _) in ANS.items():
    richte(pos, Mb)
    render(BILD / f'{MODUS}_{name}.png', 640, 480)
# Kreis um die gedehnte Stelle (nur Modus alt)
if MODUS == 'alt':
    mv = np.linalg.norm(Pc0 - Pc0_r10, axis=1) > 0.004
    Z = kam(np.stack([Pc0[mv][:, 0], -Pc0[mv][:, 2], Pc0[mv][:, 1]], 1) * 0 + 0) if False else None
    zs = {}
    for name, (pos, _) in ANS.items():
        richte(pos, Mb)
        bpy.context.view_layer.update()
        from bpy_extras.object_utils import world_to_camera_view
        P = Pc0[mv] @ Sr[:3, :3] + Sr[3, :3]
        pts = [world_to_camera_view(sc, eye, Vector((p[0], p[2], p[1]))) for p in P]
        xs = np.array([q.x for q in pts]) * 640; ys = (1 - np.array([q.y for q in pts])) * 480
        zs[name] = [float(xs.mean()), float(ys.mean()), float(max(xs.max() - xs.min(), ys.max() - ys.min()) / 2 + 12), int(mv.sum())]
    json.dump(zs, open(BILD / 'kreis.json', 'w'))
else:
    zs = json.load(open(BILD / 'kreis.json'))
    for name, (cx, cy, rr, n) in zs.items():
        A = bpy.data.images.load(str(BILD / f'alt_{name}.png')); Bn = bpy.data.images.load(str(BILD / f'neu_{name}.png'))
        a = np.array(A.pixels[:], dtype='f').reshape(480, 640, 4)[::-1, :, :3] * 255; b = np.array(Bn.pixels[:], dtype='f').reshape(480, 640, 4)[::-1, :, :3] * 255
        yy, xx = np.mgrid[0:480, 0:640]; m = (xx - cx) ** 2 + (yy - cy) ** 2 < rr ** 2
        print('MESS Bilddifferenz im Kreis', name, 'mittlere Abweichung (0-255) %.2f' % float(np.abs(a - b)[m].mean()), 'Anteil abweichender Pixel (>12) %.1f%%' % (100 * float((np.abs(a - b).max(2)[m] > 12).mean())))
print('FERTIG19')
