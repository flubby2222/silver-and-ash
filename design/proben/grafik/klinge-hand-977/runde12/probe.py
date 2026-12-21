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
# Runde 7: Der Knick liegt in der Datei club_hand.glb (arm_forearm sitzt schief zur Manschette). Fuer die Klinge wird der
# Unterarm einmal um den Drehpunkt in die Verlaengerung der Manschettenachse gedreht und dann starr mit ihr gefuehrt (keine Schulter-Nachfuehrung).
_fe = np.linalg.norm(Pa0 - PIV0, axis=1)
_mask = _fe > _fe.max() - 0.12
DFA0 = nrm(Pa0[_mask].mean(0) - PIV0)
KNICK_DATEI = math.degrees(math.acos(float(np.clip(DFA0 @ -ACHSE0, -1, 1))))
print('MESS Knick Unterarm-Manschette in der Datei (Grad)', round(KNICK_DATEI, 2))
RS = zeile(DFA0, -ACHSE0)
Pa0_alt = Pa0.copy()
Pa0 = (Pa0 - PIV0) @ RS + PIV0
# Runde 8: den seitlichen Versatz (Absatz am Manschettenrand) beseitigen: das Unterarm-Anfangsstueck liegt danach auf der Manschettenachse
_nah = _fe < _fe.min() + 0.02
_d = Pa0[_nah].mean(0) - hinten
_lat = _d - (_d @ ACHSE0) * ACHSE0
print('MESS Seitenversatz Unterarm-Anfang zur Manschettenachse (m)', round(float(np.linalg.norm(_lat)), 4), 'Laengsabstand', round(float(_d @ ACHSE0), 4))
Pa0 = Pa0 - _lat
turns = [np.eye(3) for _ in Sl]

# ---------------------------------------------------------------- Runde 10: die Manschette (= sichtbarer Aermel samt Kragen) selbst begradigen
# Die Handverfolgung (ACHSE0, Fm, X, Sl) ist oben schon aus dem Originalnetz berechnet; der Mundring bleibt, wo er ist.
Pc0_alt = Pc0.copy()
_pc = Pc0.mean(0)
_ax = np.linalg.svd(Pc0 - _pc, full_matrices=False)[2][0]
if _ax @ (MUND0 - _pc) < 0:
    _ax = -_ax
_tc = (Pc0 - _pc) @ _ax
IDX_HINT = np.argsort(_tc)[:12]            # Ring am Aermelende
IDX_MUND = np.argsort(-_tc)[:7]            # Ring am Kragenrand zur Hand
_sm = (_tc > np.percentile(_tc, 40)) & (_tc < np.percentile(_tc, 60))
IDX_MITTE = np.where(_sm)[0]


def _ring_nn(P, idx):
    Q = P[idx]; c_ = Q.mean(0); n_ = np.linalg.svd(Q - c_)[2][-1]
    return c_, n_


def gerade_manschette(Pc):
    """Der Aermel (Rueckring) liegt auf der Sehne hinten-Mund, an der auch die Hand ausgerichtet ist (ACHSE0). Schief steht nur der Kragenrand:
    sein Ring wird mit weichem Verlauf in die Richtung des Rueckrings zurueckgedreht, um den Mittelpunkt des Mundrings (die Hand bleibt, wo sie ist)."""
    cb_, nb_ = _ring_nn(Pc, IDX_HINT)
    cm_, nm_ = _ring_nn(Pc, IDX_MUND)
    if nb_ @ (cb_ - cm_) > 0: nb_ = -nb_
    if nm_ @ (cb_ - cm_) > 0: nm_ = -nm_
    k_ = np.cross(nm_, nb_); sn_ = np.linalg.norm(k_); th_ = math.atan2(sn_, float(nb_ @ nm_)); k_ = k_ / sn_
    ch_ = nrm(cb_ - cm_)
    s_ = (Pc - cm_) @ ch_
    s_a = s_[IDX_MUND].max(); s_b = s_[IDX_HINT].min()
    u_ = np.clip((s_ - s_a) / (s_b - s_a), 0, 1)
    w_ = 1 - u_ * u_ * (3 - 2 * u_)
    K = np.array([[0, -k_[2], k_[1]], [k_[2], 0, -k_[0]], [-k_[1], k_[0], 0]])
    out_ = Pc.copy()
    for j in range(len(Pc)):
        a2 = th_ * w_[j]
        Rcol = np.eye(3) + math.sin(a2) * K + (1 - math.cos(a2)) * K @ K
        out_[j] = cm_ + Rcol @ (Pc[j] - cm_)
    return out_, math.degrees(th_)


