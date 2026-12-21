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
