"""Legt Runde 2 (c), Runde 3 (d) und Runde 4 (e) nebeneinander. Aufruf: blender --background --python vergleich_c_d_e.py"""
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
         for r, v in (("runde-2", "c"), ("runde-3", "d"), ("runde-4", "e"))]
h = min(t.shape[0] for t in teile)
trenn = np.zeros((h, 8, 4), np.float32)
trenn[..., 3] = 1
out = np.concatenate([teile[0][:h], trenn, teile[1][:h], trenn, teile[2][:h]], axis=1)
img = bpy.data.images.new("v", out.shape[1], out.shape[0], alpha=True)
img.pixels = out.ravel()
img.filepath_raw = os.path.join(H, "runde-4", "bilder", "vergleich_c_d_e.png")
img.file_format = "PNG"
img.save()
