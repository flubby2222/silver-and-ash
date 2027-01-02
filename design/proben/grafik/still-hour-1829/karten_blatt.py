"""Kartenbilder des Probestuecks #1829 in Spielgroesse (126 x 44 je Bildfenster) neben vorhandenen Gegenstaenden.

Untergrund wie im Bildfenster der Karte (tools/models/kartenbild_blatt.grund: Stufenfarbe, nach unten gerastert).
Oben einfach (Spielgroesse bei 854 x 480), darunter vierfach. Dazu ansichten/texturen.png (A, B; achtfach).

Aufruf (reines Python mit numpy; Blenders Python genuegt):
  <blender-python> design/proben/grafik/still-hour-1829/karten_blatt.py <ref-ordner mit RedThread.png>
vorher:
  python tools/blender-start.py --temp tmp/t tools/models/kartenbild.py -- --out <hier>/karten --modelle <hier>/modelle
      --tabelle <hier>/karten.json
"""

import importlib.util
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
spec = importlib.util.spec_from_file_location("kb", os.path.join(REPO, "tools", "models", "kartenbild_blatt.py"))
KB = importlib.util.module_from_spec(spec)
spec.loader.exec_module(KB)
sys.path.insert(0, os.path.join(REPO, "tools", "models"))
import raumbild as R  # noqa: E402

KARTEN = os.path.join(REPO, "assets", "hud", "karten")
COMMON, EPIC, LEGENDARY, VAMPIRIC = (96, 170, 104), (174, 119, 209), (234, 128, 38), (175, 25, 35)
REIHEN = [
    [(os.path.join(HERE, "karten", "StillHourA.png"), LEGENDARY), (os.path.join(sys.argv[1], "RedThread.png"), LEGENDARY),
     (os.path.join(KARTEN, "IronFlask.png"), COMMON), (os.path.join(KARTEN, "AshenHeart.png"), VAMPIRIC)],
    [(os.path.join(HERE, "karten", "StillHourB.png"), LEGENDARY), (os.path.join(KARTEN, "HuntersEye.png"), EPIC),
     (os.path.join(KARTEN, "BladeParry.png"), EPIC), (os.path.join(KARTEN, "SilverRosary.png"), COMMON)],
]


def fenster(pfad, stufe):
    bild = KB.LB.read_png(pfad)
    out = KB.grund(126, 44, stufe)
    KB.drauf(out, bild, (126 - bild.shape[1]) // 2, (44 - bild.shape[0]) // 2)
    return np.pad(out[..., :3], ((2, 2), (2, 2), (0, 0)))


def main():
    reihen = [np.concatenate([fenster(p, s) for p, s in reihe], axis=1) for reihe in REIHEN]
    eins = np.concatenate(reihen, axis=0)
    vier = np.repeat(np.repeat(eins, 4, 0), 4, 1)
    h1, w1 = eins.shape[:2]
    blatt = np.zeros((h1 + 16 + vier.shape[0], vier.shape[1], 3), np.uint8)
    blatt[8:8 + h1, 8:8 + w1] = eins
    blatt[h1 + 16:] = vier
    R.speichern(os.path.join(HERE, "ansichten", "karten.png"), blatt)
    texturen = [R.bild_lesen(os.path.join(HERE, "modelle", f"still_hour_{n}.png"))[..., :3] for n in "ab"]
    gross = [np.pad(np.repeat(np.repeat(t, 8, 0), 8, 1), ((8, 8), (8, 8), (0, 0))) for t in texturen]
    R.speichern(os.path.join(HERE, "ansichten", "texturen.png"), np.concatenate(gross, axis=1))


main()
