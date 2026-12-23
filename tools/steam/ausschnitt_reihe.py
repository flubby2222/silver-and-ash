"""Derselbe Ausschnitt aus mehreren Bildern, vergroessert nebeneinander: fuer Alt-Neu-Vergleiche von Details.

Nur Blender-Python mit numpy. Aufruf:
  blender --background --python tools/steam/ausschnitt_reihe.py -- <aus.png> --bilder a.png,b.png[,c.png]
      --kasten x0,y0,x1,y1 [--kasten ...] [--faktor 3]
Je --kasten eine Zeile, je Bild eine Spalte (Reihenfolge wie angegeben). Koordinaten in Pixeln der Eingabebilder
(oben links = 0,0); vergroessert wird ohne Glaettung (Pixel vervielfacht). Schmalere Zeilen werden links ausgerichtet.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bildhilfe as bh  # noqa: E402

LUECKE, GRUND = 16, 30.0


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    aus, bilder, kaesten, faktor = a[0], [], [], 3
    for k, v in zip(a[1::2], a[2::2]):
        if k == "--bilder":
            bilder = [bh.load_png(os.path.abspath(p))[..., :3] for p in v.split(",")]
        elif k == "--kasten":
            kaesten.append(tuple(int(t) for t in v.split(",")))
        elif k == "--faktor":
            faktor = int(v)
        else:
            raise SystemExit("unbekannt: " + k)
    zeilen = []
    for x0, y0, x1, y1 in kaesten:
        teile = []
        for im in bilder:
            c = np.repeat(np.repeat(im[y0:y1, x0:x1], faktor, 0), faktor, 1)
            teile += [c, np.full((c.shape[0], LUECKE, 3), GRUND, np.float32)]
        zeilen.append(np.concatenate(teile[:-1], axis=1))
    breite = max(z.shape[1] for z in zeilen)
    blatt = []
    for z in zeilen:
        voll = np.full((z.shape[0], breite, 3), GRUND, np.float32)
        voll[:, :z.shape[1]] = z
        blatt += [voll, np.full((LUECKE, breite, 3), GRUND, np.float32)]
    bh.save_png(np.concatenate(blatt[:-1], axis=0), os.path.abspath(aus))
    print("Fertig:", aus)


main()
