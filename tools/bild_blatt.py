"""Legt mehrere PNG-Bilder zu einem Blatt zusammen (Raster), per Blender-Python (System-Python hat weder numpy noch PIL).

  blender --background --python tools/bild_blatt.py -- <ausgabe.png> <spalten> <halbieren: 0|1> <bild1.png> [<bild2.png> ...]

Zellen haben die Groesse des groessten Bildes, kleinere werden oben links eingesetzt (Rest dunkelgrau); halbieren=1 nimmt
jeden zweiten Pixel (nur fuer grosse Blaetter, ohne Glaettung). Entstanden fuer Issue #1064 (Vergleichsblaetter der Faust).
Absolute Pfade mit Schraegstrich angeben (relative landen unter Blender im falschen Ordner).
"""
import sys

import bpy
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
aus, sp, halb, dateien = a[0], int(a[1]), a[2] == "1", a[3:]
bilder = []
for d in dateien:
    img = bpy.data.images.load(d)
    w, h = img.size
    bilder.append(np.array(img.pixels[:]).reshape(h, w, 4))
zh, zw = max(b.shape[0] for b in bilder), max(b.shape[1] for b in bilder)
zeilen = (len(bilder) + sp - 1) // sp
blatt = np.zeros((zeilen * zh, sp * zw, 4)) + np.array((0.12, 0.12, 0.12, 1.0))
for i, b in enumerate(bilder):
    r, c = divmod(i, sp)
    y0 = (zeilen - 1 - r) * zh + (zh - b.shape[0])             # Blender-Pixel: unten zuerst
    blatt[y0:y0 + b.shape[0], c * zw:c * zw + b.shape[1]] = b
if halb:
    blatt = blatt[::2, ::2]
out = bpy.data.images.new("blatt", blatt.shape[1], blatt.shape[0])
out.pixels = blatt.ravel()
out.filepath_raw = aus
out.file_format = "PNG"
out.save()
print("Bild:", aus, blatt.shape[1], "x", blatt.shape[0])
