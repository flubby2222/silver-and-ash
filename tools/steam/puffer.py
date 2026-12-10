"""Grundbausteine der Key-Art-Szene (Issue #937): Rauschen und Dreiecks-Puffer.

Aus design/proben/steam/key-art-9/szene.py herausgeloest, unveraendert; kreuze.py und die Szene bauen darauf auf.
Nur numpy, kein bpy: auch ausserhalb von Blender nutzbar.
"""
import math

import numpy as np


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


# --- Rauschen -------------------------------------------------------------------------------------------------

def _hash(ix, iy, seed):
    h = ((ix.astype(np.int64) * 73856093) ^ (iy.astype(np.int64) * 19349663) ^ (seed * 83492791)) & 0x7FFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0x7FFFFFFF
    h = h ^ (h >> 16)
    return (h & 0xFFFF) / 65535.0


def vnoise(x, y, seed):
    x = np.asarray(x, np.float64)
    y = np.asarray(y, np.float64)
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = smooth(x - ix), smooth(y - iy)
    a = _hash(ix, iy, seed)
    b = _hash(ix + 1, iy, seed)
    c = _hash(ix, iy + 1, seed)
    d = _hash(ix + 1, iy + 1, seed)
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(x, y, seed, octaves=5, gain=0.5):
    s, amp, norm, f = 0.0, 1.0, 0.0, 1.0
    for o in range(octaves):
        s = s + amp * vnoise(x * f, y * f, seed + 17 * o)
        norm += amp
        amp *= gain
        f *= 2.03
    return s / norm


# --- Dreiecks-Puffer ------------------------------------------------------------------------------------------

class Buf:
    """Sammelt Dreiecke mit Farbe (sRGB 0..255) und Leuchten (linear). Jedes Dreieck hat eigene Ecken (flach)."""

    def __init__(self):
        self.T, self.C, self.E = [], [], []

    def add(self, tris, col, em=None):
        tris = np.asarray(tris, np.float64).reshape(-1, 3, 3)
        n = len(tris)
        col = np.broadcast_to(np.asarray(col, np.float64), (n, 3))
        self.T.append(tris)
        self.C.append(col.copy())
        self.E.append(np.zeros((n, 3)) if em is None else np.broadcast_to(np.asarray(em, np.float64), (n, 3)).copy())

    def quad(self, p0, p1, p2, p3, col, em=None):
        self.add([[p0, p1, p2], [p0, p2, p3]], col, em)

    def box(self, c, size, yaw=0.0, col=(80, 80, 90), em=None, base=True, taper=1.0):
        """Quader; c = Mitte des Bodens (base) bzw. der Box. taper < 1 verjuengt oben."""
        sx, sy, sz = size
        z0 = 0.0 if base else -sz / 2
        top = taper
        pts = np.array([[-1, -1, 0], [1, -1, 0], [1, 1, 0], [-1, 1, 0], [-top, -top, 1], [top, -top, 1], [top, top, 1],
                        [-top, top, 1]], float)
        pts = pts * np.array([sx / 2, sy / 2, sz]) + np.array([0, 0, z0])
        cy_, sy_ = math.cos(yaw), math.sin(yaw)
        R = np.array([[cy_, -sy_, 0], [sy_, cy_, 0], [0, 0, 1]])
        pts = pts @ R.T + np.asarray(c, float)
        faces = [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7),
                 (2, 7, 6), (3, 0, 4), (3, 4, 7)]
        self.add([[pts[i] for i in f] for f in faces], col, em)

    def tube(self, path, rx, ry=None, n=8, col=(80, 80, 90), caps=(True, True), ref=(0, 0, 1), em=None, shade=None):
        """Rohr entlang einer Folge von Punkten mit Halbmessern (rx, ry je Punkt oder fest)."""
        path = np.asarray(path, float)
        k = len(path)
        rx = np.broadcast_to(np.asarray(rx, float), (k,))
        ry = rx if ry is None else np.broadcast_to(np.asarray(ry, float), (k,))
        rings = []
        for i in range(k):
            t = path[min(i + 1, k - 1)] - path[max(i - 1, 0)]
            t = t / (np.linalg.norm(t) + 1e-12)
            r = np.asarray(ref, float)
            if abs(t @ r) > 0.95:
                r = np.array([1.0, 0, 0])
            u = np.cross(t, r)
            u /= np.linalg.norm(u)
            w = np.cross(t, u)
            a = np.linspace(0, 2 * np.pi, n, endpoint=False)
            rings.append(path[i] + np.outer(np.cos(a), u) * rx[i] + np.outer(np.sin(a), w) * ry[i])
        tris = []
        for i in range(k - 1):
            for j in range(n):
                j2 = (j + 1) % n
                tris.append([rings[i][j], rings[i][j2], rings[i + 1][j2]])
                tris.append([rings[i][j], rings[i + 1][j2], rings[i + 1][j]])
        if caps[0]:
            for j in range(n):
                tris.append([path[0], rings[0][(j + 1) % n], rings[0][j]])
        if caps[1]:
            for j in range(n):
                tris.append([path[-1], rings[-1][j], rings[-1][(j + 1) % n]])
        self.add(tris, col, em)

    def sphere(self, c, rx, ry=None, rz=None, col=(80, 80, 90), n=8, m=5):
        ry = rx if ry is None else ry
        rz = rx if rz is None else rz
        path = [(c[0], c[1], c[2] + rz * math.cos(math.pi * i / m)) for i in range(m + 1)]
        rr = [math.sin(math.pi * i / m) for i in range(m + 1)]
        self.tube(path, np.array(rr) * rx, np.array(rr) * ry, n=n, col=col, caps=(False, False))

    def cone(self, c, r, h, n=8, col=(40, 40, 50), yaw=0.0, r_top=0.0):
        self.tube([(c[0], c[1], c[2]), (c[0], c[1], c[2] + h)], [r, r_top], n=n, col=col, caps=(True, r_top > 0))

    def gable(self, c, length, width, height, yaw=0.0, col=(40, 36, 46)):
        """Satteldach mit First laengs x; c = Mitte der Traufe."""
        hl, hw = length / 2, width / 2
        p = np.array([[-hl, -hw, 0], [hl, -hw, 0], [hl, hw, 0], [-hl, hw, 0], [-hl, 0, height], [hl, 0, height]], float)
        cy_, sy_ = math.cos(yaw), math.sin(yaw)
        R = np.array([[cy_, -sy_, 0], [sy_, cy_, 0], [0, 0, 1]])
        p = p @ R.T + np.asarray(c, float)
        faces = [(0, 1, 5), (0, 5, 4), (2, 3, 4), (2, 4, 5), (0, 4, 3), (1, 2, 5)]
        self.add([[p[i] for i in f] for f in faces], col)

    def transform(self, yaw=0.0, offset=(0, 0, 0), scale=1.0):
        cy_, sy_ = math.cos(yaw), math.sin(yaw)
        R = np.array([[cy_, -sy_, 0], [sy_, cy_, 0], [0, 0, 1]])
        self.T = [(t * scale) @ R.T + np.asarray(offset, float) for t in self.T]

    def arrays(self):
        return np.concatenate(self.T), np.concatenate(self.C), np.concatenate(self.E)
