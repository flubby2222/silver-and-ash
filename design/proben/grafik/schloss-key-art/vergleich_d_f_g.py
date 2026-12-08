"""Legt Runde 3 (d), Runde 5 (f) und Runde 6 (g) nebeneinander. Aufruf: blender --background --python vergleich_d_f_g.py"""
import os
import bpy
import numpy as np

H = os.path.dirname(os.path.abspath(__file__))


def lade(p):
    i = bpy.data.images.load(p)
    w, h = i.size
    return np.array(i.pixels[:], np.float32).reshape(h, w, 4)


def halb(a):
    return a[::2, ::2]


teile = [halb(lade(os.path.join(H, r, "bilder", f"{v}_held.png")))
         for r, v in (("runde-3", "d"), ("runde-5", "f"), ("runde-6", "g"))]
h = min(t.shape[0] for t in teile)
trenn = np.zeros((h, 8, 4), np.float32)
trenn[..., 3] = 1
out = np.concatenate([teile[0][:h], trenn, teile[1][:h], trenn, teile[2][:h]], axis=1)
img = bpy.data.images.new("v", out.shape[1], out.shape[0], alpha=True)
img.pixels = out.ravel()
img.filepath_raw = os.path.join(H, "runde-6", "bilder", "vergleich_d_f_g.png")
img.file_format = "PNG"
img.save()
