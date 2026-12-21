import os
"""Blender 5.3 -b -t 6 --python probe.py [-- film]"""
import math
from bpy_extras.object_utils import world_to_camera_view
import subprocess
import sys
from pathlib import Path
from types import SimpleNamespace

sys.dont_write_bytecode = True
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parent
BASE = OUT.parent
ASSETS = BASE.parents[3] / 'assets/models'
sys.path[:0] = [str(ASSETS.parents[1] / 'tools/models'), str(BASE / 'vorlage')]
import hand_bausteine as hb
import haltung_klinge as hk

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'blade_whole.glb'))
sword, hilt = [bpy.data.objects[n] for n in ('sword', 'hilt')]
mat = sword.active_material.copy()
atlas = bpy.data.images.load(str(BASE/'astra/leder.png'))
next(n for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE').image = atlas
for img in bpy.data.images:
    if img.size[0]:
        print('Farben', img.name, len(set(map(tuple, np.array(img.pixels[:]).reshape(-1,4)))))
for m in bpy.data.materials:
    if m.node_tree:
        for node in m.node_tree.nodes:
            if node.type == 'TEX_IMAGE':
                node.interpolation = 'Closest'


def tube(name, rings):
    net = SimpleNamespace(v=[], f=[])
    hb._schlauch(net, rings, deckel=True)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x*.0018,-z*.0018,y*.0018) for x,y,z in net.v], [], net.f)
    mesh.flip_normals()
    mesh.update()
    ob = bpy.data.objects.new(name, mesh)
    sc.collection.objects.link(ob)
    mesh.materials.append(mat)
    uv = mesh.uv_layers.new()
    for p in mesh.polygons:
        light = p.normal.dot(Vector((-.38,.46,.8)))
        k = np.clip(round(5.0+2.4*light+(name=='Daumen')-.3*(name=='Ruecken'))-int(len(p.vertices)==3),1,7)
        coords = [(4+8*k,32)]*4
        for li,xy in zip(p.loop_indices,coords):
            uv.data[li].uv = np.array(xy)/128
    return ob


def oval(x,y,z,w,h,n=10):
    return hb._ring(np.array([x,y,z]), np.array([0.,0.,1.]), np.array([0.,-1.,0.]),
                    1,n,quer=w,tief=h)


# Millimeter vor dem Faktor 1,8. +x erscheint links. Handballen neben dem Knauf.
tube('Ruecken', [oval(*r) for r in [
    (0,-4,-82,22,22),(1,-5,-67,22,21),(4,-6,-60,20,19),(10,-6,-56,15,17),(21,-2,-55.1,5,15),(21,-1,-49,5,14),
    (19,0,-42,6,15),(17,0,-29,6,16),(17,0,-16,6,15),(16,0,-8,4,10)]])
tube('Daumen', [oval(*r,8) for r in [
    (19,6,-44,5,7),(15,12,-36,8,7),(7,16,-26,7,6),
    (5,16,-24,6,5),(1,16,-13,6,5.6),(0,15,-8,5,4),(0,15,-6,3,2)]])
for i,z in enumerate([-10,-19.5,-29,-38]):
    rings = []
    for deg in [22,0,-34,-65,-92,-124,-153,-180,-202+i*4]:
        a = math.radians(deg)
        radial = np.array([math.cos(a),math.sin(a),0])
        t = np.array([math.sin(a),-math.cos(a),0])
        r = 15.9 + (1.1 if i==3 else 0)
        rings.append(hb._ring(radial*r+[0,0,z],t,-radial,4.7-i*.16,8,
                              hoecker=.8 if deg in (-34,-124) else 0,
                              tief=.7 if deg < -180 else 1))
    tube('Finger'+str(i),rings)

for ob in sc.objects:
    if ob not in (sword,hilt):
        ob.data.transform(Matrix.Rotation(math.radians(-58),4,'Y'))

# ---------------------------------------------------------------- Runde 4: Astra-Hand und Klinge unveraendert, Originalarm starr angeschlossen
sys.path.insert(0, str(BASE / 'runde3'))
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'club_hand.glb'))
cuff, arm = [bpy.data.objects[n] for n in ('arm_cuff', 'arm_forearm')]
bpy.context.view_layer.update()


def dateiraum(o):
    return np.array([(v.x, v.z, -v.y) for v in (o.matrix_world @ p.co for p in o.data.vertices)])


