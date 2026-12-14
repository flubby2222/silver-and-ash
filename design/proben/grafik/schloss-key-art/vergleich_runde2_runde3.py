"""Legt Runde 2 (Entwurf c) und Runde 3 (Entwurf d) nebeneinander. Aufruf: blender --background --python vergleich_runde2_runde3.py"""
import os
import bpy
import numpy as np

H = os.path.dirname(os.path.abspath(__file__))


def lade(p):
    i = bpy.data.images.load(p)
    w, h = i.size
    return np.array(i.pixels[:], np.float32).reshape(h, w, 4)


c = lade(os.path.join(H, "runde-2", "bilder", "c_held.png"))
d = lade(os.path.join(H, "runde-3", "bilder", "d_held.png"))
h = min(c.shape[0], d.shape[0])
c, d = c[:h], d[:h]
trenn = np.zeros((h, 12, 4), np.float32)
trenn[..., 3] = 1
out = np.concatenate([c, trenn, d], axis=1)
img = bpy.data.images.new("v", out.shape[1], out.shape[0], alpha=True)
img.pixels = out.ravel()
img.filepath_raw = os.path.join(H, "runde-3", "bilder", "vergleich_runde2_c_runde3_d.png")
img.file_format = "PNG"
img.save()
