"""Formen und Maler der Wand-Kacheln (Issue #1543), die die hohen Module und die niedrigen Gangstuecke teilen:
Werkstein, Laibung, Verschlussplatten, Liegefigur (nicht verbaut, #1646), das niedrige Wandgrab, der niedrige Einsturz und der Speierkopf.
Uebernommen aus dem abgenommenen Probestueck design/proben/grafik/modell-kacheln-1517/kacheln.py (Runde 1).
Wird von tools/models/wall_tiles.py geladen; Blender noetig (bpy).
"""
import math

import numpy as np
from mathutils import Matrix, Vector

import kachel_bausteine as KB
import prop_bausteine as PB
import prop_formen as PF
import prop_maler as PM

PX = 1 / 64.0
S = 1 / 16.0

def lage(x, y, z, gier=0.0, nick=0.0, roll=0.0):
    return PB.lage(x, y, z, gier, nick, roll)


def quader(n, x0, x1, y0, y1, z0, z1, tag, daten=0):
    PF.block(n, x0, x1, y0, y1, z0, z1, tag, "q", daten=daten)


def brocken(n, c, gr, seed, tag, daten=0, drehung=(0, 0, 0)):
    """Unregelmaessiger Bruchstein: Quader mit versetzten Ecken (12 Dreiecke)."""
    rng = np.random.default_rng(seed)
    k = n.neu()
    m = lage(*c, *drehung)
    e = {}
    for i in (-1, 1):
        for j in (-1, 1):
            for l in (-1, 1):
                e[(i, j, l)] = m @ Vector((i * gr[0] / 2 * rng.uniform(0.6, 1.15), j * gr[1] / 2 * rng.uniform(0.6, 1.15),
                                           l * gr[2] / 2 * rng.uniform(0.6, 1.15)))
    f = PF.neu("brocken")
    seiten = [[(1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)], [(-1, -1, 1), (-1, 1, 1), (-1, 1, -1), (-1, -1, -1)],
              [(-1, 1, -1), (-1, 1, 1), (1, 1, 1), (1, 1, -1)], [(-1, -1, 1), (-1, -1, -1), (1, -1, -1), (1, -1, 1)],
              [(-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)], [(1, -1, -1), (-1, -1, -1), (-1, 1, -1), (1, 1, -1)]]
    for s, q in enumerate(seiten):
        pts = [e[c_] for c_ in q]
        for t in ((0, 1, 2), (0, 2, 3)):
            a, b, c = (pts[i] for i in t)
            e1 = (b - a).normalized()
            e2 = (b - a).cross(c - a).normalized().cross(e1)          # jedes Dreieck unverzerrt in seiner Ebene
            n.flaeche(k, [a, b, c], tag, "%s%d_%d" % (f, s, t[1]), [((p - a).dot(e1), (p - a).dot(e2)) for p in (a, b, c)],
                      daten)


def vieleck_prisma(n, punkte_xy, z0, z1, tag, daten=0):
    """Konvexes Vieleck in (x, y), von z0 bis z1."""
    n.prisma([(x, y) for x, y in punkte_xy], z1 - z0, Matrix.Translation((0, 0, (z0 + z1) / 2)), tag, PF.neu("p"),
             daten=daten, seiten=("Stein", 9), rueck=("Stein", 4))


def ring_prisma(n, punkte_xz, y0, y1, tag, daten=0):
    """Konvexes Vieleck in (x, z), liegend von y0 bis y1."""
    k = n.neu()
    f = PF.neu("r")
    oben = [(x, y1, z) for x, z in punkte_xz]
    unten = [(x, y0, z) for x, z in punkte_xz]
    n.flaeche(k, oben, tag, f + "o", [(x, z) for x, z in punkte_xz], daten)
    n.flaeche(k, unten[::-1], tag, PB.flach("Rusteisen", 1), None, daten)
    for i in range(len(punkte_xz)):
        j = (i + 1) % len(punkte_xz)
        d = math.hypot(punkte_xz[j][0] - punkte_xz[i][0], punkte_xz[j][1] - punkte_xz[i][1])
        n.flaeche(k, [oben[j], oben[i], unten[i], unten[j]], tag, "%ss%d" % (f, i),
                  [(d, y1 - y0), (0, y1 - y0), (0, 0), (d, 0)], daten)


