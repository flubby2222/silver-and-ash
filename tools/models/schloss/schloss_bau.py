"""Schloss fuer die Steam-Key-Art (Issue #939, ADR 0012): Baukasten und zwei Entwuerfe.

Alles entsteht hier per Skript (Blender-Python, NumPy), nichts heruntergeladen. Dieses Modul baut nur Geometrie,
Texturen und Material; Szene und Bilder macht schloss_render.py.

Koordinaten: x nach rechts, y vom Betrachter weg (Schloss steht bei y > 0), z nach oben, Meter. Der Schlosshof liegt auf
z = 0, das Tal auf etwa z = -90.

Entwuerfe:
  a "Dornenkrone": hohe Halle mit Strebebogen und gebogenen Dornen, Nadelturm links, breiter Mondturm rechts,
                   Viadukt nach vorn links.
  b "Treppenburg": Tuerme steigen als Treppe von links nach rechts zu einem Hakenturm, Viadukt nach vorn rechts.
"""

import math
import random

import bpy
import numpy as np
from mathutils import Vector

UP = Vector((0, 0, 1))
PAL_STEIN = [(16, 11, 20), (38, 34, 40), (45, 40, 47), (52, 46, 54), (61, 52, 56), (71, 61, 66), (79, 67, 73),
             (86, 74, 80), (95, 81, 88), (105, 91, 97), (113, 97, 104), (123, 105, 113), (132, 113, 121),
             (140, 120, 129), (151, 127, 137)]
PAL_VIOLETT = [(22, 12, 34), (38, 20, 58), (58, 30, 88), (82, 44, 120)]
PAL_GOLD = [(38, 21, 13), (74, 44, 23), (111, 70, 31), (149, 100, 39), (188, 135, 45), (214, 170, 64), (227, 202, 111)]
PAL_BLUT = [(27, 9, 15), (64, 17, 28), (105, 20, 34), (150, 20, 30), (175, 25, 35), (200, 30, 40), (225, 58, 48)]

# Textur je Material: Meter je Wiederholung
TEX_M = {"stein": 8.0, "dach": 6.0, "fels": 14.0, "rahmen": 4.0}
FELS_WARP = False                      # Runde 4: Felstextur verzerren (keine sichtbare Kachelung)


# --- Mesh-Sammler ----------------------------------------------------------------------------------------------------

class Bau:
    def __init__(self, seed=7):
        self.f = {}          # Material -> Liste (Punkte, UVs)
        self.rng = random.Random(seed)
        self.fels_fn = None

    def face(self, mat, pts, ctr=None, out=None, uv=None, scale=None):
        pts = [Vector(p) for p in pts]
        n = Vector((0, 0, 0))
        for i in range(len(pts)):                      # Newell
            a, c = pts[i], pts[(i + 1) % len(pts)]
            n.x += (a.y - c.y) * (a.z + c.z)
            n.y += (a.z - c.z) * (a.x + c.x)
            n.z += (a.x - c.x) * (a.y + c.y)
        if n.length < 1e-9:
            return
        n.normalize()
        flip = False
        if out is not None:
            flip = n.dot(out) < 0
        elif ctr is not None:
            cen = sum(pts, Vector()) / len(pts)
            c0 = Vector((ctr[0], ctr[1], cen.z if ctr[2] is None else ctr[2]))
            flip = n.dot(cen - c0) < 0
        if flip:
            pts.reverse()
            n = -n
        s = scale or TEX_M.get(mat, 8.0)
        if uv is None:
            if abs(n.z) > 0.6:
                uv = [(p.x / s, p.y / s) for p in pts]
            else:
                t = Vector((-n.y, n.x, 0))
                if t.length < 1e-6:
                    t = Vector((1, 0, 0))
                t.normalize()
                uv = [(p.dot(t) / s, p.z / s) for p in pts]
        self.f.setdefault(mat, []).append((pts, uv))

    def tris(self, mat=None):
        mats = [mat] if mat else list(self.f)
        return sum(len(p) - 2 for m in mats for p, _ in self.f.get(m, []))


def rotz(p, piv, ang):
    c, s = math.cos(ang), math.sin(ang)
    x, y = p[0] - piv[0], p[1] - piv[1]
    return Vector((piv[0] + x * c - y * s, piv[1] + x * s + y * c, p[2]))


# --- Grundkoerper ----------------------------------------------------------------------------------------------------

