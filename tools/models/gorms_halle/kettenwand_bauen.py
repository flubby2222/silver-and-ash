"""Kettenwand in Gorms Groesse, gekuerzt auf hoechstens 400 Dreiecke (#1585, Runde 2).

Die abgenommene Fassung (980 Dreiecke) steht unveraendert in kerker_props_r2.py; von dort kommen Masse, Risse und Maler.
Was hier spart: Gewaende, Bogen und Grund sind ein Koerper (Fugen gemalt), Ankerplatten und Kloben sind gemalt, Eisen hat einen
dreikantigen statt vierkantigen Querschnitt, von der Kante gesehene Glieder sind Staebe, die Fusskette ist zwei Glieder kuerzer.

Aufruf aus der Wurzel des Repositorys:
    blender -b -t 2 --python-exit-code 1 --python tools/models/gorms_halle/kettenwand_bauen.py
"""
import importlib.util
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("props_r2", os.path.join(HIER, "kerker_props_r2.py"))
R2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(R2)
R1, PB, F, PX = R2.R1, R2.PB, R2.F, R2.PX

HW, SPRING, APEX = 1.2, 2.45, 3.70
STUFE, B_UNTEN, B_OBEN, T = 1.30, 0.22, 0.31, 0.17
VORN, GRUND, HINTEN = 0.125, 0.012, -0.02
PLATTEN = [(-0.72, 3.08, 0.34), (0.72, 3.08, 0.34), (0.0, 0.66, 0.34)]


def nische(n):
    """Gewaende, Spitzbogen aus drei Keilsteinen je Seite und Grund als ein geschlossener Koerper."""
    k = n.neu()
    c, R, a_max = R2.bogen(HW, SPRING, APEX)
    a_aussen = math.acos(min(1.0, c / (R + T)))
    innen = [(-c + R * math.cos(a_max * i / 3), SPRING + R * math.sin(a_max * i / 3)) for i in range(3)] + [(0.0, APEX)]
    aussen = [(-c + (R + T) * math.cos(a), SPRING + (R + T) * math.sin(a)) for a in (0, a_max / 3, a_max * 2 / 3, a_aussen)]
    aussen[3] = (0.0, aussen[3][1])
    o1, o2 = HW + B_UNTEN, HW + B_OBEN

    def f(pts, tag, feld, uv, daten, sx):
        n.flaeche(k, pts if sx > 0 else pts[::-1], tag, feld, uv if sx > 0 else uv[::-1], daten)

    for sx in (1, -1):
        s = "r" if sx > 0 else "l"
        steine = [[(HW, 0), (o1, 0), (o1, STUFE), (HW, STUFE)],
                  [(HW, STUFE), (o1, STUFE), (o2, STUFE), (o2, SPRING), aussen[0], innen[0]]]
        steine += [[innen[i], aussen[i], aussen[i + 1], innen[i + 1]] for i in range(3)]
        for i, st in enumerate(steine):
            f([(sx * x, y, VORN) for x, y in st], "stein", F.neu("stein" + s), [(sx * x, y) for x, y in st], i * 2 + (sx > 0), sx)
        rand = [(o1, 0), (o1, STUFE), (o2, STUFE), (o2, SPRING)] + aussen
        for zug, z0, z1, tag in ((rand, VORN, HINTEN, "kante"), ([(HW, 0), (HW, STUFE)] + innen, GRUND, VORN, "laibung")):
            for i, (a, b) in enumerate(zip(zug, zug[1:])):
                L = math.dist(a, b)
                f([(sx * a[0], a[1], z0), (sx * a[0], a[1], z1), (sx * b[0], b[1], z1), (sx * b[0], b[1], z0)], "stein",
                  F.neu(tag + s), [(0, 0), (abs(z1 - z0), 0), (abs(z1 - z0), L), (0, L)], 21 + i, sx)
    g = [(HW, 0), (HW, STUFE)] + innen + [(-x, y) for x, y in innen[-2::-1]] + [(-HW, STUFE), (-HW, 0)]
    n.flaeche(k, [(x, y, GRUND) for x, y in g], "grund", "grund", g)
    h = rand + [(-x, y) for x, y in rand[-2::-1]]
    n.flaeche(k, [(x, y, HINTEN) for x, y in h][::-1], "stein", PB.flach("Stein", 4))
    unten = [(o1, HINTEN), (o1, VORN), (HW, VORN), (HW, GRUND), (-HW, GRUND), (-HW, VORN), (-o1, VORN), (-o1, HINTEN)]
    n.flaeche(k, [(x, 0, z) for x, z in unten], "stein", PB.flach("Stein", 4))


