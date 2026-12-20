"""Effekt-Probestueck: Flaechenangriff des Gruftwaechters (Silver & Ash, Issue #1332).

Der Waechter stoesst den Laternenstab auf den Boden; nach einer Ankuendigung (72 Ticks = 1,2 s) geht ein Lichtring
von ihm aus (Radius 4 m). Spieler im Ring nehmen Schaden, andere Gegner werden geheilt.

Szene: Halle aus dem Gorm-Probestueck (854 x 480, 70 Grad, Augenhoehe 1,6 m, Laterne, Nebel, 15-Bit-Koernung).
Waechter: angenommenes Modell warden_r6 (modell/warden_r6.glb), hier als Ruhehaltung per eigenem Z-Puffer-Zeichner
gerastert (nur Massstab, die Bewegung baut der Animationsdesigner). Zwei Verbuendete als Silhouette aus Quadern:
einer im Ring (2,8 m vom Waechter), einer ausserhalb (6,0 m); der draussen bleibt unberuehrt.

Drei Varianten, alle mit denselben Zeiten (Ankuendigung 0 bis 72, Ring 72 bis 96, Nachglimmen bis 108, Heilzeichen ab
Ankunft des Rings am Verbuendeten):
    A  Lichtring flach : gestrichelte Linie am Rand, flaches Lichtband laeuft nach aussen, Heilzeichen: Funken
    B  Flaeche + Welle : Boden fuellt sich von innen, niedrige Lichtwand (0,55 m) laeuft nach aussen, Heilzeichen: Wendel
    C  Speichenrad     : acht Speichen wachsen zum Rand, Lichtlanzen wandern nach aussen, Heilzeichen: Kreuze

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy):
    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" design/proben/effekt/flaechenangriff-1332/flaechenangriff.py
Fester Seed, jeder Lauf liefert dieselben Dateien. Alles aus Skript, nichts heruntergeladen.
"""

import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "gorm-bruellen-1230"))
import fackel as F  # noqa: E402
import gorm_bruellen as G  # noqa: E402  (setzt die gerade Kamera von F)

W, H = F.W, F.H
EYE = F.EYE
PXU = F.PX_PER_UNIT
GOLD, STONE = F.GOLD, F.STONE
_pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
SKIN = [np.array(c, float) for c in {r["name"]: r["farben"] for r in _pal["grund"]}["Haut/Knochen"]]
HEAL = [SKIN[3], SKIN[4], SKIN[5], SKIN[6], SKIN[7]]      # Salbei bis fast weiss, Palettenreihe Haut/Knochen

RADIUS = 4.0
ANN, WAVE, GLOW, TICKS = 72, 24, 108, 150
SHOTS = [0, 36, 66, 74, 80, 88, 98, 118, 140]
R_ALLY, R_FAR = 2.8, 6.0


