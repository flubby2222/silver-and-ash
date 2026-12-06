"""Runde 6 fuer das Key-Art-Schloss (Issue #939): Entwurf g "Gotik".

Urteil zu F: Massenverteilung stimmt (unten breit, oben schlank, zwei Mondluecken, zwei tiefe Bruecken, gedimmte Fenster),
aber die hohen Tuerme sind duenn, glatt und fast gleich (Minarette). Gesucht: kraeftig, verschieden, gotisch.
- Hohe Tuerme 1,5- bis 2-fach dicker, jeder mit anderem Grundriss (4, 6, 8, 12 Ecken), Wehrgaengen auf ein bis zwei Hoehen,
  Strebepfeilern, Fensterzeilen und anderem Dach: steiler Kegel, Helm mit Wimpergen, Stufendach.
- Spitzen mit Krabben und Fialen statt nadelglatt.
- Der umgedrehte Turm (Kopf etwa das 1,8-fache) steht frei links aussen und ist der einzige.
- Palasbloecke mit Quergiebeln, Dachreitern und Strebebogen zu den Tuermen.
- Fels mit Rippen und Abbruechen; Fuss taucht unter den Boden (kein harter Rand in der Silhouette).
- Bruecken dicker und mit groesseren Laternen, damit sie in der Kapsel nicht zu einem Strich werden.
Hoehe der Hauptspitzen und Lage der Mondluecken wie in F.
"""

import math

import numpy as np
from mathutils import Vector

import schloss_entwuerfe as se
from schloss_bau import (UP, Gelaende, _noise, bogenhoehe, box, finale, fenster, fenster_turm, krone, prisma, ring, rosette,
                         satteldach, sims, spitzbogen, spitze, turm)
from schloss_runde2 import N_VORN, TOR_X, VORFELS, haenge, schaft, sockel
from schloss_runde3 import GelaendeD, erker, palas, strebebogen, treppenturm
from schloss_runde5 import dimmen


# --- Fels -----------------------------------------------------------------------------------------------------------

class GelaendeG(GelaendeD):
    """Wie D, aber mit Felsrippen (radial), Abbruechen (Stufen) und einem Fuss, der unter den Boden taucht."""

    def __init__(self):
        super().__init__()
        self.skip = self.tal - 2.99                   # Flaechen am Boden-Minimum werden nicht gebaut

    def z(self, x, y):
        x, y = np.asarray(x, float), np.asarray(y, float)
        d = (np.abs((x - self.cx) / self.A) ** self.p + np.abs((y - self.cy) / self.B) ** self.p) ** (1 / self.p)
        ang = np.arctan2(y - self.cy, x - self.cx)
        dist = (d - 1.0) * 52.0 + 5.0 * np.sin(ang * 7 + 1.3) + 3.0 * np.sin(ang * 13 + 0.4)
        dist = np.maximum(dist, 0.0)
        tief = -self.tal
        zz = -tief * (1.0 - np.exp(-dist / 46.0))
        zz = zz + 3.2 * _noise(x, y, self.seed) * np.clip(dist / 8.0, 0, 1) * np.exp(-dist / 120.0)
        w = np.clip(dist / 14.0, 0, 1) * np.exp(-dist / 150.0)
        s = zz / 9.0                                                               # Abbrueche: flache Absaetze, steile Kanten
        zq = (np.floor(s) + (s - np.floor(s)) ** 3) * 9.0
        zz = zz + (zq - zz) * 0.75 * w
        rip = np.clip(np.sin(ang * 19 + 1.7 * np.sin(ang * 5)), 0, 1) ** 3 * 10.0       # Rippen, die aus dem Hang treten
        zz = zz + rip * np.clip(dist / 6.0, 0, 1) * np.exp(-dist / 60.0)
        zz = zz - 0.35 * np.clip(dist - 120.0, 0, None)                            # weit draussen unter den Boden
        zz = np.where(dist <= 0.0, 0.0, np.minimum(zz, -0.2))
        for (vx, vy, vr, vh) in self.vorfels:
            q = np.sqrt((x - vx) ** 2 + (y - vy) ** 2)
            zv = vh - 2.1 * np.clip(q - 0.55 * vr, 0, None) + 2.5 * _noise(x, y, self.seed + 9) * (q > vr * 0.5)
            zv = np.where(q <= 0.55 * vr, vh, zv)
            zz = np.maximum(zz, zv)
        return np.maximum(zz, self.tal - 3.0)