def dreikant(n, m, innen, aussen, s, tag, feld):
    """Geschlossener Rahmen aus zwei Umrissen in der oertlichen xy-Ebene: Grat vorn in der Mitte, hinten flach."""
    k = n.neu()
    N, h = len(innen), s / 2
    grat = [((a[0] + b[0]) / 2, (a[1] + b[1]) / 2) for a, b in zip(innen, aussen)]
    for i in range(N):
        j = (i + 1) % N
        L = math.dist(aussen[i], aussen[j])
        for name, (A, za), (B, zb) in (("a", (aussen, -h), (grat, h)), ("i", (grat, h), (innen, -h)), ("h", (innen, -h), (aussen, -h))):
            pts = [m @ Vector((*A[i], za)), m @ Vector((*A[j], za)), m @ Vector((*B[j], zb)), m @ Vector((*B[i], zb))]
            n.flaeche(k, pts, tag, "%s_%d%s" % (feld, i, name), [(0, 0), (L, 0), (L, s), (0, s)])


def ring(n, x, y, z, R, s, feld, ecken=6):
    kreis = lambda r: [(r * math.cos(math.radians(90 + 360 * i / ecken)), r * math.sin(math.radians(90 + 360 * i / ecken)))     # noqa: E731
                       for i in range(ecken)]
    dreikant(n, Matrix.Translation((x, y, z)), kreis(R - s / 2), kreis(R + s / 2), s, "eisen", feld)


def stab(n, a, b, breit, tief, feld):
    """Glied von der Kante: dreikantiger Stab von a nach b, Grat nach vorn."""
    a, b = Vector(a), Vector(b)
    m = F.basis((a + b) / 2, (1, 0, 0), a - b)
    h, k = (b - a).length / 2, n.neu()
    q = [(-breit / 2, -tief / 2), (breit / 2, -tief / 2), (0.0, tief / 2)]
    P = lambda i, y: m @ Vector((q[i % 3][0], y, q[i % 3][1]))                                                       # noqa: E731
    for i, w in ((0, breit), (1, tief), (2, tief)):
        n.flaeche(k, [P(i, -h), P(i, h), P(i + 1, h), P(i + 1, -h)][::-1], "eisen", "%s%d" % (feld, i),
                  [(0, 0), (0, 2 * h), (w, 2 * h), (w, 0)][::-1])
    n.flaeche(k, [P(0, h), P(1, h), P(2, h)][::-1], "eisen", PB.flach("Eisen", 4))
    n.flaeche(k, [P(0, -h), P(1, -h), P(2, -h)], "eisen", PB.flach("Eisen", 1))


def fessel(n, m, r, hoehe, dicke, oeffnung, feld, seg):
    """Offene Fessel, nach hinten verjuengt (Querschnitt dreikantig); die Enden weiten sich zu den Laschen des Schlosses."""
    k = n.neu()
    a0, a1 = math.radians(-90 + oeffnung / 2), math.radians(270 - oeffnung / 2)
    w = [a0 + (a1 - a0) * i / seg for i in range(seg + 1)]
    R = [r + dicke * (1.9 if i in (0, seg) else 1.0) for i in range(seg + 1)]
    h = hoehe / 2
    p = lambda i, rad, z: m @ Vector((rad * math.cos(w[i]), rad * math.sin(w[i]), z))                                  # noqa: E731
    for i in range(seg):
        L, j = (w[i + 1] - w[i]) * (r + dicke), i + 1
        for name, pts, v in (("v", [p(i, R[i], h), p(j, R[j], h), p(j, r, h), p(i, r, h)], dicke),
                             ("a", [p(i, R[i], -h), p(j, R[j], -h), p(j, R[j], h), p(i, R[i], h)], hoehe),
                             ("i", [p(i, r, h), p(j, r, h), p(j, R[j], -h), p(i, R[i], -h)], hoehe)):
            n.flaeche(k, pts, "fessel", "%s_%d%s" % (feld, i, name), [(0, 0), (L, 0), (L, v), (0, v)])
    for i, dreh in ((0, 1), (seg, -1)):
        pts = [p(i, r, h), p(i, R[i], -h), p(i, R[i], h)][::dreh]
        n.flaeche(k, pts, "fessel", "%s_e%d" % (feld, i), [(0, hoehe), (dicke * 1.9, 0), (dicke * 1.9, hoehe)][::dreh])


