sc.display.shading.color_type = 'TEXTURE'; sc.display.shading.light = 'FLAT'
for o in F: o.hide_render = True
for o in AX: o.hide_render = True
def setze1(o, v):
    o.matrix_world = Matrix.Identity(4)
    o.data.vertices.foreach_set("co", v[:, [0, 2, 1]].astype("f").flatten())
    o.data.update()
S = G_GAME
Pcs = Pc0 @ S[:3, :3] + S[3, :3]; Pas = ((Pa0 - PIV0) @ turns[0] + PIV0) @ S[:3, :3] + S[3, :3]
setze1(cuff, Pcs); setze1(arm, Pas)
for o in (cuff, arm):
    o.hide_render = False
    for m in o.data.materials:
        for nd in m.node_tree.nodes:
            if nd.type == 'TEX_IMAGE': nd.interpolation = 'Closest'
def sicht(name, pos_cam, ziel_cam, w=960, h=720, ang=30):
    cam.angle_y = math.radians(ang)
    p = np.array([pos_cam[0], pos_cam[2], pos_cam[1]]); z = np.array([ziel_cam[0], ziel_cam[2], ziel_cam[1]])
    eye.location = Vector(p); eye.rotation_euler = Vector(z - p).to_track_quat('-Z', 'Y').to_euler()
    render(OUT / ('dbg_' + name + '.png'), w, h)
sicht('gametex', np.zeros(3), np.array([0, 0, 1.0]), 1280, 720, 70)
print('FERTIGD')
cuff.hide_render = False; arm.hide_render = True
render(OUT / 'dbg_nurcuff.png', 1280, 720)
cuff.hide_render = True; arm.hide_render = False
render(OUT / 'dbg_nurarm.png', 1280, 720)
