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
SHIFT_D = float(os.environ.get('SHIFT_D', '0'))
for v in waffe.data.vertices:
    v.co = Vector(v.co) + _chB * SHIFT_D
waffe.data.update()
exportiere([waffe], AUS / 'blade_fist.glb')
# ---------------------------------------------------------------- Runde 20: Unterarm-Trichter glaetten
# Zwischen Ring A (im Aermel, s 0.10-0.19) und Ring B (s 0.66-0.70) lag nur ein gerader Kegel mit 12 Facetten:
# er weitete sich sofort hinter der Manschette auf (r 0.07 -> 0.13-0.20) und stand als dunkle, kantige Beule aus dem Aermel.
# Jetzt: Laengskanten A->B in NSEG Stuecke teilen, den Querversatz mit t^RAMP einblenden (der Aermel laeuft zuerst als Schlauch weiter).
# Runde 20 (Teil 1): die ersten beiden Unterarm-Ringe (0-24 samt Kappenmitte 76, 25-37) lagen um ~30 Grad gekippt und neben der Manschettenachse:
# der Schlauch verliess den Aermel sofort schraeg zur Kamera hin und stand als dunkle Kuppel aus der Manschetten-Oeffnung.
# Jetzt sitzen beide Ringe senkrecht auf der Manschettenachse, zentriert auf der Mitte des hinteren Manschettenrings; der Schlauch laeuft erst gerade weiter.
_bk = [i for i in range(len(Pc0)) if 0.15 < (Pc0[i] - _cm) @ CH < 0.2 and i != 76]
_cbk = Pc0[_bk].mean(0); _scb = float((_cbk - _cm) @ CH)
Pa0 = Pa0.copy()
if os.environ.get('NOFIX') != '1':
    for grp in (list(range(0, 25)), list(range(25, 38))):
        Pg = Pa0[grp]; cg = Pg.mean(0); sg = float(((Pg - _cm) @ CH).mean())
        lat = (Pg - cg) - np.outer((Pg - cg) @ CH, CH)
        Pa0[grp] = _cbk + CH * (sg - _scb) + lat * float(os.environ.get("ARMK", "0.5"))
    Pa0[76] = _cbk + CH * (float(((Pa0[0:25] - _cm) @ CH).mean()) - _scb)
RAMP = float(os.environ.get('RAMP', '3.0')); NSEG = int(os.environ.get('NSEG', '6'))
bm = bmesh.new(); bm.from_mesh(arm.data)
for v, p in zip(bm.verts, Pa0): v.co = Vector((p[0], -p[2], p[1]))
bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
sB = [float((np.array([v.co.x, v.co.z, -v.co.y]) - _cm) @ CH) for v in bm.verts]
lang = [e for e in bm.edges if min(sB[e.verts[0].index], sB[e.verts[1].index]) < 0.22 and max(sB[e.verts[0].index], sB[e.verts[1].index]) > 0.55]
paare = []
for e in lang:
    a, b = sorted(e.verts, key=lambda v: sB[v.index]); paare.append((a.co.copy(), b.co.copy()))
n_alt = len(bm.verts)
print('MESS R20 Laengskanten A->B', len(lang))
bmesh.ops.subdivide_edges(bm, edges=lang, cuts=NSEG - 1, use_grid_fill=False)
bm.verts.ensure_lookup_table()
fix = 0
for v in bm.verts:
    if v.index < n_alt: continue
    for (a, b) in paare:
        d = b - a; t = (v.co - a).dot(d) / d.length_squared
        if 0 < t < 1 and ((a + d * t) - v.co).length < 1e-6:
            ds = d.dot(_chB)
            v.co = a + _chB * ds * t + (d - _chB * ds) * (t ** RAMP); fix += 1
            break
print('MESS R20 neue Ecken', fix, 'von', len(bm.verts) - n_alt)
bm.to_mesh(arm.data); bm.free(); arm.data.update()
Pa0 = np.array([[v.co.x, v.co.z, -v.co.y] for v in arm.data.vertices])
print('MESS R20 Unterarm Ecken', len(Pa0), 'Dreiecke', sum(len(p.vertices) - 2 for p in arm.data.polygons))
cu = kopie(cuff, Pc0, 'arm_cuff')
fo = kopie(arm, Pa0, 'arm_forearm', pivot=PIV0)
cuff_mat = cuff.active_material
if os.environ.get('CAPDEL') == '1':
    _bm = bmesh.new(); _bm.from_mesh(cu.data); _bm.verts.ensure_lookup_table()
    bmesh.ops.delete(_bm, geom=[f for f in _bm.faces if any(v.index == 76 for v in f.verts)], context='FACES_ONLY')
    _bm.to_mesh(cu.data); _bm.free()
for v in cu.data.vertices:
    v.co = Vector(v.co) + _chB * SHIFT_D
cu.data.update()
fo.location = Vector(fo.location) + _chB * SHIFT_D
for o in (cu, fo):
    o.data.materials.clear()
    o.data.materials.append(cuff_mat)
print('MESS Manschette Dreiecke', sum(len(p.vertices) - 2 for p in cu.data.polygons), 'Unterarm', sum(len(p.vertices) - 2 for p in fo.data.polygons), 'PIV0', np.round(PIV0, 5))
# Runde 20 (Teil 2): Der Unterarm-Schlauch (Atlas x 64-128, y 0-25) ist je Seite (12 Spalten) flach schattiert; zwischen den Seiten sprang der Ton um bis zu 3 Stufen
# (Spalte im Schatten neben heller Spalte). Das gab einen harten dunklen Block am Schlauch. Jetzt laeuft der Ton zwischen den Spaltenmitten linear weiter
# und wird auf die vorhandenen Stufen der Unterarm-Palette gerastet (keine neuen Farben, kein Rauschen).
_img = next(n for n in cuff.active_material.node_tree.nodes if n.type == 'TEX_IMAGE').image
_w, _h = _img.size
_px = np.array(_img.pixels[:], dtype='f').reshape(_h, _w, 4)
if os.environ.get('NOSMOOTH') != '1':
    X0, X1, Y0, Y1 = 64, 128, 1, 25
    reg = (_px[Y0:Y1, X0:X1, :3] * 255).round().astype(int)
    pal = np.unique(reg.reshape(-1, 3), axis=0)
    cen = X0 + (np.arange(12) + 0.5) * (X1 - X0) / 12.0
    for y in range(Y0, Y1):
        col = np.array([(_px[y, int(c), :3] * 255) for c in cen])
        for x in range(X0, X1):
            k = int(np.searchsorted(cen, x + 0.5)); k0 = (k - 1) % 12; k1 = k % 12
            c0 = cen[k0] if k > 0 else cen[11] - (X1 - X0); c1 = cen[k1] if k < 12 else cen[0] + (X1 - X0)
            t = (x + 0.5 - c0) / (c1 - c0)
            v = col[k0] * (1 - t) + col[k1] * t
            j = np.argmin(((pal - v) ** 2).sum(1))
            _px[y, x, :3] = pal[j] / 255.0
    _img.pixels.foreach_set(_px.ravel()); _img.pack()
    print('MESS R20 Atlas geglaettet, Palette', len(pal))
_ex = [o for o in (cu, fo) if os.environ.get('NUR') in (None, '', o.name)]
exportiere(_ex, AUS / 'blade_fist_hand.glb')
print('FERTIG')