def kettenwand():
    n = PB.Netz()
    n.gruppe("body")
    nische(n)
    L, W, s = R1.KETTE_GORM
    schritt = F.teilung(L, s)
    for nr, (x, schwung) in enumerate(((-0.72, 0.08), (0.72, -0.06))):
        R, sr = 0.14, 0.075
        mitte, z = 3.08 - R + sr * 0.3, GRUND + 0.02 + sr * 0.8
        ring(n, x, mitte, z, R, sr, "ring%d" % nr)
        y = mitte - R - sr / 2 + s * 1.7
        stab(n, (x, y, z), (x, y - L, z), s, W * 0.8, "stab")
        y -= schritt
        um = lambda b, l: [(b, -l), (b, l), (-b, l), (-b, -l)]                                                       # noqa: E731
        dreikant(n, Matrix.Translation((x, y - L / 2, z)), um(W / 2 - s, L / 2 - s), um(W / 2, L / 2), s, "eisen", "glied")
        y -= schritt
        stab(n, (x, y, z), (x, y - L, z), s, W * 0.8, "stab")
        dicke = 0.092
        cy = y - L - (R1.HAND_GORM + dicke) + s * 0.9
        fessel(n, Matrix.Translation((x, cy, GRUND + 0.1)) @ Matrix.Rotation(schwung, 4, "Z"), R1.HAND_GORM, 0.2, dicke, 14,
               "hand%d" % nr, 6)
    ring(n, 0.0, 0.66 - 0.106, GRUND + 0.07, 0.125, 0.062, "fussring", 5)
    stab(n, (0.0, 0.46, GRUND + 0.09), (0.14, 0.11, 0.24), s, W * 0.8, "fussstab")
    fessel(n, Matrix.Translation((0.30, 0.07, 0.46)) @ Matrix.Rotation(math.radians(125), 4, "Y") @ Matrix.Rotation(math.radians(-90), 4, "X"),
           0.22, 0.14, 0.075, 60, "fuss", 5)
    return n


def grund():
    """Der abgenommene Nischengrund mit Rissen, Kratzern und Rost; dazu die Ankerplatten samt Kloben und Schlagschatten."""
    rost = [(-0.72, 2.9), (0.72, 2.9), (0.0, 0.52)]
    kratz = [[(-0.22 + k * 0.15, 2.30 - k * 0.04), (-0.05 + k * 0.15, 1.84 - k * 0.03)] for k in range(3)]
    risse = [[(-0.50, 3.02), (-0.34, 2.92), (-0.26, 3.00), (-0.08, 2.92)], [(-0.96, 2.86), (-1.06, 2.66), (-1.03, 2.50), (-1.14, 2.32)],
             [(0.94, 2.80), (1.05, 2.62), (1.18, 2.60)], [(0.55, 2.82), (0.45, 2.62), (0.49, 2.46), (0.36, 2.30)]]
    stein = R2.nischengrund(HW, SPRING, APEX, kratz + risse, rost)

    def maler(t):
        stein(t)
        for x, y, b in PLATTEN:
            du, dv = t.x - x + b / 2, t.y - y + b / 2
            t.setzen((du > PX) & (du < b + 2 * PX) & (dv > -2.5 * PX) & (dv < b - PX), "Stein", 1.0)          # Schatten der Platte
            t.setzen((du > 0) & (du < b) & (dv > 0) & (dv < b), "Eisen", 2.0 + 0.6 * (t.rauschen(12.0, 5) > 0.2))
            innen = (du > 0) & (du < b) & (dv > 0) & (dv < b)
            t.setzen(innen & (t.rauschen(10.0, 9) > 0.45), "Rost", 1.0)
            t.setzen(innen & ((du < 1.3 * PX) | (du > b - 1.3 * PX) | (dv < 1.3 * PX)), "Eisen", 1.0)
            t.setzen(innen & (dv > b - 1.3 * PX), "Eisen", 4.6)
            eu, ev = np.minimum(du, b - du), np.minimum(dv, b - dv)
            t.setzen((eu > 1.5 * PX) & (eu < 4 * PX) & (ev > 1.5 * PX) & (ev < 4 * PX), "Eisen", 4.8)
            kloben = innen & (np.abs(t.x - x) < 0.045) & (np.abs(t.y - y) < 0.06)
            t.setzen(kloben, "Eisen", 1.0)
            t.setzen(kloben & (t.y - y > 0.06 - 1.2 * PX), "Eisen", 4.6)
    return maler


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    maler = {"grund": grund(), "stein": R1.quaderstein(11.8), "eisen": R2.eisen_umriss(1.7), "fessel": R2.eisen_umriss(1.6, 4.8)}
    z = PB.bauen(kettenwand(), "wand_ketten_gorm_kurz", R1.PALETTE, maler, os.path.normpath(os.path.join(HIER, "..", "..", "..", "tmp", "gorms_halle")))
    print("Modell: %s Dreiecke, Atlas %s, %.1f Pixel je Meter, %s Farben, Masse %s"
          % (z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["masse"]))


if __name__ == "__main__":
    main()
