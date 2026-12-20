"""Effekt-Probestueck: Mehr Blut und Gore in drei Stufen plus Ist-Stand (Silver & Ash, Issue #1267).

Wortlaut des Menschen: "Bisschen mehr gore/blut". Das Spiel zeigt heute beim Treffer nur das Aufblitzen der Figur
(Ghul: warmes Weiss 0,15 s, Kopftreffer Rot 0,35 s) und beim Tod das Zusammensinken in 0,4 s; Blut gibt es nicht. Die Probe zeigt
diesen Ist-Stand als Bezug und drei Stufen, jede baut auf der vorigen auf:

    HEUTE  nur Blitz (und beim Tod das Zusammensinken)
    A      dezent    - kraeftiger Blutspritzer in Schlagrichtung: Spritzer-Puff am Treffer, 13 Tropfen (Schuss 9)
    B      mittel    - A, dazu Flecken auf Boden und Wand (Tropfen hinterlassen sie), dunkle Wunde auf dem Ghul;
                       Flecken liegen 4 s, dunkeln nach und loesen sich dann Zelle fuer Zelle auf (3 s)
    C      deutlich  - B, dazu ein Schwall beim Kopftreffer (Fontaene 14 Ticks, 3 Tropfen je Tick) und beim Tod
                       (Fontaene aus dem Rumpf, wachsende Lache unter dem Koerper)

Drei Auftritte je Stufe, jeweils aus Spielersicht (854 x 480, 70 Grad, Augenhoehe 1,6 m, Blick auf den Ghul geneigt):
    N  Nahkampf-Treffer auf den Rumpf, Ghul 2,1 m entfernt (Hieb von links nach rechts)
    S  Schuss auf den Kopf (Kopftreffer, roter Blitz), Ghul 4 m entfernt
    T  tödlicher Nahkampf-Treffer: der Ghul sinkt in 0,4 s zusammen und kippt zur Seite

Teilchen sind Quadrate in Blutrot-Stufen der Hauptpalette (hart, ohne Kante, mit Tiefentest); Flecken liegen als Zellen
(4 cm) auf Boden und Wand und werden nach der Szene eingefaerbt; alles wird danach mitgekoernt (15 Bit, 4x4-Punktmuster).
Der Ghul ist das echte Modell (assets/models/ghoul.glb), gezeichnet mit einem kleinen Rasterer (glb_figuren.py); sein Zusammensinken
ist hier nur eine Naeherung (kippen um die Blickachse), die echte Bewegung kommt aus GhoulPose.

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy):

    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" -I design/proben/effekte/blut-1267/blut.py

Zeit in Spiel-Ticks (60 je Sekunde), Tick 0 = Treffer. Fester Seed, jeder Lauf liefert dieselben Dateien.
"""

import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "kugeleinschlag"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "muendungsfeuer"))
import glb_figuren as G  # noqa: E402
import kugeleinschlag as K  # noqa: E402
import muendungsfeuer as M  # noqa: E402  (nur save_gif_delays)

F = G.F
W, H = F.W, F.H
OUT = os.environ.get("BLUT_OUT", HERE)
BLOOD = [np.array(c, float) for c in F.ROWS["Blutrot"]]
STONE = F.STONE
GRAV = 8.0                     # m/s^2: schwere Tropfen (die Funken der Kugelprobe nahmen 6,5)
CELL = 0.04                    # Zellgroesse der Flecken in m
HOLD, FADE = 240, 180          # Flecken: 4 s voll sichtbar, dann 3 s Aufloesen (Ticks)
CAM_UP_FLASH = (255, 250, 235)
CRIT_FLASH = (230, 40, 50)
STAGES = ["HEUTE", "A", "B", "C"]
STAGE_LABEL = {
    "HEUTE": "HEUTE  NUR BLITZ",
    "A": "A  DEZENT  SPRITZER IN SCHLAGRICHTUNG",
    "B": "B  MITTEL  A PLUS FLECKEN UND WUNDE",
    "C": "C  DEUTLICH  B PLUS SCHWALL BEI KOPFTREFFER UND TOD",
}