def zeile(von, nach):
    a = np.asarray(von, float); a = a / np.linalg.norm(a)
    b = np.asarray(nach, float); b = b / np.linalg.norm(b)
    c = float(a @ b)
    if c < -0.9999:
        q = np.cross(a, (1, 0, 0)); q /= np.linalg.norm(q)
        return 2 * np.outer(q, q) - np.eye(3)
    v = np.cross(a, b)
    Kx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return (np.eye(3) + Kx + Kx @ Kx / (1 + c)).T


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


Pc0, Pa0 = dateiraum(cuff), dateiraum(arm)
PIV0 = np.array(arm.location)[[0, 2, 1]] * [1, 1, -1]
PIV0 = np.array((arm.location.x, arm.location.z, -arm.location.y))
MUND0 = np.array((0.0, 0.0, -0.0054))
ACHSE0 = nrm(MUND0 - Pc0[np.linalg.norm(Pc0 - MUND0, axis=1).argmax()])   # grob: hinten -> Mund
# Rueckseite der Manschette: Mittelpunkt der entferntesten Punkte (Achse der Rohre)
fern = np.linalg.norm(Pc0 - MUND0, axis=1)
hinten = Pc0[fern > fern.max() - 0.02].mean(0)
ACHSE0 = nrm(MUND0 - hinten)
back = bpy.data.objects['Ruecken']
Pr = dateiraum(back)
ring = lambda k: Pr[k * 10:(k + 1) * 10].mean(0)
c0, c1, c2 = ring(0), ring(1), ring(2)
handachse = nrm(c1 - c0)
IN = float(os.environ.get('MUND_VOR', '0.022'))       # Mund liegt so weit vor der hintersten Handring-Mitte
mund = c0 + handachse * IN
Rc = zeile(ACHSE0, handachse)
mv = lambda P: mund + (P - MUND0) @ Rc
Pc1 = mv(Pc0); Pa1 = mv(Pa0); piv1 = mv(PIV0)

hand_teile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
F = {sword: dateiraum(sword), hilt: dateiraum(hilt)}
for o in hand_teile:
    F[o] = dateiraum(o)
tipp = F[sword][np.isclose(F[sword][:, 2], F[sword][:, 2].max())].mean(0)
tab = np.loadtxt(BASE / 'tabelle-A3.csv', delimiter=',')
tab[:, 3] -= .016
tab[:, 4] += .026
tab[:, 5] += .194
x, y, _ = np.array(hk.GRIP) + tab[80, 3:]
pitch = math.asin(y / tipp[2])
yaw = math.asin(-x / (tipp[2] * math.cos(pitch)))
tab[:, 1:3] += np.degrees([pitch, yaw]) - tab[80, 1:3]

# ================================================================ Runde 6: Arm und Lage der Axt aus dem Probe-Stand #1064 (axt-faust-ingame, Stand 698cdda4)
SONDE = Path(os.environ.get('SONDE', 'D:/Game/.claude/worktrees/agent-aec802917c0513f5c'))
import re
import axt_haltung as ah
wp = (SONDE / 'src/SilverAndAsh.Core/Presentation/WeaponPose.cs').read_text(encoding='utf-8')
assert 'BladeRestRollDegrees = 20f' in wp and 'BladeGrip { get; } = new(-0.11f, -0.095f, 0.19f)' in wp
assert 'AxeFistShift { get; } = new(-0.10f, -0.04f, 0f)' in wp
assert re.search(r'\[WeaponKind.HuntersAxe\] = new\("hunters_axe_fist.glb", "club_hand.glb", AxeParts\) \{ WeaponTurn = AxeFistInSleeve, Scale = 1f, SwingShareOfCooldown = 0.7f, GripShift = AxeFistShift \}', wp)
SHIFT = (-0.10, -0.04, 0.0)
# Ruhe der Axt im Probe-Stand: kein Biegen, keine Ruhedrehung, Blade(0,0,0) mit Griffverschiebung (WeaponPose.MeleeSleeve / MeleeGrip)
G = ah.griff(0.0, 0.0) @ ah._t(SHIFT)
AXT_IM_AERMEL = np.array([
    [0.07391530796264974, 0.20308063957941427, -0.8065480649513718, 0],
    [-0.7846433383562336, 0.2855868196769334, -5.2337667565916667e-17, 0],
    [0.27585568477370914, 0.7579072649439581, 0.21611390266060487, 0],
    [-0.047770106716494884, 0.026638148080299434, 0.1337293714059227, 1]])
