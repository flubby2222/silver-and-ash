"""Unverändert bis auf die Pfade aus der Probe Props-Paket 3 (#1473) übernommen; hier nur die Bausteine für kettenwand_bauen.py.

Props Paket 3 (#1473): die Kerkerzelle - acht Probestuecke.

Aufruf: blender --background --python-exit-code 1 --python props.py [-- --ordner ZIEL --flach --ohne-motiv --nur ...]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/.

Achsen wie im Spiel (y oben, z vorn). Ursprung: am Boden, bei den Wandstuecken auf der Wandflucht (z = 0, die
Quader stehen 5 bis 6 cm davor), bei der Haengekette am Deckenpunkt (sie haengt nach unten ins Minus).
Formen: tools/models/prop_formen.py (ab diesem Paket Kettenglied, Fessel, Ring), Maler: prop_maler.py.
"""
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
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, lage  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PX = M.PX
MOTIV = [True]                  # Kratzspuren, Striche und Risse (Art Bible, Regel 37: erste Runde auch ohne)

# Kettenmasse (Laenge, Breite, Drahtstaerke). Gorm: genau die Glieder, die er selbst traegt (tools/models/gorm.py).
KETTE = (0.22, 0.14, 0.046)
KETTE_GORM = (0.30, 0.19, 0.072)
KETTE_WAND = (0.24, 0.16, 0.056)
HAND_R = 0.09                   # Innenradius der Fessel: Handgelenk eines 1,8-m-Menschen
HAND_GORM = 0.215               # Gorms Handgelenk (gorm_base: Unterarm 0,18, Handschelle 0,22)