# --- Details --------------------------------------------------------------------------------------------------------

_PROF = [(0.0, 0.0), (0.99, 0.08), (0.80, 0.30), (0.57, 0.54), (0.33, 0.76), (0.12, 0.92)]


def spitze_g(b, cx, cy, r, z0, h, n, rot, eave=1.2, krab=0.8, fialen=True):
    """Spitzhelm wie spitze(), dazu Krabben (Knollen) an den Graten und kleine Fialen am Dachfuss."""
    spitze(b, cx, cy, r, z0, h, n, rot, eave=eave)
    for i in range(n):
        ang = rot + 2 * math.pi * i / n
        for k in range(1, 6):
            fr, fz = _PROF[k]
            rr = r * fr + 0.15
            x, y, z = cx + rr * math.cos(ang), cy + rr * math.sin(ang), z0 + h * fz
            s = krab * (1.0 - 0.1 * k)
            box(b, x - s, x + s, y - s, y + s, z - s, z + s, "stein", rot=ang + math.pi / 4, piv=(x, y))
    if fialen:
        for i in range(n):
            ang = rot + 2 * math.pi * i / n
            x, y = cx + (r + eave * 0.7) * math.cos(ang), cy + (r + eave * 0.7) * math.sin(ang)
            spitze(b, x, y, 0.8, z0 - 0.5, 5.5 + 0.05 * h, 4, ang + math.pi / 4, eave=0.25, rib=False)


def wimperg(b, lr, cx, cy, rb, zb, ang, w=3.4, h=7.5):
    """Spitzgiebel (Wimperg) auf dem Fuss eines Helms, nach aussen gerichtet, mit Fenster und Fiale."""
    d = Vector((math.cos(ang), math.sin(ang), 0))
    t = Vector((-d.y, d.x, 0))
    R = rb + 1.0
    prof = [(-w / 2, zb), (w / 2, zb), (0.0, zb + h)]
    prisma(b, prof, Vector((cx, cy, 0)) + d * (0.4 * rb) - t * 0.0, t, d, R - 0.4 * rb)
    fenster(b, Vector((cx + d.x * (R + 0.02), cy + d.y * (R + 0.02), zb + 0.8)), d, w * 0.38, h * 0.5, sill=False,
            mat="licht" if lr.random() < 0.5 else "glas", rahmen=0.3)
    finale(b, cx + d.x * (R - 0.4), cy + d.y * (R - 0.4), zb + h - 0.3, 2.6, r=0.35)


def pfeiler(b, cx, cy, r_unten, r_oben, ang, zt, tief=3.4, breite=2.4, zb=-10.0):
    """Strebepfeiler am Turm: zweistufig, oben schraeg zurueck an die Wand, mit Fiale."""
    d = Vector((math.cos(ang), math.sin(ang), 0))
    t = Vector((-d.y, d.x, 0))
    a0 = r_oben * 0.55
    R1, R2 = r_unten + tief, r_oben + tief * 0.75
    zA = zt * 0.38
    prof = [(a0, zb), (R1, zb), (R1, zA), (R2, zA + 3.0), (R2, zt - 7.0), (r_oben + 0.2, zt), (a0, zt + 0.5)]
    prisma(b, prof, Vector((cx, cy, 0)) - t * (breite / 2), d, t, breite)
    x, y = cx + d.x * (R2 - 0.2), cy + d.y * (R2 - 0.2)
    spitze(b, x, y, 1.0, zt - 7.0, 9.0, 4, ang + math.pi / 4, eave=0.35, rib=False)


def dachreiter(b, x, y, z):
    turm(b, x, y, 1.5, z - 1.0, z + 6.0, 4, math.pi / 4)
    sims(b, x, y, 1.5, z + 6.0, 4, math.pi / 4, out=0.35, h=0.6)
    spitze(b, x, y, 1.5, z + 6.6, 10.0, 4, math.pi / 4, eave=0.6, rib=False)


