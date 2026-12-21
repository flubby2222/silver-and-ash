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

# Runde 9: Die Manschette selbst ist gebogen (Rueckring-Normale zu Mundring-Normale 35 Grad). Option CUFF_GERADE=1 biegt sie gerade:
# Der Mundring bleibt, wo er ist (die Hand sitzt daran), der Rest wird mit sanftem Verlauf (smoothstep ueber die Sehne) um den Mund-Mittelpunkt zurueckgedreht.
def _ring_nn(P, idx):
    Q = P[idx]; c_ = Q.mean(0); n_ = np.linalg.svd(Q - c_)[2][-1]
    return c_, n_


def gerade_manschette(Pc):
    pc_, a_, _ = (lambda P: (P.mean(0), np.linalg.svd(P - P.mean(0), full_matrices=False)[2][0], 0))(Pc)
    if a_ @ (np.array([0.0, 0.0, -0.0054]) - pc_) < 0:
        a_ = -a_
    t_ = (Pc - pc_) @ a_
    cb_, nb_ = _ring_nn(Pc, np.argsort(t_)[:12])
    cm_, nm_ = _ring_nn(Pc, np.argsort(-t_)[:7])
    if nb_ @ a_ < 0: nb_ = -nb_
    if nm_ @ a_ < 0: nm_ = -nm_
    k_ = np.cross(nb_, nm_); sn_ = np.linalg.norm(k_); th_ = math.atan2(sn_, float(nb_ @ nm_)); k_ = k_ / sn_
    ch_ = cb_ - cm_; L_ = float(np.linalg.norm(ch_)); ch_ = ch_ / L_
    u_ = np.clip(((Pc - cm_) @ ch_) / L_, 0, 1)
    w_ = u_ * u_ * (3 - 2 * u_)
    out_ = Pc.copy()
    for j in range(len(Pc)):
        a2 = th_ * w_[j]
        K = np.array([[0, -k_[2], k_[1]], [k_[2], 0, -k_[0]], [-k_[1], k_[0], 0]])
        Rcol = np.eye(3) + math.sin(a2) * K + (1 - math.cos(a2)) * K @ K
        out_[j] = cm_ + Rcol @ (Pc[j] - cm_)   # bringt den Rueckring auf die Mundring-Richtung (nb -> nm)
    return out_, dict(theta=math.degrees(th_), cb=cb_, cm=cm_, nb=nb_, nm=nm_)


Pc0_orig = Pc0.copy()
CUFF_GERADE = os.environ.get('CUFF_GERADE', '0') == '1'
if CUFF_GERADE:
    Pc0, _gi = gerade_manschette(Pc0)
    print('MESS Manschette geradegebogen um', round(_gi['theta'], 1), 'Grad (Rueckring auf Mundring-Richtung); Mundring unveraendert')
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




# ---------------------------------------------------------------- Diagnose Runde 9, Teil 1: Form der Dateien (Dateiraum, unveraendert)
def pca(P):
    c = P.mean(0)
    u, s_, vt = np.linalg.svd(P - c, full_matrices=False)
    a = vt[0]
    return c, a, s_ / np.sqrt(len(P))


def scheiben(P, a, c, n=8):
    t = (P - c) @ a
    ed = np.linspace(t.min(), t.max(), n + 1)
    out = []
    for k in range(n):
        m = (t >= ed[k]) & (t <= ed[k + 1] + 1e-9)
        if m.sum() > 2:
            q = P[m]
            ctr = q.mean(0)
            r = np.linalg.norm((q - ctr) - np.outer((q - ctr) @ a, a), axis=1).mean()
            out.append((float(ed[k] + ed[k + 1]) / 2, ctr, r))
    return out


