"""Grund hinter der Munitionszahl (Issue #1550): die Lanze des Geldfelds, nur kuerzer.

Aufruf (nach hud_boss.py):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_munition.py [-- <Ausgabeordner>]

Haengt das Teil frame_rounds an assets/hud/hud_parts(.png|.json) und _x2 an und laesst alle anderen Teile, wie sie sind; zwei
Laeufe sind bitgleich. Zeichnung, Silber, Nieten, Grund und Spitzen sind die von frame_currency (hud_arkade.py); anders ist nur
die Breite: 74 statt 126, so breit wie die beiden mittleren Waffennischen, ueber denen das Feld steht.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import hud_arkade as A  # noqa: E402
from hud_arkade import L, render  # noqa: E402

L.MARK = "tools/hud/hud_munition.py"

# Entwurfslage (854 x 480): Koerper mittig ueber der Waffenreihe, sein unterer Rand 6 ueber den Nischenspitzen.
BOX = (735, 392, 80, 36)
BODY = [3, 5, 74, 28]


def main():
    x, y, width, height = BOX
    draw = A.lance(x + BODY[0], y + BODY[1], BODY[2], BODY[3], 11, 2.6)
    for atlas_name, factor in (("hud_parts", 1), ("hud_parts_x2", 2)):
        L.append(atlas_name, factor, [("frame_rounds", BOX, render(BOX, factor, draw), BODY)])


if __name__ == "__main__":
    main()