def quergiebel(b, lr, x, y0, zw, w=8.0):
    """Giebelrisalit an der Vorderseite eines Palas (Wand nach vorn gezogen, eigenes Giebeldach, Fenster)."""
    box(b, x - w / 2, x + w / 2, y0 - 2.4, y0 + 6.0, zw - 14.0, zw + 4.5)
    satteldach(b, x - w / 2, x + w / 2, y0 - 2.4, y0 + 6.0, zw + 4.5, w * 0.8, axis="y", ueber=0.9, kamm=False)
    for dx in (-1.9, 1.9):
        fenster(b, Vector((x + dx, y0 - 2.4, zw - 5.0)), N_VORN, 1.7, 7.0, mat="licht" if lr.random() < 0.5 else "glas",
                rahmen=0.35)
    finale(b, x, y0 - 2.4, zw + 4.5 + w * 0.8 - 0.2, 4.0, r=0.45)


def palas_g(b, lr, x0, x1, y0, y1, zw, hd, axis="x", reihen=2):
    palas(b, lr, x0, x1, y0, y1, zw, hd, axis=axis, reihen=reihen)
    if axis == "x":
        nq = max(1, int((x1 - x0) / 24.0))
        for i in range(nq):
            quergiebel(b, lr, x0 + (i + 0.5) * (x1 - x0) / nq, y0, zw)
        dachreiter(b, x0 + (x1 - x0) * 0.2, (y0 + y1) / 2, zw + hd - 0.5)
    else:
        dachreiter(b, (x0 + x1) / 2, y0 + (y1 - y0) * 0.5, zw + hd - 0.5)


# --- Tuerme ---------------------------------------------------------------------------------------------------------

