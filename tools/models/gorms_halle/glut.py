"""Farbe der Glut je Texel (#1524, Runde 2): dunkle Kohlen, rot-orange gluehende Ritzen und Kanten, seltener heller Kern.

Reines NumPy, ohne Blender. Die Glut haengt nur an der Form: Wo eine Kohle eine andere (oder die Schale) beruehrt, liegt
eine Ritze; dort ist es heiss. Flecken kommen aus Wertrauschen im Raum, nie aus Zellgrenzen (die gaben in Runde 1 Streifen).
"""
import math

import numpy as np

FRAMES = 16                    # 2 s Schleife, 8 Bilder je Sekunde
CRUST = ((20, 19, 22), (34, 32, 35), (50, 47, 49), (69, 64, 63))    # Rusteisen: Kruste, halb, hell, Asche
GLOW = ((48, 18, 14), (80, 24, 14), (124, 32, 12), (172, 50, 12), (214, 80, 16), (242, 124, 30), (255, 190, 92))
RAMP = CRUST + GLOW            # Reihe "Glut": Stufe 0..10; neu ist nur GLOW
LIMITS = (0.24, 0.34, 0.45, 0.57, 0.69, 0.82, 1.14)            # ab dieser Hitze gilt GLOW[k]; 1.14: der helle Kern bleibt selten


def _hash(i, j, k, seed):
    h = (i * 374761393 + j * 668265263 + k * 2147483647 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def noise(points, frequency, seed):
    """Wertrauschen im Raum, -1..1; frequency in 1/m."""
    q = np.asarray(points, float) * frequency
    i = np.floor(q).astype(np.int64)
    t = q - i
    t = t * t * (3 - 2 * t)
    out = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = ((t[:, 0] if dx else 1 - t[:, 0]) * (t[:, 1] if dy else 1 - t[:, 1])
                     * (t[:, 2] if dz else 1 - t[:, 2]))
                out = out + w * _hash(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)
    return out * 2 - 1


def neighbours(points, ids, samples, sample_ids, reach=0.032):
    """Je Punkt: Abstand zum naechsten fremden Koerper und Zahl der fremden Koerper innerhalb von reach."""
    nearest = np.full(len(points), 9.0)
    count = np.zeros(len(points), int)
    for body in np.unique(sample_ids):
        cloud = samples[sample_ids == body]
        own = ids == body
        if body == -1:                                          # das Bett ist fuer die Brocken keine zweite Ritze
            count_it = 0
        else:
            count_it = 1
        d = np.full(len(points), 9.0)
        for at in range(0, len(points), 1024):
            part = points[at:at + 1024]
            d[at:at + 1024] = np.sqrt(((part[:, None, :] - cloud[None, :, :]) ** 2).sum(2).min(1))
        d[own] = 9.0
        nearest = np.minimum(nearest, d)
        count += ((d < reach) & (count_it == 1)).astype(int)
    return nearest, count


def steps(points, normals, ids, centre_y, nearest, count, frame):
    """Stufe der Reihe RAMP je Texel fuer Bild `frame`. ids: -1 = Glutbett, 0.. = Brocken. centre_y: Mitte je Texel."""
    p = np.asarray(points, float)
    bed = ids < 0
    radius = np.hypot(p[:, 0], p[:, 2])
    big = noise(p, 17.0, 3)                                     # Flecken von etwa 6 cm
    fine = noise(p, 34.0, 11)                                   # Flecken von etwa 3 cm
    ritz = np.clip(1 - (nearest - 0.004) / 0.026, 0, 1)         # 1 in der Fuge, 0 ab 3 cm
    ritz = ritz * np.clip(0.80 + 0.55 * fine + 0.25 * big, 0.25, 1.25)

    # Glutbett: die gluehende Lage unter den Kohlen, mit toten Krusteninseln
    heat_bed = 0.36 + 0.28 * big + 0.16 * fine + 0.10 * np.clip(1 - radius / 0.36, 0, 1) + 0.34 * ritz
    heat_bed = np.where((noise(p, 26.0, 23) > 0.24) & (ritz < 0.55), 0.12, heat_bed)
    # Brocken: schwarz; heiss nur in der Fuge und an der unteren Kante, dazu wenige kleine Glutnester
    low = np.clip((centre_y - p[:, 1]) / 0.035 + 0.15, 0, 1)
    under = np.clip(-normals[:, 1], 0, 1)
    nest = np.clip((noise(p, 30.0, 41) - 0.38) * 3.0, 0, 1) * (0.45 + 0.55 * low)
    heat_coal = 0.05 + 0.88 * ritz * (0.55 + 0.45 * low) + 0.30 * low * np.clip(0.5 + fine, 0, 1) + 0.22 * under + 0.62 * nest
    heat = np.where(bed, heat_bed, heat_coal)
    # heller Kern: tiefe Fugen zwischen mindestens zwei Brocken
    heat = heat + np.where((count >= 2) & (nearest < 0.012) & (fine > 0.05), 0.24, 0.0)

    # ruhiges Atmen: jede Gegend hat ihre Phase, eine Welle je 2 s, dazu eine halb so starke mit zweien
    w = 2 * math.pi * frame / FRAMES
    phase = noise(p, 9.0, 57) * 2.6 * math.pi
    heat = heat + (0.085 * np.sin(w + phase) + 0.040 * np.sin(2 * w + 1.7 * phase)) * np.clip(heat * 2.0, 0, 1)

    # Kruste mit eingebackenem Oberlicht, sonst sind die Brocken ohne Licht flache schwarze Kisten (Art Bible, Regel 33)
    lit = normals @ (np.array((0.25, 1.0, 0.35)) / math.sqrt(1.185))
    edge = (~bed) & (p[:, 1] - centre_y > 0.022)                # oberer Rand der Brocken
    out = np.where(lit > 0.30, 1, 0)
    out = np.where((~bed) & (lit > 0.72), 2, out)
    out = np.where(edge & (lit > 0.55) & (noise(p, 40.0, 61) > 0.18), 3, out)                    # Asche
    for k, limit in enumerate(LIMITS):
        out = np.where(heat >= limit, len(CRUST) + k, out)
    return out.astype(int)