def box(b, x0, x1, y0, y1, z0, z1, mat="stein", rot=0.0, piv=None, bottom=False, sx=None):
    piv = piv or ((x0 + x1) / 2, (y0 + y1) / 2)
    c = [Vector((x, y, z)) for z in (z0, z1) for (x, y) in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    if rot:
        c = [rotz(p, piv, rot) for p in c]
    ctr = sum(c, Vector()) / 8
    lo, hi = c[:4], c[4:]
    for i in range(4):
        j = (i + 1) % 4
        b.face(mat, [lo[i], lo[j], hi[j], hi[i]], ctr=ctr, scale=sx)
    b.face(mat, hi, ctr=ctr, scale=sx)
    if bottom:
        b.face(mat, lo, ctr=ctr, scale=sx)


def ring(cx, cy, r, z, n, rot=0.0):
    return [Vector((cx + r * math.cos(rot + 2 * math.pi * i / n), cy + r * math.sin(rot + 2 * math.pi * i / n), z))
            for i in range(n)]


def band(b, r0, r1, mat, ctr):
    n = len(r0)
    for i in range(n):
        j = (i + 1) % n
        b.face(mat, [r0[i], r0[j], r1[j], r1[i]], ctr=ctr)


def turm(b, cx, cy, r, z0, z1, n=8, rot=0.0, r1=None, mat="stein"):
    r1 = r if r1 is None else r1
    band(b, ring(cx, cy, r, z0, n, rot), ring(cx, cy, r1, z1, n, rot), mat, (cx, cy, None))


def sims(b, cx, cy, r, z, n=8, rot=0.0, out=0.5, h=0.7):
    """Gurtgesims: Schraege, senkrechtes Band, Deckplatte."""
    ctr = (cx, cy, None)
    r0, r1 = ring(cx, cy, r, z, n, rot), ring(cx, cy, r + out, z + h * 0.45, n, rot)
    r2, r3 = ring(cx, cy, r + out, z + h, n, rot), ring(cx, cy, r, z + h, n, rot)
    band(b, r0, r1, "stein", ctr)
    band(b, r1, r2, "stein", ctr)
    band(b, r2, r3, "stein", (cx, cy, z - 20))


def zinnen(b, pts, z, h=1.5, step=3.0, thick=0.9, mat="stein", inward=None):
    """Zinnenkranz entlang eines geschlossenen Punktzugs in Ebene z (Punkte gegen den Uhrzeigersinn = innen links)."""
    n = len(pts)
    for i in range(n):
        p, q = pts[i], pts[(i + 1) % n]
        d = Vector((q.x - p.x, q.y - p.y, 0))
        ln = d.length
        if ln < 1e-6:
            continue
        d /= ln
        nin = Vector((-d.y, d.x, 0))                  # links = innen bei Gegenuhrzeiger
        if inward is not None:
            nin = nin if nin.dot(Vector(inward) - p) > 0 else -nin
        k = max(1, int(ln / step))
        seg = ln / k
        for j in range(k):
            if j % 2:
                continue
            a = p + d * (j * seg + 0.05)
            c = p + d * ((j + 1) * seg - 0.05)
            q0, q1 = a, c
            q2, q3 = c + nin * thick, a + nin * thick
            ctr = (a + c + q2 + q3) / 4 + UP * (z + h / 2)
            lo = [Vector((v.x, v.y, z)) for v in (q0, q1, q2, q3)]
            hi = [Vector((v.x, v.y, z + h)) for v in (q0, q1, q2, q3)]
            for e in range(4):
                f = (e + 1) % 4
                b.face(mat, [lo[e], lo[f], hi[f], hi[e]], ctr=ctr)
            b.face(mat, hi, ctr=ctr)


def krone(b, cx, cy, r, z, n=8, rot=0.0, flare=1.1, h=3.2, merlons=True, floor=True):
    """Auskragung mit Zinnenkranz: Schraege nach aussen, Band, Plattform."""
    ctr = (cx, cy, None)
    r0 = ring(cx, cy, r, z, n, rot)
    r1 = ring(cx, cy, r + flare, z + h * 0.6, n, rot)
    r2 = ring(cx, cy, r + flare, z + h, n, rot)
    r3 = ring(cx, cy, r + flare - 0.9, z + h, n, rot)
    band(b, r0, r1, "stein", ctr)
    band(b, r1, r2, "stein", ctr)
    band(b, r2, r3, "stein", (cx, cy, z - 20))
    if floor:
        b.face("stein", ring(cx, cy, r + flare - 0.9, z + h, n, rot), out=UP)
    if merlons:
        pts = ring(cx, cy, r + flare, z + h, n, rot)
        zinnen(b, pts, z + h, h=1.6, step=2.6, thick=0.9, inward=(cx, cy, z + h))
    return z + h


def spitze(b, cx, cy, r, z0, h, n=8, rot=0.0, eave=0.7, mat="dach", rib=True):
    """Spitzhelm mit ausgestelltem Dachfuss und leicht eingezogener Linie."""
    prof = [(r + eave, 0.0), (r * 0.99, 0.08 * h), (r * 0.80, 0.30 * h), (r * 0.57, 0.54 * h),
            (r * 0.33, 0.76 * h), (r * 0.12, 0.92 * h), (0.0, h)]
    ctr = (cx, cy, None)
    for k in range(len(prof) - 1):
        ra, za = prof[k]
        rb, zb = prof[k + 1]
        a = ring(cx, cy, ra, z0 + za, n, rot)
        if rb < 1e-6:
            for i in range(n):
                j = (i + 1) % n
                b.face(mat, [a[i], a[j], Vector((cx, cy, z0 + zb))], ctr=ctr)
        else:
            band(b, a, ring(cx, cy, rb, z0 + zb, n, rot), mat, ctr)
    if rib:                                              # Grate an den Kanten
        for i in range(n):
            ang = rot + 2 * math.pi * i / n
            for k in range(len(prof) - 1):
                ra, za = prof[k]
                rb, zb = prof[k + 1]
                tt = Vector((-math.sin(ang), math.cos(ang), 0)) * 0.12
                p0 = Vector((cx + ra * math.cos(ang), cy + ra * math.sin(ang), z0 + za))
                p1 = Vector((cx + rb * math.cos(ang), cy + rb * math.sin(ang), z0 + zb))
                up = Vector((math.cos(ang), math.sin(ang), 0)) * 0.12
                b.face("stein", [p0 + tt + up, p1 + tt + up, p1 - tt + up, p0 - tt + up], out=up)
    finale(b, cx, cy, z0 + h, max(2.5, h * 0.11))


def finale(b, x, y, z, h, r=0.35):
    ctr = (x, y, z + h * 0.3)
    base = ring(x, y, r, z, 4, math.pi / 4)
    mid = ring(x, y, r * 0.6, z + h * 0.7, 4, math.pi / 4)
    band(b, base, mid, "stein", ctr)
    for i in range(4):
        j = (i + 1) % 4
        b.face("stein", [mid[i], mid[j], Vector((x, y, z + h))], ctr=ctr)


def prisma(b, prof, O, A, E, depth, mat="stein", scale=None):
    """Profil (a, z) in der Ebene (A = waagrechte Achse, z hoch) entlang E um depth ausgezogen (E waagrecht)."""
    A, E = Vector(A).normalized(), Vector(E).normalized()
    area = sum(prof[i][0] * prof[(i + 1) % len(prof)][1] - prof[(i + 1) % len(prof)][0] * prof[i][1]
               for i in range(len(prof))) / 2
    if area < 0:
        prof = prof[::-1]
    O = Vector(O)
    P0 = [O + A * a + UP * z for a, z in prof]
    P1 = [p + E * depth for p in P0]
    b.face(mat, P0, out=-E, scale=scale)
    b.face(mat, P1[::-1], out=E, scale=scale)
    for i in range(len(prof)):
        j = (i + 1) % len(prof)
        (a0, z0), (a1, z1) = prof[i], prof[j]
        out2 = A * (z1 - z0) - UP * (a1 - a0)            # rechts der Laufrichtung = aussen bei Gegenuhrzeiger
        if out2.length < 1e-9:
            continue
        b.face(mat, [P0[i], P0[j], P1[j], P1[i]], out=out2, scale=scale)


def spitzbogen(a0, a1, zs, rfac=0.9, n=6):
    """Punkte (a, z) eines Spitzbogens von rechts (a1, zs) ueber den Scheitel nach links (a0, zs)."""
    w = a1 - a0
    R = w * rfac
    cr = a1 - R                                           # Mittelpunkt des rechten Bogens
    th_end = math.acos(((a0 + a1) / 2 - cr) / R)
    right = [(cr + R * math.cos(th_end * i / n), zs + R * math.sin(th_end * i / n)) for i in range(n + 1)]
    left = [(a0 + a1 - x, z) for x, z in reversed(right)]
    return right + left[1:]


def bogenhoehe(w, rfac=0.9):
    R = w * rfac
    return R * math.sin(math.acos((w / 2 - (w - R)) / R))


# --- Fenster ---------------------------------------------------------------------------------------------------------

def lanzett(w, h, k=5):
    """Umriss (u, v) eines Lanzettfensters, Breite w, Hoehe h, gegen den Uhrzeigersinn von unten links."""
    ap = w * math.sin(math.radians(60))
    hs = h - ap
    out = [(-w / 2, 0), (w / 2, 0), (w / 2, hs)]
    for i in range(1, k + 1):
        th = math.radians(60) * i / k
        out.append((-w / 2 + w * math.cos(th), hs + w * math.sin(th)))
    for i in range(k - 1, -1, -1):
        th = math.radians(60) * i / k
        out.append((w / 2 - w * math.cos(th), hs + w * math.sin(th)))
    return out


def fenster(b, P, N, w, h, mat="licht", sill=True, stab=True, rahmen=0.45, tief=0.0):
    """Lanzettfenster auf einer Wand. P Fusspunkt auf der Wand, N waagrechte Aussennormale."""
    P, N = Vector(P), Vector(N).normalized()
    T = Vector((-N.y, N.x, 0))

    def p3(u, v, off):
        return P + T * u + UP * v + N * off

    outl = lanzett(w, h)
    b.face("rahmen", [p3(u, v, 0.05) for u, v in lanzett(w + 2 * rahmen, h + rahmen * 1.2)], out=N, scale=4.0)
    b.face(mat, [p3(u, v, 0.12) for u, v in outl], out=N)
    if stab:
        ap = w * math.sin(math.radians(60))
        hs = h - ap
        sw = max(0.12, w * 0.07)
        b.face("rahmen", [p3(-sw, 0.0, 0.18), p3(sw, 0.0, 0.18), p3(sw, h - ap * 0.25, 0.18), p3(-sw, h - ap * 0.25, 0.18)],
               out=N, scale=4.0)
        if h > 6:
            for fz in (hs * 0.45,):
                b.face("rahmen", [p3(-w / 2, fz - sw, 0.18), p3(w / 2, fz - sw, 0.18), p3(w / 2, fz + sw, 0.18),
                                  p3(-w / 2, fz + sw, 0.18)], out=N, scale=4.0)
    if sill:
        b.face("stein", [p3(-w / 2 - rahmen, -0.25, 0.0), p3(w / 2 + rahmen, -0.25, 0.0), p3(w / 2 + rahmen, -0.25, 0.35),
                         p3(-w / 2 - rahmen, -0.25, 0.35)], out=N)


def rosette(b, P, N, r, mat="licht"):
    P, N = Vector(P), Vector(N).normalized()
    T = Vector((-N.y, N.x, 0))
    k = 16
    pts = [P + T * (r * math.cos(2 * math.pi * i / k)) + UP * (r * math.sin(2 * math.pi * i / k)) + N * 0.12
           for i in range(k)]
    fr = [P + T * ((r + 0.7) * math.cos(2 * math.pi * i / k)) + UP * ((r + 0.7) * math.sin(2 * math.pi * i / k)) + N * 0.05
          for i in range(k)]
    b.face("rahmen", fr, out=N, scale=4.0)
    b.face(mat, pts, out=N)
    for i in range(8):                                    # Speichen
        a = math.pi * i / 8
        d = T * math.cos(a) + UP * math.sin(a)
        e = T * (-math.sin(a)) + UP * math.cos(a)
        wd = 0.14
        b.face("rahmen", [P + d * r + e * wd + N * 0.17, P + d * r - e * wd + N * 0.17, P - d * r - e * wd + N * 0.17,
                          P - d * r + e * wd + N * 0.17], out=N, scale=4.0)


def fenster_turm(b, cx, cy, r, z, n, rot, w, h, sides=None, mat="licht", lit_rng=None):
    """Fenster auf den Seiten eines n-Ecks (Radius = Ecke)."""
    ri = r * math.cos(math.pi / n)
    for i in range(n):
        if sides is not None and i not in sides:
            continue
        a = rot + 2 * math.pi * (i + 0.5) / n
        N = Vector((math.cos(a), math.sin(a), 0))
        P = Vector((cx, cy, z)) + N * ri
        m = mat
        if lit_rng is not None and lit_rng.random() < 0.4:
            m = "glas"
        fenster(b, P, N, w, h, mat=m)


# --- Dach und Gebaeude -----------------------------------------------------------------------------------------------

def satteldach(b, x0, x1, y0, y1, z, h, axis="x", ueber=1.4, giebel=True, kamm=True, dachmat="dach"):
    """Satteldach ueber Rechteck; Firstrichtung = axis. Traufe liegt ueber der Wand, Firsthoehe z + h ueber der Wandkante."""
    if axis == "x":
        cy = (y0 + y1) / 2
        k = h / (cy - y0)
        ze = z - k * ueber
        xa, xb = x0 - 0.5, x1 + 0.5
        A = [Vector((xa, y0 - ueber, ze)), Vector((xb, y0 - ueber, ze)), Vector((xb, cy, z + h)), Vector((xa, cy, z + h))]
        B = [Vector((xa, y1 + ueber, ze)), Vector((xb, y1 + ueber, ze)), Vector((xb, cy, z + h)), Vector((xa, cy, z + h))]
        ctr = ((x0 + x1) / 2, cy, z - 30)
        b.face(dachmat, A, ctr=ctr)
        b.face(dachmat, B, ctr=ctr)
        if giebel:
            for xe, s in ((x0, -1), (x1, 1)):
                b.face("stein", [Vector((xe, y0, z)), Vector((xe, y1, z)), Vector((xe, cy, z + h))], out=Vector((s, 0, 0)))
        if kamm:
            for t in np.arange(x0 + 3, x1 - 2, 6.5):
                finale(b, t, cy, z + h - 0.2, 3.4, r=0.38)
    else:
        cx = (x0 + x1) / 2
        k = h / (cx - x0)
        ze = z - k * ueber
        ya, yb = y0 - 0.5, y1 + 0.5
        A = [Vector((x0 - ueber, ya, ze)), Vector((x0 - ueber, yb, ze)), Vector((cx, yb, z + h)), Vector((cx, ya, z + h))]
        B = [Vector((x1 + ueber, ya, ze)), Vector((x1 + ueber, yb, ze)), Vector((cx, yb, z + h)), Vector((cx, ya, z + h))]
        ctr = (cx, (y0 + y1) / 2, z - 30)
        b.face(dachmat, A, ctr=ctr)
        b.face(dachmat, B, ctr=ctr)
        if giebel:
            for ye, s in ((y0, -1), (y1, 1)):
                b.face("stein", [Vector((x0, ye, z)), Vector((x1, ye, z)), Vector((cx, ye, z + h))], out=Vector((0, s, 0)))
        if kamm:
            for t in np.arange(y0 + 3, y1 - 2, 6.5):
                finale(b, cx, t, z + h - 0.2, 3.4, r=0.38)


def dorn(b, base, away, h, bog=0.55, r0=1.1, n=6, mat="stein", spin=0.0):
    """Gebogener, spitz zulaufender Dorn. away = waagrechte Richtung, in die er sich neigt."""
    base, away = Vector(base), Vector(away).normalized()
    segs = 9
    rings = []
    cen = []
    for i in range(segs + 1):
        s = i / segs
        c = base + UP * (h * s) + away * (bog * h * s * s)
        cen.append(c)
    for i in range(segs + 1):
        s = i / segs
        r = r0 * (1 - s) ** 1.15 + 0.02
        t = (cen[min(i + 1, segs)] - cen[max(i - 1, 0)]).normalized()
        u = t.cross(UP)
        if u.length < 1e-6:
            u = Vector((1, 0, 0))
        u.normalized()
        u = u.normalized()
        v = t.cross(u).normalized()
        pts = [cen[i] + (u * math.cos(spin + 2 * math.pi * k / n) + v * math.sin(spin + 2 * math.pi * k / n)) * r
               for k in range(n)]
        rings.append(pts)
    for i in range(segs):
        ctr = (cen[i] + cen[i + 1]) / 2
        for k in range(n):
            kk = (k + 1) % n
            b.face(mat, [rings[i][k], rings[i][kk], rings[i + 1][kk], rings[i + 1][k]], ctr=ctr)
    for k in range(n):
        kk = (k + 1) % n
    # Sockel unten schliessen nicht noetig (steckt im Mauerwerk)


# --- Fels ------------------------------------------------------------------------------------------------------------

def _noise(x, y, seed, freqs=((0.045, 1.0), (0.11, 0.5), (0.27, 0.25))):
    rr = random.Random(seed)
    v = 0.0
    for f, a in freqs:
        px, py, pz = rr.random() * 6, rr.random() * 6, rr.random() * 6
        v = v + a * (np.sin(x * f * 2.1 + px) * np.sin(y * f * 1.7 + py) + 0.5 * np.sin((x + y) * f * 1.3 + pz))
    return v


class Gelaende:
    """Felsen des Schlossberges als Hoehenfeld mit steilem Rand."""

    def __init__(self, cx=5.0, cy=14.0, A=70.0, B=44.0, kante=-17.0, vorfels=None, tal=-92.0, seed=3, p=3.2):
        self.cx, self.cy, self.A, self.B, self.p, self.tal, self.seed = cx, cy, A, B, p, tal, seed
        self.kante = kante
        self.vorfels = vorfels or []

    def z(self, x, y):
        x, y = np.asarray(x, float), np.asarray(y, float)
        d = (np.abs((x - self.cx) / self.A) ** self.p + np.abs((y - self.cy) / self.B) ** self.p) ** (1 / self.p)
        ang = np.arctan2(y - self.cy, x - self.cx)
        dist = (d - 1.0) * 52.0 + 5.0 * np.sin(ang * 7 + 1.3) + 3.0 * np.sin(ang * 13 + 0.4)
        dist = np.maximum(dist, 0.0)
        zz = np.where(dist <= 0.0, 0.0, -dist * 1.75)
        zz = np.where(dist > 34, -59.5 - (dist - 34) * 0.55, zz)
        zz = np.maximum(zz, self.tal)
        zz = zz + 3.5 * _noise(x, y, self.seed) * np.clip(dist / 8.0, 0, 1)
        zz = np.where(dist <= 0.0, 0.0, zz)
        for (vx, vy, vr, vh) in self.vorfels:
            q = np.sqrt((x - vx) ** 2 + (y - vy) ** 2)
            zv = vh - 2.1 * np.clip(q - 0.55 * vr, 0, None) + 2.5 * _noise(x, y, self.seed + 9) * (q > vr * 0.5)
            zv = np.where(q <= 0.55 * vr, vh, zv)
            zz = np.maximum(zz, zv)
        return zz


def felsen(b, g, x0=-160, x1=160, y0=-170, y1=120, step=4.5, seed=11):
    rr = np.random.default_rng(seed)
    xs = np.arange(x0, x1 + 0.1, step)
    ys = np.arange(y0, y1 + 0.1, step)
    nx, ny = len(xs), len(ys)
    X, Y = np.meshgrid(xs, ys)
    X = X + rr.uniform(-step * 0.33, step * 0.33, X.shape)
    Y = Y + rr.uniform(-step * 0.33, step * 0.33, Y.shape)
    Z = g.z(X, Y)
    for j in range(ny - 1):
        for i in range(nx - 1):
            p = [(X[j, i], Y[j, i], Z[j, i]), (X[j, i + 1], Y[j, i + 1], Z[j, i + 1]),
                 (X[j + 1, i + 1], Y[j + 1, i + 1], Z[j + 1, i + 1]), (X[j + 1, i], Y[j + 1, i], Z[j + 1, i])]
            if all(q[2] <= getattr(g, "skip", g.tal) + 0.01 for q in p):
                continue
            tri = (0, 1, 2), (0, 2, 3)
            if (i + j) % 2:
                tri = (0, 1, 3), (1, 2, 3)
            for t in tri:
                _fels_face(b, [Vector(p[k]) for k in t])


def _wert(x, y, seed):
    """Glattes Wertrauschen (0..1) auf einem ganzzahligen Gitter, deterministisch."""
    def h(i, j):
        v = math.sin(i * 127.1 + j * 311.7 + seed * 74.7) * 43758.5453
        return v - math.floor(v)
    i, j = math.floor(x), math.floor(y)
    fx, fy = x - i, y - j
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b_ = h(i, j) * (1 - fx) + h(i + 1, j) * fx, h(i, j + 1) * (1 - fx) + h(i + 1, j + 1) * fx
    return a * (1 - fy) + b_ * fy


def _fels_face(b, pts):
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if n.z < 0:
        pts = [pts[0], pts[2], pts[1]]
    if FELS_WARP == "rauschen":
        s = TEX_M["fels"]
        uv = [(p.x / s + 0.75 * (_wert(p.x / 38.0, p.y / 38.0, 1) - 0.5),
               p.y / s + 0.75 * (_wert(p.x / 38.0, p.y / 38.0, 2) - 0.5)) for p in pts]
        b.face("fels", pts, uv=uv)
        return
    if FELS_WARP:
        s = TEX_M["fels"]
        uv = [(p.x / s + 0.35 * math.sin(p.y / 29.0) + 0.2 * math.sin((p.x + p.y) / 17.0),
               p.y / s + 0.35 * math.sin(p.x / 41.0) + 0.2 * math.cos((p.x - p.y) / 23.0)) for p in pts]
        b.face("fels", pts, uv=uv)
        return
    b.face("fels", pts)


# --- Mauern, Bruecke, Arkaden ---------------------------------------------------------------------------------------

def mauer(b, p, q, z0, z1, dicke=3.2, zinne=True, mat="stein"):
    """Wehrmauer zwischen zwei Punkten (x, y). Zinnen auf der Aussenseite (rechts von p nach q)."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    d = (q - p)
    ln = d.length
    d /= ln
    n = Vector((-d.y, d.x, 0))
    a, c = p + n * (dicke / 2), p - n * (dicke / 2)
    a2, c2 = q + n * (dicke / 2), q - n * (dicke / 2)
    ctr = ((p + q) / 2).to_tuple()
    ctr = (ctr[0], ctr[1], (z0 + z1) / 2)

    def V(v, z):
        return Vector((v.x, v.y, z))
    for s, e in ((a, a2), (c, c2)):
        b.face(mat, [V(s, z0), V(e, z0), V(e, z1), V(s, z1)], ctr=ctr)
    for s, e in ((a, c), (a2, c2)):
        b.face(mat, [V(s, z0), V(e, z0), V(e, z1), V(s, z1)], ctr=ctr)
    b.face(mat, [V(a, z1), V(a2, z1), V(c2, z1), V(c, z1)], out=UP)
    if zinne:
        k = max(2, int(ln / 3.4))
        seg = ln / k
        for i in range(k):
            if i % 2:
                continue
            s0, s1 = p + d * (i * seg), p + d * ((i + 1) * seg)
            for side in (1, -1):
                o0 = s0 + n * (side * dicke / 2)
                o1 = s1 + n * (side * dicke / 2)
                i0 = o0 - n * (side * 0.8)
                i1 = o1 - n * (side * 0.8)
                lo = [V(o0, z1), V(o1, z1), V(i1, z1), V(i0, z1)]
                hi = [V(o0, z1 + 1.7), V(o1, z1 + 1.7), V(i1, z1 + 1.7), V(i0, z1 + 1.7)]
                cc = ((o0 + o1 + i0 + i1) / 4).to_tuple()
                cc = (cc[0], cc[1], z1 + 0.8)
                for e in range(4):
                    f = (e + 1) % 4
                    b.face(mat, [lo[e], lo[f], hi[f], hi[e]], ctr=cc)
                b.face(mat, hi, ctr=cc)


def arkade_wand(b, x0, x1, yf, ytief, z0, z1, buchten, g, pfeiler=3.6, mat="stein", licht_rng=None):
    """Unterbau: Wand mit Strebepfeilern und spitzen Blendnischen (dunkel), Vorderseite bei y = yf (Blick nach -y)."""
    box(b, x0, x1, yf, ytief, z0, z1, mat)
    bw = (x1 - x0) / buchten
    N = Vector((0, -1, 0))
    for i in range(buchten + 1):                          # Strebepfeiler, nach unten verbreitert
        xc = x0 + i * bw
        pw = pfeiler
        prof = [(-pw / 2 - 2.4, z0), (pw / 2 + 2.4, z0), (pw / 2 + 0.8, z0 + (z1 - z0) * 0.45),
                (pw / 2, z0 + (z1 - z0) * 0.8), (pw / 2, z1 + 1.2), (-pw / 2, z1 + 1.2),
                (-pw / 2, z0 + (z1 - z0) * 0.8), (-pw / 2 - 0.8, z0 + (z1 - z0) * 0.45)]
        prisma(b, prof, (xc, yf, 0), (1, 0, 0), (0, -1, 0), 2.6, mat)
        # Pfeilerkopf: kleiner Giebel
        b.face("stein", [Vector((xc - pw / 2, yf - 2.6, z1 + 1.2)), Vector((xc + pw / 2, yf - 2.6, z1 + 1.2)),
                         Vector((xc + pw / 2, yf, z1 + 1.2)), Vector((xc - pw / 2, yf, z1 + 1.2))], out=UP)
    for i in range(buchten):
        xa = x0 + i * bw + pfeiler / 2
        xb = x0 + (i + 1) * bw - pfeiler / 2
        w = (xb - xa) * 0.86
        xm = (xa + xb) / 2
        base = max(float(g.z(xm, yf - 1.0)) + 4.0, z0 + 4.0)
        top = z1 - 3.5
        hh = top - base
        if hh < 7:
            continue
        P = Vector((xm, yf, base))
        b.face("rahmen", [P + Vector((u, -0.03, v)) for u, v in lanzett(w + 1.5, hh + 1.1)], out=N, scale=4.0)
        b.face("schatten", [P + Vector((u, -0.10, v)) for u, v in lanzett(w, hh)], out=N)
        if licht_rng is not None and licht_rng.random() < 0.5:
            hy = base + hh * (0.35 + 0.35 * licht_rng.random())
            fenster(b, Vector((xm, yf - 0.1, hy)), N, 1.4, 4.6, mat="licht", rahmen=0.3)


def fenster_rahmen_bogen(b, P, w, h):
    """Steinleibung um eine Blendnische: etwas groesserer Lanzettumriss dahinter."""
    N = Vector((0, -1, 0))
    b.face("rahmen", [P + Vector((u, -0.03, v - 0.0)) for u, v in lanzett(w + 1.5, h + 1.1)], out=N, scale=4.0)


# --- Textur und Material ---------------------------------------------------------------------------------------------

def _mal_stein(seed, size=128, rows=8, ramp=(3, 9), rows_h=None, mort=1):
    rr = np.random.default_rng(seed)
    img = np.zeros((size, size, 3), np.uint8)
    rh = size // rows
    y = 0
    for r in range(rows):
        bw = int(rr.integers(rh * 3 // 2 + 6, rh * 3 + 8))
        x = -int(rr.integers(0, bw))
        while x < size:
            idx = int(rr.integers(ramp[0], ramp[1] + 1))
            idx2 = idx
            for yy in range(rh):
                for xx in range(bw):
                    px, py = (x + xx) % size, (y + yy) % size
                    k = idx
                    if xx == 0 or yy == 0:
                        k = mort
                    elif xx == 1 or yy == 1:
                        k = min(14, idx + 1)
                    elif xx == bw - 1 or yy == rh - 1:
                        k = max(1, idx - 1)
                    elif rr.random() < 0.12:
                        k = idx + int(rr.choice([-1, 1]))
                    img[py, px] = PAL_STEIN[max(0, min(14, k))]
            x += bw
            bw = int(rr.integers(rh * 3 // 2 + 6, rh * 3 + 8))
        y += rh
    for _ in range(18):                                    # dunkle Laufspuren
        cx = int(rr.integers(0, size))
        ln = int(rr.integers(10, 40))
        y0 = int(rr.integers(0, size))
        for t in range(ln):
            img[(y0 + t) % size, cx] = (img[(y0 + t) % size, cx] * 0.8).astype(np.uint8)
    return img


def _mal_dach(seed, size=128):
    rr = np.random.default_rng(seed)
    img = np.zeros((size, size, 3), np.uint8)
    rh = 12
    for r in range(size // rh + 1):
        off = (r % 2) * 7
        for c in range(size // 14 + 2):
            x0 = c * 14 - off
            tone = rr.integers(0, 4)
            base = [PAL_STEIN[2], PAL_STEIN[3], PAL_VIOLETT[0], PAL_VIOLETT[1]][tone]
            for yy in range(rh):
                for xx in range(14):
                    px, py = (x0 + xx) % size, (r * rh + yy) % size
                    col = base
                    if yy >= rh - 2:
                        col = PAL_STEIN[0]
                    elif yy == 0 or xx == 0:
                        col = PAL_STEIN[1]
                    elif rr.random() < 0.08:
                        col = PAL_STEIN[4]
                    img[py, px] = col
    return img


def _mal_fels(seed, size=128):
    rr = np.random.default_rng(seed)
    img = np.zeros((size, size, 3), np.uint8)
    yy = np.arange(size)[:, None]
    xx = np.arange(size)[None, :]
    base = 3.0 + 2.2 * np.sin(yy * 0.22 + 1.0 * np.sin(xx * 0.09)) + 1.4 * np.sin(xx * 0.31 + yy * 0.05)
    base += rr.normal(0, 0.55, (size, size))
    for _ in range(40):
        x0, y0 = int(rr.integers(0, size)), int(rr.integers(0, size))
        ln = int(rr.integers(6, 28))
        for t in range(ln):
            base[(y0 + t) % size, (x0 + (t // 4)) % size] -= 1.6
    idx = np.clip(np.rint(base), 0, 9).astype(int)
    for j in range(size):
        for i in range(size):
            img[j, i] = PAL_STEIN[idx[j, i]]
    return img


def _mal_rahmen(seed, size=64):
    rr = np.random.default_rng(seed)
    img = np.zeros((size, size, 3), np.uint8)
    for j in range(size):
        for i in range(size):
            img[j, i] = PAL_STEIN[int(np.clip(1 + (rr.random() < 0.3) + (rr.random() < 0.1), 0, 14))]
    return img


def bild(name, arr, pfad):
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h)
    rgba = np.concatenate([arr / 255.0, np.ones((h, w, 1))], axis=2)
    img.pixels = rgba.ravel()
    img.filepath_raw = pfad
    img.file_format = "PNG"
    img.save()
    img.colorspace_settings.name = "sRGB"
    return img


def texturen(ordner):
    import os
    os.makedirs(ordner, exist_ok=True)
    return {
        "stein": bild("schloss_stein", _mal_stein(11), os.path.join(ordner, "schloss_stein.png")),
        "dach": bild("schloss_dach", _mal_dach(12), os.path.join(ordner, "schloss_dach.png")),
        "fels": bild("schloss_fels", _mal_fels(13), os.path.join(ordner, "schloss_fels.png")),
        "rahmen": bild("schloss_rahmen", _mal_rahmen(14), os.path.join(ordner, "schloss_rahmen.png")),
    }


def material(name, image=None, farbe=None, licht=None, staerke=6.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if licht is not None:
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = (licht[0] / 255, licht[1] / 255, licht[2] / 255, 1)
        e.inputs["Strength"].default_value = staerke
        nt.links.new(e.outputs[0], out.inputs["Surface"])
        return m
    bs = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bs.inputs["Roughness"].default_value = 1.0
    for k in ("Specular IOR Level", "Specular"):
        if k in bs.inputs:
            bs.inputs[k].default_value = 0.0
    if image is not None:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image
        t.interpolation = "Closest"
        t.extension = "REPEAT"
        nt.links.new(t.outputs["Color"], bs.inputs["Base Color"])
    else:
        bs.inputs["Base Color"].default_value = (farbe[0] / 255, farbe[1] / 255, farbe[2] / 255, 1)
    nt.links.new(bs.outputs[0], out.inputs["Surface"])
    return m


def materialien(ordner):
    tex = texturen(ordner)
    return {
        "stein": material("stein", tex["stein"]),
        "dach": material("dach", tex["dach"]),
        "fels": material("fels", tex["fels"]),
        "rahmen": material("rahmen", tex["rahmen"]),
        "schatten": material("schatten", farbe=(16, 11, 20)),
        "glas": material("glas", farbe=(22, 12, 34)),
        "licht": material("licht", licht=PAL_GOLD[5], staerke=2.0),
        "licht2": material("licht2", licht=PAL_GOLD[4], staerke=1.8),
    }


def objekte(b, mats, name="schloss", sammlung=None):
    """Aus den Flaechen echte Blender-Objekte, je Material eins."""
    res = []
    for mat, faces in b.f.items():
        verts, polys, uvs = [], [], []
        for pts, uv in faces:
            base = len(verts)
            verts.extend([(p.x, p.y, p.z) for p in pts])
            polys.append(list(range(base, base + len(pts))))
            uvs.extend(uv)
        me = bpy.data.meshes.new(f"{name}_{mat}")
        me.from_pydata(verts, [], polys)
        me.update()
        layer = me.uv_layers.new(name="UVMap")
        for li, loop in enumerate(me.loops):
            layer.data[li].uv = uvs[li]
        for p in me.polygons:
            p.use_smooth = False
        me.materials.append(mats[mat])
        ob = bpy.data.objects.new(f"{name}_{mat}", me)
        (sammlung or bpy.context.scene.collection).objects.link(ob)
        res.append(ob)
    return res
