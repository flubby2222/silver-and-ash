"""Haltungsrechnung ohne Blender: Handachsen, Manschette, Unterarm, Handgelenkwinkel, Stoss-Schluesselhaltungen (#977 Runde 3)."""
import math
import os
import sys
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "vorlage"))
import haltung_klinge as hk  # noqa: E402

GRIFF = np.array(hk.GRIP)
SCHULTER = np.array(hk.SHOULDER)
KEYS = ("roll", "kipp", "gier", "sx", "sy", "sz")
NEUT = float(os.environ.get("KH_NEUT", "0"))      # Griffneigung der Hand: Winkel Handachse - Griffachse (Daumen oben, Degen-Griff)
K_EFF = float(os.environ.get("KH_K", "0.55")) * 1.8
ZC = float(os.environ.get("KH_ZC", "-0.050"))       # Mitte der Faust am Griff (Dateiraum)
SPITZE = np.array((0.0, 0.0, 0.3042))
Z = np.array((0.0, 0.0, 1.0))


def n_(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def matrix(p):
    return np.array(hk.haltung(dict(zip(KEYS, p))))


def ruhe():
    return [20.0, 0, 0, 0, 0, 0]


TH = math.radians(float(os.environ.get("KH_TH", "64")))     # Winkel Handachse - Griffachse (Optimum aus tmp/t3.py)
PH = math.radians(float(os.environ.get("KH_PH", "84")))     # Richtung der Handachse um den Griff


def hand_rahmen(th, ph):
    d = np.array((math.cos(ph), math.sin(ph), 0.0))
    Y = math.cos(th) * Z + math.sin(th) * d
    X = n_(Z - (Z @ Y) * Y)
    return X, Y, np.cross(X, Y)


def handachsen(f=None):
    """Hand-Achsen im Dateiraum (x Daumenseite, y Finger, z Handflaeche) und Handgelenk W (K_EFF, ZC in Dateiraum-Einheiten)."""
    X, Y, Zh = hand_rahmen(TH, PH)
    pg = np.array((0.0, 0.065, 0.05)) * K_EFF
    off = X * pg[0] + Y * pg[1] + Zh * pg[2]
    W = np.array((-off[0], -off[1], ZC - off[2]))
    return X, Y, Zh, W, Y


def schulter_datei(p):
    m = matrix(p)
    return (SCHULTER - m[3, :3]) @ m[:3, :3].T


def spitze_px(p):
    m = matrix(p)
    t = SPITZE @ m[:3, :3] + m[3, :3]
    return hk.proj(tuple(t)), t


def winkel(p, X, Y, Zh, piv):
    """Handgelenk: Unterarmachse (zur Hand) gegen die Handachse; seitlich (um Handflaeche) und Beugung (um Daumenachse)."""
    d = n_(schulter_datei(p) - piv)          # Drehpunkt -> Schulter
    a = -d
    lat = math.degrees(math.atan2(a @ X, a @ Y))
    fl = math.degrees(math.atan2(a @ Zh, a @ Y))
    ges = math.degrees(math.acos(np.clip(a @ Y, -1, 1)))
    return lat, fl, ges


def tabelle():
    rows = []
    for l in open(os.path.join(HIER, "..", "tabelle-A3.csv")):
        l = l.strip()
        if not l or l[0].isalpha():
            continue
        rows.append([float(x) for x in l.split(",")])
    return np.array(rows)


# ---- Manschette und Unterarm aus blade_hand.glb (Dateiraum der Datei, unveraendert) ----
M_ORIG = np.array((0.0, 0.0, -0.0054))               # Mitte des Manschettenmunds
A_C = n_(M_ORIG - np.array((0.05, -0.04, -0.16)))     # Achse der Manschette (hinten -> Mund)
PIV_ORIG = np.array((0.063, -0.036, -0.126))         # Drehpunkt des Unterarms
ARM_RICHTUNG = n_((0.03, -0.91, -0.41))              # Unterarm im Original: Drehpunkt -> Ellbogenseite (grob; genau aus den Punkten)
MUND_VOR = 0.016                                      # Mund liegt so weit vor dem Beginn des Handschuhschafts


def dreh_zeile(von, nach):
    a, b = n_(von), n_(nach)
    c = float(a @ b)
    if c < -0.9999:
        q = n_(np.cross(a, (1, 0, 0) if abs(a[0]) < 0.9 else (0, 1, 0)))
        return 2 * np.outer(q, q) - np.eye(3)
    v = np.cross(a, b)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return (np.eye(3) + K + K @ K / (1 + c)).T


def manschette_rahmen():
    X, Y, Zh, W, _ = handachsen()
    M = W - Y * MUND_VOR
    Rc = dreh_zeile(A_C, Y)
    piv = M + (PIV_ORIG - M_ORIG) @ Rc
    return dict(X=X, Y=Y, Z=Zh, W=W, M=M, Rc=Rc, piv=piv)


def finden(ziel_px=(427.0, 250.0), roll=8.0, shift=(0, 0, 0), start=(0.0, 0.0)):
    """kipp, gier so, dass die Spitze bei ziel_px liegt (Newton, Differenzen)."""
    k = np.array(start, float)
    for _ in range(30):
        def f(k):
            px, _ = spitze_px([roll, k[0], k[1], *shift])
            if px is None:
                return np.array((1e4, 1e4))
            return np.array(px) - np.array(ziel_px)
        r = f(k)
        if np.linalg.norm(r) < 0.05:
            break
        J = np.zeros((2, 2))
        for j in range(2):
            d = np.zeros(2); d[j] = 0.05
            J[:, j] = (f(k + d) - r) / 0.05
        try:
            k = k - np.clip(np.linalg.solve(J, r), -10, 10)
        except np.linalg.LinAlgError:
            return np.array((99.0, 99.0))
    return k


def angepasste_tabelle(ziel=(427.0, 255.0), dsy=0.0, dsz=0.0):
    """A3 mit gleichem Zeitverlauf; Kipp, Gier (und auf Wunsch sy, sz) werden mit dem Fortschritt des Stosses (sz) verschoben,
    so dass die Spitze bei Tick 8 am Ziel liegt."""
    t = tabelle().copy()
    w = np.clip(t[:, 5] / t[80, 5], 0, 1.0)
    t[:, 4] += w * dsy
    t[:, 5] += w * dsz
    k = finden(ziel, t[80, 0], tuple(t[80, 3:]), start=(t[80, 1], t[80, 2]))
    t[:, 1:3] += w[:, None] * (k - t[80, 1:3])
    return t
