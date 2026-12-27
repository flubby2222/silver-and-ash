"""Unverändert bis auf die Pfade aus der Probe Props-Paket 3 (#1473) übernommen; hier nur die Bausteine für kettenwand_bauen.py.

Props Paket 3 (#1473), Runde 2: sechs Stuecke der Kerkerzelle nachgebessert.

Aufruf: blender -b --python-exit-code 1 --python props.py [-- --nur teller,strohbett]
Laedt ../props.py und ersetzt nur die geaenderten Stuecke (Strohbett, beide Kettenwaende, Gittertuer, Teller,
Kerkerkette). Schreibt nach modell/; kennzahlen.json enthaelt alle acht (Kaefig und Haengekette aus Runde 1).
"""
import importlib.util
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("props_r1", os.path.join(HIER, "kerker_props.py"))
R1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(R1)
PB, F, M, Netz, lage, PX = R1.PB, R1.F, R1.M, R1.Netz, R1.lage, R1.PX
MOTIV = R1.MOTIV

WANDTEXTUR = os.path.join(WURZEL, "design", "proben", "grafik", "texturen-paket2-1400", "texturen", "catacomb_wall_f.png")

# Glieder an Wand und Boden: groesser als in Runde 1 (und dadurch weniger), damit sie aus 9 m einen Umriss haben
KETTE_WAND = (0.31, 0.21, 0.074)
KETTE_BODEN = (0.29, 0.19, 0.064)


# ================================================================================================================ Maler
def eisen_umriss(dunkel=1.6, hell=4.6, rost=0.55):
    """Dunkler Koerper, helle Oberseiten und linke Flanken: ein Ring liest als Ring, vor hellem und dunklem Grund."""
    def maler(t):
        s = np.full(t.n, float(dunkel))
        s += 0.6 * (t.rauschen(19.0, 2) > 0.3)
        s[(t.ny > 0.35) | (t.nx < -0.6)] = hell
        t.setzen(None, "Eisen", s)
        t.setzen((t.rauschen(10.0, 9) > rost) & (t.ny < 0.35), "Rost", 1.0)
    return maler


def wandtexel():
    """Die Katakombenwand selbst als Stein-Stufen [v][u]: der Nischengrund hat ihre Steinteilung und Helligkeit."""
    bild = bpy.data.images.load(os.path.abspath(WANDTEXTUR), check_existing=True)
    w, h = bild.size
    a = np.array(bild.pixels[:], dtype=float).reshape(h, w, 4)[..., :3] * 255.0          # Zeile 0 = unten
    stufen = np.array(R1.PALETTE["Stein"], dtype=float)
    return np.argmin(((a[:, :, None, :] - stufen[None, None, :, :]) ** 2).sum(3), axis=2)


def bogen(hw, spring, apex):
    """Spitzbogen wie an den Tueren: (c, R, Scheitelwinkel). Braucht Scheitelhoehe >= halbe Breite."""
    rise = apex - spring
    c = (rise ** 2 - hw ** 2) / (2 * hw)
    return c, hw + c, math.atan2(rise, c)


def nischengrund(hw, spring, apex, motive=(), rost=()):
    c, R, _ = bogen(hw, spring, apex)

    def maler(t):
        texel = wandtexel()
        h, w = texel.shape
        s = texel[np.floor(t.y * 64).astype(int) % h, np.floor(t.x * 64).astype(int) % w].astype(float)
        # Abstand zur Laibung: darunter liegt der Schlagschatten, der die Vertiefung zeigt (Licht von oben links)
        oben = R - np.hypot(np.abs(t.x) + c, np.maximum(t.y - spring, 0.0))
        d = np.where(t.y > spring, oben, hw - np.abs(t.x))
        links = (t.x < 0) | (t.y > spring)
        s -= np.where(links, 3.2 * (d < 0.06) + 1.6 * ((d >= 0.06) & (d < 0.14)), 1.4 * (d < 0.04))
        s[t.y < 0.05] -= 1.6
        s -= 2.0                                                        # zwei Stufen tiefer als die Raumwand
        t.setzen(None, "Stein", s)
        vorn = t.nz > 0.7
        for x, y in rost:
            breit = 0.055 + 0.02 * np.clip(t.rauschen(9.0, 45, streck=(1.0, 6.0, 1.0)), -1, 1)
            fahne = vorn & (np.abs(t.x - x - 0.015 * t.rauschen(4.0, 46)) < breit) & (t.y < y) & \
                (t.y > y - 0.34 - 0.2 * M.zufall(x * 13 + y))
            t.setzen(fahne & (t.rauschen(13.0, 47, streck=(1.0, 5.0, 1.0)) > -0.15), "Rost", 1.0)
        if MOTIV[0]:
            for zug in motive:
                t.setzen(M.an_linie(t, [(x + PX, y - PX) for x, y in zug], breite=0.7 * PX) & vorn, "Stein", 13.0)
                t.setzen(M.an_linie(t, zug, breite=0.75 * PX) & vorn, "Stein", 2.0)
    return maler


