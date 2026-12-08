"""Runde 5 fuer das Key-Art-Schloss (Issue #939): Entwurf f "Berg".

Urteil zu Runde 4 (e) und Runde 3 (d): E ist etwas zu kopflastig, D etwas zu ueberladen, ein Mix waere gut.
Leitgedanke: Die Masse nimmt von unten nach oben ab, wie ein Berg.
- Aus d: dichte, gestaffelte Hauptmasse unten (Palasbloecke, Fassadentuerme, breite Fluegel am Fuss).
- Aus e: die Hoehe der Hauptspitzen (220 bis 255) und Mondfenster zwischen den Schaeften.
- Gegen kopflastig: nur zwei schmale, offene Bruecken in z 96 bis 118; nur ein Turm mit kleinem Kopf (1,4-faches des Schafts)
  aussen rechts; oben nur schlanke Spitzen. Hoehenstufen von aussen nach innen: 130, 160, 200, 245, 250, 195, 150.
- Gegen ueberladen: nur wenige Erker, ein Treppenturm, zwei Strebebogen.
- Licht: nur etwa ein Drittel der Fenster leuchtet; unter den Boegen keine Lampenreihe, nur je eine Laterne.
Alle Bausteine kommen aus schloss_runde3.py und schloss_runde4.py.
"""

import math
import random

import numpy as np
from mathutils import Vector

import schloss_entwuerfe as se
from schloss_bau import bogenhoehe, box, fenster, prisma, rosette, satteldach, sims, spitzbogen, spitze
from schloss_runde2 import N_VORN, TOR_X, VORFELS, helm_oben, kopfturm, schaft, sockel
from schloss_runde3 import erker, haenge, palas, strebebogen, treppenturm


def bruecke5(b, lr, p, q, rp, rq, z, breite=5.2, sagf=0.24, dicke=2.8, kegel=(4.0, 26.0)):
    """Schmale, offene Spitzbogenbruecke mit Bruestung. Licht nur durch zwei einzelne Laternen (Bogenscheitel, Fahrbahn)."""
    p, q = Vector((p[0], p[1], 0)), Vector((q[0], q[1], 0))
    A = (q - p).normalized()
    E = Vector((-A.y, A.x, 0))
    s0 = rp * 0.70
    L = (q - p).length - s0 - rq * 0.70
    P0 = p + A * s0
    O = P0 - E * (breite / 2)
    ang = math.atan2(A.y, A.x)
    sag = max(8.0, sagf * L)
    zs = z - dicke - sag
    arch = spitzbogen(0.0, L, zs, rfac=1.0, n=10)
    hb = bogenhoehe(L, 1.0)
    arch = [(a, zs + (zz - zs) * (sag / hb)) for a, zz in arch]
    prisma(b, [(0, z), (L, z)] + arch, O, A, E, breite)
    for tw, sgn, rt in ((p, 1, rp), (q, -1, rq)):
        c = tw + A * (sgn * rt * 0.78)
        haenge(b, c.x, c.y, zs + 2.5, kegel[0], kegel[1], 6, 0.3)
    for off in (0.0, breite - 0.9):
        prisma(b, [(0, z), (L, z), (L, z + 1.8), (0, z + 1.8)], O + E * off, A, E, 0.9)
    # Laternen: eine am Scheitel unter dem Bogen, eine mittig auf der Bruestung
    xs = np.array([a for a, _ in arch])
    zz = np.array([c for _, c in arch])
    o = np.argsort(xs)
    zl = float(np.interp(L * 0.5, xs[o], zz[o]))
    cc = P0 + A * (L * 0.5)
    box(b, cc.x - 0.9, cc.x + 0.9, cc.y - 0.9, cc.y + 0.9, zl - 3.0, zl - 0.6, "licht2", rot=ang, piv=(cc.x, cc.y))
    cd = cc + E * (breite / 2 - 0.45)
    box(b, cd.x - 0.6, cd.x + 0.6, cd.y - 0.6, cd.y + 0.6, z + 1.8, z + 3.6, "licht2", rot=ang, piv=(cd.x, cd.y))


def dimmen(b, anteil=0.34, seed=17):
    """Nur etwa ein Drittel der Fenster leuchtet; die Halle (Mitte vorn) bleibt hell."""
    rr = random.Random(seed)
    behalten, glas = [], b.f.setdefault("glas", [])
    for pts, uv in b.f.get("licht", []):
        c = sum(pts, Vector()) / len(pts)
        if abs(c.x) < 7.5 and c.y < 8.0:
            behalten.append((pts, uv))
        elif rr.random() < anteil:
            behalten.append((pts, uv))
        else:
            glas.append((pts, uv))
    b.f["licht"] = behalten


