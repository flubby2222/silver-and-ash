"""Prüft die Hiebe der Runde 6, Treffer und Schlag ins Leere, in Vierteltick-Schritten und fünf Ladestufen, dazu das Ausholen beim Halten.
Aufruf (Blenders Python, wegen numpy): python -X utf8 -I pruefe.py haltungen.json
Meldet je Fassung: größte Reichweite, kleinster Abstand zum Auge, Durchstiche durch Pistole und Pistolenarm, offenes Ende.
Gegenprobe: dieselbe Trefferhaltung, in die Pistole geschoben, muss Durchstiche melden."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hieb6 import einblick, h, lies6

RUHE, bahn, lerp, werte4 = h.RUHE, h.bahn, h.lerp, h.werte4

STUFEN = [float(x) for x in sys.argv[2].split(",")] if len(sys.argv) > 2 else (0.0, 0.25, 0.5, 0.75, 1.0)
rot = False
for name, v in lies6(sys.argv[1]).items():
    for g in STUFEN:
        start = lerp(RUHE, v["halten"], g)
        ws = [(t, werte4(bahn(v, t, start, g))) for t in np.arange(0, 33.61, 0.25)]
        if g:
            ws += [(-1, werte4(lerp(RUHE, v["halten"], q))) for q in np.linspace(0, g, 9)]
        st = [(float(t), w["stoss"]) for t, w in ws if w["stoss"]]
        en = [float(t) for t, w in ws if w["ende"]]
        rot |= bool(st or en)
        print(f"{name} Ladung {g:.2f}: reich max {max(w['reich'] for _, w in ws):.3f}  nah min {min(w['nah'] for _, w in ws):.3f}"
              f"  Durchstiche {st if st else 0}  offenes Ende {en if en else 'nein'}")
    n = {}
    for cm in range(10, 31, 2):
        k = np.array(bahn(v, 10, RUHE, 0.0), float)
        k[0] += cm / 100
        k[10] = 1.0
        n[cm] = werte4(k)["stoss"]
    print(f"{name} Gegenprobe, Treffer ungeschrumpft nach rechts geschoben (cm: Durchstiche): {n} "
          f"{'gut' if any(n.values()) else 'FEHLER, Prüfung greift nicht'}")
    rot |= not any(n.values())
    # Blick in die Stulpe: höchstens ein Fleck unter 100 von 410000 Bildpunkten.
    for g in STUFEN:
        ein = {float(t): q for t in np.arange(0, 33.61, 0.25) if (q := einblick(bahn(v, t, lerp(RUHE, v["halten"], g), g)))}
        print(f"{name} Ladung {g:.2f}: Blick in die Stulpe (Tick: Bildpunkte) {ein or 0}", flush=True)
        rot |= any(q > 100 for q in ein.values())
sys.exit(rot)
