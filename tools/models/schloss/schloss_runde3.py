"""Runde 3 fuer das Key-Art-Schloss (Issue #939): Entwurf d "Hochburg, gestaffelt".

Urteil des Menschen zu Runde 2 (C): Richtung stimmt, es koennte etwas dichter und weniger zweidimensional sein.
Neu gegenueber C:
- Tiefenstaffelung in drei Reihen: vorn Torbau und Mauerring, in der Mitte Halle, Palasbauten und die mittleren Tuerme,
  hinten (auf dem nach hinten verlaengerten Burgfelsen) die hohen Tuerme. Hintere Tuerme werden teilweise verdeckt.
- Luecken zwischen den Schaeften sind mit Baukoerpern gefuellt: Palasbauten mit Giebeldaechern, Erker auf Konsolen
  mit Haengekegeln, Treppentuermchen, Strebebogen.
- Drei grosse, kuehne Bogenbruecken in verschiedenen Tiefen statt vieler kurzer Stege.
- Zwei Tuerme deutlich kopflastig (oben breit, unten schmal), Haengekegel erheblich groesser.
"""

import math

from mathutils import Vector

import schloss_entwuerfe as se
import schloss_runde2 as sr2
from schloss_bau import (Gelaende, band, bogenhoehe, box, fenster, fenster_turm, prisma, ring, rosette, satteldach, sims,
                         spitzbogen, spitze, turm)
from schloss_runde2 import N_VORN, TOR_X, VORFELS, haenge, helm_oben, kopfturm, schaft, sockel, trichterturm


class GelaendeD(sr2.GelaendeC):
    """Burgfelsen, nach hinten verlaengert: Platz fuer die hintere Turmreihe."""

    def __init__(self):
        Gelaende.__init__(self, cx=5.0, cy=50.0, A=78.0, B=82.0, vorfels=[VORFELS])


def _rz(r0, r1, z, z0, z1):
    return r0 + (r1 - r0) * (z - z0) / (z1 - z0)


# --- Fuellkoerper ----------------------------------------------------------------------------------------------------

def palas(b, lr, x0, x1, y0, y1, zw, hd, axis="x", z0=-6.0, reihen=2, fh=7.0):
    """Hohes Haus mit Giebeldach. Fensterzeilen an der dem Betrachter zugewandten Seite (-y) und an den Seiten."""
    box(b, x0, x1, y0, y1, z0, zw)
    satteldach(b, x0, x1, y0, y1, zw, hd, axis=axis, ueber=1.6, kamm=True)
    n = max(2, int((x1 - x0) / 7.0))
    for r in range(reihen):
        zf = zw - 6.0 - r * (fh + 5.0)
        if zf < 6.0:
            break
        for i in range(n):
            x = x0 + (i + 0.5) * (x1 - x0) / n
            fenster(b, Vector((x, y0, zf - fh)), N_VORN, 2.0, fh, mat="licht" if lr.random() < 0.55 else "glas", rahmen=0.4)
    m = max(1, int((y1 - y0) / 9.0))
    for sx, xx in ((-1, x0), (1, x1)):
        for r in range(max(1, reihen - 1)):
            zf = zw - 6.0 - r * (fh + 5.0)
            if zf < 6.0:
                break
            for i in range(m):
                y = y0 + (i + 0.5) * (y1 - y0) / m
                fenster(b, Vector((xx, y, zf - fh)), Vector((sx, 0, 0)), 2.0, fh, mat="licht" if lr.random() < 0.5 else "glas",
                        rahmen=0.4)


def erker(b, lr, tx, ty, r, z, ang, w=2.1, h=5.5, roof=7.5, kegel=10.0):
    """Erker auf Konsole an einem Turm (Mitte tx, ty, Radius r) auf Hoehe z, in Richtung ang. Haengekegel darunter."""
    d = Vector((math.cos(ang), math.sin(ang), 0))
    c = Vector((tx, ty, 0)) + d * (r + w * 0.55)
    rot = ang + math.pi / 4
    turm(b, c.x, c.y, w, z, z + h, 4, rot)
    sims(b, c.x, c.y, w, z + h, 4, rot, out=0.35, h=0.6)
    spitze(b, c.x, c.y, w, z + h, roof, 4, rot, eave=0.5, rib=False)
    haenge(b, c.x, c.y, z + 0.4, w * 0.9, kegel, 5, rot)
    fenster(b, Vector((c.x + d.x * w * 0.71, c.y + d.y * w * 0.71, z + 1.2)), d, 1.0, 2.8, rahmen=0.3, sill=False,
            mat="licht" if lr.random() < 0.7 else "glas")


