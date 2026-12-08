"""Zwei Silhouetten fuer das Key-Art-Schloss (Issue #939). Baut auf schloss_bau.py auf.

a "Dornenkrone"  - hohe Halle mit Rosette und Strebebogen, gebogene Dornen, Nadelturm links, breiter Mondturm rechts.
b "Treppenburg"  - Tuerme steigen von links nach rechts als Treppe zu einem Krallenturm; Viadukt nach vorn rechts.
"""

import math
import random

import numpy as np
from mathutils import Vector

from schloss_bau import (UP, Bau, Gelaende, arkade_wand, band, bogenhoehe, box, dorn, fenster, fenster_turm, finale, krone,
                         lanzett, mauer, prisma, ring, rosette, rotz, satteldach, sims, spitzbogen, spitze, turm, zinnen)

N_VORN = Vector((0, -1, 0))


def gelaende(entwurf):
    if entwurf == "a":
        return Gelaende(vorfels=[(-50.0, -140.0, 15.0, -6.0)])
    return Gelaende(vorfels=[(52.0, -140.0, 15.0, -6.0)])


# --- gemeinsame Teile ------------------------------------------------------------------------------------------------

def reihen(b, cx, cy, r, n, rot, zs, w, h, lr, dunkel=0.35, sides=None):
    for z in zs:
        fenster_turm(b, cx, cy, r, z, n, rot, w, h, sides=sides, lit_rng=lr if dunkel else None)


def wehrturm(b, cx, cy, r, z0, zt, sp, lr, n=8, rot=math.pi / 8, fz=(), fw=1.3, fh=5.0, eave=1.5):
    turm(b, cx, cy, r, z0, zt, n, rot)
    z = z0 + 12
    while z < zt - 6:
        sims(b, cx, cy, r, z, n, rot, out=0.45, h=0.7)
        z += 11
    reihen(b, cx, cy, r, n, rot, fz, fw, fh, lr)
    spitze(b, cx, cy, r, zt, sp, n, rot, eave=eave)


def kronturm(b, cx, cy, r, z0, zt, lr, n=8, rot=math.pi / 8, fz=(), fw=1.8, fh=6.5):
    turm(b, cx, cy, r, z0, zt, n, rot)
    z = z0 + 14
    while z < zt - 5:
        sims(b, cx, cy, r, z, n, rot, out=0.55, h=0.8)
        z += 13
    reihen(b, cx, cy, r, n, rot, fz, fw, fh, lr)
    return krone(b, cx, cy, r, zt, n, rot)


def tor(b, g, lr, tx, ty=-36.0):
    """Torhaus im Unterbau: zwei Rundtuerme, Mittelblock, Portal mit Licht."""
    for dx in (-6.0, 6.0):
        turm(b, tx + dx, ty, 5.6, -2.0, 30.0, 8, math.pi / 8)
        sims(b, tx + dx, ty, 5.6, 14, 8, math.pi / 8)
        sims(b, tx + dx, ty, 5.6, 26, 8, math.pi / 8)
        reihen(b, tx + dx, ty, 5.6, 8, math.pi / 8, (18,), 1.3, 5.5, lr)
        top = krone(b, tx + dx, ty, 5.6, 30.0, 8, math.pi / 8)
        turm(b, tx + dx, ty, 3.8, top - 0.1, top + 8, 8, math.pi / 8)
        reihen(b, tx + dx, ty, 3.8, 8, math.pi / 8, (top + 1.5,), 1.2, 4.5, lr)
        spitze(b, tx + dx, ty, 3.8, top + 8, 22, 8, math.pi / 8, eave=1.3)
    box(b, tx - 6, tx + 6, ty - 3, ty + 3, -2.0, 22.0)
    krone(b, tx, ty, 0.1, 0, 4, 0, merlons=False, floor=False) if False else None
    zinnen(b, [Vector((tx - 6, ty - 3, 0)), Vector((tx + 6, ty - 3, 0)), Vector((tx + 6, ty + 3, 0)),
               Vector((tx - 6, ty + 3, 0))][::1], 22.0, h=1.6, step=2.8, thick=0.9, inward=(tx, ty, 22))
    P = Vector((tx, ty - 3.0, 0.0))
    b.face("rahmen", [P + Vector((u, -0.03, v)) for u, v in lanzett(7.4, 14.5)], out=N_VORN, scale=4.0)
    b.face("schatten", [P + Vector((u, -0.10, v)) for u, v in lanzett(6.0, 13.2)], out=N_VORN)
    fenster(b, Vector((tx, ty - 3.1, 0.2)), N_VORN, 3.4, 8.0, mat="licht", rahmen=0.3)
    for k in (-1, 1):
        fenster(b, Vector((tx + k * 4.4, ty - 3.1, 14)), N_VORN, 1.4, 5.0, mat="licht", rahmen=0.3)