SCH = np.array(hk.SHOULDER)
BEKANNT = set(bpy.data.objects.keys())
bpy.ops.import_scene.gltf(filepath=str(SONDE / 'assets/models/hunters_axe_fist.glb'))
axt_teile = [o for o in bpy.data.objects if o.name not in BEKANNT and o.type == 'MESH']
for m in bpy.data.materials:
    if m.node_tree:
        for node in m.node_tree.nodes:
            if node.type == 'TEX_IMAGE':
                node.interpolation = 'Closest'
bpy.context.view_layer.update()
AX = {o: dateiraum(o) for o in axt_teile}
print('MESS Axt-Teile', [(o.name, len(o.data.vertices)) for o in axt_teile])


def T4(R3, t):
    m = np.eye(4); m[:3, :3] = R3; m[3, :3] = t
    return m


Fm = T4(np.eye(3), -MUND0) @ T4(Rc, np.zeros(3)) @ T4(np.eye(3), mund)      # Manschetten-Datei -> Hand-Datei
f = 240 / math.tan(math.radians(35))
px = lambda p: np.array([427 + f * p[0] / p[2], 240 - f * p[1] / p[2]])


def hmat(row):
    return np.array(hk.haltung(dict(zip(('roll', 'kipp', 'gier', 'sx', 'sy', 'sz'), row))))


def schulterrichtung(M4, piv):
    return nrm((SCH @ np.linalg.inv(M4)[:3, :3] + np.linalg.inv(M4)[3, :3]) - piv)


def unterarm_drehung(S4, piv):
    return zeile(schulterrichtung(G, piv), schulterrichtung(S4, piv))


tab4 = tab.copy()            # Runde 4: Astra-Bahn, Spitze Tick 8 im Fadenkreuz
tab_roh = np.loadtxt(BASE / 'tabelle-A3.csv', delimiter=',')
sz = tab_roh[:, 5]
w_l = np.clip((tab4[:, 0] - 20) / 12.3, 0, 1)
q_l = np.clip((sz - 0.04) / (sz.max() - 0.04), 0, 1)
q_l[w_l > 0] = 0                                     # Gewicht des Stosses 0..1 (nur Tick 5..8 und zurueck)

# Eine Verschiebung im Kameraraum bringt die Ruhe-Manschette der Runde 4 auf die Manschette der Axt (G); Drehung und Stoss bleiben
C0 = Fm @ hmat(tab4[0])
E = np.linalg.inv(C0) @ G
print('MESS Ruhe Runde 4 -> Axt: Verschiebung', np.round(E[3, :3], 4), 'Drehung Grad', round(math.degrees(math.acos(np.clip((np.trace(E[:3, :3]) - 1) / 2, -1, 1))), 2))


HUB = float(os.environ.get('HUB', '0.10'))          # Hand steigt im Stoss um so viel (m, mit dem Stoss eingeblendet)


def hand_pose(i, ab, E_=None):
    row = tab4[i].copy()
    row[1] += q_l[i] * ab[0]
    row[2] += q_l[i] * ab[1]
    row[4] += q_l[i] * HUB
    return hmat(row) @ (E if E_ is None else E_)


def pxs(ab, i):
    return px((np.append(tipp, 1) @ hand_pose(i, ab))[:3])


ab = np.zeros(2)
print('MESS Spitze Tick 8 ohne Nachfuehrung', np.round(pxs(ab, 80), 1))
for _ in range(40):
    r = pxs(ab, 80) - (427, 240)
    if np.abs(r).max() < .05:
        break
    J = np.zeros((2, 2))
    for k in range(2):
        d = ab.copy(); d[k] += .05
        J[:, k] = (pxs(d, 80) - pxs(ab, 80)) / .05
    ab -= np.clip(np.linalg.solve(J, r), -6, 6)
print('MESS Nachfuehrung Kipp/Gier Grad', np.round(ab, 2), 'Spitze Tick 8', np.round(pxs(ab, 80), 2))
X = [hand_pose(i, ab) for i in range(len(tab4))]
Sl = [Fm @ x for x in X]                              # Manschetten-Pose je Tick
assert np.abs(Sl[0] - G).max() < 1e-9
np.savetxt(OUT / 'degen.csv', np.column_stack([tab4[:, :3] + np.outer(q_l, [0, ab[0], ab[1]]), q_l]), fmt='%.6f', delimiter=',',
           header='roll,kipp,gier,q_stoss je Zeile; Hand-Pose = haltung(Zeile, Tabelle A3 mit Astra-Verschiebung) @ E (E: Ruhe-Manschette Runde 4 -> Axt); Nachfuehrung kipp,gier=%.4f,%.4f' % tuple(ab))
