"""Leitet den Biss (Nachschlag) aus der Trefferhaltung ab: Raster kleiner Schritte nach unten, behält Kopfgröße,
Arm, Faust und freie Pistole. nachschlag.py haltungen.json <hit|chit>"""
import itertools
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from haltung import *  # noqa: E402,F401,F403

k = voll(json.load(open(sys.argv[1]))[sys.argv[2]])
m0 = messen(k, 6)
treffer = []
for dy, dp, dr, dwa, dx in itertools.product((-0.012, -0.008, -0.004, 0), (-6, -3, 0, 3), (-8, -4, 0, 4), (-4, 0, 4),
                                             (-0.008, 0, 0.008)):
    c = k + np.array([dp, dr, 0, dx, dy, 0, 0, 0, dwa, 0])
    m = messen(c, 6)
    if m["ueber_pistole"] or m["ende"] or m["kopf"] < 17300 or m["arm"] < 25.5 or m["faust"][1] > 405 \
            or m["stulpe_oben"] < 2200 or m["mitte"][1] - m0["mitte"][1] < 9 or m["winkel"] < m0["winkel"]:
        continue
    treffer.append((round(float(m["arm"])) >= 26, float(m["mitte"][1]), c.round(3).tolist(), zeile(m)))
for t in sorted(treffer, reverse=True)[:5]:
    print(t[2], t[3])