def dach_g(b, lr, cx, cy, r, z, n, rot, typ, spitz):
    """Kronenkranz plus Dach. typ: kegel (steil, Fialen), helm (mit Wimpergen), stufen (Stufendach). Gibt die Spitzenhoehe zurueck."""
    top = krone(b, cx, cy, r, z, n, rot, flare=1.8, h=3.4)
    if typ == "stufen":
        zz, rr = top - 0.1, r
        for f, hh in ((0.84, 8.0), (0.62, 8.0), (0.42, 7.0)):
            rs = r * f
            turm(b, cx, cy, rs, zz, zz + hh, n, rot)
            fenster_turm(b, cx, cy, rs, zz + 1.4, n, rot, 1.5, hh - 3.0, sides=range(0, n, 2), lit_rng=lr)
            sims(b, cx, cy, rs, zz + hh, n, rot, out=0.9, h=0.8)
            zz += hh + 0.8
        spitze_g(b, cx, cy, r * 0.42, zz, spitz, n, rot, eave=0.8, krab=0.6)
        return zz + spitz
    r2 = r * (0.72 if typ == "kegel" else 0.70)
    hl = 8.0 if typ == "kegel" else 6.0
    turm(b, cx, cy, r2, top - 0.1, top + hl, n, rot)
    fenster_turm(b, cx, cy, r2, top + 1.8, n, rot, 1.6, hl - 2.6, sides=range(0, n, 2), lit_rng=lr)
    spitze_g(b, cx, cy, r2, top + hl, spitz, n, rot, eave=1.5)
    if typ == "helm":
        for k in range(0, n, max(1, n // 4)):
            wimperg(b, lr, cx, cy, r2 + 1.0, top + hl + 0.3, rot + 2 * math.pi * (k + 0.5) / n)
    return top + hl + spitz


def gotturm(b, lr, c, r0, zh, n, rot, typ, spitz, galerien, ab=20.0, pf=4):
    """Kraeftiger gotischer Turm: Schaft verjuengt sich in Absaetzen, an jeder Galerie Wehrgang mit Zinnen,
    am Fuss Strebepfeiler, oben Dach nach typ. Gibt die Spitzenhoehe zurueck."""
    cx, cy = c
    sockel(b, cx, cy, r0, n, rot)
    z, r = -6.0, r0
    for zg in galerien:
        re = r * 0.93
        schaft(b, lr, cx, cy, r, re, z, zg, n, rot, ab=ab, fw=2.4, fh=8.0)
        krone(b, cx, cy, re, zg, n, rot, flare=3.0, h=3.2)
        z, r = zg + 3.2, re * 0.90
    rt = r * 0.96
    schaft(b, lr, cx, cy, r, rt, z, zh, n, rot, ab=ab, fw=2.0, fh=7.0)
    zt = galerien[0] * 0.9
    r_ob = r0 * 0.90
    for k in range(pf):
        ang = -math.pi / 2 + (k - (pf - 1) / 2) * (2.2 / max(1, pf - 1))
        pfeiler(b, cx, cy, r0 * 1.0, r_ob, ang, zt, tief=r0 * 0.38)
    return dach_g(b, lr, cx, cy, rt, zh, n, rot, typ, spitz)


def kopfturm_g(b, lr, c, rs, zh, rh, hh, spitz, n=8, rot=math.pi / 8, pend=6):
    """Der eine umgedrehte Turm: schlanker Schaft, Auskragung, wuchtiger Kopf (1,8-fach), lange Haengekegel darunter."""
    cx, cy = c
    sockel(b, cx, cy, rs, n, rot)
    schaft(b, lr, cx, cy, rs, rs, -6.0, zh, n, rot, ab=18.0)
    turm(b, cx, cy, rs, zh, zh + 12, n, rot, r1=rh)
    sims(b, cx, cy, rs * 1.05, zh + 0.5, n, rot, out=0.6, h=0.8)
    sims(b, cx, cy, rh, zh + 12, n, rot, out=0.8, h=1.0)
    zb = zh + 13.0
    turm(b, cx, cy, rh, zh + 12, zb + hh, n, rot)
    for i in range(3):
        zf = zb + 2.5 + i * 9.0
        if zf + 7.0 < zb + hh - 1:
            fenster_turm(b, cx, cy, rh, zf, n, rot, 2.2, 6.5, sides=list(range(i % 2, n, 2)), lit_rng=lr)
    sims(b, cx, cy, rh, zb + hh * 0.5 + 3, n, rot, out=0.7, h=0.8)
    rp = max(2.0, (rh - rs) * 0.45)
    rc = (rs + rh) / 2 * 0.95
    for k in range(pend):
        ang = rot + 2 * math.pi * (k + 0.5) / pend + 0.2
        haenge(b, cx + rc * math.cos(ang), cy + rc * math.sin(ang), zh + 6.0, rp, rp * 9.0, 6, rot)
    top = krone(b, cx, cy, rh, zb + hh, n, rot, flare=1.6, h=3.4)
    r2 = rh * 0.62
    turm(b, cx, cy, r2, top - 0.1, top + 8.0, n, rot)
    fenster_turm(b, cx, cy, r2, top + 1.5, n, rot, 1.6, 5.0, sides=range(0, n, 2), lit_rng=lr)
    spitze_g(b, cx, cy, r2, top + 8.0, spitz, n, rot, eave=1.4, krab=0.7)
    return top + 8.0 + spitz


# --- Bruecke --------------------------------------------------------------------------------------------------------

def bruecke6(b, lr, p, q, rp, rq, z, breite=7.4, sagf=0.22, dicke=4.4, ph=2.8, kegel=(4.6, 26.0)):
    """Dicke, offene Spitzbogenbruecke mit hoher Bruestung und zwei grossen Laternen (lesbar auch in der Kapsel)."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    A = (q - p).normalized()
    E = Vector((-A.y, A.x, 0))
    s0 = rp * 0.70
    L = (q - p).length - s0 - rq * 0.70
    P0 = p + A * s0
    O = P0 - E * (breite / 2)
    ang = math.atan2(A.y, A.x)
    sag = max(9.0, sagf * L)
    zs = z - dicke - sag
    arch = spitzbogen(0.0, L, zs, rfac=1.0, n=10)
    hb = bogenhoehe(L, 1.0)
    arch = [(a, zs + (zz - zs) * (sag / hb)) for a, zz in arch]
    prisma(b, [(0, z), (L, z)] + arch, O, A, E, breite)
    for tw, sgn, rt in ((p, 1, rp), (q, -1, rq)):
        c = tw + A * (sgn * rt * 0.78)
        haenge(b, c.x, c.y, zs + 2.5, kegel[0], kegel[1], 6, 0.3)
    for off in (0.0, breite - 1.1):
        prisma(b, [(0, z), (L, z), (L, z + ph), (0, z + ph)], O + E * off, A, E, 1.1)
    xs = np.array([a for a, _ in arch])
    zz = np.array([c for _, c in arch])
    o = np.argsort(xs)
    zl = float(np.interp(L * 0.5, xs[o], zz[o]))
    cc = P0 + A * (L * 0.5)
    box(b, cc.x - 1.4, cc.x + 1.4, cc.y - 1.4, cc.y + 1.4, zl - 4.4, zl - 0.8, "licht2", rot=ang, piv=(cc.x, cc.y))
    cd = cc + E * (breite / 2 - 0.55)
    box(b, cd.x - 0.9, cd.x + 0.9, cd.y - 0.9, cd.y + 0.9, z + ph, z + ph + 2.8, "licht2", rot=ang, piv=(cd.x, cd.y))


# --- Entwurf --------------------------------------------------------------------------------------------------------

def unterbau(b, lr):
    """Halle mit Rosette, Strebepfeilern und Fassadentuermen sowie zwei Seitenbauten (wie in d und f)."""
    hx0, hx1, hy0, hy1 = -10, 10, 4, 46
    box(b, hx0, hx1, hy0, hy1, -6, 30)
    satteldach(b, hx0, hx1, hy0, hy1, 30, 23, axis="y", ueber=1.6, kamm=True)
    for x, h in ((-5.4, 16.0), (0.0, 20.0), (5.4, 16.0)):
        fenster(b, Vector((x, hy0, 8.0)), N_VORN, 3.0, h, mat="licht", rahmen=0.55)
    rosette(b, Vector((0, hy0, 36.8)), N_VORN, 4.5)
    ys = [9.0, 18.0, 27.0, 36.0, 45.0]
    for sx in (-1, 1):
        for i in range(4):
            ym = (ys[i] + ys[i + 1]) / 2
            fenster(b, Vector((sx * 10.0, ym, 9.0)), Vector((sx, 0, 0)), 2.8, 15.0, mat="licht" if lr.random() < 0.8 else "glas",
                    rahmen=0.5)
        for y in ys:
            px = sx * 17.0
            box(b, px - 1.5, px + 1.5, y - 1.6, y + 1.6, -30, 36)
            sims(b, px, y, 2.1, 20, 4, math.pi / 4, out=0.4, h=0.7)
            spitze(b, px, y, 1.7, 36, 11, 4, math.pi / 4, eave=0.5, rib=False)
            prof = [(0, 33.0), (5.5, 29.2), (5.5, 26.0), (4.1, 27.0), (2.8, 28.6), (1.4, 30.5), (0, 31.9)]
            prisma(b, prof, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
            prof2 = [(0, 21.0), (5.5, 17.4), (5.5, 14.4), (4.1, 15.3), (2.8, 16.8), (1.4, 18.6), (0, 19.9)]
            prisma(b, prof2, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
    box(b, -32, -16, -14, 4, -6, 19)
    satteldach(b, -32, -16, -14, 4, 19, 12, axis="x")
    for x in (-27, -21):
        fenster(b, Vector((x, -14, 8)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")
    box(b, 16, 30, -12, 6, -6, 21)
    satteldach(b, 16, 30, -12, 6, 21, 10, axis="y")
    for x in (20, 26):
        fenster(b, Vector((x, -12, 9)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")
    for sx in (-1, 1):
        cx, cy = sx * 12.4, 3.0
        sockel(b, cx, cy, 3.4, 6, math.pi / 6)
        schaft(b, lr, cx, cy, 3.4, 3.0, -6, 78, 6, math.pi / 6, ab=16.0, fw=1.0, fh=5.0)
        spitze_g(b, cx, cy, 3.0, 78, 28, 6, math.pi / 6, eave=0.9, krab=0.5, fialen=False)


def entwurf_g(b, g, lr):
    se.kulisse(b, g, lr, TOR_X, VORFELS)
    unterbau(b, lr)

    # --- Tuerme: verschiedene Grundrisse und Daecher; Hoehenstufen wie in F (aussen niedrig, innen hoch)
    IN = (-80.0, 8.0)        # umgedrehter Turm, frei links aussen
    N1 = (-56.0, 40.0)       # 12-Eck, Helm mit Wimpergen
    B3 = (-14.0, 104.0)      # 8-Eck, steiler Kegel
    B2 = (36.0, 110.0)       # 6-Eck, Helm mit Wimpergen
    B4 = (58.0, 92.0)        # 4-Eck, Stufendach
    N4 = (68.0, 6.0)         # 6-Eck, Stufendach, aussen rechts
    N3 = (34.0, 36.0)        # Uhrturm, 12-Eck

    kopfturm_g(b, lr, IN, 4.6, 108.0, 8.6, 24.0, 34.0)
    gotturm(b, lr, N1, 10.0, 150.0, 12, math.pi / 12, "helm", 42.0, (84.0,), pf=4)
    gotturm(b, lr, B3, 11.5, 196.0, 8, math.pi / 8, "kegel", 44.0, (70.0, 140.0), pf=5)
    gotturm(b, lr, B2, 11.0, 202.0, 6, math.pi / 6, "helm", 42.0, (68.0, 142.0), pf=5)
    gotturm(b, lr, B4, 9.4, 134.0, 4, math.pi / 4, "stufen", 30.0, (72.0,), pf=3)
    gotturm(b, lr, N4, 9.6, 108.0, 6, math.pi / 6, "stufen", 26.0, (58.0,), pf=3)
    gotturm(b, lr, N3, 10.0, 92.0, 12, math.pi / 12, "helm", 30.0, (46.0,), pf=0)
    rosette(b, Vector((N3[0], N3[1] - 6.7 - 0.05, 72.0)), N_VORN, 2.8)

    # --- Palasbloecke mit Quergiebeln und Dachreitern
    palas_g(b, lr, -34, -8, 52, 78, 60, 24, axis="x", reihen=3)
    palas_g(b, lr, 6, 40, 58, 82, 62, 20, axis="y", reihen=3)
    palas_g(b, lr, -66, -42, 58, 88, 52, 18, axis="y", reihen=2)
    palas_g(b, lr, 42, 68, 52, 76, 56, 18, axis="x", reihen=2)
    palas_g(b, lr, -34, -14, 14, 36, 46, 17, axis="y", reihen=2)
    palas(b, lr, 62, 80, 0, 24, 34, 12, axis="y", reihen=1)

    # --- Erker, Treppenturm, Strebebogen (Bloecke zu Tuermen)
    front = -math.pi / 2
    for (c, r, z, o) in ((B3, 8.0, 100, 0.5), (B2, 8.0, 96, -0.5), (N1, 7.4, 60, -0.5)):
        erker(b, lr, c[0], c[1], r, z, front + o * 1.2)
    erker(b, lr, N3[0], N3[1], 9.0, 52, front - 0.6, w=2.8, h=6.5, roof=9.0, kegel=14.0)
    treppenturm(b, lr, N1[0], N1[1], 7.4, 28, 74, front + 1.1)
    strebebogen(b, (-8.0, 66.0), (-21.5, 78.0), 46.0, 62.0)
    strebebogen(b, (42.0, 64.0), (46.0, 84.0), 50.0, 70.0)
    strebebogen(b, (30.0, 82.0), (33.0, 100.0), 54.0, 84.0, breite=2.6)
    strebebogen(b, (-14.0, 78.0), (-14.0, 96.0), 56.0, 84.0, breite=2.6)
    strebebogen(b, (-34.0, 30.0), (-44.0, 34.0), 40.0, 64.0, breite=2.6)
    strebebogen(b, (58.0, 76.0), (58.0, 86.0), 50.0, 74.0, breite=2.6)

    # --- zwei dicke, offene Bruecken
    bruecke6(b, lr, B3, B2, 6.2, 6.2, 118.0)
    bruecke6(b, lr, N1, B3, 5.8, 6.5, 96.0)

    se.ruine(b, 74.0, 28.0, 7.0, 7, 60, lr)
    dimmen(b, anteil=0.30)
