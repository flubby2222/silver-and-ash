"""Runde 3 zu #1103: Haltungen der Axt mit geknicktem Handgelenk, ihre Bildgrößen und die Suche danach.

Aufbau wie AxeSwingProbe.cs; Netze, Kamera und Bahn der Einheit kommen aus ../../runde2/skripte/bahn.py.
Schlüssel: (pitch, roll, yaw, x, y, z, maßstab, drall, beugen, seite), Winkel in Grad.
"""
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "runde2", "skripte"))
from bahn import *  # noqa: E402,F401,F403

cv = cuff[0]


def faust_xy(S):
    q = projiziere(wende(wende(np.array([[0, 0, -0.02], [0, 0, 0.02]]), FAUST_IM_AERMEL), S @ M))
    return q.mean(0)


def stiel_winkel(S):
    q = projiziere(wende(wende(np.array([[0, 0, 0.0], [0, 0, 0.28]]), FAUST_IM_AERMEL), S @ M))
    d = q[1] - q[0]
    return float(np.degrees(np.arctan2(d[0], -d[1])))


E = np.array([-0.867, 0.497, 0.0])


def schneide(S):
    pts = wende(np.array([[0, 0, 0.24], [0, 0, 0.24] + 0.09 * E]), FAUST_IM_AERMEL)
    k = wende(pts, S @ M)
    p = projiziere(k)
    d = p[1] - p[0]
    w = np.degrees(np.arctan2(d[0], -d[1]))
    dz = (k[1, 2] - k[0, 2]) / np.linalg.norm(k[1] - k[0])
    return float(w), float(dz)


PTRIS = np.concatenate([v[f] for v, f in pm])
_PBILD = {}
PIST = None


def fragmente(tris, marken, stufe):
    """tris: (n,3,3) im Kameraraum. Gibt Pixelnummern, 1/z und Marken."""
    b, h = 854 // stufe, 480 // stufe
    gut = np.all(tris[:, :, 2] >= NAHEBENE, axis=1)
    tris, marken = tris[gut], marken[gut]
    z = tris[:, :, 2]
    P = projiziere(tris.reshape(-1, 3)).reshape(-1, 3, 2) / stufe
    lo = np.maximum(np.floor(P.min(1)).astype(int), 0)
    hi = np.minimum(np.ceil(P.max(1)).astype(int), [b - 1, h - 1])
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    fl = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]
    ok = (lo[:, 0] <= hi[:, 0]) & (lo[:, 1] <= hi[:, 1]) & (np.abs(fl) > 1e-9)
    P, z, lo, hi, fl, marken = P[ok], z[ok], lo[ok], hi[ok], fl[ok], marken[ok]
    groesse = (hi - lo).max(1) + 1
    pix, tiefe, mk = [], [], []
    alt = 0
    for grenze in (3, 6, 12, 24, 48, 120):
        wahl = (groesse > alt) & (groesse <= grenze)
        alt = grenze
        if not wahl.any():
            continue
        ox, oy = np.meshgrid(np.arange(grenze), np.arange(grenze))
        ox, oy = ox.ravel(), oy.ravel()
        x = lo[wahl, 0, None] + ox
        y = lo[wahl, 1, None] + oy
        px, py = x + 0.5, y + 0.5
        Q = P[wahl]
        ax_, ay_ = Q[:, 0, 0, None], Q[:, 0, 1, None]
        bx_, by_ = Q[:, 1, 0, None], Q[:, 1, 1, None]
        cx_, cy_ = Q[:, 2, 0, None], Q[:, 2, 1, None]
        w0 = ((bx_ - px) * (cy_ - py) - (by_ - py) * (cx_ - px)) / fl[wahl, None]
        w1 = ((cx_ - px) * (ay_ - py) - (cy_ - py) * (ax_ - px)) / fl[wahl, None]
        w2 = 1 - w0 - w1
        innen = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (x <= hi[wahl, 0, None]) & (y <= hi[wahl, 1, None])
        t, k = np.nonzero(innen)
        zz = z[wahl]
        inv = w0[t, k] / zz[t, 0] + w1[t, k] / zz[t, 1] + w2[t, k] / zz[t, 2]
        pix.append(y[t, k] * b + x[t, k])
        tiefe.append(inv)
        mk.append(marken[wahl][t])
    if not pix:
        return np.zeros(0, int), np.zeros(0), np.zeros(0, int)
    return np.concatenate(pix), np.concatenate(tiefe), np.concatenate(mk)


