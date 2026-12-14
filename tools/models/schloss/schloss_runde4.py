"""Runde 4 fuer das Key-Art-Schloss (Issue #939): Entwurf e "Hochburg, gestaffelt und hoch".

Urteil zu Runde 3 (d): Dichte und Tiefe stimmen, aber die Tuerme sind niedriger als in C und die Bruecken sind verschwunden.
Neu gegenueber d:
- Hohe Tuerme wieder deutlich ueber der Masse (Spitzen bei etwa 220 bis 255, Palasbloecke enden bei etwa 70 bis 80).
- Drei breite Bruecken hoch oben, frei vor dem Mond; darunter steht nichts. Die Unterseite der Boegen traegt eine Lampenreihe,
  damit man den Bogen auch in der Kapsel als Lichtform sieht. Eine Bruecke ist ueberdacht und hat eine Fensterreihe.
- Mitte ausgeduennt: drei Palasbloecke entfallen, so entstehen Mondfenster zwischen den Schaeften.
- Zwei kopflastige Trichtertuerme an den Aussenkanten (links und rechts), schmaler Fuss, breiter Kopf.
Alle Bausteine kommen aus schloss_runde3.py.
"""

import math

import numpy as np
from mathutils import Vector

import schloss_entwuerfe as se
from schloss_bau import band, bogenhoehe, box, fenster, prisma, rosette, satteldach, sims, spitzbogen, spitze
from schloss_runde2 import N_VORN, TOR_X, VORFELS, helm_oben, kopfturm, schaft, sockel, trichterturm
from schloss_runde3 import GelaendeD, erker, palas, strebebogen, treppenturm, haenge  # noqa: F401