def nische(n, hw, spring, apex, stuetzen, steine):
    """Gemauerte Nische vor der Wandflucht: Grund in Wandsteinen, Gewaende aus Lang- und Kurzsteinen, Spitzbogen aus
    Keilsteinen. stuetzen: [(y0, y1, Breite)], steine: Keilsteine je Seite."""
    c, R, a_max = bogen(hw, spring, apex)
    umriss = [(-hw, 0.0), (hw, 0.0), (hw, spring)]
    punkte = [(-c + R * math.cos(a_max * i / steine), spring + R * math.sin(a_max * i / steine))
              for i in range(1, steine)]
    umriss += punkte + [(0.0, apex)] + [(-x, y) for x, y in reversed(punkte)] + [(-hw, spring)]
    n.prisma(umriss, 0.032, Matrix.Translation((0, 0, -0.004)), "grund", "g", seiten=("Stein", 4), rueck=("Stein", 4))
    for sx, seite in ((-1, "l"), (1, "r")):
        for i, (y0, y1, b) in enumerate(stuetzen):
            x0, x1 = sorted((sx * hw, sx * (hw + b)))
            F.block(n, x0, x1, y0, y1, -0.02, 0.12 - 0.015 * (i % 2), "stein", "j%s%d" % (seite, i),
                    daten=i * 2 + (sx > 0), verdeckt=("-z",), ersatz=("Stein", 5))
        T = 0.17
        aussen_max = math.acos(max(-1.0, min(1.0, c / (R + T))))
        for i in range(steine):
            a0, a1 = a_max * i / steine, a_max * (i + 1) / steine
            b1 = aussen_max if i == steine - 1 else a1

            def p(a, r):
                return (sx * (-c + r * math.cos(a)), spring + r * math.sin(a))
            vier = [p(a0, R), p(a0, R + T), p(b1, R + T), p(a1, R)]
            if sx < 0:
                vier = vier[::-1]
            z1 = 0.135 - 0.02 * (i % 2)
            n.prisma(vier, z1 + 0.02, Matrix.Translation((0, 0, (z1 - 0.02) / 2)), "stein", "k%s%d" % (seite, i),
                     daten=11 + i * 2 + (sx > 0), seiten=("Stein", 8), rueck=("Stein", 5))