# ====================================================================================================== Maler
def linienabstand(x, y, zug):
    d = np.full(len(x), 1e9)
    for (x0, y0), (x1, y1) in zip(zug, zug[1:]):
        dx, dy = x1 - x0, y1 - y0
        k = np.clip(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
        d = np.minimum(d, np.hypot(x - x0 - k * dx, y - y0 - k * dy))
    return d


def nischenlaib(D, basis=8.6, boden=10.0):
    """Laibung: nach hinten dunkler; Sohle (nach oben) hell, Sturz (nach unten) dunkel."""
    def maler(t):
        tiefe = np.clip(-t.z / D, 0, 1)
        s = np.where(t.ny > 0.5, boden, basis) - 4.2 * tiefe
        s -= 2.0 * (t.ny < -0.5)
        s += 0.8 * (t.rauschen(11.0, 5) > 0.3) - 0.8 * (t.rauschen(11.0, 6) > 0.3)
        t.setzen(None, "Stein", s)
    return maler


def nischengrund(basis=3.6):
    def maler(t):
        s = np.full(t.n, float(basis))
        s += 0.9 * (t.rauschen(9.0, 8) > 0.25) - 1.0 * (t.rauschen(14.0, 9) > 0.45)
        t.setzen(None, "Stein", s)
    return maler


def werkstein(basis=11.4, stoss=0.5):
    """Gewaendestein: heller als die Wand, Stossfugen, oben Lichtkante, unten Schattenkante."""
    def maler(t):
        s = np.full(t.n, float(basis))
        s += 0.8 * (t.rauschen(7.0, 61) > 0.28) - 0.9 * (t.rauschen(12.0, 62) > 0.4)
        seite = np.abs(t.ny) < 0.6
        u = t.x + 0.13
        if stoss:
            s[np.mod(u, stoss) < PX] -= 3.0
        s[seite & (t.v1 - t.v < PX * 1.1)] += 1.6
        s[seite & (t.v - t.v0 < PX * 1.1)] -= 1.8
        t.setzen(None, "Stein", s)
    return maler


def platte_maler(cx, cy, b, h, art):
    """Verschlussplatte eines Grabfachs: umlaufende Fase, Kreuz oder unlesbare Zeichen."""
    def maler(t):
        s = np.full(t.n, 10.4)
        s += 0.8 * (t.rauschen(8.0, 70) > 0.25) - 0.9 * (t.rauschen(13.0, 71) > 0.4)
        x, y = t.x - cx, t.y - cy
        vorn = t.nz > 0.5
        rand = np.maximum(np.abs(x) - (b / 2 - 2 * PX), np.abs(y) - (h / 2 - 2 * PX))
        s[vorn & (rand > 0) & (y > 0)] += 1.6
        s[vorn & (rand > 0) & (y <= 0)] -= 1.6
        if art == "kreuz":
            kreuz = ((np.abs(x) < 1.6 * PX) & (np.abs(y) < 0.13)) | ((np.abs(x) < 0.085) & (np.abs(y - 0.04) < 1.6 * PX))
            s[vorn & kreuz] = 6.0
            s[vorn & np.roll(kreuz, 1)] += 0.0
        elif art == "zeichen":
            for zeile, yz in enumerate((0.075, 0.015, -0.045)):
                breite = (0.27, 0.22, 0.14)[zeile]
                in_zeile = (np.abs(y - yz) < 1.3 * PX) & (np.abs(x) < breite)
                spalte = np.floor((x + 1.0) / PX)
                w = PM.zufall(spalte + zeile * 17.3)
                luecke = np.mod(spalte + zeile * 3, 9) >= 7
                s[vorn & in_zeile & (w > 0.30) & ~luecke] = 6.6
                s[vorn & (np.abs(y - yz - 1.5 * PX) < 0.8 * PX) & (np.abs(x) < breite) & (w > 0.82) & ~luecke] = 7.4
        t.setzen(None, "Stein", s)
    return maler


def tuch_maler(t):
    """Altes Leichentuch: grau nachgedunkeltes Leinen (nicht knochenfarben) mit Langfalten, an Hals, Huefte und
    Knoecheln mit braunen Stricken gebunden."""
    s = np.full(t.n, 9.4)
    s += 0.7 * (t.rauschen(10.0, 81) > 0.2) - 0.8 * (t.rauschen(14.0, 82) > 0.35)
    falte = np.mod(t.y + 0.7 * t.z + 0.012 * np.sin(t.x * 23.0), 0.062)
    s[falte < 1.2 * PX] -= 2.4
    s[(falte >= 1.2 * PX) & (falte < 2.4 * PX)] += 1.2
    t.setzen(None, "Stein", s)
    x = t.x - 0.125                                                    # ab dem Kopfende des rechten Fachs
    strick = (np.abs(x - 0.155) < 1.3 * PX) | (np.abs(x - 0.40) < 1.3 * PX) | (np.abs(x - 0.61) < 1.3 * PX)
    t.setzen(strick, "Altholz", 4.0)


def ton_maler(t):
    s = np.full(t.n, 3.4) + 0.8 * (t.rauschen(12.0, 90) > 0.25) - 0.8 * (t.rauschen(16.0, 91) > 0.35)
    t.setzen(None, "Ton", s)


def knochenenden(enden):
    """Gelenkkoepfe von vorn: zwei helle Hoecker, dazwischen die Furche, Rand dunkel."""
    def maler(t):
        PM.knochenstoff(t, 2.9)
        x, y, w, r = enden[t.daten.astype(int)].T
        u = (t.x - x) * np.cos(w) + (t.y - y) * np.sin(w)
        v = -(t.x - x) * np.sin(w) + (t.y - y) * np.cos(w)
        vorn = t.nz > 0.5
        hoecker = np.hypot(np.abs(u) - 0.55 * r, v - 0.1 * r) < 0.34 * r
        t.setzen(vorn & hoecker, "Wachsleinen", 4.4)
        t.setzen(vorn & (np.abs(u) < 0.9 * PX) & (v > -0.3 * r), "Altholz", 3.2)
    return maler


def basis_maler(k, wand):
    maler = {"wand": KB.maler_wand(wand), "verdeckt": nischengrund(2.0)}
    maler.update({"werk": werkstein(), "knochen": PM.knochen(3.3), "kleinkopf": PM.kleinschaedel(3.0),
                  "schaedel": PM.schaedel(3.3), "hoehle": PM.hoehle, "tuch": tuch_maler, "ton": ton_maler,
                  "eisen": PM.eisen(2.6)})
    return maler


# ====================================================================================================== 3 Wandgrab
def bogen(a, ys, c, n):
    """Spitzbogen von rechts (a, ys) ueber den Scheitel nach links (-a, ys): Kreise um (-c, ys) und (c, ys)."""
    R = a + c
    w1 = math.acos(c / R)
    rechts = [(-c + R * math.cos(w), ys + R * math.sin(w)) for w in np.linspace(0, w1, n + 1)]
    links = [(-x, y) for x, y in rechts[::-1]]
    return rechts + links[1:]


def wandgrab(wand):
    D = 0.4375
    a, ys, c, br = 0.75, 1.125, 0.21, 0.125
    innen = bogen(a, ys, c, 6)
    aussen = bogen(a + br, ys, c, 6)
    loch = [(-a, 0.0)] + innen[::-1] + [(a, 0.0)]
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, 2.25), [KB.Tasche(loch, D)])
    maler = basis_maler(k, wand)
    maler.update({"laib": nischenlaib(D, 8.2, 9.0), "grund": nischengrund(4.2), "bogen": werkstein(11.4, 0)})
    for i in range(len(innen) - 1):                                    # Keilsteine
        vieleck_prisma(k, [innen[i], aussen[i], aussen[i + 1], innen[i + 1]], -S / 2, S / 2, "bogen", daten=i)
    maler["bogen"] = keilstein_maler(innen, aussen, ys)
    for x0, x1 in ((-a - br, -a), (a, a + br)):
        quader(k, x0, x1, 0.0, ys - S, -S, S / 2, "werk")
        quader(k, x0 - S / 2, x1 + S / 2, ys - S, ys, -S, S, "werk")    # Kaempfer
    # Tumba mit Blendboegen, darauf die Deckplatte
    quader(k, -0.6875, 0.6875, 0.0, 0.5, -D, -S / 2, "tumba")
    quader(k, -0.75, 0.75, 0.5, 0.625, -D, S / 2, "deckel")

    def tumba(t):
        PM.stein(10.6, kante=True)(t)
        vorn = t.nz > 0.5
        for cx in (-0.44, 0.0, 0.44):
            innen_ = PM.spitzbogen(t.x, t.y, cx, 0.08, 0.28, 0.28)
            rand = PM.spitzbogen(t.x, t.y, cx, 0.08, 0.28, 0.28, plus=2 * PX)
            t.setzen(vorn & rand & ~innen_, "Stein", 13.0)
            t.setzen(vorn & innen_, "Stein", 6.0)
            kreuz = ((np.abs(t.x - cx) < 1.1 * PX) & (np.abs(t.y - 0.25) < 0.1)) | \
                    ((np.abs(t.x - cx) < 0.055) & (np.abs(t.y - 0.28) < 1.1 * PX))
            t.setzen(vorn & kreuz, "Stein", 10.6)

    maler["tumba"] = tumba
    maler["deckel"] = werkstein(10.2, 0.0)
    # Kreuz in der Rueckwand
    quader(k, -0.04, 0.04, 1.22, 1.78, -D, -D + S, "relief")
    quader(k, -0.18, 0.18, 1.55, 1.63, -D, -D + S, "relief")
    maler["relief"] = werkstein(9.0, 0)
    return k, maler, None


