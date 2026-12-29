"""Haltungen der Klinge im Kameraraum des Spiels (x rechts, y oben, z vorn; Meter vor der Verkleinerung zum Auge) fuer #1583.

Klinge, Hand und Aermel sind ein starres Stueck. Eine Haltung sagt: ort = Mitte des Griffs in der Faust, spitze = Richtung der Klinge,
arm = Richtung Ellbogen -> Hand (legt nur die Drehung um die Klinge fest; der Winkel zwischen beiden steckt im Modell).
Matrizen: Zeilenvektoren, Datei -> Kamera, Determinante -1 (die Kamera spiegelt x).
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from tabelle import TICKS, TREFFER, px, ver                    # noqa: E402,F401

FAUST = np.array([0.0, 0.0, -0.042])                            # Punkt der Datei, der auf `ort` liegt
SCHRUMPF = 0.5 * 0.77


def n(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def matrix(ort, spitze, arm):
    z = n(spitze); a = np.asarray(arm, float); x = n(a - (a @ z) * z)
    m = np.eye(4); m[:3, :3] = np.stack([x, -np.cross(z, x), z]); m[3, :3] = np.asarray(ort, float) - FAUST @ m[:3, :3]
    return m


def quat(R):
    """Drehung der gespiegelten Matrix als Quaternion (Spiegelung an y abgetrennt)."""
    R = np.diag([1.0, -1.0, 1.0]) @ R
    K = np.array([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0],
                  [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0],
                  [R[1, 2] - R[2, 1], R[2, 0] - R[0, 2], R[0, 1] - R[1, 0], R.trace()]]) / 3
    w, v = np.linalg.eigh(K, "L")
    return v[:, -1]


def dreh(q):
    x, y, z, w = q / np.linalg.norm(q)
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w)], [2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w)],
                  [2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y)]])
    return np.diag([1.0, -1.0, 1.0]) @ R


def slerp(a, b, t):
    c = a @ b
    if c < 0: b, c = -b, -c
    w = np.arccos(min(c, 1.0))
    return a if w < 1e-6 else (np.sin((1 - t) * w) * a + np.sin(t * w) * b) / np.sin(w)


class H:
    """Eine Haltung: Ort der Faust und Drehung."""
    def __init__(s, ort, q): s.ort, s.q = np.asarray(ort, float), q

    @classmethod
    def aus(c, d): return c(d["ort"], quat(matrix(d["ort"], d["spitze"], d["arm"])[:3, :3]))

    def zu(s, o, t, u=None): return H(s.ort + (o.ort - s.ort) * t, slerp(s.q, o.q, t if u is None else u))

    def m(s):
        m = np.eye(4); m[:3, :3] = dreh(s.q); m[3, :3] = s.ort - FAUST @ m[:3, :3]
        return m


V = {"weich": lambda u: u * u * (3 - 2 * u), "aus": lambda u: 1 - (1 - u) ** 2, "aus3": lambda u: 1 - (1 - u) ** 3, "linear": lambda u: u}


def verlauf(name, u):
    u = min(max(u, 0.0), 1.0)
    return V[name](u) if name in V else u ** float(name)


def lies(pfad):
    with open(pfad, encoding="utf8") as f: roh = json.load(f)
    aus = {}
    for name, v in roh.items():
        w = dict(ruhe=H.aus(v["ruhe"]), geladen=H.aus(v["geladen"]), weg=[H.aus(x) for x in v.get("ladeweg", [])])
        for art in ("schnell", "stoss"): w[art] = [(s["bis"], s.get("ort_v", "weich"), s.get("dreh_v", s.get("ort_v", "weich")), H.aus(s)) for s in v[art]]
        aus[name] = w
    return aus


def lade(v, windup):
    """Haltung beim Ausholen, windup 0..1 wie im Spiel (schon geglaettet); ladeweg = Zwischenhaltungen in gleichem Abstand."""
    k = [v["ruhe"], *v["weg"], v["geladen"]]; x = min(max(windup, 0.0), 1.0) * (len(k) - 1); i = min(int(x), len(k) - 2)
    if len(k) == 2: return k[0].zu(k[1], x)
    # weicher Bogen durch die Zwischenhaltungen (de Casteljau)
    t = min(max(windup, 0.0), 1.0)
    while len(k) > 1: k = [a.zu(b, t) for a, b in zip(k, k[1:])]
    return k[0]


def schwung(v, tick, start, geladen):
    """Haltung im Stoss beim Tick; start = Haltung beim Loslassen, geladen 0..1 mischt schnellen und aufgeladenen Stoss."""
    if tick >= TICKS: return v["ruhe"]
    vor, t0 = start, 0.0
    for a, b in zip(v["schnell"], v["stoss"]):
        bis = a[0] + (b[0] - a[0]) * geladen; ziel = a[3].zu(b[3], geladen)
        if tick < bis:
            u = (tick - t0) / (bis - t0)
            w = b if geladen > 0.5 else a
            return vor.zu(ziel, verlauf(w[1], u), verlauf(w[2], u))
        vor, t0 = ziel, bis
    u = verlauf("weich", (tick - t0) / (TICKS - t0))
    return vor.zu(v["ruhe"], u)
