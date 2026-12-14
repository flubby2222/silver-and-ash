"""Legt Bilder gleicher Groesse nebeneinander (mit Beschriftungslosem Rand), z. B. Header in den Logo-Fassungen A, B, C.
Aufruf: blender -b --python logo_uebersicht.py -- <ausgabe.png> <bild1.png> <bild2.png> [bild3.png ...]"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np          # noqa: E402
import bildhilfe as bh      # noqa: E402

arg = sys.argv[sys.argv.index("--") + 1:]
bilder = [bh.load_png(p)[..., :3] for p in arg[1:]]
h, w = bilder[0].shape[:2]
rand = 16
canvas = np.full((h + 2 * rand, len(bilder) * w + (len(bilder) + 1) * rand, 3), 34.0, np.float32)
for i, im in enumerate(bilder):
    canvas[rand:rand + h, rand + i * (w + rand):rand + i * (w + rand) + w] = im
bh.save_png(canvas, arg[0])
print("OK", arg[0])