def keilstein_maler(innen, aussen, ys):
    basis = werkstein(11.6, 0)

    def maler(t):
        basis(t)
        fugen = np.zeros(t.n, bool)
        for p, q in zip(innen, aussen):
            fugen |= linienabstand(t.x, t.y, [p, q]) < 0.9 * PX
        t.setzen(fugen & (t.nz > 0.5), "Stein", 6.8)
    return maler


def liegefigur(k, maler, z, y):
    """Liegender Bruder der Jagd: Kapuze mit Gesicht, Haende um einen aufrechten Pflock, Fuesse, davor ein Hund.
    Die Figur ist wie bei alten Wandgraebern zum Betrachter gekippt (20 Grad um die vordere Kante).
    Zurzeit nicht verbaut: Beide Wandgraeber haben eine leere Deckplatte (Urteil des Menschen, Issue #1646). Wer die
    Figur wieder nutzt, setzt dahinter die Ruecklage, die sie traegt (Quader von y bis y + 0.115, z von der Rueckwand
    bis -0.27, Tag "fig_lager")."""
    ab = len(k.flaechen)

    def ring(x, hoch, breit):
        return [(x, y, z + breit), (x, y + hoch * 0.62, z + breit * 0.88), (x, y + hoch, z),
                (x, y + hoch * 0.62, z - breit * 0.88), (x, y, z - breit)]

    quader(k, -0.71, 0.73, y - 0.01, y + 0.02, z - 0.19, z + 0.19, "fig_lager")
    quader(k, -0.70, -0.42, y + 0.02, y + 0.075, z - 0.17, z + 0.17, "fig_tuch")        # Kissen
    kapuze = []
    for x, r in ((-0.665, 0.045), (-0.62, 0.115), (-0.53, 0.130), (-0.455, 0.110), (-0.42, 0.075)):
        kapuze.append([(x, y + 0.155 + r * math.sin(w), z + r * math.cos(w))
                       for w in np.linspace(0, 2 * math.pi, 7, endpoint=False) - math.pi / 2])
    PF.loft(k, kapuze, "fig_kapuze", "kopf")
    gx, gz = -0.535, z + 0.015
    ring_prisma(k, [(gx + 0.068 * math.cos(a), gz + 0.058 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 7,
                                                                                               endpoint=False)],
                y + 0.24, y + 0.30, "fig_gesicht")
    PF.loft(k, [ring(x, h, b) for x, h, b in ((-0.44, 0.13, 0.13), (-0.33, 0.215, 0.185), (-0.14, 0.18, 0.16),
                                              (0.14, 0.165, 0.14), (0.40, 0.12, 0.115), (0.50, 0.09, 0.09))],
            "figur", "leib")
    for dz in (-0.055, 0.055):                                                             # Fuesse
        vieleck_prisma(k, [(0.49, y + 0.02), (0.575, y + 0.02), (0.565, y + 0.17), (0.51, y + 0.18)],
                       z + dz - 0.04, z + dz + 0.04, "fig_fuss", daten=int(dz > 0))
    for i, dz in enumerate((-0.055, 0.065)):                                               # Haende
        quader(k, -0.255, -0.160, y + 0.16, y + 0.235, z + dz - 0.04, z + dz + 0.035, "fig_hand", daten=i)
    vieleck_prisma(k, [(-0.235, y + 0.17), (-0.18, y + 0.17), (-0.18, y + 0.43), (-0.2075, y + 0.53),
                       (-0.235, y + 0.43)], z - 0.02, z + 0.04, "fig_pflock")
    # Hund am Fussende
    PF.loft(k, [ring(x, h, b) for x, h, b in ((0.60, 0.09, 0.08), (0.66, 0.135, 0.095), (0.735, 0.10, 0.07))],
            "fig_hund", "hund")
    quader(k, 0.605, 0.70, y + 0.12, y + 0.21, z + 0.0, z + 0.12, "fig_hund")
    for dz in (0.015, 0.105):
        vieleck_prisma(k, [(0.665, y + 0.205), (0.70, y + 0.205), (0.705, y + 0.265)], z + dz - 0.012,
                       z + dz + 0.012, "fig_hund", daten=int(dz > 0.05))
    # kippen (die Maler rechnen weiter in ungekippten Koordinaten)
    drehpunkt = Vector((0.0, y, z + 0.19))
    m = Matrix.Translation(drehpunkt) @ Matrix.Rotation(math.radians(20), 4, "X") @ Matrix.Translation(-drehpunkt)
    for f in k.flaechen[ab:]:
        f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [m @ p for p in f["pts"]]

    def figur(t):
        s = np.full(t.n, 11.4)
        s += 0.6 * (t.rauschen(9.0, 95) > 0.3) - 0.7 * (t.rauschen(13.0, 96) > 0.4)
        falte = np.mod(t.z - z + 0.012 + 0.02 * np.clip(t.x, 0, 1), 0.066)
        rock = t.x > -0.12
        s[rock & (falte < 1.5 * PX)] -= 3.0
        s[rock & (falte >= 1.5 * PX) & (falte < 3.0 * PX)] += 1.4
        s[(np.abs(t.x + 0.10) < 1.6 * PX)] = 6.4                                            # Guertel
        s[(t.x < -0.24) & (np.abs(np.abs(t.z - z) - 0.105 - (t.x + 0.33) * 0.35) < 1.3 * PX)] -= 3.0   # Aermel
        t.setzen(None, "Stein", s)

    def gesicht(t):
        s = np.full(t.n, 13.6)
        dx, dz = t.x - gx, t.z - gz
        oben = t.ny > 0.5
        for seite in (-1, 1):
            s[oben & (np.hypot(dx + 0.008, dz - seite * 0.026) < 0.015)] = 5.0              # Augen
        s[oben & (np.abs(dz) < 0.8 * PX) & (dx > 0.0) & (dx < 0.034)] = 10.0                # Nase
        s[oben & (np.abs(dx - 0.042) < 0.9 * PX) & (np.abs(dz) < 0.024)] = 7.0              # Mund
        t.setzen(None, "Stein", s)

    def kapuzen_maler(t):
        s = np.full(t.n, 9.4) + 0.7 * (t.rauschen(9.0, 97) > 0.3) - 0.7 * (t.rauschen(13.0, 98) > 0.4)
        r = np.hypot((t.x - gx) / 0.068, (t.z - gz) / 0.058)
        s[(r < 1.55) & (t.y > y + 0.2)] = 6.0                                              # Schatten um das Gesicht
        t.setzen(None, "Stein", s)

    maler.update({"figur": figur, "fig_gesicht": gesicht, "fig_kapuze": kapuzen_maler,
                  "fig_tuch": werkstein(9.6, 0), "fig_lager": werkstein(8.2, 0), "fig_hand": werkstein(13.4, 0),
                  "fig_fuss": werkstein(10.4, 0), "fig_pflock": werkstein(7.6, 0), "fig_hund": werkstein(10.2, 0)})


