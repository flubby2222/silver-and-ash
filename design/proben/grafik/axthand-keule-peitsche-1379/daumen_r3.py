"""Runde 3 (#1379): Daumenbahn, die sichtbar um den Stiel greift und auf dem Zeigefinger endet.

Drei Glieder (CMC -> MCP -> IP -> Kuppe) in natuerlichen Handachsen. Der Daumen laeuft gegen die Drehrichtung der Finger:
vom Handgelenk (Winkel 90 Grad um den Stiel) ueber die Handflaechenseite (0 Grad) auf das Mittel-/Endglied des
Zeigefingers (etwa -55 Grad). Gesucht wird per Zufallssuche: Gliedlaengen wie DAUMEN_L, kein Glied im Stiel oder tief in
einem Finger, die Kuppe liegt auf dem Zeigefinger auf.

  blender -b -t 2 --factory-startup --python daumen_r3.py -- <ordner>     # schreibt daumen_r3_<art>.json
"""
import contextlib
import io
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import faust as F  # noqa: E402

NH, HB, bpy = F.NH, F.HB, F.bpy
GRIFF_R3 = {"club": -0.010, "whip": 0.006}            # Faustmitte auf der Waffenachse (nahe am Knauf)
DL = np.array((math.cos(math.radians(15)), math.sin(math.radians(15)), 0.0))     # Stiel in Handachsen
E1 = F.n_(np.array((0.0, 0.0, 1.0)) - DL * DL[2])      # Winkel 0: Handflaechenseite
E2 = np.cross(DL, E1)                                  # +90 Grad: Handgelenkseite
RAD = np.array(HB.DAUMEN_R)                           # CMC, MCP, IP, Kuppe
L = np.array(HB.DAUMEN_L)


def zyl(q):
    rel = q - F.GRIFF_LOKAL
    t = float(rel @ DL)
    p = rel - t * DL
    return t, float(np.linalg.norm(p)), math.degrees(math.atan2(float(p @ E2), float(p @ E1)))


def aus_zyl(t, rho, w):
    w = math.radians(w)
    return F.GRIFF_LOKAL + DL * t + (E1 * math.cos(w) + E2 * math.sin(w)) * rho


def finger_haltung(art, griff):
    with contextlib.redirect_stdout(io.StringIO()):
        welt, o2, d = F.lage(art, 15.0, 330.0, griff, True)[:3]
    skala = NH.datei_werte(art)[2]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wn, teil = F.WAFFEN[art]
    zs, rs = F.profil(F.laden(F.modelle(wn))[teil], skala)

    def abst(P):
        rel = np.atleast_2d(P) - o2
        t = rel @ d
        return np.linalg.norm(rel - np.outer(t, d), axis=1) - np.interp(griff + t * F.S, zs, rs) / F.S

    H = HB.anlegen(HB.haltung("faust"), abst, welt, finger=("zeige", "mittel", "ring", "klein"), luft=0.0015, fassung=F.FASSUNG)
    r_loc = float(np.interp(griff, zs, rs)) / F.S / F.K_HAND
    return H, r_loc


def proben(P, n=9):
    u = np.linspace(0, 1, n)[:, None]
    return np.concatenate([P[i] + (P[i + 1] - P[i]) * u for i in range(len(P) - 1)])