Pc0, _th = gerade_manschette(Pc0_alt)
_n_alt = (_ring_nn(Pc0_alt, IDX_HINT)[1], _ring_nn(Pc0_alt, IDX_MUND)[1])
_n_neu = (_ring_nn(Pc0, IDX_HINT)[1], _ring_nn(Pc0, IDX_MUND)[1])
print('MESS Manschette begradigt um %.1f Grad; Ringnormalen vorher %.1f, nachher %.1f Grad; Mundring bewegt um max %.2g m' % (
    _th, math.degrees(math.acos(abs(float(_n_alt[0] @ _n_alt[1])))), math.degrees(math.acos(abs(float(_n_neu[0] @ _n_neu[1])))),
    float(np.abs(Pc0[IDX_MUND] - Pc0_alt[IDX_MUND]).max())))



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
kn_t = []
for i in range(len(tab4)):
    S = Sl[i]
    Pf = (Pa0 - PIV0) @ S[:3, :3] + (PIV0 @ S[:3, :3] + S[3, :3])
    du = nrm(Pf[_mask].mean(0) - (PIV0 @ S[:3, :3] + S[3, :3]))
    ca = nrm(ACHSE0 @ S[:3, :3])
    ha = nrm(handachse @ X[i][:3, :3])
    kn_t.append((gr(du, -ca), gr(ca, ha)))
print('MESS Knick Unterarm-Manschette Ruhe/Tick4/Tick8/max', [round(kn_t[i][0], 2) for i in (0, 40, 80)], round(max(k[0] for k in kn_t), 2))
print('MESS Winkel Manschette-Hand (Handgelenk) Ruhe/Tick4/Tick8/max', [round(kn_t[i][1], 2) for i in (0, 40, 80)], round(max(k[1] for k in kn_t), 2))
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

# ---------------------------------------------------------------- Runde 11: Durchstossen beheben (Arm, Handlage, Stoss bleiben; nur Kragen/Faust-Hinterteil)
Pc0_r10, Pa0_r10 = Pc0.copy(), Pa0.copy()
Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
_cb, _ = _ring_nn(Pc0, IDX_HINT); _cm, _ = _ring_nn(Pc0, IDX_MUND); CH = nrm(_cb - _cm)
S_C = (Pc0 - _cm) @ CH
KRAGEN_VOR, SLEEVE_S = float(os.environ.get('KV', '0.066')), 0.157


def smoothfall(s, a, b):
    u = np.clip((s - a) / (b - a), 0, 1)
    return 1 - u * u * (3 - 2 * u)


def kragen_zurueck(P, delta):
    """Pelzkragen samt Mundring entlang der Manschettenachse nach hinten (zum Aermel) setzen, zum Aermel hin ausgleichend; Aermel (s >= 0.157) bleibt."""
    s = (P - _cm) @ CH
    return P + np.outer(delta * smoothfall(s, 0.02, SLEEVE_S), CH)