def treppenturm(b, lr, tx, ty, r, z0, z1, ang, rt=1.8, roof=9.0):
    """Schlankes Treppentuermchen, das an einen Turm gelehnt auf einem Vorbau oder frei aufsteigt."""
    d = Vector((math.cos(ang), math.sin(ang), 0))
    c = Vector((tx, ty, 0)) + d * (r + rt * 0.6)
    rot = math.pi / 6
    turm(b, c.x, c.y, rt, z0, z1, 6, rot)
    sims(b, c.x, c.y, rt, z0 + 6, 6, rot, out=0.3, h=0.5)
    fenster_turm(b, c.x, c.y, rt, z0 + 3.0, 6, rot, 0.7, 2.6, sides=[1, 4], lit_rng=lr)
    spitze(b, c.x, c.y, rt, z1, roof, 6, rot, eave=0.5, rib=False)


def strebebogen(b, p, q, z0, z1, breite=1.8):
    """Strebebogen von Punkt p (Fuss, Hoehe z0) zu Punkt q (Kopf, Hoehe z1), kraeftig genug fuer die Ferne."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    A = (q - p).normalized()
    E = Vector((-A.y, A.x, 0))
    L = (q - p).length
    O = p - E * (breite / 2)
    k = 5
    ob = [(L * i / k, z1 + (z0 - z1) * 0 + (z1 - z0) * (i / k) ** 0) for i in range(k + 1)]
    prof = [(0.0, z0 + 0.5), (L, z1), (L, z1 - 3.4), (L * 0.72, z1 - 5.0), (L * 0.45, z1 - 7.2), (L * 0.2, z0 - 1.5),
            (0.0, z0 - 3.0)]
    del ob
    prisma(b, prof, O, A, E, breite)


def bruecke3(b, lr, p, q, rp, rq, z, breite=6.2, dach=False, sagf=0.26, dicke=3.2, kegel=(5.0, 34.0)):
    """Grosse Spitzbogenbruecke, kraeftig: dicker Bogen, weit gespannt, grosse Haengekegel unter beiden Kopfenden."""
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
    if not dach:
        for off in (0.0, breite - 0.9):
            prisma(b, [(0, z), (L, z), (L, z + 1.8), (0, z + 1.8)], O + E * off, A, E, 0.9)
        for s in (L * 0.15, L * 0.4, L * 0.6, L * 0.85):
            for sg in (1, -1):
                cc = P0 + A * s + E * (sg * (breite / 2 - 0.45))
                box(b, cc.x - 0.5, cc.x + 0.5, cc.y - 0.5, cc.y + 0.5, z + 1.8, z + 3.0, "licht2", rot=ang, piv=(cc.x, cc.y))
    else:
        w = breite + 0.8
        H = 6.0
        prisma(b, [(-w / 2, z), (w / 2, z), (w / 2, z + H), (-w / 2, z + H)], P0, E, A, L)
        prisma(b, [(-w / 2 - 1.1, z + H - 0.2), (w / 2 + 1.1, z + H - 0.2), (0.0, z + H + 4.4)], P0, E, A, L, mat="dach")
        k = max(2, int(L / 7.0))
        for i in range(k):
            c = P0 + A * ((i + 0.5) * L / k)
            for sg in (1, -1):
                N = E * sg
                fenster(b, c + N * (w / 2) + Vector((0, 0, z + 1.2)), N, 1.2, 3.6, mat="licht" if lr.random() < 0.7 else "glas",
                        rahmen=0.28, sill=False)


# --- Entwurf d -------------------------------------------------------------------------------------------------------

def entwurf_d(b, g, lr):
    se.kulisse(b, g, lr, TOR_X, VORFELS)

    # --- mittlere Reihe: Halle mit Rosette und Strebebogen (wie C), Wohnbauten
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

    # Fassadentuerme neben der Halle
    for sx in (-1, 1):
        cx, cy = sx * 12.4, 3.0
        sockel(b, cx, cy, 3.4, 6, math.pi / 6)
        schaft(b, lr, cx, cy, 3.4, 3.0, -6, 78, 6, math.pi / 6, ab=16.0, fw=1.0, fh=5.0)
        spitze(b, cx, cy, 3.0, 78, 28, 6, math.pi / 6, eave=0.9)

    # --- Tuerme: Mitte (y 26..42), Rueckseite (y 84..118)
    N1 = (-40.0, 26.0)       # kopflastig
    N6 = (8.0, 42.0)
    N3 = (34.0, 36.0)        # Mondturm
    N4 = (54.0, 6.0)
    N5 = (-62.0, 12.0)
    B1 = (-26.0, 84.0)
    B2 = (8.0, 104.0)       # Trichterturm (nach oben breiter)
    B3 = (-56.0, 106.0)      # kopflastig
    B4 = (50.0, 88.0)
    B5 = (-6.0, 126.0)       # breiter Bergfried, ganz hinten

    kopfturm(b, lr, N1[0], N1[1], 4.6, 118, 13.5, 24, 42, pend=5)
    kopfturm(b, lr, N6[0], N6[1], 4.4, 90, 11.5, 20, 34, pend=4)
    kopfturm(b, lr, N3[0], N3[1], 8.5, 66, 14.0, 34, 40, n=12, rot=math.pi / 12, pend=6, ab=20.0)
    trichterturm(b, lr, N4[0], N4[1], 2.7, 9.0, 124, 36)
    schaft(b, lr, N5[0], N5[1], 4.4, 3.8, -6, 92, 8, math.pi / 8, ab=16.0)
    sockel(b, N5[0], N5[1], 4.4)
    helm_oben(b, lr, N5[0], N5[1], 3.8, 92, 32, 8, math.pi / 8)

    schaft(b, lr, B1[0], B1[1], 5.0, 3.8, -6, 172, 8, math.pi / 8, ab=18.0)
    sockel(b, B1[0], B1[1], 5.0)
    helm_oben(b, lr, B1[0], B1[1], 3.8, 172, 42, 8, math.pi / 8)
    trichterturm(b, lr, B2[0], B2[1], 3.2, 12.0, 172, 40)
    kopfturm(b, lr, B3[0], B3[1], 4.8, 108, 14.0, 26, 40, pend=5)
    schaft(b, lr, B4[0], B4[1], 4.8, 3.6, -6, 166, 8, math.pi / 8, ab=18.0)
    sockel(b, B4[0], B4[1], 4.8)
    helm_oben(b, lr, B4[0], B4[1], 3.6, 166, 38, 8, math.pi / 8)
    kopfturm(b, lr, B5[0], B5[1], 7.0, 96, 11.0, 22, 34, pend=4, ab=20.0)

    # Uhrfenster am Mondturm
    rosette(b, Vector((N3[0], N3[1] - 14.0 * math.cos(math.pi / 12) - 0.02, 96.0)), N_VORN, 2.6)

    # --- Fuellkoerper: Palasbauten dahinter in der Mitte, auf verschiedenen Hoehen
    palas(b, lr, -34, -8, 52, 78, 60, 26, axis="x", reihen=3)
    palas(b, lr, 6, 40, 58, 82, 72, 24, axis="y", reihen=3)
    palas(b, lr, -66, -42, 58, 88, 52, 20, axis="y", reihen=2)
    palas(b, lr, 42, 68, 52, 76, 56, 18, axis="x", reihen=2)
    palas(b, lr, -34, -14, 14, 36, 46, 17, axis="y", reihen=2)         # zwischen N1 und Halle
    palas(b, lr, -26, -6, 100, 120, 64, 22, axis="x", reihen=2)         # ganz hinten, ragt hinter dem Palas hervor
    palas(b, lr, 12, 28, 62, 80, 96, 16, axis="y", z0=60.0, reihen=1, fh=6.0)   # Aufbau auf dem Palas (Saalgeschoss)

    # --- Erker mit Haengekegeln und Treppentuermchen an den Tuermen (Richtung Betrachter)
    front = -math.pi / 2
    for (c, r, zl, offs) in ((N1, 4.6, (44, 82), (-0.55, 0.5)), (N6, 4.4, (38, 66), (0.5, -0.5)), (B1, 4.5, (70, 120), (0.6, -0.6)),
                             (B4, 4.3, (60, 112), (-0.5, 0.55)), (N5, 4.2, (36, 68), (0.4, -0.4)), (B3, 4.8, (50, 86), (-0.5, 0.5))):
        for z, o in zip(zl, offs):
            erker(b, lr, c[0], c[1], r, z, front + o * 1.2)
    erker(b, lr, N3[0], N3[1], 8.5, 40, front - 0.5, w=2.8, h=6.5, roof=9.0, kegel=14.0)
    erker(b, lr, B2[0], B2[1], 7.0, 70, front + 0.4, w=2.6, h=6.0, roof=8.5, kegel=12.0)
    treppenturm(b, lr, B1[0], B1[1], 5.0, 40, 96, front + 0.95)
    treppenturm(b, lr, N6[0], N6[1], 4.4, 28, 66, front - 0.9)
    treppenturm(b, lr, B4[0], B4[1], 4.8, 38, 90, front - 0.95)
    treppenturm(b, lr, B3[0], B3[1], 4.8, 30, 70, front + 0.8)

    # --- Strebebogen von den Palasbauten zu den Tuermen
    strebebogen(b, (-8.0, 66.0), (-21.5, 78.0), 52.0, 66.0)
    strebebogen(b, (6.0, 70.0), (15.0, 94.0), 60.0, 82.0)
    strebebogen(b, (-42.0, 70.0), (-52.0, 98.0), 46.0, 72.0)
    strebebogen(b, (42.0, 64.0), (46.0, 84.0), 50.0, 70.0)

    # --- Drei grosse Bruecken in verschiedenen Tiefen
    bruecke3(b, lr, N1, B1, 4.8, 5.0, 100.0, dach=True)
    bruecke3(b, lr, B1, B2, 4.0, 10.0, 134.0, sagf=0.30)
    bruecke3(b, lr, N6, B4, 5.0, 4.4, 74.0, dach=False, sagf=0.28)

    se.ruine(b, 74.0, 26.0, 7.0, 7, 60, lr)

