"""Runde 5: Faeuste. Aufruf: blender --background --python blaetter5.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
H = B.HERE
root = os.path.abspath(os.path.join(H, "..", "..", "..", ".."))
G = {"Runde 2": os.path.join(H, "warden_k2.glb"), "Runde 5": os.path.join(H, "warden_r5.glb")}
os.makedirs(os.path.join(H, "bilder"), exist_ok=True)
def spiel(k, d):
    return B.labeled(B.ansicht(G[k], az=20, size=(427, 240), mode="spiel", d=d, eye=1.6, ty=1.45, fov=70, raum=True, tag=k), f"{k} {d} m")
def nah(k, pos, az, tag):
    x, y, z = pos
    return B.labeled(B.ansicht(G[k], az=az, size=(240, 240), mode="hell", d=1.0, ty=1.0, eye=1.0, fov=35, tag=k, shift=(-x, 1.0 - y, -z)), f"{k} {tag} {az}")
R, L = (.70, 1.14, .66), (-.70, .95, .62)
rows = [[spiel("Runde 2", 3), spiel("Runde 5", 3)], [spiel("Runde 2", 6), spiel("Runde 5", 6)]]
for tag, pos in (("rechts", R), ("links", L)):
    for az in (0, 90):
        rows.append([nah("Runde 2", pos, az, tag), nah("Runde 5", pos, az, tag)])
B.save_png(B.grid([[a, b] for a, b in rows]), os.path.join(H, "bilder", "r5_vergleich_haende.png"))
# Belegblatt: Gorms Faust neben der neuen
gorm = os.path.join(root, "assets", "models", "gorm.glb")
def gnah(az):
    return B.labeled(B.ansicht(gorm, az=az, size=(300, 300), mode="hell", d=2.0, ty=1.0, eye=1.0, fov=35, tag="g", shift=(1.0, 1.0 - .72, -.5)), f"Gorm links {az}")
def wnah(az):
    return B.labeled(B.ansicht(G["Runde 5"], az=az, size=(300, 300), mode="hell", d=1.0, ty=1.0, eye=1.0, fov=35, tag="w", shift=(-.7, 1.0 - .95, -.62)), f"Waechter links {az}")
B.save_png(B.grid([[gnah(0), gnah(90), wnah(0), wnah(90)]]), os.path.join(H, "bilder", "r5_gorm_beleg.png"))
