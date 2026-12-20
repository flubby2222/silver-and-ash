"""Probestueck #1266, Runde 3: nur der Dampf. Sud, Feuer, Licht und Tropfen bleiben exakt wie in Runde 2 (kessel_effekt_r2).
Dampf: heller, durchscheinender Schleier in drei Stufen, 2x2-Pixel-Raster, ueber dem Sud duenn, ueber dem Kesselrand sichtbar.
Variante a = breiter Schleier, Variante b = einzelne aufsteigende Fahnen.
Aufruf:  "<Blender>/5.3/python/bin/python.exe" -I kessel_effekt_r3.py [--ohne-mp4]
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kessel_effekt_r2 as R2
import kessel_szene as K

E, F = R2.E, R2.F
W, H, FOV_F, N_FRAMES = R2.W, R2.H, R2.FOV_F, R2.N_FRAMES
STONE, GOLD, BAYER = F.STONE, F.GOLD, F.BAYER
VARIANT = "a"
LAST = {}
CELL = 2                                   # Rasterblock in Pixeln (Bild: 1 Pixel, Koernung 4x4)
LEVELS_A = (0.26, 0.42, 0.60)              # drei Deckungsstufen


def blobs(variant, t):
    """Liste (x, y_ueber_Rand, z, radius_m, staerke) in Metern, Schleife genau 1 s."""
    out = []
    rng = np.random.default_rng(3303 if variant == "a" else 3304)
    n = 7 if variant == "a" else 5
    base = rng.uniform(0, 1, (n, 5))
    for i in range(n):
        for b in range(3):
            u = (t + base[i, 0] + b / 3.0) % 1.0
            if variant == "a":
                x = (base[i, 1] - 0.5) * 0.46 * (0.5 + 0.9 * u) + 0.03 * math.sin(2 * math.pi * (u + base[i, 2]))
                rad = 0.13 + 0.24 * u
                y = 0.05 + 0.60 * u
                s = 1.5
            else:
                x = (base[i, 1] - 0.5) * 0.30 + 0.06 * math.sin(2 * math.pi * (u * 1.0 + base[i, 2])) * (0.4 + u)
                rad = 0.06 + 0.09 * u
                y = 0.05 + 0.75 * u
                s = 1.7
            env = min(1.0, u * 3.5) * (1 - u) ** 1.2
            out.append((x, y, (base[i, 3] - 0.5) * 0.22, rad, s * env))
    return out


def draw_steam(pen, level, t, ppm):
    st = pen.stats
    cam = pen.cam
    sx0, sy0, zc0 = pen.point(K.KETTLE + np.array([0, E.RIM_Y, 0]))
    s_m = FOV_F / zc0
    x0, x1 = int(sx0 - 0.55 * s_m), int(sx0 + 0.55 * s_m)
    y0, y1 = int(sy0 - 1.05 * s_m), int(sy0 + 0.15 * s_m)
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(W, x1), min(H, y1)
    LAST["alpha"] = None
    if x1 <= x0 or y1 <= y0:
        return
    gy, gx = np.mgrid[y0:y1, x0:x1].astype(float)
    dens = np.zeros(gx.shape)
    for (x, y, z, rad, s) in blobs(VARIANT, t):
        sx, sy, zc = pen.point(K.KETTLE + np.array([x, E.RIM_Y + y, z]))
        rp = rad * FOV_F / zc
        q = ((gx - sx) ** 2 + (gy - sy) ** 2) / rp ** 2
        # Fransen: periodische Stoerung am Rand, damit es kein glatter Fleck ist
        ang = np.arctan2(gy - sy, gx - sx)
        q = q * (1 + 0.35 * np.sin(3 * ang + 6.28 * t + sx * 0.05) + 0.2 * np.sin(5 * ang - 12.56 * t))
        dens = np.maximum(dens, s * np.clip(1 - q, 0, None))
    # dicht ueber dem Sud duenn: Gewicht nach Hoehe ueber dem Kesselrand (Bildhoehe ueber dem hinteren Rand gemessen)
    hy = (sy0 - gy) / s_m                                   # Meter ueber dem Rand (Bild-Naeherung)
    ramp = np.clip((hy - 0.02) / 0.20, 0, 1)
    dens = dens * (0.25 + 0.75 * ramp ** 1.3)
    # Quantisierung in drei Stufen mit 2x2-Raster und Punktmuster
    cy_i = (gy.astype(int) // CELL)
    cx_i = (gx.astype(int) // CELL)
    thr = (BAYER[cy_i % 4, cx_i % 4] + 0.5) / 16.0
    lvl = np.zeros(dens.shape, dtype=int)
    for k, edge in enumerate((0.10, 0.28, 0.5)):
        lvl = np.where(dens + (thr - 0.5) * 0.12 > edge, k + 1, lvl)
    alpha = np.array([0.0, *LEVELS_A])[lvl]
    # Farbe: heller Stein, unten leicht vom Feuer gewaermt
    lan = 1 - (1 - F.LANTERN_MIN) * min(1.0, zc0 / F.FOG_END)
    warm = np.clip(1 - hy / 0.35, 0, 1)[..., None] * 0.22
    col = (STONE[14] * lan)[None, None, :] * (1 - warm) + (GOLD[4] * lan)[None, None, :] * warm
    # Tiefe: wie die Kesselmitte, hinter der vorderen Wand
    sub = pen.img[y0:y1, x0:x1]
    ok = (zc0 < pen.zb[y0:y1, x0:x1]) & (alpha > 0)
    new = sub * (1 - alpha[..., None]) + col * alpha[..., None]
    sub[ok] = new[ok]
    full = np.zeros((H, W))
    full[y0:y1, x0:x1] = np.where(ok, alpha, 0)
    LAST["alpha"] = full
    st["steam_cell_px"].add(CELL)
    st["steam_cells_now"] += int(ok.sum()) // (CELL * CELL)
    st["steam_now"] += 1


R2.draw_steam = draw_steam


def main():
    results = {}
    cams = [("2m", 2.0, None), ("4m", 4.0, None),
            ("nah", 1.0, K.Cam([0.0, 1.6, K.KETTLE_Z + 1.0], [0.0, 0.82, K.KETTLE_Z]))]
    global VARIANT
    for variant in ("a", "b"):
        VARIANT = variant
        for label, dist, cam in cams:
            ctx = R2.Ctx2(dist, cam)
            if label == "nah":
                ctx.ppm = FOV_F / ctx.eye_dist
            tex_mean = ctx.brew_tex.reshape(-1, 3).mean(0)
            rec = dict(sud=dict(bewegt_anteil=[], hoehe_max_m=[], hoehe_min_m=[]))
            inten, wander = E.flicker_series(R2.LEVEL)
            vis = ctx.brew & (ctx.gb["id"] == K.ID_BREW)
            n_vis = int(vis.sum())
            frames, sts, cover, wmean, lum_d = [], [], [], [], []
            for k in range(N_FRAMES):
                fr, st = R2.render_frame(ctx, k, inten, wander, rec, tex_mean)
                frames.append(fr)
                sts.append(st)
                a = LAST["alpha"]
                if a is not None and n_vis:
                    cover.append(float((a[vis] > 0).mean()))
                    wmean.append(float(a[vis].mean()))
                    m = a > 0
                    if m.any():
                        # Helligkeitsdifferenz zum Bild ohne Dampf ist nicht noetig: Dampf ist Mischung mit STONE[13]
                        pass
            name = f"r3_{variant}_{label}"
            E.write_clip(frames, name)
            E.strip(ctx, frames, os.path.join(HERE, "streifen", name + ".png"), name.upper().replace("_", " "))
            r = E.summarize(sts)
            r["sud_sichtbar_px"] = n_vis
            r["sud_verdeckt_anteil_prozent_max_min_mittel"] = [round(100 * max(cover), 1), round(100 * min(cover), 1), round(100 * float(np.mean(cover)), 1)]
            r["sud_deckung_gewichtet_prozent_max"] = round(100 * max(wmean), 1)
            r["dampf_pixel_raster"] = CELL
            r["dampf_stufen_deckung"] = list(LEVELS_A)
            results[name] = r
            print(name, json.dumps(r, ensure_ascii=False)[:600])
    with open(os.path.join(HERE, "r3_messwerte.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(results, f, ensure_ascii=False, indent=1, sort_keys=True)


if __name__ == "__main__":
    main()
