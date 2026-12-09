"""Vergleicht zwei Fotos derselben Szene Pixel für Pixel innerhalb einer Maske (Issue #1097).

Belegt "nur diese Teile des Bildes haben sich geändert": Erlaubt sind Änderungen nur dort, wo eine der Masken-Aufnahmen
vom Grundbild abweicht (etwa `rest-sleeve-axe` vorher und nachher gegen `rest-world`: Ärmel und Pistole ohne Waffe).
Jedes geänderte Pixel außerhalb dieser Maske ist ein Befund.

    python tools/foto_maskenvergleich.py --vorher a/rest-axe.png --nachher b/rest-axe.png \
        --grund a/rest-world.png --maske a/rest-sleeve-axe.png --maske b/rest-sleeve-axe.png [--bild diff.png]

Ausgabe: Zahl der geänderten Pixel innerhalb und außerhalb der Maske, deren Rahmen. Mit --bild ein Vergleichsbild:
grün = geändert innerhalb der Maske, rot = geändert außerhalb, grau = das Nachher-Bild abgedunkelt.
Exit-Code 0: nichts außerhalb der Maske geändert; 1: Änderungen außerhalb; 2: Bilder passen nicht zusammen.
Nur Standardbibliothek (liest PNGs über tools/png_schlank.py).
"""

import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import png_schlank  # noqa: E402


def laden(pfad):
    with open(pfad, "rb") as datei:
        gelesen = png_schlank.lesen(datei.read())
    if gelesen is None:
        raise ValueError(f"{pfad}: PNG-Format nicht unterstützt")
    b, h, ft, roh, pal = gelesen
    return b, h, png_schlank.als_rgba(b, h, ft, roh, pal)


def rahmen(stellen, breite):
    if not stellen:
        return "-"
    xs = [i % breite for i in stellen]
    ys = [i // breite for i in stellen]
    return f"x {min(xs)}..{max(xs)}, y {min(ys)}..{max(ys)}"


def main(args):
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    p =argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("--vorher", required=True)
    p.add_argument("--nachher", required=True)
    p.add_argument("--grund", required=True, help="Bild ohne die maskierten Teile (etwa rest-world.png)")
    p.add_argument("--maske", action="append", required=True, help="Bild mit den Teilen, deren Pixel sich ändern dürfen; mehrfach")
    p.add_argument("--bild", help="Vergleichsbild schreiben")
    a = p.parse_args(args)

    b, h, vorher = laden(a.vorher)
    groessen = {(b, h)}
    _, _, nachher = laden(a.nachher)
    bg, hg, grund = laden(a.grund)
    groessen.add((bg, hg))
    masken = []
    for pfad in a.maske:
        bm, hm, px = laden(pfad)
        groessen.add((bm, hm))
        masken.append(px)
    if len(groessen) != 1 or len(nachher) != len(vorher):
        print(f"Bildgrößen passen nicht zusammen: {sorted(groessen)}")
        return 2

    erlaubt = [any(m[i] != grund[i] for m in masken) for i in range(b * h)]
    innen, aussen = [], []
    for i in range(b * h):
        if vorher[i] != nachher[i]:
            (innen if erlaubt[i] else aussen).append(i)

    print(f"Maske: {sum(erlaubt)} von {b * h} Pixeln")
    print(f"geändert innerhalb der Maske: {len(innen)} ({rahmen(innen, b)})")
    print(f"geändert außerhalb der Maske: {len(aussen)} ({rahmen(aussen, b)})")

    if a.bild:
        px = [(r // 3, g // 3, bl // 3, 255) for (r, g, bl, _) in nachher]
        for i in innen:
            px[i] = (0, 200, 0, 255)
        for i in aussen:
            px[i] = (255, 0, 0, 255)
        with open(a.bild, "wb") as datei:
            datei.write(png_schlank.kodieren(b, h, px))
        print(f"Vergleichsbild: {a.bild}")

    return 1 if aussen else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
