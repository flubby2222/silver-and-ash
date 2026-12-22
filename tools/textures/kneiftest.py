"""Kneif-Test: Was bleibt von einem Bild, wenn man die Augen zusammenkneift? (nur numpy)

Das Bild wird auf 1/faktor verkleinert (Mittel je Block) und weich wieder vergroessert. Uebrig bleiben die grossen
Helligkeitsflecken - genau die, die sich beim Kacheln als Raster wiederholen oder die aus der Entfernung stoeren.

Aufruf:
  python kneiftest.py --out blatt.png [--faktor 8] [--kacheln 4x4] [--zoom 2] [--spalten 2] bild1.png bild2.png ...
      je Bild ein Feld: links das Original, rechts gekniffen. Bilder bis 128 x 128 gelten als Kacheln und werden erst
      'kacheln'-mal aneinandergelegt; groessere (Raumbilder) bleiben, wie sie sind.

Gedruckt wird je Datei (bei Kacheln an einer Kachel, ueber den Rand hinweg):
  Kontrast  Standardabweichung der Blockhelligkeit (0..255). Je kleiner, desto ruhiger die Flaeche.
  Spitze    staerkste Abweichung eines Blocks vom Mittel. Ein einzelner hoher Wert ist ein Motiv, das sich meldet.
Vergleichswerte sind die vorhandenen Texturen unter assets/textures/.
"""
import argparse
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kachelblatt  # noqa: E402

GEWICHT = np.array([0.299, 0.587, 0.114])


def verkleinern(rgb, faktor):
    """Mittel je faktor x faktor Block; ueberzaehlige Zeilen und Spalten am Ende fallen weg."""
    h, w = rgb.shape[0] // faktor * faktor, rgb.shape[1] // faktor * faktor
    a = rgb[:h, :w].astype(float).reshape(h // faktor, faktor, w // faktor, faktor, 3)
    return a.mean(axis=(1, 3))


def vergroessern_weich(klein, faktor):
    """Bilinear zurueck auf die alte Groesse."""
    def achse(a, n, ax):
        t = np.clip((np.arange(n * faktor) + 0.5) / faktor - 0.5, 0, n - 1)
        i = np.minimum(t.astype(int), max(n - 2, 0))
        f = (t - i).reshape([-1 if k == ax else 1 for k in range(a.ndim)])
        return np.take(a, i, axis=ax) * (1 - f) + np.take(a, np.minimum(i + 1, n - 1), axis=ax) * f

    a = achse(klein, klein.shape[0], 0)
    a = achse(a, klein.shape[1], 1)
    return np.clip(a + 0.5, 0, 255).astype(np.uint8)


def masse(rgb, faktor):
    """(Kontrast, Spitze) der Blockhelligkeit."""
    hell = verkleinern(rgb, faktor) @ GEWICHT
    d = hell - hell.mean()
    return float(d.std()), float(np.abs(d).max())


def feld(pfad, faktor, kx, ky, zoom):
    a = kachelblatt.lesen(pfad)
    kachel = max(a.shape[:2]) <= 128
    bild = np.tile(a, (ky, kx, 1)) if kachel else a
    klein = verkleinern(bild, faktor)
    matt = vergroessern_weich(klein, faktor)
    orig = bild[:matt.shape[0], :matt.shape[1]]
    z = zoom if kachel else 1
    orig, matt = kachelblatt.vergroessern(orig, z), kachelblatt.vergroessern(matt, z)
    steg = np.zeros((orig.shape[0], 8, 3), np.uint8)
    steg[:] = kachelblatt.STEIN[1]
    return np.concatenate([orig, steg, matt], axis=1), masse(a, faktor)


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("dateien", nargs="+")
    ap.add_argument("--out", required=True)
    ap.add_argument("--faktor", type=int, default=8)
    ap.add_argument("--kacheln", default="4x4")
    ap.add_argument("--zoom", type=int, default=2)
    ap.add_argument("--spalten", type=int, default=2)
    a = ap.parse_args(argv)
    kx, ky = (int(v) for v in a.kacheln.split("x"))
    felder, texte = [], []
    for p in a.dateien:
        bild, (kontrast, spitze) = feld(p, a.faktor, kx, ky, a.zoom)
        name = os.path.splitext(os.path.basename(p))[0]
        print("%-28s Kontrast %5.2f  Spitze %5.2f" % (name, kontrast, spitze))
        felder.append(bild)
        texte.append("%s  k %.1f  s %.1f" % (name.replace("catacomb_", "").replace("_", " "), kontrast, spitze))
    rand, kopf = 12, 24
    fh, fw = max(f.shape[0] for f in felder), max(f.shape[1] for f in felder)
    spalten = min(a.spalten, len(felder))
    zeilen = (len(felder) + spalten - 1) // spalten
    blatt = np.zeros((zeilen * (fh + kopf + rand) + rand, spalten * (fw + rand) + rand, 3), np.uint8)
    blatt[:] = kachelblatt.STEIN[2]
    for i, (f, t) in enumerate(zip(felder, texte)):
        y, x = rand + (i // spalten) * (fh + kopf + rand), rand + (i % spalten) * (fw + rand)
        blatt[y:y + f.shape[0], x:x + f.shape[1]] = f
        kachelblatt.schreibe_text(blatt, x, y + f.shape[0] + 6, t)
    kachelblatt.schreiben(a.out, blatt)
    print("Blatt:", a.out)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
