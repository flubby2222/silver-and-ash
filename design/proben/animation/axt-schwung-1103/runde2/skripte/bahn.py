"""Runde 2 zu #1103: die Bahn der Axt im Kameraraum, gemeinsam für suche.py und weg.py (Aufbau wie AxeSwingProbe.cs)."""
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
HIER = os.path.dirname(os.path.abspath(__file__))
R1 = os.path.join(HIER, "..", "..", "skripte")
W = os.path.join(HIER, "..", "..", "..", "..", "..", "..", "")
sys.path.insert(0, R1)
from netze import lade  # noqa: E402
from raum import *  # noqa: E402,F401,F403

S0 = R1
ax = lade(S0 + "/../modell/axt_faust_probe.glb")[0]["axe"]
handn, piv = lade(W + "assets/models/club_hand.glb")
pist = lade(W + "assets/models/pistol.glb")[0]
ph = lade(W + "assets/models/pistol_hand.glb")[0]
M = skaliere(SCHRUMPF)
R = ruhe_aermel()
pm = [(wende(v, pistole() @ M), f) for v, f in list(pist.values()) + list(ph.values())]
cuff, fore = handn["arm_cuff"], handn["arm_forearm"]
PIV = piv["arm_forearm"]
SHOULDER = np.array([-0.40, -0.65, -0.20])
kopf = ax[0][:, 2] > 0.15
kf = np.all(kopf[ax[1]], axis=1)
HF = ax[1][kf]
_tr = ax[0][HF]
_n = np.cross(_tr[:, 1] - _tr[:, 0], _tr[:, 2] - _tr[:, 0])
_n /= np.maximum(np.linalg.norm(_n, axis=1)[:, None], 1e-12)
FLACH = HF[np.abs(_n[:, 1]) > 0.8]
verts = wende(ax[0], FAUST_IM_AERMEL)
head_v = verts[kopf]
pist_pts = np.vstack([projiziere(v[v[:, 2] > 0.02]) for v, _ in pm[:4]])
PP = pist_pts[pist_pts[:, 0] < np.percentile(pist_pts[:, 0], 45)]
PP = PP[::max(1, len(PP) // 150)]
# forearm direction in the file: from the pivot to the far end
_d = fore[0] - PIV
_far = fore[0][np.argsort(np.linalg.norm(_d, axis=1))[-12:]].mean(0)
FDIR = (_far - PIV) / np.linalg.norm(_far - PIV)
g0 = wende(np.zeros((1, 3)), FAUST_IM_AERMEL @ R)[0]
g1 = wende(np.array([[0, 0, 0.28]]), FAUST_IM_AERMEL @ R)[0]
AXIS = (g1 - g0) / np.linalg.norm(g1 - g0)


def drall(grad):
    """Rotation about the haft of the resting axe (camera space), rows = System.Numerics."""
    a = AXIS
    c, s = np.cos(np.radians(grad)), np.sin(np.radians(grad))
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    Rc = c * np.eye(3) + s * K + (1 - c) * np.outer(a, a)
    m = np.eye(4)
    m[:3, :3] = Rc.T
    return verschiebe(*(-g0)) @ m @ verschiebe(*g0)


def pose(key):
    """key = (pitch, roll, yaw, x, y, z, k, twist) -> unit matrix (sleeve file -> camera, unshrunk)."""
    twist = key[7] if len(key) > 7 else 0.0
    return R @ drall(twist) @ bewegung(key[:7])


def turn_between(a, b, share=1.0):
    """row-vector rotation (3x3) bringing unit a onto share of the way to unit b."""
    axis = np.cross(a, b)
    s = np.linalg.norm(axis)
    if s < 1e-9:
        return np.eye(3)
    ang = np.arctan2(s, np.dot(a, b)) * share
    n = axis / s
    K = np.array([[0, -n[2], n[1]], [n[2], 0, -n[0]], [-n[1], n[0], 0]])
    Rc = np.cos(ang) * np.eye(3) + np.sin(ang) * K + (1 - np.cos(ang)) * np.outer(n, n)
    return Rc.T


def shoulder_dir(S):
    q = wende(SHOULDER[None], np.linalg.inv(S))[0] - PIV
    return q / np.linalg.norm(q)


def forearm_frame(S, rest, share):
    """File-space turn of the forearm about its pivot (share of ForearmTurn)."""
    T = turn_between(shoulder_dir(rest), shoulder_dir(S), share)
    m = np.eye(4)
    m[:3, :3] = T
    return verschiebe(*(-PIV)) @ m @ verschiebe(*PIV)


def knick(S):
    """Angle (degrees) between the unbent forearm and the line to the shoulder."""
    d = wende((PIV + FDIR)[None], S)[0] - wende(PIV[None], S)[0]
    e = SHOULDER - wende(PIV[None], S)[0]
    return float(np.degrees(np.arccos(np.clip(np.dot(d, e) / np.linalg.norm(d) / np.linalg.norm(e), -1, 1))))


def netze_fuer(S, rest=None, share=0.0):
    axe = wende(verts, S @ M)
    F = forearm_frame(S, R if rest is None else rest, share) if share else np.eye(4)
    return axe, wende(cuff[0], S @ M), wende(wende(fore[0], F), S @ M)


def bild(S, rest=None, share=0.0, stufe=4):
    axe, cu, fo = netze_fuer(S, rest, share)
    n = [(axe, ax[1], np.where(kf, 4, 1)), (cu, cuff[1], 2), (fo, fore[1], 5)] + [(v, f, 3) for v, f in pm]
    return raster(n, stufe), axe


def werte(S, rest=None, share=0.0, stufe=4):
    b, axe = bild(S, rest, share, stufe)
    allein = raster([(axe, ax[1][kf], 4)], stufe)
    p = projiziere(axe[kopf])
    q = projiziere(wende(wende(np.array([[0, 0, 0.0], [0, 0, 0.28]]), FAUST_IM_AERMEL), S @ M))
    d = q[1] - q[0]
    ys, xs = np.nonzero(b == 4)
    w = dict(mitte=p.mean(0).round().astype(int).tolist(), winkel=float(np.degrees(np.arctan2(d[0], -d[1]))),
             kopf=int((b == 4).sum()) * stufe * stufe, verdeckt=1 - (b == 4).sum() / max((allein == 4).sum(), 1),
             tief=int((ys.max() + 1) * stufe) if len(ys) else 999,
             stulpe=int((b == 2).sum()) * stufe * stufe, arm=int((b == 5).sum()) * stufe * stufe,
             knick=knick(S), reich=max(np.linalg.norm(axe, axis=1).max(), 0))
    return w


def waffe_regeln(S, stufe=2):
    """Art-Bible rules 1-5 as tools/waffenhaltung_pruefen.py measures them, but on the raster."""
    b, _ = bild(S, stufe=stufe)
    m = (b == 1) | (b == 4)
    ys, xs = np.nonzero(m)
    x = xs * stufe + stufe / 2
    y = ys * stufe + stufe / 2
    abstand_ = np.hypot(x - 427, y - 240).min()
    spalte = np.abs(x - 427).min()
    oben, unten = y.min(), y.max()
    u = y >= unten - 9
    o = y <= oben + 9
    achse = np.degrees(np.arctan2(x[o].mean() - x[u].mean(), y[u].mean() - y[o].mean()))
    breite = int((ys == 0).sum()) * stufe
    return dict(abstand=round(float(abstand_), 1), oben=int(oben - stufe / 2), breite=breite,
                spalte=round(float(spalte), 1), achse=round(float(achse), 1), flaeche=round(100 * m.mean(), 1),
                stulpe=int((b == 2).sum()) * stufe * stufe,
                reich=round(float(max(np.linalg.norm(v, axis=1).max() for v in netze_fuer(S)[:1])), 4))


OLD = dict(cock=(-5.135, 28.98, 6.169, 0.028, 0.003, 0.014, 1), wind=(-11.246, 52.086, 12.277, 0.02, -0.009, -0.003, 1),
           hit=(11.364, -32.013, 13.967, -0.05, 0.08, 0.028, 0.999), chit=(8.37, -46.874, 6.999, -0.046, 0.098, -0.032, 0.998))


# Richtung der Schneide in der Datei der Axt (vom Stiel zur breiten Klinge).
E = np.array([-0.867, 0.497, 0.0])
def schneide(key):
    """Screen direction of the blade's edge (0 up, 90 right), its share towards the far (z), its length in px."""
    S = pose(key)
    pts = wende(np.array([[0, 0, 0.24], [0, 0, 0.24] + 0.09 * E]), FAUST_IM_AERMEL)
    k = wende(pts, S @ M)
    p = projiziere(k)
    d = p[1] - p[0]
    w = np.degrees(np.arctan2(d[0], -d[1]))
    dz = (k[1, 2] - k[0, 2]) / np.linalg.norm(k[1] - k[0])
    return float(w), float(dz), float(np.linalg.norm(d))