SCENES = {
    "N": dict(label="NAHKAMPF", dist=2.1, pitch=-24.0, wall=-4.0, crit=False, kill=False, shot=False),
    "S": dict(label="SCHUSS KOPF", dist=4.0, pitch=-14.0, wall=-6.4, crit=True, kill=False, shot=True),
    "T": dict(label="TOD", dist=2.1, pitch=-24.0, wall=-4.0, crit=False, kill=True, shot=False),
}


def set_camera(pitch_deg):
    p = math.radians(pitch_deg)
    F.FWD = np.array([0.0, math.sin(p), -math.cos(p)])
    F.RIGHT = np.array([1.0, 0.0, 0.0])
    F.UP = np.cross(F.RIGHT, F.FWD)


# --- Szene --------------------------------------------------------------------------------------------------------------

POSES = 7                                       # Zusammensinken in 7 Stufen (Tick 0 bis 24)
COLLAPSE_TICKS = 24


def build_scene_for(cfg):
    set_camera(cfg["pitch"])
    K.WALL_Z = cfg["wall"]
    scene = K.build_scene()
    scene["d"] = F.rays()
    V, N, U, M_, imgs = G.load_glb(os.path.join(G.MODELS, "ghoul.glb"))
    foot = np.array([0.0, 0.0, -cfg["dist"]])
    figs = {}
    for k in (range(POSES) if cfg["kill"] else [0]):
        c = k / (POSES - 1)
        c = c * c * (3 - 2 * c)
        fg = G.Figures(scene)
        v, n = G.Figures.pose(V, N, foot, 0.0, roll_deg=-84.0 * c if c > 0 else 0.0, sink=0.0)
        fg.place(1, v, n, U, M_, imgs)
        figs[k] = fg
    base = F.shade(scene, np.zeros((H, W)))
    # Treffpunkte aus dem Modell: Rumpf = Mitte der Schulterhoehe, Kopf = vorderster Punkt der oberen Haelfte
    flat = V.reshape(-1, 3)
    top = flat[flat[:, 1] > 0.62]
    cfg["torso"] = foot + np.array([0.0, 0.52, 0.12])
    cfg["head"] = foot + np.array([float(top[:, 0].mean()), 0.74, float(top[:, 2].max()) - 0.05])
    return scene, figs, base


# --- Flecken ------------------------------------------------------------------------------------------------------------

