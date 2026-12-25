"""Daumen um einen Stiel legen (Runde 9, #1064).

Der Daumen wird als geplante Bahn (`daumen_bahn`-Form: Punkte CMC, MCP, IP, Kuppe plus Polsterrichtung) rund um einen Stiel
gelegt, wie die Faust um einen Hammerstiel: vom Sattelgelenk ueber den Stiel, auf der anderen Seite nach unten, die Kuppe
auf oder neben Zeige-/Mittelfinger. Alles in lokalen Handachsen und Metern (wie hand_bausteine).

    from daumen_stiel import daumen_um_stiel
    H, bericht = daumen_um_stiel(H, o_lokal, d_lokal, r_stiel_lokal, cam=auge_lokal)
"""
import copy
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hand_bausteine as HB  # noqa: E402


def daumen_um_stiel(h, o, d, r_stiel, cam=None, laenge_max=1.15, cmc_max=0.020, versuche=160, seed=7, spalt=0.0010,
                    umfang_ziel=120.0, knick_max=(65.0, 80.0), knick_min=18.0, kamera_gewicht=0.0006, x_min=(0.020, 0.026, 0.026), ring_streu=0.006,
                    protokoll=None):
    """Liefert (Haltung mit "daumen_bahn", Bericht). Sattelgelenk um bis `cmc_max` versetzbar, Glieder bis `laenge_max`
    (Faktor) laenger, beide Gelenke gebeugt (knick_min bis knick_max Grad), Glieder 2 und 3 liegen mit `spalt` am Stiel,
    der Bogen ueberdeckt mindestens `umfang_ziel` Grad. cam (lokal): die Bogenmitte soll zum Auge zeigen. x_min: kleinste
    lokale x-Lage (Daumenseite) von MCP, IP und Kuppe, damit der Daumen auf der Zeigefingerseite bleibt."""
    rng = np.random.default_rng(seed)
    o = np.asarray(o, float)
    d = HB._n(d)
    ref_e = HB._n(np.cross(d, (0.0, 0.0, 1.0)))
    if cam is not None:
        v = np.asarray(cam, float) - o
        ref_e = HB._n(v - d * (v @ d))
    ref_f = HB._n(np.cross(d, ref_e))
    fing = [(HB.finger_kette(f, h)[0], HB.FINGER[f][2]) for f in ("zeige", "mittel", "ring")]
    mr = HB.mittelhand(h, "key")
    hand = []
    for a, b in zip(mr[:-1], mr[1:]):
        for t in (0.0, 0.5):
            hand.extend(map(tuple, a * (1 - t) + b * t))
    hand.extend(map(tuple, mr[-1]))
    hand = np.array(hand)
    L0 = np.array(HB.DAUMEN_L)
    tt = np.linspace(0.0, 1.0, 9)

    def kette(p):
        pts = [HB.DAUMEN_CMC + p[0:3]]
        ts = []
        for k in range(3):
            a, e = p[3 + 2 * k], p[4 + 2 * k]
            t = np.array((math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)))
            ts.append(t)
            pts.append(pts[-1] + t * L0[k] * p[9])
        return np.array(pts), ts

    def achsabstand(P):
        rel = P - o
        return np.linalg.norm(rel - np.outer(rel @ d, d), axis=1)

    def proben(pts):
        S, R, J = [], [], []
        for j in range(3):
            for t in tt:
                S.append(pts[j] * (1 - t) + pts[j + 1] * t)
                R.append(HB.DAUMEN_R[j] * (1 - t) + HB.DAUMEN_R[j + 1] * t)
                J.append(j)
        return np.array(S), np.array(R), np.array(J)

    def seg_dist(P, a, b):
        ab = b - a
        t = np.clip(((P - a) @ ab) / (ab @ ab), 0.0, 1.0)
        return np.linalg.norm(P - (a + np.outer(t, ab)), axis=1)

    def winkel(S):
        rel = S - o
        q = rel - np.outer(rel @ d, d)
        w = np.unwrap(np.arctan2(q @ ref_f, q @ ref_e))
        return math.degrees(abs(w[-1] - w[len(S) // 3])), w

    def auswerten(p):
        pts, ts = kette(p)
        S, R, J = proben(pts)
        return pts, ts, S, R, J, achsabstand(S) - r_stiel - R

    def q2(x):
        return float(np.sum(np.maximum(0.0, x) ** 2)) * 1e6        # Quadrat in mm^2

    def kosten(p):
        pts, ts, S, R, J, lucke = auswerten(p)
        k = 40.0 * q2(0.0004 - lucke)                              # nicht in den Stiel
        for j in (1, 2):                                           # greifende Glieder liegen am Stiel
            g = float(np.min(lucke[J == j]))
            k += 4.0 * q2(g - spalt)
        k += 1.0 * q2(float(np.min(lucke[J == 0])) - 0.006)
        for j in range(2):                                         # sichtbare Beugung in beiden Gelenken
            w = math.degrees(math.acos(float(np.clip(ts[j] @ ts[j + 1], -1, 1))))
            k += 0.02 * (max(0.0, w - knick_max[j]) ** 2 + max(0.0, knick_min - w) ** 2)
        um, w = winkel(S)
        k += 0.02 * max(0.0, umfang_ziel - um) ** 2
        for pts_f, rad_f in fing:                                  # Finger nicht durchdringen
            for a, b, ra, rb in zip(pts_f[:-1], pts_f[1:], rad_f[:-1], rad_f[1:]):
                k += 40.0 * q2(0.0004 - (seg_dist(S, a, b) - R - 0.5 * (ra + rb)))
        for j in range(3):
            k += 5.0 * q2(x_min[j] - pts[j + 1][0])
        ax = (pts[1:] - o) @ d                                     # die Glieder liegen in einem Ring um den Stiel
        k += 8.0 * (q2(abs(ax[1] - ax[0]) - ring_streu) + q2(abs(ax[2] - ax[1]) - ring_streu))
        gt = 1e9                                                   # Kuppe liegt auf dem Zeigefinger
        for pts_f, rad_f in fing[:1]:
            for a, b, ra, rb in zip(pts_f[:-1], pts_f[1:], rad_f[:-1], rad_f[1:]):
                gt = min(gt, float(seg_dist(pts[-1][None], a, b)[0]) - HB.DAUMEN_R[-1] - 0.5 * (ra + rb))
        k += 0.3 * q2(gt - 0.001)
        dh = np.min(np.linalg.norm(S[:, None, :] - hand[None, :, :], axis=2), axis=1)
        k += 20.0 * q2(0.7 * R - dh)                               # nicht in die Mittelhand
        k += 5.0 * q2(float(np.linalg.norm(p[0:3])) - cmc_max)
        k += 0.01 * float(np.linalg.norm(p[0:3])) * 1e3 + 20.0 * (p[9] - 1.0) ** 2
        if cam is not None:
            k += kamera_gewicht * float(np.degrees(w[len(S) // 2])) ** 2
        return k

    grenzen = [(-cmc_max, cmc_max)] * 3 + [(-math.pi, math.pi), (-math.pi / 2, math.pi / 2)] * 3 + [(1.0, laenge_max)]
    best, bk = None, 1e18
    for _ in range(versuche):
        p = np.concatenate([rng.uniform(-cmc_max, cmc_max, 3), rng.uniform(-math.pi, math.pi, 1), rng.uniform(-1.0, 1.0, 1),
                            rng.uniform(-math.pi, math.pi, 1), rng.uniform(-1.0, 1.0, 1),
                            rng.uniform(-math.pi, math.pi, 1), rng.uniform(-1.0, 1.0, 1), rng.uniform(1.0, laenge_max, 1)])
        k = kosten(p)
        for st in (0.30, 0.15, 0.08, 0.04, 0.02, 0.01, 0.005):
            for _ in range(40):
                besser = False
                for i in range(10):
                    sc = 0.0025 * st / 0.04 if i < 3 else (0.2 * st if i == 9 else st)
                    for sg in (1, -1):
                        q = p.copy()
                        q[i] = float(np.clip(q[i] + sg * sc, *grenzen[i]))
                        kq = kosten(q)
                        if kq < k - 1e-9:
                            p, k, besser = q, kq, True
                if not besser:
                    break
        if k < bk:
            best, bk = p, k
    pts, ts, S, R, J, lucke = auswerten(best)
    um, w = winkel(S)
    pol = HB._n(o - pts[2] - d * ((o - pts[2]) @ d))
    hh = copy.deepcopy(h)
    hh["daumen_bahn"] = (np.array(pts), pol)
    rep = {"kosten": round(bk, 2), "cmc_versatz_mm": np.round(best[0:3] * 1000, 1).tolist(),
           "laengenfaktor": round(float(best[9]), 3),
           "luecke_mm_lokal_je_glied": [round(float(np.min(lucke[J == j])) * 1000, 1) for j in range(3)],
           "umfang_grad": round(um, 0), "bogenmitte_grad": round(float(np.degrees(w[len(S) // 2])), 0),
           "knick_grad": [round(math.degrees(math.acos(float(np.clip(ts[j] @ ts[j + 1], -1, 1)))), 0) for j in range(2)],
           "punkte_mm": np.round(pts * 1000, 1).tolist()}
    if protokoll is not None:
        protokoll.append(rep)
    return hh, rep
