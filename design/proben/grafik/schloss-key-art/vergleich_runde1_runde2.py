"""Legt Runde 1 (Entwurf A) und Runde 2 (Entwurf c) nebeneinander. Aufruf: blender --background --python vergleich_runde1_runde2.py"""
import os
import bpy
import numpy as np

H = os.path.dirname(os.path.abspath(__file__))


def lade(p):
    i = bpy.data.images.load(p)
    w, h = i.size
    return np.array(i.pixels[:], np.float32).reshape(h, w, 4)


a = lade(os.path.join(H, "bilder", "a_held.png"))
c = lade(os.path.join(H, "runde-2", "bilder", "c_held.png"))
h = min(a.shape[0], c.shape[0])
a, c = a[:h], c[:h]
trenn = np.zeros((h, 12, 4), np.float32)
trenn[..., 3] = 1
out = np.concatenate([a, trenn, c], axis=1)
img = bpy.data.images.new("v", out.shape[1], out.shape[0], alpha=True)
img.pixels = out.ravel()
img.filepath_raw = os.path.join(H, "runde-2", "bilder", "vergleich_runde1_a_runde2_c.png")
img.file_format = "PNG"
img.save()