def faust_in_aermel(Pa):
    """Der Arm-Schlauch (Faust-Netz) liegt hinter dem Kragen im Aermel; er wird radial unter die Aermelhuelle gezogen (nur dunkler Fueller)."""
    s = (Pa - _cm) @ CH
    lat = (Pa - _cm) - np.outer(s, CH); r = np.linalg.norm(lat, axis=1)
    rmax = np.interp(s, [0.10, 0.125, 0.19, 0.30], [0.030, 0.040, 0.012, 0.012])
    k = np.minimum(1.0, rmax / np.maximum(r, 1e-9))
    return _cm + np.outer(s, CH) + lat * k[:, None]


# Zwei Manschetten-Staende: Der Handschuh der Axt reicht bis s 0.047, der Handruecken der Klinge bis s 0.063.
DELTA_AXT, DELTA_KL = float(os.environ.get('DA', '0.045')), float(os.environ.get('DK', '0.064'))
PcA = Pc0_r10.copy()   # Runde 12: Axt-Manschette bleibt wie in Runde 10
Pc0 = kragen_zurueck(Pc0_r10, DELTA_KL)
Pa0 = faust_in_aermel(Pa0_r10)




# ---- Runde 12: Handschuh-Stulp der Axt hinter dem Kragenmund verjuengen (nur Axt)
INV_A = np.linalg.inv(AXT_IM_AERMEL)
SCUT = float(os.environ.get('SC', '-0.006'))
STUTZ = [float(x) for x in os.environ.get('ST', '-0.10,0.11,-0.02,0.10,-0.006,0.10').split(',')]
def stulp_verjuengen(P0, st=None):
    st = st or STUTZ
    Q = P0 @ AXT_IM_AERMEL[:3, :3] + AXT_IM_AERMEL[3, :3]
    s = (Q - _cm) @ CH; lat = (Q - _cm) - np.outer(s, CH); r = np.linalg.norm(lat, axis=1)
    rmax = np.interp(s, [st[0], st[2], st[4], 1.0], [st[1] + 9, st[3] if False else st[3], st[5], st[5]]) if False else np.interp(s, [st[0], st[2], st[4], 1.0], [st[1], st[3], st[5], st[5]])
    rmax = np.where(s < st[0], 9.0, rmax)
    nah = r < 0.13    # nur der Handschuh-Stulp, nicht der Axtkopf
    rmax = np.where(nah, rmax, 9.0)
    k = np.minimum(1.0, rmax / np.maximum(r, 1e-9))
    s = np.where(nah, np.minimum(s, SCUT), s)    # Stulp endet vor der Mundkappe der Manschette
    Q2 = _cm + np.outer(s, CH) + lat * k[:, None]
    return (Q2 - AXT_IM_AERMEL[3, :3]) @ np.linalg.inv(AXT_IM_AERMEL[:3, :3]), int((k < 1).sum())
AX_R10 = {o: P.copy() for o, P in AX.items()}
def setze_stulp(st=None):
    for o in AX: AX[o], _ = stulp_verjuengen(AX_R10[o], st)
setze_stulp()
# ---------------------------------------------------------------- Bilder und Messung Runde 12
def swing_curve(s):
    s = min(max(s, 0.0), 1.0)
    if s < 0.25:
        return 1 - (1 - s / 0.25) ** 3
    if s < 0.40:
        return 1 + 0.06 * math.sin(math.pi * (s - 0.25) / 0.15)
    b = (s - 0.40) / 0.60
    return 1 - b * b * (3 - 2 * b) - (0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0)


W = OUT / 'tmp'
txt = lambda t, y, x=10, sz=22: f"drawtext=fontfile=arial.ttf:text='{t}':x={x}:y={y}:fontsize={sz}:fontcolor=white:box=1:boxcolor=black@0.6"


def run(cmd):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + cmd, check=True, cwd=str(W))


def paare(a_objs, b_objs):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for a in a_objs:
        ba = BVHTree.FromObject(a, dg)
        for b in b_objs:
            n += len(ba.overlap(BVHTree.FromObject(b, dg)))
    return n


