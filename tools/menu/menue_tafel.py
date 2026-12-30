"""Gotische Tafel, Lebensfenster, Trennleiste, goldene Auswahl-Lanze (Issue #1631, Entwurf #1577 "Pause B") und Reiter
(Issue #1805) fuer die Fenster.

Aufruf (nach menue_teile.py und hud_atlas_doppelt.py):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/menu/menue_tafel.py [-- <Ausgabeordner>]

Ohne Ausgabeordner schreibt das Skript nach assets/menu:
  - menu_tafel(.png|.json) und menu_tafel_x2: die Tafel je Breite in Kopf, Fuss und einer Zeile dazwischen (das Spiel zieht nur diese
    Zeile auf jede Hoehe), dazu die Nieten der geraden Seiten, die Trennleiste und die vier Lebensfenster (voll und leer).
  - menu_parts(.png|.json) und _x2: die Teile "cursor" und "cursor_small" werden durch die goldene Lanze ersetzt, die Reiter
    "tab_*" von menue_teile.py (graue Kaesten mit Nieten, dort und in hud_atlas_doppelt.py weiter gezeichnet) durch Reiter im
    Stil der Tafel; dazu "tab_settings" fuer die Einstellungen.

Alles entsteht mit tools/design/metall.py (Relief, Nieten nach der Setzregel) in Entwurfs-Einheiten (854 x 480), einfach und doppelt
gerechnet, nicht vergroessert. Eine neue Fensterbreite ist eine Zeile in FRAMES. Ohne Zufall; zwei Laeufe sind bitgleich.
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

SRC = os.path.join(REPO, "assets", "menu")
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else SRC
MARK = "tools/menu/menue_tafel.py"

# Breite der Tafel -> Hoehe ihres Bogens: 240 = Lanzette (Titel, Pause, Rueckfrage), die breiten haben einen flachen Giebel.
FRAMES = {240: 160, 454: 8, 654: 12}
THICK = 4                    # Rahmenstaerke der Tafel
FILL = .8                    # Deckung des dunklen Grunds
LIP, FOOT, PAD = 12, 12, 2   # Kopf reicht so weit unter den Bogenansatz, Fuss so hoch; PAD = dunkler Umriss
RIVET_HALF = 8               # halbe Hoehe des Ausschnitts einer Seitenniete
RULE_LENGTH, RULE_THICK, RULE_END = 100, 3, 4
# Die vier Lebensfenster (x, y, Breite, Hoehe) relativ zur Gruppe; im Entwurf steht sie bei x = 80, y = 68.
WINDOWS = ((0, 28, 35, 62), (34, 0, 35, 90), (68, 0, 35, 90), (102, 28, 35, 62))
WINDOW_RIM = 2.6
LIFE_ORIGIN = (-68, -106)    # Gruppe relativ zu (Mitte, Bogenansatz) der Tafel
CURSORS = {"cursor": (208, 36, 32, 2.6, 16), "cursor_small": (136, 28, 26, 2.2, 13)}   # Zeile b x h, Lanze h, Rahmen, Spitze
# Die Reiter: eine kleine Tafel mit flachem Giebel wie das Fenster, ruhig in Silber, offen in Gold, alle gleich hoch. Je Reiter
# (x, Breite) im Entwurf, in der Reihenfolge von MenuLayout.TabShapes; eine neue Reiterbreite ist eine Zeile.
TABS = {"tab_map": (40, 120), "tab_equipment": (168, 190), "tab_settings": (40, 100)}
TAB_TOP, TAB_HEIGHT, TAB_RISE, TAB_THICK = 16, 42, 4, 2.4
TAB_PARTS = [name + state for name in TABS for state in ("", "_active")]


def render(box, factor, draw):
    """Zeichnet `draw` auf Schwarz und auf Weiss und gewinnt daraus Farbe und Deckung des Ausschnitts `box` (x, y, b, h)."""
    shots = []
    for ground in (0, 255):
        area = M.Flaeche(np.full((480, 854, 3), ground, np.uint8), factor)
        draw(area)
        assert not area.nieten_pruefen(), area.nieten_pruefen()
        x, y, w, h = [int(round(v * factor)) for v in box]
        shots.append(area.a[y:y + h, x:x + w].astype(int))
    black, white = shots
    alpha = np.clip(255 - (white - black).max(2), 0, 255)
    colour = np.where(alpha[..., None] > 0, np.rint(black * 255.0 / np.maximum(alpha, 1)[..., None]), 0)
    image = np.zeros(black.shape[:2] + (4,), np.uint8)
    image[..., :3] = np.clip(colour, 0, 255)
    image[..., 3] = alpha
    return image


def frame_form(x, y, width, rise, height):
    """Umriss der Tafel: Bogen der Hoehe `rise` ueber y + rise, darunter gerade Seiten. Die Seiten bekommen keine Zwischennieten
    (sie werden gezogen; ihre Nieten setzt das Spiel)."""
    form = M.bogen(x, y, width, rise + height, rise, n=40)
    return M.Form(form, form.nahte, offen=(2, 4))


def frame(width, rise):
    """Kopf, Fuss und Mittelzeile einer Tafel dieser Breite; Lage relativ zum Bogenansatz (Kopf) bzw. Unterkante (Fuss)."""
    x, spring, height = 100 if width > 500 else 300, 200, 200
    top = spring - rise
    form = frame_form(x, top, width, rise, height)

    def draw(f):
        f.metall(form, THICK, deck=FILL)

    yield f"crown_{width}", (x - PAD, top - PAD, width + 2 * PAD, rise + PAD + LIP), (-PAD, -rise - PAD), draw
    yield f"waist_{width}", (x - PAD, spring + LIP, width + 2 * PAD, 1), (-PAD, LIP), draw
    yield f"foot_{width}", (x - PAD, spring + height - FOOT, width + 2 * PAD, FOOT + PAD), (-PAD, -FOOT), draw


def side_rivet(left):
    """Eine Niete mit ihrem Knoten auf der linken oder rechten Seite; nur die deckenden Punkte (Grund und Seite liegen schon)."""
    x, y, width, height = 300, 140, 240, 120
    form = M.Form(M.rechteck(x, y, width, height), [(3, .5) if left else (1, .5)])
    form.einseitig = True
    edge = x - PAD if left else x + width - 12
    name = "rivet_left" if left else "rivet_right"

    def draw(f):
        f.metall(form, THICK, deck=FILL)

    return name, (edge, y + height / 2 - RIVET_HALF, 12 + PAD, 2 * RIVET_HALF), (-PAD if left else -12, -RIVET_HALF), draw


# ------------------------------------------------ Schrein des Inventars (Issue #1632, Entwurf "Inventar A" aus #1577)
BOARD_CORNER = 16            # Ecke der breiten Tafel ohne PAD
NICHES = {"niche_hand": (56, 66), "niche_bag": (60, 70)}
SHRINE_WINDOW = (190, 178, 126)    # Breite, Hoehe, Hoehe des Bogens


def board_rivet(top):
    """Wie side_rivet, auf der oberen oder unteren Kante."""
    x, y, width, height = 300, 140, 240, 120
    form = M.Form(M.rechteck(x, y, width, height), [(0, .5) if top else (2, .5)])
    form.einseitig = True
    edge = y - PAD if top else y + height - 12
    name = "rivet_top" if top else "rivet_bottom"

    def draw(f):
        f.metall(form, THICK, deck=FILL)

    return name, (x + width / 2 - RIVET_HALF, edge, 2 * RIVET_HALF, 12 + PAD), (-RIVET_HALF, -PAD if top else -12), draw


def board():
    """Die breite Tafel: vier Ecken 1:1, vier Kanten und die Mitte zum Strecken. Anker = die Ecke bzw. Kante des Rumpfs."""
    x, y, size, c = 300, 140, 200, BOARD_CORNER

    def draw(f):
        f.metall(M.rechteck(x, y, size, size, 10), THICK, deck=FILL)

    mid = x + size // 2
    midy = y + size // 2
    for name, box, offset in (
            ("board_tl", (x - PAD, y - PAD, c + PAD, c + PAD), (-PAD, -PAD)),
            ("board_tr", (x + size - c, y - PAD, c + PAD, c + PAD), (-c, -PAD)),
            ("board_bl", (x - PAD, y + size - c, c + PAD, c + PAD), (-PAD, -c)),
            ("board_br", (x + size - c, y + size - c, c + PAD, c + PAD), (-c, -c)),
            ("board_top", (x + 50, y - PAD, 1, c + PAD), (0, -PAD)),
            ("board_bottom", (x + 50, y + size - c, 1, c + PAD), (0, -c)),
            ("board_left", (x - PAD, y + 50, c + PAD, 1), (-PAD, 0)),
            ("board_right", (x + size - c, y + 50, c + PAD, 1), (-c, 0)),
            ("board_centre", (mid, midy, 1, 1), (0, 0))):
        yield name, box, offset, draw


def niche(name, gold):
    """Spitzbogen-Nische; Anker = linke obere Ecke."""
    x, y = 300, 200
    w, h = NICHES[name]

    def draw(f):
        f.metall(M.bogen(x, y, w, h, 12), 2.4, M.GOLD if gold else M.SILBER, deck=.86)

    return name + ("_gold" if gold else ""), (x - 1, y - 1, w + 2, h + 2), (-1, -1), draw


def shrine_window(glow):
    """Das Bogenfenster mit Rautenblei. `glow`: nur die Helligkeit des Glases in Weiss, das Spiel toent sie in der Stufenfarbe."""
    x, y = 300, 100
    w, h, tip = SHRINE_WINDOW

    def draw(f):
        form = M.bogen(x, y, w, h, tip)
        if glow:
            inner = M.Flaeche(np.zeros((480, 854, 3), np.uint8), f.s).metall(form, THICK, deck=1)
        else:
            inner = f.metall(form, THICK, deck=1)
        m, x0, y0 = inner
        gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
        X, Y = (gx + x0) / f.s, (gy + y0) / f.s
        lead = (((X + Y * .6) % 21) < 1.2) | (((X - Y * .6) % 21) < 1.2)
        if not glow:
            f.setzen(m & lead, x0, y0, M.TINTE)
            return
        u, v = np.floor((X + Y * .6) / 21), np.floor((X - Y * .6) / 21)
        near = np.hypot((X - x - w / 2) / 1.05, Y - (y + 116))
        step = np.clip(3 - np.floor(near / 34), 0, 3).astype(int)
        pane = ((u * 7 + v * 13) % 4).astype(int)
        for i in range(4):
            for j in range(4):
                tone = i * .085 + (j - 1.5) * .02 + .05
                f.setzen(m & ~lead & (step == i) & (pane == j), x0, y0, (255, 255, 255), tone)

    return "window_glow" if glow else "window", (x - PAD, y - PAD, w + 2 * PAD, h + 2 * PAD), (-PAD, -PAD), draw


def rule():
    x, y = 300, 200

    def draw(f):
        f.linie([(x, y), (x + RULE_LENGTH, y)], RULE_THICK)

    return "rule", (x - 1, y - 3, RULE_LENGTH + 2, 6), (-1, -3), draw


def windows(share):
    x, y = 300, 100
    forms = [M.bogen(x + dx, y + dy, w, h, 26) for dx, dy, w, h in WINDOWS]

    def draw(f):
        for i, mask in enumerate(f.metall_reihe(forms, WINDOW_RIM, deck=1)):
            f.glas(mask, share, "y", blei=8, saat=i)

    name = "life_full" if share else "life_empty"
    right = max(dx + w for dx, _, w, _ in WINDOWS)
    bottom = max(dy + h for _, dy, _, h in WINDOWS)
    return name, (x - PAD, y - PAD, right + 2 * PAD, bottom + 2 * PAD), (LIFE_ORIGIN[0] - PAD, LIFE_ORIGIN[1] - PAD), draw


def tafel_parts():
    for width, rise in FRAMES.items():
        yield from frame(width, rise)
    yield side_rivet(True)
    yield side_rivet(False)
    yield board_rivet(True)
    yield board_rivet(False)
    yield from board()
    for name in NICHES:
        yield niche(name, False)
        yield niche(name, True)
    yield shrine_window(False)
    yield shrine_window(True)
    yield rule()
    yield windows(1)
    yield windows(0)


def cursor(name):
    row_w, row_h, lance_h, thick, tip = CURSORS[name]
    x, y = 300, 200
    form = M.lanze(x, y + (row_h - lance_h) / 2, row_w, lance_h, tief=tip)

    def draw(f):
        f.metall(form, thick, M.GOLD, deck=.9)

    return name, (x - PAD, y, row_w + 2 * PAD, row_h), (x, y), draw


def tab(name, gold):
    """Ein Reiter; Ausschnitt mit PAD ringsum."""
    x, width = TABS[name]
    y = TAB_TOP
    form = M.bogen(x, y, width, TAB_HEIGHT, TAB_RISE, n=40)

    def draw(f):
        f.metall(form, TAB_THICK, M.GOLD if gold else M.SILBER, deck=FILL)

    return name + ("_active" if gold else ""), (x - PAD, y - PAD, width + 2 * PAD, TAB_HEIGHT + 2 * PAD), draw


def pack(images, width):
    """Plaetze (x, y) der Bilder in Zeilen, die hoechsten zuerst; dazu die Hoehe."""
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


def write(name, table, atlas):
    os.makedirs(OUT, exist_ok=True)
    png_schreiben(os.path.join(OUT, name + ".png"), atlas)
    with open(os.path.join(OUT, name + ".json"), "w", newline="\n", encoding="utf-8") as f:
        f.write(json.dumps(table, indent=1, ensure_ascii=False) + "\n")
    print(name, "Teile", len(table["parts"]), "Atlas", atlas.shape[1], "x", atlas.shape[0], flush=True)


def build_tafel(name, factor):
    made = [(part, render(box, factor, draw), offset) for part, box, offset, draw in tafel_parts()]
    for part, image, _ in made:
        if part.startswith("rivet_"):
            image[image[..., 3] < 255] = 0      # sonst laege der Grund hier doppelt
    width = 1400 * factor
    place, height = pack([(image, part) for part, image, _ in made], width)
    atlas = np.zeros((height, width, 4), np.uint8)
    parts = []
    for k, (part, image, offset) in enumerate(made):
        x, y = place[k]
        h, w = image.shape[:2]
        atlas[y:y + h, x:x + w] = image
        parts.append({"name": part, "x": x, "y": y, "w": w, "h": h, "dx": offset[0] * factor, "dy": offset[1] * factor})
    table = {
        "image": name + ".png", "scale": factor,
        "notes": [
            "x, y, w, h: Rechteck im Bild; dx, dy: linke obere Ecke relativ zum Anker, alles in Bildpunkten (Einheiten * scale).",
            "crown_<b>: Anker = linke obere Ecke des Tafelrumpfs (Bogenansatz); foot_<b>: linke untere Ecke; waist_<b> fuellt dazwischen.",
            "rivet_left / rivet_right: Anker = linke bzw. rechte Kante des Rumpfs auf der Hoehe der Niete.",
            "rule: drei Stuecke, die Enden (ruleEnd) bleiben 1:1; Anker = linker Anfang, Mitte der Leiste.",
            "life_full / life_empty: Anker = (Mitte, Bogenansatz) der Tafel; windows: Rechtecke der vier Fenster im Teil, rim: ihr Rahmen.",
        ],
        "ruleEnd": RULE_END * factor,
        "rim": WINDOW_RIM * factor,
        "windows": [[(PAD + dx) * factor, (PAD + dy) * factor, w * factor, h * factor] for dx, dy, w, h in WINDOWS],
        "parts": parts,
    }
    write(name, table, atlas)


def replace_parts(name, factor):
    """Tauscht in menu_parts die Auswahl und die Reiter aus und haengt sie unten an den Atlas."""
    table = json.load(open(os.path.join(SRC, name + ".json"), encoding="utf-8"))
    atlas = png_lesen(os.path.join(SRC, name + ".png"))
    swapped = set(CURSORS) | set(TAB_PARTS)
    keep = []
    for p in table["parts"]:
        if p["name"] in swapped:
            atlas[p["y"]:p["y"] + p["h"], p["x"]:p["x"] + p["w"]] = 0
        else:
            keep.append(p)
    base = max(p["y"] + p["h"] for p in keep)
    made = []
    # Die Teile liegen im Entwurf dort, wo ihre Umrisse in "shapes" stehen: layoutX/Y = Umriss minus Saum.
    shapes = {"cursor": "cursor", "cursor_small": "cursorSmall"}
    for part in CURSORS:
        _, box, outline, draw = cursor(part)
        row_w, row_h = CURSORS[part][:2]
        left, upper = table["shapes"][shapes[part]][:2]
        table["shapes"][shapes[part]] = [left, upper, left + row_w * factor, upper + row_h * factor]
        made.append((part, render(box, factor, draw), left - PAD * factor, upper))
    for tab_name in TABS:
        for gold in (False, True):
            part, box, draw = tab(tab_name, gold)
            made.append((part, render(box, factor, draw), box[0] * factor, box[1] * factor))
    table["shapes"]["tabs"] = [[v * factor for v in (x, TAB_TOP, x + width, TAB_TOP + TAB_HEIGHT)] for x, width in TABS.values()]
    place, height = pack([(image, part) for part, image, _, _ in made], table["width"])
    top = base + 1
    grown = np.zeros((top + height, table["width"], 4), np.uint8)
    grown[:base] = atlas[:base]
    for k, (part, image, layout_x, layout_y) in enumerate(made):
        x, y = place[k]
        h, w = image.shape[:2]
        grown[top + y:top + y + h, x:x + w] = image
        keep.append({"name": part, "x": x, "y": top + y, "w": w, "h": h, "layoutX": layout_x, "layoutY": layout_y,
                     "source": MARK})
    table["parts"] = keep
    table["height"] = int(grown.shape[0])
    table["notes"] = [n for n in table.get("notes", []) if not n.startswith("tab_*")] + [
        "tab_*: Rechtecke shapes.tabs (map, equipment, settings), alle gleich hoch; _active hat die goldene Kante."]
    write(name, table, grown)


def main():
    for factor, suffix in ((1, ""), (2, "_x2")):
        build_tafel("menu_tafel" + suffix, factor)
        replace_parts("menu_parts" + suffix, factor)


if __name__ == "__main__":
    main()
