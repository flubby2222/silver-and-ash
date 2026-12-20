"""Probestueck #1266, Runde 2: nur "kochen". Sud als ebene Scheibe (Stufe im Modell entfernt), dickfluessiges Brodeln
(Aufwoelbungen in Sud-Farbe mit Licht- und Schattenseite, Krater, Spritzer), ruhigere Dampfschwaden.
Feuer, Menge und Licht wie Runde 1 (kessel_effekt.py wird geladen und nur in Teilen ersetzt).

Aufruf wie Runde 1:  "<Blender>/5.3/python/bin/python.exe" -I kessel_effekt_r2.py [--ohne-mp4]
Ausgabe: clips/r2_*.gif|mp4, streifen/r2_*.png, r2_messwerte.json
"""
import importlib.util
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kessel_szene as K
K.FLAT_SOUP = True
_spec = importlib.util.spec_from_file_location("kessel_effekt", os.path.join(HERE, "kessel_effekt.py"))
E = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(E)
F = K.F
W, H, FOV_F, N_FRAMES = K.W, K.H, K.FOV_F, E.N_FRAMES
STONE, GOLD, BAYER = F.STONE, F.GOLD, F.BAYER
SOUP_Y = E.SOUP_Y
LEVEL = E.LEVELS["kochen"]
LIGHT_DIR = np.array([-0.45, 0.78, 0.43])
LIGHT_DIR /= np.linalg.norm(LIGHT_DIR)

# --- Ereignisse: jede Aufwoelbung ist ein Lebenslauf (Wachsen 70 %, dann Platzen mit Krater und Ring) -------------------
EV = np.random.default_rng(2661)


def make_events():
    ev = []
    for i in range(5):                                   # grosse, eine je Sekunde (60 Ticks)
        ev.append(dict(period=1.0, big=True))
    for i in range(4):                                   # grosse, schnell (30 Ticks), je zweimal an anderer Stelle
        ev.append(dict(period=0.5, big=True))
    for i in range(9):                                   # kleine, schnell
        ev.append(dict(period=0.5, big=False))
    for e in ev:
        n = int(round(1.0 / e["period"]))
        e["pos"] = []
        for c in range(n):
            a, r = EV.uniform(0, 2 * math.pi), 0.06 + 0.31 * math.sqrt(EV.uniform())
            e["pos"].append((r * math.cos(a), r * math.sin(a)))
        e["phase"] = EV.uniform()
        e["R"] = EV.uniform(0.070, 0.120) if e["big"] else EV.uniform(0.020, 0.036)
        e["h"] = EV.uniform(0.040, 0.075) if e["big"] else EV.uniform(0.009, 0.018)
        e["aniso"] = EV.uniform(0.72, 1.4)
        e["ang"] = EV.uniform(0, math.pi)
        e["lobe"] = EV.uniform(0, 2 * math.pi)
        e["drops"] = EV.uniform(0, 1, 8)
    return ev


EVENTS = make_events()


def state(t):
    """Je Lebenslauf zum Zeitpunkt t: Mitte, Radius, Hoehe, Phase (0 Wachsen, 1 Platzen), v."""
    out = []
    for e in EVENTS:
        x = (t - e["phase"]) / e["period"]
        u = x - math.floor(x)
        idx = int(math.floor(x)) % len(e["pos"])
        out.append((e, e["pos"][idx], u))
    return out


def height(X, Z, t, st, waves=True):
    h = np.zeros(X.shape)
    for e, (cx, cz), u in st:
        dx, dz = X - cx, Z - cz
        c, s = math.cos(e["ang"]), math.sin(e["ang"])
        xr, zr = (dx * c + dz * s) / e["aniso"], (-dx * s + dz * c) * e["aniso"]
        d = np.hypot(xr, zr)
        th = np.arctan2(zr, xr)
        Rl = e["R"] * (1 + 0.18 * np.sin(3 * th + e["lobe"]) + 0.10 * np.sin(5 * th + 2 * e["lobe"]))
        if u < 0.7:
            g = u / 0.7
            Rg = Rl * (0.55 + 0.45 * math.sqrt(g))
            h += e["h"] * g ** 0.8 * np.clip(1 - (d / Rg) ** 2, 0, None) ** 1.2
        else:
            v = (u - 0.7) / 0.3
            h -= 0.45 * e["h"] * (1 - v) * np.clip(1 - (d / (0.7 * Rl)) ** 2, 0, None)
            rr = Rl * (0.8 + 0.9 * v)
            h += 0.38 * e["h"] * (1 - v) ** 1.2 * np.exp(-(((d - rr) / (0.24 * Rl)) ** 2))
    if waves:
        h += 0.004 * np.sin(2 * math.pi * t + 14 * X + 6 * Z) + 0.003 * np.sin(2 * math.pi * 2 * t - 11 * Z + 5 * X)
    return h


