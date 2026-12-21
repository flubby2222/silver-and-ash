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
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'blade_hand.glb'))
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
np.savetxt(OUT / 'degen.csv', tab, fmt='%.8f', delimiter=',')


def hmat(row):
    return np.array(hk.haltung(dict(zip(('roll', 'kipp', 'gier', 'sx', 'sy', 'sz'), row))))


def schulter_datei(row):
    m = hmat(row)
    return (np.array(hk.SHOULDER) - m[3, :3]) @ m[:3, :3].T



import axt_haltung as ah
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
tab4 = tab.copy()          # Runde 4 (Astra-Bahn)


def hmat(row):
    return np.array(hk.haltung(dict(zip(('roll', 'kipp', 'gier', 'sx', 'sy', 'sz'), row))))


def T4(R3, t):
    m = np.eye(4); m[:3, :3] = R3; m[3, :3] = t
    return m


# --- Axt: Huelle (club_hand.glb) und Spiel-Drehung
G0 = ah.huelle_nach_kamera(0.0, 0.0)
ah.pruefe_gegen_code(str(BASE.parents[3]))
GRIFF0 = np.array(hk.haltung(dict(roll=20.0, kipp=0, gier=0, sx=0, sy=0, sz=0)))
SCH = np.array(hk.SHOULDER)
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'club_hand.glb'))
bpy.context.view_layer.update()
axt_c, axt_a = bpy.data.objects['arm_cuff.001'], bpy.data.objects['arm_forearm.001']
Qc0, Qa0 = dateiraum(axt_c), dateiraum(axt_a)
QPIV = np.array((axt_a.location.x, axt_a.location.z, -axt_a.location.y))
print('MESS Manschette Axt = Klinge (max Abweichung m):', float(np.abs(Qc0 - Pc0).max()) if Qc0.shape == Pc0.shape else 'andere Form', 'Drehpunkt Axt', np.round(QPIV, 4), 'Klinge', np.round(PIV0, 4))


def schulterrichtung(M4, piv):
    return nrm((SCH @ np.linalg.inv(M4)[:3, :3] + np.linalg.inv(M4)[3, :3]) - piv)


def unterarm_drehung(S4, piv):
    return zeile(schulterrichtung(GRIFF0, piv), schulterrichtung(S4, piv))


# --- Zusammenbau: Manschette folgt der Axt-Huelle des Spiels (WeaponPose.MeleeSleeve), Hand und Klinge starr dran
Fm = T4(np.eye(3), -MUND0) @ T4(Rc, np.zeros(3)) @ T4(np.eye(3), mund)
f = 240 / math.tan(math.radians(35))
px = lambda p: np.array([427 + f * p[0] / p[2], 240 - f * p[1] / p[2]])
sz = tab4[:, 5]
w_l = np.clip((tab4[:, 0] - 20) / 12.3, 0, 1)
p_l = np.clip((sz - 0.04) / (sz.max() - 0.04), 0, 1)
p_l[w_l > 0] = 0


tab_roh = np.loadtxt(BASE / 'tabelle-A3.csv', delimiter=',')
sz = tab_roh[:, 5]
p_l = np.clip((sz - 0.04) / (sz.max() - 0.04), 0, 1)
p_l[w_l > 0] = 0


def hulle(i, ab):
    # wie das Spiel: Biegung * Ruhedrehung der Axt (blenden mit dem Stoss aus) * Griffhaltung (hier die A3-Tabelle)
    q = float(p_l[i])
    row = tab_roh[i].copy()
    row[1] += q * ab[0]
    row[2] += q * ab[1]
    return ah.biegung(q, 0.0) @ ah.ruhedrehung(q) @ hmat(row)


def baugruppe(i, ab):
    return np.linalg.inv(Fm) @ hulle(i, ab)


def pxs(ab, i):
    return px((np.append(tipp, 1) @ baugruppe(i, ab))[:3])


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
np.savetxt(OUT / 'degen.csv', np.column_stack([p_l, w_l]), fmt='%.6f', delimiter=',', header='p_swing,w_windup je Zeile (Axt-Huelle); Nachfuehrung gier,kipp=%.4f,%.4f' % tuple(ab))
X = [baugruppe(i, ab) for i in range(len(tab4))]
Sl = [hulle(i, ab) for i in range(len(tab4))]
X0 = X[0]


def klingenachse(i):
    return nrm(np.array([0, 0, 1.0]) @ X[i][:3, :3])


def klinge4(i):
    return nrm(np.array([0, 0, 1.0]) @ hmat(tab4[i])[:3, :3])


dr = [math.degrees(math.acos(float(np.clip(klingenachse(i) @ klinge4(i), -1, 1)))) for i in (0, 40, 80)]
print('MESS Klinge gedreht gegenueber Runde 4 (Ruhe, Tick4, Tick8) Grad', np.round(dr, 1))
wr, ende_l, zmin_l, turns = [], [], [], []
fe = np.linalg.norm(Pa0 - PIV0, axis=1)
fe_mask = fe > fe.max() - 0.12
for i in range(len(tab4)):
    S = Sl[i]
    Tn = unterarm_drehung(S, PIV0)
    turns.append(Tn)
    Pf = ((Pa0 - PIV0) @ Tn + PIV0) @ S[:3, :3] + S[3, :3]
    d_u = nrm(Pf[fe_mask].mean(0) - (PIV0 @ S[:3, :3] + S[3, :3]))
    ha = nrm(handachse @ X[i][:3, :3])
    wr.append(math.degrees(math.acos(float(np.clip(ha @ -d_u, -1, 1)))))
    e = Pf[fe_mask]
    p = np.stack([427 + f * e[:, 0] / np.maximum(e[:, 2], 1e-6), 240 - f * e[:, 1] / np.maximum(e[:, 2], 1e-6)], 1)
    ende_l.append(int(((e[:, 2] > .01) & (p[:, 0] > 0) & (p[:, 0] < 854) & (p[:, 1] > 0) & (p[:, 1] < 480)).sum()))
    zmin_l.append(min((v @ X[i][:3, :3] + X[i][3, :3])[:, 2].min() for v in F.values()))
