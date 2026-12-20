"""Effekt-Probestueck Runde 3: Flaechenangriff des Gruftwaechters (Issue #1332), zurueck zur Lichtwelle aus B.

Urteil zu Runde 2: "Vllt. doch eher, wie das erste B, aber mit den genannten effekten. Der kreis zur markierung ist ok."
Ausgelegt (von der Leitung): Ausloesung wieder wie B (nach aussen laufende Lichtwand, 0,55 m), dazu die Partikel aus
Runde 1/2 (keine Streifen/Speichen am Boden); die gestrichelte Kreislinie aus E bleibt als Ankuendigung. Gemildert
werden die Maengel von B: zu grell, Wand verdeckt Beine und Stab, Heilzeichen (Wendel) kaum lesbar.
    G  nah an B   : gestrichelte Kreislinie (E), Lichtwand wie B (dunkler getoent, Waechter-Silhouette durchscheinend),
                    Funken loesen sich von der Wellenfront
    H  wie G      : dazu Bodentoenung aus Punkten waehrend der Ankuendigung (kein Streifen), Funkenregen nach der Welle (F)
    I  wie G      : Welle niedrig (0,30 m) und ueberall durchscheinend (Schachbrett), Heilkreuz plus Heilfunken (F)
Gleiche Rahmenwerte wie bisher (Umkreis 4 m, Ankuendigung 72 Ticks, Welle 24 Ticks, Lampe wie D/E/F).
Heilzeichen: in allen drei das Kreuz (Wendel aus B war kaum lesbar).

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy, ca. 6 Minuten):
    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" -I design/proben/effekt/flaechenangriff-1332/flaechenangriff_r3.py
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import flaechenangriff_r2 as R2  # noqa: E402  (laedt Runde 1)

R1 = R2.R1
F, G = R1.F, R1.G
GOLD, STONE = R1.GOLD, R1.STONE
ANN, WAVE, TICKS, RADIUS, H, W, EYE = R1.ANN, R1.WAVE, R1.TICKS, R1.RADIUS, R1.H, R1.W, R1.EYE
VARS = "GHI"
psq = R2.psq


def wave_body(cv, setup, Ro, th, h, colours, dither):
    """Lichtwand wie B (R1.paint_wave_body), aber Pixel in `dither` nur im Schachbrett (Waechter scheint durch)."""
    d = setup.scene["d"]
    best = np.full((H, W), np.inf)
    colour = np.zeros((H, W, 3))
    checker = ((np.arange(H)[:, None] + np.arange(W)[None, :]) % 2 == 0)
    for R, (front_c, back_c) in ((Ro, colours[:2]), (Ro - th, colours[2:4])):
        (t1, v1), (t2, v2) = R1.cylinder_t(setup, R, h)
        for t, v, c in ((t1, v1, front_c), (t2, v2, back_c)):
            m = v & (t < best)
            best = np.where(m, t, best)
            yy = (EYE[1] + d[..., 1] * t)[m] / h
            shade_c = np.where((yy < 0.35)[:, None], GOLD[2], np.where((yy < 0.8)[:, None], c, colours[4]))
            colour[m] = np.where(checker[m][:, None], shade_c, shade_c * 0.8)
    dy = np.minimum(d[..., 1], -1e-9)
    tt = (h - EYE[1]) / dy
    pxx, pzz = EYE[0] + d[..., 0] * tt, EYE[2] + d[..., 2] * tt
    rr = np.hypot(pxx - setup.warden[0], pzz - setup.warden[2])
    top = (tt > 0.05) & (rr <= Ro) & (rr >= Ro - th) & (tt < best)
    best = np.where(top, tt, best)
    colour[top] = colours[4]
    vis = np.isfinite(best) & (best < cv.depth) & (~dither | checker)
    cv.img[vis] = colour[vis]
    return vis


def _dither_all(setup):
    return np.ones((H, W), bool)


def wave(cv, setup, t, var):
    if not (ANN <= t < ANN + WAVE + 14):
        return 0
    R = min(R1.wave_radius(t), RADIUS)
    grow = min(1.0, (t - ANN) / 5.0) if t < ANN + WAVE else max(0.0, 1 - (t - ANN - WAVE) / 14.0)
    if grow <= 0.05:
        return 0
    if var == "I":
        h, th, dith = 0.30 * grow, 0.22, _dither_all(setup)          # niedrig, durchscheinend
        cols = (GOLD[4], GOLD[3], GOLD[3], GOLD[2], GOLD[5])
    else:
        h, th, dith = 0.55 * grow, 0.30, setup.w_mask             # Hoehe wie B, nur ueber dem Waechter durchscheinend
        cols = (GOLD[4], GOLD[3], GOLD[3], GOLD[2], GOLD[5])
    return int(wave_body(cv, setup, max(R, 0.45), th, h, cols, dith).sum())


def ann_line(cv, setup, t):
    """Gestrichelte Kreislinie aus E (6 cm, im Uhrzeigersinn)."""
    if t >= ANN + 12:
        return 0
    r, th = setup.r, setup.th
    N = 32
    dash = (np.floor((th + math.pi) / (2 * math.pi) * N * 2) % 2 == 0)
    prog = min(t / 48.0, 1.0) * 2 * math.pi
    sweep = ((th + math.pi * 0.5) % (2 * math.pi)) <= prog
    width = 0.06 if t < ANN else 0.06 * (1 - (t - ANN) / 12)
    rim = (np.abs(r - RADIUS) < width) & dash & sweep
    R1.floor_paint(cv, setup, rim, R2.ann_colour(t) if t < ANN else GOLD[4])
    return int((rim & setup.floor_free).sum())


def floor_tint(cv, setup, t):
    """H: Bodenfuellung als Punktraster (jeder vierte Punkt), ohne Streifen, ohne Randlinie."""
    if t >= ANN:
        return 0
    Rf = RADIUS * t / ANN
    m = (setup.r < Rf) & R1.SPARSE & (setup.r > 0.4)
    R1.floor_paint(cv, setup, m, GOLD[2] if t < ANN - 12 else GOLD[3])
    return int((m & setup.floor_free).sum())


def front_sparks(cv, setup, t, emit=6):
    n = 0
    rng = np.random.default_rng(13331)
    for ri, te in enumerate(R2.E_ROUNDS):
        for j in range(emit):
            jit = rng.uniform(-0.12, 0.12, 3)
            age = t - te
            if not (0 <= age < 24):
                continue
            a = 2 * math.pi * j / emit + (ri % 2) * math.pi / emit + jit[0] * 0.5
            Rb = R1.wave_radius(te)
            s = age / 60.0
            R = Rb + 0.6 * s + jit[1] * 0.4
            y = 0.1 + 1.8 * s - 2.2 * s * s + jit[2] * 0.3
            col = GOLD[7] if age < 6 else (GOLD[5] if age < 14 else GOLD[3])
            psq(cv, setup.warden + np.array([math.cos(a) * R, max(y, 0.03), math.sin(a) * R]), 0.06 if age < 14 else 0.05, col)
            n += 1
    return n


def ash_rain(cv, setup, t, count=40):
    n = 0
    for r, a, te, y0, sway in R2.ASH[:count]:
        age = t - te
        if not (0 <= age < R2.F_FALL + 6):
            continue
        u = min(age / R2.F_FALL, 1.0)
        y = 0.03 + y0 * (1 - u)
        col = GOLD[6] if u < 0.3 else (GOLD[4] if u < 0.7 else GOLD[2])
        psq(cv, setup.warden + np.array([math.cos(a) * r + 0.12 * sway * math.sin(age / 7.0), y, math.sin(a) * r]), 0.07, col)
        n += 1
    return n


def heal_sparks(cv, setup, t):
    n = 0
    age = t - R1.heal_start(R1.R_ALLY)
    if 0 <= age < 34:
        foot = setup.ally_pos[0]
        for k in range(10):
            a = 2 * math.pi * k / 10
            u = min(max((age - k % 3 * 3) / 26.0, 0.0), 1.0)
            if u <= 0 or u >= 1:
                continue
            e = u * u * (3 - 2 * u)
            start = foot + np.array([math.cos(a) * 1.3, 0.08, math.sin(a) * 1.3])
            end = foot + np.array([0.0, 1.35, 0.0])
            psq(cv, start * (1 - e) + end * e, 0.07, R1.heal_colour(1 + int(e * 3)))
            n += 1
    return n


def draw_G(cv, setup, t):
    ann = ann_line(cv, setup, t)
    wv = wave(cv, setup, t, "G")
    return {"ann": ann, "wave": wv, "parts": front_sparks(cv, setup, t, 6)}


def draw_H(cv, setup, t):
    tint = floor_tint(cv, setup, t)
    ann = ann_line(cv, setup, t)
    wv = wave(cv, setup, t, "H")
    return {"ann": ann + tint, "wave": wv, "parts": front_sparks(cv, setup, t, 6) + ash_rain(cv, setup, t)}


def draw_I(cv, setup, t):
    ann = ann_line(cv, setup, t)
    wv = wave(cv, setup, t, "I")
    return {"ann": ann, "wave": wv, "parts": front_sparks(cv, setup, t, 6) + heal_sparks(cv, setup, t)}


R1.DRAW.update({"G": draw_G, "H": draw_H, "I": draw_I})
R1.LABELS.update({
    "G": "G  LICHTWELLE WIE B: GESTRICHELTE KREISLINIE, FUNKEN VON DER FRONT, KREUZ",
    "H": "H  WIE G, DAZU BODENTOENUNG (PUNKTE) UND FUNKENREGEN NACH DER WELLE",
    "I": "I  WIE G, WELLE NIEDRIG UND DURCHSCHEINEND, KREUZ PLUS HEILFUNKEN",
})
_prev_lamp = R1.lamp_intensity


def _lamp(var, t):
    if var in VARS:
        return R2._lamp("D", t)
    return _prev_lamp(var, t)


R1.lamp_intensity = _lamp


def occlusion(setup, frames, var):
    """Anteil der Waechter-Silhouette (ohne Laterne), der gegenueber Tick 0 veraendert ist; Spitze und Tick 80."""
    m = setup.w_mask & ~setup.lantern_mask
    n = int(m.sum())
    f0 = frames[0].astype(float)
    share = {}
    for t in range(ANN, ANN + WAVE + 14):
        share[t] = float((np.abs(frames[t].astype(float) - f0).sum(2) > 60)[m].sum()) / n
    tp = max(share, key=share.get)
    return (f"{var}: Waechter-Silhouette (ohne Laterne, {n} px) von Welle/Partikeln verdeckt: Spitze {100 * share[tp]:.0f} % (Tick {tp}), "
            f"Tick 80: {100 * share[80]:.0f} %, Tick 90: {100 * share[90]:.0f} %")


def main():
    scene = G.build_scene()
    out = []
    setup = R1.Setup(scene, 5.0)
    for var in VARS:
        R2.LOG.clear()
        stats = {}
        frames = {t: R1.render(setup, var, t, stats) for t in range(TICKS)}
        R1.sheet(var, frames, os.path.join(HERE, f"blatt_{var}.png"), R1.SHOTS,
                 "SPIELERSICHT 5 M VOM WAECHTER, UMKREIS 4 M, ANKUENDIGUNG 1,2 S. VERBUENDETER IM RING (RECHTS), EINER DRAUSSEN (LINKS)",
                 zoom=[R1.heal_start(R1.R_ALLY) + k for k in (0, 6, 16, 30)], setup=setup)
        gf = [R1.crop(frames[t]) for t in range(0, TICKS, 3)]
        F.save_gif(gf + [gf[-1]], os.path.join(HERE, f"clip_{var}.gif"), 5)
        out += R1.measure(setup, var, frames, stats)
        out.append(occlusion(setup, frames, var))
        out += R2.particle_lines(var, stats, list(range(TICKS)))
        print(var, "fertig", flush=True)
    wx, wz = -2.2, -3.0
    si = R2.SetupAt(scene, wx, wz)
    d_pl = math.hypot(wx, wz)
    t_hit = ANN + int(round(d_pl / RADIUS * WAVE))
    out.append(f"Innensicht: Waechter {d_pl:.2f} m vom Spieler (Umkreis {RADIUS} m), die Welle erreicht den Spieler bei Tick {t_hit}")
    for var in VARS:
        stats = {}
        shots = [66, 82, 90, t_hit, t_hit + 6, t_hit + 18]
        frames = {t: R1.render(si, var, t, stats) for t in shots}
        R1.sheet(var, frames, os.path.join(HERE, f"innensicht_{var}.png"), shots,
                 f"SPIELER 3,7 M VOM WAECHTER IM UMKREIS, DIE WELLE ERREICHT IHN BEI TICK {t_hit}",
                 cols=2, rect=((0, 854), (60, 480)))
    open(os.path.join(HERE, "messwerte_r3.txt"), "w", encoding="utf-8").write("\n".join(out) + "\n")
    print("\n".join(out))


if __name__ == "__main__":
    main()