# ================================================================================================================ Stuecke
def wand_ketten():
    """Fuer einen Menschen (1,8 m): Nische bis 2,85 m, Ringe auf 2,0 m, Fesseln auf 1,27 m, Fusskette zum Boden."""
    n = Netz()
    n.gruppe("body")
    hw, spring, apex = 0.78, 1.85, 2.70
    nische(n, hw, spring, apex, [(0.0, 0.98, 0.18), (0.98, spring, 0.25)], 3)
    z = 0.012
    L, W, s = KETTE_WAND
    for i, (x, sw) in enumerate(((-0.48, 0.14), (0.48, -0.1))):
        R1.wandkette(n, x, 2.02, z, 0.22, 0.085, 0.052, 2, KETTE_WAND, R1.HAND_R, 0.13, 0.072, "a%d" % i, schwung=sw)
    unten = R1.anker(n, 0.04, 0.42, z, 0.18, 0.068, 0.04, "fuss")
    F.kette_hang(n, 0.04, unten + s * 1.6, z + 0.07, 1, L, W, s, "eisen", "fc", zuerst=1)
    enden = F.kette_boden(n, [(0.05, z + 0.1), (0.16, 0.24), (0.34, 0.36), (0.5, 0.38)], L, W, s, "eisen", "fb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.12, 0.034, p.z + d.z * 0.12) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.095, 0.066, 0.052, 60, "fessel", "ff", seg=6)
    rost = [(-0.48, 1.93), (0.48, 1.93), (0.04, 0.35)]
    striche = [[(-0.14 + k * 0.065, 1.66), (-0.12 + k * 0.065, 1.44)] for k in range(4)]
    striche += [[(-0.18, 1.47), (0.11, 1.63)]]
    striche += [[(-0.14 + k * 0.065, 1.30), (-0.14 + k * 0.065, 1.12)] for k in range(3)]
    return n, {"grund": nischengrund(hw, spring, apex, striche, rost), "stein": R1.quaderstein(11.8),
               "platte": R1.eisen_platte(2.2), "eisen": eisen_umriss(), "fessel": eisen_umriss(1.4, 4.8)}


def wand_ketten_gorm():
    """Fuer Gorm (3,2 m): Nische bis 3,9 m, Ringe auf 3,1 m, Fesseln so weit wie seine Handschellen, seine Glieder."""
    n = Netz()
    n.gruppe("body")
    hw, spring, apex = 1.2, 2.45, 3.70
    nische(n, hw, spring, apex, [(0.0, 1.30, 0.22), (1.30, spring, 0.31)], 3)
    z = 0.012
    L, W, s = R1.KETTE_GORM
    for i, (x, sw) in enumerate(((-0.72, 0.08), (0.72, -0.06))):
        R1.wandkette(n, x, 3.08, z, 0.34, 0.14, 0.075, 3, R1.KETTE_GORM, R1.HAND_GORM, 0.2, 0.092, "a%d" % i,
                     schwung=sw)
    unten = R1.anker(n, 0.0, 0.66, z, 0.34, 0.125, 0.062, "fuss")
    F.kette_hang(n, 0.0, unten + s * 1.6, z + 0.09, 1, L, W, s, "eisen", "fc", zuerst=1)
    enden = F.kette_boden(n, [(0.02, z + 0.12), (0.1, 0.36), (0.3, 0.52), (0.46, 0.58)], L, W, s, "eisen", "fb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.22, 0.07, p.z + d.z * 0.22) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.22, 0.13, 0.07, 68, "fessel", "ff", seg=6)
    rost = [(-0.72, 2.9), (0.72, 2.9), (0.0, 0.52)]
    kratz = [[(-0.22 + k * 0.15, 2.30 - k * 0.04), (-0.05 + k * 0.15, 1.84 - k * 0.03)] for k in range(3)]
    risse = [[(-0.50, 3.02), (-0.34, 2.92), (-0.26, 3.00), (-0.08, 2.92)],
             [(-0.96, 2.86), (-1.06, 2.66), (-1.03, 2.50), (-1.14, 2.32)],
             [(0.94, 2.80), (1.05, 2.62), (1.18, 2.60)], [(0.55, 2.82), (0.45, 2.62), (0.49, 2.46), (0.36, 2.30)]]
    return n, {"grund": nischengrund(hw, spring, apex, kratz + risse, rost), "stein": R1.quaderstein(11.8),
               "platte": R1.eisen_platte(2.4), "eisen": eisen_umriss(1.7), "fessel": eisen_umriss(1.6, 4.8)}


def kerkerkette():
    """Kugel und Kette: groessere Kugel, wenige grosse Glieder mit hellen Oberseiten, offene Fussfessel."""
    n = Netz()
    n.gruppe("body")
    r = 0.19
    profil = [(0.0, 0.0), (0.10, 0.025), (0.17, 0.10), (r, 0.19), (0.17, 0.28), (0.11, 0.35), (0.0, 0.38)]
    n.drehkoerper(profil, 10, lage(-0.48, 0.0, -0.1), "kugel", "kugel", glatt=True, start=-90)
    F.eisenring(n, lage(-0.355, 0.35, -0.07, gier=20, roll=-38), 0.062, 0.042, "eisen", "oese", seg=6)
    L, W, s = KETTE_BODEN
    F.kette_hang(n, -0.27, 0.325, -0.05, 1, L, W, s, "eisen", "kh")
    enden = F.kette_boden(n, [(-0.28, -0.03), (-0.14, 0.16), (0.14, 0.22), (0.32, 0.05), (0.39, -0.16),
                              (0.56, -0.22)], L, W, s, "eisen", "kb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.12, 0.038, p.z + d.z * 0.12) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.11, 0.074, 0.056, 66, "fessel", "ff", seg=6)

    def kugel(t):
        s = np.full(t.n, 1.2)
        s += 0.7 * (t.rauschen(11.0, 12) > 0.25)
        s[t.ny > 0.12] = 3.4                                            # stumpfes Oberlicht in zwei Stufen, kein Glanz
        s[t.ny > 0.5] = 4.9
        t.setzen(None, "Eisen", s)
        t.setzen(np.abs(t.y - 0.19) < 1.5 * PX, "Eisen", 0.4)
        t.setzen((t.rauschen(10.0, 9) > 0.55) & (t.ny < 0.2), "Rost", 1.0)
    return n, {"kugel": kugel, "eisen": eisen_umriss(1.3, 4.6), "fessel": eisen_umriss(1.3, 4.8)}


def teller():
    """Holzteller mit hellem Rand, Brot und Knochen; daneben ein hoher Krug aus blassem, elfenbeinfarbenem Steinzeug."""
    n = Netz()
    n.gruppe("body")
    mx, mz = -0.12, 0.04
    n.drehkoerper([(0.0, 0.0), (0.19, 0.0), (0.27, 0.07), (0.215, 0.072), (0.175, 0.03), (0.0, 0.03)], 10,
                  lage(mx, 0.0, mz), "teller", "teller", start=-90)

    def brocken(x, z, a, b, h, gier, name):
        m = lage(x, 0.028, z, gier=gier)
        ringe = [F.oval(0.0, a * 0.85, b * 0.85, b * 0.85, 6), F.oval(h * 0.55, a, b, b, 6),
                 F.oval(h, a * 0.6, b * 0.6, b * 0.55, 6, faktoren=(1.0, 1.15, 0.9, 1.0, 0.85, 1.1))]
        F.loft(n, ringe, "brot", name, m=m, unten=False, unten_flach=("Altholz", 3))
    brocken(-0.18, 0.04, 0.12, 0.09, 0.15, 24, "b1")
    brocken(-0.02, -0.03, 0.07, 0.055, 0.07, -40, "b2")
    F.knochen(n, (-0.18, 0.05, 0.17), (0.02, 0.05, 0.145), 0.019, "bein", "kn", daten=1)
    krug = lage(0.3, 0.0, -0.1)
    n.drehkoerper([(0.0, 0.0), (0.11, 0.0), (0.168, 0.14), (0.138, 0.29), (0.074, 0.365), (0.115, 0.46),
                   (0.076, 0.465), (0.052, 0.41), (0.0, 0.40)], 8, krug, "ton", "krug", start=-90)
    n.rohr([(0.385, 0.43, -0.1), (0.52, 0.39, -0.1), (0.53, 0.25, -0.1), (0.43, 0.14, -0.1)], 0.036, 4,
           "ton", "henkel")

    def holzteller(t):
        M.holz(3.0, brett=0.8, strich=1.0, achse="u")(t)
        r = np.hypot(t.x - mx, t.z - mz)
        t.setzen((r > 0.2) & (t.ny > -0.2), "Wachsleinen", 1.9)             # heller, abgegriffener Rand
        t.setzen((r < 0.172) & (t.ny > 0.5), "Altholz", 1.4)             # dunkle Mulde

    def steinzeug(t):
        s = np.full(t.n, 3.1)
        a = t.rauschen(9.0, 61)
        s += 0.6 * (a > 0.22) - 0.8 * (a < -0.24)
        s[t.y > 0.43] = 0.0                                             # dunkle Muendung
        s[(np.abs(t.y - 0.29) < 1.0 * PX)] = 2.0
        s[t.y < 0.04] -= 1.5
        t.setzen(None, "Wachsleinen", s)
        t.setzen((t.y < 0.12) & (t.rauschen(16.0, 66) > 0.1), "Ton", 2.0)

    def brot(t):
        s = np.full(t.n, 5.6)
        s += 0.9 * (t.rauschen(18.0, 63) > 0.2)
        t.setzen(None, "Altholz", s + (t.ny > 0.5) * 1.4)
    return n, {"teller": holzteller, "brot": brot, "bein": R1.knochen(2.6), "ton": steinzeug}


def tuch(n, gitter, dicke, tag, feld, daten=0):
    """Geschlossene Stoffbahn aus einem Punktgitter gitter[i][j] (i laengs +x, j quer nach +z bzw. hinab)."""
    k = n.neu()
    NI, NJ = len(gitter), len(gitter[0])

    def normale(i, j):
        a = gitter[min(i + 1, NI - 1)][j] - gitter[max(i - 1, 0)][j]
        b = gitter[i][min(j + 1, NJ - 1)] - gitter[i][max(j - 1, 0)]
        return b.cross(a).normalized()

    unten = [[gitter[i][j] - normale(i, j) * dicke for j in range(NJ)] for i in range(NI)]
    U = [gitter[i][0].x for i in range(NI)]
    V = [0.0]
    for j in range(NJ - 1):
        V.append(V[-1] + sum((gitter[i][j + 1] - gitter[i][j]).length for i in range(NI)) / NI)
    for i in range(NI - 1):
        for j in range(NJ - 1):
            ecken = ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))
            n.flaeche(k, [gitter[a][b] for a, b in ecken], tag, feld, [(U[a], V[b]) for a, b in ecken], daten)
            n.flaeche(k, [unten[a][b] for a, b in ecken][::-1], tag, PB.flach("Eisen", 1), None, daten)
    rand = [(i, 0) for i in range(NI)] + [(NI - 1, j) for j in range(1, NJ)] + \
        [(i, NJ - 1) for i in range(NI - 2, -1, -1)] + [(0, j) for j in range(NJ - 2, 0, -1)]
    for a, b in zip(rand, rand[1:] + rand[:1]):
        pts = [gitter[a[0]][a[1]], gitter[b[0]][b[1]], unten[b[0]][b[1]], unten[a[0]][a[1]]]
        n.flaeche(k, pts, tag, PB.flach("Eisen", 2), None, daten)
    return V[-1]                                                            # Lage des Saums auf der Stoffbahn


def strohbett():
    """Bettgestell aus Bohlen, Strohbueschel, Sackkissen und eine Wolldecke, die in Falten ueber die Kante faellt."""
    n = Netz()
    n.gruppe("body")
    rnd = random.Random(1473)
    for z0, z1, name in ((-0.48, -0.40, "lh"), (0.40, 0.48, "lv")):
        F.block(n, -0.98, 0.98, 0.09, 0.25, z0, z1, "holz_x", name, daten=rnd.randrange(30), verdeckt=("-y",),
                ersatz=("Altholz", 1))
    for x0, x1, name in ((-0.99, -0.91, "k0"), (0.91, 0.99, "k1")):
        F.block(n, x0, x1, 0.12, 0.30 if x0 < 0 else 0.25, -0.41, 0.41, "holz_z", name, daten=rnd.randrange(30))
    for i, (px, pz) in enumerate(((-0.975, -0.44), (0.975, -0.44), (-0.975, 0.44), (0.975, 0.44))):
        hoch = 0.56 if px < 0 else 0.36
        F.block(n, px - 0.065, px + 0.065, 0.0, hoch, pz - 0.065, pz + 0.065, "pfosten", "p%d" % i,
                daten=rnd.randrange(30), verdeckt=("-y",), ersatz=("Altholz", 1))
    ringe = []
    for y, a, b, kipp in ((0.16, 0.92, 0.40, 0.0), (0.29, 0.93, 0.405, 0.012), (0.36, 0.84, 0.32, 0.02)):
        ringe.append([(x, y + rnd.uniform(-kipp, kipp), z) for x, z in
                      ((a, -b * 0.7), (a, b * 0.7), (a * 0.6, b), (-a * 0.6, b), (-a, b * 0.7), (-a, -b * 0.7),
                       (-a * 0.6, -b), (a * 0.6, -b))][::-1])
    F.loft(n, ringe, "stroh", "lager", unten=False, unten_flach=("Altholz", 2))

    def halm(mx, my, mz, laenge, dick, gier, neig, daten):
        m = lage(mx, my, mz, gier=gier, roll=neig)
        profil = [(-dick, -dick * 0.45), (dick, -dick * 0.45), (0.0, dick * 0.9)]
        F.strang(n, profil, -laenge / 2, laenge / 2, "halm", "h", m=m, daten=daten)

    def bueschel(x, y, z, gier, laenge, neig, daten):
        """Drei duenne Halme aus einem Punkt: liest als Stroh, nicht als Holzspan."""
        for k, dg in enumerate((-17, 0, 19)):
            a = math.radians(gier + dg)
            halm(x + math.cos(a) * laenge / 2, y + 0.008 * k, z - math.sin(a) * laenge / 2,
                 laenge * (1.0 - 0.12 * k), 0.015, gier + dg, neig, daten + k)

    bueschel(-0.52, 0.375, -0.14, 8, 0.36, 3, 1)                          # am Kopfende obenauf
    bueschel(-0.5, 0.37, 0.2, -12, 0.34, 2, 4)
    bueschel(-0.55, 0.3, 0.42, -68, 0.27, -34, 7)                         # ueber die Vorderkante
    bueschel(-0.3, 0.29, 0.44, -112, 0.24, -30, 10)
    bueschel(0.9, 0.34, -0.12, -4, 0.25, -18, 13)                         # ueber das Fussende
    bueschel(-0.62, 0.015, 0.66, -18, 0.26, 0, 16)                        # auf den Boden gefallen
    bueschel(-0.33, 0.385, -0.08, 24, 0.34, 4, 19)
    bueschel(-0.28, 0.375, 0.27, -28, 0.3, -6, 22)
    kx = lage(-0.69, 0.43, -0.02, gier=7) @ Matrix.Rotation(math.radians(90), 4, "X")
    kissen = [F.oval(-0.33, 0.07, 0.05, 0.05, 6), F.oval(-0.24, 0.15, 0.10, 0.09, 6), F.oval(0.22, 0.14, 0.10, 0.09, 6),
              F.oval(0.33, 0.06, 0.05, 0.05, 6)]
    F.loft(n, kissen, "sack", "kissen", m=kx)

    # Decke: sieben Bahnen laengs, abwechselnd Ruecken und Tal; vorn faellt sie ueber die Kante, Saum ungleich
    xs = (0.0, 0.14, 0.29, 0.45, 0.60, 0.75, 0.89)                     # Fusshaelfte: am Kopf bleibt Stroh
    hoch = (0.035, -0.022, 0.045, -0.028, 0.038, -0.02, 0.012)              # Falten oben
    vor = (0.05, -0.012, 0.075, -0.008, 0.065, -0.01, 0.03)                 # Falten im Fall
    saum = (0.20, 0.05, 0.16, 0.02, 0.19, 0.07, 0.13)
    versatz = (-0.07, -0.02, 0.0, 0.015, 0.0, -0.01, 0.01)                  # Kopfkante schraeg, umgeschlagen
    gitter = []
    for i, x in enumerate(xs):
        f, v = hoch[i], vor[i]
        x0 = x + (versatz[i] if i else 0.0)
        reihen = [(x0, 0.37, -0.46), (x0, 0.455 + f, -0.25), (x, 0.445 + f * 0.6, 0.04), (x, 0.47 + f, 0.29),
                  (x, 0.43 + f * 0.7, 0.485 + v * 0.3), (x, 0.28, 0.53 + v), (x + 0.02 * (i % 2), saum[i], 0.525 + v * 1.25)]
        gitter.append([Vector(p) for p in reihen])
    for j in (0, 1, 2, 3, 4):                                               # Umschlag am Kopfende liegt hoeher
        gitter[0][j] = gitter[0][j] + Vector((0.0, 0.03, 0.0))
    ende = tuch(n, gitter, 0.028, "decke", "d")

    def wolle(t):
        s = np.interp(t.x, xs, (3.6, 1.5, 3.9, 1.4, 3.7, 1.6, 3.0))          # Faltenruecken hell, Taeler dunkel
        s = s + 0.5 * (t.ny > 0.93) - 0.7 * (t.y < 0.2)
        t.setzen(None, "Eisen", s)
        nah_saum = ende - t.v                                               # zwei Webstreifen ueber dem Saum
        t.setzen(((nah_saum > 0.045) & (nah_saum < 0.085)) | ((nah_saum > 0.125) & (nah_saum < 0.15)), "Eisen", 4.2)
        t.setzen(nah_saum < 0.016, "Eisen", 1.0)
        t.setzen((np.abs(t.x - 0.43) < 0.075) & (np.abs(t.z - 0.1) < 0.07) & (t.ny > 0.5), "Altholz", 3.0)
    return n, {"holz_x": M.holz(2.0, achse="u", kante="v"), "holz_z": M.holz(1.9, achse="u"),
               "pfosten": M.holz(2.2, achse="v", kante="u"), "stroh": R1.stroh(5.2), "halm": R1.stroh(6.6),
               "sack": R1.stoff("Wachsleinen", 1.6, True), "decke": wolle}


def gittertuer():
    """Fluegel wie in Runde 1, Staebe 9,5 cm: je Stab ein heller Streifen und eine dunkle Kante, damit er vor dem dunklen Gang
    wie vor der hellen Wand steht."""
    n, maler = R1.gittertuer()
    for f in n.flaechen:                                                    # Staebe von 7 auf 9,5 cm verbreitern
        if f["tag"] == "stab" and f["node"] == "leaf":
            xs = [p.x for p in f["pts"]]
            mitte = min((-0.5, -0.25, 0.0, 0.25, 0.5), key=lambda m: abs(m - sum(xs) / len(xs)))
            if max(abs(x - mitte) for x in xs) < 0.05:
                f["pts"] = [Vector((mitte + (p.x - mitte) * 1.35, p.y, p.z)) for p in f["pts"]]

    def stab(t):
        innen = t.nz > 0.5                                              # Seite zur Zelle: heller, vor ihr liegt der Gang
        halb = (t.u - t.u0) < (t.u1 - t.u0) * np.where(innen, 0.75, 0.66)
        s = np.where(halb, np.where(innen, 5.0, 4.3), 0.5)
        s = s - 0.8 * ((t.rauschen(19.0, 2) > 0.35) & ~innen)
        t.setzen(None, "Eisen", s)
        t.setzen((t.rauschen(10.0, 9) > 0.55) & ~halb, "Rost", 1.0)

    def band(t):
        oben = (t.v - t.v0) > (t.v1 - t.v0) * np.where(t.nz > 0.5, 0.35, 0.5)
        s = np.where(oben, np.where(t.nz > 0.5, 5.0, 4.3), 0.7)
        t.setzen(None, "Eisen", s - 0.8 * ((t.rauschen(19.0, 2) > 0.35) & (t.nz <= 0.5)))
        t.setzen((t.rauschen(10.0, 9) > 0.55) & ~oben, "Rost", 1.0)
    maler.update({"stab": stab, "band": band, "rahmen": R1.eisen(4.0, 0.6), "platte": R1.eisen_platte(3.0)})
    return n, maler


GEAENDERT = {
    "wand_ketten": wand_ketten,
    "wand_ketten_gorm": wand_ketten_gorm,
    "kerkerkette": kerkerkette,
    "teller": teller,
    "strohbett": strohbett,
    "gittertuer": gittertuer,
}
STUECKE = dict(R1.STUECKE)
STUECKE.update(GEAENDERT)


def bauen(name, ordner, schattiert=True):
    netz, maler = STUECKE[name]()
    os.makedirs(ordner, exist_ok=True)
    return PB.bauen(netz, name, R1.PALETTE, maler, ordner, schattiert=schattiert, boden=name not in R1.OHNE_BODEN,
                    max_farben=32)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(GEAENDERT)
    ordner = os.path.join(HIER, "modell")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pfad = os.path.join(ordner, "kennzahlen.json")
    alt = {}
    for quelle in (os.path.join(HIER, "modell", "kennzahlen.json"), pfad):
        if os.path.exists(quelle):
            alt.update({e["name"]: e for e in json.load(open(quelle, encoding="utf-8"))})
    for name in nur:
        z = bauen(name, ordner)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
        alt[name] = {k: v for k, v in z.items() if k != "objekte"}
    PB.kennzahlen_schreiben([alt[n] for n in STUECKE if n in alt], pfad)


if __name__ == "__main__":
    main()
