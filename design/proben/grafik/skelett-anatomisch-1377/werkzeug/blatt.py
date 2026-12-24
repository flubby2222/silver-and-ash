# blender --background --python blatt.py -- <Ordner mit alt/ und neu/> <Zielordner>: links alt, rechts neu; Zeilen von oben wie in der Liste
import os, sys
import numpy as np
SHOTS, out = sys.argv[sys.argv.index("--") + 1:][:2]
W = os.path.abspath(os.path.join(os.path.dirname(__file__), *[".."] * 5))
sys.path.insert(0, W + "/tools/models")
import psx

os.makedirs(out, exist_ok=True)
for name, shots in (("einbau-2m.png", ["r2", "r2q", "a2", "a2q"]), ("einbau-10m.png", ["r10", "a10"])):
    rows = []
    for s in shots:
        pair = [psx.load_png(f"{SHOTS}/{v}/{s}/{s}.png") for v in ("alt", "neu")]
        rows.append(psx.side_by_side(pair))
    sheet = [rows[-1]]                      # Zeile 0 liegt unten
    for r in reversed(rows[:-1]):
        sheet += [np.zeros((6, r.shape[1], 3)), r]
    psx.save_png(np.concatenate(sheet, axis=0), f"{out}/{name}")
