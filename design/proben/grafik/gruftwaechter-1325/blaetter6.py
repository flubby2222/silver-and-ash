"""Runde 6: Daumen. Aufruf: blender --background --python blaetter6.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
H = B.HERE
G = {"Runde 2": os.path.join(H, "warden_k2.glb"), "Runde 6": os.path.join(H, "warden_r6.glb")}
def spiel(k, d):
    return B.labeled(B.ansicht(G[k], az=20, size=(427, 240), mode="spiel", d=d, eye=1.6, ty=1.45, fov=70, raum=True, tag=k), f"{k} {d} m")
def nah(k, pos, az, tag):
    x, y, z = pos
    return B.labeled(B.ansicht(G[k], az=az, size=(240, 240), mode="hell", d=1.0, ty=1.0, eye=1.0, fov=30, tag=k, shift=(-x, 1.0 - y, -z)), f"{k[-1]} {tag}")
R, L = (.70, 1.14, .66), (-.70, .95, .62)
rows = [[spiel("Runde 2", 3), spiel("Runde 6", 3)], [spiel("Runde 2", 6), spiel("Runde 6", 6)]]
# Hand mit Stab (Bildschirm rechts, Daumen zur Koerpermitte, oben); freie Hand (Daumen zur Koerpermitte, vorn)
for tag, pos, az in (("Stabhand vorn", R, 0), ("Stabhand Seite aussen", R, 90), ("Stabhand innen: Daumen oben", R, 270),
                     ("freie Hand vorn: Daumen rechts", L, 0), ("freie Hand aussen", L, 270), ("freie Hand innen: Daumen vorn", L, 90)):
    pass
cells = []
for tag, pos, az in (("Stab vorn", R, 0), ("Stab aussen", R, 90), ("Stab innen: Daumen", R, 270),
                     ("frei vorn", L, 0), ("frei aussen", L, 270), ("frei innen: Daumen", L, 90)):
    cells.append((nah("Runde 2", pos, az, tag), nah("Runde 6", pos, az, tag)))
B.save_png(B.grid([[a, b] for a, b in rows] + [[a, b] for a, b in cells]), os.path.join(H, "bilder", "r6_vergleich_haende.png"))
