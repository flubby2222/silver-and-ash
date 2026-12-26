"""Vergleichsblatt aus Spielfotos: je Zeile eine Szene, von links vorher, nachher, Unterschied (verstärkt).

Belegt "sieht danach gleich aus" (Issue #1537). Ergänzt tools/png-psnr.py, das nur die Zahlen nennt.

    python tools/foto_vergleichsblatt.py <ordner-vorher> <ordner-nachher> <blatt.png> [--bilder r2 a2 a2q]
        [--ausschnitt x0,y0,x1,y1] [--verstaerkung 4]

Ohne --bilder alle PNG, die in beiden Ordnern liegen. --ausschnitt in Pixeln, Ursprung oben links; ohne Angabe das ganze
Bild. Nur Standardbibliothek (liest PNGs über tools/png_schlank.py).
"""

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import png_schlank  # noqa: E402
from foto_maskenvergleich import laden  # noqa: E402

RAND = 6


def zeilen_rgb(pfad, ausschnitt):
    b, h, px = laden(pfad)
    x0, y0, x1, y1 = ausschnitt or (0, 0, b, h)
    if not (0 <= x0 < x1 <= b and 0 <= y0 < y1 <= h):
        raise SystemExit(f"{pfad}: Ausschnitt liegt nicht im Bild {b} x {h}")
    return [[tuple(px[y * b + x][:3]) for x in range(x0, x1)] for y in range(y0, y1)]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("vorher")
    ap.add_argument("nachher")
    ap.add_argument("blatt")
    ap.add_argument("--bilder", nargs="*")
    ap.add_argument("--ausschnitt")
    ap.add_argument("--verstaerkung", type=int, default=4)
    a = ap.parse_args()
    ausschnitt = tuple(int(v) for v in a.ausschnitt.split(",")) if a.ausschnitt else None
    namen = a.bilder or sorted(set(os.listdir(a.vorher)) & set(os.listdir(a.nachher)))
    blatt, breite = [], None
    for name in (n if n.endswith(".png") else n + ".png" for n in namen):
        alt, neu = (zeilen_rgb(os.path.join(o, name), ausschnitt) for o in (a.vorher, a.nachher))
        if (len(alt), len(alt[0])) != (len(neu), len(neu[0])):
            raise SystemExit(f"{name}: Größe verschieden")
        if breite is None:
            breite = 3 * len(alt[0]) + 2 * RAND
        elif breite != 3 * len(alt[0]) + 2 * RAND:
            raise SystemExit(f"{name}: andere Breite als die Bilder davor")
        if blatt:
            blatt += [[(0, 0, 0, 255)] * breite] * RAND
        anders = 0
        for za, zn in zip(alt, neu):
            anders += sum(p != q for p, q in zip(za, zn))
            diff = [tuple(min(255, abs(u - v) * a.verstaerkung) for u, v in zip(p, q)) for p, q in zip(za, zn)]
            blatt.append([p + (255,) for p in za + [(0, 0, 0)] * RAND + zn + [(0, 0, 0)] * RAND + diff])
        print(f"{name}: {anders} von {len(alt) * len(alt[0])} Pixeln verschieden")
    with open(a.blatt, "wb") as datei:
        datei.write(png_schlank.kodieren(breite, len(blatt), [p for z in blatt for p in z]))


if __name__ == "__main__":
    main()