print('MESS Winkel Handachse zu Unterarm (Ruhe %.1f, Tick4 %.1f, Tick8 %.1f, max %.1f)' % (wr[0], wr[40], wr[80], max(wr)))
print('MESS Armende im Bild max', max(ende_l), 'kleinster z Hand/Klinge', round(min(zmin_l), 3))
print('MESS Spitze Ruhe/Tick4/Tick8', [np.round(pxs(ab, i), 1) for i in (0, 40, 80)])
tab = tab4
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


def kam(P):
    return P


def frame(i, path, hand=True, axt=False, klinge_arm=True):
    for o, v in F.items():
        setze(o, v @ X[i][:3, :3] + X[i][3, :3])
        o.hide_render = not hand
    S = Sl[i]
    for o, P0 in ((cuff, Pc0), (arm, Pa0)):
        P = P0 if o is cuff else ((P0 - PIV0) @ turns[i] + PIV0)
        setze(o, P @ S[:3, :3] + S[3, :3])
        o.hide_render = not klinge_arm
    Sx = G0
    for o, P0 in ((axt_c, Qc0), (axt_a, Qa0)):
        P = P0 if o is axt_c else ((P0 - QPIV) @ unterarm_drehung(Sx, QPIV) + QPIV)
        setze(o, P @ Sx[:3, :3] + Sx[3, :3])
        o.hide_render = not axt
    eye.location = (0, 0, 0)
    eye.rotation_euler = (math.pi / 2, 0, 0)
    if os.environ.get('DBG'):
        for o in list(F) + [cuff, arm]:
            c = np.array([tuple(v.co) for v in o.data.vertices])
            print('DBG', o.name, o.hide_render, o.type, c.min(0).round(3), c.max(0).round(3), [m.name for m in o.users_collection], sc.camera.name, sc.camera.location[:], list(sc.camera.rotation_euler))
    render(path)
    kreuz(path)


if os.environ.get('DBG'):
    frame(0, OUT / 'dbg.png')
    sys.exit()
for i in (0, 40, 80):
    frame(i, OUT / f'tick{i // 10}.png')
frame(0, OUT / 'abg_klinge.png')
frame(0, OUT / 'abg_axt.png', hand=False, axt=True, klinge_arm=False)
frame(0, OUT / 'abg_ueber.png', hand=False, axt=True, klinge_arm=True)
ff = 'arial.ttf'
txt = lambda t, y: f"drawtext=fontfile={ff}:text='{t}':x=10:y={y}:fontsize=22:fontcolor=white:box=1:boxcolor=black@0.6"
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(OUT / 'abg_axt.png'), '-i', str(OUT / 'abg_klinge.png'), '-i', str(OUT / 'abg_ueber.png'),
                '-filter_complex', '[0]' + txt('Axtarm (Spiel, Ruhe)', 10) + '[a];[1]' + txt('Klingenarm Runde 5 mit Hand', 10) + '[b];[2]' + txt('Axtarm ueber Klingenarm', 10) + ','
                + txt('Handachse zu Unterarm Ruhe %.1f Grad' % wr[0], 40) + ',' + txt('Klinge gedreht ggue Runde 4 um %.1f Grad' % dr[0], 70) + '[c];[a][b][c]hstack=3', '-frames:v', '1', str(OUT / 'arm_abgleich.png')], check=True, cwd=str(OUT / 'tmp'))
for n in ('abg_klinge', 'abg_axt', 'abg_ueber'):
    (OUT / f'{n}.png').unlink()
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(BASE / 'runde4/tick0.png'), '-i', str(OUT / 'tick0.png'), '-i', str(BASE / 'bilder/axt_referenz.png'),
                '-filter_complex', '[0]scale=640:-1[a];[1]scale=640:-1[b];[2]scale=640:-1[c];[a][b][c]hstack=3', '-frames:v', '1', str(OUT / 'vergleich.png')], check=True)
if 'film' in sys.argv:
    work = OUT / 'tmp'
    work.mkdir(exist_ok=True)
    for j in range(68):
        frame(round(2.5 * j), work / f'{j:03}.png')
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-framerate', '60', '-i', str(work / '%03d.png'), '-filter_complex',
                    '[0:v]split=2[a][b];[a]select=not(mod(n\\,4)),setpts=N/60/TB,tpad=start_mode=clone:start=24:stop_mode=clone:stop=24[r];'
                    '[r][b]concat=n=2:v=1:a=0,fps=60,format=yuv420p', '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/stoss.mp4')], check=True)
    for j in range(68):
        (work / f'{j:03}.png').unlink()
