"""Bilder fuer die Tuerproben (Issue #1109): Blatt aus 8 m und 3 m, Einzelbilder, Ansichten, geoeffnete Pose.

Aufruf: blender --background --python design/proben/grafik/tueren-1109/bilder.py   (erst tueren.py laufen lassen)
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from szene import *
from szene import _state

BILD = os.path.join(HERE, "bilder")
os.makedirs(BILD, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
MATS.clear()
gang()
room = _state["room"]
FRAME = os.path.join(MODELS, "door_frame_normal_a.glb")
DOORS = [("normal", "Normale Tuer (im Spiel)", os.path.join(MODELS, "door_normal.glb")),
         ("L1_truhentor", "L1 Truhentor (Loot)", os.path.join(HERE, "modelle", "door_L1_truhentor.glb")),
         ("L2_sonnentor", "L2 Sonnentor (Loot)", os.path.join(HERE, "modelle", "door_L2_sonnentor.glb")),
         ("M1_ladentuer", "M1 Ladentuer (Haendler)", os.path.join(HERE, "modelle", "door_M1_ladentuer.glb")),
         ("M2_waagentuer", "M2 Waagentuer (Haendler)", os.path.join(HERE, "modelle", "door_M2_waagentuer.glb"))]
EXTRA = [("locked", "Verschlossen (im Spiel)", os.path.join(MODELS, "door_locked.glb")),
         ("boss", "Boss (im Spiel)", os.path.join(MODELS, "door_boss.glb"))]
sets = {}
for key, label, path in DOORS + EXTRA:
    fr = "boss_a" if key == "boss" else ("locked_a" if key == "locked" else "normal_a")
    o = laden(path, key) + laden(os.path.join(MODELS, f"door_frame_{fr}.glb"), key + "f")
    stellen(o)
    sets[key] = o
    print("ZAHL", key, tri_count(o))
labels = {k: l for k, l, _ in DOORS + EXTRA}


def ansicht(key, eye, ziel=None, **kw):
    return foto(sets[key] + room, eye, ziel or (eye[0], eye[1], 0), **kw)


def halb(a):
    return a.reshape(a.shape[0] // 2, 2, a.shape[1] // 2, 2, 3).mean(axis=(1, 3))


def speichern(img, name):
    save_png(img[::-1], os.path.join(BILD, name))


# Blatt: Zeilen = Tueren, Spalten = 8 m und 3 m, halbe Aufloesung
rows = []
for key, label, _ in DOORS:
    a = halb(ansicht(key, (0, 1.6, 8)))
    b = halb(ansicht(key, (0, 1.6, 3)))
    rows.append((label, a, b))
    full = ansicht(key, (0, 1.6, 3))
    speichern(full, f"einzel_{key}_3m.png")
tw, th = rows[0][1].shape[1], rows[0][1].shape[0]
sheet = np.zeros((len(rows) * (th + 30) + 10, 2 * tw + 30, 3))
sheet[:] = (24, 22, 26)
for i, (label, a, b) in enumerate(rows):
    y = 10 + i * (th + 30)
    blit(sheet, a, 10, y + 26)
    blit(sheet, b, 20 + tw, y + 26)
    text(sheet, label + "     8 m | 3 m", 10, y, size=20)
speichern(sheet, "blatt_8m_3m.png")

# Gang aus 8 m, alle vier Entwuerfe nebeneinander im selben Bild ist nicht moeglich (ein Gang): stattdessen Streifen aus 8 m ohne Halbierung
strip = np.concatenate([ansicht(k, (0, 1.6, 8))[120:360, 227:627] for k, _, _ in DOORS], axis=1)
speichern(strip, "streifen_8m_ausschnitt.png")

# Ansichten je Entwurf: vorn (1,6 m Abstand), von hinten, schraeg von oben, Seite (Fluegel offen)
for key, label, _ in DOORS[1:]:
    vorn = ansicht(key, (0, 1.6, 2.6), (0, 1.6, 0))
    hinten = foto(sets[key] + room, (0, 1.6, -2.6), (0, 1.6, 0))
    oben = foto(sets[key] + room, (0.8, 3.0, 2.6), (0, 1.5, 0))
    for o in sets[key]:
        pass
    oeffnen(sets[key], 80, -80)
    offen = foto(sets[key] + room, (0.9, 1.9, 3.2), (0, 1.5, 0))
    oeffnen(sets[key], -80, 80)
    sh = np.concatenate([np.concatenate([halb(vorn), halb(hinten)], axis=1), np.concatenate([halb(oben), halb(offen)], axis=1)], axis=0)
    text(sh, label + ": vorn | hinten | schraeg oben | Fluegel 80 Grad offen", 6, 4, size=16)
    speichern(sh, f"ansichten_{key}.png")

# Vergleich mit Bestand aus 4 m: normal, verschlossen, Boss, plus die vier Entwuerfe
cmp_keys = ["normal", "locked", "boss"] + [k for k, _, _ in DOORS[1:]]
tiles = [halb(ansicht(k, (0, 1.6, 4)))[40:200, 100:327] for k in cmp_keys]
row1 = np.concatenate(tiles[:4], axis=1)
row2 = np.concatenate(tiles[4:] + [np.zeros_like(tiles[0])], axis=1)
speichern(np.concatenate([row1, row2], axis=0), "vergleich_bestand_4m.png")
