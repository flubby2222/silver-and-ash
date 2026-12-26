"""Zeichnet die Farbtafel der Waffenpalette (assets/palette/waffenpalette.json): je Reihe eine Zeile mit Name, Feldern und Farbwert.

Aufruf (Blenders Python wegen der Schrift):
  blender --background --python tools/palette/waffentafel.py -- --out docs/design/waffenpalette.png
"""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.append(os.path.join(ROOT, "tools"))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree

import bpy  # noqa: E402
import numpy as np  # noqa: E402

import blatt  # noqa: E402
from psx import save_png  # noqa: E402

FELD, HOCH, LINKS, RAND, ZEILE, KOPF = 76, 48, 200, 16, 76, 56


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    with open(os.path.join(ROOT, "assets", "palette", "waffenpalette.json"), encoding="utf-8") as f:
        reihen = json.load(f)["reihen"]
    breite = LINKS + max(len(r["farben"]) for r in reihen) * FELD + RAND
    hoehe = KOPF + len(reihen) * ZEILE + RAND
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bild = np.zeros((hoehe, breite, 3)) + (27, 26, 30)              # von oben nach unten, Werte 0 bis 255
    blatt.text(bild, "Waffenpalette", RAND, 8, 28, (233, 216, 176), bold=True)
    for i, reihe in enumerate(reihen):
        oben = KOPF + i * ZEILE
        blatt.text(bild, reihe["name"], RAND, oben + 8, 20)
        for j, farbe in enumerate(reihe["farben"]):
            x = LINKS + j * FELD
            bild[oben:oben + HOCH, x:x + FELD - 4] = farbe
            blatt.text(bild, "%02x%02x%02x" % tuple(farbe), x + 6, oben + HOCH, 14, (170, 168, 172))
    save_png(bild[::-1], os.path.abspath(args.out))


main()
