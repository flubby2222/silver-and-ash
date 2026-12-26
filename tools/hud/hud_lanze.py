"""Lebensbalken A: Wappenschild, Glaslanze, Erfahrungsleiste, Stufenraute (Issue #1630, Entwurf #1577).

Aufruf (nach hud_teile.py, hud_atlas_doppelt.py, hud_lebensbalken.py und den vier Waffenzeichen-Skripten):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_lanze.py [-- <Ausgabeordner>]

Die Teile entstehen mit tools/design/metall.py (Relief, Nieten nach der Setzregel, Blutglas) in Entwurfs-Einheiten (854 x 480):
einfach (Faktor 1) fuer assets/hud/hud_parts.(png|json) und doppelt (Faktor 2) fuer hud_parts_x2 - beide gerechnet, nicht
vergroessert. Das Skript nimmt Teile gleichen Namens und seine eigenen (Feld "source") heraus und haengt seine unten an; zwei Laeufe
sind bitgleich. Die Lagen (layoutX/Y) sind die des Entwurfs; Nieten auf dem Balken (life_rivet, life_rivet_top) setzt das Spiel.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "design"))

from glb_bild import png_lesen, png_schreiben  # noqa: E402
import metall as M  # noqa: E402

SRC = os.path.join(REPO, "assets", "hud")
OUT = os.path.join(sys.argv[sys.argv.index("--") + 1], "hud") if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else SRC
MARK = "tools/hud/hud_lanze.py"
LEVEL_TEXT = list(M.GOLD[7])            # Stufenzahl in der Raute (game.text.level)

# Masse in Entwurfs-Einheiten. Die Lanze beginnt bei BX; ihr Balken (Glas) ist LONGEST lang gezeichnet und endet mit dem Stueck
# CAP unter der Spitze (Spiel: Breite von life_cap_empty).
BX, BY, BH, TIP = 44, 11, 19, 13
LONGEST, CAP = 240, 11                  # gezeichnete Laenge: ueber LifeBar.LongestLength (204), das Spiel schneidet
FAR = 300                               # Lanze, die ueber jeden Zuschnitt hinausreicht (gerades Stueck)
TICK_EMPTY = (105, 91, 97)
XP_Y, XP_A, XP_B = 34, 52, 129          # Erfahrungsleiste und ihr Glas
XP_ROW = [M.GOLD[i] for i in (1, 1, 2, 4, 5, 5, 7, 7)]
RIVET_COLUMN = 100                      # Spalte, in der die Niete fuer den Zuschnitt gerechnet wird (Mitte bei BX + 100,5)


def render(box, factor, draw):
    """Zeichnet `draw` einmal auf Schwarz, einmal auf Weiss und gewinnt daraus Farbe und Deckung des Ausschnitts `box`."""
    shots = []
    for ground in (0, 255):
        area = M.Flaeche(np.full((480, 854, 3), ground, np.uint8), factor)
        draw(area)
        assert not area.nieten_pruefen(), area.nieten_pruefen()
        x, y, w, h = [int(v * factor) for v in box]
        shots.append(area.a[y:y + h, x:x + w].astype(int))
    black, white = shots
    alpha = np.clip(255 - (white - black).max(2), 0, 255)
    colour = np.where(alpha[..., None] > 0, np.rint(black * 255.0 / np.maximum(alpha, 1)[..., None]), 0)
    image = np.zeros(black.shape[:2] + (4,), np.uint8)
    image[..., :3] = np.clip(colour, 0, 255)
    image[..., 3] = alpha
    return image


def shield(ground):
    def draw(f):
        f.metall(M.schild(6, 6, 46, 50), 3.5, grund=ground, deck=1)
        f.fuellen(M.rechteck(18, 34, 22, max(1 / f.s, .8)), M.SILBER[2])
    return draw


def lance(width):
    return M.lanze(BX, BY, width, BH, links=False, tief=TIP)


def frame(width, extra=()):
    return lambda f: f.metall(lance(width), 3, grund=None, dazu=extra)


def inside(f, width):
    """Innenmaske der Lanze ohne die Knoten ihrer Nieten (das Glas darf sie nicht ueberdecken), ohne die Lanze zu zeichnen."""
    scratch = M.Flaeche(np.zeros((480, 854, 3), np.uint8), f.s)
    return scratch.metall(lance(width), 3, grund=None)


def bar(share):
    """Gerades Stueck des Glases: Rautenscheiben wie im Entwurf, voll oder leer."""
    def draw(f):
        f.glas(inside(f, FAR), share, "x", BX, BX + FAR, blei=8, saat=2, fuge=2)
    return draw


def cap(share, lead):
    """Das Glas unter der Spitze: eine eigene Scheibe mit Bleisteg davor (sie passt so an jede Laenge des Balkens)."""
    def draw(f):
        mask = inside(f, LONGEST + 2)
        f.glas(mask, share, "x", BX, BX + LONGEST + CAP, blei=None)
        m, x0, y0 = mask
        column = np.zeros(m.shape, bool)
        left = int((BX + LONGEST - CAP) * f.s) - x0
        column[:, left:left + max(1, int(f.s))] = True
        f.setzen(m & column, x0, y0, lead)
    return draw


def flat(colour, box):
    return lambda f: f.fuellen(M.rechteck(*box), colour)


def rivet(edge, box):
    """Nur, was die Niete gegenueber dem glatten Rahmen aendert: Knoten, Kuppe und dunkler Ring."""
    def at(factor):
        along = (RIVET_COLUMN + .5) / (FAR - TIP)
        plain = render(box, factor, frame(FAR))
        riveted = render(box, factor, frame(FAR, [(edge, along if edge == 1 else 1 - along)]))
        only = riveted.copy()
        only[(plain == riveted).all(2)] = 0
        return only
    return at


def xp_frame(f):
    f.metall(M.lanze(BX, XP_Y, 92, 8, links=False, rechts=False), 1.5)


def xp_bar(share):
    def draw(f):
        scratch = M.Flaeche(np.zeros((480, 854, 3), np.uint8), f.s)
        mask = scratch.metall(M.lanze(BX, XP_Y, 92, 8, links=False, rechts=False), 1.5)
        f.glas(mask, share, "x", XP_A, XP_B, reihe=XP_ROW)
    return draw


def badge(f):
    f.metall(M.raute(136, 38, 11), 2, M.GOLD, deck=1)


def skill(f):
    f.metall(M.rechteck(156, 31, 14, 14, 4), 1.5, deck=1)       # zu klein fuer Nieten


def parts():
    """(Name, Ausschnitt x, y, w, h, Zeichner oder None, body oder None). Zeichner: Funktion einer Flaeche; `rivet` liefert selbst."""
    cap_x = BX + LONGEST - CAP
    end_x = BX + LONGEST - 17
    rivet_x = BX + RIVET_COLUMN - 3
    listed = [
        ("frame_shield", (5, 5, 48, 52), shield(M.GRUND), [1, 1, 46, 50]),
        ("frame_shield_low", (5, 5, 48, 52), shield(M.BLUT[2]), [1, 1, 46, 50]),
        ("frame_life", (BX - 3, 10, LONGEST - 14, 22), frame(FAR), [0, 1, LONGEST + 6, 19]),
        # Eine leere Spalte rechts der Spitze: der Rumpf des Rahmens (0 bis LONGEST + 6) bleibt so innerhalb beider Teile.
        ("life_frame_end", (end_x, 10, 21, 22), frame(LONGEST + 2), None),
        ("life_bar_empty", (BX, 14, LONGEST - CAP, 13), bar(0), None),
        ("life_bar_full", (BX, 14, LONGEST - CAP, 13), bar(1), None),
        ("life_cap_empty", (cap_x, 14, CAP, 13), cap(0, (16, 11, 20)), None),
        ("life_cap_full", (cap_x, 14, CAP, 13), cap(1, M.BLUT[2]), None),
        ("life_tick_full", (54, 15, 1, 7), flat(M.TINTE, (54, 15, 1, 7)), None),
        ("life_tick_empty", (54, 15, 1, 7), flat(TICK_EMPTY, (54, 15, 1, 7)), None),
        ("life_tick_long_full", (74, 15, 1, 11), flat(M.TINTE, (74, 15, 1, 11)), None),
        ("life_tick_long_empty", (74, 15, 1, 11), flat(TICK_EMPTY, (74, 15, 1, 11)), None),
        ("life_rivet", (rivet_x, 24, 7, 7), None, None),
        ("life_rivet_top", (rivet_x, 10, 7, 7), None, None),
        ("frame_xp", (BX - 1, XP_Y - 1, 94, 10), xp_frame, [6, 1, XP_B - XP_A + 6, 8]),
        ("xp_empty", (XP_A, XP_Y + 2, XP_B - XP_A, 4), xp_bar(0), None),
        ("xp_full", (XP_A, XP_Y + 2, XP_B - XP_A, 4), xp_bar(1), None),
        ("frame_badge", (124, 26, 24, 24), badge, [1, 1, 22, 22]),
        ("frame_skill_0", (155, 30, 16, 16), skill, [1, 1, 14, 14]),
    ]
    edges = {"life_rivet": 4, "life_rivet_top": 1}
    for name, box, draw, body in listed:
        yield name, box, rivet(edges[name], box) if draw is None else (lambda factor, b=box, d=draw: render(b, factor, d)), body


def pack(images, width):
    order = sorted(range(len(images)), key=lambda k: (-images[k][0].shape[0], images[k][1]))
    x = y = row = 0
    place = {}
    for k in order:
        h, w = images[k][0].shape[:2]
        if x + w > width:
            x, y, row = 0, y + row + 1, 0
        place[k] = (x, y)
        x += w + 1
        row = max(row, h)
    return place, y + row


def append(atlas_name, factor, made, drop=()):
    table = json.load(open(os.path.join(SRC, atlas_name + ".json"), encoding="utf-8"))
    atlas = png_lesen(os.path.join(SRC, atlas_name + ".png"))
    names = {name for name, *_ in made}
    keep = [p for p in table["parts"] if p.get("source") != MARK and p["name"] not in names and p["name"] not in drop]
    base = max(p["y"] + p["h"] for p in keep)
    images = [(image, name) for name, _, image, _ in made]
    place, height = pack(images, table["width"])
    top = base + 1
    grown = np.zeros((top + height, table["width"], 4), np.uint8)
    grown[:base] = atlas[:base]
    for k, (name, box, image, body) in enumerate(made):
        x, y = place[k]
        grown[top + y:top + y + image.shape[0], x:x + image.shape[1]] = image
        entry = {"name": name, "x": x, "y": top + y, "w": image.shape[1], "h": image.shape[0],
                 "layoutX": box[0] * factor, "layoutY": box[1] * factor}
        if body is not None:
            entry["body"] = [v * factor for v in body]
        entry["source"] = MARK
        keep.append(entry)
    table["parts"] = keep
    table["height"] = int(grown.shape[0])
    table["game"]["text"]["level"] = LEVEL_TEXT
    os.makedirs(OUT, exist_ok=True)
    png_schreiben(os.path.join(OUT, atlas_name + ".png"), grown)
    with open(os.path.join(OUT, atlas_name + ".json"), "w", newline="\n", encoding="utf-8") as f:
        f.write(json.dumps(table, indent=1, ensure_ascii=False) + "\n")
    print(atlas_name, "Teile", len(keep), "Atlas", table["width"], "x", table["height"], flush=True)


def main():
    listed = list(parts())
    for atlas_name, factor in (("hud_parts", 1), ("hud_parts_x2", 2)):
        append(atlas_name, factor, [(name, box, make(factor), body) for name, box, make, body in listed])


if __name__ == "__main__":
    main()