# ================================================================================================================ Maler
def eisen(stufe=2.2, rost=0.42, licht=False):
    """Eisen C (#1401): dunkel, matt, wenig Rost in Flecken; die Deckflaechen hellt die gebackene Schattierung auf."""
    def maler(t):
        s = np.full(t.n, float(stufe))
        n = t.rauschen(19.0, 2)
        s += 0.8 * (n > 0.3) - 0.8 * (n < -0.3)
        t.setzen(None, "Eisen", s)
        r = (t.rauschen(10.0, 9) > rost) & (t.ny < 0.5)
        t.setzen(r, "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
        if licht:                                                    # helle Kante: Stab hebt sich vom Dunkel ab
            t.setzen((t.u - t.u0 < 1.2 * PX) & (np.abs(t.ny) < 0.5), "Eisen", 4.4)
    return maler


def eisen_platte(stufe=2.4):
    """Genietete Platte: helle Oberkante, dunkler Saum, vier Niete."""
    def maler(t):
        eisen(stufe)(t)
        vorn = t.nz > 0.7
        du, dv = t.u - t.u0, t.v - t.v0
        W, H = t.u1 - t.u0, t.v1 - t.v0
        rand = vorn & ((du < 1.3 * PX) | (du > W - 1.3 * PX) | (dv < 1.3 * PX))
        t.setzen(rand, "Eisen", 1.0)
        t.setzen(vorn & (dv > H - 1.3 * PX), "Eisen", 4.6)
        niet = vorn & (np.minimum(du, W - du) > 1.5 * PX) & (np.minimum(du, W - du) < 4.0 * PX) & \
            (np.minimum(dv, H - dv) > 1.5 * PX) & (np.minimum(dv, H - dv) < 4.0 * PX)
        t.setzen(niet, "Eisen", 4.8)
    return maler


def quaderstein(basis=11.4, motive=(), rost=()):
    """Behauener Quader einer Wandplatte: eigener Ton je Stein, Fuge ringsum, Lichtzeile oben. rost: [x, y] der
    Ankerplatten (Rostfahne darunter). motive: Linienzuege [(x, y)], dunkel eingeritzt mit heller Kante."""
    def maler(t):
        s = np.full(t.n, float(basis))
        s += (M.zufall(t.daten * 1.7) - 0.5) * 2.2
        a = t.rauschen(5.0, 41)
        s += 0.9 * (a > 0.24) - 0.9 * (a < -0.26)
        s -= 2.6 * (t.rauschen(16.0, 43) > 0.66)
        vorn = t.nz > 0.7
        s[vorn & (t.v1 - t.v < 2 * PX)] += 1.8
        s[vorn & (t.u - t.u0 < PX)] -= 3.0
        s[vorn & (t.v - t.v0 < PX)] -= 3.4
        s[vorn & (t.u1 - t.u < PX)] -= 1.2
        t.setzen(None, "Stein", s)
        for x, y in rost:                                             # Rost, der seit Jahren herablaeuft
            breit = 0.055 + 0.02 * np.clip(t.rauschen(9.0, 45, streck=(1.0, 6.0, 1.0)), -1, 1)
            fahne = vorn & (np.abs(t.x - x - 0.015 * t.rauschen(4.0, 46)) < breit) & (t.y < y) & \
                (t.y > y - 0.34 - 0.2 * M.zufall(x * 13 + y))
            t.setzen(fahne & (t.rauschen(13.0, 47, streck=(1.0, 5.0, 1.0)) > -0.15), "Rost", 1.0)
        if MOTIV[0]:
            for zug in motive:
                hell = M.an_linie(t, [(x + PX, y - PX) for x, y in zug], breite=0.7 * PX) & vorn
                t.setzen(hell, "Stein", 13.6)
                t.setzen(M.an_linie(t, zug, breite=0.65 * PX) & vorn, "Stein", 5.0)
    return maler


def stroh(basis=5.4):
    """Strohhalme laengs: helle und dunkle Straehnen je Buendel, Enden dunkler. Stumpfes Oliv-Braun, kein Gelb."""
    def maler(t):
        s = np.full(t.n, float(basis))
        s += (M.zufall(t.daten * 2.3) - 0.5) * 2.4
        P = np.stack([t.u * 3.0, t.v * 46.0, t.daten * 5.1], 1) + 3.7
        n = PB.TB.rauschen3(P, 1.0, 5)
        s += 1.4 * (n > 0.24) - 1.7 * (n < -0.22)
        W = t.u1 - t.u0
        s[((t.u - t.u0 < 3 * PX) | (t.u1 - t.u < 3 * PX)) & (W > 8 * PX)] -= 0.9
        t.setzen(None, "Altholz", s)
    return maler


def stoff(reihe="Wachsleinen", stufe=1.4, streifen=False):
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(6.0, 51)
        s += 0.8 * (a > 0.2) - 0.8 * (a < -0.22)
        s -= 1.3 * (t.rauschen(13.0, 52) > 0.55)
        s[t.v - t.v0 < 2 * PX] -= 1.0
        if streifen:
            s[np.abs(np.mod(t.u - t.u0, 0.3) - 0.15) < 1.5 * PX] += 1.6
        t.setzen(None, reihe, s)
    return maler


def decke():
    """Verschlissene Wolldecke: stumpfes, dunkles Graubraun, ein geflickter Fleck, Loecher am Saum."""
    def maler(t):
        s = np.full(t.n, 4.2)
        falte = np.sin(t.z * 26.0 + t.x * 9.0 + 1.3 * t.rauschen(5.0, 55))
        s += 2.2 * (falte > 0.45) - 2.0 * (falte < -0.5)
        t.setzen(None, "Stein", s - 0.6 * (t.rauschen(12.0, 56) > 0.3))
        fleck = (np.abs(t.x - 0.56) < 0.085) & (np.abs(t.z - 0.12) < 0.075) & (t.ny > 0.5)
        t.setzen(fleck, "Altholz", 3.0)
        t.setzen((t.rauschen(14.0, 57) > 0.62) & (t.y < 0.3), "Tiefe", 0)
    return maler


def ton(stufe=3.4):
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(9.0, 61)
        s += 0.8 * (a > 0.22) - 0.8 * (a < -0.24)
        s[(np.abs(t.y - 0.14) < 1.2 * PX)] += 1.6                       # helle Schulterlinie
        s[t.y < 0.025] -= 1.0
        t.setzen(None, "Ton", s)
    return maler


def brot():
    def maler(t):
        s = np.full(t.n, 5.0)
        a = t.rauschen(18.0, 63)
        s += 0.9 * (a > 0.2) - 0.9 * (a < -0.2)
        t.setzen(None, "Altholz", s + (t.ny > 0.5) * 1.4)
        t.setzen((t.rauschen(11.0, 64) > 0.45) & (t.ny > 0.2), "Wachsleinen", 0.0)       # Schimmel
    return maler


def knochen(stufe=2.6):
    def maler(t):
        s = np.full(t.n, float(stufe))
        s += 0.8 * (t.rauschen(14.0, 65) > 0.2)
        t.setzen(None, "Wachsleinen", s)
    return maler


# ============================================================================================================== Bausteine
def anker(n, x, y, z, breite, R, s, feld):
    """Genietete Ankerplatte auf dem Quader, Kloben und haengender Ring. Liefert die Unterkante des Rings."""
    F.block(n, x - breite / 2, x + breite / 2, y - breite / 2, y + breite / 2, z - 0.004, z + 0.022, "platte",
            feld, verdeckt=("-z",), ersatz=("Eisen", 1))
    k = R * 0.62
    F.block(n, x - k / 2, x + k / 2, y - k * 0.5, y + k * 0.6, z + 0.016, z + 0.03 + s * 1.3, "eisen", feld + "k")
    zr = z + 0.02 + s * 0.8
    mitte = y - R + s * 0.3
    F.eisenring(n, Matrix.Translation((x, mitte, zr)), R, s, "eisen", feld + "r", seg=6)
    return mitte - R - s / 2


def wandkette(n, x, y_ring, z, breite, R, s_ring, glieder, kette, r_hand, hoehe, dicke, feld, schwung=0.0, gier=0.0):
    """Anker, senkrecht haengende Kette und offene Fessel. Liefert die Fessel-Mitte."""
    unten = anker(n, x, y_ring, z, breite, R, s_ring, feld)
    L, W, s = kette
    zk = z + 0.02 + s_ring * 0.8
    ende = F.kette_hang(n, x, unten + s * 1.7, zk, glieder, L, W, s, "eisen", feld + "c", zuerst=1)
    R_aussen = r_hand + dicke
    mitte = Vector((x, ende - R_aussen + s * 0.9, zk + 0.004))
    F.manschette(n, Matrix.Translation(mitte) @ Matrix.Rotation(gier, 4, "Y") @ Matrix.Rotation(schwung, 4, "Z"),
                 r_hand, hoehe, dicke, 14, "fessel", feld + "f", seg=6)
    return mitte


def quaderwand(n, lagen, tiefe):
    """Lagen [(y0, y1, [x-Grenzen])] zu Quadern; jeder Stein steht seine `tiefe` vor der Wand."""
    i = 0
    for y0, y1, xs in lagen:
        for x0, x1 in zip(xs, xs[1:]):
            i += 1
            z1 = tiefe - 0.008 * (i % 3 == 0)
            F.block(n, x0, x1, y0, y1, -0.02, z1, "stein", "q%d" % i, daten=i, verdeckt=("-z",), ersatz=("Stein", 5))


# ================================================================================================================ Stuecke
def gesims(n, x0, x1, y0, y1, tiefe, name):
    """Deckstein bzw. Sockel: steht weiter vor als die Quader und rahmt die Platte mit einem Schatten."""
    F.block(n, x0, x1, y0, y1, -0.02, tiefe, "gesims", name, verdeckt=("-z",), ersatz=("Stein", 5))


def wand_ketten():
    """Fuer einen Menschen (1,8 m): Ringe auf 1,98 m, offene Handfesseln auf 1,3 m, eine Fusskette zum Boden."""
    n = Netz()
    n.gruppe("body")
    quaderwand(n, [(0.0, 0.44, [-0.82, -0.14, 0.76]), (0.44, 0.9, [-0.70, 0.22, 0.84]),
                   (0.9, 1.36, [-0.84, -0.20, 0.72]), (1.36, 1.82, [-0.72, 0.12, 0.82]),
                   (1.82, 2.24, [-0.80, -0.04, 0.70])], 0.052)
    gesims(n, -0.9, 0.9, 2.24, 2.36, 0.11, "g0")
    z = 0.052
    L, W, s = KETTE
    haende = [wandkette(n, x, 2.02, z, 0.22, 0.08, 0.044, g, KETTE_WAND, HAND_R, 0.11, 0.055, "a%d" % i, schwung=sw)
              for i, (x, g, sw) in enumerate(((-0.5, 3, 0.16), (0.5, 3, -0.12)))]
    # Fusskette: Ring dicht ueber dem Boden, drei Glieder nach vorn, Fessel liegt flach
    unten = anker(n, 0.04, 0.40, z, 0.17, 0.062, 0.032, "fuss")
    F.kette_hang(n, 0.04, unten + s * 1.7, z + 0.05, 1, L, W, s, "eisen", "fc", zuerst=1)
    enden = F.kette_boden(n, [(0.05, z + 0.06), (0.14, 0.22), (0.3, 0.33), (0.45, 0.36)], L, W, s, "eisen", "fb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.1, 0.026, p.z + d.z * 0.1) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.085, 0.05, 0.036, 70, "fessel", "ff", seg=6)
    rost = [(-0.5, 1.93), (0.5, 1.93), (0.04, 0.33)]
    striche = [[(0.02 + k * 0.055, 1.62), (0.03 + k * 0.055, 1.46)] for k in range(4)]
    striche += [[(-0.01, 1.48), (0.22, 1.60)]]
    striche += [[(0.02 + k * 0.055, 1.30), (0.02 + k * 0.055, 1.16)] for k in range(3)]
    maler = {"gesims": M.stein(8.0), "stein": quaderstein(11.6, striche, rost), "platte": eisen_platte(2.4), "eisen": eisen(2.0),
             "fessel": eisen(2.6, 0.3)}
    del haende
    return n, maler


def wand_ketten_gorm():
    """Fuer Gorm (3,2 m): Ringe auf 3,1 m, Fesseln so weit wie seine Handschellen, seine eigenen Kettenglieder."""
    n = Netz()
    n.gruppe("body")
    quaderwand(n, [(0.0, 0.64, [-1.34, -0.30, 0.62, 1.28]), (0.64, 1.30, [-1.22, -0.62, 0.34, 1.36]),
                   (1.30, 1.98, [-1.36, -0.24, 1.24]), (1.98, 2.66, [-1.24, 0.30, 1.34]),
                   (2.66, 3.32, [-1.32, -0.44, 0.56, 1.26])], 0.075)
    gesims(n, -1.44, 1.44, 3.32, 3.48, 0.16, "g0")
    z = 0.075
    L, W, s = KETTE_GORM
    for i, (x, g, sw) in enumerate(((-0.78, 3, 0.1), (0.78, 3, -0.08))):
        wandkette(n, x, 3.08, z, 0.42, 0.15, 0.075, g, KETTE_GORM, HAND_GORM, 0.2, 0.078, "a%d" % i, schwung=sw)
    unten = anker(n, 0.0, 0.66, z, 0.34, 0.125, 0.062, "fuss")
    F.kette_hang(n, 0.0, unten + s * 1.6, z + 0.09, 1, L, W, s, "eisen", "fc", zuerst=1)
    enden = F.kette_boden(n, [(0.02, z + 0.12), (0.1, 0.36), (0.34, 0.56), (0.62, 0.6)], L, W, s, "eisen", "fb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.22, 0.07, p.z + d.z * 0.22) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.22, 0.13, 0.065, 68, "fessel", "ff", seg=6)
    rost = [(-0.78, 2.9), (0.78, 2.9), (0.0, 0.52)]
    kratz = [[(-0.2 + k * 0.13, 2.28 - k * 0.04), (-0.06 + k * 0.13, 1.88 - k * 0.03)] for k in range(3)]
    risse = [[(-0.57, 3.12), (-0.40, 3.02), (-0.32, 3.10), (-0.16, 3.04)],
             [(-0.99, 3.10), (-1.12, 2.92), (-1.10, 2.78), (-1.22, 2.62)],
             [(0.99, 3.00), (1.10, 2.86), (1.24, 2.88)], [(0.62, 2.9), (0.52, 2.72), (0.55, 2.56), (0.42, 2.42)]]
    maler = {"gesims": M.stein(8.0), "stein": quaderstein(11.6, kratz + risse, rost), "platte": eisen_platte(2.6), "eisen": eisen(2.4),
             "fessel": eisen(3.0, 0.32)}
    return n, maler


def kerkerkette():
    """Kugel und Kette: eiserne Kugel, neun Glieder in einer Schlinge, offene Fussfessel."""
    n = Netz()
    n.gruppe("body")
    r = 0.155
    profil = [(0.0, 0.0), (0.085, 0.02), (0.14, 0.085), (r, 0.155), (0.14, 0.228), (0.09, 0.285), (0.0, 0.31)]
    n.drehkoerper(profil, 10, lage(-0.46, 0.0, -0.1), "kugel", "kugel", glatt=True, start=-90)
    # Oese oben, leicht zur Kette geneigt
    F.eisenring(n, lage(-0.36, 0.285, -0.075, gier=20, roll=-38), 0.05, 0.034, "eisen", "oese", seg=6)
    L, W, s = KETTE
    F.kette_hang(n, -0.29, 0.27, -0.055, 1, L, W, s, "eisen", "kh")
    enden = F.kette_boden(n, [(-0.3, -0.04), (-0.16, 0.14), (0.1, 0.2), (0.28, 0.04), (0.34, -0.14),
                              (0.5, -0.2)], L, W, s, "eisen", "kb")
    (_, _), (p, d) = enden
    F.manschette(n, lage(p.x + d.x * 0.095, 0.03, p.z + d.z * 0.095) @ Matrix.Rotation(math.atan2(d.x, d.z), 4, "Y")
                 @ Matrix.Rotation(math.radians(90), 4, "X"), 0.088, 0.058, 0.04, 72, "fessel", "ff", seg=6)

    def kugel(t):
        eisen(1.8, 0.5)(t)
        t.setzen(np.abs(t.y - 0.155) < 1.5 * PX, "Eisen", 0.6)           # Gussnaht
        t.setzen((t.ny > 0.45) & (t.rauschen(30.0, 8) > -0.3), "Eisen", 4.4)      # stumpfes Oberlicht

    def glieder(t):
        eisen(2.2)(t)
        t.setzen(t.ny > 0.8, "Eisen", 3.8)
    return n, {"kugel": kugel, "eisen": glieder, "fessel": eisen(2.8, 0.3)}


def teller():
    """Holzteller mit Brotkanten und Knochen, daneben ein Tonkrug (damit das Stueck auf 9 m eine Hoehe hat)."""
    n = Netz()
    n.gruppe("body")
    n.drehkoerper([(0.0, 0.0), (0.15, 0.0), (0.205, 0.045), (0.172, 0.047), (0.138, 0.022), (0.0, 0.022)], 10,
                  lage(-0.09, 0.0, 0.03), "teller", "teller", start=-90)

    def brocken(mx, mz, a, b, h, gier, name):
        m = lage(mx, 0.02, mz, gier=gier)
        ringe = [F.oval(0.0, a * 0.85, b * 0.85, b * 0.85, 6), F.oval(h * 0.55, a, b, b, 6),
                 F.oval(h, a * 0.6, b * 0.6, b * 0.55, 6, faktoren=(1.0, 1.15, 0.9, 1.0, 0.85, 1.1))]
        F.loft(n, ringe, "brot", name, m=m, unten=False, unten_flach=("Altholz", 3))
    brocken(-0.135, 0.03, 0.085, 0.06, 0.085, 24, "b1")
    brocken(-0.01, -0.02, 0.055, 0.042, 0.055, -40, "b2")
    F.knochen(n, (-0.14, 0.038, 0.13), (0.01, 0.038, 0.11), 0.014, "bein", "kn", daten=1)
    krug = lage(0.21, 0.0, -0.08)
    n.drehkoerper([(0.0, 0.0), (0.072, 0.0), (0.108, 0.085), (0.09, 0.17), (0.048, 0.215), (0.07, 0.265),
                   (0.048, 0.268), (0.034, 0.235), (0.0, 0.23)], 8, krug, "ton", "krug", start=-90)
    n.rohr([(0.265, 0.245, -0.08), (0.345, 0.225, -0.08), (0.355, 0.145, -0.08), (0.29, 0.09, -0.08)], 0.019, 4,
           "ton", "henkel")

    def holzteller(t):
        M.holz(5.2, brett=0.8, strich=1.0, achse="u")(t)
        r = np.hypot(t.x + 0.09, t.z - 0.03)
        t.setzen((r > 0.165) & (t.ny > -0.2), "Altholz", 7.0)              # heller Rand
        t.setzen((r < 0.135) & (t.ny > 0.5), "Altholz", 2.6)             # Mulde
    return n, {"teller": holzteller, "brot": brot(), "bein": knochen(2.6), "ton": ton(4.2)}


def strohbett():
    """Bettgestell aus Bohlen, Stroh aus einzelnen Buendeln, Sackkissen, verschlissene Decke."""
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
    # Grundlage aus Stroh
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

    # Buendel obenauf (quer und laengs) und Buschel, die ueber den Rand haengen
    for i in range(22):
        halm(rnd.uniform(-0.45, 0.72), rnd.uniform(0.355, 0.41), rnd.uniform(-0.28, 0.28), rnd.uniform(0.28, 0.5),
             rnd.uniform(0.018, 0.028), rnd.uniform(-38, 38), rnd.uniform(-9, 9), i + 1)
    for i, x in enumerate((-0.55, -0.12, 0.2, 0.52, 0.74)):
        for k in range(2):
            halm(x + k * 0.07 + rnd.uniform(-0.04, 0.04), 0.27, 0.49 + rnd.uniform(0, 0.03), rnd.uniform(0.2, 0.3),
                 0.02, 90 + rnd.uniform(-28, 28), 0, 40 + i * 2 + k)
    for k in range(5):                                                   # ueber das Fussende hinaus
        halm(0.99 + rnd.uniform(0, 0.08), 0.27 + rnd.uniform(-0.02, 0.03), -0.3 + k * 0.15, rnd.uniform(0.22, 0.32),
             0.021, rnd.uniform(-30, 30), rnd.uniform(-28, -6), 60 + k)
    for k in range(3):                                                   # auf den Boden gefallen
        halm(rnd.uniform(-0.5, 1.0), 0.015, rnd.uniform(0.56, 0.7), rnd.uniform(0.2, 0.34), 0.022,
             rnd.uniform(-60, 60), 0, 70 + k)
    for k, (hx, hz) in enumerate(((-0.3, -0.22), (0.02, -0.3), (-0.12, 0.18), (0.82, -0.12))):     # abstehende Halme brechen die Kante
        halm(hx, 0.44, hz, rnd.uniform(0.2, 0.28), 0.017, rnd.uniform(-70, 70), rnd.uniform(24, 40), 90 + k)
    # Kissen: zusammengerollter Sack am Kopfende
    kx = lage(-0.69, 0.43, -0.02, gier=7) @ Matrix.Rotation(math.radians(90), 4, "X")
    kissen = [F.oval(-0.33, 0.07, 0.05, 0.05, 6), F.oval(-0.24, 0.15, 0.10, 0.09, 6), F.oval(0.22, 0.14, 0.10, 0.09, 6),
              F.oval(0.33, 0.06, 0.05, 0.05, 6)]
    F.loft(n, kissen, "sack", "kissen", m=kx)
    # Decke: liegt ueber dem Fussteil und haengt vorn herab
    F.strang(n, [(-0.38, 0.375), (0.40, 0.385), (0.46, 0.43), (0.25, 0.505), (0.08, 0.425), (-0.1, 0.495),
                 (-0.24, 0.43), (-0.38, 0.415)], 0.2, 0.76, "decke", "d1")
    n.prisma([(0.2, 0.44), (0.76, 0.44), (0.74, 0.17), (0.66, 0.24), (0.57, 0.08), (0.46, 0.21), (0.35, 0.12),
              (0.27, 0.27), (0.22, 0.2)], 0.022, Matrix.Translation((0, 0, 0.502)), "decke", "d2")
    maler = {"holz_x": M.holz(2.0, achse="u", kante="v"), "holz_z": M.holz(1.9, achse="u"),
             "pfosten": M.holz(2.2, achse="v", kante="u"), "stroh": stroh(5.0), "halm": stroh(6.4),
             "sack": stoff("Wachsleinen", 1.6, True), "decke": decke()}
    return n, maler


def eisenkaefig():
    """Achteckiger Kaefig fuer einen Menschen: Bodenplatte, acht Staebe, zwei Reifen, spitze Haube mit Oese, Tuer
    mit Angeln und Kastenschloss."""
    n = Netz()
    n.gruppe("body")
    R = 0.50
    ecke = [(R * math.cos(math.radians(22.5 + 45 * i)), R * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    n.drehkoerper([(0.0, 0.0), (R + 0.06, 0.0), (R + 0.06, 0.055), (R + 0.025, 0.085), (0.0, 0.085)], 8,
                  lage(), "platte", "boden", start=22.5)
    for i, (x, z) in enumerate(ecke):
        F.block(n, -0.026, 0.026, 0.07, 1.74, -0.026, 0.026, "stab", "st", m=lage(x, 0, z, gier=-(22.5 + 45 * i)))
    for k, y in enumerate((0.86, 1.70)):
        q = [(R - 0.042, y - 0.032), (R + 0.042, y - 0.032), (R + 0.042, y + 0.032), (R - 0.042, y + 0.032)]
        n.ring(q, 8, lage(), "reif", "reif%d" % k, start=22.5, spiegeln=False)
    for i, (x, z) in enumerate(ecke):                                   # Haube: Spitzbogenrippen
        n.rohr([(x, 1.72, z), (x * 0.82, 1.99, z * 0.82), (x * 0.46, 2.17, z * 0.46), (x * 0.06, 2.27, z * 0.06)],
               0.03, 4, "stab", "rippe")
    F.block(n, -0.065, 0.065, 2.23, 2.33, -0.065, 0.065, "platte", "knauf")
    F.eisenring(n, lage(0, 2.39, 0), 0.072, 0.036, "stab", "oese", seg=8)
    # Tuer auf der Vorderseite (zwischen den Ecken 1 und 2, z vorn)
    za = R * math.cos(math.radians(22.5))
    b = R * math.sin(math.radians(22.5))
    zt = za + 0.03
    for y, name in ((0.20, "tu"), (0.98, "tm"), (1.60, "to")):
        F.block(n, -b - 0.01, b + 0.01, y - 0.028, y + 0.028, zt - 0.02, zt + 0.022, "reif", name)
    for x, name in ((-0.063, "t1"), (0.063, "t2")):
        F.block(n, x - 0.02, x + 0.02, 0.2, 1.6, za - 0.02, za + 0.018, "stab", name)
    for y, name in ((0.42, "a1"), (1.38, "a2")):
        F.block(n, -b - 0.035, -b + 0.035, y - 0.075, y + 0.075, zt - 0.035, zt + 0.045, "platte", name)
    F.block(n, b - 0.12, b + 0.035, 0.86, 1.10, zt - 0.02, zt + 0.07, "platte", "schloss")

    def schloss(t):
        eisen_platte(2.8)(t)
        x = b - 0.042
        t.setzen((t.nz > 0.7) & (np.hypot(t.x - x, t.y - 0.995) < 2.0 * PX) & (np.abs(t.y - 0.98) < 0.05), "Tiefe", 0)
        t.setzen((t.nz > 0.7) & (np.abs(t.x - x) < 1.1 * PX) & (t.y > 0.93) & (t.y < 0.995), "Tiefe", 0)
    return n, {"platte": schloss, "stab": eisen(2.4, licht=True), "reif": eisen(3.0, 0.36)}


def haengekette():
    """Von der Decke: Schlussstein mit Ring, zehn Glieder senkrecht, grosser Haken. Ursprung am Deckenpunkt."""
    n = Netz()
    n.gruppe("body")
    n.drehkoerper([(0.0, -0.075), (0.17, -0.072), (0.245, -0.03), (0.245, 0.0), (0.0, 0.0)], 8, lage(), "stein",
                  "stein", start=22.5)
    F.block(n, -0.085, 0.085, -0.095, -0.06, -0.085, 0.085, "platte", "pl")
    F.eisenring(n, Matrix.Translation((0, -0.15, 0)), 0.075, 0.042, "eisen", "ring", seg=6)
    L, W, s = 0.26, 0.17, 0.056
    ende = F.kette_hang(n, 0.0, -0.195 + s * 0.4, 0.0, 8, L, W, s, "eisen", "c", zuerst=1)
    y = ende - 0.035 + s
    F.eisenring(n, Matrix.Translation((0, y - 0.03, 0)), 0.066, 0.046, "haken", "wirbel", seg=6)
    y -= 0.11
    g = 1.45
    pts = [(px * g, y + 0.03 + (py - 0.03) * g, 0) for px, py in ((0.0, 0.03), (0.0, -0.13), (0.035, -0.235),
           (0.115, -0.285), (0.19, -0.245), (0.21, -0.15), (0.185, -0.07))]
    n.rohr(pts, [0.05, 0.054, 0.056, 0.056, 0.046, 0.03, 0.004], 5, "haken", "haken")
    return n, {"stein": M.stein(8.6), "platte": eisen_platte(2.4), "eisen": eisen(2.2), "haken": eisen(3.4, 0.62)}


def gittertuer():
    """Fluegel fuer die Oeffnung der Tueren (tools/models/door.py, verschlossene Tuer): 1,67 m breit, Kaempfer 2,0 m,
    Scheitel 3,22 m, Drehpunkt (0,73 0 0). Knoten "leaf" (Gitter mit Angeln) und "lock" (Riegel und Haengeschloss)."""
    n = Netz()
    n.gruppe("leaf", (0.73, 0.0, 0.0))
    hw, spring, apex = 0.835, 2.0, 3.22
    c = ((apex - spring) ** 2 - hw ** 2) / (2 * hw)
    R = hw + c

    def bogen_y(x):
        return spring + math.sqrt(max((R - 0.045) ** 2 - (abs(x) + c) ** 2, 0.0))

    for sx, name in ((1, "pr"), (-1, "pl")):
        F.block(n, min(sx * hw, sx * (hw - 0.085)), max(sx * hw, sx * (hw - 0.085)), 0.02, spring + 0.03,
                -0.045, 0.045, "rahmen", name)
        pts = []
        for i in range(6):
            a = math.atan2(apex - spring, c) * i / 5
            pts.append((sx * (-c + (R - 0.045) * math.cos(a)), spring + (R - 0.045) * math.sin(a), 0.0))
        n.rohr(pts, 0.057, 4, "rahmen", "bg" + name)
    for y, h, name in ((0.03, 0.11, "r0"), (1.02, 0.10, "r1"), (1.98, 0.09, "r2")):
        F.block(n, -hw + 0.04, hw - 0.04, y, y + h, -0.038, 0.038, "band", name)
    for i, x in enumerate((-0.5, -0.25, 0.0, 0.25, 0.5)):        # wenige, dicke Staebe: nichts flimmert, 18 cm Luft
        F.block(n, x - 0.035, x + 0.035, 0.06, bogen_y(x) - 0.02, -0.035, 0.035, "stab", "s%d" % (i % 2))
    # Angeln: Band ueber die Staebe und Rolle am Gewaende
    for i, y in enumerate((0.42, 1.66)):
        for z0, z1, name in ((0.038, 0.062, "v"), (-0.062, -0.038, "h")):
            F.strang(n, [(z0, y - 0.042), (z1, y - 0.042), (z1, y + 0.042), (z0, y + 0.042)],
                     [0.44] * 4, [0.87] * 4, "platte", "a%d%s" % (i, name))
        n.drehkoerper([(0.0, -0.13), (0.05, -0.13), (0.05, 0.13), (0.0, 0.13)], 6, lage(0.858, y, 0.052), "rahmen",
                      "angel%d" % i)
    n.gruppe("lock", (-0.60, 1.12, 0.0))
    for z0, z1, name in ((0.038, 0.098, "kv"), (-0.098, -0.038, "kh")):
        F.block(n, -0.62, -0.36, 0.92, 1.22, z0, z1, "kasten", name)
    F.block(n, -0.92, -0.50, 1.215, 1.275, 0.062, 0.108, "riegel", "rg")           # Riegel, greift ins Gewaende
    for x, name in ((-0.80, "o1"), (-0.55, "o2")):
        F.block(n, x - 0.022, x + 0.022, 1.19, 1.30, 0.03, 0.125, "platte", name)
    # Haengeschloss am Riegel: Buegel und Koerper, Schluesselloch
    buegel = [(-0.755, 1.10, 0.13), (-0.755, 1.21, 0.13), (-0.72, 1.262, 0.13), (-0.66, 1.262, 0.13),
              (-0.625, 1.21, 0.13), (-0.625, 1.10, 0.13)]
    n.rohr(buegel, 0.021, 4, "buegel", "bu")
    n.prisma([(-0.79, 1.12), (-0.79, 0.97), (-0.74, 0.91), (-0.64, 0.91), (-0.59, 0.97), (-0.59, 1.12)], 0.075,
             Matrix.Translation((0, 0, 0.13)), "schloss", "koerper", seiten=("Eisen", 2), rueck=("Eisen", 1))

    def kasten(t):
        eisen_platte(3.2)(t)
        for y, stufe in ((1.085, 0), (1.06, 0), (1.035, 0)):
            t.setzen((np.abs(t.nz) > 0.7) & (np.hypot(t.x + 0.445, t.y - y) < (2.0 if y > 1.08 else 1.0) * PX),
                     "Tiefe", stufe)

    def schloss(t):
        s = np.full(t.n, 3.4)
        s += 0.8 * (t.rauschen(17.0, 71) > 0.3)
        du, dv = t.u - t.u0, t.v - t.v0
        s[(du < 1.2 * PX) | (dv < 1.2 * PX)] = 1.2
        s[(t.v1 - t.v < 1.2 * PX) | (t.u1 - t.u < 1.2 * PX)] = 4.6
        t.setzen(None, "Eisen", s)
        loch = (t.nz > 0.7) & ((np.hypot(t.x + 0.69, t.y - 1.035) < 2.0 * PX) |
                               ((np.abs(t.x + 0.69) < 1.1 * PX) & (t.y > 0.96) & (t.y < 1.035)))
        t.setzen(loch, "Tiefe", 0)
    return n, {"rahmen": eisen(3.0, 0.45), "band": eisen(3.0, 0.36), "stab": eisen(2.0, 0.45, licht=True), "platte": eisen_platte(2.4),
               "kasten": kasten, "riegel": eisen(3.4, 0.5), "buegel": eisen(4.0, 0.6), "schloss": schloss}


STUECKE = {
    "wand_ketten": wand_ketten,
    "wand_ketten_gorm": wand_ketten_gorm,
    "kerkerkette": kerkerkette,
    "teller": teller,
    "strohbett": strohbett,
    "eisenkaefig": eisenkaefig,
    "haengekette": haengekette,
    "gittertuer": gittertuer,
}
OHNE_BODEN = ("haengekette",)


def bauen(name, ordner, schattiert=True):
    netz, maler = STUECKE[name]()
    os.makedirs(ordner, exist_ok=True)
    return PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, boden=name not in OHNE_BODEN,
                    max_farben=32)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    if "--ohne-motiv" in argv:
        MOTIV[0] = False
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        liste.append(z)
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
    pfad = os.path.join(ordner, "kennzahlen.json")
    if "--nur" in argv and os.path.exists(pfad):
        import json
        alt = {e["name"]: e for e in json.load(open(pfad, encoding="utf-8"))}
        for z in liste:
            alt[z["name"]] = {k: v for k, v in z.items() if k != "objekte"}
        liste = [alt[n] for n in STUECKE if n in alt]
    PB.kennzahlen_schreiben(liste, pfad)


if __name__ == "__main__":
    main()