turns = [unterarm_drehung(S, PIV0) for S in Sl]


def klingenachse(i):
    return nrm(np.array([0, 0, 1.0]) @ X[i][:3, :3])


def achse_alt(M):
    return nrm(np.array([0, 0, 1.0]) @ M[:3, :3])


gr = lambda a, b: math.degrees(math.acos(float(np.clip(a @ b, -1, 1))))
X5_0 = np.linalg.inv(Fm) @ ah.biegung(0, 0) @ ah.ruhedrehung(0) @ hmat(tab_roh[0])    # Runde 5, Ruhe
dr4 = [gr(klingenachse(i), achse_alt(hmat(tab4[i]))) for i in (0, 40, 80)]
dr5 = gr(klingenachse(0), achse_alt(X5_0))
print('MESS Klinge gedreht gegenueber Runde 4 (Ruhe, Tick4, Tick8) Grad', np.round(dr4, 1), ' gegenueber Runde 5 (Ruhe)', round(dr5, 1))
print('MESS Klingenrichtung Kamera Ruhe', np.round(klingenachse(0), 3), 'Tick4', np.round(klingenachse(40), 3), 'Tick8', np.round(klingenachse(80), 3))
wr, ende_l, zmin_l = [], [], []
fe = np.linalg.norm(Pa0 - PIV0, axis=1)
fe_mask = fe > fe.max() - 0.12
unterarm_r = []
for i in range(len(tab4)):
    S = Sl[i]
    Pf = ((Pa0 - PIV0) @ turns[i] + PIV0) @ S[:3, :3] + S[3, :3]
    d_u = nrm(Pf[fe_mask].mean(0) - (PIV0 @ S[:3, :3] + S[3, :3]))
    unterarm_r.append(d_u)
    ha = nrm(handachse @ X[i][:3, :3])
    wr.append(gr(ha, -d_u))
    e = Pf[fe_mask]
    p = np.stack([427 + f * e[:, 0] / np.maximum(e[:, 2], 1e-6), 240 - f * e[:, 1] / np.maximum(e[:, 2], 1e-6)], 1)
    ende_l.append(int(((e[:, 2] > .01) & (p[:, 0] > 0) & (p[:, 0] < 854) & (p[:, 1] > 0) & (p[:, 1] < 480)).sum()))
    zmin_l.append(min((v @ X[i][:3, :3] + X[i][3, :3])[:, 2].min() for v in F.values()))
print('MESS Winkel Handachse zu Unterarm (Ruhe %.1f, Tick4 %.1f, Tick8 %.1f, max %.1f)' % (wr[0], wr[40], wr[80], max(wr)))
print('MESS Armende im Bild max', max(ende_l), 'kleinster z Hand/Klinge', round(min(zmin_l), 3))
print('MESS Spitze Ruhe/Tick4/Tick8', [np.round(pxs(ab, i), 1) for i in (0, 40, 80)])

# ---------------------------------------------------------------- Bilder
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'FLAT'
sc.display.shading.color_type = 'TEXTURE'
sc.display.render_aa = 'OFF'
sc.view_settings.view_transform = 'Standard'
sc.world = bpy.data.worlds.new('Grau')
sc.world.color = (.125, .12, .15)
cam = bpy.data.cameras.new('Kamera')
eye = bpy.data.objects.new('Kamera', cam)
sc.collection.objects.link(eye)
sc.camera = eye
cam.clip_start = .005
cam.sensor_fit = 'VERTICAL'
cam.angle_y = math.radians(70)
sc.render.resolution_percentage = 100
sc.render.image_settings.file_format = 'PNG'


def render(path, w=854, h=480):
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def kreuz(path, w=854, h=480):
    img = bpy.data.images.load(str(path))
    a = np.array(img.pixels[:], dtype='f').reshape(h, w, 4)
    for s in (-1, 1):
        for j in range(4, 10):
            a[240 + s * j, 426:428] = a[239:241, 427 + s * j] = (1, .83, .3, 1)
    img.pixels.foreach_set(a.ravel())
    img.save()
    bpy.data.images.remove(img)


