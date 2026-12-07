"""Fuegt Bilder waagerecht zusammen (mit --senkrecht untereinander).
blender --background --python nebeneinander.py -- [--senkrecht] <aus.png> <a.png> <b.png> ..."""
import sys

import bpy
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
vert = "--senkrecht" in a
a = [x for x in a if x != "--senkrecht"]
out, ins = a[0], a[1:]
tiles = []
for p in ins:
    im = bpy.data.images.load(p)
    w, h = im.size
    tiles.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
if vert:
    W = min(t.shape[1] for t in tiles)
    row = np.concatenate([t[:, :W] for t in tiles[::-1]], axis=0)   # Bildzeilen laufen von unten nach oben
else:
    H = min(t.shape[0] for t in tiles)
    row = np.concatenate([t[:H] for t in tiles], axis=1)
res = bpy.data.images.new("r", row.shape[1], row.shape[0])
res.pixels = row.ravel()
res.filepath_raw = out
res.file_format = "PNG"
res.save()