def bild_schnell(teile, stufe):
    """teile: Liste (Dreiecke (n,3,3), Marken (n,)). Gibt Markenbild und 1/z."""
    b, h = 854 // stufe, 480 // stufe
    pix, inv, mk = fragmente(np.concatenate([t for t, _ in teile]), np.concatenate([m for _, m in teile]), stufe)
    ordnung = np.lexsort((inv, pix))
    pix, inv, mk = pix[ordnung], inv[ordnung], mk[ordnung]
    letzte = np.r_[pix[1:] != pix[:-1], True] if len(pix) else np.zeros(0, bool)
    bild_ = np.zeros(b * h, np.int16)
    tiefe = np.zeros(b * h)
    bild_[pix[letzte]] = mk[letzte]
    tiefe[pix[letzte]] = inv[letzte]
    return bild_.reshape(h, b), tiefe.reshape(h, b)


def pistolenbild(stufe):
    if stufe not in _PBILD:
        _PBILD[stufe] = bild_schnell([(PTRIS, np.full(len(PTRIS), 3))], stufe)
    return _PBILD[stufe]


def pist_maske(stufe):  # noqa: F811
    global PIST
    if PIST is None or PIST[0] != stufe:
        m = pistolenbild(stufe)[0] == 3
        g = m.copy()
        g[1:] |= m[:-1]
        g[:-1] |= m[1:]
        g[:, 1:] |= m[:, :-1]
        g[:, :-1] |= m[:, 1:]
        PIST = (stufe, g)
    return PIST[1]


# Das Handgelenk: Stulpe samt Ärmel drehen gegen die Faust, knapp innerhalb der Mündung.
GELENK = np.array([0.0, 0.0, -0.015])


def gelenk(wa, wb):
    return verschiebe(*(-GELENK)) @ dreh_x(wa) @ dreh_y(wb) @ verschiebe(*GELENK)


def voll(key):
    k = np.array(key, float)
    return k if len(k) == 10 else np.r_[k, 0.0, 0.0]


def netze(key):
    """Kameraraum: Axt mit Faust, Stulpe, Unterarm; dazu Einheit U und Stulpenmatrix S."""
    k = voll(key)
    U = pose(k[:8])
    S = gelenk(k[8], k[9]) @ U
    return wende(verts, U @ M), wende(cv, S @ M), wende(fore[0], S @ M), U, S


# Marken: 1 Stiel und Faust, 4 Axtkopf, 6 Blattfläche.
KM = np.where(kf, 4, 1)
FL = np.zeros(len(ax[1]), bool)


for _d in FLACH:
    FL[np.nonzero(np.all(ax[1] == _d, axis=1))[0]] = True
KM6 = np.where(FL, 6, KM)


ENDE = fore[0][np.argsort(np.linalg.norm(fore[0] - PIV, axis=1))[-12:]].mean(0)


def haft_z(U):
    q = wende(wende(np.array([[0, 0, 0.0], [0, 0, 0.28]]), FAUST_IM_AERMEL), U @ M)
    d = q[1] - q[0]
    return float(d[2] / np.linalg.norm(d))


def im_bild(ecken):
    p = projiziere(ecken)
    return (ecken[:, 2] >= NAHEBENE) & (p[:, 0] >= 0) & (p[:, 0] <= 854) & (p[:, 1] >= 0) & (p[:, 1] <= 480)


def messen(key, stufe=6):  # noqa: F811
    axe, cu, fo, U, S = netze(key)
    allein, t_a = bild_schnell([(axe[ax[1]], KM6), (cu[cuff[1]], np.full(len(cuff[1]), 2)),
                                (fo[fore[1]], np.full(len(fore[1]), 5))], stufe)
    pb, t_p = pistolenbild(stufe)
    b = np.where(t_p > t_a, pb, allein)
    p = projiziere(axe[kopf])
    ys, xs = np.nonzero(b == 2)
    ober = ys * stufe < 440
    fx = faust_xy(U)
    if len(ys):
        # wie messen.py: Mitte aller Stulpenpunkte im Bild, auch hinter der Leiste
        c = np.array([xs.mean() * stufe, ys.mean() * stufe])
        d = fx - c
        arm = float(np.degrees(np.arctan2(-d[1], d[0])))
        cx = float(c[0])
    else:
        arm, cx = -90.0, 0.0
    w, dz = schneide(U)
    return dict(flach=int((b == 6).sum()) * stufe * stufe, haftz=haft_z(U), mitte=p.mean(0), lo=p.min(0), hi=p.max(0),
                kopf=int(((b == 4) | (b == 6)).sum()) * stufe * stufe,
                ueber_pistole=int(((allein > 0) & pist_maske(stufe)).sum()) * stufe * stufe,
                stulpe=int((b == 2).sum()) * stufe * stufe, stulpe_oben=int(ober.sum()) * stufe * stufe,
                arm=arm, stulpe_x=cx, faust=fx, winkel=stiel_winkel(U), schneide=w, dz=float(dz), knick=knick(S),
                reich=float(max(np.linalg.norm(axe, axis=1).max(), np.linalg.norm(cu, axis=1).max())),
                nah=float(min(axe[:, 2].min(), cu[:, 2].min())),
                ende=bool(im_bild(wende(ENDE[None], S @ M))[0]))


