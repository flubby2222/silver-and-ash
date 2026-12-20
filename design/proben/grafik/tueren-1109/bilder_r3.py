"""Bilder und Messung Runde 3 (Issue #1109): blatt_r3_8m_3m.png, halb_offen_r3.png, messung_r3.txt.

Aufruf: blender --background --python design/proben/grafik/tueren-1109/bilder_r3.py   (erst tueren_r2.py laufen lassen)
Messung: Tuerflaeche (Ausschnitt der Aufnahme aus 8 m, Spielaufloesung) in CIE-Lab; je Paar der Abstand der Mittelwerte (dE76),
die Helligkeitsdifferenz dL und der mittlere Pixelabstand (dE76 je Pixel, zeigt auch Muster); dazu Zahl der Gold-/Eisen-Pixel.
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from szene import *
from szene import _state

BILD = os.path.join(HERE, "bilder")
M = os.path.join(HERE, "modelle")
os.makedirs(BILD, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
MATS.clear()
gang()
room = _state["room"]
DOORS = [("normal", "Normale Tuer (Spiel)", os.path.join(MODELS, "door_normal.glb"), "normal_a"),
         ("L1", "L1 Truhentor (angenommen)", os.path.join(M, "door_L1_truhentor.glb"), "normal_a"),
         ("V1", "V1 alt (R2, Teile an der Fuge)", os.path.join(M, "door_V1_vorhaengeschloss.glb"), "normal_a"),
         ("V1b", "V1b einbaufertig (ein Fluegel)", os.path.join(M, "door_V1_einbau.glb"), "normal_a"),
         ("N1", "N1 alt (R2, Muenze an der Fuge)", os.path.join(M, "door_N1_muenze.glb"), "normal_a"),
         ("S1", "S1 Luke zu, Muenze links", os.path.join(M, "door_S1_luke_zu.glb"), "normal_a"),
         ("S2", "S2 Luke halb offen", os.path.join(M, "door_S2_luke_halb.glb"), "normal_a"),
         ("S3", "S3 Luke senkrecht links, Muenze rechts", os.path.join(M, "door_S3_luke_senkrecht.glb"), "normal_a")]
sets = {}
for key, label, path, fr in DOORS:
    o = laden(path, key) + laden(os.path.join(MODELS, f"door_frame_{fr}.glb"), key + "f")
    stellen(o)
    sets[key] = o
    print("ZAHL", key, tri_count(o))


def ansicht(key, eye, ziel=None, **kw):
    return foto(sets[key] + room, eye, ziel or (eye[0], eye[1], 0), **kw)


def halb(a):
    return a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, 3).mean(axis=(1, 3))


def speichern(img, name):
    save_png(img[::-1], os.path.join(BILD, name))


shots8 = {k: ansicht(k, (0, 1.6, 8)) for k, *_ in DOORS}
shots3 = {k: ansicht(k, (0, 1.6, 3)) for k, *_ in DOORS}

# Blatt: zwei Spalten a 4 Zeilen, je Zeile 8 m | 3 m (halbe Aufloesung)
tw, th = 427, 240
cw = 2 * tw + 30
sheet = np.zeros((4 * (th + 30) + 10, 2 * cw + 20, 3))
sheet[:] = (24, 22, 26)
for i, (key, label, *_r) in enumerate(DOORS):
    col, row = divmod(i, 4)
    x0, y = 10 + col * (cw + 10), 10 + row * (th + 30)
    blit(sheet, halb(shots8[key]), x0, y + 26)
    blit(sheet, halb(shots3[key]), x0 + 10 + tw, y + 26)
    text(sheet, label + "     8 m | 3 m", x0, y, size=20)
speichern(sheet, "blatt_r3_8m_3m.png")

# Blatt "halb offen": je Tuer 40 Grad, Kamera schraeg von vorn; alte Fassungen zum Vergleich (dort reisst es auseinander)
HALB = ["V1", "V1b", "N1", "S1", "S2", "S3"]
tiles = []
for key in HALB:
    oeffnen(sets[key], 40, -40)
    tiles.append(halb(foto(sets[key] + room, (0.5, 1.7, 3.0), (0, 1.5, 0))))
    oeffnen(sets[key], -40, 40)
lab_ = {k: l for k, l, *_ in DOORS}
big = np.zeros((2 * (240 + 26) + 8, 3 * 427 + 20, 3))
big[:] = (24, 22, 26)
for n, key in enumerate(HALB):
    r, c = divmod(n, 3)
    blit(big, tiles[n], 5 + c * 432, 4 + r * 266 + 22)
    text(big, lab_[key] + ", 40 Grad", 5 + c * 432, 4 + r * 266, size=16)
speichern(big, "halb_offen_r3.png")

# --- Messung ---
def lab(rgb):
    c = np.asarray(rgb, float) / 255.0
    c = np.where(c > 0.04045, ((c + 0.055) / 1.055) ** 2.4, c / 12.92)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = c @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


BOX = (slice(232, 306), slice(398, 458))      # Zeilen, Spalten der Tuerflaeche in der Aufnahme aus 8 m (Spielaufloesung)
speichern(shots8["V1b"][BOX[0].start - 14:BOX[0].stop + 14, BOX[1].start - 20:BOX[1].stop + 20].repeat(4, 0).repeat(4, 1), "messbox_8m.png")
L = {k: lab(shots8[k][BOX]) for k, *_ in DOORS}
keys = [k for k, *_ in DOORS]
out = ["Messung Tuerflaeche aus 8 m (Ausschnitt %d x %d Pixel), Lab-Mittel L a b:" % (BOX[0].stop - BOX[0].start, BOX[1].stop - BOX[1].start)]
for k in keys:
    m = L[k].reshape(-1, 3).mean(0)
    out.append(f"  {k:7s} L {m[0]:5.1f} a {m[1]:5.1f} b {m[2]:5.1f}")
def tabelle(titel, fn):
    out.append(titel)
    out.append("        " + " ".join(f"{k:>6s}" for k in keys))
    for a in keys:
        out.append(f"  {a:6s}" + " ".join(f"{fn(a, b):6.1f}" for b in keys))
tabelle("dE76 der Mittelwerte:", lambda a, b: float(np.linalg.norm(L[a].reshape(-1, 3).mean(0) - L[b].reshape(-1, 3).mean(0))))
tabelle("dL der Mittelwerte (Betrag):", lambda a, b: float(abs(L[a][..., 0].mean() - L[b][..., 0].mean())))
tabelle("mittlerer Pixelabstand dE76:", lambda a, b: float(np.linalg.norm(L[a] - L[b], axis=-1).mean()))
open(os.path.join(HERE, "messung_r3.txt"), "w", encoding="utf-8").write("\n".join(out) + "\n")
print("\n".join(out))