A0 = Pa0_alt
cc, ca_, cs_ = pca(Pc0)
ac, aa_, as_ = pca(A0)
mund0 = MUND0
if aa_ @ (A0.mean(0) - PIV0) < 0: aa_ = -aa_
if ca_ @ (mund0 - Pc0.mean(0)) < 0: ca_ = -ca_
print('DIAG Datei: Objekte in club_hand.glb', [o.name for o in bpy.data.objects if o.name in ('arm_cuff', 'arm_forearm')], 'Eckpunkte Manschette', len(Pc0), 'Unterarm', len(A0))
print('DIAG PCA-Achse Manschette', np.round(ca_, 3), 'Streuung', np.round(cs_, 3), ' PCA-Achse Unterarm', np.round(aa_, 3), 'Streuung', np.round(as_, 3))
print('DIAG Winkel Unterarm(PCA, vom Drehpunkt weg) zu Verlaengerung Manschette (-Achse):', round(math.degrees(math.acos(float(np.clip(aa_ @ -ca_, -1, 1)))), 2), ' zu ACHSE0:', round(math.degrees(math.acos(float(np.clip(aa_ @ -ACHSE0, -1, 1)))), 2), ' Manschette PCA zu ACHSE0', round(math.degrees(math.acos(float(np.clip(ca_ @ ACHSE0, -1, 1)))), 2))
print('DIAG Manschette Scheiben (Lage entlang Achse, Mittelpunkt, mittlerer Radius):')
for t_, c_, r_ in scheiben(Pc0, ca_, cc): print('   ', round(t_, 3), np.round(c_, 3), round(r_, 3))
sl = scheiben(A0, aa_, ac, 10)
print('DIAG Unterarm Scheiben:')
for t_, c_, r_ in sl: print('   ', round(t_, 3), np.round(c_, 3), round(r_, 3))
seg = [nrm(sl[k + 1][1] - sl[k][1]) for k in range(len(sl) - 1)]
print('DIAG Unterarm Mittellinie: Winkel zwischen aufeinanderfolgenden Segmenten', [round(gr(seg[k], seg[k + 1]), 1) for k in range(len(seg) - 1)], ' erstes zu letztem Segment', round(gr(seg[0], seg[-1]), 1))
print('DIAG Unterarm Mittellinie Segment-Winkel zur Manschettenachse (-ca)', [round(gr(sg, -ca_), 1) for sg in seg])
# Mittellinie des Aermels in der Manschettenoeffnung? Mittelpunkt der Oeffnung = Mund; Abstand der Armachse (PCA-Gerade) zum Mund
d = mund0 - ac
print('DIAG Abstand Mund zur Armachse (m)', round(float(np.linalg.norm(d - (d @ aa_) * aa_)), 4), ' Abstand Mund zur Manschettenachse', round(float(np.linalg.norm((mund0 - cc) - ((mund0 - cc) @ ca_) * ca_)), 4))
# Manschettenrand senkrecht? Eckpunkte nahe dem Mund (vorderer Ring) und hinteren Ring: Ebenennormale gegen Achse
for nm, lo in (('vorn (Mund)', True), ('hinten', False)):
    t = (Pc0 - cc) @ ca_
    m = t > t.max() - 0.015 if lo else t < t.min() + 0.015
    Q = Pc0[m]; cq = Q.mean(0)
    u_, s2, vt2 = np.linalg.svd(Q - cq)
    nn = vt2[-1]
    print('DIAG Manschettenring', nm, ': Eckpunkte', int(m.sum()), 'Ebenennormale gegen Achse Grad', round(math.degrees(math.acos(abs(float(nn @ ca_)))), 2), 'Radius', round(float(np.linalg.norm(Q - cq, axis=1).mean()), 3))
# Farben: Eckpunkt-Zahl je Objekt und Materialnamen
for o in (cuff, arm):
    print('DIAG Objekt', o.name, 'Materialien', [m.name for m in o.data.materials], 'Dreiecke', len(o.data.polygons))

# ---------------------------------------------------------------- Diagnose Teil 2: gesetzte Ketten, unabhaengige Achsen (PCA), 3D- und Bildwinkel
W = OUT / 'tmp'
ff = 'arial.ttf'
txt = lambda t, y, x=10, sz=22, col='white': f"drawtext=fontfile={ff}:text='{t}':x={x}:y={y}:fontsize={sz}:fontcolor={col}:box=1:boxcolor=black@0.6"


def run(cmd):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + cmd, check=True, cwd=str(W))


def swing_curve(s):
    s = min(max(s, 0.0), 1.0)
    if s < 0.25:
        return 1 - (1 - s / 0.25) ** 3
    if s < 0.40:
        return 1 + 0.06 * math.sin(math.pi * (s - 0.25) / 0.15)
    b = (s - 0.40) / 0.60
    return 1 - b * b * (3 - 2 * b) - (0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0)