def viadukt(b, g, a, e, za, ze, breite=7.0, spannen=5, lr=None):
    """Bruecke von a nach e (x, y); Deckhoehe linear von za nach ze. Spitzbogen, Pfeiler bis auf den Fels."""
    a, e = Vector((a[0], a[1], 0)), Vector((e[0], e[1], 0))
    L = (e - a).length
    A = (e - a).normalized()
    E = Vector((-A.y, A.x, 0))
    ang = math.atan2(A.y, A.x)
    pf = 5.6
    sl = (ze - za) / L
    zdeck = lambda s: za + sl * s
    O = a - E * (breite / 2)
    st = [L * i / spannen for i in range(spannen + 1)]
    for i in range(spannen):
        a0, a1 = st[i] + (0 if i == 0 else pf / 2), st[i + 1] - (0 if i == spannen - 1 else pf / 2)
        w = a1 - a0
        hb = bogenhoehe(w)
        zb = zdeck((a0 + a1) / 2) - 2.8
        zs = zb - hb
        arch = spitzbogen(a0, a1, zs)
        prof = [(a0, zdeck(a0)), (a1, zdeck(a1))] + arch
        # untere Kante der Spandrille an den Pfeilern: Bogenansatz
        prisma(b, prof, O, A, E, breite)
    # Deckplatte (Fahrbahn) als Streifen
    for sg in (-1, 1):                                    # Bruestung
        Ob = a + E * (sg * (breite / 2 - 0.45)) - E * 0.45
        prisma(b, [(0, zdeck(0)), (L, zdeck(L)), (L, zdeck(L) + 1.4), (0, zdeck(0) + 1.4)], Ob, A, E, 0.9)
        s = 4.0
        while s < L - 2:
            c = a + A * s + E * (sg * (breite / 2 - 0.45))
            zz = zdeck(s) + 1.4
            box(b, c.x - 0.5, c.x + 0.5, c.y - 0.5, c.y + 0.5, zz - 1.4, zz + 1.2, rot=ang, piv=(c.x, c.y))
            box(b, c.x - 0.4, c.x + 0.4, c.y - 0.4, c.y + 0.4, zz + 1.2, zz + 2.1, "licht2", rot=ang, piv=(c.x, c.y))
            s += 11.0
    # Pfeiler
    for i in range(1, spannen):
        s = st[i]
        c = a + A * s
        zs_ = zdeck(s) - 2.8 - bogenhoehe(st[1] - pf) - 0.0
        base = min(float(g.z(c.x + dx, c.y + dy)) for dx in (-4, 0, 4) for dy in (-4, 0, 4)) - 4.0
        top = zs_ + 0.4
        # Pfeiler als verjuengter Stumpf; zwei Stufen
        for (hw, z0_, z1_) in ((pf / 2 + 1.3, base, base + (top - base) * 0.35), (pf / 2 + 0.5, base + (top - base) * 0.35 - 0.1, top)):
            box(b, c.x - hw, c.x + hw, c.y - (breite / 2 + 0.5) * 0.9, c.y + (breite / 2 + 0.5) * 0.9, z0_, z1_, rot=ang - math.pi / 2 * 0 + 0, piv=(c.x, c.y)) if False else _pfeiler(b, c, ang, hw, breite, z0_, z1_)
        _pfeiler(b, c, ang, pf / 2 + 0.9, breite, top - 1.4, top + 0.8)
    return a, e, L, A


