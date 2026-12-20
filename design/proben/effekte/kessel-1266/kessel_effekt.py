"""Probestueck #1266: brodelnder Haengekessel ueber Feuerstelle (Effekte, Runde 1).

Zwei Stufen (Simmern, Kochen) x zwei Abstaende (2 m, 4 m) + Vergleichsclip nur Sud ohne Feuer.
Alles per Skript; Bausteine (glb-Rasterer, G-Puffer, Koernung) in kessel_szene.py.

Aufruf (Python aus dem Blender-Ordner, hat NumPy; ffmpeg im PATH fuer die mp4):
    "<Blender>/5.3/python/bin/python.exe" -I kessel_effekt.py [--nur stufe_abstand ...] [--ohne-mp4]
Ausgabe: clips/*.gif, clips/*.mp4, streifen/*.png, messwerte.json
"""
import json
import math
import os
import shutil
import subprocess
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kessel_szene as K

F = K.F
W, H, FOV_F = K.W, K.H, K.FOV_F
GOLD, STONE = K.GOLD, K.STONE
_pal = json.load(open(os.path.join(K.ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
HAUT = [np.array(c, float) for r in _pal["grund"] + _pal["akzent"] if r["name"] == "Haut/Knochen" for c in r["farben"]]

N_FRAMES = 20          # Bilder je Schleife (1 s = 60 Ticks), GIF und mp4 mit 20 Bildern/s
SCRATCH = os.environ.get("KESSEL_TMP", os.path.join(os.environ.get("TEMP", "."), "kessel_frames"))
OUT = K.HERE

SOUP_Y = 0.815         # Sudflaeche in Weltmetern ueber dem Boden (Kessel-Modell: brew bei 0,78 + 0,035)
RIM_Y = 0.83

# Stufen. Gleiche Zufallsfolgen in beiden Stufen (nur die Menge und die Groesse werden skaliert).
LEVELS = {
    "simmern": dict(bubbles=7, r_m=(0.020, 0.036), cycles2=0, steam=5, steam_rise=0.30, tongues=5, texel=0.020, tscale=(0.8, 1.05),
                    embers=9, sparks=3, light_amp=0.15, wander=(0.021, 0.016), radius=2.6, wobble=0.010, glint_k=1),
    "kochen": dict(bubbles=14, r_m=(0.030, 0.058), cycles2=7, steam=10, steam_rise=0.50, tongues=8, texel=0.030, tscale=(0.85, 1.2),
                   embers=14, sparks=6, light_amp=0.25, wander=(0.035, 0.027), radius=3.4, wobble=0.024, glint_k=2),
}

RNG = np.random.default_rng(1266)
BUB = RNG.uniform(0, 1, (14, 8))        # Winkel, Radius, Phase, Groesse, 2. Lauf: Winkel, Radius, Phase, Groesse
STEAM = RNG.uniform(0, 1, (10, 5))
EMB = RNG.uniform(0, 1, (14, 5))
SPARK = RNG.uniform(0, 1, (6, 6))
TONG = RNG.uniform(0, 1, (8, 4))
NOISE = [F.loop_noise(s, 20) for s in (61, 62, 63)]
WNOISE = [F.loop_noise(s, 10) for s in (71, 72, 73)]
FLIP = F.flipbook_images(count=5, seed=353)
FLAME_COL = [GOLD[7], GOLD[6], GOLD[5], GOLD[3]]


# --- Zeichenhilfen ----------------------------------------------------------------------------------------------------
class Pen:
    def __init__(self, img, zb, cam, stats):
        self.img, self.zb, self.cam, self.stats = img, zb, cam, stats

    def rect(self, x0, y0, x1, y1, zc, col, mask=None, bias=0.04):
        x0, x1, y0, y1 = max(0, int(x0)), min(W, int(x1)), max(0, int(y0)), min(H, int(y1))
        if x1 <= x0 or y1 <= y0:
            return 0
        ok = zc - bias < self.zb[y0:y1, x0:x1]
        if mask is not None:
            ok = ok & mask[:y1 - y0, :x1 - x0]
        self.img[y0:y1, x0:x1][ok] = col
        return int(ok.sum())

    def point(self, P):
        sx, sy, zc = self.cam.to_screen(P[None])
        return float(sx[0]), float(sy[0]), float(zc[0])

    def square_at(self, P, size_m, col, min_px=2):
        sx, sy, zc = self.point(P)
        px = max(min_px, int(round(size_m * FOV_F / zc)))
        x0, y0 = int(round(sx - px / 2)), int(round(sy - px / 2))
        self.rect(x0, y0, x0 + px, y0 + px, zc, col)
        return px

    def disc(self, P, r_px, fill, rim, hi):
        sx, sy, zc = self.point(P)
        r = max(1.6, r_px)
        n = int(math.ceil(r)) + 1
        x0, y0 = int(round(sx)) - n, int(round(sy)) - n
        gy, gx = np.mgrid[0:2 * n + 1, 0:2 * n + 1]
        dx, dy = gx - n, gy - n
        d2 = dx * dx + dy * dy
        inside = d2 <= r * r + 0.3
        col = np.where((d2 > (r - 1.0) ** 2)[..., None], rim, fill)
        if r >= 3:
            hl = (np.abs(dx + r * 0.40) < 0.7) & (np.abs(dy + r * 0.40) < 0.7)
            col = np.where(hl[..., None], hi, col)
        xs0, ys0 = max(0, x0), max(0, y0)
        xe, ye = min(W, x0 + 2 * n + 1), min(H, y0 + 2 * n + 1)
        if xe <= xs0 or ye <= ys0:
            return 0
        sl = (slice(ys0 - y0, ye - y0), slice(xs0 - x0, xe - x0))
        ok = inside[sl] & (zc - 0.04 < self.zb[ys0:ye, xs0:xe])
        tgt = self.img[ys0:ye, xs0:xe]
        tgt[ok] = col[sl][ok]
        return int(round(2 * r))


def frac(x):
    return x - math.floor(x)


def smooth_series(seed_vals):
    return seed_vals


def flicker_series(level, n=N_FRAMES):
    """Lichtstaerke je Bild (1 +- Amplitude, Spitzen genau +-A) und Wanderung der Lichtmitte (Meter)."""
    a = level["light_amp"]
    s = np.array([0.55 * F.sample_loop(NOISE[0], k / n) + 0.30 * F.sample_loop(NOISE[1], k / n)
                  + 0.15 * math.sin(2 * math.pi * 3 * k / n) for k in range(n)])
    s = (s - s.mean()) / np.abs(s - s.mean()).max()
    inten = 1 + a * s
    wx = np.array([F.sample_loop(WNOISE[0], k / n) for k in range(n)]) * level["wander"][0]
    wy = np.array([F.sample_loop(WNOISE[1], k / n) for k in range(n)]) * level["wander"][1]
    wz = np.array([F.sample_loop(WNOISE[2], k / n) for k in range(n)]) * level["wander"][0]
    return inten, np.stack([wx, wy, wz], 1)


# --- Teile -----------------------------------------------------------------------------------------------------------
def draw_bubbles(pen, level, t, ppm):
    st = pen.stats
    for i in range(level["bubbles"]):
        runs = 2 if i < level["cycles2"] else 1
        xx = t * runs - BUB[i, 2]
        u, idx = frac(xx), int(math.floor(xx)) % runs
        ang, rad, sz = (BUB[i, 0], BUB[i, 1], BUB[i, 3]) if idx == 0 else (BUB[i, 4], BUB[i, 5], BUB[i, 7])
        if True:
            rr = 0.05 + 0.30 * math.sqrt(rad)
            x, z = rr * math.cos(2 * math.pi * ang), rr * math.sin(2 * math.pi * ang)
            rmax = level["r_m"][0] + (level["r_m"][1] - level["r_m"][0]) * sz
            if u < 0.7:
                r = rmax * (0.35 + 0.65 * math.sqrt(u / 0.7))
                P = K.KETTLE + np.array([x, SOUP_Y + 0.5 * r, z])
                d = pen.disc(P, r * ppm, HAUT[4] * 0.87, HAUT[6] * 0.87, HAUT[7] * 0.87)
                st["bubble_px"].append(d)
                st["bubbles_now"] += 1
            else:
                v = (u - 0.7) / 0.3
                for j in range(5):                      # fuenf Tropfen
                    a2 = 2 * math.pi * (j / 5 + ang)
                    hor = 0.02 + 0.07 * v
                    up = 0.07 * math.sin(math.pi * v) * (0.7 + 0.3 * (j % 2))
                    P = K.KETTLE + np.array([x + hor * math.cos(a2), SOUP_Y + 0.01 + up, z + hor * math.sin(a2)])
                    px = pen.square_at(P, 0.014, HAUT[6] * 0.87, 2)
                    st["droplet_px"].append(px)
                    st["droplets_now"] += 1
                rad_m = 0.025 + 0.11 * v                # Welle auf dem Sud
                for j in range(14):
                    a2 = 2 * math.pi * j / 14
                    P = K.KETTLE + np.array([x + rad_m * math.cos(a2), SOUP_Y + 0.004, z + rad_m * math.sin(a2)])
                    sx, sy, zc = pen.point(P)
                    pen.rect(round(sx) - 1, round(sy), round(sx) + 1, round(sy) + 1, zc, HAUT[5] * 0.87)
                st["rings_now"] += 1


def draw_steam(pen, level, t, ppm):
    st = pen.stats
    cell = max(2, int(round(0.02 * ppm)))
    for i in range(level["steam"]):
        ang, rad, ph, dr, sz = STEAM[i]
        u = frac(t + ph)
        rr = 0.28 * math.sqrt(rad)
        x, z = rr * math.cos(2 * math.pi * ang), rr * math.sin(2 * math.pi * ang)
        x += (dr - 0.5) * 0.12 * u
        y = RIM_Y + 0.04 + level["steam_rise"] * u
        size_m = (0.07 + 0.07 * sz) * (0.7 + 0.8 * u)
        dens = 0.75 * min(1.0, u * 5) * (1 - u) * 1.4
        sx, sy, zc = pen.point(K.KETTLE + np.array([x, y, z]))
        n = max(2, int(round(size_m * FOV_F / zc / cell)))      # Zellen je Kante
        lan = 1 - (1 - F.LANTERN_MIN) * min(1.0, zc / F.FOG_END)
        col = STONE[12 if u < 0.5 else 10] * lan
        gy, gx = np.mgrid[0:n, 0:n]
        cx, cy = n / 2 - 0.5, n / 2 - 0.5
        inside = ((gx - cx) ** 2 + (gy - cy) ** 2) <= (n / 2) ** 2 + 0.5
        x0, y0 = int(round(sx - n * cell / 2)), int(round(sy - n * cell / 2))
        cells = 0
        for cy_ in range(n):
            for cx_ in range(n):
                if not inside[cy_, cx_]:
                    continue
                thr = (F.BAYER[(cy_ + int(ph * 7)) % 4, (cx_ + i) % 4] + 0.5) / 16
                if thr < dens:
                    pen.rect(x0 + cx_ * cell, y0 + cy_ * cell, x0 + (cx_ + 1) * cell, y0 + (cy_ + 1) * cell, zc, col)
                    cells += 1
        st["steam_cell_px"].add(cell)
        st["steam_cells_now"] += cells
        st["steam_now"] += 1


def draw_fire(pen, level, t, ppm_f, intensity):
    st = pen.stats
    # Flammenzungen als Daumenkino (9 x 15 Texel, 5 Bilder, alle 6 Ticks eines), halb von Steinen/Kessel verdeckt
    n = level["tongues"]
    step = int(math.floor(t * 10))
    for i in range(n):
        ang = 2 * math.pi * ((i + 0.5) / n + 0.06 * (TONG[i, 0] - 0.5))
        r = 0.46 + 0.10 * TONG[i, 1]
        P = K.KETTLE + np.array([r * math.cos(ang), 0.12, r * math.sin(ang)])
        sx, sy, zc = pen.point(P)
        sc = level["tscale"][0] + (level["tscale"][1] - level["tscale"][0]) * TONG[i, 2]
        px = max(2, int(round(level["texel"] * sc * FOV_F / zc)))
        img = FLIP[(step + int(TONG[i, 3] * 5)) % 5]
        if TONG[i, 3] > 0.5:
            img = img[:, ::-1]
        x0, y0 = int(round(sx - 4.5 * px)), int(round(sy - 15 * px))
        for ty in range(15):
            for tx in range(9):
                c = img[14 - ty, tx]
                if c >= 0:
                    pen.rect(x0 + tx * px, y0 + ty * px, x0 + (tx + 1) * px, y0 + (ty + 1) * px, zc - 0.05, FLAME_COL[c])
        st["flame_texel_px"].append(px)
        st["flame_h_px"].append(15 * px)
    st["tongues_now"] = n
    # Glut am Boden der Feuerstelle
    for i in range(level["embers"]):
        ang, rad, ph, f, sz = EMB[i]
        r = 0.12 + 0.42 * math.sqrt(rad)
        P = K.KETTLE + np.array([r * math.cos(2 * math.pi * ang), 0.17 + 0.03 * sz, r * math.sin(2 * math.pi * ang)])
        fr = 1 + int(f * 3)
        k = 4 + int(round(1.6 * math.sin(2 * math.pi * (fr * t + ph))))
        px = pen.square_at(P, 0.03, GOLD[max(2, min(7, k))], 2)
        st["ember_px"].append(px)
    st["embers_now"] = level["embers"]
    # Funken, 36 Ticks (0,6 s) Lebensdauer, 3 cm, einmal je Schleife (Periode 1 s)
    for i in range(level["sparks"]):
        ang, rad, ph, vy, dr, wob = SPARK[i]
        u = frac(t - ph) / 0.6
        if u >= 1:
            continue
        r = 0.2 + 0.3 * rad
        x0, z0 = r * math.cos(2 * math.pi * ang), r * math.sin(2 * math.pi * ang)
        vyv = 0.9 + 0.7 * vy
        P = K.KETTLE + np.array([x0 + 0.25 * (dr - 0.5) * u + 0.04 * math.sin(2 * math.pi * (u * 1.5 + wob)), 0.30 + vyv * 0.6 * u,
                                 z0 + 0.15 * (wob - 0.5) * u])
        col = GOLD[7] if u < 0.35 else (GOLD[6] if u < 0.7 else GOLD[4])
        px = pen.square_at(P, 0.03, col, 2)
        st["spark_px"].append(px)
        st["sparks_now"] += 1


def fresh_stats():
    return dict(bubble_px=[], droplet_px=[], steam_cell_px=set(), flame_texel_px=[], flame_h_px=[], ember_px=[], spark_px=[],
                bubbles_now=0, droplets_now=0, rings_now=0, steam_now=0, steam_cells_now=0, tongues_now=0, embers_now=0, sparks_now=0)


# --- Szene je Abstand ---------------------------------------------------------------------------------------------------
class Ctx:
    def __init__(self, dist):
        self.dist = dist
        self.cam = K.make_cam(dist)
        self.gb = K.build_gbuffer(self.cam)
        self.scene = dict(p=self.gb["P"], n=self.gb["N"])
        self.brew_tex = K.load_glb(K.KESSEL_GLB)["brew"]["tex"]
        gb = self.gb
        self.brew = gb["id"] == K.ID_BREW
        rel = gb["P"] - K.KETTLE
        self.m_stone = (gb["id"] == K.ID_BASE) & (rel[..., 1] < 0.30) & (np.hypot(rel[..., 0], rel[..., 2]) < 1.1)
        self.m_belly = (gb["id"] == K.ID_BASE) & (rel[..., 1] >= 0.30) & (rel[..., 1] < 0.62) & (np.hypot(rel[..., 0], rel[..., 2]) < 0.7)
        self.m_floor = (gb["id"] == K.ID_ENV) & (gb["N"][..., 1] > 0.9)
        self.ppm = FOV_F / dist


def soup_albedo(ctx, level, t, glint_on=True):
    gb = ctx.gb
    alb = gb["alb"].copy()
    m = ctx.brew
    uv = gb["uv"][m]
    a = level["wobble"]
    f1, f2 = (1, 2) if level["glint_k"] == 1 else (2, 3)
    du = a * np.sin(2 * math.pi * f1 * t + 9 * uv[:, 1])
    dv = a * np.cos(2 * math.pi * f2 * t + 9 * uv[:, 0])
    tex = ctx.brew_tex
    h, w = tex.shape[:2]
    col = tex[np.clip(((uv[:, 1] + dv) * h).astype(int), 0, h - 1), np.clip(((uv[:, 0] + du) * w).astype(int), 0, w - 1)]
    P = gb["P"][m]
    band = np.sin(2 * math.pi * (3.0 * (P[:, 0] + 0.6 * P[:, 2]) - level["glint_k"] * t)) > 0.78
    col = np.where(band[:, None], np.minimum(col * 1.18 + 4, 255), col)
    alb[m] = col
    return alb


def render_frame(ctx, level, k, fire, inten, wander, record=None):
    t = k / N_FRAMES
    gb = ctx.gb
    alb = soup_albedo(ctx, level, t)
    light = None
    if fire:
        pos = K.KETTLE + np.array([0.0, 0.28, 0.0]) + wander[k]
        light = F.torch_light(ctx.scene, pos, inten[k], radius=level["radius"], strength=1.9)
        light[ctx.brew] *= 0.2                     # Feuer leuchtet unter dem Kessel, nicht auf den Sud
    img = K.shade(gb, light, tint=alb)
    if record is not None:
        q0 = K.quantize(img)
        lu = K.luma(q0.astype(float))
        record["stone"].append(float(lu[ctx.m_stone].mean()))
        record["belly"].append(float(lu[ctx.m_belly].mean()))
        record["floor"].append(float(lu[ctx.m_floor & (np.hypot(gb["P"][..., 0] - K.KETTLE[0], gb["P"][..., 2] - K.KETTLE[2]) < 2.0)].mean()))
    st = fresh_stats()
    pen = Pen(img, gb["z"], ctx.cam, st)
    draw_bubbles(pen, level, t, ctx.ppm)
    if fire:
        draw_fire(pen, level, t, ctx.ppm, inten[k])
    draw_steam(pen, level, t, ctx.ppm)
    return K.quantize(img), st


def light_reach(ctx, level):
    """Reichweite des Feuerlichts auf dem Boden: Abstand, bis zu dem es mindestens einen Koernungsschritt (255/31) hebt."""
    gb = ctx.gb
    alb = gb["alb"]
    pos = K.KETTLE + np.array([0.0, 0.28, 0.0])
    light = F.torch_light(ctx.scene, pos, 1.0, radius=level["radius"], strength=1.9)
    a = K.luma(K.shade(gb, light, tint=alb)) - K.luma(K.shade(gb, None, tint=alb))
    d = np.hypot(gb["P"][..., 0] - pos[0], gb["P"][..., 2] - pos[2])
    m = ctx.m_floor
    step = 255 / 31
    res = {}
    for name, thr in (("ein_Schritt", step), ("halber_Schritt", step / 2)):
        sel = m & (a >= thr)
        res[name] = round(float(d[sel].max()), 2) if sel.any() else 0.0
    return res


def soup_visibility(ctx):
    """Sichtbarer Sud in Bildpunkten, und wie viel er waere ohne Verdeckung durch Rand (Sud allein gerastert)."""
    gb = ctx.gb
    vis = int(ctx.brew.sum())
    ys, xs = np.nonzero(ctx.brew)
    box = (int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1))
    tmp = dict(z=np.full((H, W), np.inf), alb=np.zeros((H, W, 3)), P=np.zeros((H, W, 3)), N=np.zeros((H, W, 3)),
               uv=np.zeros((H, W, 2)), id=np.zeros((H, W), np.int8), bright=np.zeros((H, W)))
    p = K.load_glb(K.KESSEL_GLB)["brew"]
    K.rasterize(ctx.cam, tmp, p["P"] + p["T"] + K.KETTLE, p["N"], p["UV"], p["I"], p["tex"], K.ID_BREW)
    full = int((tmp["id"] == K.ID_BREW).sum())
    return dict(sichtbar_px=vis, ohne_verdeckung_px=full, verdeckt_anteil=round(1 - vis / full, 3), bbox_px=box,
                bild_anteil_prozent=round(100 * vis / (W * H), 2))


# --- Ausgabe -----------------------------------------------------------------------------------------------------------
def crop_box(ctx, w, h):
    sx, sy, _ = ctx.cam.to_screen(np.array([K.KETTLE + np.array([0, 0.55, 0])]))
    x0 = int(min(max(0, round(sx[0] - w / 2)), W - w))
    y0 = int(min(max(0, round(sy[0] - h / 2)), H - h))
    return x0, y0


def strip(ctx, frames, path, label):
    cw, ch, up = (340, 280, 1) if ctx.dist <= 2.5 else (170, 140, 2)
    x0, y0 = crop_box(ctx, cw, ch)
    sel = list(range(0, N_FRAMES, 2))                        # 10 Bilder, alle 0,1 s
    tw, th = cw * up, ch * up
    cols = 5
    gap = 4
    sheet = np.tile(F.FOG_COLOR, ((th + gap) * 2 + 18, (tw + gap) * cols, 1)).astype(float)
    F.text(sheet, label, 4, 4, 1, F.STONE[14])
    for n, k in enumerate(sel):
        tile = frames[k][y0:y0 + ch, x0:x0 + cw]
        if up > 1:
            tile = np.repeat(np.repeat(tile, up, 0), up, 1)
        r, c = divmod(n, cols)
        yy, xx = 18 + r * (th + gap), c * (tw + gap)
        sheet[yy:yy + th, xx:xx + tw] = tile
        F.text(sheet, str(k * 3), yy + 3, xx + 3, 1, F.GOLD[6])     # Tick im 60-Takt
    F.save_png(sheet, path)


def write_clip(frames, name):
    gif = os.path.join(OUT, "clips", name + ".gif")
    os.makedirs(os.path.dirname(gif), exist_ok=True)
    F.save_gif(frames, gif, 5)
    ff = shutil.which("ffmpeg")
    if ff and "--ohne-mp4" not in sys.argv:
        d = os.path.join(SCRATCH, name)
        os.makedirs(d, exist_ok=True)
        for k, fr in enumerate(frames):
            F.save_png(fr, os.path.join(d, "f%02d.png" % k))
        subprocess.run([ff, "-y", "-loglevel", "error", "-framerate", "20", "-i", os.path.join(d, "f%02d.png"), "-vf",
                        "loop=loop=2:size=%d:start=0,scale=1708:960:flags=neighbor,format=yuv420p" % N_FRAMES,
                        "-c:v", "libx264", "-crf", "20", "-preset", "slow", "-movflags", "+faststart",
                        os.path.join(OUT, "clips", name + ".mp4")], check=True)


def fluct(series):
    s = np.array(series)
    return dict(mittel=round(float(s.mean()), 1), min=round(float(s.min()), 1), max=round(float(s.max()), 1),
                schwankung_prozent=round(float((s.max() - s.min()) / (s.max() + s.min()) * 100), 1))


def summarize(stats_list):
    def rng(key):
        v = [x for st in stats_list for x in st[key]]
        return [int(min(v)), int(max(v))] if v else None
    return dict(
        blasen_durchmesser_px=rng("bubble_px"), tropfen_px=rng("droplet_px"), flammen_texel_px=rng("flame_texel_px"),
        flammen_hoehe_px=rng("flame_h_px"), glut_px=rng("ember_px"), funken_px=rng("spark_px"),
        dampf_zelle_px=sorted(set().union(*[st["steam_cell_px"] for st in stats_list])),
        blasen_gleichzeitig=[min(st["bubbles_now"] for st in stats_list), max(st["bubbles_now"] for st in stats_list)],
        platzer_gleichzeitig=[min(st["rings_now"] for st in stats_list), max(st["rings_now"] for st in stats_list)],
        tropfen_gleichzeitig=[min(st["droplets_now"] for st in stats_list), max(st["droplets_now"] for st in stats_list)],
        dampfwolken=max(st["steam_now"] for st in stats_list),
        dampf_zellen_gleichzeitig=[min(st["steam_cells_now"] for st in stats_list), max(st["steam_cells_now"] for st in stats_list)],
        zungen=max(st["tongues_now"] for st in stats_list), glut=max(st["embers_now"] for st in stats_list),
        funken_gleichzeitig=[min(st["sparks_now"] for st in stats_list), max(st["sparks_now"] for st in stats_list)])


def main():
    only = [a for a in sys.argv[1:] if not a.startswith("--")]
    results = {}
    os.makedirs(os.path.join(OUT, "streifen"), exist_ok=True)
    for dist in (2.0, 4.0):
        ctx = Ctx(dist)
        d = int(dist)
        results[f"abstand_{d}m"] = dict(sud=soup_visibility(ctx), px_je_meter=round(ctx.ppm, 1))
        for lname, level in LEVELS.items():
            inten, wander = flicker_series(level)
            reach = light_reach(ctx, level)
            for fire in (True, False):
                name = f"{lname}_{d}m" if fire else f"nur_sud_{lname}_{d}m"
                if only and name not in only:
                    continue
                rec = dict(stone=[], belly=[], floor=[])
                frames, sts = [], []
                for k in range(N_FRAMES):
                    fr, st = render_frame(ctx, level, k, fire, inten, wander, rec if fire else None)
                    frames.append(fr)
                    sts.append(st)
                write_clip(frames, name)
                strip(ctx, frames, os.path.join(OUT, "streifen", name + ".png"), name.upper().replace("_", " "))
                r = summarize(sts)
                if fire:
                    r["licht_radius_m"] = level["radius"]
                    r["licht_reichweite_boden_m"] = reach
                    r["licht_staerke_schwankung_prozent"] = round(float((inten.max() - inten.min()) / (inten.max() + inten.min()) * 100), 1)
                    r["licht_mitte_wanderung_cm"] = [round(float(np.ptp(wander[:, i]) * 100), 1) for i in range(3)]
                    r["helligkeit_steinring"] = fluct(rec["stone"])
                    r["helligkeit_kesselbauch"] = fluct(rec["belly"])
                    r["helligkeit_boden_bis_2m_vom_feuer"] = fluct(rec["floor"])
                results[name] = r
                print(name, json.dumps(r, ensure_ascii=False))
    if not only:
        results["schleife"] = dict(dauer_ticks=60, bilder=N_FRAMES, ticks_je_bild=3, flammenbild_alle_ticks=6, funken_leben_ticks=36,
                                   blase_leben_ticks={"simmern": 60, "kochen_haelfte": 30})
        with open(os.path.join(OUT, "messwerte.json"), "w", encoding="utf-8", newline="\n") as f:
            json.dump(results, f, ensure_ascii=False, indent=1, sort_keys=True)


if __name__ == "__main__":
    main()
