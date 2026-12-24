"""Bildprobe Combo-Rueckmeldung (Issue #1017): drei Entwuerfe, in echte Spielbilder gesetzt.

Aufruf (Blender dient nur als Python mit numpy, ffmpeg liegt im PATH; nichts wird heruntergeladen):
  "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" entwuerfe.py <Arbeitsordner>
      [<Ausgabeordner> [overview,strips,singles,films,numbers [E1,E2,E3]]]

<Arbeitsordner> enthaelt die Clips aus aufnehmen.sh (c1920x1080-kampf-*, c960x540-kampf-*) und die Protokolle
1920x1080-kampf-*.log bzw. 854-kampf-*.log mit den Ticks der Treffer und den Lagen der Gegner.
Die Meldungen sind wie das HUD auf der 480-Zeilen-Flaeche gezeichnet, doppelt fein (wie hud_parts_x2) und mit Punktfilter
auf die Fensterhoehe gebracht. Nur Silber, Bein und Dunkel: Rot, Gold und die Stufenfarben bleiben frei.
"""
import json
import math
import os
import re
import subprocess
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
WORK = os.path.abspath(sys.argv[1])
OUT = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else HERE

# ------------------------------------------------------------------ Farben (Silberstufen des HUD, Bein, Dunkel)
LIGHT, MID, SHADE, DEEP = (232, 232, 236), (192, 192, 198), (132, 132, 140), (82, 80, 90)
BONE = (216, 210, 192)
DARK = (18, 12, 22)
PLATE = (26, 19, 34)

W2, H2 = 1707, 960          # doppelt feine Zeichenflaeche fuer 16:9 (853,3 x 480)
CX, CY = 426.67, 240.0      # Fadenkreuz auf der 480-Zeilen-Flaeche


# ------------------------------------------------------------------ Bilder lesen und schreiben (ueber ffmpeg)
def probe_size(path):
    d = open(path, "rb").read(24)
    return int.from_bytes(d[16:20], "big"), int.from_bytes(d[20:24], "big")


def read_image(path, channels=3):
    w, h = probe_size(path)
    pix = "rgb24" if channels == 3 else "rgba"
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "rawvideo", "-pix_fmt", pix, "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(h, w, channels).copy()


def write_png(path, rgb):
    h, w = rgb.shape[:2]
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-i", "-",
                    "-frames:v", "1", path], input=np.ascontiguousarray(rgb, np.uint8).tobytes(), check=True)


class Film:
    def __init__(self, path, w, h, fps=60):
        self.p = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}",
                                   "-r", str(fps), "-i", "-", "-c:v", "libx264", "-crf", "23", "-pix_fmt", "yuv420p", path],
                                  stdin=subprocess.PIPE)

    def add(self, rgb):
        self.p.stdin.write(np.ascontiguousarray(rgb, np.uint8).tobytes())

    def close(self):
        self.p.stdin.close()
        assert self.p.wait() == 0


# ------------------------------------------------------------------ Schrift "Kapitell" (wie im Spiel, ganzzahlig)
FONT = json.load(open(os.path.join(REPO, "assets", "fonts", "kapitell.json"), encoding="utf-8"))
ATLAS = read_image(os.path.join(REPO, "assets", "fonts", "kapitell.png"), 4)
GLYPHS = {g["char"]: g for g in FONT["glyphs"]}


def text_mask(text):
    """Deckung des Textes, ein Feld je Schriftpixel."""
    parts = []
    for ch in text:
        if ch == " ":
            parts.append(np.zeros((FONT["lineHeight"], FONT["space"]), bool))
            continue
        g = GLYPHS.get(ch, FONT["fallback"])
        parts.append(ATLAS[g["y"]:g["y"] + FONT["lineHeight"], g["x"]:g["x"] + g["w"], 3] > 127)
        parts.append(np.zeros((FONT["lineHeight"], FONT["gap"]), bool))
    return np.concatenate(parts, axis=1)


