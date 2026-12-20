"""Runde 4: Zeitverlauf der Kisten-Öffnung (Probestück #1309), ohne Blender.

Baut auf r3_kiste_zeit.py (und damit r2) auf. Neu gegenüber Runde 3:
  1. Die Phase vor dem Common-Schlag ist 30 Ticks (0,5 s) länger: erster Schlag bei Tick 74 statt 44, alle
     späteren Zeiten verschieben sich um 30. Die Blitzfolge füllt die längere Zeit mit mehr Gegenständen.
  2. Strahlen schon bei Common (2), dann 4 / 6 / 8 / 10; links und rechts gleich viele, spiegelbildlich.
  3. Fußpunkt jedes Strahls liegt auf der Inhaltsfläche im Kasten (Oberkante GLOW_TOP), die Strahlen steigen
     aus der Öffnung auf; sie liegen hinter dem Fund.
  4. Der Fund bekommt den Schimmer des Spiels (LootShimmer: Aufleuchten in 8 Stufen, 9 Funken-Würfel auf Ringen
     um den Fund) statt des Scheins.
"""
import math

import r2_kiste_zeit as R2
R2.T0 = 74                      # erster Schlag: 30 Ticks (0,5 s) später als in Runde 2 und 3
import r3_kiste_zeit as R3
from r3_kiste_zeit import *     # noqa: F401,F403

RAYS = {1: 2, 2: 4, 3: 6, 4: 8, 5: 10}
RAY_LEN = {1: 0.62, 2: 1.0, 3: 1.0, 4: 1.0, 5: 1.0}       # Common schwächer, damit die Steigerung bleibt
RAY_WID = {1: 0.8, 2: 1.0, 3: 1.0, 4: 1.0, 5: 1.0}
RAY_WIDTH_BOOST = 1.1           # Punktmuster deckt nur etwa die Hälfte: etwas breiter
FOOT_X0, FOOT_DX = 0.04, 0.03   # Fußpunkte auf der Fläche, links und rechts spiegelbildlich
FOOT_Y = R3.GLOW_TOP + 0.012
ANG0, ANG1 = 14.0, 34.0

# Schimmer des Fundes (Zahlen aus LootShimmer.cs, Spiel)
FLASH_PERIOD = 1.73
FLASH_STEPS = 8
FLASH_LOW, FLASH_HIGH = 0.20, 0.70
SPARK_N, SPARK_LIFE, SPARK_EDGE, SPARK_EDGE_HI = 9, 0.75, 0.03, 0.02
SPARK_RADIUS, SPARK_RSTEP, SPARK_ANGLE, SPARK_TWIST, SPARK_RISE = 0.20, 0.02, 137.5, 90.0, 0.75


def ray_k(stufe, t):
    k = 0
    for j in range(1, stufe + 1):
        if t >= ts(j):
            k = j
    return k


def rays(stufe, t):
    """Strahlen: Liste (Fuß (x,y,z), Richtung, Länge, Breite, RGB) in Spielachsen; links und rechts je n/2, spiegelbildlich."""
    k = ray_k(stufe, t)
    if k == 0:
        return []
    n = RAYS[k]
    build = sm((t - ts(k)) / R3.RAY_FADE_IN)
    fade = 1.0 if k >= stufe else 1.0 - sm((t - (ts(k + 1) - PREP)) / 6.0)
    if build * fade <= 0.01:
        return []
    col = tuple(x / 255 for x in TIER_RGB[k - 1])
    per_side = n // 2
    out = []
    for i in range(n):
        side = -1 if i % 2 == 0 else 1
        rank = i // 2
        a0 = ANG0 + ((ANG1 - ANG0) * rank / (per_side - 1) if per_side > 1 else 0.0)
        sway = math.radians(3) * math.sin(2 * math.pi * (t / 60.0) / 2.4 + rank * 1.7) if k >= 4 else 0.0
        ang = side * (math.radians(a0) + 0.7 * sway)               # gespiegelt: beide Seiten schwingen gleichzeitig nach außen
        d = (math.sin(ang), math.cos(ang), -0.08 - 0.04 * (rank % 3))
        ln = math.sqrt(sum(c * c for c in d))
        d = tuple(c / ln for c in d)
        L = (0.95 + 0.12 * (rank % 3) + 0.07 * n) * 0.85 * build * RAY_LEN[k]
        w = (0.07 + 0.008 * n) * fade * RAY_WID[k] * RAY_WIDTH_BOOST
        base = (side * (FOOT_X0 + FOOT_DX * rank), FOOT_Y, -0.09 - 0.02 * (rank % 3))
        out.append((base, d, L, w, col))
    return out


def ray_feet(stufe):
    """Fußpunkte der größten Strahlengruppe der Stufe (Enthüllungsschlag), unabhängig von der Zeit."""
    t = total(stufe) + 40
    return [r[0] for r in rays(stufe, t)]


def flash_level(t):
    """Aufleuchten des Fundes 0..1 in 8 Stufen (LootShimmer A)."""
    ph = (t / 60.0 / FLASH_PERIOD) % 1.0
    k = round((1 - math.cos(2 * math.pi * ph)) / 2 * (FLASH_STEPS - 1)) / (FLASH_STEPS - 1)
    return FLASH_LOW + (FLASH_HIGH - FLASH_LOW) * k


def shimmer(stufe, t, y_mitte, skala):
    """Funken-Würfel um den Fund (LootShimmer C): (x, y, z, Kante, RGB); steigen auf Ringen und drehen sich."""
    r0 = ts(stufe) + C_DUR
    if t < r0 + 8:
        return []
    col = tuple(x / 255 for x in TIER_RGB[stufe - 1])
    ph0 = (t - r0) / 60.0 / FLASH_PERIOD
    out = []
    for j in range(SPARK_N):
        ph = (ph0 + j / SPARK_N) % 1.0
        if ph > SPARK_LIFE:
            continue
        f = ph / SPARK_LIFE
        ring = j % 5
        ang = math.radians(SPARK_ANGLE * j + SPARK_TWIST * ph)
        rad = (SPARK_RADIUS + SPARK_RSTEP * ring) * skala * 1.15
        y = y_mitte - 0.22 * skala + SPARK_RISE * 1.1 * ph
        edge = (SPARK_EDGE if f < 0.5 else SPARK_EDGE_HI) * 1.2
        lum = 0.6 + 0.4 * (0.5 + 0.5 * math.sin(2 * math.pi * (ph0 * 2 + j * 0.37)))
        out.append((rad * math.cos(ang), y, rad * math.sin(ang), edge, tuple(c * lum for c in col)))
    return out
