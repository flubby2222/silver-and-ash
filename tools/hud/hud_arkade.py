"""Waffenfelder als Arkade, Ausdauer und Geldfeld als Lanze (Issue #1632, Entwurf #1577 "HUD A", Teil 4).

Aufruf (nach hud_lanze.py):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_arkade.py [-- <Ausgabeordner>]

Ersetzt in assets/hud/hud_parts(.png|.json) und _x2 die Teile frame_weapon_*, frame_currency und frame_stamina. Gezeichnet mit
tools/design/metall.py (Relief, Nieten nach der Setzregel); Zeichnen, Packen und Anhaengen kommen aus hud_lanze.py.
Ein Waffenfeld ist eine Spitzbogen-Nische 38 x 42; ihr "body" ist der gerade Teil unter dem Bogenansatz (38 x 30, wie bisher),
der Bogen ragt als Schmuck darueber. So bleiben Grund (32 x 24), Nachladeschleier und Lagen im Spiel, wie sie sind.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import hud_lanze as L  # noqa: E402
from hud_lanze import M, render  # noqa: E402

L.MARK = "tools/hud/hud_arkade.py"

NICHE_W, NICHE_H, SPRING = 38, 42, 12          # Nische und Hoehe ihres Bogens
NICHE_TOP, NICHE_LEFT, NICHE_STEP = 432, 702, 36   # Entwurfslage: die Nachbarn teilen sich den Pfosten


def niche(x, colours):
    def draw(f):
        f.metall(M.bogen(x, NICHE_TOP, NICHE_W, NICHE_H, SPRING), 2.4, colours, deck=.86)
    return draw


def lance(x, y, w, h, tief, thick):
    return lambda f: f.metall(M.lanze(x, y, w, h, tief=tief), thick)


def parts():
    """(Name, Ausschnitt x, y, w, h, Zeichner, body)."""
    for i in range(4):
        x = NICHE_LEFT + i * NICHE_STEP
        for name, colours in ((f"frame_weapon_{i}", M.SILBER), (f"frame_weapon_{i}_active", M.GOLD)):
            yield name, (x - 1, NICHE_TOP - 1, NICHE_W + 2, NICHE_H + 2), niche(x, colours), [1, SPRING + 1, NICHE_W, NICHE_H - SPRING]
    yield "frame_currency", (721, 0, 132, 36), lance(724, 5, 126, 28, 11, 2.6), [3, 5, 126, 28]
    yield "frame_stamina", (244, 457, 366, 23), lance(247, 462, 360, 15, 9, 2.4), [3, 5, 360, 15]


def main():
    listed = list(parts())
    for atlas_name, factor in (("hud_parts", 1), ("hud_parts_x2", 2)):
        L.append(atlas_name, factor, [(name, box, render(box, factor, draw), body) for name, box, draw, body in listed])


if __name__ == "__main__":
    main()
