"""Erzeugt haltungen.json der Runde 5. Im Treffer ist der Ort des Axtkopfs vorgegeben (derselbe wie in Runde 4, 3 cm
weiter vorn), der Ort der Faust folgt daraus: So bleibt die Schneide beim Stecken und Hebeln genau an einer Stelle.
Aufruf (Blenders Python): python -X utf8 -I mach.py"""
import json
import os
import sys

import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hieb5 import HIER, h

ALT = h.lies(os.path.join(HIER, "..", "..", "runde4", "skripte", "haltungen.json"))["spalter"]
KNICK, ARM, SCHULTER = (25.0, 44.0), (20.0, 34.0), (-0.45, -0.55, -0.15)
h.KNICK, h.ARM_BIEGUNG, h.SCHULTER = KNICK, ARM, np.array(SCHULTER)
VOR = np.array([0.0, 0.01, 0.03])


def kopf(k):
    k = np.array(k, float)
    k[10] = 1.0
    return h.wende(h.verts[h.kopf], h.einheit(k)[0]).mean(0)


def frei(x, y, z, nick, neig, gier, drall, ex, ey, ez, k):
    return np.array([x, y, z, nick, neig, gier, drall, ex, ey, ez, k, 0.0])


def fest(ziel, nick, neig, gier, drall, ex=-0.45, ey=-0.36, ez=0.10, k=0.80):
    p = frei(0, 0, 0, nick, neig, gier, drall, ex, ey, ez, k)
    p[:3] += ziel - kopf(p)
    return p


def satz(liste):
    return [dict(bis=b, ort=o, winkel=w, **{f: round(float(x), 4) for f, x in zip(h.FELDER, p)}) for b, o, w, p in liste]


def folge(hoch, treffer, biss, tief, aus="aus"):
    """hoch: ausgeholt; treffer, biss: Orte des Kopfs; tief: Zuschlag auf den Stielwinkel der geladenen Fassung."""
    t = tief
    return satz([
        (4.2, aus, aus, hoch),
        (8.4, "1.6", "2.2", fest(treffer, 56 + t, -18, 31, 28)),
        (9.8, "aus", "aus", fest(biss, 67 + t, -20, 31, 30)),          # beißt sich fest
        (10.9, "weich", "weich", fest(biss, 62.5 + t, -20, 31, 30)),   # der Stiel federt, der Kopf steht
        (12.0, "weich", "weich", fest(biss, 66 + t, -20, 31, 30)),
        (15.6, "1.5", "1.5", fest(biss + [-.004, .004, -.004], 78 + t, -15, 33, 26, ey=-0.33)),   # hebelt, Kopf sitzt noch
        (17.3, "aus3", "aus3", frei(-.140, -.105, .285, 27, -13, 24, 20, -.27, -.23, -.08, .86)),  # Ruck: frei
        (19.6, "weich", "weich", frei(-.146, -.128, .300, 36, -10, 20, 22, -.24, -.20, -.10, .88)),  # fängt das Gewicht
        (27.0, "weich", "weich", frei(-.160, -.118, .314, 9, -3, 4, 29, -.25, -.17, -.07, 1)),
    ])


A = {t: ALT[t] for t in ("schnell", "geladen")}
aus = {"spalter5": {
    "gelenk": dict(knick=KNICK, arm=ARM, schulter=SCHULTER),
    "halten": {f: round(float(x), 4) for f, x in zip(h.FELDER, frei(-.160, -.082, .315, -14, -10, 18, 14, -.21, -.24, -.15, .85))},
    "schnell": folge(frei(-.152, -.060, .315, -9, -10, 22, 14, -.14, -.20, -.22, .85),
                     kopf(A["schnell"][1][3]) + VOR, kopf(A["schnell"][2][3]) + VOR, 0),
    "geladen": folge(frei(-.162, -.080, .305, -21, -10, 17, 14, -.14, -.20, -.22, .85),
                     kopf(A["geladen"][1][3]) + VOR, kopf(A["geladen"][2][3]) + VOR, 4),
}}
with open(os.path.join(HIER, "haltungen.json"), "w", encoding="utf-8", newline="\n") as f:
    f.write(json.dumps(aus, indent=1))
