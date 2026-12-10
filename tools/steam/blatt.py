"""Vergleichsblatt: mehrere Bilder gleicher Groesse in einem Raster, optional verkleinert (nur Blender-Python).

  blender -b --python tools/steam/blatt.py -- <ausgabe.png> <spalten> <bild1> <bild2> ... [--verkleinern 231x87] [--nah 3]
--verkleinern rechnet jedes Bild mit Flaechenfilter auf die Groesse; --nah vergroessert danach ohne Glaettung (Pixel sichtbar).
"""

import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bildhilfe as bh  # noqa: E402


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    out, spalten = argv[0], int(argv[1])
    rest = argv[2:]
    ziel, nah = None, 1
    if "--verkleinern" in rest:
        i = rest.index("--verkleinern")
        ziel = tuple(int(v) for v in rest[i + 1].split("x"))
        del rest[i:i + 2]
    if "--nah" in rest:
        i = rest.index("--nah")
        nah = int(rest[i + 1])
        del rest[i:i + 2]
    bilder = []
    for p in rest:
        im = bh.load_png(p)[..., :3]
        if ziel:
            im = bh.resize(im, ziel[0], ziel[1])
        if nah > 1:
            im = np.repeat(np.repeat(im, nah, axis=0), nah, axis=1)
        bilder.append(im)
    h, w = bilder[0].shape[:2]
    gap = 16
    zeilen = (len(bilder) + spalten - 1) // spalten
    sheet = np.full((zeilen * (h + gap) + gap, spalten * (w + gap) + gap, 3), 34.0, np.float32)
    for i, im in enumerate(bilder):
        r, c = divmod(i, spalten)
        sheet[gap + r * (h + gap):gap + r * (h + gap) + h, gap + c * (w + gap):gap + c * (w + gap) + w] = im
    bh.save_png(sheet, os.path.abspath(out))
    print("OK", out, sheet.shape)


if __name__ == "__main__":
    main()