class Setup:
    """Alles, was nur vom Abstand des Waechters abhaengt: Boden, Waechter, Verbuendete (einmal gezeichnet)."""

    def __init__(self, scene, dist):
        self.scene = scene
        self.wz = -dist
        self.warden = np.array([0.0, 0.0, -dist])
        d, dep = scene["d"], scene["depth"]
        p = EYE + d * np.where(np.isfinite(dep), dep, 0)[..., None]
        self.floor = np.isfinite(dep) & (np.abs(p[..., 1]) < 0.02)
        self.fx, self.fz = p[..., 0], p[..., 2]
        self.r = np.hypot(self.fx - self.warden[0], self.fz - self.warden[2])
        self.th = np.arctan2(self.fz - self.warden[2], self.fx - self.warden[0])
        sc = dict(scene)
        sc["p"] = p
        sc["n"] = np.where(self.floor[..., None], np.array([0, 1.0, 0]), np.array([0, 0, 0.0]))
        self.lscene = sc
        self.depth = dep.copy()
        self.layers = []                         # (Maske, Bild) der festen Figuren
        self.lantern_mask = None
        self.allies = []
        self._warden()
        a1 = self.warden + np.array([2.0, 0, -1.95])           # 2,8 m vom Waechter
        a2 = self.warden + np.array([-5.5, 0, -2.4])           # 6,0 m
        self.allies = [self._ally(a1), self._ally(a2)]
        self.floor_free = self.floor & (self.depth >= dep - 1e-6)
        self.ally_pos = [a1, a2]

    # --- Waechter (Z-Puffer-Zeichner fuer die glb-Datei) ---------------------------------------------------------
    def _warden(self):
        b = open(os.path.join(HERE, "modell", "warden_r6.glb"), "rb").read()
        jl = struct.unpack("<I", b[12:16])[0]
        j = json.loads(b[20:20 + jl])
        binb = b[20 + jl + 8:]

        def acc(i):
            a = j["accessors"][i]
            bv = j["bufferViews"][a["bufferView"]]
            ct = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}[a["componentType"]]
            n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
            return np.frombuffer(binb, ct, a["count"] * n, bv.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(a["count"], n)

        tex = F.load_png_rgb(os.path.join(HERE, "modell", "warden_r6.png"))
        zbuf = np.full((H, W), np.inf)
        col = np.zeros((H, W, 3))
        node = np.full((H, W), -1)
        names = []
        for ni, nd in enumerate(j["nodes"]):
            names.append(nd["name"])
            pr = j["meshes"][nd["mesh"]]["primitives"][0]
            pos = acc(pr["attributes"]["POSITION"]).astype(float) + np.array(nd["translation"]) + self.warden
            uv = acc(pr["attributes"]["TEXCOORD_0"]).astype(float)
            idx = acc(pr["indices"])[:, 0].astype(int).reshape(-1, 3)
            v = pos - EYE
            z = v @ F.FWD
            sx = (v @ F.RIGHT) / z
            sy = (v @ F.UP) / z
            cx = (sx / (F.TAN * W / H) + 1) / 2 * W
            cy = (1 - sy / F.TAN) / 2 * H
            for tri in idx:
                zt = z[tri]
                if (zt <= 0.2).any():
                    continue
                xs, ys = cx[tri], cy[tri]
                c0, c1 = max(int(xs.min()), 0), min(int(xs.max()) + 1, W)
                r0, r1 = max(int(ys.min()), 0), min(int(ys.max()) + 1, H)
                if c1 <= c0 or r1 <= r0:
                    continue
                den = (ys[1] - ys[2]) * (xs[0] - xs[2]) + (xs[2] - xs[1]) * (ys[0] - ys[2])
                if abs(den) < 1e-9:
                    continue
                rr, cc = np.mgrid[r0:r1, c0:c1]
                px, py = cc + 0.5, rr + 0.5
                l0 = ((ys[1] - ys[2]) * (px - xs[2]) + (xs[2] - xs[1]) * (py - ys[2])) / den
                l1 = ((ys[2] - ys[0]) * (px - xs[2]) + (xs[0] - xs[2]) * (py - ys[2])) / den
                l2 = 1 - l0 - l1
                ins = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
                if not ins.any():
                    continue
                iz = l0 / zt[0] + l1 / zt[1] + l2 / zt[2]
                zf = 1.0 / np.maximum(iz, 1e-9)
                u = (l0 / zt[0] * uv[tri[0], 0] + l1 / zt[1] * uv[tri[1], 0] + l2 / zt[2] * uv[tri[2], 0]) * zf
                w = (l0 / zt[0] * uv[tri[0], 1] + l1 / zt[1] * uv[tri[1], 1] + l2 / zt[2] * uv[tri[2], 1]) * zf
                m = ins & (zf < zbuf[r0:r1, c0:c1])
                if not m.any():
                    continue
                nrm = np.cross(pos[tri[1]] - pos[tri[0]], pos[tri[2]] - pos[tri[0]])
                nrm = nrm / max(np.linalg.norm(nrm), 1e-9)
                cen = pos[tri].mean(0) - EYE
                face = abs(float(nrm @ cen)) / np.linalg.norm(cen)
                tx = np.clip(np.floor(u * 128).astype(int), 0, 127)
                ty = np.clip(np.floor(w * 128).astype(int), 0, 127)
                t = tex[ty, tx] * (0.45 + 0.75 * face)
                zbuf[r0:r1, c0:c1][m] = zf[m]
                col[r0:r1, c0:c1][m] = t[m]
                node[r0:r1, c0:c1][m] = ni
        d = self.scene["d"]
        dist = zbuf / np.maximum(d @ F.FWD, 1e-6)
        mask = np.isfinite(zbuf) & (dist < self.depth)
        lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(dist / F.FOG_END, 0, 1)
        x = np.clip((dist - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
        fog = (x * x * (3 - 2 * x))[..., None]
        col = col * lantern[..., None]
        col = col * (1 - fog) + F.FOG_COLOR * fog
        self.w_mask, self.w_img = mask, col
        self.lantern_mask = mask & (np.array(names, dtype=object)[np.maximum(node, 0)] == "lantern")
        self.depth = np.where(mask, dist, self.depth)
        px = np.where(mask.any(1))[0]
        self.warden_px = (int(px.min()), int(px.max()))

    # --- Verbuendeter als Silhouette (Ghul, 1,75 m) --------------------------------------------------------------
    def _ally(self, foot):
        parts = [((-0.17, 0.45, 0.0), (0.22, 0.9, 0.25)), ((0.17, 0.45, 0.0), (0.22, 0.9, 0.25)),
                 ((0.0, 1.2, 0.0), (0.55, 0.7, 0.3)), ((0.0, 1.68, 0.12), (0.26, 0.28, 0.26)),
                 ((-0.42, 1.15, 0.12), (0.16, 0.8, 0.18)), ((0.42, 1.15, 0.12), (0.16, 0.8, 0.18))]
        d = self.scene["d"]
        best = np.full((H, W), np.inf)
        face = np.zeros((H, W))
        for c, sz in parts:
            c = np.array(c) + foot
            sz = np.array(sz)
            t, ax = G.box_t(d, EYE, c - sz / 2, c + sz / 2)
            m = t < best
            best = np.where(m, t, best)
            face = np.where(m, np.where(ax == 1, 1.0, np.where(ax == 0, 0.6, 0.85)), face)
        mask = np.isfinite(best) & (best < self.depth)
        lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(best / F.FOG_END, 0, 1)
        x = np.clip((best - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
        fog = (x * x * (3 - 2 * x))[..., None]
        col = SKIN[3][None, None] * (face * lantern * 1.25)[..., None]
        col = col * (1 - fog) + F.FOG_COLOR * fog
        self.depth = np.where(mask, best, self.depth)
        return mask, col


def heal_colour(i):
    return HEAL[max(0, min(4, i))]


# --- Teilchen und Flaechen ----------------------------------------------------------------------------------------


def cylinder_t(setup, R, h):
    """Strahlschnitt mit senkrechtem Zylindermantel um den Waechter: Liste (t, gueltig) fuer vordere und hintere Wand."""
    d = setup.scene["d"]
    ox, oz = EYE[0] - setup.warden[0], EYE[2] - setup.warden[2]
    dx, dz, dy = d[..., 0], d[..., 2], d[..., 1]
    a = np.maximum(dx * dx + dz * dz, 1e-9)
    b = 2 * (ox * dx + oz * dz)
    c = ox * ox + oz * oz - R * R
    disc = b * b - 4 * a * c
    sq = np.sqrt(np.maximum(disc, 0))
    out = []
    for t in ((-b - sq) / (2 * a), (-b + sq) / (2 * a)):
        y = EYE[1] + dy * t
        out.append((t, (disc > 0) & (t > 0.05) & (y >= 0) & (y <= h)))
    return out


def paint_wave_body(cv, setup, Ro, th, h, colours):
    """Niedrige Lichtwand (B): Aussenwand, Innenwand (Rueckseite) und Oberseite, mit Tiefentest."""
    d = setup.scene["d"]
    best = np.full((H, W), np.inf)
    colour = np.zeros((H, W, 3))
    checker = ((np.arange(H)[:, None] + np.arange(W)[None, :]) % 2 == 0)
    for R, (front_c, back_c) in ((Ro, colours[:2]), (Ro - th, colours[2:4])):
        (t1, v1), (t2, v2) = cylinder_t(setup, R, h)
        for t, v, c in ((t1, v1, front_c), (t2, v2, back_c)):
            m = v & (t < best)
            best = np.where(m, t, best)
            yy = (EYE[1] + d[..., 1] * t)[m] / h
            shade_c = np.where((yy < 0.35)[:, None], GOLD[2], np.where((yy < 0.8)[:, None], c, GOLD[6]))
            colour[m] = np.where(checker[m][:, None], shade_c, shade_c * 0.8)
    dy = np.minimum(d[..., 1], -1e-9)
    tt = (h - EYE[1]) / dy
    pxx, pzz = EYE[0] + d[..., 0] * tt, EYE[2] + d[..., 2] * tt
    rr = np.hypot(pxx - setup.warden[0], pzz - setup.warden[2])
    top = (tt > 0.05) & (rr <= Ro) & (rr >= Ro - th) & (tt < best)
    best = np.where(top, tt, best)
    colour[top] = colours[4]
    vis = np.isfinite(best) & (best < cv.depth)
    cv.img[vis] = colour[vis]
    return vis


def pillar(cv, base, h, w, colour):
    try:
        cv.polygon(base, [(-w, 0), (w, 0), (w * 0.55, h), (-w * 0.55, h)], colour)
    except ValueError:
        pass                                       # ausserhalb des Bildes


def cross(cv, centre, s, colour):
    a, b = s / 2, s / 6
    cv.polygon(centre, [(-a, -b), (a, -b), (a, b), (-a, b)], colour)
    cv.polygon(centre, [(-b, -a), (b, -a), (b, a), (-b, a)], colour)


# --- Varianten ----------------------------------------------------------------------------------------------------


def wave_radius(t):
    u = min(max((t - ANN) / WAVE, 0.0), 1.0)
    return RADIUS * u


def lamp_intensity(var, t):
    if t < ANN:
        k = t / ANN
        return {"A": 0.15 + 0.35 * k, "B": 0.2 + 0.5 * k, "C": 0.15 + 0.4 * k}[var]
    u = (t - ANN) / WAVE
    flash = {"A": 0.9, "B": 1.4, "C": 1.0}[var]
    return max(0.1, flash * (1 - min(u, 2.0) / 2.0)) if t < ANN + 2 * WAVE else 0.0


def floor_paint(cv, setup, m, colour):
    m = m & setup.floor_free
    cv.img[m] = colour


def checker(a=2):
    rr, cc = np.mgrid[0:H, 0:W]
    return ((rr + cc) % a == 0), ((rr % 2 == 0) & (cc % 2 == 0))


CHK, SPARSE = checker()


def draw_A(cv, setup, t):
    r, th = setup.r, setup.th
    stats = {}
    if t < ANN + 12:
        N = 32
        dash = (np.floor((th + math.pi) / (2 * math.pi) * N * 2) % 2 == 0)
        prog = min(t / 48.0, 1.0) * 2 * math.pi
        sweep = ((th + math.pi * 0.5) % (2 * math.pi)) <= prog
        width = 0.08 if t < ANN else 0.08 * (1 - (t - ANN) / 12)
        rim = (np.abs(r - RADIUS) < width) & dash & sweep
        c = GOLD[2] if t < 48 else (GOLD[4] if t < 60 else (GOLD[7] if (t // 4) % 2 == 0 else GOLD[3]))
        floor_paint(cv, setup, rim, c)
        stats["ann"] = int((rim & setup.floor_free).sum())
    if ANN <= t < ANN + WAVE + 12:
        R = wave_radius(t)
        w = 0.5 if t < ANN + WAVE else 0.5 * (1 - (t - ANN - WAVE) / 12)
        body = (r <= R) & (r > R - w)
        trail = (r <= R - w) & (r > R - w - 0.6)
        edge = (r <= R) & (r > R - 0.1)
        floor_paint(cv, setup, trail & SPARSE, GOLD[2])
        floor_paint(cv, setup, body & CHK, GOLD[4])
        floor_paint(cv, setup, body & ~CHK, GOLD[2])
        floor_paint(cv, setup, edge, GOLD[6])
        stats["wave"] = int(((body | trail) & setup.floor_free).sum())
    return stats


def draw_B(cv, setup, t):
    r = setup.r
    stats = {}
    if t < ANN:
        Rf = RADIUS * t / ANN
        fill = (r < Rf)
        c = GOLD[3] if t >= ANN - 12 and (t // 3) % 2 == 0 else GOLD[2]
        floor_paint(cv, setup, fill & SPARSE & (r > 0.4), c)
        floor_paint(cv, setup, (np.abs(r - Rf) < 0.07) & (t > 3), GOLD[5])
        floor_paint(cv, setup, np.abs(r - RADIUS) < 0.05, GOLD[3])
        stats["ann"] = int(((fill & SPARSE) & setup.floor_free).sum())
    elif t < GLOW + 6:
        k = max(0.0, 1 - (t - ANN) / 30.0)
        R = wave_radius(t)
        behind = (r < R - 0.55)
        floor_paint(cv, setup, behind & SPARSE & (k > 0), GOLD[3] if k > 0.5 else GOLD[2])
        floor_paint(cv, setup, np.abs(r - RADIUS) < 0.05, GOLD[3] if t < GLOW else STONE[8])
        stats["flash"] = int(((behind & SPARSE) & setup.floor_free).sum())
    if ANN <= t < ANN + WAVE + 14:
        R = min(wave_radius(t) + 0.0, RADIUS)
        grow = min(1.0, (t - ANN) / 5.0) if t < ANN + WAVE else max(0.0, 1 - (t - ANN - WAVE) / 14.0)
        if grow > 0.05:
            vis = paint_wave_body(cv, setup, max(R, 0.45), 0.3, 0.55 * grow, (GOLD[4], GOLD[3], GOLD[3], GOLD[2], GOLD[6]))
            stats["wave"] = int(vis.sum())
    return stats


def draw_C(cv, setup, t):
    r, th = setup.r, setup.th
    stats = {}
    spokes = 8
    om = 0.4 * t / 60.0
    ph = ((th - om) % (2 * math.pi / spokes))
    dang = np.minimum(ph, 2 * math.pi / spokes - ph)
    lat = r * np.sin(np.minimum(dang, math.pi / 2))
    if t < ANN + 36:
        L = RADIUS * min(t / 60.0, 1.0)
        fade = 1.0 if t < ANN else max(0.0, 1 - (t - ANN) / 36.0)
        if fade > 0:
            spoke = (lat < 0.07) & (r < L) & (r > 0.5)
            ring = (np.abs(r - RADIUS) < 0.07) & (t >= 40)
            c = GOLD[2] if t < 30 else (GOLD[3] if t < 54 else GOLD[5])
            if t >= ANN:
                c = GOLD[7] if t < ANN + 12 else (GOLD[5] if t < ANN + 24 else GOLD[3])
            if t >= 60 and t < ANN and (t // 4) % 2 == 0:
                c = GOLD[6]
            floor_paint(cv, setup, spoke, c)
            floor_paint(cv, setup, ring, c)
            stats["ann"] = int(((spoke | ring) & setup.floor_free).sum())
    if ANN <= t < ANN + WAVE + 10:
        R = wave_radius(t)
        grow = 1.0 if t < ANN + WAVE else max(0.0, 1 - (t - ANN - WAVE) / 10.0)
        n = 16
        for k in range(n):
            a = 2 * math.pi * k / n + 0.2
            base = setup.warden + np.array([math.cos(a) * R, 0.0, math.sin(a) * R])
            pillar(cv, base, 1.3 * grow, 0.07, GOLD[6] if k % 2 == 0 else GOLD[5])
        stats["wave"] = n
    return stats


DRAW = {"A": draw_A, "B": draw_B, "C": draw_C}


# --- Heilzeichen --------------------------------------------------------------------------------------------------

HEAL_LIFE = 54


def heal_start(ally_r):
    return ANN + int(round(ally_r / RADIUS * WAVE))


def draw_heal(cv, setup, var, t, ally_idx, stats):
    if ally_idx != 0:
        return
    foot = setup.ally_pos[0]
    t0 = heal_start(R_ALLY)
    age = t - t0
    if age < 0 or age >= HEAL_LIFE:
        return
    sizes = []
    if var == "A":
        for k in range(6):
            a = age - k * 4
            if a < 0 or a >= 40:
                continue
            ang = k * 2.4
            pos = foot + np.array([math.cos(ang) * 0.3, 0.2 + 1.3 * a / 40.0, math.sin(ang) * 0.3])
            cv.square(pos, 0.14, heal_colour(4 - a * 3 // 40), min_px=4)
            sizes.append(0.14)
        if age < 16:
            m = (np.abs(setup.r_ally(0) - (0.25 + age * 0.05)) < 0.07)
            floor_paint(cv, setup, m, HEAL[3])
    elif var == "B":
        for k in range(8):
            a = age - k * 3
            if a < 0 or a >= 36:
                continue
            ang = k * 0.9 + a * 0.2
            pos = foot + np.array([math.cos(ang) * 0.42, 0.1 + 1.6 * a / 36.0, math.sin(ang) * 0.42])
            cv.square(pos, 0.15, heal_colour(4 - a // 12), min_px=4)
            sizes.append(0.15)
        if age < 26:
            m = (setup.r_ally(0) < 0.9) & CHK
            floor_paint(cv, setup, m, HEAL[3] if age < 14 else HEAL[1])
    else:
        for k in range(3):
            a = age - k * 9
            if a < 0 or a >= 34:
                continue
            pos = foot + np.array([(k - 1) * 0.22, 1.9 + 0.9 * a / 34.0, 0.0])
            cross(cv, pos, 0.48, heal_colour(4 - a // 12))
            sizes.append(0.48)
    stats["heal_px"] = sizes


def ally_flash(img, setup, t):
    age = t - heal_start(R_ALLY)
    if 0 <= age < 8:
        k = 0.6 if age < 4 else 0.3
        m, _ = setup.allies[0]
        img[m] = img[m] * (1 - k) + HEAL[3] * k


# --- Bild --------------------------------------------------------------------------------------------------------


def render(setup, var, t, stats):
    light = np.zeros((H, W))
    ints = lamp_intensity(var, t)
    if ints > 0:
        lamp = setup.warden + np.array([0.7, 1.9, 0.66])
        light = F.torch_light(setup.lscene, lamp, ints, radius=5.0, strength=1.2)
        light = np.where(setup.floor, light, 0.0)
    cv = F.Canvas(setup.scene, light)
    cv.depth = setup.depth.copy()
    cv.img[setup.w_mask] = setup.w_img[setup.w_mask]
    lm = setup.lantern_mask
    if t < ANN + 40:
        k = min(1.0, t / ANN) if t < ANN else max(0.0, 1 - (t - ANN) / 40)
        glow = GOLD[5] * (1 - k) + GOLD[7] * k
        cv.img[lm] = np.where(cv.img[lm].sum(1, keepdims=True) > 200, glow, cv.img[lm] * (0.6 + 0.6 * k))
    for m, col in setup.allies:
        cv.img[m] = col[m]
    ally_flash(cv.img, setup, t)
    stats[t] = DRAW[var](cv, setup, t) or {}
    draw_heal(cv, setup, var, t, 0, stats[t])
    # Staubstoss am Stab (Tick 0 bis 30), fuer alle Varianten gleich
    if t < 30:
        foot = setup.warden + np.array([0.7, 0.05, 0.66])
        r = np.random.default_rng(1332)
        for k in range(10):
            a = 2 * math.pi * k / 10 + r.uniform(-0.2, 0.2)
            sp = r.uniform(0.6, 1.1)
            pos = foot + np.array([math.cos(a), 0, math.sin(a)]) * sp * t / 60.0 + np.array([0, 0.25 * math.sin(t / 30.0 * math.pi) * 0.6, 0])
            cv.square(pos, 0.12, [STONE[13], STONE[11], STONE[9]][min(2, t // 10)], min_px=3)
    return F.quantize(cv.img, setup.scene["thr"])


def _r_ally(self, i):
    p = self.ally_pos[i]
    return np.hypot(self.fx - p[0], self.fz - p[2])


Setup.r_ally = _r_ally


# --- Blatt, Clip, Messwerte ---------------------------------------------------------------------------------------

LABELS = {
    "A": "A  LICHTRING FLACH: GESTRICHELTE LINIE, FLACHES BAND, HEILZEICHEN FUNKEN",
    "B": "B  FLAECHE UND WELLE: BODEN FUELLT SICH, LICHTWAND 0,55 M, HEILZEICHEN WENDEL",
    "C": "C  SPEICHENRAD: ACHT SPEICHEN, LICHTLANZEN WANDERN NACH AUSSEN, HEILZEICHEN KREUZE",
}


def crop(img, cols=(107, 747), rows=(120, 480)):
    return img[rows[0]:rows[1], cols[0]:cols[1]]


def sheet(var, frames, path, shots, title2, cols=3, rect=((107, 747), (120, 480)), zoom=None, setup=None):
    cw, ch = rect[0][1] - rect[0][0], rect[1][1] - rect[1][0]
    gap, head, foot = 6, 70, 34
    rows = (len(shots) + cols - 1) // cols
    zh = 0
    if zoom:
        zh = 2 * 200 + foot + gap
    w = cols * cw + (cols + 1) * gap
    h = head + rows * (ch + foot) + gap + zh
    img = np.tile(F.FOG_COLOR, (h, w, 1))
    F.text(img, LABELS[var], 10, gap, 2, STONE[14])
    F.text(img, title2, 40, gap, 2, STONE[11])
    for n, t in enumerate(shots):
        r, c = divmod(n, cols)
        x, y = gap + c * (cw + gap), head + r * (ch + foot)
        img[y:y + ch, x:x + cw] = frames[t][rect[1][0]:rect[1][1], rect[0][0]:rect[0][1]]
        F.text(img, f"T={t / 60:.2f} S (TICK {t})", y + ch + 10, x + 4, 2, STONE[14])
    if zoom:
        y0 = head + rows * (ch + foot) + gap
        F.text(img, "NAHSICHT VERBUENDETER IM RING (2-FACH)", y0, gap, 2, STONE[11])
        pos = setup.ally_pos[0]
        rr, cc, _, _ = F.project(pos + np.array([0, 1.0, 0]))
        top, left = int(rr) - 100, int(cc) - 100
        for n, t in enumerate(zoom):
            part = frames[t][max(0, top):max(0, top) + 200, max(0, left):max(0, left) + 200]
            big = np.repeat(np.repeat(part, 2, 0), 2, 1)
            x = gap + n * (400 + gap)
            if x + 400 > w:
                break
            img[y0 + 24:y0 + 24 + 400, x:x + 400] = big
            F.text(img, f"TICK {t}", y0 + 24 + 404, x + 4, 2, STONE[14])
    F.save_png(img, path)


def lum(img):
    return img @ np.array([0.2126, 0.7152, 0.0722])


def main():
    scene = G.build_scene()
    out = []
    for dist, tag in ((5.0, "spiel"), (2.5, "innen")):
        setup = Setup(scene, dist)
        if tag == "spiel":
            out.append(f"Waechter in Bildzeilen {setup.warden_px[0]} bis {setup.warden_px[1]} = {setup.warden_px[1] - setup.warden_px[0]} Bildpunkte hoch bei {dist} m")
        for var in "ABC":
            stats = {}
            ticks = range(TICKS) if tag == "spiel" else [72, 76, 80, 84, 90, 100]
            frames = {t: render(setup, var, t, stats) for t in ticks}
            if tag == "spiel":
                sheet(var, frames, os.path.join(HERE, f"blatt_{var}.png"), SHOTS,
                      "SPIELERSICHT 5 M VOM WAECHTER, UMKREIS 4 M, ANKUENDIGUNG 1,2 S. VERBUENDETER IM RING (RECHTS), EINER DRAUSSEN (LINKS)",
                      zoom=[t for t in (heal_start(R_ALLY) + k for k in (0, 6, 16, 30))], setup=setup)
                gf = [crop(frames[t]) for t in range(0, TICKS, 3)]
                F.save_gif(gf + [gf[-1]], os.path.join(HERE, f"clip_{var}.gif"), 5)
                out += measure(setup, var, frames, stats)
            else:
                sheet(var, frames, os.path.join(HERE, f"innensicht_{var}.png"), [72, 80, 90, 100], "SPIELER 2,5 M VOM WAECHTER, MITTEN IM RING",
                      cols=2, rect=((0, 854), (60, 480)))
    open(os.path.join(HERE, "messwerte.txt"), "w", encoding="utf-8").write("\n".join(out) + "\n")
    print("\n".join(out))


def measure(setup, var, frames, stats):
    o = []
    inside = setup.floor_free & (setup.r < RADIUS)
    base = float(lum(frames[0].astype(float))[inside].mean())
    peak_ann = max(float(lum(frames[t].astype(float))[inside].mean()) for t in range(0, ANN))
    peak_rel = max(float(lum(frames[t].astype(float))[inside].mean()) for t in range(ANN, GLOW))
    o.append(f"{var}: sichtbare Bodenflaeche im Ring {int(inside.sum())} px; mittlere Helligkeit dort Tick 0: {base:.1f}, hoechste Ankuendigung: {peak_ann:.1f} "
             f"(+{100 * (peak_ann / base - 1):.0f} %), hoechste Ausloesung: {peak_rel:.1f} (+{100 * (peak_rel / base - 1):.0f} %)")
    ann = [stats[t].get("ann", 0) for t in range(ANN)]
    wav = [stats[t].get("wave", 0) for t in range(ANN, TICKS)]
    o.append(f"{var}: Ankuendigung max Flaeche {max(ann)} px (Tick {ann.index(max(ann))}); Ausloesung max Flaeche/Teile {max(wav)}; "
             f"Ring sichtbar Ticks {ANN} bis {max([t for t in range(ANN, TICKS) if stats[t].get('wave') or stats[t].get('flash')] or [ANN])}")
    # Bandbreite in Bildpunkten: Senkrechte durch die Bildmitte des Waechters, hintere Ringkante, Tick 84 (Ring bei 2,0 m)
    for tt in (80, 90):
        f = frames[tt].astype(float)
        f0 = frames[0].astype(float)
        diff = (np.abs(f - f0).sum(2) > 60)
        col = int(F.project(setup.warden)[1])
        # Lauf der geaenderten Punkte in der Bildspalte des Waechters oberhalb der Fuesse (hintere Kante des Rings)
        row_f = int(F.project(setup.warden)[0])
        run = diff[row_f - 40:row_f + 1, col - 3:col + 4].any(1)
        o.append(f"{var}: Tick {tt}: geaenderte Bildzeilen in den 40 Zeilen ueber den Fuessen des Waechters: {int(run.sum())}")
    hp = stats[heal_start(R_ALLY) + 10].get("heal_px", [])
    if hp:
        zz = -setup.ally_pos[0][2]
        pxs = [max(4, int(round(s / zz * PXU))) for s in hp]
        o.append(f"{var}: Heilzeichen: {len(hp)} Teile gleichzeitig, Seitenlaenge {min(pxs)} bis {max(pxs)} px bei {zz:.1f} m Abstand, Dauer {HEAL_LIFE} Ticks = {HEAL_LIFE / 60:.2f} s")
    o.append(f"{var}: Zeiten: Ankuendigung {ANN} Ticks = {ANN / 60:.1f} s, Ring {WAVE} Ticks = {WAVE / 60:.2f} s (Geschwindigkeit {RADIUS / (WAVE / 60):.1f} m/s), Gesamt {TICKS} Ticks")
    return o


if __name__ == "__main__":
    main()