# Rueckring und Mundring der Manschette (Dateiraum): Mittelpunkt und Normale
t_c = (Pc0 - cc) @ ca_
Qb = Pc0[np.argsort(t_c)[:12]]; cb = Qb.mean(0); nb = np.linalg.svd(Qb - cb)[2][-1]
if nb @ ca_ < 0: nb = -nb
Qm = Pc0[np.argsort(-t_c)[:7]]; cm = Qm.mean(0); nm = np.linalg.svd(Qm - cm)[2][-1]
if nm @ ca_ < 0: nm = -nm
print('DIAG Manschette: Rueckring-Normale zu Mundring-Normale %.1f Grad; Rueckring-Normale zu ACHSE0 (Sehne hinten-Mund, bisher benutzt) %.1f Grad; zu PCA-Achse %.1f' % (gr(nb, nm), gr(nb, ACHSE0), gr(nb, ca_)))
print('DIAG Rueckring Mittelpunkt', np.round(cb, 3), 'Mundring Mittelpunkt', np.round(cm, 3), 'Sehne Rueckring->Mundring zu Rueckring-Normale %.1f Grad' % gr(nrm(cm - cb), nb))


def varianten():
    """Unterarm-Netze (Dateiraum): 'R8' wie Runde 8; 'C' ausgerichtet an Normale und Mittelpunkt des Manschetten-Rueckrings."""
    v = {'R8': Pa0.copy()}
    RSc = zeile(DFA0, -nb)
    P = (Pa0_alt - PIV0) @ RSc + PIV0
    near = P[_nah].mean(0)
    P = P + (cb + nb * 0.038 - near)
    v['C'] = P
    return v


VAR = varianten()


def posiere(art, p, var='R8'):
    """Setzt alle Netze; art 'k' Klinge (p = Bahnzeile), 'a' Axt (p = t). Liefert Pose, Handachse und Handpunkte (Kameraraum)."""
    if art == 'k':
        M = Sl[p]
        for o, v in F.items():
            setze(o, v @ X[p][:3, :3] + X[p][3, :3]); o.hide_render = False
        for o in AX: o.hide_render = True
        hand_ax = nrm(handachse @ X[p][:3, :3])
    else:
        M = ah.griff(p, 0.0) @ ah._t(SHIFT)
        for o in F: o.hide_render = True
        Mx = AXT_IM_AERMEL @ M
        for o, P0 in AX.items():
            setze(o, P0 @ Mx[:3, :3] + Mx[3, :3]); o.hide_render = False
        mundp = MUND0 @ M[:3, :3] + M[3, :3]
        V = np.vstack([P0 @ Mx[:3, :3] + Mx[3, :3] for P0 in AX.values()])
        nah = V[np.linalg.norm(V - mundp, axis=1) < 0.10]
        hand_ax = nrm(nah.mean(0) - mundp)
    setze(cuff, Pc0 @ M[:3, :3] + M[3, :3]); cuff.hide_render = False
    setze(arm, VAR[var] @ M[:3, :3] + M[3, :3]); arm.hide_render = False
    Pa = VAR[var] @ M[:3, :3] + M[3, :3]
    Pc = Pc0 @ M[:3, :3] + M[3, :3]
    return dict(M=M, hand=hand_ax, Pa=Pa, Pc=Pc, mund=MUND0 @ M[:3, :3] + M[3, :3], nb=nb @ M[:3, :3], nm=nm @ M[:3, :3], cb=cb @ M[:3, :3] + M[3, :3])


def achsen(d):
    ca2, ax2, _ = pca(d['Pa']);  # Aermel
    if ax2 @ (ca2 - d['cb']) < 0: ax2 = -ax2
    cc2, cx2, _ = pca(d['Pc'])
    if cx2 @ (d['mund'] - cc2) < 0: cx2 = -cx2
    # Aermelmitte nahe der Manschette: Anfangsstueck (die ersten 15 cm) fuer den Mittelpunkt, ganze Roehre fuer die Richtung
    return dict(aer=(ca2, ax2), man=(cc2, cx2), hand=(d['mund'], d['hand']), rueck=(d['cb'], d['nb']), mundn=(d['mund'], d['nm']))


def ang2d(a, b):
    """Winkel der auf das Bild projizierten Richtungen (Grad), Achsen als (Punkt, Richtung) im Kameraraum."""
    def richt(pa):
        p0, d = pa
        q0 = px(p0); q1 = px(p0 + 0.05 * d)
        return nrm(q1 - q0)
    return gr(richt(a), richt(b))