def bruecke4(b, lr, p, q, rp, rq, z, breite=7.4, dach=False, sagf=0.22, dicke=3.6, kegel=(6.0, 38.0), lampen=11):
    """Breite Spitzbogenbruecke. Auf der Unterseite des Bogens haengt eine Lampenreihe (Lichtform vor dem Mond)."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    A = (q - p).normalized()
    E = Vector((-A.y, A.x, 0))
    s0 = rp * 0.70
    L = (q - p).length - s0 - rq * 0.70
    P0 = p + A * s0
    O = P0 - E * (breite / 2)
    ang = math.atan2(A.y, A.x)
    sag = max(8.0, sagf * L)
    zc = z - dicke
    zs = zc - sag
    arch = spitzbogen(0.0, L, zs, rfac=1.0, n=10)
    hb = bogenhoehe(L, 1.0)
    arch = [(a, zs + (zz - zs) * (sag / hb)) for a, zz in arch]
    prisma(b, [(0, z), (L, z)] + arch, O, A, E, breite)
    for tw, sgn, rt in ((p, 1, rp), (q, -1, rq)):
        c = tw + A * (sgn * rt * 0.78)
        haenge(b, c.x, c.y, zs + 2.5, kegel[0], kegel[1], 6, 0.3)
    # Lampenreihe entlang der Unterseite des Bogens (Mitte der Breite, leicht unter dem Gewoelbe)
    xs = np.array([a for a, _ in arch])
    zz = np.array([c for _, c in arch])
    o = np.argsort(xs)
    xs, zz = xs[o], zz[o]
    for i in range(lampen):
        a = L * (0.06 + 0.88 * i / (lampen - 1))
        zl = float(np.interp(a, xs, zz))
        cc = P0 + A * a
        for sg in (-1, 1):
            c2 = cc + E * (sg * (breite / 2 - 0.5))
            box(b, c2.x - 0.9, c2.x + 0.9, c2.y - 0.9, c2.y + 0.9, zl - 2.4, zl - 0.4, "licht2", rot=ang, piv=(c2.x, c2.y))
    if not dach:
        for off in (0.0, breite - 0.9):
            prisma(b, [(0, z), (L, z), (L, z + 1.8), (0, z + 1.8)], O + E * off, A, E, 0.9)
        for s in np.linspace(L * 0.08, L * 0.92, 9):
            for sg in (1, -1):
                cc = P0 + A * float(s) + E * (sg * (breite / 2 - 0.45))
                box(b, cc.x - 0.6, cc.x + 0.6, cc.y - 0.6, cc.y + 0.6, z + 1.8, z + 3.4, "licht2", rot=ang, piv=(cc.x, cc.y))
    else:
        w = breite + 0.8
        H = 6.4
        prisma(b, [(-w / 2, z), (w / 2, z), (w / 2, z + H), (-w / 2, z + H)], P0, E, A, L)
        prisma(b, [(-w / 2 - 1.1, z + H - 0.2), (w / 2 + 1.1, z + H - 0.2), (0.0, z + H + 4.4)], P0, E, A, L, mat="dach")
        k = max(2, int(L / 6.0))
        for i in range(k):
            c = P0 + A * ((i + 0.5) * L / k)
            for sg in (1, -1):
                N = E * sg
                fenster(b, c + N * (w / 2) + Vector((0, 0, z + 1.2)), N, 1.4, 4.0, mat="licht",
                        rahmen=0.28, sill=False)


def entwurf_e(b, g, lr):
    se.kulisse(b, g, lr, TOR_X, VORFELS)

    # --- mittlere Reihe: Halle mit Rosette und Strebebogen, Wohnbauten (wie d)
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

    # Fassadentuerme neben der Halle: niedrig, damit unter der mittleren Bruecke nichts steht
    for sx in (-1, 1):
        cx, cy = sx * 12.4, 3.0
        sockel(b, cx, cy, 3.4, 6, math.pi / 6)
        schaft(b, lr, cx, cy, 3.4, 3.0, -6, 62, 6, math.pi / 6, ab=16.0, fw=1.0, fh=5.0)
        spitze(b, cx, cy, 3.0, 62, 24, 6, math.pi / 6, eave=0.9)

    # --- Tuerme. Mitte (y 26..42), aussen kopflastige Trichtertuerme, hinten die schlanken Hohen
    N1 = (-40.0, 26.0)
    N6 = (10.0, 42.0)
    N3 = (34.0, 36.0)        # Mondturm (niedrig)
    N5 = (-74.0, 8.0)        # Trichterturm links aussen
    N4 = (66.0, 4.0)         # Trichterturm rechts aussen
    B1 = (-92.0, 72.0)
    B2 = (30.0, 110.0)
    B3 = (-46.0, 112.0)
    B4 = (50.0, 92.0)

    kopfturm(b, lr, N1[0], N1[1], 4.6, 148, 12.5, 26, 48, pend=5)
    kopfturm(b, lr, N6[0], N6[1], 4.4, 128, 10.5, 24, 42, pend=4)
    kopfturm(b, lr, N3[0], N3[1], 8.5, 60, 14.0, 26, 30, n=12, rot=math.pi / 12, pend=6, ab=20.0)
    kopfturm(b, lr, N5[0], N5[1], 3.2, 122, 13.5, 30, 42, pend=8)
    kopfturm(b, lr, N4[0], N4[1], 3.2, 130, 13.5, 30, 42, pend=8)

    schaft(b, lr, B1[0], B1[1], 5.0, 3.8, -6, 196, 8, math.pi / 8, ab=18.0)
    sockel(b, B1[0], B1[1], 5.0)
    helm_oben(b, lr, B1[0], B1[1], 3.8, 196, 44, 8, math.pi / 8)
    schaft(b, lr, B2[0], B2[1], 5.0, 3.6, -6, 206, 8, math.pi / 8, ab=18.0)
    sockel(b, B2[0], B2[1], 5.0)
    helm_oben(b, lr, B2[0], B2[1], 3.6, 206, 42, 8, math.pi / 8)
    kopfturm(b, lr, B3[0], B3[1], 4.8, 134, 12.0, 24, 42, pend=5)
    schaft(b, lr, B4[0], B4[1], 4.8, 3.6, -6, 204, 8, math.pi / 8, ab=18.0)
    sockel(b, B4[0], B4[1], 4.8)
    helm_oben(b, lr, B4[0], B4[1], 3.6, 204, 40, 8, math.pi / 8)

    rosette(b, Vector((N3[0], N3[1] - 14.0 * math.cos(math.pi / 12) - 0.02, 96.0)), N_VORN, 2.6)

    # --- Palasbloecke unten und in der Mitte (die drei in der Mitte der Rueckseite entfallen)
    palas(b, lr, -34, -8, 52, 78, 50, 20, axis="x", reihen=3)
    palas(b, lr, -66, -42, 58, 88, 46, 18, axis="y", reihen=2)
    palas(b, lr, 42, 68, 52, 76, 52, 18, axis="x", reihen=2)
    palas(b, lr, -34, -14, 14, 36, 44, 16, axis="y", reihen=2)
    palas(b, lr, 2, 22, 14, 34, 36, 12, axis="x", reihen=1)       # niedriger Annex hinter der Halle

    # --- Erker und Treppentuermchen (nur unterhalb der Bruecken, damit der Raum darueber frei bleibt)
    front = -math.pi / 2
    for (c, r, zl, offs) in ((N1, 4.6, (44, 82), (-0.55, 0.5)), (N6, 4.4, (38, 66), (0.5, -0.5)), (B1, 4.5, (60, 100), (0.6, -0.6)),
                             (B4, 4.3, (56, 96), (-0.5, 0.55)), (B3, 4.8, (50, 86), (-0.5, 0.5)), (B2, 4.5, (60, 100), (0.5, -0.5))):
        for z, o in zip(zl, offs):
            erker(b, lr, c[0], c[1], r, z, front + o * 1.2)
    erker(b, lr, N3[0], N3[1], 8.5, 40, front - 0.5, w=2.8, h=6.5, roof=9.0, kegel=14.0)
    treppenturm(b, lr, B1[0], B1[1], 5.0, 40, 96, front + 0.95)
    treppenturm(b, lr, N6[0], N6[1], 4.4, 28, 66, front - 0.9)
    treppenturm(b, lr, B4[0], B4[1], 4.8, 38, 90, front - 0.95)

    strebebogen(b, (-8.0, 66.0), (-21.5, 78.0), 46.0, 62.0)
    strebebogen(b, (-42.0, 70.0), (-52.0, 98.0), 46.0, 72.0)
    strebebogen(b, (42.0, 64.0), (46.0, 84.0), 50.0, 70.0)

    # --- Drei breite Bruecken hoch oben: frei vor dem Mond, in verschiedenen Tiefen
    bruecke4(b, lr, N1, N6, 4.6, 4.4, 128.0, dach=True, sagf=0.22)                    # vorn, ueberdacht, Fensterreihe
    bruecke4(b, lr, N6, N4, 4.4, 4.4, 160.0, sagf=0.20)                              # nach rechts aussen
    bruecke4(b, lr, N1, N5, 4.6, 4.4, 156.0, sagf=0.22, dach=True)                   # nach links aussen, ueberdacht

    se.ruine(b, 74.0, 26.0, 7.0, 7, 60, lr)
