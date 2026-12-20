"""Runde 5: wie Runde 4 (Zeiten, Strahlen, Schimmer unverändert), dazu Partikel im Kisteninneren.

Die Partikel treiben über der atmenden Inhaltsfläche, innerhalb der Wände, sehr ruhig und klein (anders als die
Schlagfunken, die groß aus der Öffnung fliegen). Farbe wie die Strahlen: Stufenfarbe am Rand, jedes dritte Partikel
heller Kern (0,45 * Farbe + 0,55). Vor dem ersten Schlag neutral-hell wie die Inhaltsfläche (PALE).
"""
import math

import r4_kiste_zeit as R4
from r4_kiste_zeit import *     # noqa: F401,F403

IN_N = {1: 8, 2: 12, 3: 16, 4: 22, 5: 30}                       # Partikel je Stufe
IN_EDGE = {1: 0.012, 2: 0.013, 3: 0.014, 4: 0.016, 5: 0.018}      # Kantenlänge in m
IN_SPEED = {1: 1.0, 2: 1.3, 3: 1.6, 4: 2.0, 5: 2.5}               # Tempo-Faktor (Periode 170 Ticks / Faktor)
IN_PERIOD = 170.0
IN_Y0, IN_RISE = 0.31, 0.17        # von knapp über der Fläche (0,286) bis 0,48 (Rand 0,43)
IN_X, IN_Z = 0.34, 0.20            # Streubereich (Hohlraum x ±0,42, z ±0,27)


def _h(j, s):
    v = math.sin((j + 1) * 12.9898 + s * 78.233) * 43758.5453
    return v - math.floor(v)


def inner_color(t, stufe):
    k = ray_k(stufe, t)
    return tuple(x / 255 for x in (PALE if k == 0 else TIER_RGB[k - 1])), k


def inner_particles(stufe, t):
    """Partikel im Kasten: Liste (x, y, z, Kante, RGB) in Spielachsen (Kistenmitte)."""
    if t < HIT:
        return []
    k = ray_k(stufe, t)
    kk = max(k, 1)
    n, edge, sp = IN_N[kk], IN_EDGE[kk], IN_SPEED[kk]
    base, _ = inner_color(t, stufe)
    ein = sm((t - HIT) / 20.0)
    out = []
    for j in range(n):
        ph = (t * sp / IN_PERIOD + _h(j, 1)) % 1.0
        x = (_h(j, 2) - 0.5) * 2 * IN_X + 0.03 * math.sin(2 * math.pi * (ph * 1.5 + _h(j, 3)))
        z = (_h(j, 4) - 0.5) * 2 * IN_Z + 0.02 * math.cos(2 * math.pi * (ph * 1.2 + _h(j, 5)))
        y = IN_Y0 + IN_RISE * ph
        e = edge * math.sin(math.pi * ph) ** 0.6 * ein
        if e < 0.002:
            continue
        col = base if j % 3 else tuple(0.45 * c + 0.55 for c in base)
        out.append((x, y, z, e, col))
    return out
