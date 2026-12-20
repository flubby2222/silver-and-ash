"""Runde 4 (#1307): hohle Truhe H2, drei Innenfassungen. Aufruf (TEMP/TMP setzen):
  blender --background --python design/proben/grafik/kistenmodell-1307/bilder_r4.py -- <Ausgabeordner>
Erzeugt r4_offen65_4m, r4_offen110_4m, r4_offen65_nah, r4_offen110_nah, r4_innen_oben, r4_glow, r4_geschlossen_vergleich_r3, r4_textur_<innen>_x4"""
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
VAR = ("h2f", "h2r", "h2i")
TXT = {"h2f": "Futter", "h2r": "rohes Holz", "h2i": "Inhalt (Tuch, Muenzen)"}


def ohne_glow():
    K.BUILDERS.update({n: (lambda z, n=n: K.build_r4(z, n, glow=False)) for n in VAR})


def mit_glow():
    K.BUILDERS.update({n: (lambda z, n=n: K.build_r4(z, n, glow=True)) for n in VAR})


def reihe(zustand, lid, d, eye=1.6, ty=0.35, fov=70):
    coll = B.new_scene()
    for i, n in enumerate(VAR):
        B.add_kiste(coll, n, zustand, x=(i - 1) * 1.15, lid_open=lid)
    return B.shot((0, eye, d), (0, ty, 0), fov, (854, 480), "spiel")


def nah(n, zustand, lid, d=1.35, eye=1.6, ty=0.3):
    coll = B.new_scene()
    B.add_kiste(coll, n, zustand, lid_open=lid)
    return B.shot((0, eye, d), (0, ty, 0), 60, (426, 340), "spiel")


def main():
    ohne_glow()
    for n in VAR:
        B.save_png(np.repeat(np.repeat(K.atlas_malen(n)[::-1], 4, axis=0), 4, axis=1), os.path.join(OUT, f"r4_textur_{K.R4[n]}_x4.png"))
    for lid in (65, 110):
        B.save_png(lab(reihe("platte", lid, 4.0), f"H2 hohl, Deckel {lid} Grad, 4 m: Futter | rohes Holz | Inhalt"), os.path.join(OUT, f"r4_offen{lid}_4m.png"))
        B.save_png(B.grid([[lab(nah(n, "platte", lid), f"{TXT[n]} - {lid} Grad - 1,35 m") for n in VAR]]), os.path.join(OUT, f"r4_offen{lid}_nah.png"))
    # von oben, hell, Innenraum gut zu sehen
    v = []
    for n in VAR:
        coll = B.new_scene(half=6)
        B.add_kiste(coll, n, "platte", lid_open=110)
        v.append(lab(B.shot((0, 2.3, 1.5), (0, 0.2, 0), 45, (420, 360), "hell"), f"{TXT[n]}, von oben, hell"))
    B.save_png(B.grid([v]), os.path.join(OUT, "r4_innen_oben.png"))
    # Leuchtflaeche (neutral, Standardfarbe) sichtbar
    mit_glow()
    B.save_png(B.grid([[lab(nah(n, "platte", 100), f"{TXT[n]} - mit Teil glow") for n in VAR]]), os.path.join(OUT, "r4_glow.png"))
    ohne_glow()
    # geschlossen: H2 Runde 3 gegen Runde 4
    coll = B.new_scene()
    B.add_kiste(coll, "h2", "verschlossen", x=-0.65)
    B.add_kiste(coll, "h2f", "verschlossen", x=0.65)
    B.save_png(lab(B.shot((0, 1.6, 3.5), (0, 0.45, 0), 70, (854, 480), "spiel"), "geschlossen, verschlossen: links Runde 3 (H2), rechts Runde 4 (hohl)"),
               os.path.join(OUT, "r4_geschlossen_vergleich_r3.png"))


main()