# --- Sud ------------------------------------------------------------------------------------------------------------------
def uv_map(ctx):
    """Affine Abbildung (x, z) -> (u, v) aus den Sudpixeln des Modells (kleinste Quadrate)."""
    if not hasattr(ctx, "_uvm"):
        Pw = ctx.gb["P"][ctx.brew] - K.KETTLE
        A = np.stack([Pw[:, 0], Pw[:, 2], np.ones(len(Pw))], 1)
        ctx._uvm = np.linalg.lstsq(A, ctx.gb["uv"][ctx.brew], rcond=None)[0]
    return ctx._uvm


def soup_albedo(ctx, level, t, rec=None, tex_mean=None):
    gb = ctx.gb
    alb = gb["alb"].copy()
    m = ctx.brew
    Pw = gb["P"][m] - K.KETTLE
    d = Pw - (ctx.cam.eye - K.KETTLE)
    d = d / np.linalg.norm(d, axis=1, keepdims=True)
    dy = np.maximum(-d[:, 1], 0.12)
    X0, Z0 = Pw[:, 0], Pw[:, 2]
    st = state(t)
    X, Z = X0.copy(), Z0.copy()
    for _ in range(3):                          # Parallaxe: wo schneidet der Blick die gewoelbte Flaeche
        h = height(X, Z, t, st)
        X, Z = X0 - d[:, 0] * h / dy, Z0 - d[:, 2] * h / dy
    # Textur haengt an der Flaeche und schwankt leicht; Kontrast zur Sud-Farbe halbiert, damit die Form liest
    uvm = uv_map(ctx)
    uv = np.stack([X, Z, np.ones_like(X)], 1) @ uvm
    a = level["wobble"]
    uv[:, 0] += a * np.sin(2 * math.pi * 2 * t + 9 * uv[:, 1])
    uv[:, 1] += a * np.cos(2 * math.pi * 3 * t + 9 * uv[:, 0])
    tex = ctx.brew_tex
    th, tw = tex.shape[:2]
    col = tex[np.clip((uv[:, 1] * th).astype(int), 0, th - 1), np.clip((uv[:, 0] * tw).astype(int), 0, tw - 1)]
    base = tex_mean * 0.72 + col * 0.28
    eps = 0.012
    h = height(X, Z, t, st)
    gx = (height(X + eps, Z, t, st) - h) / eps
    gz = (height(X, Z + eps, t, st) - h) / eps
    n = np.stack([-gx, np.ones_like(gx), -gz], 1)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    f = 1 + 0.8 * (n @ LIGHT_DIR / LIGHT_DIR[1] - 1)
    f = np.clip(f, 0.5, 1.5)
    f = np.round(f / 0.12) * 0.12                # harte Stufen
    alb[m] = np.clip(base * f[:, None], 0, 255)
    if rec is not None:
        rec["bewegt_anteil"].append(float((np.abs(f - 1) > 0.11).mean()))
        rec["hoehe_max_m"].append(float(h.max()))
        rec["hoehe_min_m"].append(float(h.min()))
    return alb


# --- Spritzer -------------------------------------------------------------------------------------------------------------
def draw_splash(pen, t, ppm, tex_mean):
    st = pen.stats
    for e, (cx, cz), u in state(t):
        if u < 0.7:
            continue
        v = (u - 0.7) / 0.3
        n = 8 if e["big"] else 3
        for j in range(n):
            a = 2 * math.pi * (e["drops"][j % 8] + j / n)
            dist = e["R"] * (0.5 + (1.4 + 0.8 * e["drops"][(j + 3) % 8]) * v)
            up = e["h"] * (1.6 + 1.2 * e["drops"][(j + 5) % 8]) * math.sin(math.pi * v)
            P = K.KETTLE + np.array([cx + dist * math.cos(a), SOUP_Y + 0.012 + up, cz + dist * math.sin(a)])
            size = (0.020 if e["big"] else 0.013) * (1 - 0.4 * v)
            px = pen.square_at(P, size, tex_mean * (0.95 if j % 3 else 1.25), 2)
            st["droplet_px"].append(px)
            st["droplets_now"] += 1


