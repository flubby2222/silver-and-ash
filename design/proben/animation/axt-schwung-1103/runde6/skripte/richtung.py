"""Misst die Richtung eines Hiebs: richtung.py <haltungen.json> [name]
Alles im Kameraraum (x rechts, y oben, z vom Auge weg), ohne das Schrumpfen k: So groß und so weit weg, wie man es sieht.
Weg von der höchsten Stelle des Ausholens (Tick 4,2) bis zum Treffer (8,4), Zentimeter; Winkel in Grad."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "runde5", "skripte"))
from hieb5 import h, lies  # noqa: E402


def punkte(p):
    p = np.array(p, float)
    p[10] = 1.0
    stiel, schneide, _ = h.achsen(*p[3:7])
    K = h.wende(h.verts[h.kopf], h.einheit(p)[0])
    return K.mean(0), p[:3].copy(), stiel, schneide, K


def messen(v, g):
    start = h.lerp(h.RUHE, v["halten"], g)
    b = lambda t: punkte(h.bahn(v, t, start, g))
    a, z = b(4.2), b(8.39)
    w = dict(kopf=(z[0] - a[0]) * 100, faust=(z[1] - a[1]) * 100, schneide=z[3], stiel=z[2])
    n = np.cross(a[2], z[2])
    n /= np.linalg.norm(n)
    w["ebene"] = np.degrees(np.arcsin(abs(n[1])))                       # 0 = Schlagebene senkrecht
    w["dreh"] = np.degrees(np.arctan2(-n[2], n[0])) if n[0] > 0 else np.degrees(np.arctan2(n[2], -n[0]))
    w["bild"] = h.projiziere(z[4]).mean(0), h.projiziere(a[4]).mean(0)
    return w


def zeige(name, v):
    for art, g in (("schnell", 0.0), ("geladen", 1.0)):
        w = messen(v, g)
        k, f, s, st = w["kopf"], w["faust"], w["schneide"], w["stiel"]
        print(f"{name} {art}: Kopf rechts {k[0]:.1f} hoch {k[1]:.1f} vor {k[2]:.1f} | Faust rechts {f[0]:.1f} hoch {f[1]:.1f} vor {f[2]:.1f}"
              f" | Kopfweg zur Blickrichtung {np.degrees(np.arctan2(k[0], k[2])):.0f} Grad nach innen"
              f" | Schneide rechts {s[0]:.2f} hoch {s[1]:.2f} vor {s[2]:.2f} = {np.degrees(np.arctan2(s[0], s[2])):.0f} Grad nach rechts, "
              f"{np.degrees(np.arcsin(-s[1])):.0f} nach unten"
              f" | Stiel rechts {st[0]:.2f} hoch {st[1]:.2f} vor {st[2]:.2f} | Schlagebene {w['dreh']:.0f} Grad gedreht, {w['ebene']:.0f} gekippt"
              f" | Kopf im Bild {w['bild'][1].round()} -> {w['bild'][0].round()}")


if __name__ == "__main__":
    for name, v in lies(sys.argv[1]).items():
        if len(sys.argv) < 3 or name in sys.argv[2].split(","):
            zeige(name, v)
