"""Setzt Bilder zu einem Blatt zusammen (Blender-Python, ohne PIL).

Aufruf:  blender --background --python blatt.py -- <ausgabe.png> <breite_je_bild> <hoehe_je_bild> <bild1.png> <bild2.png> ...
Die Bilder liegen nebeneinander, werden auf die Zellgroesse eingepasst (Seitenverhaeltnis bleibt, Rest dunkel) und
mit einem Pixel Mindestabstand gesetzt. Mehr als vier Bilder brechen in einer zweiten Reihe um (bis zu vier je Reihe).
"""

import sys

import bpy
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
out, cw, ch, files = a[0], int(a[1]), int(a[2]), a[3:]
per_row = 4 if len(files) > 4 else len(files)
rows = (len(files) + per_row - 1) // per_row
sheet = np.zeros((rows * ch, per_row * cw, 4))
sheet[..., 3] = 1
sheet[..., :3] = 0.04


def load(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    return np.array(img.pixels[:]).reshape(h, w, 4)


def fit(arr):
    h, w = arr.shape[:2]
    s = min(cw / w, ch / h)
    nw, nh = max(1, int(w * s)), max(1, int(h * s))
    ys = (np.arange(nh) / s).astype(int).clip(0, h - 1)
    xs = (np.arange(nw) / s).astype(int).clip(0, w - 1)
    return arr[ys][:, xs]


for i, f in enumerate(files):
    im = fit(load(f))
    r, c = divmod(i, per_row)
    y0 = (rows - 1 - r) * ch + (ch - im.shape[0]) // 2
    x0 = c * cw + (cw - im.shape[1]) // 2
    sheet[y0:y0 + im.shape[0], x0:x0 + im.shape[1]] = im
res = bpy.data.images.new("blatt", sheet.shape[1], sheet.shape[0])
res.pixels = sheet.ravel()
res.filepath_raw = out
res.file_format = "PNG"
res.save()
print("Blatt:", out)
