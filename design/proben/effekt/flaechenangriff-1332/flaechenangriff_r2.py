"""Effekt-Probestueck Runde 2: Flaechenangriff des Gruftwaechters (Issue #1332), mit Partikeln.

Urteil zu Runde 1: "Eine mischung aus A und C, aber ohne streifen auf dem boden. Mit partikeln".
Ausgelegt (von der Leitung): Die acht Speichen aus C entfallen; vom Kreis aus A bleibt die lesbare Grenze, von C die
aufsteigenden Lichtlanzen und das Heilkreuz ueber dem Verbuendeten. Neu sind Partikel. Die drei Varianten unterscheiden
sich darin, wo sie sitzen:
    D  Partikel auf der Kreislinie : Ankuendigung nur aus aufsteigenden Funken am Rand (keine Linie), Ring = Lanzen
    E  Partikel an der Ringfront   : duenne gestrichelte Linie als Ankuendigung, Funken loesen sich von den Lanzen
    F  Partikel im Umkreis         : Ankuendigung nur aus Bodenpunkten (keine Linie), nach dem Ring fallen Funken im
                                     ganzen Kreis, Heilfunken ziehen zum Verbuendeten
Gleiche Zeiten wie Runde 1 (Umkreis 4 m, Ankuendigung 72 Ticks, Ring 24 Ticks). Szene, Waechter, Verbuendete, Heilkreuz
und Staubstoss kommen unveraendert aus flaechenangriff.py (Runde 1).

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy, ca. 5 Minuten):
    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" -I design/proben/effekt/flaechenangriff-1332/flaechenangriff_r2.py
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import flaechenangriff as R1  # noqa: E402  (Runde 1, setzt auch die Kamera)

F, G = R1.F, R1.G
GOLD, STONE, HEAL = R1.GOLD, R1.STONE, R1.HEAL
ANN, WAVE, GLOW, TICKS, RADIUS = R1.ANN, R1.WAVE, R1.GLOW, R1.TICKS, R1.RADIUS
PXU, H, W = R1.PXU, R1.H, R1.W
VARS = "DEF"
CAP_PX = 7                    # groesster Partikel in Bildpunkten (Kappe nach Abstand, sonst waere der vorderste riesig)
LOG = []                      # (Kante in m, Kante in Bildpunkten, Tiefe in m) je gezeichnetem Teilchen


def psq(cv, pos, size, colour, min_px=3):
    row, col, z, dist = F.project(pos)
    if z <= 0.05:
        return
    size = min(size, CAP_PX * z / PXU)
    LOG.append((size, max(min_px, int(round(size / z * PXU))), z))
    cv.square(pos, size, colour, min_px)


def on_circle(setup, a, y, R=RADIUS):
    return setup.warden + np.array([math.cos(a) * R, y, math.sin(a) * R])


def lances(cv, setup, t, n=20):
    """Lichtlanzen aus C, schlanker und nach Abstand gekappt; vor dem Waechter (Kegel zur Kamera) ausgespart,
    solange der Ring noch klein ist, damit Beine und Koerper lesbar bleiben (Mangel von B und C in Runde 1)."""
    if not (ANN <= t < ANN + WAVE + 10):
        return 0
    R = R1.wave_radius(t)
    if R < 0.7:
        return 0
    grow = min(1.0, (R - 0.7) / 1.0) if t < ANN + WAVE else max(0.0, 1 - (t - ANN - WAVE) / 10.0)
    cam = math.atan2(F.EYE[2] - setup.warden[2], F.EYE[0] - setup.warden[0])
    drawn = 0
    for k in range(n):
        a = 2 * math.pi * k / n + 0.2
        if R < 2.6 and abs((a - cam + math.pi) % (2 * math.pi) - math.pi) < 0.55:
            continue
        base = setup.warden + np.array([math.cos(a) * R, 0.0, math.sin(a) * R])
        z = F.project(base)[2]
        if z <= 0.3:
            continue
        h = min(1.0 * grow, 150 * z / PXU)
        w = min(0.035, 4 * z / PXU)
        R1.pillar(cv, base, h, w, GOLD[6] if k % 2 == 0 else GOLD[5])
        drawn += 1
    return drawn


def ann_colour(t):
    if t < 48:
        return GOLD[3]
    if t < 60:
        return GOLD[5]
    if t < ANN:
        return GOLD[7] if (t // 4) % 2 == 0 else GOLD[5]
    return GOLD[6]


# --- D: Partikel auf der Kreislinie --------------------------------------------------------------------------------

def draw_D(cv, setup, t):
    n_parts, N, LIFE = 0, 64, 36
    if t < ANN + 12:
        sweep = min(t / 48.0, 1.0) * 2 * math.pi
        for k in range(N):
            ang = 2 * math.pi * k / N
            if ang > sweep:
                continue
            a = ang - math.pi / 2
            age = (t + (k * 7) % LIFE) % LIFE
            if t >= ANN:                                   # Ausloesung: die Funken schiessen hoch und verloeschen
                up = (t - ANN) / 12.0
                y = 0.05 + 0.9 * age / LIFE + 1.6 * up
                col, size = GOLD[7] if up < 0.5 else GOLD[4], 0.07 * (1 - up * 0.6)
            else:
                y = 0.05 + 0.9 * age / LIFE
                col = ann_colour(t) if age < LIFE - 8 else GOLD[3]
                size = 0.1 if age < LIFE - 8 else 0.06
            psq(cv, on_circle(setup, a, y), size, col)
            n_parts += 1
    n_l = lances(cv, setup, t)
    return {"ann": 0, "wave": n_l, "parts": n_parts}


# --- E: Partikel an der Ringfront ----------------------------------------------------------------------------------

E_ROUNDS = list(range(ANN, ANN + WAVE, 4))
E_EMIT = 8


def draw_E(cv, setup, t):
    stats = {}
    if t < ANN + 12:
        N = 32
        r, th = setup.r, setup.th
        dash = (np.floor((th + math.pi) / (2 * math.pi) * N * 2) % 2 == 0)
        prog = min(t / 48.0, 1.0) * 2 * math.pi
        sweep = ((th + math.pi * 0.5) % (2 * math.pi)) <= prog
        width = 0.06 if t < ANN else 0.06 * (1 - (t - ANN) / 12)
        rim = (np.abs(r - RADIUS) < width) & dash & sweep
        R1.floor_paint(cv, setup, rim, ann_colour(t) if t < ANN else GOLD[4])
        stats["ann"] = int((rim & setup.floor_free).sum())
    n_parts = 0
    rng = np.random.default_rng(13321)
    for ri, te in enumerate(E_ROUNDS):
        for j in range(E_EMIT):
            jit = rng.uniform(-0.12, 0.12, 3)              # immer ziehen, damit die Folge fest bleibt
            age = t - te
            if not (0 <= age < 24):
                continue
            a = 2 * math.pi * j / E_EMIT + (ri % 2) * math.pi / E_EMIT + jit[0] * 0.5
            Rb = R1.wave_radius(te)
            s = age / 60.0
            R = Rb + 0.6 * s + jit[1] * 0.4                # kaum nach aussen, die Front laeuft davon
            y = 0.1 + 1.8 * s - 2.2 * s * s + jit[2] * 0.3
            col = GOLD[7] if age < 6 else (GOLD[5] if age < 14 else GOLD[3])
            psq(cv, setup.warden + np.array([math.cos(a) * R, max(y, 0.03), math.sin(a) * R]), 0.06 if age < 14 else 0.05, col)
            n_parts += 1
    if ANN <= t < ANN + WAVE:                              # duenne Frontlinie am Boden, keine Flaeche
        R = R1.wave_radius(t)
        edge = (np.abs(setup.r - R) < 0.06) & R1.CHK
        R1.floor_paint(cv, setup, edge, GOLD[6])
    stats["wave"] = lances(cv, setup, t)
    stats["parts"] = n_parts
    return stats


# --- F: Partikel im Umkreis ----------------------------------------------------------------------------------------

def _ash():
    rng = np.random.default_rng(13322)
    out = []
    while len(out) < 56:
        r, a = rng.uniform(0.9, RADIUS - 0.1), rng.uniform(0, 2 * math.pi)
        if r < 3.5 and abs(((a - math.pi / 2 + math.pi) % (2 * math.pi)) - math.pi) < 0.5:
            continue                                       # Kegel zur Kamera frei halten (Beine des Waechters)
        out.append((r, a, ANN + r / RADIUS * WAVE + rng.uniform(0, 8), rng.uniform(1.4, 2.0), rng.uniform(-1, 1)))
    return out


ASH = _ash()
F_FALL = 40


def draw_F(cv, setup, t):
    n_parts, n_dots = 0, 32
    if t < ANN + 12:
        sweep = min(t / 48.0, 1.0) * 2 * math.pi
        for k in range(n_dots):
            ang = 2 * math.pi * k / n_dots
            if ang > sweep:
                continue
            if t < ANN and ((t + k * 3) // 6) % 2 == 1 and t < 60:
                continue                                   # Punkte flackern reihum, bis die Ankuendigung voll steht
            lift = 0.0 if t < ANN else 0.9 * (t - ANN) / 12.0
            col = ann_colour(t) if t < ANN else GOLD[7]
            psq(cv, on_circle(setup, ang - math.pi / 2, 0.04 + lift), 0.11 if t < ANN else 0.07, col)
            n_parts += 1
    for r, a, te, y0, sway in ASH:
        age = t - te
        if not (0 <= age < F_FALL + 6):
            continue
        u = min(age / F_FALL, 1.0)
        y = 0.03 + y0 * (1 - u)
        col = GOLD[6] if u < 0.3 else (GOLD[4] if u < 0.7 else GOLD[2])
        pos = setup.warden + np.array([math.cos(a) * r + 0.12 * sway * math.sin(age / 7.0), y, math.sin(a) * r])
        psq(cv, pos, 0.07, col)
        n_parts += 1
    age = t - R1.heal_start(R1.R_ALLY)                     # Heilfunken ziehen vom Boden zum Verbuendeten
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
            n_parts += 1
    return {"ann": 0, "wave": lances(cv, setup, t), "parts": n_parts}


# --- Verdrahtung in das Runde-1-Modul --------------------------------------------------------------------------------

R1.DRAW.update({"D": draw_D, "E": draw_E, "F": draw_F})
R1.LABELS.update({
    "D": "D  PARTIKEL AUF DER KREISLINIE: FUNKEN STEIGEN AM RAND, KEINE LINIE, LANZEN, KREUZ",
    "E": "E  PARTIKEL AN DER RINGFRONT: GESTRICHELTE LINIE, FUNKEN LOESEN SICH VON DEN LANZEN, KREUZ",
    "F": "F  PARTIKEL IM UMKREIS: BODENPUNKTE, FUNKENREGEN NACH DEM RING, HEILFUNKEN, KREUZ",
})
_old_lamp = R1.lamp_intensity


def _lamp(var, t):
    if var in VARS:
        if t < ANN:
            return 0.15 + 0.3 * t / ANN
        u = (t - ANN) / WAVE
        return max(0.1, 0.8 * (1 - min(u, 2.0) / 2.0)) if t < ANN + 2 * WAVE else 0.0
    return _old_lamp(var, t)


R1.lamp_intensity = _lamp


class SetupAt(R1.Setup):
    """Wie Setup, aber der Waechter steht seitlich versetzt; der Spieler (Kamera) steht dann innerhalb des Umkreises."""

    def __init__(self, scene, wx, wz):
        self.scene = scene
        self.warden = np.array([wx, 0.0, wz])
        self.wz = wz
        d, dep = scene["d"], scene["depth"]
        p = F.EYE + d * np.where(np.isfinite(dep), dep, 0)[..., None]
        self.floor = np.isfinite(dep) & (np.abs(p[..., 1]) < 0.02)
        self.fx, self.fz = p[..., 0], p[..., 2]
        self.r = np.hypot(self.fx - wx, self.fz - wz)
        self.th = np.arctan2(self.fz - wz, self.fx - wx)
        sc = dict(scene)
        sc["p"] = p
        sc["n"] = np.where(self.floor[..., None], np.array([0, 1.0, 0]), np.array([0, 0, 0.0]))
        self.lscene = sc
        self.depth = dep.copy()
        self.lantern_mask = None
        self._warden()
        a1 = self.warden + np.array([2.4, 0, -1.4])
        a2 = self.warden + np.array([-1.0, 0, -5.0])
        self.allies = [self._ally(a1), self._ally(a2)]
        self.floor_free = self.floor & (self.depth >= dep - 1e-6)
        self.ally_pos = [a1, a2]


def particle_lines(var, stats, ticks):
    o = []
    cnt = [stats[t].get("parts", 0) for t in ticks]
    o.append(f"{var}: Partikel gleichzeitig: hoechstens {max(cnt)} (Tick {ticks[cnt.index(max(cnt))]}); Tick 40: {stats[40]['parts']}, Tick 80: {stats[80]['parts']}, "
             f"Tick 100: {stats[100]['parts']}; Teilchen-Zeichnungen insgesamt {sum(cnt)}")
    big = max(s for _, s, _ in LOG)
    near = [s for _, s, z in LOG if 4.0 <= z <= 6.0]
    o.append(f"{var}: groesster Partikel {big} px (Kappe {CAP_PX}); in 4 bis 6 m Tiefe (Hoehe des Waechters) hoechstens {max(near)} px, kleinster {min(s for _, s, _ in LOG)} px")
    return o


def main():
    scene = G.build_scene()
    out = []
    setup = R1.Setup(scene, 5.0)
    for var in VARS:
        LOG.clear()
        stats = {}
        frames = {t: R1.render(setup, var, t, stats) for t in range(TICKS)}
        R1.sheet(var, frames, os.path.join(HERE, f"blatt_{var}.png"), R1.SHOTS,
                 "SPIELERSICHT 5 M VOM WAECHTER, UMKREIS 4 M, ANKUENDIGUNG 1,2 S. VERBUENDETER IM RING (RECHTS), EINER DRAUSSEN (LINKS)",
                 zoom=[R1.heal_start(R1.R_ALLY) + k for k in (0, 6, 16, 30)], setup=setup)
        gf = [R1.crop(frames[t]) for t in range(0, TICKS, 3)]
        F.save_gif(gf + [gf[-1]], os.path.join(HERE, f"clip_{var}.gif"), 5)
        out += R1.measure(setup, var, frames, stats)
        out += particle_lines(var, stats, list(range(TICKS)))
        print(var, "fertig", flush=True)
    # Ansicht, in der der Ring den Spieler erreicht: Waechter 3,7 m vom Spieler, Ring trifft ihn bei Tick 94
    wx, wz = -2.2, -3.0
    si = SetupAt(scene, wx, wz)
    d_pl = math.hypot(wx, wz)
    t_hit = ANN + int(round(d_pl / RADIUS * WAVE))
    out.append(f"Innensicht: Waechter {d_pl:.2f} m vom Spieler (Umkreis {RADIUS} m), der Ring erreicht den Spieler bei Tick {t_hit}")
    for var in VARS:
        stats = {}
        shots = [66, 82, 90, t_hit, t_hit + 6, t_hit + 18]
        frames = {t: R1.render(si, var, t, stats) for t in shots}
        R1.sheet(var, frames, os.path.join(HERE, f"innensicht_{var}.png"), shots,
                 f"SPIELER 3,7 M VOM WAECHTER IM UMKREIS, DER RING ERREICHT IHN BEI TICK {t_hit}",
                 cols=2, rect=((0, 854), (60, 480)))
    open(os.path.join(HERE, "messwerte_r2.txt"), "w", encoding="utf-8").write("\n".join(out) + "\n")
    print("\n".join(out))


if __name__ == "__main__":
    main()