# ====================================================================================================== 4 Einsturz
EINSTURZ = [(-0.625, 0.0), (-0.625, 0.5), (-0.75, 0.5), (-0.75, 1.25), (-0.5625, 1.25), (-0.5625, 1.5),
            (-0.3125, 1.5), (-0.3125, 1.75), (-0.0625, 1.75), (-0.0625, 2.0), (0.25, 2.0), (0.25, 1.75),
            (0.4375, 1.75), (0.4375, 1.5), (0.6875, 1.5), (0.6875, 0.75), (0.8125, 0.75), (0.8125, 0.25),
            (0.6875, 0.25), (0.6875, 0.0)]


def einsturz(wand):
    D = 0.4375
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, 2.25), [KB.Tasche(EINSTURZ, D, "bruch", "erde")])
    maler = basis_maler(k, wand)
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        d = linienabstand(t.x, t.y, EINSTURZ)
        r = t.rauschen(18.0, 3)
        t.stufe[(d < 2.6 * PX) & (r > -0.05)] -= 3.0                                 # ausgebrochene Kante
        t.stufe[(d >= 2.6 * PX) & (d < 6 * PX) & (r > 0.45)] -= 2.0

    def bruch(t):
        tiefe = np.clip(-t.z / D, 0, 1)
        s = 9.0 - 6.0 * tiefe + 2.0 * (t.ny > 0.5) - 2.5 * (t.ny < -0.5)
        s += 2.0 * (t.rauschen(14.0, 11) > 0.2) - 2.0 * (t.rauschen(9.0, 12) > 0.25)
        t.setzen(None, "Stein", s)

    def erde(t):
        s = 1.2 + 1.4 * (t.rauschen(6.0, 14) > 0.1) - 1.2 * (t.rauschen(11.0, 15) > 0.3)
        t.setzen(None, "Altholz", np.clip(s, 0, 7))
        kiesel = t.rauschen(10.0, 16) > 0.55
        t.setzen(kiesel, "Stein", 4.4 + 1.6 * (t.rauschen(10.0, 16) > 0.68))

    def fels(t):
        s = 9.8 + (PM.zufall(t.daten) - 0.5) * 3.6
        s += 1.4 * (t.ny > 0.5) - 2.2 * (t.ny < -0.3)
        s += 0.9 * (t.rauschen(15.0, 17) > 0.3) - 1.2 * (t.rauschen(12.0, 18) > 0.35)
        s -= 3.0 * np.clip(-t.z / D, 0, 1)
        t.setzen(None, "Stein", s)

    def balken(t):
        s = np.full(t.n, 9.2) + 0.8 * (t.rauschen(9.0, 26) > 0.25) - 1.2 * (t.rauschen(14.0, 27) > 0.35)
        u = (t.x - 0.10) * math.cos(math.radians(27)) + (t.y - 1.02) * math.sin(math.radians(27))
        v = -(t.x - 0.10) * math.sin(math.radians(27)) + (t.y - 1.02) * math.cos(math.radians(27))
        s[v > 0.06] += 1.8
        s[v < -0.06] -= 2.0
        s[np.abs(np.abs(u - 0.02) - 0.30) < 1.1 * PX] -= 3.0                                # Stossfugen
        s[linienabstand(u, v, [(-0.16, 0.095), (-0.11, 0.02), (-0.14, -0.03), (-0.08, -0.095)]) < 1.1 * PX] = 4.0
        s[np.abs(u) > 0.50] -= 2.5 * (t.rauschen(20.0, 28)[np.abs(u) > 0.50] > -0.1)
        t.setzen(None, "Stein", s)

    maler.update({"wand": front, "bruch": bruch, "erde": erde, "fels": fels,
                  "balken": balken,
                  "wurzel": lambda t: t.setzen(None, "Altholz", 4.6 + 1.4 * (t.rauschen(20.0, 19) > 0.1))})
    # Schutthalde: grosse Brocken unten, kleinere darauf, Gipfel links der Mitte
    haufen = [(-0.42, 0.10, -0.12, 0.34, 0.22, 0.30), (-0.05, 0.11, -0.10, 0.38, 0.24, 0.30),
              (0.36, 0.09, -0.11, 0.34, 0.20, 0.28), (-0.55, 0.28, -0.25, 0.22, 0.20, 0.24),
              (-0.22, 0.30, -0.19, 0.32, 0.22, 0.28), (0.16, 0.26, -0.20, 0.30, 0.20, 0.26),
              (0.52, 0.24, -0.26, 0.24, 0.22, 0.24), (-0.38, 0.47, -0.30, 0.26, 0.18, 0.22),
              (-0.03, 0.46, -0.30, 0.28, 0.20, 0.22), (0.30, 0.40, -0.33, 0.22, 0.16, 0.20),
              (-0.22, 0.61, -0.36, 0.24, 0.16, 0.16), (-0.56, 0.52, -0.36, 0.20, 0.20, 0.16),
              (0.58, 0.05, 0.005, 0.16, 0.10, 0.13), (-0.14, 0.04, 0.02, 0.13, 0.08, 0.12),
              (0.18, 0.05, 0.025, 0.11, 0.09, 0.10), (-0.60, 0.04, 0.0, 0.12, 0.08, 0.12)]
    for i, (x, y, z, bx, by, bz) in enumerate(haufen):
        rng = np.random.default_rng(100 + i)
        brocken(k, (x, y, z), (bx, by, bz), 40 + i, "fels", daten=i,
                drehung=(rng.uniform(-30, 30), rng.uniform(-14, 14), rng.uniform(-20, 20)))
    # gestuerzter Sturzstein, schraeg verkeilt: liegt links auf der Halde, rechts an der Bruchkante
    PF.block(k, -0.53, 0.71, -0.095, 0.095, -0.09, 0.09, "balken", "sturz", m=lage(0.10, 1.02, -0.17, roll=27, gier=8))
    brocken(k, (-0.33, 0.62, -0.19), (0.30, 0.26, 0.22), 88, "fels", daten=40, drehung=(0, 0, 12))   # Auflager
    # lose Steine an der Bruchkante, noch halb im Verband
    for i, (x, y, b, h, roll) in enumerate(((-0.70, 1.19, 0.20, 0.12, -9), (0.60, 1.44, 0.22, 0.11, -14),
                                            (-0.20, 1.73, 0.20, 0.11, 7))):
        brocken(k, (x, y, -0.07), (b, h, 0.16), 70 + i, "fels", daten=30 + i, drehung=(0, 0, roll))
    # Wurzeln aus der Erde oben
    for pts, r in (([(0.10, 2.0, -0.36), (0.13, 1.72, -0.30), (0.08, 1.50, -0.33), (0.14, 1.30, -0.27)], 0.020),
                   ([(-0.04, 2.0, -0.40), (-0.18, 1.62, -0.34), (-0.19, 1.36, -0.30)], 0.014),
                   ([(0.35, 1.75, -0.32), (0.45, 1.50, -0.34), (0.42, 1.34, -0.36)], 0.015),
                   ([(-0.45, 1.50, -0.36), (-0.50, 1.22, -0.32), (-0.43, 1.00, -0.36)], 0.013)):
        k.rohr([Vector(p) for p in pts], [r * (1.0 - 0.6 * i / (len(pts) - 1)) for i in range(len(pts))], 4, "wurzel",
               PF.neu("wurzel"))
    return k, maler, None


