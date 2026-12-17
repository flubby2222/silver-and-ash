"""Effekt-Probestueck: Gorm bruellt beim Wechsel in Phase 2 (Silver & Ash, Issue #1230).

Szene: grosse Halle (Seitenwaende +-8 m, Decke 6 m, Rueckwand 20 m, vier Saeulen), Spieler am Ursprung, Augenhoehe
1,6 m, 70 Grad senkrecht, 854 x 480, Laterne, Nebel und 15-Bit-Koernung wie im Spiel. Gorm steht 8 m entfernt als
Silhouette aus Quadern (Masse aus GormView.cs: 3,2 m hoch; beim Aufbaeumen 3,7 m). Die Silhouette ist nur der
Massstab, sie wird nicht beurteilt; die Bewegung baut der Animationsdesigner.

Zeit: 60 Ticks je Sekunde, Tick 0 = Drop der Bossmusik. Gorm baeumt sich in 0,5 s auf, ab 0,3 s bruellt er.
Der Effekt besteht aus drei Dingen, die sich zwischen den Varianten aendern:
  1. Bruellringe: Ringe aus verzerrter Luft laufen vom Maul nach aussen. Im Ring ist das Bild um einige Bildpunkte
     nach aussen verschoben (harte Pixel, keine Weichzeichnung), die Aussenkante ist hell, der Ring schrumpft in
     ganzen Stufen. Ringe liegen als Kreis in der Bildebene und verdecken Gorm nie, sie verzerren ihn nur.
  2. Beben: Staub und Steinchen rieseln von Decke und Saeulenkoepfen (B zusaetzlich ein Staubring am Boden).
  3. Kamerawackeln: Bildverschiebung in ganzen Bildpunkten, Form wie DamageFeedback.Jolt (sin * sqrt(Rest)).

    A  zurueckhaltend: 3 Ringe, 4 Bildpunkte Verschiebung, 30 Staub + 8 Steinchen, Wackeln 0,012 rad / 1,6 s
    B  deutlich:       5 Ringe, 8 Bildpunkte Verschiebung, doppelte Kante, 80 Staub + 16 Steinchen, Staubring am Boden,
                       Wackeln 0,030 rad / 2,2 s

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy):

    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" design/proben/effekte/gorm-bruellen-1230/gorm_bruellen.py

Fester Seed, jeder Lauf liefert dieselben Dateien. Alles aus Skript, nichts heruntergeladen.
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
import fackel as F  # noqa: E402

W, H = F.W, F.H
STONE, GOLD = F.STONE, F.GOLD
F.FWD = np.array([0.0, 0.0, -1.0])
F.RIGHT = np.array([1.0, 0.0, 0.0])
F.UP = np.cross(F.RIGHT, F.FWD)
PXU = F.PX_PER_UNIT

CEIL = 6.0
HALF = 8.0
BACK = -20.0
GORM = np.array([0.0, 0.0, -8.0])          # Fusspunkt
G = 6.5
TICKS = 144                                 # 2,4 s
SHOT_TICKS = [0, 21, 42, 66, 96, 132]       # 0,0 / 0,35 / 0,7 / 1,1 / 1,6 / 2,2 s
ROAR_START = 18                             # 0,3 s: Maul auf, erster Ring, Beben beginnt
RISE_TICKS = 30                             # 0,5 s Aufbaeumen
CROP_W, CROP_H = 640, 480

# Saeulen: (x, z, halbe Breite, Hoehe); Kapitell oben 1,3-fach
COLUMNS = [(-4.5, -3.0), (4.5, -3.0), (-4.5, -13.0), (4.5, -13.0)]
COL_HALF = 0.45


def box_t(d, eye, lo, hi):
    """Strahl-Quader (Slab-Verfahren): Eintrittsabstand t (inf = Fehlschuss) und Normalenachse/-vorzeichen."""
    with np.errstate(divide="ignore", invalid="ignore"):
        inv = 1.0 / np.where(np.abs(d) < 1e-9, 1e-9, d)
        t1 = (lo - eye) * inv
        t2 = (hi - eye) * inv
    tn = np.minimum(t1, t2)
    tf = np.maximum(t1, t2)
    tmin = tn.max(-1)
    tmax = tf.min(-1)
    hit = (tmax > np.maximum(tmin, 1e-4)) & (tmin > 1e-4)
    axis = tn.argmax(-1)
    return np.where(hit, tmin, np.inf), axis


def build_scene():
    d = F.rays()
    tex = {k: F.load_png_rgb(os.path.join(ROOT, "assets", "textures", f"catacomb_{k}.png"))
           for k in ("wall", "floor", "ceiling")}
    eye = F.EYE
    inf = np.full((H, W), np.inf)
    dz = np.minimum(d[..., 2], -1e-9)
    t_back = np.where(d[..., 2] < 0, (BACK - eye[2]) / dz, inf)
    t_floor = np.where(d[..., 1] < 0, -eye[1] / np.minimum(d[..., 1], -1e-9), inf)
    t_ceil = np.where(d[..., 1] > 0, (CEIL - eye[1]) / np.maximum(d[..., 1], 1e-9), inf)
    dx = np.where(np.abs(d[..., 0]) < 1e-9, 1e-9, d[..., 0])
    t_side = np.where(d[..., 0] > 0, (HALF - eye[0]) / dx, (-HALF - eye[0]) / dx)
    t_side = np.where(t_side > 0, t_side, inf)
    t_col = inf.copy()
    col_axis = np.zeros((H, W), int)
    for cx, cz in COLUMNS:                       # Schaft und Kapitell
        for half, y0, y1 in ((COL_HALF, 0.0, CEIL - 0.7), (COL_HALF * 1.35, CEIL - 0.7, CEIL)):
            t, ax = box_t(d, eye, np.array([cx - half, y0, cz - half]), np.array([cx + half, y1, cz + half]))
            m = t < t_col
            t_col = np.where(m, t, t_col)
            col_axis = np.where(m, ax, col_axis)
    ts = [t_back, t_floor, t_ceil, t_side, t_col]
    t = np.minimum.reduce(ts)
    p = eye + d * t[..., None]
    albedo = np.zeros((H, W, 3))
    normal = np.zeros((H, W, 3))
    bright = np.zeros((H, W))

    def sample(img, u, v):
        return img[np.floor(v * 64).astype(int) % 64, np.floor(u * 64).astype(int) % 64]

    m = (t == t_back)
    albedo[m] = sample(tex["wall"], p[m][:, 0], -p[m][:, 1]); normal[m] = (0, 0, 1); bright[m] = F.WALL_BRIGHT
    m = (t == t_side) & (t != t_back)
    albedo[m] = sample(tex["wall"], p[m][:, 2], -p[m][:, 1])
    nx = np.where(p[m][:, 0] > 0, -1.0, 1.0)
    normal[m] = np.stack([nx, 0 * nx, 0 * nx], 1); bright[m] = np.where(nx < 0, 0.62, 1.0)
    m = (t == t_floor) & (t != t_back) & (t != t_side)
    albedo[m] = sample(tex["floor"], p[m][:, 0], p[m][:, 2]); normal[m] = (0, 1, 0); bright[m] = F.FLOOR_BRIGHT
    m = (t == t_ceil) & (t != t_back) & (t != t_side) & (t != t_floor)
    albedo[m] = sample(tex["ceiling"], p[m][:, 0], p[m][:, 2]); normal[m] = (0, -1, 0); bright[m] = F.CEIL_BRIGHT
    m = (t == t_col) & np.isfinite(t_col) & (t_col <= np.minimum.reduce([t_back, t_floor, t_ceil, t_side]))
    ax = col_axis[m]
    u = np.where(ax == 0, p[m][:, 2], p[m][:, 0])
    albedo[m] = sample(tex["wall"], u, -p[m][:, 1])
    bright[m] = np.where(ax == 0, 0.62, 0.82)
    normal[m] = (0, 0, 1)
    lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(t / F.FOG_END, 0, 1)
    x = np.clip((t - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
    thr = (F.BAYER[3 - np.arange(H)[:, None] % 4, np.arange(W)[None, :] % 4] + 0.5) / 16.0
    return dict(d=d, albedo=albedo, bright=bright, lantern=lantern, fog=x * x * (3 - 2 * x), depth=t, thr=thr)


# --- Gorm als Silhouette (Masse aus GormView.BodyParts, aufgebaeumt 3,7 m) -------------------------------------------

# (Name, Mitte ruhig, Groesse ruhig, Mitte aufgebaeumt, Groesse aufgebaeumt)
GORM_PARTS = [
    ("beinL", (-0.38, 0.60, 0.0), (0.50, 1.20, 0.55), (-0.45, 0.62, 0.0), (0.50, 1.24, 0.55)),
    ("beinR", (0.38, 0.60, 0.0), (0.50, 1.20, 0.55), (0.45, 0.62, 0.0), (0.50, 1.24, 0.55)),
    ("rumpf", (0.0, 1.85, 0.05), (1.50, 1.35, 1.05), (0.0, 2.20, -0.20), (1.60, 1.70, 1.05)),
    ("lende", (0.0, 1.25, 0.0), (1.40, 0.35, 0.95), (0.0, 1.30, 0.0), (1.40, 0.35, 0.95)),
    ("kopf", (0.0, 2.90, 0.35), (0.70, 0.60, 0.70), (0.0, 3.40, 0.10), (0.70, 0.60, 0.70)),
    ("armL", (-1.00, 1.70, 0.15), (0.45, 1.30, 0.45), (-1.35, 2.75, 0.10), (0.45, 1.20, 0.45)),
    ("armR", (1.00, 1.70, 0.15), (0.45, 1.30, 0.45), (1.35, 2.75, 0.10), (0.45, 1.20, 0.45)),
]
MOUTH_REST = np.array([0.0, 2.80, 0.70])         # Maul in Ruhe: Vorderkante des Kopfes
MOUTH_UP = np.array([0.0, 3.30, 0.50])           # aufgebaeumt, Kopf zurueckgelegt


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def gorm_mouth(tick):
    s = smooth(tick / RISE_TICKS)
    return GORM + MOUTH_REST * (1 - s) + MOUTH_UP * s


def draw_gorm(cv, scene, tick):
    """Zeichnet Gorm in cv.img (mit Tiefentest) und gibt die Maske seiner Bildpunkte zurueck."""
    s = smooth(tick / RISE_TICKS)
    r0, r1, c0, c1 = 20, 340, 230, 630                 # Fenster der Strahlen um Gorm
    d = scene["d"][r0:r1, c0:c1]
    best = np.full(d.shape[:2], np.inf)
    face = np.zeros(d.shape[:2])
    for _, ca, sa, cb, sb in GORM_PARTS:
        c = (1 - s) * np.array(ca) + s * np.array(cb) + GORM
        sz = (1 - s) * np.array(sa) + s * np.array(sb)
        t, ax = box_t(d, F.EYE, c - sz / 2, c + sz / 2)
        m = t < best
        best = np.where(m, t, best)
        face = np.where(m, np.where(ax == 1, 1.0, np.where(ax == 0, 0.6, 0.85)), face)
    cur = scene["depth"][r0:r1, c0:c1]
    mask = np.isfinite(best) & (best < cur)
    lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(best / F.FOG_END, 0, 1)
    x = np.clip((best - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
    fog = (x * x * (3 - 2 * x))[..., None]
    col = STONE[10][None, None] * (face * lantern * 1.25)[..., None]
    col = col * (1 - fog) + F.FOG_COLOR * fog
    img = cv.img[r0:r1, c0:c1]
    img[mask] = col[mask]
    cv.depth[r0:r1, c0:c1][mask] = best[mask]
    full = np.zeros((H, W), bool)
    full[r0:r1, c0:c1] = mask
    return full


# --- Teilchen --------------------------------------------------------------------------------------------------------


class Part:
    def __init__(self, start, life, pos, vel, size, colours, grav, drag, bounce=0.0, hold=0):
        self.start, self.life, self.size, self.colours, self.hold = start, life, size, colours, hold
        self.track = []
        p, v = np.array(pos, float), np.array(vel, float)
        for _ in range(life):
            self.track.append(p.copy())
            v = v * (1 - drag) + np.array([0, -grav, 0]) / 60.0
            p = p + v / 60.0
            if p[1] < 0.05:
                p[1] = 0.05
                v = np.array([v[0] * 0.5, abs(v[1]) * bounce, v[2] * 0.5])

    def draw(self, cv, tick):
        age = tick - self.start
        if age < 0 or age >= self.life + self.hold:
            return False
        frac = age / (self.life + self.hold)
        col = self.colours[min(int(frac * len(self.colours)), len(self.colours) - 1)]
        cv.square(self.track[min(age, self.life - 1)], self.size, col, min_px=3)
        return True


DUST_COLS = [STONE[13], STONE[12], STONE[10], STONE[8]]
CHIP_COLS = [STONE[14], STONE[12], STONE[10]]


def make_particles(seed, n_dust, n_chip, floor_ring, t_from, t_to):
    r = np.random.default_rng(seed)
    parts = []
    span = t_to - t_from
    for k in range(n_dust):                          # Staub: von Decke und Saeulenkoepfen, langsam, mit Luftwiderstand
        start = int(t_from + span * r.random())
        if k % 3 == 0:
            cx, cz = COLUMNS[int(r.integers(0, 4))]
            pos = (cx + r.uniform(-0.6, 0.6), CEIL - 0.8, cz + r.uniform(-0.6, 0.6))
        else:
            pos = (r.uniform(-7, 7), CEIL - 0.1, r.uniform(-14, -3))
        parts.append(Part(start, int(r.integers(70, 110)), pos, (r.uniform(-0.15, 0.15), -0.3, r.uniform(-0.1, 0.1)),
                          r.choice([0.16, 0.22, 0.28]), DUST_COLS, grav=0.9, drag=0.03))
    for k in range(n_chip):                          # Steinchen: fallen schnell, prallen, bleiben kurz liegen
        start = int(t_from + span * r.random())
        cx, cz = COLUMNS[int(r.integers(0, 4))] if k % 2 == 0 else (r.uniform(-6, 6), r.uniform(-12, -4))
        pos = (cx + r.uniform(-0.5, 0.5), CEIL - 0.4, cz + r.uniform(-0.5, 0.5))
        parts.append(Part(start, 70, pos, (r.uniform(-0.3, 0.3), 0, r.uniform(-0.2, 0.2)),
                          r.choice([0.12, 0.16]), CHIP_COLS, grav=G + 3, drag=0.0, bounce=0.25, hold=14))
    for n_wave, wave_start in enumerate(floor_ring):  # Staubring am Boden: laeuft von Gorms Fuessen nach aussen
        for k in range(30):
            ang = 2 * math.pi * (k + r.uniform(-0.3, 0.3)) / 30
            sp = r.uniform(4.2, 5.2)
            parts.append(Part(wave_start, 40, GORM + np.array([0, 0.1, 0]),
                              (math.cos(ang) * sp, 0.7, math.sin(ang) * sp), 0.24,
                              [STONE[12], STONE[10], STONE[8], STONE[6]], grav=1.8, drag=0.05))
    return parts


# --- Bruellringe -------------------------------------------------------------------------------------------------------


def apply_rings(img, scene, mouth, spec, tick, gorm_mask):
    """Ringe aus verzerrter Luft: Bild im Ring nach aussen verschoben, helle Aussenkante, Stufen statt Weichheit.
    Gibt (Ringmaske, Anzahl lebender Ringe, groesste Verschiebung) zurueck."""
    row, col, z, dist = F.project(mouth)
    rr, cc = np.mgrid[0:H, 0:W]
    dy, dx = rr + 0.5 - row, cc + 0.5 - col
    rad = np.hypot(dx, dy)
    ux, uy = dx / np.maximum(rad, 1e-6), dy / np.maximum(rad, 1e-6)
    far = scene["depth"] > dist - 1.0                   # nur was hinter dem Maul liegt, nicht die nahen Saeulen
    out = img.copy()
    band_all = np.zeros((H, W), bool)
    alive, maxd = 0, 0
    src = img
    for start in spec["ring_ticks"]:
        age = tick - start
        if age < 0 or age >= spec["ring_life"]:
            continue
        f = age / spec["ring_life"]
        r_m = 0.5 + spec["ring_speed"] * (age / 60.0) * (1 - 0.35 * f)
        r_px = r_m / z * PXU
        th = max(4, int(round(spec["ring_thick"] / z * PXU * (1 - 0.6 * f))))         # Dicke in Bildpunkten, schrumpft
        disp = int(round(spec["disp"] * (1 - f)))                                       # Verschiebung in ganzen Punkten
        if disp < 1:
            continue
        alive += 1
        maxd = max(maxd, disp)
        band = (np.abs(rad - r_px) < th / 2) & far
        sy = np.clip(np.rint(rr - uy * disp).astype(int), 0, H - 1)
        sx = np.clip(np.rint(cc - ux * disp).astype(int), 0, W - 1)
        out[band] = src[sy, sx][band]
        outer = r_px + th / 2
        edge = (rad > outer - spec["edge"]) & (rad <= outer) & far                    # helle Aussenkante, hart
        haze = (rad > outer - spec["edge"] - spec["haze"] * th) & (rad <= outer - spec["edge"]) & far
        out[haze & (((rr + cc) % 2 == 0))] = STONE[9]                                  # Schleier: halbe Punkte hell
        out[edge] = STONE[13]
        if spec["echo"]:                                                                  # dunkle Innenkante
            inner = (rad >= r_px - th / 2) & (rad < r_px - th / 2 + 3) & far
            out[inner] = STONE[1]
        band_all |= band
    return out, band_all, alive, maxd


# --- Varianten ---------------------------------------------------------------------------------------------------------

VARIANTS = {
    "A": dict(
        name="A  ZURUECKHALTEND",
        ring_ticks=[18, 42, 66], ring_life=60, ring_speed=6.5, ring_thick=0.55, disp=4, edge=3, haze=0.35,
        echo=False,
        dust=30, chips=8, floor_ring=[], parts_from=18, parts_to=96, seed=12301,
        quake_rad=0.012, quake_sec=1.6,
        label="A  ZURUECKHALTEND: 3 RINGE (ALLE 0,4 S), 4 PX VERSCHIEBUNG, 30 STAUB + 8 STEINCHEN, WACKELN 0,012 RAD / 1,6 S"),
    "B": dict(
        name="B  DEUTLICH",
        ring_ticks=[18, 33, 48, 63, 78], ring_life=66, ring_speed=7.0, ring_thick=0.95, disp=8, edge=4, haze=0.45,
        echo=True,
        dust=80, chips=16, floor_ring=[18, 48], parts_from=14, parts_to=100, seed=12302,
        quake_rad=0.030, quake_sec=2.2,
        label="B  DEUTLICH: 5 RINGE (ALLE 0,25 S), 8 PX VERSCHIEBUNG, 80 STAUB + 16 STEINCHEN, BODENRING, WACKELN 0,030 RAD / 2,2 S"),
}


def shake_px(spec, tick):
    age = (tick - ROAR_START) / 60.0
    if age < 0 or age > spec["quake_sec"]:
        return 0, 0
    q = math.sqrt(max(0.0, 1 - age / spec["quake_sec"]))
    a = spec["quake_rad"] * PXU * q
    return int(round(math.sin(age * 41) * a)), int(round(math.sin(age * 57) * a))


def shift(img, dx, dy):
    if dx == 0 and dy == 0:
        return img
    p = np.pad(img, ((abs(dy), abs(dy)), (abs(dx), abs(dx)), (0, 0)), mode="edge")
    return p[abs(dy) - dy:abs(dy) - dy + H, abs(dx) - dx:abs(dx) - dx + W]


def render(scene, spec, parts, tick, stats):
    light = np.zeros((H, W))
    cv = F.Canvas(scene, light)
    gmask = draw_gorm(cv, scene, tick)
    base = cv.img.copy()
    mouth = gorm_mouth(tick)
    if tick >= ROAR_START:
        cv.img, band, alive, maxd = apply_rings(cv.img, scene, mouth, spec, tick, gmask)
    else:
        band, alive, maxd = np.zeros((H, W), bool), 0, 0
    after_rings = cv.img.copy()
    n = sum(1 for p in parts if p.draw(cv, tick))
    covered = (cv.img != after_rings).any(2) & gmask
    gn = max(1, int(gmask.sum()))
    st = stats.setdefault("t", {})
    st[tick] = dict(rings=alive, disp=maxd, parts=n, gorm_px=gn,
                    ring_share=float((band & gmask).sum()) / gn, cover_share=float(covered.sum()) / gn,
                    ring_px=int(band.sum()), part_px=int(((cv.img != after_rings).any(2)).sum()))
    img = F.quantize(cv.img, scene["thr"])
    dx, dy = shake_px(spec, tick)
    stats.setdefault("shake", []).append((dx, dy))
    return shift(img, dx, dy)


def crop_box():
    row, col, _, _ = F.project(GORM + np.array([0, 2.6, 0]))
    top = int(round(row)) - int(CROP_H * 0.42)
    left = int(round(col)) - CROP_W // 2
    return max(0, top), max(0, min(left, W - CROP_W))


def overview(name, spec, frames):
    top, left = crop_box()
    top = min(top, H - CROP_H)
    gap, head, foot = 6, 70, 40
    cols, rows = 3, 2
    w = cols * CROP_W + (cols + 1) * gap
    h = head + rows * (CROP_H + foot) + gap
    sheet = np.tile(F.FOG_COLOR, (h, w, 1))
    F.text(sheet, spec["label"], 10, gap, 2, STONE[14])
    F.text(sheet, "GORM 3,2 M (AUFGEBAEUMT 3,7 M) IN 8 M, SPIELERSICHT 854X480, AUSSCHNITT 640X480. TICK 0 = DROP", 40, gap, 2, STONE[11])
    for n, tick in enumerate(SHOT_TICKS):
        r, c = divmod(n, cols)
        x = gap + c * (CROP_W + gap)
        y = head + r * (CROP_H + foot)
        sheet[y:y + CROP_H, x:x + CROP_W] = frames[tick][top:top + CROP_H, left:left + CROP_W]
        F.text(sheet, f"T={tick / 60:.2f} S  (TICK {tick})", y + CROP_H + 10, x + 4, 2, STONE[14])
    F.save_png(sheet, os.path.join(HERE, f"gorm-bruellen-{name}-uebersicht.png"))


def gif_frames(frames):
    top, left = crop_box()
    top = min(top, H - CROP_H)
    return [frames[t][top:top + CROP_H, left:left + CROP_W] for t in range(0, TICKS, 4)]


def main():
    scene = build_scene()
    for name, spec in VARIANTS.items():
        parts = make_particles(spec["seed"], spec["dust"], spec["chips"], spec["floor_ring"], spec["parts_from"],
                               spec["parts_to"])
        stats = {}
        frames = {t: render(scene, spec, parts, t, stats) for t in range(TICKS)}
        overview(name, spec, frames)
        gf = gif_frames(frames)
        F.save_gif(gf + [gf[-1]], os.path.join(HERE, f"gorm-bruellen-{name}.gif"), 7)   # 15 Bilder/s
        st = stats["t"]
        ring_ticks = [t for t in st if st[t]["rings"]]
        print(name, "Ringe sichtbar Ticks", ring_ticks[0], "-", ring_ticks[-1], "(", len(ring_ticks), ")",
              "max gleichzeitig", max(st[t]["rings"] for t in st), "max Verschiebung", max(st[t]["disp"] for t in st))
        print("  max Teilchen im Bild", max(st[t]["parts"] for t in st),
              "max Ringflaeche px", max(st[t]["ring_px"] for t in st),
              "max Teilchenflaeche px", max(st[t]["part_px"] for t in st))
        print("  Gorm von Ringen beruehrt max %.0f%%, von Teilchen verdeckt max %.1f%%" %
              (100 * max(st[t]["ring_share"] for t in st), 100 * max(st[t]["cover_share"] for t in st)))
        late = [st[t]["ring_share"] for t in st if t >= 108]
        print("  Ringe auf Gorm ab 1,8 s (Beginn Sturmangriff): max %.0f%%; Ringe auf Gorm waehrend Bruellen 0,3-1,8 s: max %.0f%%" %
              (100 * max(late), 100 * max(st[t]["ring_share"] for t in st if 18 <= t < 108)))
        pxs = []
        for p in parts:
            for a, w in enumerate(p.track):
                z = -w[2]
                if z > 0.5:
                    pxs.append((max(3, int(round(p.size / z * PXU))), p.size))
        print("  Teilchengroesse Bildpunkte min", min(x for x, _ in pxs), "max", max(x for x, _ in pxs),
              "Median", sorted(x for x, _ in pxs)[len(pxs) // 2])
        sh = stats["shake"]
        print("  Wackeln max |dx|", max(abs(a) for a, _ in sh), "max |dy|", max(abs(b) for _, b in sh),
              "letzter Tick mit Wackeln", max(i for i, (a, b) in enumerate(sh) if a or b))
        mouth_px = F.project(gorm_mouth(30))
        print("  Maul (Tick 30) Bildzeile/-spalte", round(mouth_px[0]), round(mouth_px[1]), "Tiefe", round(mouth_px[2], 2))


if __name__ == "__main__":
    main()