def messe(name, d):
    A = achsen(d)
    a, m, h = A['aer'][1], A['man'][1], A['hand'][1]
    s3 = (gr(a, -m), gr(m, h), gr(a, -A['rueck'][1]), gr(-A['mundn'][1], h) if False else gr(A['mundn'][1], h))
    # Bildwinkel (Aermel zeigt vom Mund weg, Manschette-Achse zum Mund): Aermel-Verlaengerung (-a) gegen Manschette
    b1 = ang2d((A['aer'][0], -a), (A['man'][0], m))
    b2 = ang2d((A['man'][0], m), (d['mund'], h))
    b3 = ang2d((A['aer'][0], -a), (d['cb'], A['rueck'][1]))
    print('DIAG %-22s 3D: Aermel-Manschette(PCA) %.1f | Manschette-Hand %.1f | Aermel zu Rueckring-Normale %.1f | Mundring-Normale zu Hand %.1f   Bild: Aermel-Manschette %.1f | Manschette-Hand %.1f | Aermel zu Rueckring %.1f' % ((name,) + tuple(round(x, 1) for x in s3) + (round(b1, 1), round(b2, 1), round(b3, 1))))
    return A, s3, (b1, b2, b3)


POSEN = [('Klinge Ruhe', 'k', 0), ('Klinge Tick 8', 'k', 80), ('Axt Ruhe', 'a', 0.0), ('Axt gestreckt', 'a', 1.0)]
ERG = {}
for var in ('R8', 'C'):
    for nm_, art, p in POSEN:
        d = posiere(art, p, var)
        ERG[(var, nm_)] = (d,) + messe(var + ' ' + nm_, d)
# blauer Aermel: welches Teil?
sc.render.resolution_x, sc.render.resolution_y = 854, 480
bl = lambda a: int(((a[:, :, 2] > a[:, :, 0] + 0.12) & (a[:, :, 2] > a[:, :, 1] + 0.05)).sum())
def blau(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4); bpy.data.images.remove(im); return bl(a)
d = posiere('k', 80); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
render(W / 'v_alle.png'); arm.hide_render = True; render(W / 'v_ohnearm.png'); arm.hide_render = False; cuff.hide_render = True; render(W / 'v_ohnecuff.png'); cuff.hide_render = False
print('DIAG blaue Pixel Klinge Tick 8: alles %d, ohne arm_forearm %d, ohne arm_cuff %d' % (blau(W / 'v_alle.png'), blau(W / 'v_ohnearm.png'), blau(W / 'v_ohnecuff.png')))
# Pixelvergleich Runde 7 gegen Runde 8
def pix(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4)[:, :, :3]; bpy.data.images.remove(im); return a
for t_ in (0, 4, 8):
    a7, a8 = pix(BASE / f'runde7/tick{t_}.png'), pix(BASE / f'runde8/tick{t_}.png')
    dd = np.abs(a7 - a8).max(2) > 0.02
    print('DIAG Pixelvergleich Runde 7 gegen 8, Tick %d: %d von %d Pixeln unterscheiden sich (%.2f %%); Arm-Fenster (unten) %d' % (t_, dd.sum(), dd.size, 100 * dd.mean(), int(dd[240:].sum())))

# ---------------------------------------------------------------- Diagnose-Bild: Achsen im Bild, Seite, Oben
FARB = {'aer': (1, .2, .2), 'man': (.2, 1, .2), 'hand': (.3, .6, 1), 'rueck': (1, 1, 0)}
def ortho(art):
    cam.type = 'ORTHO'; cam.ortho_scale = 1.6
def persp():
    cam.type = 'PERSP'; cam.angle_y = math.radians(70)

def tile(d, A, ansicht, pfad, c):
    """ansicht fp / seite / oben. c = Mittelpunkt (Kameraraum) fuer die Ortho-Ansichten."""
    if ansicht == 'fp':
        persp(); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    else:
        ortho(None)
        if ansicht == 'seite':
            eye.location = (10, c[2] * .5, c[1] * .5); eye.rotation_euler = (math.pi / 2, 0, math.pi / 2)
        else:
            eye.location = (c[0] * .5, c[2] * .5, 10); eye.rotation_euler = (0, 0, 0)
    render(pfad)
    im = bpy.data.images.load(str(pfad)); a = np.array(im.pixels[:], dtype='f').reshape(480, 854, 4)
    k = 480 / 1.6 * .5
    def pr(p):
        if ansicht == 'fp':
            if p[2] < 0.05: return None
            q = px(p); return float(q[0]), float(q[1])
        if ansicht == 'seite': return 427 + (p[2] - c[2]) * k, 240 - (p[1] - c[1]) * k
        return 427 + (p[0] - c[0]) * k, 240 - (p[2] - c[2]) * k
    def linie(p0, p1, col):
        q0, q1 = pr(p0), pr(p1)
        if q0 is None or q1 is None: return
        n = int(max(abs(q1[0] - q0[0]), abs(q1[1] - q0[1]))) + 1
        for s in np.linspace(0, 1, max(n, 2)):
            x, y = q0[0] + (q1[0] - q0[0]) * s, q0[1] + (q1[1] - q0[1]) * s
            xi, yi = int(round(x)), int(round(y))
            for dx in (0, 1):
                for dy in (0, 1):
                    if 0 <= xi + dx < 854 and 0 <= yi + dy < 480:
                        a[479 - (yi + dy), xi + dx, :3] = col; a[479 - (yi + dy), xi + dx, 3] = 1
    for key, L in (('aer', .35), ('man', .2), ('hand', .25), ('rueck', .2)):
        p, dr = A[key]
        linie(p - dr * L * (0 if key in ('hand',) else 1), p + dr * L, FARB[key])
    im.pixels.foreach_set(a.ravel()); im.save(); bpy.data.images.remove(im)