# ====================================================================================================== 5 Wasserspeier
def wasserspeier(wand):
    D = 0.25
    a, y0, ys, c, br = 0.34375, 1.75, 2.1875, 0.10, 0.09375
    innen = bogen(a, ys, c, 4)
    aussen = bogen(a + br, ys, c, 4)
    loch = [(a, y0)] + innen + [(-a, y0)]
    k = KB.Kachel()
    k.platte("wand", (-0.5, 0.0, 0.5, 2.75), [KB.Tasche(loch, D)])
    maler = basis_maler(k, wand)
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        # nasser Streifen unter dem Speier: nach unten schmaler werdend, unregelmaessiger Rand, zwei dunkle Bahnen
        unten = t.y < 1.64
        rand = 0.17 - 0.05 * np.clip((1.64 - t.y) / 1.6, 0, 1) + 0.05 * t.rauschen(6.0, 23, streck=(1.0, 3.0, 1.0))
        nass = unten & (np.abs(t.x) < rand)
        t.stufe[nass] -= 2.0
        kern = nass & ((np.abs(t.x + 0.035 + 0.02 * np.sin(t.y * 6.0)) < 1.6 * PX)
                       | (np.abs(t.x - 0.06 - 0.015 * np.sin(t.y * 4.3)) < 1.0 * PX))
        t.stufe[kern] -= 2.0
        t.stufe[unten & (t.y < 0.16) & (np.abs(t.x) < rand * 1.4)] -= 2.0             # Lache am Fuss

    maler.update({"wand": front, "laib": nischenlaib(D, 7.4, 9.0), "grund": nischengrund(1.6)})
    for i in range(len(innen) - 1):
        vieleck_prisma(k, [innen[i], aussen[i], aussen[i + 1], innen[i + 1]], -S / 2, S / 2, "bogen", daten=i)
    maler["bogen"] = keilstein_maler(innen, aussen, ys)
    for x0, x1 in ((-a - br, -a), (a, a + br)):
        quader(k, x0, x1, y0, ys, -S / 2, S / 2, "werk")
    quader(k, -a - br - S / 2, a + br + S / 2, y0 - 0.125, y0, -S, S, "werk")        # Sohlbank

    def ring_z(z, yc, rx, ry_o, ry_u):
        return [(rx * math.cos(w), yc + (ry_o if math.sin(w) > 0 else ry_u) * math.sin(w), z)
                for w in (math.radians(d) for d in (270, 325, 20, 65, 115, 160, 215))]

    yk = 2.14
    ab_kopf = len(k.flaechen)
    PF.loft(k, [ring_z(-0.20, yk - 0.01, 0.15, 0.15, 0.17), ring_z(-0.10, yk + 0.02, 0.155, 0.13, 0.11),
                ring_z(0.0, yk + 0.03, 0.140, 0.115, 0.065), ring_z(0.09, yk, 0.085, 0.075, 0.040),
                ring_z(0.21, yk - 0.008, 0.068, 0.052, 0.030), ring_z(0.25, yk + 0.01, 0.050, 0.038, 0.020)],
            "tier", "kopf")
    # Unterkiefer, weit offen, darueber die Zunge als Rinne
    PF.loft(k, [ring_z(-0.14, yk - 0.17, 0.11, 0.045, 0.045), ring_z(0.05, yk - 0.215, 0.085, 0.030, 0.035),
                ring_z(0.19, yk - 0.200, 0.052, 0.022, 0.028)], "tier", "kiefer")
    PF.loft(k, [ring_z(-0.10, yk - 0.14, 0.048, 0.018, 0.018), ring_z(0.12, yk - 0.180, 0.040, 0.014, 0.014),
                ring_z(0.27, yk - 0.150, 0.026, 0.010, 0.010)], "zunge", "zunge")
    quader(k, -0.08, 0.08, yk - 0.19, yk - 0.015, -0.20, -0.02, "maul")               # Rachen
    for x in (-0.052, 0.052):                                                          # Reisszaehne
        k.drehkoerper([(0.0, 0.0), (0.020, 0.0), (0.0, 0.085)], 4, lage(x, yk - 0.02, 0.18, nick=180), "zahn",
                      PF.neu("zahn"))
        k.drehkoerper([(0.0, 0.0), (0.016, 0.0), (0.0, 0.060)], 4, lage(x * 0.85, yk - 0.195, 0.16), "zahn",
                      PF.neu("zahn"))
    for s in (-1, 1):
        spiegel = (lambda pts: pts) if s > 0 else (lambda pts: pts[::-1])
        # schwere Brauen
        vieleck_prisma(k, spiegel([(s * 0.012, yk + 0.075), (s * 0.150, yk + 0.155), (s * 0.160, yk + 0.110),
                                   (s * 0.030, yk + 0.050)]), -0.03, 0.065, "tier", daten=7)
        # Hoerner: erst nach aussen, dann nach oben und vorn gebogen
        k.rohr([Vector(p) for p in ((s * 0.085, yk + 0.11, -0.04), (s * 0.20, yk + 0.19, -0.05),
                                    (s * 0.255, yk + 0.31, -0.02), (s * 0.215, yk + 0.43, 0.04))],
               [0.045, 0.034, 0.022, 0.006], 4, "horn", PF.neu("horn"))
        # kleine seitliche Ohren
        vieleck_prisma(k, spiegel([(s * 0.13, yk - 0.01), (s * 0.255, yk + 0.035), (s * 0.13, yk + 0.065)]),
                       -0.10, -0.06, "tier", daten=3)
    # den ganzen Kopf samt Hoernern zum Betrachter neigen: der Speier schaut von oben herab
    drehpunkt = Vector((0.0, yk, -0.12))
    m = Matrix.Translation(drehpunkt) @ Matrix.Rotation(math.radians(17), 4, "X") @ Matrix.Scale(1.14, 4) @ Matrix.Translation(-drehpunkt)
    for f in k.flaechen[ab_kopf:]:
        f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [m @ p for p in f["pts"]]
    anker = m @ Vector((0.0, yk - 0.15, 0.27))
    for s in (-1, 1):
        spiegel = (lambda pts: pts) if s > 0 else (lambda pts: pts[::-1])
        # Vorderbeine mit Klauen auf der Sohlbank
        k.rohr([Vector(p) for p in ((s * 0.11, yk - 0.13, -0.17), (s * 0.225, yk - 0.24, -0.08),
                                    (s * 0.205, y0 + 0.03, 0.005))], [0.060, 0.047, 0.040], 4, "tier",
               PF.neu("bein"))
        quader(k, min(s * 0.14, s * 0.27), max(s * 0.14, s * 0.27), y0, y0 + 0.06, -0.06, 0.085, "klaue", daten=s + 1)
        for j in range(3):
            x = s * (0.16 + j * 0.045)
            quader(k, x - 0.016, x + 0.016, y0 - 0.055, y0 + 0.035, 0.062, 0.105, "klaue", daten=4 + j)
        # Fledermausfluegel als Relief vor dem Bogen
        sch, ell, t1, t2, t3 = ((s * 0.19, yk - 0.09), (s * 0.29, yk + 0.14), (s * 0.495, yk + 0.30),
                                (s * 0.475, yk - 0.02), (s * 0.37, yk - 0.22))
        for i, dreieck in enumerate(([sch, t3, ell], [ell, t3, t2], [ell, t2, t1])):
            vieleck_prisma(k, spiegel(dreieck), 0.027 + 0.002 * i, 0.044 + 0.002 * i, "fluegel", daten=i)
        for von, nach, r0 in ((sch, ell, 0.026), (ell, t1, 0.020), (ell, t2, 0.016), (ell, t3, 0.016)):
            k.rohr([Vector((von[0], von[1], 0.052)), Vector((nach[0], nach[1], 0.050))], [r0, 0.007], 4, "horn",
                   PF.neu("fluegel"))

    def tier(t):
        s = np.full(t.n, 12.6)
        s += 0.8 * (t.rauschen(9.0, 33) > 0.25) - 1.0 * (t.rauschen(14.0, 34) > 0.4)
        s -= 2.4 * (t.ny < -0.4)
        auge = (np.abs(np.abs(t.x) - 0.072) < 0.032) & (np.abs(t.y - (yk + 0.046)) < 0.024) & (t.z > -0.05)
        s[auge] = 1.0
        s[(np.abs(np.abs(t.x) - 0.064) < 0.8 * PX) & (np.abs(t.y - (yk + 0.046)) < 0.8 * PX) & (t.z > -0.05)] = 13.5
        nase = (np.abs(np.abs(t.x) - 0.022) < 1.3 * PX) & (np.abs(t.y - (yk + 0.02)) < 1.3 * PX) & (t.z > 0.2)
        s[nase] = 3.0
        runzel = (np.abs(np.mod(t.z, 0.050)) < 1.1 * PX) & (t.y > yk + 0.02) & (t.ny > 0.3) & (t.z > 0.06)
        s[runzel] -= 2.6
        lippe = (np.abs(t.y - (yk - 0.035)) < 1.1 * PX) & (t.z > 0.02) & (np.abs(t.ny) < 0.6)
        s[lippe] -= 3.4
        t.setzen(None, "Stein", s)

    def fluegel(t):
        s = np.full(t.n, 9.6) + 0.7 * (t.rauschen(10.0, 35) > 0.25) - 0.8 * (t.rauschen(15.0, 36) > 0.4)
        s[np.abs(t.x) > 0.40] -= 1.0
        t.setzen(None, "Stein", s)

    maler.update({"tier": tier, "maul": lambda t: t.setzen(None, "Stein", 0.4),
                  "zahn": lambda t: t.setzen(None, "Stein", 14.0), "horn": werkstein(11.0, 0),
                  "zunge": werkstein(7.4, 0), "klaue": werkstein(11.6, 0), "fluegel": fluegel})
    return k, maler, {"spout_anchor": tuple(anker)}