def setze(o, v):
    o.matrix_world = Matrix.Identity(4)
    o.data.vertices.foreach_set("co", ((v * .5)[:, [0, 2, 1]]).astype("f").flatten())
    o.data.update()


def frame(i, path, hand=True, axt=False, arm_an=True, kreuzen=True):
    for o, v in F.items():
        setze(o, v @ X[i][:3, :3] + X[i][3, :3])
        o.hide_render = not hand
    S = Sl[i]
    for o, P0 in ((cuff, Pc0), (arm, Pa0)):
        P = P0 if o is cuff else ((P0 - PIV0) @ turns[i] + PIV0)
        setze(o, P @ S[:3, :3] + S[3, :3])
        o.hide_render = not arm_an
    for o, P0 in AX.items():
        M = AXT_IM_AERMEL @ G
        setze(o, P0 @ M[:3, :3] + M[3, :3])
        o.hide_render = not axt
    eye.location = (0, 0, 0)
    eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path)
    if kreuzen:
        kreuz(path)


for i in (0, 40, 80):
    frame(i, OUT / f'tick{i // 10}.png')
W = OUT / 'tmp'
frame(0, W / 'abg_axt.png', hand=False, axt=True)
frame(0, W / 'abg_klinge.png')
ff = 'arial.ttf'
txt = lambda t, y: f"drawtext=fontfile={ff}:text='{t}':x=10:y={y}:fontsize=22:fontcolor=white:box=1:boxcolor=black@0.6"
sc_ = lambda n: f'[{n}]scale=640:-1'
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(W / 'foto/axe-rest/axe-rest.png'), '-i', str(W / 'abg_axt.png'), '-i', str(W / 'abg_klinge.png'),
                '-filter_complex', '[0]scale=854:-1,' + txt('Spiel Foto Probe-Stand 1064', 10) + '[a];[1]' + txt('Axtarm Posenrechnung gleicher Weg', 10) + ','
                + txt('Manschette Abweichung zum Spiel 0 Grad', 40) + '[b];[2]' + txt('Klingenarm A Ruhe', 10) + ','
                + txt('Handachse zu Unterarm %.1f Grad' % wr[0], 40) + ',' + txt('Klinge gedreht ggue Runde 4 %.1f Grad' % dr4[0], 70) + ',' + txt('ggue Runde 5 %.1f Grad' % dr5, 100)
                + '[c];[a][b][c]hstack=3,scale=1920:-1', '-frames:v', '1', str(OUT / 'arm_abgleich.png')], check=True, cwd=str(W))
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(BASE / 'runde5/tick0.png'), '-i', str(OUT / 'tick0.png'), '-i', str(W / 'abg_axt.png'),
                '-filter_complex', '[0]scale=640:-1,' + txt('Runde 5', 10) + '[a];[1]scale=640:-1,' + txt('Runde 6', 10) + '[b];[2]scale=640:-1,' + txt('Axt mit Faust 1064', 10) + '[c];[a][b][c]hstack=3', '-frames:v', '1', str(OUT / 'vergleich.png')], check=True, cwd=str(W))
if 'film' in sys.argv:
    (OUT / 'film').mkdir(exist_ok=True)
    for j in range(68):
        frame(round(2.5 * j), W / f'f{j:03}.png')
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-framerate', '60', '-i', str(W / 'f%03d.png'), '-filter_complex',
                    '[0:v]split=2[a][b];[a]select=not(mod(n\\,4)),setpts=N/60/TB,tpad=start_mode=clone:start=24:stop_mode=clone:stop=24[r];'
                    '[r][b]concat=n=2:v=1:a=0,fps=60,format=yuv420p', '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/stoss.mp4')], check=True)
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(OUT / 'film/stoss.mp4'), '-vf', 'select=not(mod(n\\,6)),scale=320:-1,tile=6x3', '-frames:v', '1', str(W / 'kontakt.png')], check=True)
    for j in range(68):
        (W / f'f{j:03}.png').unlink()