def pix(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4)[:, :, :3]; bpy.data.images.remove(im); return a


def axt_bild(t, path, neu=True):
    Gt = ah.griff(t, 0.0) @ ah._t(SHIFT)
    for o in F:
        o.hide_render = True
    for o, P0 in ((cuff, PcA if neu else Pc0_r10), (arm, Pa0 if neu else Pa0_r10)):
        setze(o, P0 @ Gt[:3, :3] + Gt[3, :3]); o.hide_render = False
    M = AXT_IM_AERMEL @ Gt
    for o, P0 in (AX if neu else AX_R10).items():
        setze(o, P0 @ M[:3, :3] + M[3, :3]); o.hide_render = False
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)
    return Gt, M


def klinge_bild(i, path, neu=True):
    for o, v in F.items():
        setze(o, v @ X[i][:3, :3] + X[i][3, :3]); o.hide_render = False
    S = Sl[i]
    setze(cuff, (Pc0 if neu else Pc0_r10) @ S[:3, :3] + S[3, :3]); cuff.hide_render = False
    setze(arm, (Pa0 if neu else Pa0_r10) @ S[:3, :3] + S[3, :3]); arm.hide_render = False
    for o in AX: o.hide_render = True
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)


# ---------------------------------------------------------------- Messung: schneidende Dreiecke gesamt und sichtbar
def hits(a_objs, b_obj):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    bb = BVHTree.FromObject(b_obj, dg)
    return [(a.name, ia, ib) for a in a_objs for (ia, ib) in BVHTree.FromObject(a, dg).overlap(bb)]


def vfile(o):
    return np.array([(v.co.x, v.co.z, v.co.y) for v in o.data.vertices]) * 2


def sichtbar(h):
    V = vfile(cuff); n = 0
    for (nm, ia, ib) in h:
        c = V[list(cuff.data.polygons[ib].vertices)].mean(0)
        q = px(c)
        if c[2] > 0.03 and 0 <= q[0] < 854 and 0 <= q[1] < 480: n += 1
    return n


Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
AXL = list(AX.keys())
mess = {}
for neu in (False, True):
    for nm_, art, w in (('Axt Ruhe', 'a', 0.0), ('Axt gestreckt', 'a', 1.0), ('Klinge Tick 0', 'k', 0), ('Klinge Tick 8', 'k', 80), ('Klinge Zeile 169', 'k', len(tab4) - 1)):
        if art == 'a': axt_bild(w, W / 'x.png', neu); hand = AXL + [arm]
        else: klinge_bild(w, W / 'x.png', neu); hand = [arm, sword, hilt] + Hteile
        h = hits(hand, cuff)
        mess[(neu, nm_)] = (len(h), sichtbar(h), sorted({x[0] for x in h if x[0] != 'arm_forearm'}))
        print('MESS Treffer %s %s: gesamt %d, sichtbar %d, ausser Faust-Schlauch: %s' % ('neu' if neu else 'alt (Runde 10)', nm_, *mess[(neu, nm_)]))

n_swing = []
for k in range(35):
    axt_bild(swing_curve(k / 34), W / 'x.png', True); h = hits(AXL, cuff); n_swing.append((len(h), sichtbar(h)))
print('MESS Axt ganzer Schlag 35 Posen: Treffer Handschuh gegen Kragen max', max(a for a, b in n_swing), 'sichtbar max', max(b for a, b in n_swing))

# -------- Bilder
for pfad, t, neu in (('axt_ruhe_alt', 0.0, False), ('axt_ruhe_neu', 0.0, True), ('axt_gestreckt_alt', 1.0, False), ('axt_gestreckt_neu', 1.0, True)):
    axt_bild(t, W / (pfad + '.png'), neu)
for i, nme in ((0, 'ruhe'), (80, 'tick8')):
    for neu in (False, True):
        klinge_bild(i, W / f'kl_{nme}_{"neu" if neu else "alt"}.png', neu)
