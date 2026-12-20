"""Runde 2 (#1307): Truhe A in hellem Holz, Beschlag-Fassungen A1 und A2. Aufruf wie bilder.py.
Erzeugt: r2_uebersicht_spiel.png, r2_uebersicht_hell.png, r2_distanz_8m.png, r2_ansichten_a1.png, r2_ansichten_a2.png,
r2_vergleich_runde1_runde2.png, r2_textur_x4.png"""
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


def main():
    for n in ("a1", "a2"):
        B.save_png(np.repeat(np.repeat(K.atlas_malen(n)[::-1], 4, axis=0), 4, axis=1), os.path.join(OUT, f"r2_textur_{n}_x4.png"))
        v = [B.view(n, "verschlossen", az) for az in (0, 90, 180)]
        v.append(B.view(n, "verschlossen", 35, eye=1.9, d=2.4))
        v.append(B.view(n, "unverschlossen", 35, eye=1.9, d=2.4, lid=65.0))
        labs = ("vorn", "Seite", "hinten", "schraeg oben", "Deckel 65 Grad")
        B.save_png(B.grid([[lab(a, f"{K.NAMEN[n]}: {l}") for a, l in zip(v, labs)]]), os.path.join(OUT, f"r2_ansichten_{n}.png"))
    coll = B.new_scene()
    for n, z, x in (("a1", "verschlossen", -1.65), ("a1", "unverschlossen", -0.55), ("a2", "verschlossen", 0.55), ("a2", "unverschlossen", 1.65)):
        B.add_kiste(coll, n, z, x=x)
    B.save_png(B.shot((0, 1.6, 3.6), (0, 0.6, 0), 70, (854, 480), "spiel"), os.path.join(OUT, "r2_uebersicht_spiel.png"))
    rows = [[lab(B.view(n, z, 30, eye=1.5, d=2.2, size=(420, 360)), f"{K.NAMEN[n]} - {z}") for n in ("a1", "a2")]
            for z in ("verschlossen", "unverschlossen")]
    B.save_png(B.grid(rows), os.path.join(OUT, "r2_uebersicht_hell.png"))
    rows = [[lab(B.dist_shot(n, z, 8.0), f"{K.NAMEN[n]} - {z} - 8 m") for z in ("verschlossen", "unverschlossen")] for n in ("a1", "a2")]
    B.save_png(B.grid(rows), os.path.join(OUT, "r2_distanz_8m.png"))
    rows = [[lab(B.view(n, "verschlossen", 30, eye=1.5, d=2.2, size=(420, 360)), K.NAMEN[n]) for n in ("a", "a1", "a2")],
            [lab(B.dist_shot_crop(n), "4 m, Spielbild") for n in ("a", "a1", "a2")]]
    B.save_png(B.grid(rows), os.path.join(OUT, "r2_vergleich_runde1_runde2.png"))


main()