def wd(a, b):
    return (a - b + 180) % 360 - 180


def zeile(m):
    return ("kopf %s %d px tief %d  faust %s  stiel %.0f  arm %.0f  stulpe %d/%d  pist %d  schneide %.0f/%.2f  knick %.0f  "
            "reich %.3f  nah %.3f  flach %d  haftz %.2f" % (m["mitte"].round().astype(int).tolist(), m["kopf"], m["hi"][1], m["faust"].round().astype(int).tolist(),
                                      m["winkel"], m["arm"], m["stulpe_oben"], m["stulpe"], m["ueber_pistole"], m["schneide"], m["dz"],
                                      m["knick"], m["reich"], m["nah"], m["flach"], m["haftz"]))


def kosten(key, t, teile=False):  # noqa: F811
    key = voll(key)
    m = messen(key, t.get("stufe", 8))
    f = {}
    f["mitte"] = float(np.sum(((m["mitte"] - np.array(t["mitte"])) / np.array(t.get("tol", [25, 16]))) ** 2))
    f["kopf"] = (max(0, t["kopf"] - m["kopf"]) / 900.0) ** 2
    f["pist"] = (m["ueber_pistole"] / 300.0) ** 2
    f["arm"] = (max(0, t["arm"] - m["arm"]) / 3.0) ** 2 + (max(0, m["arm"] - t.get("armmax", 65)) / 5.0) ** 2
    f["faust"] = (max(0, m["faust"][1] - t.get("faust", 400)) / 8.0) ** 2
    f["stulpe"] = (max(0, t.get("stulpe", 9000) - m["stulpe_oben"]) / 1500.0) ** 2
    f["gross"] = (max(0, m["stulpe"] - t.get("gross", 24000)) / 2500.0) ** 2
    f["winkel"] = (max(0, abs(wd(m["winkel"], t.get("winkel", 45))) - t.get("wtol", 15)) / 6.0) ** 2
    f["schneide"] = (max(0, abs(wd(m["schneide"], t.get("schneide", 140))) - 20) / 10.0) ** 2 + (max(0, 0.4 - m["dz"]) / 0.12) ** 2
    f["knick"] = (max(0, m["knick"] - t.get("knick", 40)) / 5.0) ** 2
    f["reich"] = (max(0, m["reich"] - t.get("reich", 0.285)) / 0.004) ** 2
    f["nah"] = (max(0, t.get("nahmin", 0.035) - m["nah"]) / 0.006) ** 2
    f["ende"] = 30.0 if m["ende"] else 0.0
    f["flach"] = (max(0, t.get("flach", 0) - m["flach"]) / 600.0) ** 2
    f["haftz"] = (max(0, t.get("haftz", -1.0) - m["haftz"]) / 0.08) ** 2
    if "von" in t:
        d = (key - voll(t["von"])) / np.array([10, 10, 10, 0.03, 0.03, 0.03, 0.05, 14, 12, 12])
        f["von"] = t.get("vongewicht", 0.3) * float(np.sum(d ** 2))
    pitch, roll, yaw, x, y, z, k, tw, wa, wb = key
    f["hand"] = (wa / 28) ** 2 + (wb / 28) ** 2 + (max(0, abs(wa) - 35) / 3) ** 2 + (max(0, abs(wb) - 35) / 3) ** 2
    f["reg"] = 0.3 * ((pitch / 60) ** 2 + (roll / 90) ** 2 + (yaw / 60) ** 2 + (x / 0.15) ** 2 + (y / 0.12) ** 2
                      + (z / 0.10) ** 2 + ((k - 1) / 0.15) ** 2 + (tw / 120) ** 2)
    if teile:
        return {n: round(float(v), 1) for n, v in f.items() if v > 0.05}
    return float(sum(f.values()))


SIG = np.array([8, 8, 8, 0.02, 0.02, 0.02, 0.03, 16, 9, 9])
STREU = np.array([18, 25, 20, 0.04, 0.04, 0.03, 0.05, 45, 20, 20])


def suche(t, start, seed, n=1500, streu=None):  # noqa: F811
    rng = np.random.default_rng(seed)
    best = voll(start) + (rng.normal(0, 1, 10) * (STREU if streu is None else streu) if seed else 0)
    fb = kosten(best, t)
    for i in range(n):
        frac = 1 - i / n
        c = best + rng.normal(0, 1, 10) * SIG * (0.12 + frac) * (rng.random(10) < 0.4)
        fc = kosten(c, t)
        if fc < fb:
            best, fb = c, fc
    return best, fb
