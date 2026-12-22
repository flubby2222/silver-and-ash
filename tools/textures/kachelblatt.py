"""Prueft Level-Texturen und legt sie gekachelt auf ein Blatt (nur numpy; z. B. mit Blenders Python oder in Blender).

Aufruf:
  python kachelblatt.py --out blatt.png [--zoom 3] [--kacheln 3x3] [--spalten 4] a.png b.png ...
      je Textur ein Feld mit 3 x 3 Kacheln, darunter der Dateiname.
  python kachelblatt.py --out streifen.png --reihe alt.png,neu.png,alt.png [--reihe ...] [--kacheln 1x3]
      je --reihe ein Streifen: die Kacheln nebeneinander in der genannten Folge (Naht zwischen verschiedenen Fassungen),
      jede 'ky' mal untereinander.
  python kachelblatt.py --pruefen a.png b.png ...
      Nahtmass je Datei: Sprung ueber den Kachelrand geteilt durch den staerksten Sprung innerhalb der Kachel
      (<= 1: der Rand faellt nicht auf), dazu die Fugenhoehen am linken und rechten Rand, Farbzahl und Palettenreihe.

Die Zeilen 0..63 zaehlen von oben. Die Fugenerkennung nimmt Zeilen, die im Randstreifen (je 2 Spalten) mindestens
0,9 Stufen dunkler sind als der Mittelwert der Kachel (nur Reihe Stein).
"""
import argparse
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "tools"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "grafik", "schrift"))
import png_schlank  # noqa: E402
import schrift  # noqa: E402

PALETTE = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
STEIN = np.array(next(r for r in PALETTE["grund"] if r["name"] == "Stein")["farben"])
FONT = schrift.font_a()


def lesen(pfad):
    """RGB-Feld h x w x 3 (Zeilen von oben)."""
    with open(pfad, "rb") as f:
        r = png_schlank.lesen(f.read())
    if r is None:
        raise SystemExit("nicht lesbar: " + pfad)
    b, h = r[0], r[1]
    return np.array(png_schlank.als_rgba(*r), np.uint8)[:, :3].reshape(h, b, 3)


def schreiben(pfad, rgb):
    h, w = rgb.shape[:2]
    px = [tuple(p) + (255,) for p in rgb.reshape(-1, 3).tolist()]
    os.makedirs(os.path.dirname(os.path.abspath(pfad)), exist_ok=True)
    with open(pfad, "wb") as f:
        f.write(png_schlank.kodieren(w, h, px))


def vergroessern(a, z):
    return np.repeat(np.repeat(a, z, axis=0), z, axis=1)


def schreibe_text(bild, x, y, text, farbe=None, sc=2):
    farbe = STEIN[13] if farbe is None else farbe
    for ch in text:
        if ch == " ":
            x += (schrift.SPACE + schrift.GAP) * sc
            continue
        px, gw = FONT.glyphs.get(ch, FONT.glyphs["?"])
        for gx, gy in px:
            y0, x0 = y + gy * sc, x + gx * sc
            if 0 <= y0 and y0 + sc <= bild.shape[0] and 0 <= x0 and x0 + sc <= bild.shape[1]:
                bild[y0:y0 + sc, x0:x0 + sc] = farbe
        x += (gw + schrift.GAP) * sc


def stufen(a):
    d = ((a[:, :, None, :].astype(int) - STEIN[None, None]) ** 2).sum(-1)
    return d.argmin(-1), d.min(-1) == 0


def naht(a):
    f = a.astype(float)
    spalten = np.abs(np.diff(np.concatenate([f, f[:, :1]], axis=1), axis=1)).mean(axis=(0, 2))
    zeilen = np.abs(np.diff(np.concatenate([f, f[:1]], axis=0), axis=0)).mean(axis=(1, 2))
    return (spalten[-1] / max(spalten[:-1].max(), 1e-9), zeilen[-1] / max(zeilen[:-1].max(), 1e-9))