class Decals:
    """Flecken als Zellen auf Boden, Stirnwand und Seitenwaenden. start (Tick, -1 = leer), Schwelle zum Aufloesen."""

    def __init__(self, scene, wall_z, rng):
        self.rng, self.wall_z = rng, wall_z
        self.nx, self.nz, self.ny = int(3.2 / CELL), int(-wall_z / CELL) + 1, int(3.5 / CELL)
        self.shape = dict(floor=(self.nx, self.nz), wall=(self.nx, self.ny), left=(self.nz, self.ny), right=(self.nz, self.ny))
        self.start = {k: np.full(s, -1, int) for k, s in self.shape.items()}
        self.thr = {k: rng.uniform(0.05, 1.0, s) for k, s in self.shape.items()}
        p, n = scene["p"], scene["n"]
        self.pix = {}
        for name, sel, u, v in (
                ("floor", n[..., 1] > 0.5, p[..., 0] + 1.6, -p[..., 2]),
                ("wall", n[..., 2] > 0.5, p[..., 0] + 1.6, p[..., 1]),
                ("left", n[..., 0] > 0.5, -p[..., 2], p[..., 1]),
                ("right", n[..., 0] < -0.5, -p[..., 2], p[..., 1])):
            iu, iv = np.floor(u / CELL).astype(int), np.floor(v / CELL).astype(int)
            ok = sel & (iu >= 0) & (iv >= 0) & (iu < self.shape[name][0]) & (iv < self.shape[name][1])
            ys, xs = np.nonzero(ok)
            self.pix[name] = (ys, xs, iu[ok], iv[ok])

    def plane_of(self, pos):
        """Welche Flaeche trifft ein Punkt, der gerade hindurch ist (oder None), und die Zellkoordinate."""
        x, y, z = pos
        if y <= 0.01:
            return "floor", x + 1.6, -z
        if z <= self.wall_z + 0.01:
            return "wall", x + 1.6, y
        if x <= -1.58:
            return "left", -z, y
        if x >= 1.58:
            return "right", -z, y
        return None

    def blob(self, plane, u, v, radius, tick, step_jitter=True):
        """Ein unregelmaessiger Fleck: Zellen im Kreis, Rand zerfranst."""
        nu, nv = self.shape[plane]
        r_cells = radius / CELL
        for iu in range(int(u / CELL - r_cells - 1), int(u / CELL + r_cells + 2)):
            for iv in range(int(v / CELL - r_cells - 1), int(v / CELL + r_cells + 2)):
                if not (0 <= iu < nu and 0 <= iv < nv):
                    continue
                d = math.hypot(iu + 0.5 - u / CELL, iv + 0.5 - v / CELL)
                if d <= r_cells * self.rng.uniform(0.55, 1.15):
                    s = self.start[plane]
                    if s[iu, iv] < 0 or s[iu, iv] > tick:
                        s[iu, iv] = tick

    def cells_alive(self, tick):
        return sum(int(((s >= 0) & (s <= tick) & ~((tick - s - HOLD) / FADE >= self.thr[k])).sum()) for k, s in self.start.items())

    def runs(self, tick):
        """Zellen zu waagerechten Laeufen zusammengefasst = Zahl der Vierecke, die das Spiel zeichnen muesste."""
        total = 0
        for k, s in self.start.items():
            vis = (s >= 0) & (s <= tick) & ~((tick - s - HOLD) / FADE >= self.thr[k])
            total += int((vis & ~np.roll(vis, 1, axis=0)).sum())
        return total

    def paint(self, img, scene, fid_map, tick):
        for name, (ys, xs, iu, iv) in self.pix.items():
            s = self.start[name][iu, iv]
            age = tick - s
            fadep = (age - HOLD) / FADE
            vis = (s >= 0) & (age >= 0) & (fadep < self.thr[name][iu, iv]) & (fid_map[ys, xs] == 0)
            if not vis.any():
                continue
            step = 3 - (age > HOLD * 0.35).astype(int) - (fadep > 0.35).astype(int)
            col = np.array([BLOOD[i] for i in range(4)])[np.clip(step, 0, 3)]
            light = (scene["bright"][ys, xs] * scene["lantern"][ys, xs] * 1.7)[:, None]
            fog = scene["fog"][ys, xs][:, None]
            val = col * light * (1 - fog) + F.FOG_COLOR * fog
            img[ys[vis], xs[vis]] = val[vis]


# --- Teilchen -------------------------------------------------------------------------------------------------------------

class Drop:
    """Ein Tropfen: fliegt mit Schwerkraft, endet an Boden oder Wand (und hinterlaesst dort optional einen Fleck)."""

    def __init__(self, decals, start, pos, vel, size, steps, life=60, stain=True, drag=0.0, splat_r=None, hold_extra=0):
        self.start, self.size, self.steps = start, size, steps
        self.track = []
        self.splat = None
        p, v = np.array(pos, float), np.array(vel, float)
        for age in range(life):
            self.track.append(p.copy())
            v = v * (1 - drag) + np.array([0, -GRAV, 0]) / 60.0
            p = p + v / 60.0
            hit = decals.plane_of(p)
            if hit is not None:
                plane, u, w = hit
                self.splat = (start + age + 1, plane, u, w, splat_r if splat_r else size * 0.7)
                break
        self.life = len(self.track)

    def draw(self, cv, tick, rec):
        age = tick - self.start
        if age < 0 or age >= self.life:
            return 0
        col = self.steps[min(int(age / self.life * len(self.steps)), len(self.steps) - 1)]
        px = cv.square(self.track[age], self.size, col, min_px=3)
        rec.append(px)
        return 1


