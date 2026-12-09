"""Schneidet aus einem PNG einen Ausschnitt und vergroessert ihn ohne Glaettung (sichtbare Pixel), per Blender-Python,
weil das System-Python weder numpy noch PIL hat.

  blender --background --python tools/bild_ausschnitt.py -- <eingabe.png> <ausgabe.png> <x0> <y0> <x1> <y1> <faktor>

Koordinaten wie im Bildbetrachter (y von oben). Entstanden fuer Issue #1064 (Faust-Nahaufnahmen aus Spielfotos).
"""
import sys

import bpy
import numpy as np

e, a, x0, y0, x1, y1, f = sys.argv[sys.argv.index("--") + 1:]
x0, y0, x1, y1, f = int(x0), int(y0), int(x1), int(y1), int(f)
img = bpy.data.images.load(e)
w, h = img.size
arr = np.array(img.pixels[:]).reshape(h, w, 4)[::-1]           # von oben nach unten
c = arr[y0:y1, x0:x1]
c = np.repeat(np.repeat(c, f, axis=0), f, axis=1)[::-1]
out = bpy.data.images.new("ausschnitt", c.shape[1], c.shape[0])
out.pixels = c.ravel()
out.filepath_raw = a
out.file_format = "PNG"
out.save()
print("Bild:", a, c.shape[1], "x", c.shape[0])
