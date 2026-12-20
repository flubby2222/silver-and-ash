"""Runde 4: Vergleich Runde 2 / A (Runde 3) / R4. Aufruf: blender --background --python blaetter4.py"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
H = B.HERE
G = {"k2": "warden_k2.glb", "A": "warden_a.glb", "R4": "warden_r4.glb"}
if os.environ.get("W1325_EXTRA"):
    G["R4b"] = os.environ["W1325_EXTRA"]
G = {k: os.path.join(H, v) for k, v in G.items()}
NAME = {"k2": "Runde 2", "A": "Runde 3 A", "R4": "Runde 4", "R4b": "Runde 4 Gesicht 2"}
KS = list(G)
def close(k, az):
    return B.labeled(B.ansicht(G[k], az=az, size=(300, 400), mode="hell", d=5.5, ty=1.2, fov=40, eye=1.3, tag=k), f"{NAME[k]} {az}")
def spiel(k, d, size=(427, 240), az=20):
    return B.labeled(B.ansicht(G[k], az=az, size=size, mode="spiel", d=d, eye=1.6, ty=1.45, fov=70, raum=True, tag=k), f"{NAME[k]} {d} m")
def gesicht(k):
    return B.labeled(B.ansicht(G[k], az=0, size=(300, 400), mode="hell", d=1.9, ty=2.0, fov=35, eye=2.0, tag=k), f"{NAME[k]} Gesicht")
mode = os.environ.get("W1325_BLATT", "alle")
os.makedirs(os.path.join(H, "bilder"), exist_ok=True)
if mode in ("alle", "spiel"):
    B.save_png(B.grid([[spiel(k, 4) for k in KS], [spiel(k, 8) for k in KS]]), os.path.join(H, "bilder", "r4_vergleich_spiel.png"))
if mode in ("alle", "naehe"):
    B.save_png(B.grid([[close(k, 0) for k in KS], [close(k, 180) for k in KS], [gesicht(k) for k in KS]]), os.path.join(H, "bilder", "r4_vergleich_naehe.png"))
if mode in ("alle", "blatt"):
    k = "R4"
    B.save_png(B.grid([[close(k, a) for a in (0, 90, 180)], [spiel(k, 4, (854, 480))]]), os.path.join(H, "bilder", "r4_blatt.png"))