# --- Dampf: wenige grosse, ruhige Schwaden (Dichte -> drei Stufen: nichts, Raster, voll) ----------------------------------
PLUMES = np.random.default_rng(77).uniform(0, 1, (4, 6))


def draw_steam(pen, level, t, ppm):
    st = pen.stats
    cell = max(3, int(round(0.04 * ppm)))
    sx0, sy0, zc0 = pen.point(K.KETTLE + np.array([0, 0.9, 0]))
    wpx = int(0.7 * FOV_F / zc0)                  # Bereich: 0,7 m breit, 0,75 m hoch ueber dem Rand
    hpx = int(0.75 * FOV_F / zc0)
    x0, y1 = int(sx0 - wpx / 2), int(sy0 + 0.1 * FOV_F / zc0)
    y0 = y1 - hpx
    x0, y0 = max(0, x0), max(0, y0)
    x1, y1 = min(W, x0 + wpx), min(H, y1)
    if x1 <= x0 or y1 <= y0:
        return
    gy, gx = np.mgrid[y0:y1, x0:x1]
    dens = np.zeros(gx.shape)
    for i in range(4):
        col_x = (PLUMES[i, 0] - 0.5) * 0.36
        for b in range(3):
            u = (t + PLUMES[i, 1] + b / 3.0) % 1.0
            x = col_x + 0.05 * math.sin(2 * math.pi * (u + PLUMES[i, 2])) + (PLUMES[i, 3] - 0.5) * 0.06 * u
            y = E.RIM_Y + 0.05 + 0.5 * u
            rad = 0.07 + 0.10 * u
            env = min(1.0, u * 4) * (1 - u) ** 1.3 * 1.0
            sx, sy, zc = pen.point(K.KETTLE + np.array([x, y, (PLUMES[i, 4] - 0.5) * 0.2]))
            rp = rad * FOV_F / zc
            q = ((gx - sx) ** 2 + ((gy - sy) * 1.15) ** 2) / rp ** 2
            dens = np.maximum(dens, env * np.clip(1 - q, 0, None))
    lan = 1 - (1 - F.LANTERN_MIN) * min(1.0, zc0 / F.FOG_END)
    cells = 0
    cy_n, cx_n = (y1 - y0) // cell + 1, (x1 - x0) // cell + 1
    for cy in range(cy_n):
        for cx in range(cx_n):
            yy, xx = y0 + cy * cell, x0 + cx * cell
            if yy >= y1 or xx >= x1:
                continue
            dv = dens[min(cy * cell + cell // 2, y1 - y0 - 1), min(cx * cell + cell // 2, x1 - x0 - 1)]
            if dv < 0.16:
                continue
            if dv < 0.36 and (cx + cy) % 2:
                continue
            col = STONE[8 if dv >= 0.36 else 6] * lan
            cells += pen.rect(xx, yy, xx + cell, yy + cell, zc0, col) > 0
    st["steam_cell_px"].add(cell)
    st["steam_cells_now"] += cells
    st["steam_now"] += 4


# --- Bild und Kameras -----------------------------------------------------------------------------------------------------
def render_frame(ctx, k, inten, wander, rec, tex_mean):
    t = k / N_FRAMES
    gb = ctx.gb
    alb = soup_albedo(ctx, LEVEL, t, rec["sud"], tex_mean)
    pos = K.KETTLE + np.array([0.0, 0.28, 0.0]) + wander[k]
    light = F.torch_light(ctx.scene, pos, inten[k], radius=LEVEL["radius"], strength=1.9)
    light[ctx.brew] *= 0.2
    img = K.shade(gb, light, tint=alb)
    st = E.fresh_stats()
    pen = E.Pen(img, gb["z"], ctx.cam, st)
    draw_splash(pen, t, ctx.ppm, tex_mean)
    E.draw_fire(pen, LEVEL, t, ctx.ppm, inten[k])
    draw_steam(pen, LEVEL, t, ctx.ppm)
    return K.quantize(img), st


class Ctx2(E.Ctx):
    def __init__(self, dist, cam=None):
        self.dist = dist
        self.cam = cam or K.make_cam(dist)
        self.gb = K.build_gbuffer(self.cam)
        self.scene = dict(p=self.gb["P"], n=self.gb["N"])
        self.brew_tex = K.load_glb(K.KESSEL_GLB)["brew"]["tex"]
        self.brew = self.gb["id"] == K.ID_BREW
        self.ppm = FOV_F / dist
        self.eye_dist = float(np.linalg.norm(self.cam.eye - (K.KETTLE + np.array([0, SOUP_Y, 0]))))


def crop_box(ctx, w, h):
    sx, sy, _ = ctx.cam.to_screen(np.array([K.KETTLE + np.array([0, 0.62 if ctx.dist > 1.5 else 0.8, 0])]))
    return int(min(max(0, round(sx[0] - w / 2)), W - w)), int(min(max(0, round(sy[0] - h / 2)), H - h))


E.crop_box = crop_box


def main():
    results = {}
    cams = [("2m", 2.0, None), ("4m", 4.0, None),
            ("nah", 1.0, K.Cam([0.0, 1.6, K.KETTLE_Z + 1.0], [0.0, 0.82, K.KETTLE_Z]))]
    for label, dist, cam in cams:
        ctx = Ctx2(dist, cam)
        if label == "nah":
            ctx.ppm = FOV_F / ctx.eye_dist
        # Sudhoehe pruefen: ebene Flaeche
        ys = ctx.gb["P"][ctx.brew][:, 1]
        tex_mean = ctx.brew_tex.reshape(-1, 3).mean(0)
        rec = dict(sud=dict(bewegt_anteil=[], hoehe_max_m=[], hoehe_min_m=[]))
        inten, wander = E.flicker_series(LEVEL)
        frames, sts = [], []
        for k in range(N_FRAMES):
            fr, st = render_frame(ctx, k, inten, wander, rec, tex_mean)
            frames.append(fr)
            sts.append(st)
        name = f"r2_kochen_{label}"
        E.write_clip(frames, name)
        E.strip(ctx, frames, os.path.join(HERE, "streifen", name + ".png"), name.upper().replace("_", " "))
        r = E.summarize(sts)
        r["sud_hoehe_welt_m"] = [round(float(ys.min()), 4), round(float(ys.max()), 4)]
        r["sud_sichtbar"] = E.soup_visibility(ctx)
        sd = rec["sud"]
        r["wolbung_max_m"] = round(max(sd["hoehe_max_m"]), 3)
        r["krater_min_m"] = round(min(sd["hoehe_min_m"]), 3)
        r["sud_bewegt_anteil_prozent"] = [round(100 * min(sd["bewegt_anteil"]), 1), round(100 * max(sd["bewegt_anteil"]), 1)]
        r["px_je_meter_sud"] = round(ctx.ppm, 1)
        results[name] = r
        print(name, json.dumps(r, ensure_ascii=False))
    results["ereignisse"] = dict(
        lebenslaeufe_je_schleife=sum(len(e["pos"]) for e in EVENTS), gross=sum(len(e["pos"]) for e in EVENTS if e["big"]),
        klein=sum(len(e["pos"]) for e in EVENTS if not e["big"]),
        radius_gross_cm=[round(100 * min(e["R"] for e in EVENTS if e["big"]), 1), round(100 * max(e["R"] for e in EVENTS if e["big"]), 1)],
        radius_klein_cm=[round(100 * min(e["R"] for e in EVENTS if not e["big"]), 1), round(100 * max(e["R"] for e in EVENTS if not e["big"]), 1)],
        hoehe_gross_cm=[round(100 * min(e["h"] for e in EVENTS if e["big"]), 1), round(100 * max(e["h"] for e in EVENTS if e["big"]), 1)],
        schleife_ticks=60, wachsen_anteil=0.7)
    with open(os.path.join(HERE, "r2_messwerte.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(results, f, ensure_ascii=False, indent=1, sort_keys=True)


if __name__ == "__main__":
    main()
