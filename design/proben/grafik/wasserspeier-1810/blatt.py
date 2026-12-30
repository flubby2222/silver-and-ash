"""Setzt die Spielfotos zu #1810 zu zwei Blaettern: Spalten = Staende, Zeilen = Abstaende (01), Ausschnitte nah (02).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/wasserspeier-1810/blatt.py -- <zielordner> "Titel=<fotoordner>" ...

Jeder Fotoordner hat die Unterordner 2m, 5m, 8m und front mit je einem Bild aus dem Spiel (854 x 480, ohne "-screen").
"""
import os
import sys

import numpy as np

sys.dont_write_bytecode = True
import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402

HG = np.array((0.055, 0.043, 0.063, 1.0), np.float32)


def lade(p):
    im = bpy.data.images.load(p)
    w, h = im.size
    r = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1].copy()
    bpy.data.images.remove(im)
    return r


def foto(ordner, abstand):
    d = os.path.join(ordner, abstand)
    name = next(n for n in sorted(os.listdir(d)) if n.endswith(".png") and not n.endswith("-screen.png"))
    return lade(os.path.join(d, name))


def speichern(a, pfad):
    h, w = a.shape[:2]
    img = bpy.data.images.new("s", w, h, alpha=True)
    img.pixels = a[::-1].ravel()
    img.filepath_raw = pfad
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def streifen(breite, texte, hoehe=34, groesse=20):
    ib = imbuf.new((breite, hoehe))
    with blf.bind_imbuf(0, ib):
        blf.size(0, groesse)
        blf.color(0, 0.9, 0.86, 0.9, 1.0)
        for x, t in texte:
            blf.position(0, x, 11, 0)
            blf.draw_buffer(0, t)
    tmp = os.path.join(bpy.app.tempdir, "streifen.png")
    imbuf.write(ib, filepath=tmp)
    a = lade(tmp)
    al = a[..., 3:4]
    r = a * al + HG * (1 - al)
    r[..., 3] = 1
    return r


def rahmen(a, r=2):
    out = np.pad(a, ((r, r), (r, r), (0, 0)))
    out[..., 3] = 1
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    spalten = [a.split("=", 1) for a in args[1:]]

    teile = []
    for abstand, wort in (("2m", "2 m"), ("5m", "5 m"), ("8m", "8 m")):
        reihe = np.concatenate([rahmen(foto(o, abstand)) for _, o in spalten], 1)
        texte = [(12 + 858 * i, "%s  –  %s schräg von unten" % (t, wort)) for i, (t, _) in enumerate(spalten)]
        teile += [streifen(reihe.shape[1], texte), reihe]
    speichern(np.concatenate(teile, 0), os.path.join(ziel, "01-blatt.png"))

    box = (250, 40, 560, 340)                                    # x0, y0, x1, y1: das Wandfeld in den Nahfotos
    teile = []
    for abstand, wort in (("2m", "2 m schräg, zweifach"), ("front", "4 m von vorn, zweifach")):
        reihe = []
        for _, o in spalten:
            s = foto(o, abstand)[box[1]:box[3], box[0]:box[2]]
            reihe.append(rahmen(np.repeat(np.repeat(s, 2, 0), 2, 1)))
        reihe = np.concatenate(reihe, 1)
        breite = reihe.shape[1] // len(spalten)
        teile += [streifen(reihe.shape[1], [(10 + breite * i, "%s  –  %s" % (t, wort)) for i, (t, _) in enumerate(spalten)],
                           groesse=18), reihe]
    speichern(np.concatenate(teile, 0), os.path.join(ziel, "02-nah.png"))


if __name__ == "__main__":
    main()