def entwurf_f(b, g, lr):
    se.kulisse(b, g, lr, TOR_X, VORFELS)

    # --- Hauptmasse unten: Halle mit Rosette und Strebebogen, Wohnbauten, Fassadentuerme (wie d)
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

    for sx in (-1, 1):                                    # Fassadentuerme neben der Halle (wie d)
        cx, cy = sx * 12.4, 3.0
        sockel(b, cx, cy, 3.4, 6, math.pi / 6)
        schaft(b, lr, cx, cy, 3.4, 3.0, -6, 78, 6, math.pi / 6, ab=16.0, fw=1.0, fh=5.0)
        spitze(b, cx, cy, 3.0, 78, 28, 6, math.pi / 6, eave=0.9)

    # --- Tuerme: Hoehenstufen von aussen nach innen 130, 200, 245 | 250, 195, 150 (plus niedriger Mondturm)
    N6 = (-66.0, 14.0)       # aussen links, niedrig
    N1 = (-46.0, 26.0)       # 200
    B3 = (-14.0, 104.0)      # 245, hoechste Spitze
    B2 = (36.0, 110.0)       # 250
    B4 = (58.0, 92.0)        # 195
    N4 = (68.0, 4.0)         # aussen rechts, kopflastig (kleiner Kopf), 150
    N3 = (34.0, 36.0)        # Mondturm, niedrig

    schaft(b, lr, N6[0], N6[1], 4.2, 3.6, -6, 96, 8, math.pi / 8, ab=16.0)
    sockel(b, N6[0], N6[1], 4.2)
    helm_oben(b, lr, N6[0], N6[1], 3.6, 96, 32, 8, math.pi / 8)
    schaft(b, lr, N1[0], N1[1], 4.6, 3.6, -6, 150, 8, math.pi / 8, ab=18.0)
    sockel(b, N1[0], N1[1], 4.6)
    helm_oben(b, lr, N1[0], N1[1], 3.6, 150, 40, 8, math.pi / 8)
    schaft(b, lr, B3[0], B3[1], 5.0, 3.8, -6, 200, 8, math.pi / 8, ab=18.0)
    sockel(b, B3[0], B3[1], 5.0)
    helm_oben(b, lr, B3[0], B3[1], 3.8, 200, 44, 8, math.pi / 8)
    schaft(b, lr, B2[0], B2[1], 5.0, 3.6, -6, 206, 8, math.pi / 8, ab=18.0)
    sockel(b, B2[0], B2[1], 5.0)
    helm_oben(b, lr, B2[0], B2[1], 3.6, 206, 42, 8, math.pi / 8)
    schaft(b, lr, B4[0], B4[1], 4.8, 3.6, -6, 150, 8, math.pi / 8, ab=18.0)
    sockel(b, B4[0], B4[1], 4.8)
    helm_oben(b, lr, B4[0], B4[1], 3.6, 150, 40, 8, math.pi / 8)
    kopfturm(b, lr, N4[0], N4[1], 3.6, 104, 5.1, 20, 36, pend=5)
    kopfturm(b, lr, N3[0], N3[1], 8.5, 60, 14.0, 26, 30, n=12, rot=math.pi / 12, pend=6, ab=20.0)
    rosette(b, Vector((N3[0], N3[1] - 14.0 * math.cos(math.pi / 12) - 0.02, 96.0)), N_VORN, 2.6)

    # --- breite, dichte Palasbloecke am Fuss (Berg: unten breit, nach oben schmaler)
    palas(b, lr, -34, -8, 52, 78, 60, 24, axis="x", reihen=3)
    palas(b, lr, 6, 40, 58, 82, 62, 20, axis="y", reihen=3)
    palas(b, lr, -66, -42, 58, 88, 52, 18, axis="y", reihen=2)
    palas(b, lr, 42, 68, 52, 76, 56, 18, axis="x", reihen=2)
    palas(b, lr, -34, -14, 14, 36, 46, 17, axis="y", reihen=2)
    palas(b, lr, -82, -62, 6, 32, 38, 14, axis="y", reihen=2)
    palas(b, lr, 62, 80, 0, 24, 34, 12, axis="y", reihen=1)

    # --- wenige Erker (nur an den hohen Tuermen), ein Treppenturm, zwei Strebebogen
    front = -math.pi / 2
    for (c, r, z, o) in ((N1, 4.6, 70, -0.5), (B3, 5.0, 70, 0.5), (B2, 5.0, 66, -0.5), (B4, 4.8, 56, 0.5)):
        erker(b, lr, c[0], c[1], r, z, front + o * 1.2)
    erker(b, lr, N3[0], N3[1], 8.5, 40, front - 0.5, w=2.8, h=6.5, roof=9.0, kegel=14.0)
    treppenturm(b, lr, N1[0], N1[1], 4.6, 28, 74, front + 0.9)
    strebebogen(b, (-8.0, 66.0), (-21.5, 78.0), 46.0, 62.0)
    strebebogen(b, (42.0, 64.0), (46.0, 84.0), 50.0, 70.0)

    # --- zwei schmale, offene Bruecken tief genug (z 96 bis 118)
    bruecke5(b, lr, B3, B2, 5.0, 5.0, 118.0)                        # zwischen den beiden hoechsten Tuermen
    bruecke5(b, lr, N1, B3, 4.6, 5.0, 96.0)                         # in die Tiefe

    se.ruine(b, 74.0, 26.0, 7.0, 7, 60, lr)
    dimmen(b)
