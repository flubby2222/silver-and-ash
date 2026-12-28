"""Gorms Lebensbalken im neuen HUD: die Glaslanze an beiden Enden spitz (Issue #1711).

Aufruf (nach hud_arkade.py):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_boss.py \
      -- <Ausgabeordner> [--variante A|B]   (der Ausgabeordner zuerst; "assets" = Einbau)

A: die Lanze des Spielers, symmetrisch, breit, mit schmaler Silberfassung.
B: dieselbe Lanze, in der Mitte Gorms Gitterhelm als Silberrelief (er teilt das Glas in zwei Fenster), die Spitzen an Ketten,
   die aus dem oberen Bildrand haengen ("the Chained").
Die Teile heissen frame_boss (der lange Rahmen, body = die Lanze) und boss_*; das Spiel setzt den Balken aus Stuecken
zusammen, die es nur von rechts beschneidet (wie den des Spielers), und liest die Lagen aus layoutX/Y: Spitze der Lanze =
frame_boss.layoutX + body.x, die Ketten haengen mit dieser Spalte an den Spitzen. Ohne Ausgabeordner schreibt das Skript nach
assets/hud (Einbau).

Eingebaut ist A. HudLayout setzt nur A zusammen; der Aufbau fuer Helm und Ketten (B) liegt in
design/proben/grafik/gorm-balken-1711/einbau.patch.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import hud_lanze as L  # noqa: E402
from hud_lanze import M, render  # noqa: E402

L.MARK = "tools/hud/hud_boss.py"
OLD = ("boss_empty", "boss_full")   # der rechteckige Balken vor #1711 (hud_teile.py), archiviert unter design/archiv/

VARIANT = sys.argv[sys.argv.index("--variante") + 1] if "--variante" in sys.argv else "A"

X0 = 100                        # linke Spitze in der Zeichnung
Y0 = {"A": 11, "B": 15}[VARIANT]
H, TIP, THICK = 17, 11, 2.5     # Hoehe der Lanze, Laenge der Spitze, Fassung
LONGEST = 360                   # breiteste Lanze (21:9); schmalere Fenster schneiden
FAR = 440                       # gerade Lanze, aus der die langen Stuecke geschnitten werden
END, CAP = 17, 11               # rechtes Ende des Rahmens und das Glas unter der rechten Spitze
REF = 300                       # Laenge der Lanze, aus der das rechte Ende stammt
PAD = 3                         # Rand um die Teile (Nieten, Umriss)
FLASH = [M.BLUT[7]] * 8        # frisch getroffen: ruhig und hell, ohne Blei
TICK_EMPTY = L.TICK_EMPTY
RIVET_AT = 100.5                # Spalte (ab der linken Spitze), an der die Niete gerechnet wird


def lance(width):
    """Beidseitig spitz, Nieten nur an den Spitzen: die an den Teilstrichen setzt das Spiel."""
    shape = M.lanze(X0, Y0, width, H, tief=TIP)
    shape.offen = {1, 4}        # obere und untere Kante nicht selbst teilen
    return shape


def frame(width, extra=()):
    return lambda f: f.metall(lance(width), THICK, grund=None, dazu=extra)


def inside(f, width):
    """Innenmaske ohne die Knoten der Nieten: das Spiel zeichnet den Rahmen ueber das Glas."""
    scratch = M.Flaeche(np.zeros((480, 854, 3), np.uint8), f.s)
    return scratch.metall(lance(width), THICK, grund=None, nieten=False)


GLASS_Y, GLASS_H = Y0 + 2, H - 4


def glass(share, reihe=None):
    """Rautenscheiben wie beim Spieler; `reihe` fuer den hellen Treffer (ruhige helle Scheiben, oben eine helle Kante)."""
    def paint(f, mask):
        f.glas(mask, share, "x", X0, X0 + FAR, reihe=reihe or M.BLUT, blei=None if reihe else 8, saat=2, fuge=2)
        if reihe:
            m, x0, y0 = mask
            top = np.zeros(m.shape, bool)
            top[max(0, int((GLASS_Y + .5) * f.s) - y0):max(0, int((GLASS_Y + 2) * f.s) - y0)] = True
            f.setzen(m & top, x0, y0, M.HELL)
    return paint


def left_glass(paint):
    """Glas mit der linken Spitze."""
    return lambda f: paint(f, inside(f, FAR))


def straight_glass(paint):
    """Gerades Glas ohne Spitze (rechtes Fenster von B)."""
    return lambda f: paint(f, inside(f, FAR))


def right_glass(paint):
    """Glas unter der rechten Spitze."""
    return lambda f: paint(f, inside(f, REF))


def flat(colour, box):
    return lambda f: f.fuellen(M.rechteck(*box), colour)


def rivet(edge, box):
    """Nur, was die Niete gegenueber dem glatten Rahmen aendert (wie hud_lanze.rivet, an einer links stumpfen Lanze)."""
    def one_sided(width, extra=()):
        shape = M.lanze(X0, Y0, width, H, links=False, tief=TIP)
        return lambda f: f.metall(shape, THICK, grund=None, dazu=extra)

    def at(factor):
        width = 260
        along = RIVET_AT / (width - TIP)        # an der stumpfen Lanze zaehlt die Kante ab X0
        t = along if edge == 1 else 1 - along
        plain = render(box, factor, one_sided(width))
        riveted = render(box, factor, one_sided(width, [(edge, t)]))
        only = riveted.copy()
        only[(plain == riveted).all(2)] = 0
        return only
    return at


# ------------------------------------------------------------------ Gorms Helm als Silberrelief
HELM_W, HELM_H = 30, 27         # Zeichnung mit Bolzen und Gitter
HELM_TOP = 3                    # Lage: oberste Zeile auf dem Schirm


def helmet(f):
    """Die Frontansicht von tools/models/gorm_heads.head_eisen: Kuppel, Nietenband, zwei Sehschlitze, fuenf Gitterstaebe mit
    Querband (die Staebe haengen unter dem Kinn), Bolzen an den Schlaefen. Silberstufen des Rahmens, dunkle Fugen, kein Rot."""
    cx, ty = X0 + 40, HELM_TOP

    def poly(points, colour):
        f.fuellen([(cx + x, ty + y) for x, y in points], colour)

    def box(x, y, w, h, colour):
        poly([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], colour)

    silver, ink = M.SILBER, M.TINTE
    for s in (-1, 1):                                                    # Bolzen an den Schlaefen
        a, b = (10.5, 15) if s > 0 else (-15, -10.5)
        box(a, 8.5, b - a, 5, ink)
        box(a + .5, 9.5, b - a - 1, 1.5, silver[3])
        box(a + .5, 11, b - a - 1, 1.5, silver[1])
    outline = [(-6, -1), (6, -1), (10.5, 1.5), (12.5, 5.5), (13, 10), (12.5, 15), (10, 21), (-10, 21), (-12.5, 15),
               (-13, 10), (-12.5, 5.5), (-10.5, 1.5)]
    poly(outline, ink)
    dome_left = [(-5.5, 0), (-1, 0), (-1, 5), (-11, 5), (-9.5, 2)]
    dome_mid = [(-1, 0), (5.5, 0), (5.5, 5), (-1, 5)]
    dome_right = [(5.5, 0), (9.5, 2), (11, 5), (5.5, 5)]
    poly(dome_left, silver[4])
    poly(dome_mid, silver[3])
    poly(dome_right, silver[2])
    poly([(-11.5, 5), (-5, 5), (-5, 20), (-9.5, 20), (-11.5, 15), (-12, 10)], silver[3])      # linke Wange im Licht
    poly([(-5, 5), (5, 5), (5, 20), (-5, 20)], silver[2])
    poly([(5, 5), (11.5, 5), (12, 10), (11.5, 15), (9.5, 20), (5, 20)], silver[1])
    poly([(-9.5, 2), (-5.5, 0), (3, 0), (3, 1), (-5, 1), (-9, 3)], silver[5])                 # Lichtkante der Kuppel
    box(-.5, 0, 1, 5, silver[1])                                                              # Scheitelnaht
    box(-11.5, 4.5, 23, 3, ink)                                                               # Nietenband
    box(-11, 5, 22, 2, silver[1])
    for x in (-10, -5.5, -1, 3.5, 8):
        box(x, 5, 2, 1, silver[5])
        box(x, 6, 2, 1, silver[3])
    for s in (-1, 1):                                                                         # Sehschlitze
        a = 2 if s > 0 else -10
        box(a, 9, 8, 2.5, ink)
        box(a + .5, 11.5, 7, 1, silver[4] if s < 0 else silver[3])
    box(-.5, 8, 1, 8, silver[4])
    box(-9, 14, 18, 7, ink)                                                                   # Mundoeffnung
    for x in (-8, -4.5, -1, 2.5, 6):                                                          # fuenf Staebe
        box(x - .5, 13.5, 3, 11.5, ink)
        box(x, 14, 1, 10.5, silver[4])
        box(x + 1, 14, 1, 10.5, silver[2])
    box(-10, 19, 20, 3.5, ink)                                                                # Querband mit Nieten
    box(-9.5, 19.5, 19, 1.25, silver[4])
    box(-9.5, 20.75, 19, 1.25, silver[2])
    for x in (-8, -3.5, 1.5, 6.5):
        box(x, 20, 1.5, 1.5, silver[5])


def chain(side):
    """Kette von der Spitze schraeg nach aussen ueber den Bildrand. side -1 links, +1 rechts."""
    anchor = (X0, Y0 + H / 2)           # das Spiel legt diese Stelle auf die Spitze
    top = -6
    dx, dy = side * 9.0, top - anchor[1]
    length = math.hypot(dx, dy)
    ux, uy = dx / length, dy / length
    step, long, wide = 5.6, 8.0, 5.6

    def turned(cx, cy, points):
        return [(cx + ux * a - uy * b, cy + uy * a + ux * b) for a, b in points]

    def draw(f):
        count = int(length / step) + 1
        for i in range(count, -1, -1):
            d = 2.5 + i * step
            cx, cy = anchor[0] + ux * d, anchor[1] + uy * d
            if i % 2 == 0:                                   # Glied von vorn: Ring mit Loch
                a, b = long / 2, wide / 2
                ring = [(-a, -b * .5), (-a * .55, -b), (a * .55, -b), (a, -b * .5), (a, b * .5), (a * .55, b), (-a * .55, b),
                        (-a, b * .5)]
                grown = [(p * 1.22, q * 1.3) for p, q in ring]
                outer, x0, y0 = f.maske(turned(cx, cy, grown))
                hole, hx, hy = f.maske(turned(cx, cy, [(p * .42, q * .18) for p, q in ring]))
                open_ = np.zeros(outer.shape, bool)
                ys, xs = np.nonzero(hole)
                open_[np.clip(ys + hy - y0, 0, outer.shape[0] - 1), np.clip(xs + hx - x0, 0, outer.shape[1] - 1)] = True
                f.setzen(outer & ~open_, x0, y0, M.TINTE)
                f.metall(turned(cx, cy, ring), 1.7, grund=None, nieten=False)
            else:                                            # Glied von der Seite: Steg
                f.fuellen(turned(cx, cy, [(-4.6, -1.8), (4.6, -1.8), (4.6, 1.8), (-4.6, 1.8)]), M.TINTE)
                f.fuellen(turned(cx, cy, [(-4, -1.1), (4, -1.1), (4, 0), (-4, 0)]), M.SILBER[4])
                f.fuellen(turned(cx, cy, [(-4, 0), (4, 0), (4, 1.1), (-4, 1.1)]), M.SILBER[2])
    return draw


def parts():
    """(Name, Ausschnitt x, y, w, h, Zeichner(factor), body)."""
    gx = X0                                                  # das Glas beginnt an der Spitze
    rows = []

    def add(name, box, draw, body=None, maker=None):
        rows.append((name, box, maker or (lambda factor, b=box, d=draw: render(b, factor, d)), body))

    add("frame_boss", (X0 - PAD, Y0 - PAD, LONGEST - END + PAD, H + 2 * PAD), frame(FAR), [PAD, PAD, LONGEST - END, H])
    add("boss_end", (X0 + REF - END, Y0 - PAD, END, H + 2 * PAD), frame(REF))
    for state, share, row in (("empty", 0, None), ("full", 1, None), ("flash", 1, FLASH)):
        add(f"boss_bar_{state}", (gx, GLASS_Y, LONGEST - CAP, GLASS_H), left_glass(glass(share, row)))
        if VARIANT == "B":
            add(f"boss_mid_{state}", (X0 + 40, GLASS_Y, LONGEST // 2, GLASS_H), straight_glass(glass(share, row)))
        add(f"boss_cap_{state}", (X0 + REF - CAP, GLASS_Y, CAP, GLASS_H), right_glass(glass(share, row)))
    for name, colour in (("boss_tick_full", M.TINTE), ("boss_tick_empty", TICK_EMPTY)):
        add(name, (X0 + 60, GLASS_Y + 1, 1, GLASS_H - 2), flat(colour, (X0 + 60, GLASS_Y + 1, 1, GLASS_H - 2)))
    rivet_x = X0 + int(RIVET_AT) - 3
    for name, edge, y in (("boss_rivet", 4, Y0 + H - 5), ("boss_rivet_top", 1, Y0 - 1)):
        add(name, (rivet_x, y, 7, 7), None, maker=rivet(edge, (rivet_x, y, 7, 7)))
    if VARIANT == "B":
        helm_box = (X0 + 40 - HELM_W // 2, HELM_TOP - 1, HELM_W, HELM_H)
        add("boss_helm", helm_box, helmet)
        for name, side, x in (("boss_chain_l", -1, X0 - 14), ("boss_chain_r", 1, X0 - 4)):
            add(name, (x, 0, 18, Y0 + H // 2 + 6), chain(side))
    return rows


def main():
    listed = parts()
    for atlas_name, factor in (("hud_parts", 1), ("hud_parts_x2", 2)):
        L.append(atlas_name, factor, [(name, box, make(factor), body) for name, box, make, body in listed], drop=OLD)


if __name__ == "__main__":
    main()
