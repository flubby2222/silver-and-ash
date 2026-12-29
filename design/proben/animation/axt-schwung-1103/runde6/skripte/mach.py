"""Erzeugt haltungen.json der Runde 6: derselbe Ablauf wie Runde 5, aber nach vorn vom Spieler weg.
Vorgegeben ist wie in Runde 5 der Ort des Axtkopfs, die Faust folgt daraus. Die Schlagebene steht
fast parallel zum Blick; damit der gerade Weg trotzdem im Gegner am Fadenkreuz endet, holt die Faust 2 bis 3 cm weiter
rechts aus. leer_* ist der Hieb ohne Treffer.
Aufruf (Blenders Python): python -X utf8 -I mach.py [ziel.json]"""
import json
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "runde5", "skripte"))
from hieb5 import h  # noqa: E402

KNICK, ARM, SCHULTER = (25.0, 44.0), (20.0, 34.0), (-0.42, -0.60, -0.25)
h.KNICK, h.ARM_BIEGUNG, h.SCHULTER = KNICK, ARM, np.array(SCHULTER)


def kopf(k):
    k = np.array(k, float)
    k[10] = 1.0
    return h.wende(h.verts[h.kopf], h.einheit(k)[0]).mean(0)


def frei(x, y, z, nick, neig, gier, drall, ex, ey, ez, k):
    return np.array([x, y, z, nick, neig, gier, drall, ex, ey, ez, k, 0.0])


def satz(liste):
    return [dict(bis=b, ort=o, winkel=w, **{f: round(float(x), 4) for f, x in zip(h.FELDER, p)}) for b, o, w, p in liste]


def eins(p):
    return {f: round(float(x), 4) for f, x in zip(h.FELDER, p)}


def fassung(x, neig, gier, drall, ex, halten, hoch, hochg, zurueck):
    """x: seitlicher Ort des Kopfs im Treffer."""
    def fest(ort, nick, k=0.74, ey=-0.55, e=ex):
        p = frei(0, 0, 0, nick, neig, gier, drall, e, ey, 0.05, k)
        p[:3] += np.array(ort) - kopf(p)
        return p

    def folge(h0, t, leer):
        treffer, biss = (x, -.072 - t * .004, .545), (x, -.125 - t * .004, .570)
        anfang = [(4.2, "aus", "aus", h0), (8.4, "1.6", "2.2", fest(treffer, 40 + t))]
        frei_, fang, setz = zurueck
        if leer:          # nichts hält die Axt auf: Sie läuft durch und wird vom Arm gefangen
            return satz(anfang + [
                (11.4, "aus", "aus", fest((x + .004, -.200 - t * .004, .550), 64 + t, ey=-.80, e=-.30)),
                (18.0, "weich", "weich", fang),
                (27.0, "weich", "weich", setz)])
        return satz(anfang + [
            (9.8, "aus", "aus", fest(biss, 51 + t)),
            (10.9, "weich", "weich", fest(biss, 45 + t)),
            (12.0, "weich", "weich", fest(biss, 47 + t)),
            (15.6, "1.5", "1.5", fest((biss[0], biss[1] + .004, biss[2] - .004), 53 + t / 2, ey=-.65)),
            (17.3, "aus3", "aus3", frei_),
            (19.6, "weich", "weich", fang),
            (27.0, "weich", "weich", setz)])

    return {"gelenk": dict(knick=KNICK, arm=ARM, schulter=SCHULTER), "halten": eins(halten),
            "schnell": folge(hoch, 0, False), "geladen": folge(hochg, 4, False),
            "leer_schnell": folge(hoch, 0, True), "leer_geladen": folge(hochg, 4, True)}


aus = {
    "vorn": fassung(-.066, -2, 3, 15, -.40,
                    frei(-.118, -.092, .315, -13, -3, 5, 17, -.17, -.24, -.20, .85),
                    frei(-.108, -.072, .318, -8, -3, 4, 16, -.14, -.22, -.22, .85),
                    frei(-.112, -.092, .302, -19, -3, 4, 16, -.14, -.22, -.22, .85),
                    (frei(-.134, -.118, .312, 20, -3, 5, 24, -.24, -.28, -.12, .86),
                     frei(-.140, -.140, .318, 31, -3, 5, 25, -.24, -.24, -.12, .88),
                     frei(-.156, -.120, .316, 10, -1, 2, 29, -.23, -.17, -.10, 1))),
}
with open(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HIER, "haltungen.json"), "w", encoding="utf-8", newline="\n") as f:
    f.write(json.dumps(aus, indent=1))
