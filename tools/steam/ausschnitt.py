"""Vergroesserter Ausschnitt eines Bildes (Nahansicht zum Beurteilen von Details), nur Blender-Python mit numpy.

Aufruf:
  blender --background --python tools/steam/ausschnitt.py -- <bild.png> <aus.png> <x0> <y0> <x1> <y1> [faktor=2]
Koordinaten in Pixeln des Eingabebildes (oben links = 0,0); der Ausschnitt wird ohne Glaettung (Pixel verdoppelt) vergroessert.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bildhilfe as bh  # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]
im = bh.load_png(os.path.abspath(a[0]))[..., :3]
x0, y0, x1, y1 = (int(v) for v in a[2:6])
f = int(a[6]) if len(a) > 6 else 2
c = im[y0:y1, x0:x1]
c = np.repeat(np.repeat(c, f, 0), f, 1)
bh.save_png(c, os.path.abspath(a[1]))
