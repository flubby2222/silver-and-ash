"""Platzhalter-Schriftzug "Silver & Ash" aus Linienzuegen (eigene Strichschrift, keine fremde Schrift).

Nur fuer Skizzen: zeigt Groesse und Platzbedarf des spaeteren Logos. Das fertige Logo entsteht als eigenes Stueck.
Aufruf als Modul innerhalb von Blender-Python: logo_rgba(breite_px) -> (h, w, 4), 0..255.
"""

import numpy as np


def _spline(pts, n=10):
    """Catmull-Rom durch die Punkte (offener Linienzug)."""
    p = [np.array(q, float) for q in pts]
    p = [p[0]] + p + [p[-1]]
    out = []
    for i in range(1, len(p) - 2):
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(0.5 * ((2 * p[i]) + (-p[i - 1] + p[i + 1]) * t
                              + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t * t
                              + (-p[i - 1] + 3 * p[i] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    out.append(p[-2])
    return out


def _line(a, b):
    return [np.array(a, float), np.array(b, float)]


def _oval(cx, cy, rx, ry, a0=0, a1=360, n=24):
    ts = np.radians(np.linspace(a0, a1, n))
    return [np.array((cx + rx * np.cos(t), cy + ry * np.sin(t))) for t in ts]


XH = 0.62      # x-Hoehe, Versalhoehe 1.0

# Zeichen: (Breite, [Linienzuege])
GLYPHS = {
    "S": (0.78, [_spline([(0.72, 0.84), (0.46, 0.99), (0.17, 0.89), (0.12, 0.70), (0.30, 0.54), (0.58, 0.44),
                          (0.78, 0.27), (0.70, 0.08), (0.42, 0.01), (0.12, 0.13)])]),
    "i": (0.22, [_line((0.11, 0.0), (0.11, XH)), _line((0.11, 0.82), (0.11, 0.90))]),
    "l": (0.22, [_line((0.11, 0.0), (0.11, 1.0))]),
    "v": (0.62, [_line((0.04, XH), (0.31, 0.0)), _line((0.31, 0.0), (0.58, XH))]),
    "e": (0.60, [_line((0.06, 0.31), (0.52, 0.31)), _oval(0.30, 0.31, 0.24, 0.31, 20, 345, 26)[::-1]]),
    "r": (0.44, [_line((0.07, 0.0), (0.07, XH)), _spline([(0.07, 0.40), (0.20, 0.58), (0.40, 0.62)])]),
    "&": (0.88, [_spline([(0.80, 0.0), (0.14, 0.63), (0.17, 0.88), (0.38, 0.99), (0.55, 0.88), (0.48, 0.68),
                          (0.10, 0.30), (0.14, 0.07), (0.38, 0.0), (0.64, 0.12), (0.82, 0.46)])]),
    "A": (0.86, [_line((0.04, 0.0), (0.43, 1.0)), _line((0.43, 1.0), (0.82, 0.0)), _line((0.17, 0.32), (0.69, 0.32))]),
    "s": (0.50, [_spline([(0.44, 0.52), (0.26, 0.62), (0.08, 0.53), (0.12, 0.40), (0.28, 0.32), (0.44, 0.22),
                          (0.40, 0.07), (0.24, 0.0), (0.06, 0.10)])]),
    "h": (0.58, [_line((0.07, 0.0), (0.07, 1.0)),
                 _spline([(0.07, 0.38), (0.22, 0.60), (0.42, 0.60), (0.52, 0.42), (0.52, 0.0)])]),
    " ": (0.34, []),
}
TEXT = "Silver & Ash"
TRACK = 0.10
STROKE = 0.17      # Strichstaerke in Versalhoehen


def _layout():
    segs, x = [], 0.0
    for ch in TEXT:
        w, strokes = GLYPHS[ch]
        for s in strokes:
            pts = np.array(s) + np.array((x, 0.0))
            segs.append(pts)
        x += w + TRACK
    return segs, x - TRACK


def logo_rgba(width_px, fill=(214, 218, 230), edge=(10, 8, 14), edge_px=None, slant=0.12):
    """Schriftzug mit heller Fuellung und dunklem Rand, hoher Aufloesung gerechnet und glatt verkleinert."""
    segs, total = _layout()
    pad = STROKE * 1.4
    unit = (width_px) / (total + 2 * pad)            # Punkte je Versalhoehe
    h_px = int(np.ceil((1.0 + 2 * pad + 0.40) * unit))
    w_px = int(width_px)
    ss = 3                                           # Ueberabtastung je Achse
    ys, xs = np.mgrid[0:h_px * ss, 0:w_px * ss]
    # Pixel -> Schriftkoordinaten (y nach oben, Grundlinie bei y=0); leichte Schraege
    gy = (h_px * ss - ys - 0.5) / (unit * ss) - pad - 0.20
    gx = (xs + 0.5) / (unit * ss) - pad
    gx = gx - slant * (gy - 0.5)
    dist = np.full(gx.shape, 9.0)
    for pts in segs:
        for a, b in zip(pts[:-1], pts[1:]):
            ab = b - a
            L2 = float(ab @ ab)
            if L2 < 1e-9:
                continue
            t = np.clip(((gx - a[0]) * ab[0] + (gy - a[1]) * ab[1]) / L2, 0, 1)
            d = np.hypot(gx - (a[0] + t * ab[0]), gy - (a[1] + t * ab[1]))
            dist = np.minimum(dist, d)
    ep = (edge_px if edge_px is not None else 0.045)
    inner = dist < STROKE / 2
    outer = dist < STROKE / 2 + ep
    shade = np.clip(0.80 + 0.35 * (gy / 1.0), 0.7, 1.15)[..., None]      # oben heller, wie Metall
    rgba = np.zeros((h_px * ss, w_px * ss, 4), np.float32)
    rgba[..., :3] = np.where(inner[..., None], np.array(fill) * shade, np.array(edge))
    rgba[..., 3] = np.where(outer, 255.0, 0.0)
    # Kasten herunterrechnen (Alpha gewichtet)
    a = rgba[..., 3:4] / 255.0
    pm = np.concatenate([rgba[..., :3] * a, a], axis=2)
    pm = pm.reshape(h_px, ss, w_px, ss, 4).mean(axis=(1, 3))
    out = np.zeros((h_px, w_px, 4), np.float32)
    al = pm[..., 3:4]
    out[..., :3] = np.where(al > 1e-4, pm[..., :3] / np.maximum(al, 1e-4), 0)
    out[..., 3] = al[..., 0] * 255.0
    return out