def _pfeiler(b, c, ang, hw, breite, z0, z1):
    hd = (breite / 2 + 0.4)
    pts = [Vector((-hw, -hd)), Vector((hw, -hd)), Vector((hw, hd)), Vector((-hw, hd))]
    cs = math.cos(ang)
    sn = math.sin(ang)
    P = [Vector((c.x + p.x * cs - p.y * sn, c.y + p.x * sn + p.y * cs)) for p in pts]
    lo = [Vector((p.x, p.y, z0)) for p in P]
    hi = [Vector((p.x, p.y, z1)) for p in P]
    ctr = Vector((c.x, c.y, (z0 + z1) / 2))
    for i in range(4):
        j = (i + 1) % 4
        b.face("stein", [lo[i], lo[j], hi[j], hi[i]], ctr=ctr)
    b.face("stein", hi, ctr=ctr)


def barbakane(b, g, lr, cx, cy, zb, zu, richtung):
    """Rundturm auf der Felsnadel am Ende des Viadukts."""
    turm(b, cx, cy, 6.5, zb - 10, zb + 22, 8, math.pi / 8)
    for z in (zb + 6, zb + 17):
        sims(b, cx, cy, 6.5, z, 8, math.pi / 8)
    reihen(b, cx, cy, 6.5, 8, math.pi / 8, (zb + 10,), 1.3, 5.0, lr)
    top = krone(b, cx, cy, 6.5, zb + 22, 8, math.pi / 8)
    turm(b, cx, cy, 4.2, top - 0.1, top + 7, 8, math.pi / 8)
    reihen(b, cx, cy, 4.2, 8, math.pi / 8, (top + 1.2,), 1.2, 4.2, lr)
    spitze(b, cx, cy, 4.2, top + 7, 20, 8, math.pi / 8, eave=1.3)
    N = Vector(richtung).normalized()
    P = Vector((cx, cy, zu)) + N * 6.0
    T = Vector((-N.y, N.x, 0))
    pts = lambda off, w, h: [P + T * u + UP * v + N * off for u, v in lanzett(w, h)]
    b.face("rahmen", pts(0.04, 4.8, 8.8), out=N, scale=4.0)
    b.face("schatten", pts(0.10, 3.6, 7.6), out=N)
    b.face("licht", pts(0.14, 1.8, 4.6), out=N)


def kulisse(b, g, lr, tx, vorfels, za=0.8):
    """Alles, was beide Entwuerfe teilen: Unterbau, Mauern, Hof, Eckturme, Tor, Viadukt, Barbakane."""
    arkade_wand(b, -52, 64, -38, -18, -50, 0, 12, g, licht_rng=lr)
    # Hof
    b.face("stein", [Vector((-52, -38, 0.1)), Vector((64, -38, 0.1)), Vector((64, 50, 0.1)), Vector((-52, 50, 0.1))], out=UP, scale=8.0)
    mauer(b, (-52, -36.5), (64, -36.5), -1.0, 7.0, 3.0)
    mauer(b, (-52, -36.5), (-52, 50), -30.0, 7.0, 3.0)
    mauer(b, (64, -36.5), (64, 50), -30.0, 7.0, 3.0)
    mauer(b, (-52, 50), (64, 50), -30.0, 7.0, 3.0)
    for (cx, cy, z0, zt, sp) in ((-50, -34.5, -50, 24, 18), (62, -34.5, -50, 24, 18), (-50, 48, -34, 20, 16), (62, 48, -34, 20, 16)):
        wehrturm(b, cx, cy, 5.4, z0, zt, sp, lr, fz=(8, 16), fw=1.3, fh=5.0)
    for x in (-27, 40, -8 if tx > 0 else 24):
        pass
    for x in (-30.0, 38.0):
        if abs(x - tx) > 14:
            wehrturm(b, x, -36.5, 4.0, -3.0, 17, 14, lr, n=6, rot=math.pi / 6, fz=(8,), fw=1.2, fh=4.6)
    tor(b, g, lr, tx)
    # Viadukt zur Felsnadel
    vx, vy, vr, vh = vorfels
    start = (tx, -39.5)
    ende = (vx + (6.5 + 0.5) * 0 + (0.0), vy)
    d = (Vector((vx, vy, 0)) - Vector((start[0], start[1], 0))).normalized()
    ende = (vx - d.x * 6.0, vy - d.y * 6.0)
    zu = vh + 2.0
    viadukt(b, g, start, ende, za, zu - 1.0, lr=lr)
    barbakane(b, g, lr, vx, vy, vh, zu - 1.0, (-d.x, -d.y, 0))


