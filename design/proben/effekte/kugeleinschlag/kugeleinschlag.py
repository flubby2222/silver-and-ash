"""Effekt-Probestueck: Einschlag einer Pistolenkugel an einer Steinwand in drei Varianten (Silver & Ash, Issue #852).

Szene: Gang (Seitenwaende 1,6 m links und rechts, Boden, Decke 3,5 m), Stirnwand 4 m vor der Kamera, Texturen aus
assets/textures, Kamera auf Augenhoehe 1,6 m, 70 Grad senkrecht, 854 x 480, Laterne und Nebel wie in level.fs, am Ende
15 Bit mit 4 x 4-Punktmuster (ADR 0010). Die Szene ist bei allen drei Varianten gleich; es aendert sich nur der Effekt.
Einschlagpunkt: x = 0,35 m, y = 1,45 m auf der Stirnwand. Alles Weitere (Szene, PNG, GIF, Schrift) kommt aus
`../fackel/fackel.py` und `../muendungsfeuer/muendungsfeuer.py`, die als Module geladen werden.

    A  Pulverschlag   - flacher Blitz (3 Bilder), Staubwolke aus 9 Quadraten, 5 Splitter, 3 Funken (verwandt mit dem
                        gewaehlten Pulverdampf, aber an der Wand und kleiner)
    B  Splitterregen  - kleiner Blitz (2 Bilder), 11 Steinsplitter fliegen weit, fallen, prallen am Boden und bleiben
                        kurz liegen; 3 Funken, 3 Staubquadrate, bleibendes Einschussloch
    C  Funkenschlag   - harter breiter Blitz (2 Bilder), 9 Funken sprengen als flacher Fächer seitlich an der Wand
                        entlang (Querschlaeger), 4 Staubquadrate, 2 Splitter, bleibendes Einschussloch

Ausgabe in diesem Ordner: je Variante Bildstreifen (10 Einzelbilder, Ausschnitt um den Einschlag, Balken = Helligkeit
des Aufleuchtens) und GIF (volles Bild), dazu das Blatt mit allen drei Streifen.

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy):

    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" design/proben/effekte/kugeleinschlag/kugeleinschlag.py

Zeit in Spiel-Ticks (60 je Sekunde). Fester Seed, jeder Lauf liefert dieselben Dateien.
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "muendungsfeuer"))
import fackel as F  # noqa: E402
import muendungsfeuer as M  # noqa: E402  (nur save_gif_delays)

W, H = F.W, F.H
GOLD, STONE = F.GOLD, F.STONE
WALL_Z = -4.0
HALF_W = 1.6
P0 = np.array([0.35, 1.45, WALL_Z])
NORMAL = np.array([0.0, 0.0, 1.0])
UPV = np.array([0.0, 1.0, 0.0])
RIGHTV = np.array([1.0, 0.0, 0.0])
G = 6.5                        # Fallbeschleunigung in m/s^2 (etwas weniger als 9,81: wirkt in 60 Ticks gut lesbar)

TICKS_SHOT = 54
STRIP_TICKS = [0, 1, 2, 3, 5, 8, 12, 18, 27, 40]
CLEAN_CS, PAUSE_CS = 30, 60

# Kamera: geradeaus in den Gang (die Fackel-Szene dreht um 20 Grad, hier nicht)
F.FWD = np.array([0.0, 0.0, -1.0])
F.RIGHT = np.array([1.0, 0.0, 0.0])
F.UP = np.cross(F.RIGHT, F.FWD)


def build_scene():
    d = F.rays()
    tex = {k: F.load_png_rgb(os.path.join(ROOT, "assets", "textures", f"catacomb_{k}.png"))
           for k in ("wall", "floor", "ceiling")}
    eye = F.EYE
    inf = np.full((H, W), np.inf)
    dz = np.minimum(d[..., 2], -1e-9)
    t_end = np.where(d[..., 2] < 0, (WALL_Z - eye[2]) / dz, inf)
    t_floor = np.where(d[..., 1] < 0, -eye[1] / np.minimum(d[..., 1], -1e-9), inf)
    t_ceil = np.where(d[..., 1] > 0, (F.CEILING_Y - eye[1]) / np.maximum(d[..., 1], 1e-9), inf)
    dx = np.where(np.abs(d[..., 0]) < 1e-9, 1e-9, d[..., 0])
    t_side = np.where(d[..., 0] > 0, HALF_W / dx, -HALF_W / dx)
    t_side = np.where(t_side > 0, t_side, inf)
    ts = [t_end, t_floor, t_ceil, t_side]
    t = np.minimum.reduce(ts)
    p = eye + d * t[..., None]
    albedo = np.zeros((H, W, 3))
    normal = np.zeros((H, W, 3))
    bright = np.zeros((H, W))

    def sample(img, u, v):
        return img[np.floor(v * 64).astype(int) % 64, np.floor(u * 64).astype(int) % 64]

    m = t == t_end
    albedo[m] = sample(tex["wall"], p[m][:, 0], -p[m][:, 1])
    normal[m] = (0, 0, 1)
    bright[m] = F.WALL_BRIGHT
    m = (t == t_side) & ~(t == t_end)
    albedo[m] = sample(tex["wall"], p[m][:, 2], -p[m][:, 1])
    nx = np.where(p[m][:, 0] > 0, -1.0, 1.0)
    normal[m] = np.stack([nx, np.zeros_like(nx), np.zeros_like(nx)], 1)
    bright[m] = np.where(nx < 0, 0.62, 1.0)
    m = (t == t_floor) & ~(t == t_end) & ~(t == t_side)
    albedo[m] = sample(tex["floor"], p[m][:, 0], p[m][:, 2])
    normal[m] = (0, 1, 0)
    bright[m] = F.FLOOR_BRIGHT
    m = (t == t_ceil) & ~(t == t_end) & ~(t == t_side) & ~(t == t_floor)
    albedo[m] = sample(tex["ceiling"], p[m][:, 0], p[m][:, 2])
    normal[m] = (0, -1, 0)
    bright[m] = F.CEIL_BRIGHT
    lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(t / F.FOG_END, 0, 1)
    x = np.clip((t - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
    thr = (F.BAYER[3 - np.arange(H)[:, None] % 4, np.arange(W)[None, :] % 4] + 0.5) / 16.0
    return dict(p=p, n=normal, albedo=albedo, bright=bright, lantern=lantern, fog=x * x * (3 - 2 * x), depth=t, thr=thr)


# --- Teilchen: Simulation je Tick (feste Reihenfolge, fester Seed) -----------------------------------------------------


class Part:
    """Ein Teilchen: Start-Tick, Lebensdauer, Anfangsgeschwindigkeit, Schwerkraft, Boden-Prellen, Farben nach Alter."""

    def __init__(self, kind, start, life, vel, size, colours, grav=G, drag=0.0, bounce=0.0, grow=1.0, pos=None,
                 hold=0):
        self.kind, self.start, self.life, self.size = kind, start, life, size
        self.colours, self.grav, self.drag, self.bounce, self.grow, self.hold = colours, grav, drag, bounce, grow, hold
        self.track = []                                   # Weltposition je Alter 0 .. life-1
        p = (np.array(pos, float) if pos is not None else P0.copy()) + NORMAL * 0.012
        v = np.array(vel, float)
        for _ in range(life):
            self.track.append(p.copy())
            v = v * (1 - drag) + np.array([0, -grav, 0]) / 60.0
            p = p + v / 60.0
            if p[2] < WALL_Z + 0.012:                      # Wand: nicht hindurch
                p[2], v[2] = WALL_Z + 0.012, abs(v[2]) * 0.2
            if p[1] < 0.03:                                # Boden: prellen, dann liegen bleiben
                p[1] = 0.03
                v = np.array([v[0] * 0.5, abs(v[1]) * bounce, v[2] * 0.5])
            if abs(p[0]) > HALF_W - 0.02:
                p[0], v[0] = np.sign(p[0]) * (HALF_W - 0.02), -v[0] * 0.3

    def draw(self, cv, tick, used):
        age = tick - self.start
        if age < 0 or age >= self.life + self.hold:
            return 0
        a = min(age, self.life - 1)
        frac = age / (self.life + self.hold)
        col = self.colours[min(int(frac * len(self.colours)), len(self.colours) - 1)]
        size = self.size * (1 + (self.grow - 1) * min(1.0, age / max(1, self.life * 0.5)))
        cv.square(self.track[a], size, col, min_px=3 if self.kind in ("spark", "chip") else 4)
        used.add(tuple(int(c) for c in col))
        return 1


def flash(cv, tick, shapes, used):
    """Blitz an der Wand: flache Polygone zur Kamera gedreht, je Tick (Faktor, Breite m, Hoehe m, Farbe)."""
    if tick >= len(shapes):
        return
    for wm, hm, col in shapes[tick]:
        pts = [(-wm, 0), (0, hm), (wm, 0), (0, -hm)]
        cv.polygon(P0 + NORMAL * 0.02, pts, col)
        used.add(tuple(int(c) for c in col))


def crater(cv, tick, used, start=1):
    """Einschussloch: drei dunkle Quadrate (Stein 2 und 3), bleibt liegen."""
    if tick < start:
        return
    for dx, dy, s, col in ((0, 0, 0.075, STONE[1]), (0.045, -0.02, 0.04, STONE[2]), (-0.04, 0.04, 0.035, STONE[2])):
        cv.square(P0 + NORMAL * 0.006 + np.array([dx, dy, 0]), s, col, min_px=3)
        used.add(tuple(int(c) for c in col))


def rng_for(seed):
    return np.random.default_rng(seed)


# --- Varianten -------------------------------------------------------------------------------------------------------


def make_a():
    r = rng_for(8521)
    parts = []
    for k in range(9):                                     # Staubwolke: waechst, treibt von der Wand weg und steigt
        parts.append(Part("dust", int(3 * r.random()), 40,
                          (r.uniform(-0.45, 0.45), r.uniform(0.0, 0.55), r.uniform(0.35, 0.8)), 0.18,
                          [STONE[13], STONE[11], STONE[9], STONE[7]], grav=-0.15, drag=0.03, grow=2.2,
                          pos=P0 + np.array([r.uniform(-0.05, 0.05), r.uniform(-0.05, 0.05), 0])))
    for k in range(5):                                     # Splitter
        parts.append(Part("chip", 0, 30, (r.uniform(-1.4, 1.4), r.uniform(-0.2, 1.8), r.uniform(0.8, 2.0)), 0.055,
                          [STONE[14], STONE[12], STONE[10]], bounce=0.2))
    for k in range(3):                                     # Funken
        parts.append(Part("spark", 0, 14, (r.uniform(-1.8, 1.8), r.uniform(-0.3, 1.6), r.uniform(1.0, 2.2)), 0.04,
                          [GOLD[7], GOLD[6], GOLD[5]]))
    shapes = [[(0.14, 0.11, GOLD[6]), (0.08, 0.06, GOLD[7])], [(0.09, 0.07, GOLD[6]), (0.05, 0.04, GOLD[7])],
              [(0.05, 0.04, GOLD[5])]]
    return dict(parts=parts, shapes=shapes, light={0: 0.50, 1: 0.30, 2: 0.12, 3: 0.04}, radius=1.3, crater=False)


def make_b():
    r = rng_for(8522)
    parts = []
    for k in range(11):                                    # Splitterregen: weit, fallen, prallen, bleiben liegen
        parts.append(Part("chip", 0, 46, (r.uniform(-2.0, 2.0), r.uniform(-0.2, 2.2), r.uniform(1.0, 3.0)),
                          r.uniform(0.05, 0.07), [STONE[14], STONE[12], STONE[11], STONE[9]], bounce=0.3, hold=6))
    for k in range(3):
        parts.append(Part("spark", 0, 12, (r.uniform(-1.5, 1.5), r.uniform(0.0, 1.5), r.uniform(1.0, 2.0)), 0.04,
                          [GOLD[7], GOLD[6], GOLD[5]]))
    for k in range(3):
        parts.append(Part("dust", int(2 * r.random()), 24,
                          (r.uniform(-0.3, 0.3), r.uniform(0.0, 0.3), r.uniform(0.3, 0.6)), 0.10,
                          [STONE[13], STONE[11], STONE[8]], grav=-0.1, drag=0.04, grow=2.0))
    shapes = [[(0.07, 0.06, GOLD[6]), (0.04, 0.035, GOLD[7])], [(0.04, 0.035, GOLD[6])]]
    return dict(parts=parts, shapes=shapes, light={0: 0.40, 1: 0.15}, radius=1.1, crater=True)


def make_c():
    r = rng_for(8523)
    parts = []
    for k in range(9):                                     # Querschlaeger: Funken fliegen an der Wand entlang
        ang = math.radians(r.uniform(-25, 25) + (0 if k % 2 else 180))   # flacher Faecher nach links und rechts
        sp = r.uniform(1.6, 3.6)
        parts.append(Part("spark", 0, int(r.integers(18, 31)),
                          (math.cos(ang) * sp, math.sin(ang) * sp * 0.45 + r.uniform(0.0, 0.6), r.uniform(0.3, 0.9)),
                          r.choice([0.04, 0.05]), [GOLD[7], GOLD[6], GOLD[5], GOLD[3]], grav=4.5))
    for k in range(4):
        parts.append(Part("dust", int(2 * r.random()), 22,
                          (r.uniform(-0.3, 0.3), r.uniform(0.0, 0.3), r.uniform(0.3, 0.6)), 0.08,
                          [STONE[13], STONE[11], STONE[8]], grav=-0.1, drag=0.04, grow=2.0))
    for k in range(2):
        parts.append(Part("chip", 0, 24, (r.uniform(-1.0, 1.0), r.uniform(0.0, 1.0), r.uniform(0.8, 1.6)), 0.055,
                          [STONE[14], STONE[11]], bounce=0.2))
    shapes = [[(0.22, 0.06, GOLD[6]), (0.13, 0.035, GOLD[7])], [(0.11, 0.03, GOLD[6])]]
    return dict(parts=parts, shapes=shapes, light={0: 0.75, 1: 0.45, 2: 0.20, 3: 0.07}, radius=1.5, crater=True)


VARIANTS = {"A": make_a, "B": make_b, "C": make_c}
LABELS = {
    "A": "A  PULVERSCHLAG: BLITZ 3 BILDER, STAUBWOLKE AUS 9 QUADRATEN, 5 SPLITTER, 3 FUNKEN",
    "B": "B  SPLITTERREGEN: KLEINER BLITZ, 11 SPLITTER FALLEN UND PRALLEN, 3 FUNKEN, 3 STAUB, EINSCHUSSLOCH",
    "C": "C  FUNKENSCHLAG: BREITER BLITZ, 9 FUNKEN ALS FLACHER FAECHER AN DER WAND, 4 STAUB, 2 SPLITTER, LOCH",
}


def render(scene, spec, tick, used, counts):
    light = np.zeros((H, W))
    inten = 0.0
    if tick >= 0:
        inten = spec["light"].get(tick, 0.0)
        if inten > 0:
            light = F.torch_light(scene, P0 + NORMAL * 0.25, inten, radius=spec["radius"], strength=1.9, bands=0)
    cv = F.Canvas(scene, light)
    if tick >= 0:
        if spec["crater"]:
            crater(cv, tick, used)
        n = 0
        for p in spec["parts"]:
            n += p.draw(cv, tick, used)
        counts.append(n)
        flash(cv, tick, spec["shapes"], used)
    return F.quantize(cv.img, scene["thr"]), inten


# --- Streifen, Blatt ----------------------------------------------------------------------------------------------------

CROP_W, CROP_H = 250, 270
GAP = 4


def strip_block(name, frames, lights, crop):
    top, left = crop
    head, bar_h, foot = 36, 30, 22
    width = len(STRIP_TICKS) * (CROP_W + GAP) + GAP
    block = np.tile(M.BG, (head + CROP_H + bar_h + foot, width, 1))
    F.text(block, LABELS[name], 8, GAP, 3, M.INK)
    for n, tick in enumerate(STRIP_TICKS):
        x = GAP + n * (CROP_W + GAP)
        block[head:head + CROP_H, x:x + CROP_W] = frames[tick][top:top + CROP_H, left:left + CROP_W]
        h = int(round(lights[tick] / 0.9 * (bar_h - 8)))
        if h > 0:
            block[head + CROP_H + bar_h - 2 - h:head + CROP_H + bar_h - 2,
                  x + CROP_W // 2 - 20:x + CROP_W // 2 + 20] = M.BAR
        F.text(block, f"{tick * 1000 // 60} MS", head + CROP_H + bar_h + 4, x + 4, 2, M.INK)
    return block


def main():
    scene = build_scene()
    row, col, _, _ = F.project(P0)
    crop = (int(round(row)) - int(CROP_H * 0.38), int(round(col)) - CROP_W // 2)
    blocks, stats = [], {}
    clean, _ = render(scene, dict(parts=[], shapes=[], light={}, radius=1, crater=False), -1, set(), [])
    for name, make in VARIANTS.items():
        spec = make()
        used, counts = set(), []
        by_tick, lights = {}, {}
        for tick in range(TICKS_SHOT):
            by_tick[tick], lights[tick] = render(scene, spec, tick, used, counts)
        block = strip_block(name, by_tick, lights, crop)
        F.save_png(block, os.path.join(HERE, f"kugeleinschlag-{name}-streifen.png"))
        gif_ticks = list(range(0, TICKS_SHOT, 2))
        frames = [clean] + [by_tick[t] for t in gif_ticks] + [by_tick[TICKS_SHOT - 1]]
        M.save_gif_delays(frames, [CLEAN_CS] + [3] * len(gif_ticks) + [PAUSE_CS],
                          os.path.join(HERE, f"kugeleinschlag-{name}.gif"))
        # Messwerte: Teilchen, Dauer, Farben, Effektpixel je Bild (Unterschied zum Bild ohne Effekt)
        eff = [int((by_tick[t] != clean).any(2).sum()) for t in range(TICKS_SHOT)]
        nonzero = [t for t, e in enumerate(eff) if e > 0]
        last_particle = max((p.start + p.life + p.hold) for p in spec["parts"])
        stats[name] = dict(parts=len(spec["parts"]), peak_live=max(counts), last=last_particle,
                           gif_frames=len(frames), colours=sorted(used), peak_px=max(eff),
                           light_ticks=len([k for k, v in spec["light"].items() if v > 0]),
                           effect_ticks=nonzero[-1] + 1)
        blocks.append(block)
    for n, s in stats.items():
        print(n, s)
    title = np.tile(M.BG, (44, blocks[0].shape[1], 1))
    F.text(title, "KUGELEINSCHLAG - DREI VARIANTEN, NUR DER EFFEKT AENDERT SICH (ISSUE #852).  BALKEN = HELLIGKEIT "
                  "DES AUFLEUCHTENS, ZEIT NACH DEM TREFFER", 10, GAP, 3, M.INK)
    sep = np.tile(M.BG, (12, blocks[0].shape[1], 1))
    sheet = np.concatenate([title] + [x for b in blocks for x in (b, sep)], 0)
    F.save_png(sheet, os.path.join(HERE, "kugeleinschlag-blatt.png"))


if __name__ == "__main__":
    main()