def randfugen(a):
    """Fugenzeilen am linken und rechten Rand (Mittel je zwei Spalten), als Liste der Zeilennummern."""
    s, _ = stufen(a)
    mittel = s.mean()
    return [[y for y in range(a.shape[0]) if s[y, spalten].mean() < mittel - 0.9]
            for spalten in ([0, 1], [-2, -1])]


def pruefen(pfade):
    for p in pfade:
        a = lesen(p)
        s, exakt = stufen(a)
        x, y = naht(a)
        farben = len({tuple(c) for c in a.reshape(-1, 3).tolist()})
        links, rechts = randfugen(a)
        print("%-28s Naht x %.2f y %.2f  Farben %2d  Reihe Stein %s  Stufe %.2f +- %.2f (%d..%d)  Fugen links %s rechts %s" % (
            os.path.basename(p), x, y, farben, "ja" if exakt.all() else "NEIN %.0f%%" % (100 * exakt.mean()),
            s.mean(), s.std(), s.min(), s.max(), kurz(links), kurz(rechts)))


def kurz(zeilen):
    """Zeilennummern als Bereiche, z. B. 0-1,15-16."""
    teile = []
    for y in zeilen:
        if teile and y == teile[-1][1] + 1:
            teile[-1][1] = y
        else:
            teile.append([y, y])
    return ",".join(str(a) if a == b else "%d-%d" % (a, b) for a, b in teile) or "-"


def blatt(pfade, out, zoom, kx, ky, spalten):
    rand, kopf = 10, 24
    bilder = [vergroessern(np.tile(lesen(p), (ky, kx, 1)), zoom) for p in pfade]
    fh, fw = bilder[0].shape[:2]
    zeilen = (len(bilder) + spalten - 1) // spalten
    bild = np.zeros((zeilen * (fh + kopf + rand) + rand, spalten * (fw + rand) + rand, 3), np.uint8)
    bild[:] = STEIN[1]
    for i, (b, p) in enumerate(zip(bilder, pfade)):
        y, x = rand + (i // spalten) * (fh + kopf + rand), rand + (i % spalten) * (fw + rand)
        bild[y:y + fh, x:x + fw] = b
        schreibe_text(bild, x, y + fh + 6, os.path.splitext(os.path.basename(p))[0].replace("_", " "))
    schreiben(out, bild)


def streifen(reihen, out, zoom, ky):
    rand, kopf = 10, 24
    bilder, texte = [], []
    for reihe in reihen:
        namen = reihe.split(",")
        bilder.append(vergroessern(np.concatenate([np.tile(lesen(p), (ky, 1, 1)) for p in namen], axis=1), zoom))
        texte.append(" / ".join(os.path.splitext(os.path.basename(p))[0].replace("catacomb_", "").replace("_", " ")
                                for p in namen))
    breite = max(b.shape[1] for b in bilder) + 2 * rand
    bild = np.zeros((sum(b.shape[0] + kopf + rand for b in bilder) + rand, breite, 3), np.uint8)
    bild[:] = STEIN[1]
    y = rand
    for b, t in zip(bilder, texte):
        bild[y:y + b.shape[0], rand:rand + b.shape[1]] = b
        schreibe_text(bild, rand, y + b.shape[0] + 6, t)
        y += b.shape[0] + kopf + rand
    schreiben(out, bild)


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("dateien", nargs="*")
    ap.add_argument("--out")
    ap.add_argument("--zoom", type=int, default=3)
    ap.add_argument("--kacheln", default="3x3")
    ap.add_argument("--spalten", type=int, default=4)
    ap.add_argument("--reihe", action="append")
    ap.add_argument("--pruefen", action="store_true")
    a = ap.parse_args(argv)
    kx, ky = (int(v) for v in a.kacheln.split("x"))
    if a.pruefen:
        pruefen(a.dateien)
        return
    if not a.out:
        ap.error("--out fehlt")
    if a.reihe:
        streifen(a.reihe, a.out, a.zoom, ky)
    else:
        blatt(a.dateien, a.out, a.zoom, kx, ky, a.spalten)
    print("Blatt:", a.out)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