# --- Entwurf a: Dornenkrone ------------------------------------------------------------------------------------------

def entwurf_a(b, g, lr):
    kulisse(b, g, lr, 14.0, (-50.0, -140.0, 15.0, -6.0))
    # Halle, Fassade zum Betrachter
    hx0, hx1, hy0, hy1 = -10, 10, 4, 46
    box(b, hx0, hx1, hy0, hy1, -6, 30)
    for z in (6, 18, 29.2):
        pass
    satteldach(b, hx0, hx1, hy0, hy1, 30, 23, axis="y", ueber=1.6, kamm=True)
    for x, h in ((-5.4, 16.0), (0.0, 20.0), (5.4, 16.0)):
        fenster(b, Vector((x, hy0, 8.0)), N_VORN, 3.0, h, mat="licht", rahmen=0.55)
    rosette(b, Vector((0, hy0, 36.8)), N_VORN, 4.5)
    # Dornen an den Giebelfuessen und Spitzendorn
    for sx in (-1, 1):
        dorn(b, (sx * 10.8, hy0 + 1.2, 28.0), (sx, 0, 0), 46.0, bog=0.38, r0=2.1, n=6)
        dorn(b, (sx * 10.8, hy1 - 1.2, 28.0), (sx, 0, 0), 38.0, bog=0.45, r0=1.7, n=6)
    finale(b, 0, hy0 + 0.4, 52.0, 9.0, r=0.6)
    # Seitenfenster und Strebebogen
    ys = [9.0, 18.0, 27.0, 36.0, 45.0]
    for sx in (-1, 1):
        for i in range(4):
            ym = (ys[i] + ys[i + 1]) / 2
            fenster(b, Vector((sx * 10.0, ym, 9.0)), Vector((sx, 0, 0)), 2.8, 15.0, mat="licht" if lr.random() < 0.8 else "glas", rahmen=0.5)
        for y in ys:
            px = sx * 17.0
            box(b, px - 1.5, px + 1.5, y - 1.6, y + 1.6, -30, 36)
            sims(b, px, y, 2.1, 20, 4, math.pi / 4, out=0.4, h=0.7)
            spitze(b, px, y, 1.7, 36, 11, 4, math.pi / 4, eave=0.5, rib=False)
            prof = [(0, 33.0), (5.5, 29.2), (5.5, 26.0), (4.1, 27.0), (2.8, 28.6), (1.4, 30.5), (0, 31.9)]
            prisma(b, prof, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
            prof2 = [(0, 21.0), (5.5, 17.4), (5.5, 14.4), (4.1, 15.3), (2.8, 16.8), (1.4, 18.6), (0, 19.9)]
            prisma(b, prof2, (sx * 10.0, y - 0.6, 0), (sx, 0, 0), (0, 1, 0), 1.2)
    # Fassadentuerme
    for sx in (-1, 1):
        cx = sx * 12.2
        turm(b, cx, 3.0, 3.4, -6, 46, 6, math.pi / 6)
        for z in (14, 28, 40):
            sims(b, cx, 3.0, 3.4, z, 6, math.pi / 6, out=0.4, h=0.7)
        reihen(b, cx, 3.0, 3.4, 6, math.pi / 6, (16, 30), 1.0, 5.0, lr)
        spitze(b, cx, 3.0, 3.4, 46, 26, 6, math.pi / 6, eave=0.9)
    # Nadelturm links
    nx, ny = -35.0, 20.0
    turm(b, nx, ny, 8.0, -6, 51, 8, math.pi / 8)
    for z in (16, 30, 44):
        sims(b, nx, ny, 8.0, z, 8, math.pi / 8, out=0.6, h=0.9)
    reihen(b, nx, ny, 8.0, 8, math.pi / 8, (21, 36), 1.8, 7.0, lr)
    t1 = krone(b, nx, ny, 8.0, 51, 8, math.pi / 8)
    turm(b, nx, ny, 5.6, t1 - 0.1, 84, 8, math.pi / 8)
    for z in (64, 76):
        sims(b, nx, ny, 5.6, z, 8, math.pi / 8, out=0.45, h=0.7)
    reihen(b, nx, ny, 5.6, 8, math.pi / 8, (58, 69), 1.4, 6.0, lr)
    t2 = krone(b, nx, ny, 5.6, 84, 8, math.pi / 8)
    turm(b, nx, ny, 4.1, t2 - 0.1, t2 + 10, 8, math.pi / 8)
    reihen(b, nx, ny, 4.1, 8, math.pi / 8, (t2 + 1.5,), 2.2, 7.0, lr)
    for k in range(4):
        ang = math.pi / 4 + k * math.pi / 2
        spitze(b, nx + 5.9 * math.cos(ang), ny + 5.9 * math.sin(ang), 1.0, t2 - 0.1, 12, 4, math.pi / 4, eave=0.35, rib=False)
    spitze(b, nx, ny, 4.1, t2 + 10, 36, 8, math.pi / 8, eave=1.1)
    # Mondturm rechts
    mx, my = 36.0, 24.0
    turm(b, mx, my, 11.0, -6, 46, 12, math.pi / 12)
    for z in (14, 28, 42):
        sims(b, mx, my, 11.0, z, 12, math.pi / 12, out=0.6, h=0.9)
    reihen(b, mx, my, 11.0, 12, math.pi / 12, (19, 33), 2.0, 8.0, lr)
    t3 = krone(b, mx, my, 11.0, 46, 12, math.pi / 12, flare=1.5, h=3.6)
    turm(b, mx, my, 7.0, t3 - 0.1, t3 + 13, 12, math.pi / 12)
    reihen(b, mx, my, 7.0, 12, math.pi / 12, (t3 + 3,), 1.6, 6.5, lr)
    sims(b, mx, my, 7.0, t3 + 9, 12, math.pi / 12, out=0.5)
    spitze(b, mx, my, 7.0, t3 + 13, 30, 12, math.pi / 12, eave=1.5)
    for k in range(5):
        ang = math.pi / 12 + k * 2 * math.pi / 5 + 0.3
        c = Vector((mx + 11.7 * math.cos(ang), my + 11.7 * math.sin(ang), t3))
        dorn(b, c, (math.cos(ang), math.sin(ang), 0), 25.0, bog=0.75, r0=1.9, n=5)
    # Wohnbauten links und rechts der Fassade
    box(b, -32, -16, -14, 4, -6, 19)
    satteldach(b, -32, -16, -14, 4, 19, 12, axis="x")
    for x in (-27, -21):
        fenster(b, Vector((x, -14, 8)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")
    box(b, 16, 30, -12, 6, -6, 21)
    satteldach(b, 16, 30, -12, 6, 21, 10, axis="y")
    for x in (20, 26):
        fenster(b, Vector((x, -12, 9)), N_VORN, 1.6, 6.0, mat="licht" if lr.random() < 0.6 else "glas")
    # Ruine rechts
    ruine(b, 61.0, 16.0, 7.0, 7, 46, lr)


def ruine(b, cx, cy, r, n, ztop, lr, rot=0.3):
    """Gebrochener Turm: Mantel mit zackiger Oberkante, innere Wand, Fensteroeffnungen."""
    rr = random.Random(21)
    za = -6.0
    ro = ring(cx, cy, r, 0, n, rot)
    ri = ring(cx, cy, r - 2.0, 0, n, rot)
    zt = [ztop + rr.uniform(-9, 5) for _ in range(n)]
    zti = [zt[i] - rr.uniform(3, 9) for i in range(n)]
    for i in range(n):
        j = (i + 1) % n
        a, c = ro[i], ro[j]
        ctr = (cx, cy, None)
        b.face("stein", [Vector((a.x, a.y, za)), Vector((c.x, c.y, za)), Vector((c.x, c.y, zt[j])), Vector((a.x, a.y, zt[i]))], ctr=ctr)
        a2, c2 = ri[i], ri[j]
        b.face("stein", [Vector((a2.x, a2.y, za)), Vector((c2.x, c2.y, za)), Vector((c2.x, c2.y, zti[j])), Vector((a2.x, a2.y, zti[i]))],
               ctr=(cx, cy, None)) if False else None
        # Innenwand: Normale zur Achse hin
        ptsI = [Vector((a2.x, a2.y, za)), Vector((c2.x, c2.y, za)), Vector((c2.x, c2.y, zti[j])), Vector((a2.x, a2.y, zti[i]))]
        mid = sum(ptsI, Vector()) / 4
        b.face("stein", ptsI, out=Vector((cx - mid.x, cy - mid.y, 0)))
        # Bruchflaeche oben (Kappe)
        b.face("stein", [Vector((a.x, a.y, zt[i])), Vector((c.x, c.y, zt[j])), Vector((c2.x, c2.y, zti[j])), Vector((a2.x, a2.y, zti[i]))],
               out=UP)
    for i in (0, 2, 4):
        a = rot + 2 * math.pi * (i + 0.5) / n
        Nn = Vector((math.cos(a), math.sin(a), 0))
        P = Vector((cx, cy, 0)) + Nn * r * math.cos(math.pi / n)
        fenster(b, Vector((P.x, P.y, 14 + 8 * (i % 3))), Nn, 2.0, 7.0, mat="glas")
    sims(b, cx, cy, r, 18, n, rot, out=0.5)
    sims(b, cx, cy, r, 32, n, rot, out=0.5)


# --- Entwurf b: Treppenburg ------------------------------------------------------------------------------------------

def entwurf_b(b, g, lr):
    kulisse(b, g, lr, -14.0, (52.0, -140.0, 15.0, -6.0))
    # Stufe 1: Gebaeude links
    box(b, -44, -22, -6, 20, -6, 24)
    satteldach(b, -44, -22, -6, 20, 24, 14, axis="x")
    for x in (-39, -33, -27):
        fenster(b, Vector((x, -6, 8)), N_VORN, 1.8, 7.5, mat="licht" if lr.random() < 0.7 else "glas")
    kronturm_spitz(b, lr, -48.0, 4.0, 7.5, 40, 22, fz=(18, 30), dornen=True)
    # Stufe 2: Halle
    box(b, -18, 6, -2, 30, -6, 36)
    satteldach(b, -18, 6, -2, 30, 36, 16, axis="x")
    for x in (-13, -8, -3, 2):
        fenster(b, Vector((x, -2, 9)), N_VORN, 2.2, 16.0, mat="licht" if lr.random() < 0.8 else "glas", rahmen=0.5)
    rosette(b, Vector((6.0, 14, 41.0)), Vector((1, 0, 0)), 3.8)
    # Turm 2
    kronturm_spitz(b, lr, -8.0, 34.0, 8.0, 62, 28, fz=(22, 38, 52), n=6, rot=math.pi / 6, dornen=True)
    # Stufe 3: grosser Palas
    box(b, 8, 30, 4, 30, -6, 46)
    satteldach(b, 8, 30, 4, 30, 46, 20, axis="y")
    for x in (12.5, 19, 25.5):
        fenster(b, Vector((x, 4, 10)), N_VORN, 2.8, 24.0 if x == 19 else 18.0, mat="licht", rahmen=0.55)
    rosette(b, Vector((19.0, 4, 52.0)), N_VORN, 3.6)
    # Turm 3
    kronturm_spitz(b, lr, 16.0, 38.0, 8.5, 74, 32, fz=(22, 38, 52, 64))
    # Krallenturm ganz rechts
    cx, cy = 42.0, 26.0
    turm(b, cx, cy, 9.0, -6, 70, 8, math.pi / 8)
    for z in (14, 28, 42, 56, 68):
        sims(b, cx, cy, 9.0, z, 8, math.pi / 8, out=0.6, h=0.9)
    reihen(b, cx, cy, 9.0, 8, math.pi / 8, (20, 35, 50, 59), 2.0, 7.0, lr)
    t1 = krone(b, cx, cy, 9.0, 70, 8, math.pi / 8)
    turm(b, cx, cy, 6.2, t1 - 0.1, 104, 8, math.pi / 8)
    for z in (84, 96):
        sims(b, cx, cy, 6.2, z, 8, math.pi / 8, out=0.5)
    reihen(b, cx, cy, 6.2, 8, math.pi / 8, (78, 89), 1.5, 6.0, lr)
    t2 = krone(b, cx, cy, 6.2, 104, 8, math.pi / 8)
    turm(b, cx, cy, 4.2, t2 - 0.1, t2 + 10, 8, math.pi / 8)
    reihen(b, cx, cy, 4.2, 8, math.pi / 8, (t2 + 1.5,), 2.2, 7.0, lr)
    spitze(b, cx, cy, 4.2, t2 + 10, 38, 8, math.pi / 8, eave=1.1)
    for k in range(4):                                   # Krallen
        ang = math.pi / 4 + k * math.pi / 2
        c = Vector((cx + 6.9 * math.cos(ang), cy + 6.9 * math.sin(ang), t2))
        dorn(b, c, (math.cos(ang), math.sin(ang), 0), 36.0, bog=0.8, r0=2.1, n=6)
    # Ruine am rechten Rand
    ruine(b, 60.0, 8.0, 6.5, 7, 40, lr)
    # Wohnbau rechts vorn
    box(b, 24, 54, -14, 6, -6, 22)
    satteldach(b, 24, 54, -14, 6, 22, 10, axis="x")
    for x in (29, 35, 41, 47):
        fenster(b, Vector((x, -14, 9)), N_VORN, 1.8, 6.5, mat="licht" if lr.random() < 0.6 else "glas")


def kronturm_spitz(b, lr, cx, cy, r, zt, sp, fz=(), n=8, rot=math.pi / 8, dornen=False):
    turm(b, cx, cy, r, -6, zt, n, rot)
    z = 12
    while z < zt - 6:
        sims(b, cx, cy, r, z, n, rot, out=0.5, h=0.8)
        z += 13
    reihen(b, cx, cy, r, n, rot, fz, 1.6, 6.0, lr)
    t = krone(b, cx, cy, r, zt, n, rot)
    turm(b, cx, cy, r * 0.65, t - 0.1, t + 8, n, rot)
    if dornen:
        for k in range(3):
            ang = rot + 0.5 + k * 2 * math.pi / 3
            c = Vector((cx + r * 0.42 * math.cos(ang), cy + r * 0.42 * math.sin(ang), t + 7.5))
            dorn(b, c, (math.cos(ang), math.sin(ang), 0), sp * 1.1, bog=0.5, r0=1.7, n=5)
        spitze(b, cx, cy, r * 0.4, t + 7.5, sp * 0.8, n, rot, eave=0.6)
    else:
        spitze(b, cx, cy, r * 0.65, t + 8, sp, n, rot, eave=1.2)