def suchen(H, r_loc, seed=3, schritte=9000):
    zeige = HB.finger_kette("zeige", H)[0]
    idx = proben(zeige, 15)
    idx_r = np.concatenate([np.linspace(HB.FINGER["zeige"][2][i], HB.FINGER["zeige"][2][i + 1], 15) for i in range(3)])
    andere = np.concatenate([proben(HB.finger_kette(n, H)[0], 9) for n in ("mittel", "ring")])
    cmc0 = np.array(HB.DAUMEN_CMC)
    ziel = (zeige[2] + zeige[3]) / 2                    # Mitte des Endglieds
    zt, zr, zw = zyl(ziel)
    r_ziel = zr + 0.0088 + RAD[3] - 0.003               # auf dem Finger aufliegend (3 mm ineinander)
    ziel = aus_zyl(zt + 0.006, r_ziel, zw)

    def kosten(x):
        cmc = cmc0 + x[:3]
        m, i, k = x[3:6], x[6:9], x[9:12]
        P = np.array((cmc, m, i, k))
        laengen = np.linalg.norm(np.diff(P, axis=0), axis=1)
        c = np.sum(((laengen - L) / 0.004) ** 2)
        c += np.sum((x[:3] / 0.008) ** 2)
        c += (np.linalg.norm(k - ziel) / 0.004) ** 2
        u = np.linspace(0, 1, 9)
        for s in range(3):
            Q = P[s] + (P[s + 1] - P[s]) * u[:, None]
            rq = RAD[s] + (RAD[s + 1] - RAD[s]) * u
            rel = Q - F.GRIFF_LOKAL
            tt = rel @ DL
            rho = np.linalg.norm(rel - np.outer(tt, DL), axis=1)
            frei = np.maximum(0, r_loc + rq - 0.002 - rho)          # nicht in den Stiel
            if s == 0:
                frei = frei * (u > 0.5)                           # der Ballen darf am Stiel liegen
            c += np.sum((frei / 0.002) ** 2)
            d = np.linalg.norm(Q[:, None] - idx[None], axis=2) - (rq[:, None] + idx_r[None]) + 0.0045
            c += np.sum((np.maximum(0, -d.min(1)) / 0.0025) ** 2) * (1.0 if s > 0 else 0.0)
            d2 = np.linalg.norm(Q[:, None] - andere[None], axis=2).min(1) - rq - 0.0095 + 0.0045
            c += np.sum((np.maximum(0, -d2) / 0.0025) ** 2) * (1.0 if s > 0 else 0.0)
        # Glieder biegen in eine Richtung (um den Stiel), nicht zurueck: Winkel um den Stiel faellt monoton
        w = [zyl(q)[2] for q in (m, i, k)]
        c += sum((max(0.0, w[j + 1] - w[j] + 20) / 20) ** 2 for j in range(2))
        for q in (m, i):
            c += (max(0.0, abs(zyl(q)[1] - (r_loc + 0.0150)) - 0.004) / 0.004) ** 2        # eng am Stiel
        # Daumen ueber dem Zeigefinger (Richtung Kopf), nicht dahinter
        c += (max(0.0, zt - zyl(i)[0]) / 0.004) ** 2 + (max(0.0, zt - zyl(m)[0]) / 0.006) ** 2
        for a, b in ((0, 1), (1, 2)):
            u1, u2 = F.n_(P[a + 1] - P[a]), F.n_(P[b + 1] - P[b])
            knick = math.degrees(math.acos(float(np.clip(u1 @ u2, -1, 1))))
            c += (max(0.0, knick - 75) / 15) ** 2
        return float(c)

    start = np.concatenate([np.zeros(3), aus_zyl(zt + 0.01, r_loc + 0.015, 75), aus_zyl(zt + 0.012, r_loc + 0.015, 10), ziel])
    rng = np.random.default_rng(seed)
    best, x = kosten(start), start
    for k in range(schritte):
        sg = 0.006 * (1 - k / schritte) + 0.0004
        v = x.copy()
        j = rng.integers(0, 4)
        v[j * 3:j * 3 + 3] += rng.normal(0, sg, 3)
        if np.abs(v[:3]).max() > 0.012:
            continue
        c = kosten(v)
        if c < best:
            best, x = c, v
    P = np.array((cmc0 + x[:3], x[3:6], x[6:9], x[9:12]))
    return P, best, ziel


def main():
    aus = sys.argv[sys.argv.index("--") + 1]
    for art, griff in GRIFF_R3.items():
        H, r_loc = finger_haltung(art, griff)
        P, c, ziel = min((suchen(H, r_loc, s) for s in (1, 2, 3)), key=lambda e: e[1])
        for q in P:
            print("DAUMEN", art, "t %.1f rho %.1f winkel %.0f" % (zyl(q)[0] * 1000, zyl(q)[1] * 1000, zyl(q)[2]),
                  (q * 1000).round(1).tolist())
        print("DAUMEN", art, "kosten", round(c, 1), "laengen_mm", (np.linalg.norm(np.diff(P, axis=0), axis=1) * 1000).round(1).tolist(),
              "kuppe_zum_ziel_mm", round(float(np.linalg.norm(P[3] - ziel)) * 1000, 1))
        json.dump({"griff": griff, "punkte": P.tolist()}, open(os.path.join(aus, "daumen_r3_%s.json" % art), "w"), indent=1)


if __name__ == "__main__":
    main()