for nme in ('axt_ruhe', 'axt_gestreckt', 'kl_ruhe', 'kl_tick8'):
    a, b = pix(W / f'{nme}_alt.png'), pix(W / f'{nme}_neu.png')
    d = np.abs(a - b).max(2) > 0.02
    ys, xs = np.nonzero(d)
    print('MESS Pixelvergleich %s Runde 10 gegen Runde 12: %d von %d verschieden, Rahmen x %s y %s' % (nme, int(d.sum()), 854 * 480, (int(xs.min()), int(xs.max())) if len(xs) else '-', (int(ys.min()), int(ys.max())) if len(xs) else '-'))
for nme, ra in (('kl_ruhe', 'tick0'), ('kl_tick8', 'tick8')):
    a, b = pix(BASE / f'runde10/{ra}.png'), pix(W / f'{nme}_alt.png')
    print('MESS Kontrolle %s: Runde-10-Datei gegen Neuberechnung alt: %d Pixel' % (nme, int((np.abs(a - b).max(2) > 0.02).sum())))

lab = lambda n, a, b: '[%d]scale=854:-1,' % n + txt(a, 10) + ',' + txt(b, 42) + '[%s]' % 'abcd'[n]
run(['-i', 'axt_ruhe_alt.png', '-i', 'axt_ruhe_neu.png', '-i', 'axt_gestreckt_alt.png', '-i', 'axt_gestreckt_neu.png', '-filter_complex',
     ';'.join([lab(0, 'Runde 10 Ruhe', 'Faust im Kragen'), lab(1, 'Runde 12 Ruhe', 'Stulp gekuerzt'), lab(2, 'Runde 10 gestreckt', 'Faust im Kragen'), lab(3, 'Runde 12 gestreckt', 'Stulp gekuerzt')])
     + ';[a][b][c][d]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0', '-frames:v', '1', str(OUT / 'vergleich_axt.png')])
run(['-i', 'kl_ruhe_alt.png', '-i', 'kl_ruhe_neu.png', '-i', 'kl_tick8_alt.png', '-i', 'kl_tick8_neu.png', '-filter_complex',
     ';'.join([lab(0, 'Runde 10 Ruhe', 'Hand im Kragen'), lab(1, 'Runde 12 Ruhe', 'Stulp gekuerzt'), lab(2, 'Runde 10 Tick 8', 'Hand im Kragen'), lab(3, 'Runde 12 Tick 8', 'Kragen zurueck')])
     + ';[a][b][c][d]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0', '-frames:v', '1', str(OUT / 'vergleich_klinge.png')])
if 'film' in sys.argv:
    START, NK = 6, 92
    for sub in ('ax', 'kl'):
        (W / sub).mkdir(exist_ok=True)
    for k in range(NK):
        tick = k / 2
        axt_bild(swing_curve((tick - START) / 33.6), W / 'ax' / f'{k:03}.png', True)
        klinge_bild(int(min(max(round(10 * (tick - START)), 0), len(tab4) - 1)), W / 'kl' / f'{k:03}.png', True)
    run(['-framerate', '60', '-i', 'ax/%03d.png', '-framerate', '60', '-i', 'kl/%03d.png', '-filter_complex',
         "[0:v][1:v]hstack=2,split=2[a][b];[a]select='not(mod(n\\,2))',setpts=N/60/TB,tpad=stop_mode=clone:stop=30[r];[b]tpad=stop_mode=clone:stop=30[s];"
         "[r][s]concat=n=2:v=1:a=0,fps=60,format=yuv420p," + txt('links Axt mit Faust', 10) + ',' + txt('rechts Klinge', 10, 864)
         + ',' + txt('Echtzeit dann halbe Geschwindigkeit', 445),
         '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/beide.mp4')])
    for sub in ('ax', 'kl'):
        for p in (W / sub).glob('*.png'):
            p.unlink()