def rawbild(a_pfad):
    pass

DIAG = []
for var_, nm_, art, p in (('R8', 'Klinge Tick 8', 'k', 80), ('R8', 'Axt gestreckt', 'a', 1.0)):
    d = posiere(art, p, var_); A = achsen(d)
    c = (A['man'][0] + d['mund']) / 2
    for ans in ('fp', 'seite', 'oben'):
        pf = W / f'dg_{art}_{ans}.png'
        tile(d, A, ans, pf, c); DIAG.append(pf)
persp()
run(['-i', 'dg_k_fp.png', '-i', 'dg_k_seite.png', '-i', 'dg_k_oben.png', '-i', 'dg_a_fp.png', '-i', 'dg_a_seite.png', '-i', 'dg_a_oben.png', '-filter_complex',
     '[0]scale=640:360[a];[1]scale=640:360[b];[2]scale=640:360[c];[3]scale=640:360[d];[4]scale=640:360[e];[5]scale=640:360[f];'
     '[a]' + txt('Klinge Tick 8 - Ich-Sicht', 8, 8, 20) + '[a1];[b]' + txt('Seite', 8, 8, 20) + '[b1];[c]' + txt('Oben', 8, 8, 20) + '[c1];'
     '[d]' + txt('Axt gestreckt - Ich-Sicht', 8, 8, 20) + '[d1];[e]' + txt('Seite', 8, 8, 20) + '[e1];[f]' + txt('Oben', 8, 8, 20) + '[f1];'
     '[a1][b1][c1][d1][e1][f1]xstack=inputs=6:layout=0_0|640_0|1280_0|0_360|640_360|1280_360', str(OUT / 'diagnose.png')])
# Vorschlag-Kacheln (Ich-Sicht): Aermel am Manschetten-Rueckring ausgerichtet (Variante C)
for var_, tag in (('R8', 'r8'), ('C', 'c')):
    for nm_, art, p in (('k', 'k', 80), ('a', 'a', 1.0)):
        d = posiere(art, p, var_); persp(); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
        render(W / f'vs_{tag}_{nm_}.png'); kreuz(W / f'vs_{tag}_{nm_}.png')
tag_ = 'gerade' if CUFF_GERADE else 'orig'
shutil.copy(W / 'vs_c_k.png', OUT / f'vs_{tag_}_c_klinge.png') if False else None
run(['-i', 'vs_r8_k.png', '-i', 'vs_c_k.png', '-i', 'vs_r8_a.png', '-i', 'vs_c_a.png', '-filter_complex',
     '[0]scale=640:360[a];[1]scale=640:360[b];[2]scale=640:360[c];[3]scale=640:360[d];'
     '[a]' + txt('Klinge Runde 8', 8, 8, 20) + '[a1];[b]' + txt('Klinge Variante C', 8, 8, 20) + '[b1];[c]' + txt('Axt Runde 8', 8, 8, 20) + '[c1];[d]' + txt('Axt Variante C', 8, 8, 20) + '[d1];'
     '[a1][b1][c1][d1]xstack=inputs=4:layout=0_0|640_0|0_360|640_360', str(OUT / f'vorschlag_{tag_}.png')])
# Pixelvergleich ohne Schwelle
for t_ in (0, 4, 8):
    a7, a8 = pix(BASE / f'runde7/tick{t_}.png'), pix(BASE / f'runde8/tick{t_}.png')
    print('DIAG Pixel R7 gegen R8 Tick %d, Schwelle 0: %d, Schwelle 0.1: %d' % (t_, int((np.abs(a7 - a8).max(2) > 0).sum()), int((np.abs(a7 - a8).max(2) > 0.1).sum())))
