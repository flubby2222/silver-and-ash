"""Runde 5 (#1307): Deckel-Innenseite. Aufruf (TEMP/TMP setzen):
  blender --background --python design/proben/grafik/kistenmodell-1307/bilder_r5.py -- <Ausgabeordner>
Erzeugt r5_deckel_innen_{front,schraeg,oben}, r5_vorher_nachher_futter, r5_aussen_alt_neu, r5_spiel_854x480, r5_textur_*_x4.
Modelle: tools/models/kiste_neutral.py -- <Ordner> r5 (Ordner modelle_r5)."""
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
NEU = ("h2f5", "h2r5", "h2i5")
ALT = ("h2f", "h2r", "h2i")
TXT = {"h2f5": "(a) Futter schlicht, Holzrand", "h2r5": "(b) rohes Holz, Nagelenden", "h2i5": "Inhalt (Deckel wie a)",
       "h2f": "r4 Futter", "h2r": "r4 rohes Holz", "h2i": "r4 Inhalt"}
K.BUILDERS.update({n: (lambda z, n=n: K.build_r4(z, n, glow=False)) for n in ALT})
K.BUILDERS.update({n: (lambda z, n=n: K.build_r4(z, n, glow=False, r5=True)) for n in NEU})


def ansicht(n, lid, loc, tgt, fov, size, mode="hell", zustand="platte"):
    coll = B.new_scene(half=6)
    B.add_kiste(coll, n, zustand, lid_open=lid)
    return B.shot(loc, tgt, fov, size, mode)


def reihe(namen, titel, loc, tgt, fov, lid=105, size=(420, 380), mode="hell"):
    return B.grid([[lab(ansicht(n, lid, loc, tgt, fov, size, mode), f"{TXT[n]} - {titel}") for n in namen]])


def main():
    ansichten = {"front": ((0, 1.0, 1.7), (0, 0.6, -0.2), 52), "schraeg": ((1.15, 1.15, 1.1), (0, 0.55, -0.2), 52),
                 "oben": ((0, 2.1, 1.0), (0, 0.5, -0.1), 50)}
    for k, (loc, tgt, fov) in ansichten.items():
        B.save_png(reihe(NEU, k, loc, tgt, fov), os.path.join(OUT, f"r5_deckel_innen_{k}.png"))
    # Deckel steil von der Seite: Innenseite flach angeschaut
    B.save_png(reihe(NEU, "Seite, Deckel 90 Grad", (2.2, 0.9, 0.0), (0, 0.55, -0.1), 45, lid=90), os.path.join(OUT, "r5_deckel_innen_seite.png"))
    # vorher / nachher, Futter
    v = [lab(ansicht("h2f", 105, *ansichten[k][:2], ansichten[k][2], (420, 380)), f"vorher r4 - {k}") for k in ("front", "schraeg", "oben")]
    n = [lab(ansicht("h2f5", 105, *ansichten[k][:2], ansichten[k][2], (420, 380)), f"nachher r5 (a) - {k}") for k in ("front", "schraeg", "oben")]
    B.save_png(B.grid([v, n]), os.path.join(OUT, "r5_vorher_nachher_futter.png"))
    # Aussen alt / neu, geschlossen und offen von hinten
    z = []
    for lid, loc in ((0, (1.6, 1.3, 1.9)), (0, (-1.6, 1.3, -1.9)), (105, (0.0, 1.0, -2.2))):
        for ns in (("h2f", "h2f5")):
            pass
        row = []
        for n_ in ("h2f", "h2f5", "h2r5"):
            row.append(lab(ansicht(n_, lid, loc, (0, 0.4, 0), 45, (420, 340), "spiel", "verschlossen" if lid == 0 else "platte"),
                           f"{TXT[n_]} - aussen {'zu' if lid == 0 else 'offen, von hinten'}"))
        z.append(row)
    B.save_png(B.grid(z), os.path.join(OUT, "r5_aussen_alt_neu.png"))
    # Spielansicht
    coll = B.new_scene()
    for i, n_ in enumerate(NEU):
        B.add_kiste(coll, n_, "platte", x=(i - 1) * 1.15, lid_open=105)
    B.save_png(lab(B.shot((0, 1.6, 3.2), (0, 0.45, 0), 70, (854, 480), "spiel"), "Spielansicht 854 x 480, 3,2 m: (a) | (b) | Inhalt"),
               os.path.join(OUT, "r5_spiel_854x480.png"))
    for n_ in NEU:
        B.save_png(np.repeat(np.repeat(K.atlas_malen(n_)[::-1], 4, axis=0), 4, axis=1), os.path.join(OUT, f"r5_textur_{K.ALLE[n_]}_x4.png"))


main()
