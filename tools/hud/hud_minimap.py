"""Rahmen der Minimap und die Nordmarke (Issue #1463, Aufbau nach Fassung C der Probe #992).

Aufruf (nach hud_lanze.py):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_minimap.py [-- <Ausgabeordner>]

Haengt frame_minimap und minimap_north an assets/hud/hud_parts(.png|.json) und _x2. Der Rahmen ist ein Achteck im Metall der
heutigen HUD-Teile (tools/design/metall.py: Relief, Nieten nach der Setzregel), innen durchsichtig: die Karte zeichnet das Spiel
darunter. Masse wie MinimapLayout in Core: 124 x 124, Ecken 36 gebrochen. Zeichnen, Packen und Anhaengen kommen aus hud_lanze.py.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import hud_lanze as L  # noqa: E402
from hud_lanze import M, render  # noqa: E402

L.MARK = "tools/hud/hud_minimap.py"

X, Y = 6, 350               # Entwurfslage: unten links mit 6 Abstand
SIZE, CUT = 124, 36         # MinimapLayout.Size und .Cut
RIM = 3.5                   # Staerke wie beim Wappenschild
DISC = 13                   # Durchmesser der Nordmarke
LETTER = ("X...X", "XX..X", "XX..X", "X.X.X", "X..XX", "X..XX", "X...X")


def frame(f):
    # Nieten an den acht Ecken wie bei den Waffennischen (M.rechteck mit ecke saesse sie mitten auf die Schraegen).
    octagon = M.Form(list(M.rechteck(X, Y, SIZE, SIZE, ecke=CUT)))
    f.metall(octagon, RIM, M.SILBER, grund=None)


def north(f):
    cx, cy, r = 200 + DISC / 2, 200 + DISC / 2, DISC / 2
    disc = [(cx + r * math.cos(2 * math.pi * i / 24), cy + r * math.sin(2 * math.pi * i / 24)) for i in range(24)]
    f.metall(disc, 2, M.SILBER, grund=M.GRUND, deck=1, nieten=False)
    for row, line in enumerate(LETTER):
        for column, pixel in enumerate(line):
            if pixel == "X":
                f.fuellen(M.rechteck(204 + column, 203 + row, 1, 1), M.SILBER[5])


def parts():
    """(Name, Ausschnitt x, y, w, h, Zeichner, body)."""
    yield "frame_minimap", (X - 1, Y - 1, SIZE + 2, SIZE + 2), frame, [1, 1, SIZE, SIZE]
    yield "minimap_north", (199, 199, DISC + 2, DISC + 2), north, None


def main():
    listed = list(parts())
    for atlas_name, factor in (("hud_parts", 1), ("hud_parts_x2", 2)):
        L.append(atlas_name, factor, [(name, box, render(box, factor, draw), body) for name, box, draw, body in listed])


if __name__ == "__main__":
    main()
