"""Runde 3 (#1307): Treibholz H1/H2, helles Schloss, Fassungen ohne Schloss. Aufruf wie bilder.py (TEMP/TMP setzen):
  blender --background --python design/proben/grafik/kistenmodell-1307/bilder_r3.py -- <Ausgabeordner>
Erzeugt: r3_4m_h1.png, r3_4m_h2.png, r3_8m_h1.png, r3_8m_h2.png, r3_8m_zoom.png, r3_vergleich_r2_h1_h2.png,
r3_stufenfarben.png, r3_ansichten_h1.png, r3_ansichten_h2.png, r3_textur_h1_x4.png, r3_textur_h2_x4.png"""
import colorsys
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bilder as B  # noqa: E402
K = B.K
OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.path.join(HERE, "bilder")
os.makedirs(OUT, exist_ok=True)
lab = B.labeled
ZUS = ("verschlossen", "unverschlossen", "platte", "glatt")
TXT = {"verschlossen": "verschlossen", "unverschlossen": "offen, Schloss haengt", "platte": "frei: nur Schlossplatte", "glatt": "frei: glatte Front"}
# Platzhalter-Stufenfarben (die endgueltigen stehen erst nach #1305 im Code): Common gruen, Rare blau, Epic violett, Legendary orange, Vampiric rot
STUFEN = (("Common", (70, 180, 80)), ("Rare", (70, 130, 225)), ("Epic", (160, 95, 205)), ("Legendary", (235, 135, 35)), ("Vampiric", (200, 30, 40)))
TEST = (("Orange", (235, 135, 35)), ("Gelb", (235, 205, 70)))


def reihe(namen_zustand, d, x0=-1.9, dx=1.25):
    coll = B.new_scene()
    for i, (n, z) in enumerate(namen_zustand):
        B.add_kiste(coll, n, z, x=x0 + i * dx)
    return B.shot((0, 1.6, d), (0, 0.55, 0), 70, (854, 480), "spiel")


def beschrifte(img, namen_zustand, d):
    img = img.copy()
    return lab(img, f"{K.NAMEN[namen_zustand[0][0]]} - {d:.0f} m - " + " | ".join(TXT[z] for _, z in namen_zustand))


def main():
    for n in ("h1", "h2"):
        B.save_png(np.repeat(np.repeat(K.atlas_malen(n)[::-1], 4, axis=0), 4, axis=1), os.path.join(OUT, f"r3_textur_{n}_x4.png"))
        nz = [(n, z) for z in ZUS]
        for d in (4.0, 8.0):
            img = reihe(nz, d)
            B.save_png(beschrifte(img, nz, d), os.path.join(OUT, f"r3_{int(d)}m_{n}.png"))
            if d == 8.0:
                B.save_png(np.repeat(np.repeat(img[170:330, 227:627], 2, axis=0), 2, axis=1), os.path.join(OUT, f"r3_8m_zoom_{n}.png"))
        v = [B.view(n, "verschlossen", az) for az in (0, 90, 180)]
        v.append(B.view(n, "verschlossen", 35, eye=1.9, d=2.4))
        v.append(B.view(n, "unverschlossen", 35, eye=1.9, d=2.4, lid=65.0))
        labs = ("vorn", "Seite", "hinten", "schraeg oben", "Deckel 65 Grad")
        B.save_png(B.grid([[lab(a, f"{K.NAMEN[n]}: {l}") for a, l in zip(v, labs)]]), os.path.join(OUT, f"r3_ansichten_{n}.png"))
    # Vergleich Runde 2 (A1) gegen H1 und H2, 4 m und 8 m, verschlossen und unverschlossen
    rows = []
    for z in ("verschlossen", "unverschlossen"):
        for d in (4.0, 8.0):
            coll = B.new_scene()
            for i, n in enumerate(("a1", "h1", "h2")):
                B.add_kiste(coll, n, z, x=-1.3 + i * 1.3)
            img = B.shot((0, 1.6, d), (0, 0.55, 0), 70, (854, 480), "spiel")
            rows.append(lab(img, f"{z} - {d:.0f} m - links A1 (Runde 2), Mitte H1, rechts H2"))
    B.save_png(B.grid([rows[:2], rows[2:]]), os.path.join(OUT, "r3_vergleich_r2_h1_h2.png"))
    # Stufenfarben und Prueffarben neben der Kiste: Ausschnitt der Kiste (4 m) mit Farbfeld rechts daneben
    panels = []
    for n in ("h1", "h2"):
        coll = B.new_scene()
        B.add_kiste(coll, n, "unverschlossen", x=0.0)
        crop = np.repeat(np.repeat(B.shot((0, 1.6, 4.0), (0, 0.45, 0), 70, (854, 480), "spiel")[205:325, 367:487], 2, axis=0), 2, axis=1)
        for nm, c in STUFEN + TEST:
            sw = np.zeros((240, 120, 3)) + np.array(c, float)
            sw[170:, :] *= 0.55
            panels.append(lab(np.concatenate([crop, sw], axis=1), f"{K.NAMEN[n][:2]} neben {nm}"))
    B.save_png(B.grid([panels[:7], panels[7:]]), os.path.join(OUT, "r3_stufenfarben.png"))
    # Zahlen: Farbton und Saettigung des Holzes gegen Orange und Gelb
    for n in ("a1", "h1", "h2"):
        at = K.atlas_malen(n)
        wall = at[64:128, 0:64].reshape(-1, 3).mean(axis=0) / 255
        h, l, s = colorsys.rgb_to_hls(*wall)
        print(f"HOLZ {n} mittel {np.round(wall*255).astype(int)} farbton {h*360:.0f} saettigung {s:.2f} helligkeit {l:.2f}")
    for nm, c in STUFEN[3:4] + TEST:
        h, l, s = colorsys.rgb_to_hls(*(np.array(c) / 255))
        print(f"REF {nm} {c} farbton {h*360:.0f} saettigung {s:.2f} helligkeit {l:.2f}")


main()
