"""Warum das Handgelenk in Ruhe gerade bleibt: je Beugen/Seite die Stulpengröße und Regel 5 der Art Bible (Achse
der sichtbaren Axt samt Faust, -15 bis 0 Grad). Axt und Faust bleiben stehen. handgelenk.py haltungen.json"""
import json
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from haltung import *  # noqa: E402,F401,F403

rest = voll(json.load(open(sys.argv[1]))["rest"]).copy()


def achse(k, stufe=4):
    """Regel 5 wie tools/waffenhaltung_pruefen.py, am Raster: Winkel vom unteren zum oberen Ende der Waffe."""
    axe, cu, fo, _, _ = netze(k)
    b = bild_schnell([(axe[ax[1]], np.full(len(ax[1]), 1)), (cu[cuff[1]], np.full(len(cuff[1]), 2)),
                      (fo[fore[1]], np.full(len(fore[1]), 5)), (PTRIS, np.full(len(PTRIS), 3))], stufe)[0]
    ys, xs = np.nonzero(b == 1)
    x, y = xs * stufe + stufe / 2, ys * stufe + stufe / 2
    u, o = y >= y.max() - 9, y <= y.min() + 9
    grad = np.degrees(np.arctan2(x[o].mean() - x[u].mean(), y[u].mean() - y[o].mean()))
    return round(float(grad), 1), int((b == 2).sum()) * stufe * stufe


erg = []
for wa in range(-40, 41, 4):
    for wb in range(-40, 41, 4):
        rest[8], rest[9] = wa, wb
        grad, stulpe = achse(rest)
        erg.append((stulpe, wa, wb, grad))
rest[8] = rest[9] = 0
print("gerade: Achse %s Grad, Stulpe %d px" % achse(rest))
gut = sorted(e for e in erg if -15 <= e[3] <= 0)
print("Stulpe höchstens 13626 px und Regel 5 erfüllt:", sum(e[0] <= 13626 for e in gut), "Knicke")
print("kleinste Stulpe mit Regel 5 (Stulpe px, Beugen, Seite, Achse):", gut[:3])
print("kleinste Stulpe überhaupt:", sorted(erg)[:3])
