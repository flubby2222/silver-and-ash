"""Runde 3: Blaetter je Variante (A, B) und Vergleich Runde 2 / A / B. Aufruf: blender --background --python blaetter3.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import bilder_lib as B
H = B.HERE
os.makedirs(os.path.join(H, "bilder"), exist_ok=True)
G = {"k2": os.path.join(H, "warden_k2.glb"), "A": os.path.join(H, "warden_a.glb"), "B": os.path.join(H, "warden_b.glb")}
NAME = {"k2": "Runde 2", "A": "Variante A", "B": "Variante B"}

def close(k, az, tag):
    return B.labeled(B.ansicht(G[k], az=az, size=(300, 400), mode="hell", d=5.5, ty=1.2, fov=40, eye=1.3, tag=tag), f"{NAME[k]} {az}")

def spiel(k, d, size=(427, 240), az=20):
    return B.labeled(B.ansicht(G[k], az=az, size=size, mode="spiel", d=d, eye=1.6, ty=1.45, fov=70, raum=True, tag=k), f"{NAME[k]} {d} m")

def gesicht(k):
    return B.labeled(B.ansicht(G[k], az=0, size=(300, 400), mode="hell", d=1.9, ty=2.0, fov=35, eye=2.0, tag=k), f"{NAME[k]} Gesicht")

def atlas(k):
    import bpy
    p = os.path.join(H, {"k2": "warden_k2.png", "A": "warden_a.png", "B": "warden_b.png"}[k])
    im = bpy.data.images.load(p)
    w, h = im.size
    a = np.array(im.pixels[:]).reshape(h, w, 4)[..., :3]
    a = np.kron(a, np.ones((3, 3, 1)))
    return a[::-1][::-1] if False else a

for k in ("A", "B"):
    r1 = [close(k, a, k) for a in (0, 90, 180)]
    r2 = [spiel(k, 4, (854, 480), 20)]
    B.save_png(B.grid([r1, r2]), os.path.join(H, "bilder", f"blatt_{k}.png"))
rows = []
for k in ("k2", "A", "B"):
    rows.append([close(k, 0, k), close(k, 180, k), gesicht(k)])
# Spielbilder stehen nebeneinander: drei Spalten je 427 Pixel
B.save_png(B.grid(rows + rows2 if False else rows), os.path.join(H, "bilder", "vergleich_naehe.png"))
B.save_png(B.grid([[spiel(k, 4) for k in ("k2", "A", "B")], [spiel(k, 8) for k in ("k2", "A", "B")]]), os.path.join(H, "bilder", "vergleich_spiel.png"))