# ------------------------------------------------------------------ Zeichenflaeche
class Layer:
    """RGBA auf der doppelt feinen Flaeche; Koordinaten der Formen sind Flaecheneinheiten (480 Zeilen)."""

    def __init__(self):
        self.rgb = np.zeros((H2, W2, 3), np.uint8)
        self.a = np.zeros((H2, W2), bool)

    def fill(self, mask, col, origin):
        y0, x0 = origin
        h, w = mask.shape
        self.rgb[y0:y0 + h, x0:x0 + w][mask] = col
        self.a[y0:y0 + h, x0:x0 + w][mask] = True

    def poly(self, pts, col, outline=None, thick=1.5):
        """Harte Flaeche (Mitte des Pixels entscheidet), auf Wunsch mit dunklem Rand (thick in Flaecheneinheiten)."""
        p = np.array(pts, float) * 2.0
        pad = int(thick * 2) + 3
        x0, y0 = max(int(p[:, 0].min()) - pad, 0), max(int(p[:, 1].min()) - pad, 0)
        x1, y1 = min(int(p[:, 0].max()) + pad, W2), min(int(p[:, 1].max()) + pad, H2)
        if x1 <= x0 or y1 <= y0:
            return
        yy, xx = np.mgrid[y0:y1, x0:x1]
        xx, yy = xx + 0.5, yy + 0.5
        inside = np.zeros(xx.shape, bool)
        for (ax, ay), (bx, by) in zip(p, np.roll(p, -1, axis=0)):
            cross = (ay > yy) != (by > yy)
            with np.errstate(divide="ignore", invalid="ignore"):
                xi = (bx - ax) * (yy - ay) / (by - ay) + ax
            inside ^= cross & (xx < xi)
        if outline is not None:
            grown = inside.copy()
            for _ in range(int(round(thick * 2))):
                g = grown.copy()
                g[1:] |= grown[:-1]
                g[:-1] |= grown[1:]
                g[:, 1:] |= grown[:, :-1]
                g[:, :-1] |= grown[:, 1:]
                grown = g
            self.fill(grown & ~inside, outline, (y0, x0))
        self.fill(inside, col, (y0, x0))

    def disc(self, x, y, r, col, outline=None, thick=1.0):
        self.poly([(x + r * math.cos(a), y + r * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 16, endpoint=False)],
                  col, outline, thick)

    def text(self, text, x, y, col, scale=1, centre=True):
        """Text wie im Spiel: 1 Flaechenpixel dunkler Schatten, Vergroesserung nur ganzzahlig."""
        m = text_mask(text)
        m = np.repeat(np.repeat(m, 2 * scale, axis=0), 2 * scale, axis=1)
        h, w = m.shape
        x0 = int(round(x * 2 - (w / 2 if centre else 0)))
        y0 = int(round(y * 2))
        self.fill(m, DARK, (y0 + 2, x0 + 2))
        self.fill(m, col, (y0, x0))

    def dissolve(self, keep):
        """Vergehen ohne weiche Deckkraft: geordnetes Raster nimmt Flaechenpixel weg (keep 1 -> alles, 0 -> nichts)."""
        if keep >= 1.0:
            return self
        bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float)
        m = (np.tile(np.repeat(np.repeat(bayer, 2, 0), 2, 1), (H2 // 8 + 1, W2 // 8 + 1))[:H2, :W2] + 0.5) / 16.0
        self.a &= m < keep
        return self

    def put(self, image):
        """Legt die Flaeche mit Punktfilter ueber ein Fensterbild (wie das HUD im Spiel)."""
        h, w = image.shape[:2]
        scale = h / H2
        ys = np.minimum(((np.arange(h) + 0.5) / scale).astype(int), H2 - 1)
        xs = np.minimum(((np.arange(w) + 0.5) / scale).astype(int), W2 - 1)
        a = self.a[np.ix_(ys, xs)]
        out = image.copy()
        out[a] = self.rgb[np.ix_(ys, xs)][a]
        return out, a


def ease(t):
    return 1.0 - (1.0 - min(max(t, 0.0), 1.0)) ** 3


def falloff(t, start, end):
    return 1.0 - min(max((t - start) / (end - start), 0.0), 1.0)


# ================================================================== E1 "Zange und Kerben": nur Zeichen am Fadenkreuz
def fang(layer, side, radius, open_deg=52):
    """Eine Klaue links (side -1) oder rechts (side 1) des Fadenkreuzes: Bogen, in der Mitte dick, zu den Spitzen duenn."""
    angles = np.linspace(-open_deg, open_deg, 25)

    def at(r, a):
        return (CX + side * r * math.cos(math.radians(a)), CY + r * math.sin(math.radians(a)))

    width = [1.0 + 5.0 * max(math.cos(math.radians(a / open_deg * 90)), 0.0) ** 0.8 for a in angles]
    outer = [at(radius + w * 0.6, a) for a, w in zip(angles, width)]
    mid = [at(radius, a) for a in angles]
    inner = [at(radius - w * 0.4, a) for a, w in zip(angles, width)]
    # Widerhaken an beiden Spitzen, nach innen
    hook_a = [at(radius - 6.0, -open_deg + 2)]
    hook_b = [at(radius - 6.0, open_deg - 2)]
    layer.poly(outer + hook_b + inner[::-1] + hook_a, MID, DARK, 1.2)
    layer.poly(outer + mid[::-1], LIGHT)
    spur = [at(radius - 2.0, -6), at(radius - 13.0, 0), at(radius - 2.0, 6)]        # Dorn in der Mitte: zeigt zum Ziel
    layer.poly(spur, LIGHT, DARK, 1.0)


def e1_twin(t, anchor=None):
    """Zwei Klauen schnappen von links und rechts zu (beide Haende greifen an)."""
    if t >= 42:
        return None
    if t < 6:
        r = 68 - (68 - 39) * ease(t / 6)
    elif t < 9:
        r = 39 + 3 * (t - 6) / 3
    elif t < 30:
        r = 42
    else:
        r = 42 + 12 * ease((t - 30) / 12)
    layer = Layer()
    for side in (-1, 1):
        fang(layer, side, r)
    if 6 <= t < 12:                                   # Schlussfunke: zwei Rauten ueber und unter dem Kreuz
        s = 3.6 if t < 9 else 2.4
        for y in (CY - 42, CY + 42):
            layer.poly([(CX, y - s * 1.6), (CX + s, y), (CX, y + s * 1.6), (CX - s, y)], LIGHT, DARK, 1.0)
    return layer.dissolve(falloff(t, 30, 42)) if t >= 30 else layer


def nail(layer, x, y, tilt):
    """Sargnagel: breiter geschmiedeter Kopf, Vierkantschaft zur Spitze; leicht schraeg eingeschlagen."""
    def r(pts):
        return rot(pts, x, y + 12, tilt)
    layer.poly(r([(-6.5, -12), (6.5, -12), (6.5, -9.5), (3.5, -6.5), (-3.5, -6.5), (-6.5, -9.5)]), MID, DARK, 1.6)
    layer.poly(r([(-6.5, -12), (6.5, -12), (6.5, -9.8), (-6.5, -9.8)]), LIGHT)
    layer.poly(r([(-3.0, -6.5), (3.0, -6.5), (1.8, 6), (0.3, 14), (-0.3, 14), (-1.8, 6)]), SHADE, DARK, 1.6)
    layer.poly(r([(-3.0, -6.5), (0, -6.5), (0, 13), (-1.8, 6)]), LIGHT)


def e1_reap(t, anchor=None, kills=3):
    """Ein Sargnagel je Toetung faellt nacheinander ueber das Fadenkreuz, dann ein Strich darunter (Summe)."""
    if t >= 72:
        return None
    layer = Layer()
    top = CY - 76
    spacing = 18
    for i in range(kills):
        start = i * 5
        if t < start:
            continue
        drop = ease((t - start) / 5)
        nail(layer, CX + (i - (kills - 1) / 2) * spacing, top - 16 * (1 - drop), (-7, 0, 7, -5, 5)[i % 5])
    bar_at = kills * 5 + 2
    if t >= bar_at:
        half = ((kills - 1) / 2 * spacing + 11) * ease((t - bar_at) / 5)
        layer.poly([(CX - half, top + 30), (CX + half, top + 30), (CX + half - 3, top + 34), (CX - half + 3, top + 34)],
                   BONE, DARK, 1.6)
    return layer.dissolve(falloff(t, 60, 72))


# ================================================================== E2 "Siegel": genietete Silberplakette rechts daneben
def rivet(layer, x, y):
    layer.disc(x, y, 2.6, MID, DARK, 0.8)
    layer.disc(x - 0.7, y - 0.7, 1.1, LIGHT)


def diamond_plate(layer, x, y, r, flash):
    outer = [(x, y - r), (x + r, y), (x, y + r), (x - r, y)]
    layer.poly(outer, LIGHT, DARK, 1.6)
    layer.poly([(x + r, y), (x, y + r), (x - r, y), (x, y + r - 3), ], SHADE)
    layer.poly([(x + r, y), (x, y + r), (x, y + r - 3), (x + r - 3, y)], SHADE)
    inner = r - 4.5
    layer.poly([(x, y - inner), (x + inner, y), (x, y + inner), (x - inner, y)], LIGHT if flash else PLATE)
    for dx, dy in ((0, -r + 2.2), (r - 2.2, 0), (0, r - 2.2), (-r + 2.2, 0)):
        rivet(layer, x + dx, y + dy)


def rot(pts, x, y, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return [(x + px * c - py * s, y + px * s + py * c) for px, py in pts]


def knife_icon(layer, x, y, ink):
    """Messer, Spitze nach oben: Klinge, Parierstange, Griff, Knauf."""
    for pts in ([(-3.4, 8), (-3.4, -12), (0, -21), (3.4, -12), (3.4, 8)], [(-9, 8), (9, 8), (9, 11.5), (-9, 11.5)],
                [(-2.2, 11.5), (2.2, 11.5), (2.2, 18), (-2.2, 18)], [(-4, 18), (4, 18), (0, 22)]):
        layer.poly([(x + px, y + py) for px, py in pts], ink, DARK, 0.8)
    layer.poly([(x, y - 21), (x + 3.4, y - 12), (x + 3.4, y + 8), (x, y + 8)], MID if ink == LIGHT else ink)


def pistol_icon(layer, x, y, ink):
    """Steinschlosspistole von der Seite, Muendung nach links: langer Lauf, Hahn, Abzugbuegel, gebogener Griff."""
    for pts in ([(-20, -6), (7, -6), (7, -1), (-20, -1)], [(-21, -7.5), (-17.5, -7.5), (-17.5, 0.5), (-21, 0.5)],
                [(-13, -1), (7, -1), (7, 2.5), (-9, 1.5)], [(2, -6), (5, -12), (10, -11), (8, -7), (12, -6), (13, 0), (7, 3),
                 (1, 2.5)], [(8, -1), (14, -2), (20, 7), (19, 14), (13, 14), (11, 6), (6, 3)],
                [(0, 2.5), (6, 2.5), (6, 7), (2, 7.5), (0, 5.5)]):
        layer.poly([(x + px, y + py) for px, py in pts], ink, DARK, 0.8)


E2_AT = (CX + 112, CY - 34)


def e2_twin(t, anchor=None):
    """Rautenplakette mit gekreuztem Messer und Pistole, darunter das Wort."""
    if t >= 60:
        return None
    x, y = E2_AT
    flash = t < 4
    layer = Layer()
    size = 32 if t >= 3 else 38            # ein Stempelschlag: erst gross, dann sitzt es (zwei feste Groessen)
    diamond_plate(layer, x, y, size, flash)
    if not flash:                          # im Blitz bleibt die Plakette leer: die dunklen Umrisse lasen sich als Flugzeug
        knife_icon(layer, x - 2, y - 1, LIGHT)
        pistol_icon(layer, x, y + 1, BONE)
    layer.text("PINCER", x, y + size + 4, LIGHT, 2)
    return layer.dissolve(falloff(t, 48, 60))


def bell(layer, x, y, swing):
    body = [(-5, -16), (5, -16), (9, -13), (11, -8), (11.5, 0), (13, 7), (16, 11), (21, 14), (21, 18), (-21, 18), (-21, 14),
            (-16, 11), (-13, 7), (-11.5, 0), (-11, -8), (-9, -13)]
    layer.poly(rot([(-4, -20), (4, -20), (4, -14), (-4, -14)], x, y, swing), SHADE, DARK, 1.6)
    layer.poly(rot(body, x, y, swing), LIGHT, DARK, 1.6)
    layer.poly(rot([(3, -16), (5, -16), (9, -13), (11, -8), (11.5, 0), (13, 7), (16, 11), (21, 14), (21, 18), (8, 18),
                    (10, 8), (8, -4), (6, -12)], x, y, swing), SHADE)
    layer.poly(rot([(-20, 13.5), (20, 13.5), (20, 15), (-20, 15)], x, y, swing), DEEP)
    cx, cy = rot([(-swing * 0.6, 22)], x, y, swing)[0]
    layer.disc(cx, cy, 3.6, MID, DARK, 1.2)


def e2_reap(t, anchor=None, kills=3):
    """Eine Glocke schwingt, die Zahl der Getoeteten steht darauf, je Schwung ein Klangbogen."""
    if t >= 78:
        return None
    x, y = E2_AT
    swing = [0, -13, 0, 13][(t // 6) % 4] if t < 36 else 0
    layer = Layer()
    bell(layer, x, y, swing)
    digit = str(kills)
    layer.text(digit, x + 1, y - 9, PLATE, 2)
    rings = min(2, 1 + t // 7)
    for i in range(rings):
        r = 29 + i * 7
        for side in (-1, 1):
            a = np.linspace(-32, 32, 12)
            outer = [(x + side * (r + 2.4) * math.cos(math.radians(k)), y + (r + 2.4) * math.sin(math.radians(k))) for k in a]
            inner = [(x + side * r * math.cos(math.radians(k)), y + r * math.sin(math.radians(k))) for k in a]
            layer.poly(outer + inner[::-1], MID if i else LIGHT, DARK, 1.0)
    layer.text("TOLL", x, y + 31, LIGHT, 2)
    return layer.dissolve(falloff(t, 66, 78))


# ================================================================== E3 "Zeichen am Gegner": im Geschehen verankert
def spindle(layer, a, b, frac, width, col_light, col_dark):
    """Ein Schnitt von a nach b, in der Mitte breit, an den Enden spitz; frac zeichnet ihn vom Anfang her."""
    ax, ay = a
    bx, by = ax + (b[0] - ax) * frac, ay + (b[1] - ay) * frac
    dx, dy = bx - ax, by - ay
    length = math.hypot(dx, dy) or 1.0
    nx, ny = -dy / length, dx / length
    mx, my = ax + dx * 0.55, ay + dy * 0.55
    layer.poly([(ax, ay), (mx + nx * width / 2, my + ny * width / 2), (bx, by), (mx - nx * width / 2, my - ny * width / 2)],
               col_light, DARK, 1.6)
    layer.poly([(ax, ay), (bx, by), (mx - nx * width / 2, my - ny * width / 2)], col_dark)


def crumble(layer, t, start, end, seed=7):
    """Das Zeichen zerfaellt in Silberasche, die nach oben verweht: nach unten fiele sie auf den Gegner."""
    if t < start:
        return layer
    k = (t - start) / (end - start)
    ys, xs = np.nonzero(layer.a)
    if len(ys) == 0:
        return layer
    rng = np.random.default_rng(seed)
    cell = (ys // 6) * 4096 + (xs // 6)
    keys, inv = np.unique(cell, return_inverse=True)
    delay = rng.random(len(keys))
    drift = rng.uniform(-14, 14, len(keys))
    out = Layer()
    fall = np.clip(k * 1.6 - delay * 0.6, 0, None)
    ny = (ys - (fall[inv] ** 2) * 60).astype(int)
    nx = (xs + drift[inv] * fall[inv]).astype(int)
    keep = (ny >= 0) & (nx >= 0) & (nx < W2) & (delay[inv] > k - 0.25)
    out.rgb[ny[keep], nx[keep]] = layer.rgb[ys[keep], xs[keep]]
    out.a[ny[keep], nx[keep]] = True
    return out


def slash(layer, a, ctrl, b, frac, width):
    """Klingenhieb: gebogene Sichel von a ueber ctrl nach b, in der Mitte breit; frac zeichnet sie vom Anfang her."""
    ts = np.linspace(0.0, max(frac, 0.08), 20)
    pts = [((1 - u) ** 2 * a[0] + 2 * (1 - u) * u * ctrl[0] + u * u * b[0],
            (1 - u) ** 2 * a[1] + 2 * (1 - u) * u * ctrl[1] + u * u * b[1]) for u in ts]
    left, right = [], []
    for i, (px, py) in enumerate(pts):
        qx, qy = pts[min(i + 1, len(pts) - 1)]
        rx, ry = pts[max(i - 1, 0)]
        dx, dy = qx - rx, qy - ry
        n = math.hypot(dx, dy) or 1.0
        w = width * max(math.sin(math.pi * i / (len(pts) - 1)), 0.0) ** 0.7
        left.append((px - dy / n * w * 0.75, py + dx / n * w * 0.75))
        right.append((px + dy / n * w * 0.25, py - dx / n * w * 0.25))
    layer.poly(left + right[::-1], LIGHT, DARK, 1.6)
    layer.poly(pts + right[::-1], MID)


def shot_trail(layer, a, b, frac):
    """Schuss: Bleikugel mit nach hinten spitzem Schweif und zwei Fahrtstrichen."""
    ex, ey = a[0] + (b[0] - a[0]) * frac, a[1] + (b[1] - a[1]) * frac
    dx, dy = ex - a[0], ey - a[1]
    n = math.hypot(dx, dy) or 1.0
    ux, uy = dx / n, dy / n
    nx, ny = -uy, ux
    for off, back, length in ((8.0, 13, 17), (-8.0, 20, 15)):
        sx, sy = ex + nx * off - ux * back, ey + ny * off - uy * back
        layer.poly([(sx, sy), (sx - ux * length, sy - uy * length), (sx - ux * length * 0.9 + nx * 1.6, sy - uy * length * 0.9 + ny * 1.6),
                    (sx + nx * 1.6, sy + ny * 1.6)], MID, DARK, 1.0)
    layer.poly([a, (ex + nx * 5.4, ey + ny * 5.4), (ex - nx * 5.4, ey - ny * 5.4)], MID, DARK, 1.6)
    layer.poly([a, (ex + nx * 5.4, ey + ny * 5.4), (ex, ey)], LIGHT)
    layer.disc(ex, ey, 6.4, LIGHT, DARK, 1.6)
    layer.disc(ex + 1.6, ey + 1.6, 3.2, SHADE)


def e3_twin(t, anchor):
    """Ueber dem getroffenen Gegner kreuzen sich die Sichel der Klinge (von links) und der Schuss (von rechts)."""
    if t >= 48:
        return None
    x, y = anchor
    y -= 30 + (14 * ease((t - 28) / 20) if t > 28 else 0)
    layer = Layer()
    shot_trail(layer, (x + 33, y - 23), (x - 22, y + 15), ease(t / 4))
    if t >= 3:
        slash(layer, (x - 30, y - 22), (x + 8, y - 12), (x + 28, y + 21), ease((t - 3) / 5), 11)
    if 8 <= t < 14:
        for ang in (90, 270):
            c, s_ = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            layer.poly([(x + c * 17, y + s_ * 17), (x + 3 * s_, y - 3 * c), (x - 3 * s_, y + 3 * c)], BONE, DARK, 1.0)
    return crumble(layer, t, 28, 48)


def coffin(layer, x, y):
    shape = [(-4, -12), (4, -12), (7.5, -5), (4, 12), (-4, 12), (-7.5, -5)]
    layer.poly([(x + px, y + py) for px, py in shape], LIGHT, DARK, 1.6)
    layer.poly([(x + px, y + py) for px, py in [(1, -12), (4, -12), (7.5, -5), (4, 12), (1, 12)]], SHADE)
    layer.poly([(x - 1.2, y - 7), (x + 1.2, y - 7), (x + 1.2, y + 6), (x - 1.2, y + 6)], PLATE)
    layer.poly([(x - 4, y - 4), (x + 4, y - 4), (x + 4, y - 1.6), (x - 4, y - 1.6)], PLATE)


def e3_reap(t, anchor, kills=3):
    """Aus jeder Leiche steigt ein kleiner Silbersarg und stellt sich in eine Reihe: die Zahl ist die Reihe."""
    if t >= 68:
        return None
    corpses = anchor                                   # Lagen der Leichen auf der 480-Zeilen-Flaeche
    row_y = min(p[1] for p in corpses) - 56
    layer = Layer()
    for i, (sx, sy) in enumerate(sorted(corpses)):
        start = i * 4
        if t < start:
            continue
        k = ease((t - start) / 16)
        x = sx + (CX + (i - (len(corpses) - 1) / 2) * 24 - sx) * k
        y = sy + (row_y - sy) * k
        if t - start < 16:                             # Spur: zwei Silberpunkte hinter dem Sarg
            for n, size in ((1, 2.4), (2, 1.6)):
                kk = ease((t - start - n * 2.5) / 16)
                px = sx + (CX + (i - (len(corpses) - 1) / 2) * 24 - sx) * kk
                py = sy + (row_y - sy) * kk
                layer.disc(px, py + 8, size, MID, DARK, 0.8)
        coffin(layer, x, y)
    return crumble(layer, t, 50, 68, seed=11)


DESIGNS = [
    ("E1", "Zange und Kerben", e1_twin, e1_reap),
    ("E2", "Siegel und Glocke", e2_twin, e2_reap),
    ("E3", "Zeichen am Gegner", e3_twin, e3_reap),
]
# Zeiten in Ticks (60/s): Erscheinen bis / Stehen bis / Vergehen bis - nur fuer Blatt und Notiz
TIMES = {("E1", "twin"): (9, 30, 42), ("E1", "reap"): (22, 60, 72), ("E2", "twin"): (6, 48, 60), ("E2", "reap"): (14, 66, 78),
         ("E3", "twin"): (8, 28, 48), ("E3", "reap"): (24, 50, 68)}
STRIP = {("E1", "twin"): (2, 5, 8, 20, 34, 39), ("E1", "reap"): (2, 8, 14, 22, 40, 66),
         ("E2", "twin"): (1, 3, 8, 30, 52, 57), ("E2", "reap"): (2, 8, 14, 30, 60, 72),
         ("E3", "twin"): (2, 5, 10, 22, 34, 42), ("E3", "reap"): (4, 12, 22, 36, 55, 63)}
PEAK = {"twin": 14, "reap": 28}


# ------------------------------------------------------------------ Spielbilder und Protokolle
def clip_frame(size, name, tick):
    return read_image(os.path.join(WORK, f"c{size}-{name}", name, f"frame-{tick:04d}.png"))


def log(name):
    path = os.path.join(WORK, name)
    return open(path, encoding="utf-8", errors="replace").read().splitlines()


def hit_tick():
    hits = [int(l.split()[1]) for l in log("1920x1080-kampf-twin.log") if l.startswith("HIT ")]
    return hits[1]                                      # erster Treffer: Schuss; zweiter: Messer = Combo


def death_tick():
    return int(next(l for l in log("1920x1080-kampf-reap.log") if l.startswith("DEAD ")).split()[1])


DIST = {int(l.split()[1]): float(l.split()[2]) for l in log("854-kampf-twin.log") if l.startswith("D ")}
CORPSES = [(int(l.split()[2]) / 2.25, int(l.split()[3]) / 2.25) for l in log("854-kampf-reap.log") if l.startswith("SCREEN ")]
HIT, DEAD = hit_tick(), death_tick()
EVENT_AT = {"twin": HIT, "reap": DEAD}
CLIP = {"twin": "kampf-twin", "reap": "kampf-reap"}


def twin_anchor(tick):
    """Lebensbalken ueber dem Ghul auf der 480-Zeilen-Flaeche (Kamera zielt auf die Ghulmitte)."""
    f = 240.0 / math.tan(math.radians(35))
    d = DIST.get(tick) or DIST.get(HIT)
    return (CX, CY - f * 0.30 / max(d, 1.0))


def anchor_for(event, tick):
    return twin_anchor(tick) if event == "twin" else CORPSES


def shot(design, event, size, t):
    """Fensterbild Tick t nach dem Ereignis mit der Meldung; liefert (Bild, Deckungsmaske)."""
    tick = EVENT_AT[event] + t
    base = clip_frame(size, CLIP[event], min(tick, 200))
    fn = design[2] if event == "twin" else design[3]
    layer = fn(t, anchor_for(event, tick))
    if layer is None:
        return base, np.zeros(base.shape[:2], bool)
    return layer.put(base)


# ------------------------------------------------------------------ Messen
def enemy_mask(img, event):
    """Grobe Maske des Gegners in der Bildmitte: beim Treffer rot gefaerbt, bei den Leichen fahlgruen."""
    r, g, b = (img[..., i].astype(int) for i in range(3))
    if event == "twin":
        m = (r > 120) & (g < 125) & (r - g > 55)
    else:
        m = (g > 85) & (g - b > 8) & (g >= r - 8)
    h, w = m.shape
    box = np.zeros_like(m)
    box[int(h * 0.30):int(h * 0.93), int(w * 0.30):int(w * 0.70)] = True
    return m & box


def measure(design, event, t):
    img, mask = shot(design, event, "1920x1080", t)
    base = clip_frame("1920x1080", CLIP[event], EVENT_AT[event] + t)
    enemy = enemy_mask(base, event)
    return mask.mean() * 100, (mask & enemy).sum() / max(enemy.sum(), 1) * 100


# ------------------------------------------------------------------ Blaetter
def scale_down(img, f):
    """Verkleinern mit Flaechenmittel (nur fuer die Uebersicht)."""
    h, w = img.shape[0] // f * f, img.shape[1] // f * f
    return img[:h, :w].reshape(h // f, f, w // f, f, 3).mean((1, 3)).astype(np.uint8)


def label(canvas, text, x, y, scale=3, col=(232, 232, 236)):
    m = text_mask(text)
    m = np.repeat(np.repeat(m, scale, 0), scale, 1)
    h, w = m.shape
    w = min(w, canvas.shape[1] - x - scale)
    for dx, c in ((scale, (0, 0, 0)), (0, col)):
        region = canvas[y + dx:y + dx + h, x + dx:x + dx + w]
        region[m[:region.shape[0], :region.shape[1]]] = c


def overview():
    tw, th, head = 960, 540, 40
    sheet = np.zeros((head + 3 * (th + head), 2 * tw + 12, 3), np.uint8)
    sheet[:] = (30, 26, 36)
    label(sheet, "COMBO-HUD (#1017): links BEIDE HAENDE, rechts MEHRFACH-KILL - Stand je Entwurf in 1920x1080 (halbiert)", 12, 10, 3)
    for row, d in enumerate(DESIGNS):
        y = head + row * (th + head)
        label(sheet, f"{d[0]}  {d[1].upper()}", 12, y + 8, 4)
        for col, event in enumerate(("twin", "reap")):
            img, _ = shot(d, event, "1920x1080", PEAK[event])
            x = col * (tw + 12)
            sheet[y + head:y + head + th, x:x + tw] = scale_down(img, 2)
    write_png(os.path.join(OUT, "uebersicht.png"), sheet)


def strips():
    """Zeitfolge je Entwurf: Ausschnitt um das Geschehen an sechs Ticks (aus den 960x540-Clips, 2x vergroessert)."""
    for d in DESIGNS:
        rows = []
        for event in ("twin", "reap"):
            tiles = []
            for t in STRIP[(d[0], event)]:
                img, _ = shot(d, event, "1920x1080", t)
                crop = img[180:900, 560:1500]            # Bereich um Fadenkreuz und Meldung
                crop = scale_down(crop, 2)
                tile = np.zeros((crop.shape[0] + 30, crop.shape[1], 3), np.uint8)
                tile[:] = (30, 26, 36)
                tile[30:] = crop
                label(tile, f"Tick {t}", 8, 6, 3)
                tiles.append(tile)
            rows.append(np.concatenate([np.concatenate(tiles[i:i + 3], 1) for i in (0, 3)], 0))
        gap = np.full((12, rows[0].shape[1], 3), (200, 190, 160), np.uint8)
        head = np.zeros((44, rows[0].shape[1], 3), np.uint8)
        head[:] = (30, 26, 36)
        appear, hold, end = TIMES[(d[0], "twin")]
        a2, h2, e2 = TIMES[(d[0], "reap")]
        label(head, f"{d[0]} {d[1].upper()}  oben Beide Haende ({appear}/{hold}/{end} Ticks), unten Mehrfach-Kill ({a2}/{h2}/{e2})",
              10, 10, 3)
        write_png(os.path.join(OUT, f"{d[0].lower()}-folge.png"), np.concatenate([head, rows[0], gap, rows[1]], 0))


def singles():
    for d in DESIGNS:
        for event in ("twin", "reap"):
            for size in ("1920x1080", "960x540"):
                img, _ = shot(d, event, size, PEAK[event])
                write_png(os.path.join(OUT, "einzeln", f"{d[0].lower()}-{'beide' if event == 'twin' else 'mehrfach'}-{size}.png"), img)


def films():
    """Je Entwurf ein Film in 960x540 und Echtzeit: erst die Combo, dann der Mehrfach-Kill."""
    for d in DESIGNS:
        film = Film(os.path.join(OUT, f"{d[0].lower()}-film-960x540.mp4"), 960, 540)
        for event, first, last in (("twin", -22, 66), ("reap", -18, 84)):
            for t in range(first, last):
                if t < 0:
                    img = clip_frame("960x540", CLIP[event], EVENT_AT[event] + t)
                else:
                    img, _ = shot(d, event, "960x540", t)
                film.add(img)
        film.close()


def numbers():
    for d in DESIGNS:
        for event in ("twin", "reap"):
            peak = PEAK[event]
            screen, enemy = measure(d, event, peak)
            worst = max(measure(d, event, t)[1] for t in range(0, TIMES[(d[0], event)][2], 3))
            print(f"MASS {d[0]} {event}: Bildschirm {screen:.2f} %, Gegner beim Stehen {enemy:.1f} %, hoechstens {worst:.1f} %")


if __name__ == "__main__":
    os.makedirs(os.path.join(OUT, "einzeln"), exist_ok=True)
    print("HIT", HIT, "DEAD", DEAD, "CORPSES", CORPSES)
    steps = sys.argv[3].split(",") if len(sys.argv) > 3 else ["overview", "strips", "singles", "films", "numbers"]
    if len(sys.argv) > 4:                              # nur diese Entwuerfe neu, z. B. E3 (nicht mit overview)
        DESIGNS[:] = [d for d in DESIGNS if d[0] in sys.argv[4].split(",")]
    for step in steps:
        {"overview": overview, "strips": strips, "singles": singles, "films": films, "numbers": numbers}[step]()
