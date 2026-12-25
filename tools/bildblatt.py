"""Vergleichsblatt aus vorhandenen Bildern (Vorher/Nachher): Zeilen mit Beschriftung, je Kachel Ausschnitt und Vergroesserung.

Aufruf (Blenders Python, wegen Schrift und numpy):
  blender --background --python tools/bildblatt.py -- --out blatt.png [--titel "Text"] [--spalten "1 m,3 m"]
      --zeile "vorher=a.png@300:100:560:380*2,b.png" --zeile "nachher=c.png@300:100:560:380*2,d.png" ...

Je Kachel: <pfad>[@x0:y0:x1:y1][*faktor] - Ausschnitt in Bildpunkten von oben links, dann harte Vergroesserung
(Nachbarpunkt, wie im Spiel). Zeilen beginnen links mit ihrer Beschriftung; --spalten beschriftet die Spalten.
"""
import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "models"))
sys.path.append(HERE)
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree
import numpy as np  # noqa: E402

import blatt  # noqa: E402
from psx import load_png, save_png  # noqa: E402

HINTERGRUND = (34, 32, 38)
RAND, KOPF, LINKS = 8, 40, 150


def kachel(spec):
    faktor = 1
    if "*" in spec:
        spec, f = spec.rsplit("*", 1)
        faktor = int(f)
    ausschnitt = None
    if "@" in spec:
        spec, a = spec.rsplit("@", 1)
        ausschnitt = [int(v) for v in a.split(":")]
    bild = load_png(os.path.abspath(spec))[::-1]
    if ausschnitt:
        x0, y0, x1, y1 = ausschnitt
        bild = bild[y0:y1, x0:x1]
    return np.repeat(np.repeat(bild, faktor, 0), faktor, 1)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--titel", default="")
    ap.add_argument("--spalten", default="")
    ap.add_argument("--zeile", action="append", required=True)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

    zeilen = []
    for z in args.zeile:
        name, bilder = z.split("=", 1)
        zeilen.append((name, [kachel(b) for b in bilder.split(",")]))
    n = max(len(k) for _, k in zeilen)
    breiten = [max(k[i].shape[1] for _, k in zeilen if i < len(k)) for i in range(n)]
    hoehen = [max(k.shape[0] for k in kacheln) for _, kacheln in zeilen]
    spalten = args.spalten.split(",") if args.spalten else []
    oben = (KOPF if args.titel else RAND) + (KOPF if spalten else 0)
    w = LINKS + sum(breiten) + RAND * (n + 1)
    h = oben + sum(hoehen) + RAND * (len(zeilen) + 1)
    blatt_bild = np.full((h, w, 3), HINTERGRUND, float)
    if args.titel:
        blatt.text(blatt_bild, args.titel, RAND, 2, size=22, bold=True)
    x = LINKS + RAND
    for i, s in enumerate(spalten[:n]):
        blatt.text(blatt_bild, s.strip(), x, oben - KOPF, size=18)
        x += breiten[i] + RAND
    y = oben + RAND
    for (name, kacheln), hoehe in zip(zeilen, hoehen):
        blatt.text(blatt_bild, name, RAND, y + 4, size=20, bold=True)
        x = LINKS + RAND
        for i, k in enumerate(kacheln):
            blatt.blit(blatt_bild, k, x, y)
            x += breiten[i] + RAND
        y += hoehe + RAND
    save_png(blatt_bild[::-1], os.path.abspath(args.out))


if __name__ == "__main__":
    main()