class Cv(F.Canvas):
    """Canvas, der die Pixelgroesse jedes Quadrats meldet und mit fertigem Bild und Abstandspuffer startet."""

    def __init__(self, scene, img, dist):
        self.img, self.depth, self.scene = img, dist, scene

    def square(self, world, size_m, colour, min_px=1):
        row, col, z, dist = F.project(world)
        if z <= 0.05:
            return 0
        s = max(min_px, int(round(size_m / z * F.PX_PER_UNIT)))
        r0, c0 = int(math.floor(row - s / 2 + 0.5)), int(math.floor(col - s / 2 + 0.5))
        r1, c1, r2, c2 = max(r0, 0), max(c0, 0), min(r0 + s, H), min(c0 + s, W)
        if r2 <= r1 or c2 <= c1:
            return 0
        m = self.depth[r1:r2, c1:c2] > dist
        fog = float(np.clip((dist - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1))
        fog = fog * fog * (3 - 2 * fog)
        self.img[r1:r2, c1:c2][m] = np.asarray(colour, float) * 0.82 * (1 - fog) + F.FOG_COLOR * fog
        return s


def cone(rng, axis, half_deg, n):
    """n Richtungen im Kegel um axis (Einheitsvektor)."""
    axis = axis / np.linalg.norm(axis)
    a = np.cross(axis, [0.0, 1.0, 0.0])
    if np.linalg.norm(a) < 1e-6:
        a = np.array([1.0, 0, 0])
    a /= np.linalg.norm(a)
    b = np.cross(axis, a)
    out = []
    for _ in range(n):
        t = math.radians(half_deg) * math.sqrt(rng.random())
        phi = rng.uniform(0, 2 * math.pi)
        out.append(axis * math.cos(t) + math.sin(t) * (a * math.cos(phi) + b * math.sin(phi)))
    return out


# --- Stufen ---------------------------------------------------------------------------------------------------------------

def build_effect(stage, name, cfg, scene):
    """Alles, was zu einer Stufe und einem Auftritt gehoert: Flecken, Tropfen, Puff, Wunde, Zeichenanweisungen."""
    rng = np.random.default_rng({"N": 11, "S": 22, "T": 33}[name] * 100 + 7)    # gleiche Folge in allen Stufen
    wall = cfg["wall"]
    dec = Decals(scene, wall, np.random.default_rng(5))
    eff = dict(decals=dec, drops=[], puffs=[], wound=None, pool=None)
    if stage == "HEUTE":
        return eff
    P = cfg["head"] if cfg["shot"] else cfg["torso"]
    to_eye = (F.EYE - P) / np.linalg.norm(F.EYE - P)
    P0 = P + to_eye * 0.05                                  # knapp vor der Haut, damit der Tiefentest nicht verschluckt
    fwd = np.array([0.0, 0.0, -1.0])
    if cfg["shot"]:
        D = np.array([0.0, 0.18, -1.0])                     # Schuss: weiter nach hinten hinaus, etwas nach oben
        n_drops, speed, half = 14, (2.6, 5.2), 24
    else:
        D = fwd * 0.62 + np.array([1.0, 0, 0]) * 0.72 + np.array([0, 0.2, 0])   # Hieb von links nach rechts
        n_drops, speed, half = 22, (1.9, 4.4), 32
    stain = stage in ("B", "C")
    # Puff: grosse Quadrate, kurz, an der Einschlagstelle (Spritzer-Wolke)
    for k in range(5):
        off = (rng.random(3) - 0.5) * 0.12
        vel = cone(rng, D, 60, 1)[0] * rng.uniform(0.6, 1.4)
        eff["puffs"].append(dict(start=0, life=7 + k % 3, pos=P0 + off, vel=vel, size=0.05 + 0.012 * (k % 3)))
    for d in cone(rng, D, half, n_drops):
        v = d * rng.uniform(*speed)
        eff["drops"].append(Drop(dec, 0, P0 + (rng.random(3) - 0.5) * 0.05, v, rng.choice([0.034, 0.042, 0.05]),
                                 [BLOOD[5], BLOOD[4], BLOOD[3]], stain=stain, splat_r=rng.uniform(0.045, 0.09)))
    if stain:
        for _ in range(2):                                   # zwei Tropfen, die spaeter aus der Wunde fallen
            eff["drops"].append(Drop(dec, int(rng.integers(14, 36)), P0, np.array([0.02, -0.2, 0.05]) * rng.uniform(0.5, 1.5),
                                     0.03, [BLOOD[3], BLOOD[2]], splat_r=0.03))
        if not cfg["kill"]:
            eff["wound"] = (P, 0.075)
    if stage == "C" and (cfg["crit"] or cfg["kill"]):
        # Schwall: Fontaene ueber 14 Ticks, 3 Tropfen je Tick, steil nach oben und vorwaerts
        axis = np.array([0.0, 1.0, -0.7]) if cfg["shot"] else np.array([0.35, 1.0, -0.2])
        src = P0 if cfg["shot"] else cfg["torso"] + np.array([0.0, 0.1, 0.0]) + to_eye * 0.05
        for tick in range(2, 16):
            for d in cone(rng, axis, 38, 3):
                eff["drops"].append(Drop(dec, tick, src + (rng.random(3) - 0.5) * 0.04, d * rng.uniform(1.6, 4.4),
                                         rng.choice([0.034, 0.042, 0.05]), [BLOOD[6], BLOOD[5], BLOOD[4], BLOOD[3]],
                                         life=70, splat_r=rng.uniform(0.04, 0.075)))
        if cfg["kill"]:                                      # Lache unter dem Koerper: waechst in 70 Ticks bis 0,34 m
            c = cfg["torso"] * np.array([1, 0, 1]) + np.array([0.0, 0.0, 0.05])
            eff["pool"] = c
            for r in np.linspace(0.04, 0.34, 15):
                for ang in np.linspace(0, 2 * math.pi, max(6, int(r * 70)), endpoint=False):
                    dec.blob("floor", c[0] + 1.6 + math.cos(ang) * r, -c[2] + math.sin(ang) * r * 0.9,
                             0.045, int(20 + 60 * r / 0.34))
    for d in eff["drops"]:                                   # Flecken der Tropfen eintragen (B, C)
        if stain and d.splat:
            t, plane, u, w, r = d.splat
            dec.blob(plane, u, w, r, t)
    return eff


def flash_state(cfg, tick):
    if cfg["crit"]:
        return (CRIT_FLASH, max(0.0, 1.0 - tick / 21.0)) if tick >= 0 else None
    return (CAM_UP_FLASH, max(0.0, 1.0 - tick / 9.0)) if tick >= 0 else None


def wound_mask(fg, eff, cfg, tick, pose_key):
    if eff["wound"] is None or tick < 1:
        return None
    P, r = eff["wound"]
    pos = F.EYE + fg.scene["d"] * fg.dist[..., None]
    d = np.linalg.norm(pos - P, axis=2)
    ring = np.floor((pos[..., 0] * 90 + pos[..., 1] * 53) ) % 3 == 0
    m = (fg.fid > 0) & (d < r * np.where(ring, 0.72, 1.0))
    return m, BLOOD[2] if tick < 60 else BLOOD[1]


def render(stage, name, cfg, scene, figs, base, eff, tick, stats=None):
    fg = figs[0]
    if cfg["kill"]:
        k = int(round(min(1.0, max(0, tick) / COLLAPSE_TICKS) * (POSES - 1)))
        fg = figs[k]
    flash = flash_state(cfg, tick)
    wound = wound_mask(fg, eff, cfg, tick, 0) if tick >= 0 else None
    img = fg.compose(base, flash, (wound[0], wound[1]) if wound else None)
    if tick >= 0:
        eff["decals"].paint(img, scene, fg.fid, tick)
    cv = Cv(scene, img, fg.dist)
    sizes, live = [], 0
    if tick >= 0:
        for p in eff["puffs"]:
            age = tick - p["start"]
            if 0 <= age < p["life"]:
                pos = p["pos"] + p["vel"] * age / 60.0
                col = [BLOOD[6], BLOOD[5], BLOOD[4]][min(2, age * 3 // p["life"])]
                sizes.append(cv.square(pos, p["size"] * (1 + 0.5 * age / p["life"]), col, min_px=3))
                live += 1
        for d in eff["drops"]:
            live += d.draw(cv, tick, sizes)
    if stats is not None:
        stats.append(dict(tick=tick, live=live, sizes=[s for s in sizes if s]))
    return F.quantize(cv.img, scene["thr"])


# --- Streifen, Blatt, GIF ----------------------------------------------------------------------------------------------

STRIP_TICKS = [0, 2, 4, 7, 11, 16, 26, 45, 150, 330, 420]
CELL_W, CELL_H = 230, 210
GAP = 4
BG, INK, BAR = F.FOG_COLOR, F.STONE[14], F.GOLD[6]
SHEET_TICKS = [8, 200]


def crop_origin(cfg):
    pt = cfg["head"] if cfg["shot"] else cfg["torso"]
    row, col, _, _ = F.project(pt)
    # Ausschnitt: Treffpunkt etwas links der Mitte (Spritzer fliegen nach rechts), Boden unten mitnehmen
    return (int(np.clip(row - CELL_H * 0.45, 0, H - CELL_H)), int(np.clip(col - CELL_W * 0.42, 0, W - CELL_W)))


def cut(frame, org, w=CELL_W, h=CELL_H):
    return frame[org[0]:org[0] + h, org[1]:org[1] + w]


def label(w, txt, scale=2, h=22):
    b = np.tile(BG, (h, w, 1))
    F.text(b, txt, 4, GAP, scale, INK)
    return b


def main():
    results = {}
    frames = {}                                           # (stage, scene) -> {tick: frame}
    stats = {}
    need = sorted(set(STRIP_TICKS) | set(SHEET_TICKS) | set(range(0, 60, 2)) | set(range(60, 481, 30)) | set(range(0, 481, 6)) | {-1})
    origins = {}
    for name, cfg in SCENES.items():
        scene, figs, base = build_scene_for(cfg)
        origins[name] = crop_origin(cfg)
        for stage in STAGES:
            eff = build_effect(stage, name, cfg, scene)
            fr, st = {}, []
            for tick in need:
                fr[tick] = render(stage, name, cfg, scene, figs, base, eff, tick, st if tick >= 0 else None)
            frames[(stage, name)] = fr
            stats[(stage, name)] = dict(
                st=st, cells=max(eff["decals"].cells_alive(t) for t in range(0, 481, 6)),
                runs=max(eff["decals"].runs(t) for t in range(0, 481, 6)),
                drops=len(eff["drops"]), puffs=len(eff["puffs"]),
                cells_at={t: eff["decals"].cells_alive(t) for t in (60, 200, 330, 420, 480)})
            print(name, stage, "fertig", flush=True)
    # Messwerte
    meas = {}
    for (stage, name), s in stats.items():
        sizes = [x for e in s["st"] for x in e["sizes"]]
        live = [e["live"] for e in s["st"]]
        fr = frames[(stage, name)]
        clean = fr[-1]
        heute = frames[("HEUTE", name)]
        # Effektpixel gegenueber HEUTE (gleicher Blitz): Blutanteil im Bild
        diff = [int((fr[t] != heute[t]).any(2).sum()) for t in range(0, 481, 6)]
        last = max([t for t, d in zip(range(0, 481, 6), diff) if d > 0] or [0])
        spray_last = max([t for t in range(0, 61, 2) if (fr[t] != heute[t]).any()] or [0])
        meas[f"{stage}-{name}"] = dict(
            drops=s["drops"], puffs=s["puffs"], peak_live=max(live), px_min=min(sizes) if sizes else 0,
            px_max=max(sizes) if sizes else 0, px_median=float(np.median(sizes)) if sizes else 0,
            peak_effect_px=max(diff), peak_effect_share_pct=round(100 * max(diff) / (W * H), 2),
            effect_last_tick=last, spray_last_tick=spray_last, stain_cells_peak=s["cells"],
            stain_quads_peak=s["runs"], stain_cells_at=s["cells_at"])
    with open(os.path.join(OUT, "messwerte.json"), "w", encoding="utf-8") as f:
        json.dump(meas, f, indent=1)
    for k, v in meas.items():
        print(k, v)

    # Blatt: Zeilen = Auftritt x Zeitpunkt, Spalten = Stufen
    cw, ch = 330, 250
    rows = []
    head = label(4 * (cw + GAP) + GAP, "BLUT 1267   JE PAAR: 8 TICKS (133 MS) UND 200 TICKS (3,3 S) NACH DEM TREFFER", 2, 22)
    rows.append(head)
    for name in SCENES:
        org = crop_origin(SCENES[name])
        org = (min(org[0], H - ch), min(max(org[1] - 40, 0), W - cw))
        for tk in SHEET_TICKS:
            row = [label(cw, f"{STAGE_LABEL[s][:16]}  {SCENES[name]['label']}" if False else f"{s} {SCENES[name]['label']} {tk} T", 2, 20) for s in STAGES]
            imgs = [cut(frames[(s, name)][tk], org, cw, ch) for s in STAGES]
            line = np.concatenate(sum([[np.tile(BG, (ch + 20, GAP, 1)), np.concatenate([lb, im], 0)] for lb, im in zip(row, imgs)], []) +
                                  [np.tile(BG, (ch + 20, GAP, 1))], 1)
            rows.append(line)
            rows.append(np.tile(BG, (GAP, line.shape[1], 1)))
    F.save_png(np.concatenate(rows, 0), os.path.join(OUT, "blut-blatt.png"))

    # Streifen je Stufe: drei Zeilen (Auftritte), je Zeile die Zeitpunkte
    for stage in STAGES:
        blocks = [label(len(STRIP_TICKS) * (CELL_W + GAP) + GAP, f"{STAGE_LABEL[stage]}   ZEILEN N S T   ZEIT IN TICKS (60 JE SEKUNDE)", 3, 26)]
        for name in SCENES:
            org = origins[name]
            cells = []
            for tk in STRIP_TICKS:
                im = cut(frames[(stage, name)][tk], org)
                cap = label(CELL_W, f"{name} {tk} T  {tk * 1000 // 60} MS", 2, 18)
                cells += [np.tile(BG, (CELL_H + 18, GAP, 1)), np.concatenate([cap, im], 0)]
            cells.append(np.tile(BG, (CELL_H + 18, GAP, 1)))
            blocks.append(np.concatenate(cells, 1))
        F.save_png(np.concatenate(blocks, 0), os.path.join(OUT, f"blut-{stage.lower()}-streifen.png"))

    # GIF je Stufe: drei Auftritte nebeneinander; erste Sekunde in Echtzeit (alle 2 Ticks), danach Zeitraffer
    for stage in STAGES:
        ticks = list(range(0, 60, 2)) + list(range(60, 481, 30))
        delays = [3] * 30 + [12] * (len(ticks) - 30)
        seq = []
        for tk in ticks:
            seq.append(np.concatenate([cut(frames[(stage, n)][tk], origins[n]) for n in SCENES], 1))
        clean = np.concatenate([cut(frames[(stage, n)][-1], origins[n]) for n in SCENES], 1)
        M.save_gif_delays([clean] + seq + [seq[-1]], [30] + delays + [80], os.path.join(OUT, f"blut-{stage.lower()}.gif"))
    print("fertig")


if __name__ == "__main__":
    main()