# ---------------------------------------------------------------- Folgeauftrag: Filme in Aktion (Axt mit Faust 1064 | Klinge Runde 6 A)
# Axt: swing s = (Tick - Start) / 33,6 (SwingSeconds = 0,7 * cooldown 0,8 s = 0,56 s, HandsMotion.Step), t = SwingCurve(s), kein Ausholen
#      (windUp 0): Aermel = Axt-Griff = Blade(t,0,0) @ Verschiebung, Axt = AxeFistInSleeve @ Griff, Unterarm = ForearmTurn gegen die Ruhe.
# Klinge: Tabelle A3 (10 Zeilen je Tick), Pose und Unterarm wie in den Standbildern.
def swing_curve(s):
    s = min(max(s, 0.0), 1.0)
    if s < 0.25:
        u = s / 0.25
        return 1 - (1 - u) ** 3
    if s < 0.40:
        u = (s - 0.25) / 0.15
        return 1 + 0.06 * math.sin(math.pi * u)
    b = (s - 0.40) / 0.60
    e = b * b * (3 - 2 * b)
    return 1 - e - (0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0)


def bild_axt(tick, path):
    t = swing_curve((tick - START) / 33.6)
    Gt = ah.griff(t, 0.0) @ ah._t(SHIFT)
    for o in F:
        o.hide_render = True
    tn = unterarm_drehung(Gt, PIV0)
    for o, P0 in ((cuff, Pc0), (arm, Pa0)):
        P = P0 if o is cuff else ((P0 - PIV0) @ tn + PIV0)
        setze(o, P @ Gt[:3, :3] + Gt[3, :3])
        o.hide_render = False
    M = AXT_IM_AERMEL @ Gt
    for o, P0 in AX.items():
        setze(o, P0 @ M[:3, :3] + M[3, :3])
        o.hide_render = False
    eye.location = (0, 0, 0)
    eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path)
    kreuz(path)
    return t


def bild_klinge(tick, path):
    i = int(min(max(round(10 * (tick - START)), 0), len(tab4) - 1))
    frame(i, path, axt=False)
    return i


if 'filme' in sys.argv:
    START = 30
    NK = 192
    (OUT / 'film').mkdir(exist_ok=True)
    for sub in ('ax', 'kl'):
        (W / sub).mkdir(exist_ok=True)
    tlog = []
    for k in range(NK):
        tick = k / 2
        t = bild_axt(tick, W / 'ax' / f'{k:03}.png')
        j = bild_klinge(tick, W / 'kl' / f'{k:03}.png')
        tlog.append((k, round(tick, 1), round(t, 3), j))
    print('MESS Zeitfolge (k, Tick, Axt-t, Klingenzeile) alle 12:', tlog[::12])
    lab = lambda t, x, y: f"drawtext=fontfile=arial.ttf:text='{t}':x={x}:y={y}:fontsize=22:fontcolor=white:box=1:boxcolor=black@0.6"

    def film(name, seqs, titel):
        ins, fc, n = [], [], len(seqs)
        for rate in (120, 60):
            for s in seqs:
                ins += ['-framerate', str(rate), '-i', str(W / s / '%03d.png')]
        def stack(off):
            return ''.join(f'[{off + m}:v]' for m in range(n)) + (f'hstack={n}' if n > 1 else 'null')
        fc.append(stack(0) + '[x0]')
        fc.append(stack(n) + '[x1]')
        fc.append("[x0]select='not(mod(n\\,2))',setpts=N/60/TB[r]")
        fc.append('[x1]setpts=N/60/TB[s]')
        txts = ''.join(',' + lab(t, x, 10) for t, x in titel)
        fc.append('[r][s]concat=n=2:v=1:a=0,fps=60,format=yuv420p,' + lab('Echtzeit', 10, 445) + ":enable='lt(t,1.6)',"
                  + lab('halbe Geschwindigkeit', 10, 445) + ":enable='gte(t,1.6)'" + txts)
        subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + ins + ['-filter_complex', ';'.join(fc), '-c:v', 'libx264', '-crf', '15', str(OUT / 'film' / name)], check=True, cwd=str(W))
        w = 854 * n
        subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(OUT / 'film' / name), '-vf', f'select=not(mod(n\\,12)),scale={w // 3 if n == 1 else w // 4}:-1,tile=6x4', '-frames:v', '1', str(W / ('kontakt_' + name.replace('.mp4', '.png')))], check=True)

    film('axt_faust.mp4', ['ax'], [('Axt mit Faust, Probe-Stand 1064', 10)])
    film('klinge_hand.mp4', ['kl'], [('Klinge Runde 6 A', 10)])
    film('beide.mp4', ['ax', 'kl'], [('links Axt mit Faust 1064', 10), ('rechts Klinge Runde 6 A', 864)])
