"""Props Paket 5 (#1521): Fassstapel, kopflose Statue, Kerzengruppe, grosser Kerzenstaender, Tonkrug, Schutthaufen,
Spinnweben, Laterne.

Aufruf: blender --background --python-exit-code 1 --python props.py [-- --ordner ZIEL --flach --nur a,b]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/.

Achsen wie im Spiel (y oben, z vorn). Ursprung: Fassstapel, Statue, Kerzen, Staender, Krug, Schutt: am Boden in der
Mitte der Grundflaeche; Laterne: am Deckenpunkt (haengt ins Minus); Spinnweben: in der Raumecke an der Decke
(Wand x = 0, Wand z = 0, Decke y = 0, das Netz liegt bei x, z > 0 und y < 0).
Ansatzpunkte fuer Flammen: leere Knoten "anchor_flame_N" (Kerzen, Staender, Laterne).
Zerbrochene Staende (Holz und Ton): <name>_zerbrochen mit denselben Knoten.

Uebernommen und angepasst: das angenommene Fass und die Kerze des angenommenen Kerzenstaenders (props-paket1-1399),
die Trauernde (props-paket2-1465, Runde 2), die Truemmer-Helfer aus props-zerbrochen-1418.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True
import psx  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
import bruch_bausteine as BB  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PX = M.PX
zufall = M.zufall


# ================================================================================================================ Maler
def eisen(stufe=2.2, rost=0.44, licht=4.6):
    """Dunkles, rostiges Eisen (Eisen C, #1401); nur die Oberkanten fangen Licht."""
    def maler(t):
        s = np.full(t.n, float(stufe))
        a = t.rauschen(19.0, 2)
        s += 0.8 * (a > 0.3) - 0.8 * (a < -0.3)
        t.setzen(None, "Eisen", s)
        t.setzen((t.rauschen(10.0, 9) > rost) & (t.ny < 0.5), "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
        if licht:
            t.setzen((t.v1 - t.v < 1.2 * PX) & (np.abs(t.ny) < 0.6), "Eisen", licht)
    return maler


def wachs(stufe=3.6):
    def maler(t):
        s = np.full(t.n, float(stufe))
        s += 0.8 * (t.rauschen(14.0, 61) > 0.25)
        s -= 1.5 * (t.rauschen(17.0, 62, streck=(1.0, 3.0, 1.0)) > 0.45)       # Tropfnasen
        t.setzen(None, "Wachsleinen", s)
        t.setzen(t.ny > 0.7, "Wachsleinen", 4.6)
    return maler


def docht(t):
    t.setzen(None, "Tiefe", 0.0)


def zonen(maler, deck=None, kante=None, fuge=None, unten=2):
    """Grundmaler Stein, danach Wertzonen (wie Props Paket 2): Deckflaechen hell, Lichtzeile oben, Schattenfuge unten."""
    def m(t):
        maler(t)
        stein = t.reihe == "Stein"
        senk = np.abs(t.ny) < 0.6
        if deck is not None:
            a = t.rauschen(5.0, 31)
            fleck = 0.8 * (a > 0.22) - 0.8 * (a < -0.25) - 2.2 * (t.rauschen(17.0, 33) > 0.72)
            oben = stein & (t.ny >= 0.6)
            t.stufe[oben] = deck + fleck[oben]
        if kante is not None:
            t.stufe[stein & senk & (t.v1 - t.v < 2 * PX)] = kante
        if fuge is not None:
            t.stufe[stein & senk & (t.v - t.v0 < unten * PX)] = fuge
    return m


# ================================================================================================================ Fass
FASS_RINGE = [(0.0, 0.278), (0.29, 0.345), (0.67, 0.345), (0.96, 0.278)]      # wie das angenommene Fass (#1399)
FASS_START = -108.0
FASS_REF = 0.345
REIFEN = (0.075, 0.285, 0.675, 0.885)
FLACHSEITE = (0.345 + 0.016) * math.cos(math.radians(18))                     # Abstand Achse -> Boden (Reifen)


def r_bei(y):
    for (y0, r0), (y1, r1) in zip(FASS_RINGE, FASS_RINGE[1:]):
        if y <= y1:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return FASS_RINGE[-1][1]


BRAND = ["....XX....",
         "..XX..XX..",
         ".X......X.",
         "XX..XX..XX",
         "X...XX...X",
         "X.XXXXXX.X",
         "X.XXXXXX.X",
         "X...XX...X",
         "X...XX...X",
         "X...XX...X",
         "XXXXXXXXXX"]


def fass_maler(t):
    """Fass im stehenden Raum (y = Achse): Dauben, Reifen, Deckel mit Brandzeichen. Gilt fuer jede Lage."""
    r = np.hypot(t.x, t.z)
    y = t.y
    grad = np.degrees(np.arctan2(t.z, t.x))
    pos = np.mod(grad - FASS_START, 36.0)
    daube = np.floor(np.mod(grad - FASS_START, 360.0) / 36.0)
    rb = np.interp(y, [a for a, _ in FASS_RINGE], [b for _, b in FASS_RINGE])
    reif = np.zeros(t.n, bool)
    for yc in REIFEN:
        reif |= (np.abs(y - yc) <= 0.027) & (r > rb + 0.002)
    deckel = (r < 0.2455) & ((y < 0.047) | (y > 0.913))
    stirn = (r >= 0.2455) & (r <= 0.2785) & ((y < 0.006) | (y > 0.954))
    falz = (r >= 0.2420) & (r <= 0.2462) & ~deckel
    seite = ~(reif | deckel | stirn | falz)

    s = 3.6 + (zufall(daube + t.daten * 11.0) - 0.5) * 1.5
    nr = PB.TB.rauschen3(np.stack([y * 2.2, grad * 0.11, daube * 3.7 + t.daten], 1) + 11.1, 1.0, 3)
    s += 0.9 * (nr > 0.30) - 0.9 * (nr < -0.28)
    s -= 1.3 * (t.rauschen(11.0, 21) > 0.66)
    fuge = np.minimum(pos, 36.0 - pos) * np.pi / 180.0 * r < PX * 0.75
    s[fuge] -= 1.8
    t.setzen(seite, "Altholz", s)

    t.setzen(reif, "Rusteisen", 2.6 + 0.9 * (t.rauschen(17.0, 2) > 0.3))
    t.setzen(reif & (t.rauschen(9.0, 9) > 0.34), "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
    niet = reif & (np.mod(grad * np.pi / 180.0 * 0.345 + 0.03, 0.19) < 2 * PX) & (np.abs(y - np.round(y / 0.2) * 0.2) < 0.02)
    t.setzen(niet, "Rusteisen", 4.4)

    # Deckel: Bretter laengs x, Brandzeichen auf dem vorderen (oberen) Deckel; im stehenden Raum ist "oben" -z
    brett = np.floor((t.x + 0.26) / 0.13)
    d = 3.4 + (zufall(brett + t.daten * 5.0) - 0.5) * 1.0
    d += 0.9 * (t.rauschen(20.0, 6, streck=(1.0, 1.0, 5.0)) > 0.3)
    d[np.mod(t.x + 0.26, 0.13) < PX] -= 1.5
    d -= 1.0 * (r > 0.224)
    t.setzen(deckel, "Altholz", d)
    h, w = len(BRAND), len(BRAND[0])
    sp = np.floor(t.x / PX + w / 2).astype(int)
    ze = np.floor((t.z + 0.01) / PX + h / 2).astype(int)
    marke = np.zeros(t.n, bool)
    for i in np.nonzero(deckel & (y > 0.9) & (sp >= 0) & (sp < w) & (ze >= 0) & (ze < h))[0]:
        marke[i] = BRAND[ze[i]][sp[i]] == "X"
    t.setzen(marke, "Altholz", 0.6)
    t.setzen(stirn, "Altholz", 4.8 - 1.2 * (np.mod(pos, 36.0) < 2.5))
    t.setzen(falz, "Altholz", 1.4)


def fass_profil():
    p = [(0.0, 0.0), (0.278, 0.0)]           # hinten buendig: das Ende zeigt zur Wand (Dreiecke)
    for yc in REIFEN:
        p += [(r_bei(yc - 0.025), yc - 0.025), (r_bei(yc) + 0.016, yc), (r_bei(yc + 0.025), yc + 0.025)]
    p += [(0.278, 0.96), (0.244, 0.96), (0.244, 0.915), (0.0, 0.915)]
    return p


def fass_liegend(n, m, daten):
    """Fass nach dem Muster des angenommenen (10 Dauben, Bauch, vier Reifen), in die Lage m gelegt."""
    v = len(n.flaechen)
    n.drehkoerper(fass_profil(), 10, Matrix.Identity(4), "fass", F.neu("fass"), start=FASS_START, r_ref=FASS_REF,
                  daten=daten)
    BB.bewegen(n, v, m)


def liege(x, y, z, roll=0.0):
    """Fass auf die Seite: Achse entlang z, Deckel mit Brandzeichen nach vorn (+z). roll: Drehung um die Achse."""
    return (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(roll), 4, "Z")
            @ Matrix.Rotation(math.radians(90), 4, "X") @ Matrix.Translation((0, -0.48, 0)))


FASS_PLAETZE = (("barrel_left", -0.352, FLACHSEITE, 0.03, 0), ("barrel_right", 0.352, FLACHSEITE, -0.03, 0),
                ("barrel_top", 0.0, FLACHSEITE + 0.562, -0.01, 0))


def keil(n, x, z, seite):
    """Holzkeil gegen das Wegrollen: Spitze zum Fass."""
    um = [(0.0, 0.0), (0.19, 0.0), (0.0, 0.138)] if seite < 0 else [(0.0, 0.0), (0.19, 0.0), (0.19, 0.138)]
    x0 = x if seite < 0 else x - 0.19
    n.prisma(um, 0.13, lage(x0, 0, z), "keil", F.neu("keil"), seiten=("Altholz", 2), rueck=("Altholz", 2))


def fassstapel():
    n = Netz()
    for k, (name, x, y, z, _) in enumerate(FASS_PLAETZE):
        n.gruppe(name)
        fass_liegend(n, liege(x, y, z), k)
    n.gruppe("chocks")
    for sx in (-1, 1):
        for z in (-0.295, 0.295):
            keil(n, sx * 0.63, z, sx)     # die Schraege liegt an der unteren Daube an

    def keil_maler(t):
        M.holz(3.0, brett=0.6, strich=1.0, achse="u")(t)
        t.setzen(t.ny > 0.3, "Altholz", 4.4)

    return n, {"fass": fass_maler, "keil": keil_maler}, {}


# ------------------------------------------------------------------------------------------------------- zerbrochen
def jitter(seed, werte, hub):
    r = random.Random(seed)
    return [w + (hub if j % 2 else -hub) * r.uniform(0.35, 1.0) for j, w in enumerate(werte)]


def stab(n, winkel, unten, oben, daten=0, dicke=0.036):
    """Daube (oder ein Stueck davon) als geschlossener Koerper mit gezackten Enden, im stehenden Raum."""
    mitte = (winkel[0] + winkel[-1]) / 2
    halb = math.radians((winkel[-1] - winkel[0]) / 2)
    sehne = lambda g: math.cos(halb) / math.cos(math.radians(g - mitte))
    a, i, uv = BB.mantel(r_bei, winkel, unten, oben, dicke, (0.0, 0.34, 0.67, 0.85, 1.0), sehne, FASS_REF, FASS_START)
    v = len(n.flaechen)
    BB.schale(n, a, i, "fass", F.neu("daube"), "", flach("Altholz", 6), uv, daten=daten)
    for nr, f in enumerate([f for f in n.flaechen[v:] if f["feld"] == ("feld", "")]):
        f["feld"] = flach("Altholz", 5) if nr % 4 == 3 else flach("Altholz", 3)


def daube_winkel(k):
    a0 = FASS_START + k * 36
    return [a0, a0 + 12, a0 + 24, a0 + 36]


def bogen(n, r, y, grad0, grad1, hoehe, dicke, daten=0, teile=8):
    """Gesprungener Reif: offenes Band aus Rusteisen, Mitte auf Hoehe y (um die y-Achse)."""
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile + 1)]
    a, i, uv = BB.mantel(lambda _: r, winkel, y - hoehe / 2, y + hoehe / 2, dicke, (0.0, 0.5, 1.0), None, r, grad0)
    BB.schale(n, a, i, "reif", F.neu("reif"), F.neu("reifi"), flach("Rusteisen", 3), uv, daten=daten)


def deckelhaelfte(n, seed, zs):
    """Halber Deckel mit gezackter Bruchkante, flach in der xz-Ebene."""
    r = 0.244
    rnd = random.Random(seed)
    spalten = [(z, (0.0 if j % 2 else -0.05) + rnd.uniform(-0.015, 0.015), math.sqrt(max(r * r - z * z, 0.004)))
               for j, z in enumerate(zs)]
    BB.brett(n, spalten, 0.023, Matrix.Identity(4), "bodenbrett", F.neu("deckel%d" % seed), seed, links=True,
             rechts=False, seite=("Altholz", 2))


def fass_zerbrochen():
    heil, _, _ = fassstapel()
    n = Netz()
    n.zone = BB.zone_von(heil)
    # Die beiden unteren Faesser bleiben als halbe Schalen liegen (hinten mit Boden), vorn verschieden weit abgebrochen
    for idx, (nameb, stuecke) in enumerate((("barrel_left", ((3, 0.62), (4, 0.82), (5, 0.56), (6, 0.74), (7, 0.40))),
                                            ("barrel_right", ((3, 0.30), (4, 0.52), (5, 0.36), (6, 0.46), (7, 0.22))))):
        n.gruppe(nameb)
        _, x, y, z, _ = FASS_PLAETZE[idx]
        m = liege(x, y - 0.0155, z)             # ohne den Reif am Bauch liegen die Dauben selbst auf
        for k, bis in stuecke:
            v = len(n.flaechen)
            stab(n, daube_winkel(k), 0.0, jitter(10 + k + idx * 9, [bis] * 4, 0.07), daten=k + idx * 10)
            BB.bewegen(n, v, m)
        v = len(n.flaechen)
        n.scheibe(0.262, -0.012, 0.012, 10, Matrix.Identity(4), "bodenbrett", F.neu("boden%d" % idx), start=FASS_START,
                  unten=("Altholz", 2), rand=("Altholz", 2))
        BB.bewegen(n, v, m @ Matrix.Translation((0, 0.055, 0)))
        v = len(n.flaechen)
        bogen(n, r_bei(0.075) + 0.008, 0.075, -10.0, 215.0, 0.05, 0.012, daten=idx, teile=8)
        BB.bewegen(n, v, m)
    # Rechts liegt der vordere Deckel flach davor, links ein gesprungener Reif
    n.gruppe("barrel_right")
    v = len(n.flaechen)
    deckelhaelfte(n, 3, (-0.22, -0.11, 0.0, 0.11, 0.22))
    BB.legen(n, v, x=0.40, z=0.24, gier=-20, hoch=0.45, ruhen=False)
    for i, (gx, gz, gier) in enumerate(((0.30, -0.08, 14), (0.56, -0.02, -18))):
        v = len(n.flaechen)
        stab(n, daube_winkel(i + 1), jitter(30 + i, [0.08] * 4, 0.05), jitter(50 + i, [0.64] * 4, 0.12), daten=20 + i)
        BB.legen(n, v, x=gx, z=gz, gier=gier, nick=90, hoch=0.55, kippen=30.0)
    # Das obere Fass ist zerfallen: Dauben quer ueber die Schalen, ein Reif schraeg im Haufen
    n.gruppe("barrel_top")
    for i, (gx, gz, gier) in enumerate(((-0.14, -0.14, 74), (0.02, 0.06, 112), (-0.36, 0.22, 46), (0.20, -0.22, 86),
                                        (-0.02, 0.30, -62))):
        v = len(n.flaechen)
        stab(n, daube_winkel((i * 3 + 1) % 10), jitter(70 + i, [0.10] * 4, 0.08), jitter(90 + i, [0.72] * 4, 0.14),
             daten=40 + i)
        BB.legen(n, v, x=gx, z=gz, gier=gier, nick=90, hoch=0.8, kippen=30.0)
    v = len(n.flaechen)
    deckelhaelfte(n, 9, (-0.23, -0.12, -0.02, 0.09, 0.23))
    BB.legen(n, v, x=-0.06, z=0.34, gier=150, hoch=0.3, ruhen=False)
    v = len(n.flaechen)
    bogen(n, 0.33, 0.0, 30.0, 320.0, 0.05, 0.012, daten=2, teile=10)
    BB.legen(n, v, x=-0.05, z=0.02, gier=200, nick=24, hoch=0.8, kippen=40.0)
    n.gruppe("chocks")
    for i, (gx, gz, gier) in enumerate(((-0.66, -0.27, 0), (-0.64, 0.29, -38), (0.66, -0.28, 24), (0.66, 0.30, 0))):
        v = len(n.flaechen)
        keil(n, gx, gz, -1 if gx < 0 else 1)
        BB.legen(n, v, x=gx, z=gz, gier=gier, hoch=0.1, ruhen=False)

    def reif(t):
        eisen_rost = t.rauschen(9.0, 9) > 0.30
        t.setzen(None, "Rusteisen", 3.0 + 0.9 * (t.rauschen(17.0, 2) > 0.3))
        t.setzen(eisen_rost, "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))

    def bodenbrett(t):
        M.holz(3.6, brett=1.0, strich=0.9, achse="u", bretter=0.11)(t)

    def keil_maler(t):
        M.holz(3.0, brett=0.6, strich=1.0, achse="u")(t)
        t.setzen(t.ny > 0.3, "Altholz", 4.4)

    return n, {"fass": fass_maler, "reif": reif, "bodenbrett": bodenbrett, "keil": keil_maler}, {}


# ======================================================================================================= Kopflose Statue
# Gewandringe der Trauernden (#1465): (y, rx, zv, zh, cz, Faltentiefe)
RINGE = ((0.515, 0.315, 0.29, 0.34, -0.02, 1.0), (0.62, 0.25, 0.22, 0.28, -0.015, 1.0),
         (0.98, 0.195, 0.165, 0.19, 0.0, 0.85), (1.27, 0.165, 0.135, 0.14, 0.01, 0.55),
         (1.47, 0.240, 0.15, 0.165, 0.025, 0.25), (1.62, 0.250, 0.14, 0.16, 0.035, 0.08))
FALTEN = [1.0, 0.82, 1.12, 0.84, 1.08, 0.86, 1.04, 0.86, 1.10, 0.82, 1.12, 0.84]
STATUE_MASSSTAB = Matrix.Diagonal((1.20, 1.17, 1.20, 1.0))
FUSS = Vector((0.0, 0.52, 0.0))


def skalieren(n, ab):
    for f in n.flaechen[ab:]:
        f.setdefault("mal", list(f["pts"]))
        f["pts"] = [FUSS + STATUE_MASSSTAB @ (p - FUSS) for p in f["pts"]]


def zackenring(y, rx, rz, cz, hoehen, seg=10, start=90.0):
    """Ring mit je Ecke eigener Hoehe (Bruchrand)."""
    pts = []
    for i in range(seg):
        a = math.radians(start + 360.0 * i / seg)
        pts.append((rx * math.cos(a), y + hoehen[i % len(hoehen)], cz + rz * math.sin(a)))
    return pts


def statue_kopflos():
    n = Netz()
    n.gruppe("plinth")
    F.block(n, -0.39, 0.39, 0.0, 0.11, -0.39, 0.39, "sockel", "s1", verdeckt={"-y"})
    F.block(n, -0.31, 0.31, 0.11, 0.43, -0.31, 0.31, "schaft", "s2", verdeckt={"-y", "+y"})
    F.block(n, -0.37, 0.37, 0.43, 0.52, -0.37, 0.37, "gesims", "s3")
    n.gruppe("figure", (0.0, 0.52, 0.0))
    ab_figur = len(n.flaechen)
    ringe = [F.oval(y, rx, zv, zh, 12, cz=cz, faktoren=[1 + (f - 1) * amp for f in FALTEN])
             for y, rx, zv, zh, cz, amp in RINGE]
    F.loft(n, ringe, "gewand", "gewand", unten_flach=("Stein", 4), oben_flach=("Stein", 6))

    # Kapuzenkragen um den Stumpf: hinten hoch stehender Rest der Kapuze
    kragen = []
    for y, rx, zv, zh, cz in ((1.585, 0.215, 0.135, 0.165, 0.03), (1.645, 0.175, 0.115, 0.165, 0.025),
                              (1.665, 0.125, 0.085, 0.12, 0.03)):
        r = F.oval(y, rx, zv, zh, 10, cz=cz)
        kragen.append(r)
    kragen[1] = [(x, y + (0.075 if z < -0.02 else 0.0), z) for x, y, z in kragen[1]]
    kragen[2] = [(x, y + (0.07 if z < -0.02 else 0.0), z) for x, y, z in kragen[2]]
    F.loft(n, kragen, "kragen", "kragen")

    # Halsstumpf mit schraeger, zackiger Bruchflaeche
    hals = [zackenring(1.645, 0.088, 0.084, 0.05, [0.0]),
            zackenring(1.725, 0.072, 0.070, 0.062, [0.000, 0.012, 0.036, 0.020, 0.052, 0.062, 0.040, 0.048, 0.012, 0.022])]
    F.loft(n, hals, "bruch", "hals", spitze=(0.010, 1.752, 0.052))

    def aermel(punkte, radien, name):
        n.rohr(punkte, radien, 5, "aermel", F.neu(name))

    def hand(von, nach, breit, name):
        a, b = Vector(von), Vector(nach)
        u = (b - a).normalized()
        q = u.cross(Vector((0, 0, 1))).normalized()
        d = q.cross(u).normalized()
        ringe_h = []
        for s, w, t_ in ((0.0, 0.72, 0.030), (0.42, 1.0, 0.028), (1.0, 0.62, 0.016)):
            c = a + (b - a) * s
            ringe_h.append([c + q * breit * w + d * t_, c - q * breit * w + d * t_, c - q * breit * w - d * t_,
                            c + q * breit * w - d * t_])
        F.loft(n, ringe_h, "hand", name)

    def behang(x0, x1, z0, z1, oben, spitze_y, name):
        ringe_b = [[(x0 * 0.7 + x1 * 0.3, spitze_y, z0 * 0.6 + z1 * 0.4), (x0 * 0.3 + x1 * 0.7, spitze_y - 0.04, z0 * 0.6 + z1 * 0.4),
                    (x0 * 0.3 + x1 * 0.7, spitze_y - 0.04, z0 * 0.4 + z1 * 0.6), (x0 * 0.7 + x1 * 0.3, spitze_y, z0 * 0.4 + z1 * 0.6)],
                   [(x0, oben, z0), (x1, oben, z0), (x1, oben, z1), (x0, oben, z1)]]
        F.loft(n, ringe_b, "zipfel", name)

    # linker Arm (bei +x): heil, haelt ein geschlossenes Buch vor der Huefte
    aermel([(0.19, 1.575, 0.035), (0.270, 1.32, 0.075), (0.150, 1.205, 0.215)], [0.088, 0.084, 0.060], "arm_l")
    behang(0.175, 0.300, 0.03, 0.14, 1.30, 0.94, "behang_l")
    hand((0.150, 1.200, 0.230), (0.050, 1.160, 0.262), 0.046, "hand_l")
    # rechter Arm (bei -x): am Unterarm abgebrochen, der Rest ragt zum Buch
    aermel([(-0.190, 1.575, 0.035), (-0.272, 1.32, 0.070)], [0.088, 0.084], "arm_r")
    behang(-0.305, -0.175, 0.02, 0.13, 1.30, 0.99, "behang_r")
    n.rohr([(-0.268, 1.318, 0.070), (-0.215, 1.285, 0.160)], [0.080, 0.062], 5, "aermel", F.neu("stumpf"))
    v = len(n.flaechen)
    a, b = Vector((-0.219, 1.287, 0.154)), Vector((-0.185, 1.267, 0.212))
    u = (b - a).normalized()
    q = u.cross(Vector((0, 1, 0))).normalized()
    d = q.cross(u).normalized()
    zacken = (0.000, 0.022, -0.012, 0.016, -0.006)
    r0 = [a + (q * math.cos(math.tau * k / 5) + d * math.sin(math.tau * k / 5)) * 0.058 for k in range(5)]
    r1 = [a + u * (0.028 + zacken[k]) + (q * math.cos(math.tau * k / 5) + d * math.sin(math.tau * k / 5)) * 0.050
          for k in range(5)]
    F.loft(n, [r0, r1], "bruch", "armbruch", spitze=tuple(a + u * 0.038))
    # Buch: liegt quer vor dem Leib, von der linken Hand gehalten
    bm = lage(-0.012, 1.155, 0.245, gier=-6, nick=-10, roll=-14)
    F.block(n, -0.130, 0.110, -0.075, 0.075, -0.040, 0.030, "buch", "buch", m=bm)
    skalieren(n, ab_figur)

    # Der abgefallene Kopf mit Kapuze liegt am Sockel, auf der Seite, Gesicht nach vorn
    n.gruppe("head_fallen")
    v = len(n.flaechen)
    kr = []
    for y, rx, zv, zh, cz, vorn in ((-0.045, 0.158, 0.125, 0.13, 0.0, 1.0), (0.065, 0.150, 0.170, 0.15, 0.0, 0.16),
                                    (0.175, 0.148, 0.190, 0.16, -0.005, 0.28), (0.265, 0.104, 0.150, 0.12, -0.02, 0.92)):
        r = F.oval(y, rx, zv, zh, 10, cz=cz)
        x, yy, z = r[0]
        r[0] = (x, yy, cz + zv * vorn)
        kr.append(r)
    F.loft(n, kr, "kapuze", "kapuze", spitze=(0.0, 0.325, -0.085))
    gesicht = [[(-0.030, 0.015, 0.020), (0.030, 0.015, 0.020), (0.022, 0.012, 0.088), (-0.022, 0.012, 0.088)],
               [(-0.064, 0.085, 0.010), (0.064, 0.085, 0.010), (0.038, 0.085, 0.108), (-0.038, 0.085, 0.108)],
               [(-0.064, 0.175, 0.010), (0.064, 0.175, 0.010), (0.046, 0.180, 0.092), (-0.046, 0.180, 0.092)]]
    F.loft(n, gesicht, "gesicht", "gesicht")
    BB.bewegen(n, v, Matrix.Diagonal((1.2, 1.17, 1.2, 1.0)))
    BB.legen(n, v, x=0.60, z=0.20, gier=-24, roll=14, nick=-62, hoch=0.3, ruhen=False)
    for i, (x, z, s) in enumerate(((0.30, 0.47, 0.045), (0.80, 0.02, 0.032), (0.46, 0.44, 0.026))):
        brocken(n, x, z, s * 2.2, s * 1.4, s * 1.8, 20 + i, gier=37 * i, feld="splitter", tag="bruch")

    def gewand(t):
        ys = [r[0] for r in RINGE]
        cz = np.interp(t.y, ys, [r[4] for r in RINGE])
        i = np.mod((np.degrees(np.arctan2(t.z - cz, t.x)) - 90.0) / 30.0, 12.0)
        f = np.interp(i, np.arange(13), FALTEN + FALTEN[:1])
        amp = np.interp(t.y, ys, [max(r[5], 0.45) for r in RINGE])
        s = 7.6 + (f - 1.0) * 40.0 * amp
        a = t.rauschen(6.0, 31, streck=(1.0, 4.0, 1.0))
        s += 0.8 * (a > 0.25) - 0.8 * (a < -0.3)
        t.setzen(None, "Stein", s)
        t.setzen(t.ny > 0.5, "Stein", 11.6)
        saum = (t.y > 0.562) & (t.y < 0.598) & (np.hypot(t.x, t.z) > 0.16)
        t.setzen(saum, "Stein", 13.4)
        t.setzen((t.y >= 0.598) & (t.y < 0.622) & (np.hypot(t.x, t.z) > 0.16), "Stein", 3.0)

    def aermel_maler(t):
        M.stein(10.6, kante=False, bruch=0.8, streifen=True)(t)
        t.setzen(t.ny > 0.45, "Stein", 13.2)
        t.setzen(t.ny < -0.45, "Stein", 3.0)

    def zipfel(t):
        M.stein(9.0, kante=False, bruch=0.8, streifen=True)(t)
        t.setzen((t.v - t.v0 < 2 * PX) & (np.abs(t.ny) < 0.6), "Stein", 12.6)

    def hand_maler(t):
        M.stein(14.0, kante=False, bruch=0.95)(t)
        lang = np.mod(t.u + 0.004, 0.032) < PX * 0.9
        t.setzen(lang & (t.v > (t.v0 + 2 * t.v1) / 3), "Stein", 10.0)

    def kragen_maler(t):
        M.stein(10.8, kante=False, bruch=0.8, streifen=True)(t)
        t.setzen(t.ny > 0.45, "Stein", 12.8)
        t.setzen((t.y > 1.60) & (t.y < 1.625), "Stein", 3.4)

    def bruch(t):
        s = np.full(t.n, 13.4)
        a = t.rauschen(17.0, 45)
        s -= 3.4 * (a > 0.25) + 1.6 * (a < -0.35)
        s -= 5.0 * (t.rauschen(24.0, 46) > 0.55)
        t.setzen(None, "Stein", s)

    def buch(t):
        M.stein(8.0, kante=False, bruch=0.8)(t)
        t.setzen(t.ny > 0.5, "Stein", 12.0)
        schnitt = (np.abs(t.y) < 0.040) & (np.abs(t.ny) < 0.6)
        t.setzen(schnitt & (np.mod(t.y, 3 * PX) < 1.2 * PX), "Stein", 6.0)
        t.setzen(schnitt & (np.mod(t.y, 3 * PX) >= 1.2 * PX), "Stein", 13.0)

    def kapuze(t):
        M.stein(11.6, kante=False, bruch=0.75, streifen=True)(t)
        hoehlung = (t.z > 0.0) & (np.abs(t.x) < 0.132) & (t.y > -0.005) & (t.y < 0.26) & (t.z < 0.18)
        t.setzen(hoehlung, "Stein", 2.0)
        t.setzen(hoehlung & (np.abs(t.x) > 0.088), "Stein", 12.6)

    def gesicht_maler(t):
        t.setzen(None, "Stein", 10.0)
        vorn = t.z > 0.06
        t.setzen(vorn & (t.y < 0.072), "Stein", 12.2)
        for sx in (-1, 1):
            t.setzen(vorn & (np.abs(t.x - sx * 0.028) < 1.6 * PX) & (np.abs(t.y - 0.118) < 1.3 * PX), "Stein", 2.0)
        t.setzen(vorn & (np.abs(t.y - 0.050) < 0.8 * PX) & (np.abs(t.x) < 0.016), "Stein", 4.0)
        t.setzen(vorn & (np.abs(t.x) < 0.8 * PX) & (t.y >= 0.072) & (t.y < 0.115), "Stein", 7.0)

    def schaft(t):
        M.stein(6.6, bruch=0.68)(t)
        for achse, normal in ((t.x, np.abs(t.nz) > 0.7), (t.z, np.abs(t.nx) > 0.7)):
            innen = normal & M.spitzbogen(achse, t.y, 0.0, 0.15, 0.30, 0.22)
            aussen = normal & M.spitzbogen(achse, t.y, 0.0, 0.15, 0.30, 0.22, plus=2.6 * PX)
            t.setzen(aussen & ~innen, "Stein", 13.0)
            t.setzen(innen, "Stein", 1.6)
        senk = np.abs(t.ny) < 0.6
        t.setzen(senk & (t.y < 0.140), "Stein", 1.2)
        t.setzen(senk & (t.y > 0.405), "Stein", 2.2)

    maler = {"sockel": zonen(M.stein(6.2), deck=11.4, kante=12.2), "schaft": schaft,
             "gesims": zonen(M.stein(11.8), deck=13.4, kante=14.0, fuge=2.0), "gewand": gewand, "kragen": kragen_maler,
             "bruch": bruch, "aermel": aermel_maler, "zipfel": zipfel, "hand": hand_maler, "buch": buch,
             "kapuze": kapuze, "gesicht": gesicht_maler}
    return n, maler, {}


# ================================================================================================================ Brocken
def brocken(n, x, z, sx, sy, sz, seed, gier=0.0, nick=0.0, roll=0.0, hub=0.22, tag="stein", feld="brocken", y=None,
            legen=True, daten=None):
    """Unregelmaessiger Steinblock (acht verzogene Ecken). Er faellt senkrecht auf Boden oder frueher Gelegtes."""
    r = random.Random(seed)
    ecken = {}
    for i in (-1, 1):
        for j in (-1, 1):
            for k in (-1, 1):
                ecken[(i, j, k)] = Vector((i * sx / 2 * (1 - r.uniform(0.0, hub)), j * sy / 2 * (1 - r.uniform(0.0, hub)),
                                           k * sz / 2 * (1 - r.uniform(0.0, hub))))
    seiten = (((1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)), ((-1, -1, 1), (-1, 1, 1), (-1, 1, -1), (-1, -1, -1)),
              ((-1, 1, 1), (1, 1, 1), (1, 1, -1), (-1, 1, -1)), ((-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)),
              ((-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)), ((1, -1, -1), (-1, -1, -1), (-1, 1, -1), (1, 1, -1)))
    k = n.neu()
    v = len(n.flaechen)
    name = F.neu(feld)
    for s, q in enumerate(seiten):
        p = [ecken[c] for c in q]
        a, b = (p[1] - p[0]).normalized(), None
        nrm = (p[1] - p[0]).cross(p[2] - p[0]).normalized()
        b = nrm.cross(a)
        uv = [((c - p[0]).dot(a), (c - p[0]).dot(b)) for c in p]
        n.flaeche(k, p, tag, "%s_%d" % (name, s), uv, seed if daten is None else daten)
    if legen:
        BB.legen(n, v, x=x, z=z, gier=gier, nick=nick, roll=roll, hoch=1.6 if y is None else y)
    else:
        BB.bewegen(n, v, lage(x, sy / 2 if y is None else y, z, gier=gier, nick=nick, roll=roll))


# ================================================================================================================ Schutt
def schutthaufen():
    n = Netz()
    n.gruppe("rubble")
    # Huegel aus Moertel und Splitt
    ringe = []
    r = random.Random(3)
    fak = [r.uniform(0.72, 1.12) for _ in range(12)]
    for y, rx, rz, cx, cz in ((0.0, 0.80, 0.60, 0.0, 0.0), (0.07, 0.66, 0.48, -0.02, -0.02), (0.19, 0.42, 0.30, -0.08, -0.08),
                              (0.27, 0.15, 0.11, -0.12, -0.10)):
        ringe.append([(cx + rx * fak[i] * math.cos(math.tau * i / 12), y, cz + rz * fak[i] * math.sin(math.tau * i / 12))
                      for i in range(12)])
    F.loft(n, ringe, "grus", "grus", unten_flach=("Stein", 3), spitze=(-0.13, 0.31, -0.11))
    # Grosse Quader: behauene Mauersteine, kreuz und quer
    for args in ((-0.30, -0.20, 0.50, 0.24, 0.30, 1, 18, 6, -8), (0.24, -0.18, 0.44, 0.22, 0.28, 2, -28, -4, 14),
                 (-0.02, -0.10, 0.42, 0.20, 0.26, 3, 52, 18, 6), (-0.55, 0.14, 0.34, 0.20, 0.24, 4, -62, 0, 22),
                 (0.50, 0.14, 0.38, 0.19, 0.24, 5, 34, 8, -18), (0.06, 0.24, 0.36, 0.18, 0.22, 6, -12, 34, 10),
                 (-0.20, 0.02, 0.28, 0.17, 0.20, 7, 74, -26, 30)):
        x, z, sx, sy, sz, seed, g, ni, ro = args
        brocken(n, x, z, sx * 1.12, sy * 1.12, sz * 1.12, seed, gier=g, nick=ni, roll=ro, hub=0.34)
    for i, (x, z, s) in enumerate(((0.34, 0.38, 0.14), (-0.34, 0.40, 0.11), (0.66, -0.12, 0.12), (-0.70, -0.14, 0.13),
                                   (0.02, 0.48, 0.09), (0.70, 0.34, 0.08), (-0.58, 0.40, 0.07), (0.22, 0.52, 0.06),
                                   (-0.78, 0.10, 0.09), (0.78, 0.06, 0.07), (-0.12, 0.54, 0.05), (0.54, 0.40, 0.11))):
        brocken(n, x, z, s * 1.3, s * 0.8, s, 40 + i, gier=47 * i + 11, nick=12 * (i % 3), roll=9 * (i % 4), feld="klein")
    # Gesplitterter Deckenbalken, quer im Haufen
    n.gruppe("rubble")
    v = len(n.flaechen)
    BB.brett(n, BB.enden(1.34, 0.17, 11, 4, 0.14, 0.16), 0.14, Matrix.Identity(4), "balken", F.neu("balken"), 3,
             links=True, rechts=True, seite=("Altholz", 1), bruch=("Altholz", 5))
    BB.bewegen(n, v, lage(0.05, 0.0, 0.14, gier=36, roll=26))                   # lehnt: unten vorn, oben im Haufen
    tief = min(p.y for f in n.flaechen[v:] for p in f["pts"])
    BB.bewegen(n, v, Matrix.Translation((0, -tief, 0)))

    def grus(t):
        s = np.full(t.n, 4.6)
        a = t.rauschen(10.0, 41)
        s += 2.6 * (a > 0.28) - 1.8 * (a < -0.3)
        s += 3.0 * (t.rauschen(21.0, 42) > 0.55)
        t.setzen(None, "Stein", s)

    def stein(t):
        M.stein(6.6, kante=False, bruch=0.62)(t)
        ton = (zufall(t.daten) - 0.5) * 2.4
        t.dazu(np.ones(t.n, bool), ton)
        t.setzen(t.ny > 0.55, "Stein", 11.8)
        t.dazu((t.ny > 0.55) & (t.rauschen(9.0, 33) > 0.25), -2.0)
        t.dazu((t.ny > 0.55) & (t.rauschen(19.0, 34) > 0.5), -2.4)
        rand = np.minimum(np.minimum(t.u - t.u0, t.u1 - t.u), np.minimum(t.v - t.v0, t.v1 - t.v))
        t.setzen((rand < 1.2 * PX) & (t.ny > 0.45) & (t.rauschen(11.0, 35) > 0.3), "Stein", 13.6)      # Schartige Kanten
        # alter Moertel an einzelnen Flaechen
        t.setzen((t.rauschen(7.0, 51) > 0.45) & (zufall(t.daten * 7.0 + np.round(t.nx * 2)) > 0.55), "Wachsleinen", 1.0)

    def balken(t):
        M.holz(1.6, brett=0.8, strich=1.2, achse="u")(t)
        t.setzen(t.ny > 0.6, "Altholz", 2.3 + 1.0 * (t.rauschen(30.0, 8, streck=(6.0, 1.0, 1.0)) > 0.2))

    return n, {"grus": grus, "stein": stein, "balken": balken}, {}


# ================================================================================================================ Kerzen
def kerze(n, x, y0, z, hoehe, dicke, daten=0, m=None):
    """Die Kerze des angenommenen Kerzenstaenders (#1399): 5 Seiten, Fuss breiter, Kuppe mit Docht."""
    mm = m if m is not None else lage(x, y0, z, gier=40 * daten)
    r = dicke
    n.drehkoerper([(0.0, 0.0), (0.040 * r, 0.006), (0.031 * r, hoehe), (0.016 * r, hoehe + 0.009),
                   (0.0, hoehe + 0.003)], 5, mm, "wachs", F.neu("kerze"), r_ref=0.032 * r, daten=daten)
    n.rohr([(0, hoehe, 0), (0.004, hoehe + 0.028, 0)], 0.0055, 3, "docht", F.neu("docht"), m=mm)
    return mm @ Vector((0.004, hoehe + 0.035, 0))


def pfuetze(n, x, z, rx, rz, h, seed, feld, seg=10):
    r = random.Random(seed)
    fak = [r.uniform(0.6, 1.2) for _ in range(seg)]
    ring = lambda f, y: [(x + rx * f * fak[i] * math.cos(math.tau * i / seg), y,
                          z + rz * f * fak[i] * math.sin(math.tau * i / seg)) for i in range(seg)]
    F.loft(n, [ring(1.0, 0.0), ring(0.82, h)], "pfuetze", feld, unten_flach=("Wachsleinen", 0))


def kerzengruppe():
    n = Netz()
    anker = {}
    n.gruppe("wax")
    pfuetze(n, -0.02, 0.0, 0.25, 0.19, 0.022, 4, "lache_a", 7)
    pfuetze(n, 0.22, 0.09, 0.10, 0.085, 0.016, 9, "lache_b", 6)
    pfuetze(n, -0.24, -0.07, 0.09, 0.075, 0.015, 17, "lache_c", 6)
    n.gruppe("holder")
    n.drehkoerper([(0.0, 0.012), (0.082, 0.014), (0.105, 0.052), (0.090, 0.052), (0.074, 0.032), (0.0, 0.032)], 6,
                  lage(-0.035, 0, -0.035), "teller", "teller", r_ref=0.105)
    n.rohr([(-0.135, 0.040, -0.035), (-0.178, 0.050, -0.035), (-0.176, 0.010, -0.035), (-0.128, 0.020, -0.035)],
           0.011, 3, "teller", "griff")
    n.gruppe("candles")
    liste = ((-0.035, 0.030, -0.035, 0.34, 1.50), (0.075, 0.015, -0.055, 0.25, 1.25), (-0.125, 0.015, 0.050, 0.17, 1.30),
             (0.050, 0.015, 0.075, 0.10, 1.55), (0.225, 0.012, 0.085, 0.19, 1.05), (-0.255, 0.012, -0.070, 0.07, 1.20))
    for i, (x, y, z, h, d) in enumerate(liste):
        spitze = kerze(n, x, y, z, h, d, daten=i)
        anker["flame_%d" % i] = (spitze.x, spitze.y, spitze.z)
    # eine umgefallene Kerze vor der Lache
    kerze(n, 0, 0, 0, 0.15, 1.15, daten=7, m=lage(0.085, 0.0425, 0.165, gier=64, roll=86))

    def pf(t):
        s = np.full(t.n, 2.0)
        s += 1.0 * (t.rauschen(16.0, 61) > 0.2) - 0.8 * (t.rauschen(13.0, 63) < -0.3)
        t.setzen(None, "Wachsleinen", s)
        t.setzen(t.y < 0.006, "Wachsleinen", 0.6)

    return n, {"pfuetze": pf, "teller": eisen(2.4, rost=0.30, licht=4.6), "wachs": wachs(3.4), "docht": docht}, anker


# ================================================================================================================ Staender
def kerzenstaender_gross():
    n = Netz()
    n.gruppe("stand")
    anker = {}
    for k in range(3):
        m = lage(gier=30 + 120 * k)
        n.rohr([(0.0, 0.34, 0), (0.12, 0.23, 0), (0.25, 0.038, 0), (0.335, 0.036, 0), (0.375, 0.095, 0)],
               [0.040, 0.034, 0.031, 0.036, 0.022], 4, "eisen", F.neu("bein"), m=m)
    n.rohr([(0, 0.22, 0), (0, 1.55, 0)], 0.034, 6, "eisen", "schaft")
    for y, r, hh in ((0.34, 0.090, 0.09), (0.80, 0.066, 0.055), (1.06, 0.052, 0.04)):
        n.drehkoerper([(0.0, y - hh), (r, y), (0.0, y + hh)], 6, lage(), "knauf", F.neu("knauf"), r_ref=r)
    # Kranz: Reif mit fuenf Kerzen, getragen von geschwungenen Armen (Spitzbogen-Umriss)
    ring_y, R = 1.46, 0.36
    n.ring([(R - 0.024, ring_y - 0.028), (R + 0.024, ring_y - 0.028), (R + 0.024, ring_y + 0.028),
            (R - 0.024, ring_y + 0.028)], 10, Matrix.Identity(4), "reif", F.neu("reif"), start=90)
    for i in range(5):
        a = math.radians(90 + 72 * i)
        c, s = math.cos(a), math.sin(a)
        n.rohr([(0, 1.12, 0), (0.10 * c, 1.19, 0.10 * s), (0.25 * c, 1.31, 0.25 * s), (R * c, ring_y - 0.01, R * s)],
               0.022, 4, "eisen", F.neu("arm"))
        x, z = R * c, R * s
        n.drehkoerper([(0.0, ring_y + 0.01), (0.070, ring_y + 0.045), (0.058, ring_y + 0.060), (0.0, ring_y + 0.050)], 6,
                      lage(x, 0, z), "pfanne", F.neu("pfanne"), r_ref=0.07)
        n.drehkoerper([(0.0, ring_y - 0.14), (0.026, ring_y - 0.06), (0.0, ring_y - 0.02)], 4, lage(x, 0, z, gier=45),
                      "knauf", F.neu("tropf"), r_ref=0.03)
    n.drehkoerper([(0.0, 1.52), (0.088, 1.585), (0.070, 1.605), (0.0, 1.59)], 6, lage(), "pfanne", F.neu("mitte"),
                  r_ref=0.09)
    n.gruppe("candles", (0.0, ring_y, 0.0))
    hoehen = (0.17, 0.11, 0.23, 0.08, 0.19)
    for i, h in enumerate(hoehen):
        a = math.radians(90 + 72 * i)
        sp = kerze(n, R * math.cos(a), ring_y + 0.050, R * math.sin(a), h, 1.15, daten=i)
        anker["flame_%d" % i] = (sp.x, sp.y, sp.z)
    sp = kerze(n, 0.0, 1.590, 0.0, 0.27, 1.45, daten=5)
    anker["flame_5"] = (sp.x, sp.y, sp.z)
    return n, {"eisen": eisen(2.3, rost=0.42), "knauf": eisen(2.8, rost=0.38), "reif": eisen(2.2, rost=0.40, licht=5.0),
               "pfanne": eisen(2.6, rost=0.40, licht=4.8), "wachs": wachs(3.4), "docht": docht}, anker


# ================================================================================================================ Tonkrug
KRUG = [(0.0, 0.0), (0.112, 0.0), (0.168, 0.075), (0.190, 0.170), (0.165, 0.270), (0.095, 0.345), (0.062, 0.385),
        (0.058, 0.430), (0.088, 0.475), (0.066, 0.478), (0.048, 0.440), (0.0, 0.440)]
KRUG_START = -108.0


def krug_maler(t):
    """Irdenware: unten roher Ton, oben dunkle Glasur mit Tropfrand; innen dunkel."""
    r = np.hypot(t.x, t.z)
    s = np.full(t.n, 3.8)
    a = t.rauschen(13.0, 6)
    s += 0.9 * (a > 0.3) - 0.9 * (a < -0.3)
    s -= 1.0 * (t.rauschen(27.0, 8) > 0.55)
    t.setzen(None, "Ton", s)
    rille = (np.abs(t.y - 0.105) < PX * 0.8) | (np.abs(t.y - 0.125) < PX * 0.8)
    t.setzen(rille, "Ton", 1.6)
    grenze = 0.232 + 0.030 * PB.TB.rauschen3(np.stack([np.arctan2(t.z, t.x) * 2.3, t.z * 0, t.x * 0], 1) + 5.0, 1.6, 12)
    glasur = t.y > grenze
    g = np.full(t.n, 1.9)
    g += 0.9 * (t.rauschen(9.0, 14, streck=(1.0, 2.5, 1.0)) > 0.3)
    t.setzen(glasur, "Altholz", g)
    t.setzen(glasur & (t.y < grenze + 1.6 * PX), "Altholz", 0.6)
    glanz = glasur & (np.mod(np.arctan2(t.z, t.x) - 2.25, math.tau) < 0.34) & (t.y > 0.245) & (t.y < 0.33)
    t.setzen(glanz, "Altholz", 5.2)
    t.setzen(t.y > 0.462, "Ton", 5.0)                                                    # abgestossener Rand
    t.setzen((t.y > 0.43) & (r < 0.058) & (t.ny > -0.2), "Tiefe", 0.0)


def tonkrug():
    n = Netz()
    n.gruppe("body")
    n.drehkoerper(KRUG, 10, lage(), "krug", "bauch", start=KRUG_START, r_ref=0.19)
    n.rohr([(-0.062, 0.455, 0), (-0.150, 0.468, 0), (-0.208, 0.392, 0), (-0.205, 0.300, 0), (-0.150, 0.250, 0)],
           [0.022, 0.026, 0.026, 0.024, 0.026], 5, "henkel", "henkel")
    # Ausgussschnabel gegenueber dem Henkel
    k = n.neu()
    fuss, spitze_ = Vector((0.050, 0.428, 0.0)), Vector((0.126, 0.488, 0.0))
    links, rechts = Vector((0.068, 0.476, -0.045)), Vector((0.068, 0.476, 0.045))
    for i, pts in enumerate(((fuss, spitze_, links), (fuss, rechts, spitze_), (links, spitze_, rechts),
                             (fuss, links, rechts))):
        n.flaeche(k, list(pts), "henkel", "schnabel_%d" % i, [(p.x + p.z, p.y) for p in pts])

    def henkel(t):
        s = np.full(t.n, 1.9)
        s += 0.9 * (t.rauschen(19.0, 14) > 0.3)
        t.setzen(None, "Altholz", s)
        t.setzen(t.ny > 0.55, "Altholz", 3.4)

    return n, {"krug": krug_maler, "henkel": henkel}, {}


def scherbe(n, grad0, grad1, unten, oben, daten, dicke=0.020, teile=2):
    """Schale aus der Krugwand; unten/oben je Spalte (Liste) oder Zahl."""
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile + 1)]
    ys = [y for _, y in KRUG[1:9]]
    rs = [r for r, _ in KRUG[1:9]]
    a, i, uv = BB.mantel(lambda y: float(np.interp(y, ys, rs)), winkel, unten, oben, dicke, (0.0, 0.4, 0.7, 1.0), None,
                         0.19, KRUG_START)
    BB.schale(n, a, i, "krug", F.neu("scherbe"), F.neu("innen"), flach("Ton", 5), uv, daten=daten, tag_i="innen")


def tonkrug_zerbrochen():
    heil, _, _ = tonkrug()
    n = Netz()
    n.zone = BB.zone_von(heil)
    n.gruppe("body")
    # Stehender Rest: hinten eine hohe Wandscherbe, vorn nur ein niedriger Rand (so sieht man hinein)
    for a0, a1, o in ((216, 288, (0.20, 0.27, 0.17)), (288, 342, (0.17, 0.11, 0.08)), (162, 216, (0.07, 0.12, 0.20)),
                      (-18, 54, (0.08, 0.05, 0.06)), (54, 108, (0.06, 0.08, 0.04)), (108, 162, (0.04, 0.06, 0.07))):
        scherbe(n, a0, a1, 0.0, list(o), a0)
    n.drehkoerper([(0.0, 0.0), (0.110, 0.0), (0.118, 0.012), (0.0, 0.020)], 10, lage(), "innen", "boden",
                  start=KRUG_START, r_ref=0.12)
    # Zwei grosse Scherben vorn, Glasur nach oben
    for i, (gx, gz, gier, w0, breite, u, o) in enumerate(((0.12, 0.12, 24, 40, 66, 0.19, 0.36),
                                                          (-0.12, 0.12, -40, 130, 58, 0.14, 0.31))):
        v = len(n.flaechen)
        scherbe(n, w0, w0 + breite, [u, u + 0.05, u + 0.012], [o - 0.03, o, o - 0.06], 10 + i)
        BB.legen(n, v, x=gx, z=gz, gier=gier, nick=-82, roll=8 * i, hoch=0.3)
    # Hals mit Henkel liegt vorn im Napf
    v = len(n.flaechen)
    n.drehkoerper([(0.0, 0.405), (0.046, 0.385), (0.074, 0.340), (0.094, 0.345), (0.062, 0.385), (0.058, 0.430),
                   (0.088, 0.475), (0.066, 0.478), (0.048, 0.440), (0.0, 0.440)], 10, lage(), "krug", "hals",
                  start=KRUG_START, r_ref=0.19)
    zacken = (0.0, 0.028, -0.006, 0.040, 0.008, 0.022, -0.010, 0.034, 0.004, 0.016)
    for i, f in enumerate(n.flaechen[v:]):
        if i < 20:                                                      # die ersten beiden Ringe: Hoehlung
            f["feld"] = flach("Tiefe", 0) if i < 10 else flach("Ton", 3)
        neu_ = []
        for q in f["pts"]:
            if q.y < 0.3535 and math.hypot(q.x, q.z) > 0.07:            # Bruchrand zacken
                k_ = int(round((math.degrees(math.atan2(q.z, q.x)) - KRUG_START) / 36.0)) % 10
                q = Vector((q.x, q.y - zacken[k_], q.z))
            neu_.append(q)
        f["pts"] = neu_
    n.rohr([(-0.062, 0.455, 0), (-0.150, 0.468, 0), (-0.208, 0.392, 0), (-0.198, 0.335, 0)], [0.022, 0.026, 0.026, 0.022],
           5, "henkel", "henkel")
    BB.bewegen(n, v, Matrix.Rotation(math.radians(90), 4, "Y"))                  # Henkel zur Seite, nicht nach unten
    BB.legen(n, v, x=0.075, z=0.075, gier=-40, roll=97, hoch=0.3)

    def innen(t):
        # unglasierter Scherben innen: heller als die Glasur, damit die Bruchstuecke als Ton lesen
        s = np.full(t.n, 3.6)
        s += 0.9 * (t.rauschen(17.0, 3) > 0.3) - 0.9 * (t.rauschen(11.0, 5) > 0.35)
        t.setzen(None, "Ton", s)

    _, maler, _ = tonkrug()
    maler["innen"] = innen
    return n, maler, {}


# ================================================================================================================ Spinnweben
def faden(n, pts, r, feld="faden", tag="faden"):
    radien = r if isinstance(r, (list, tuple)) else [r] * len(pts)
    n.rohr(pts, radien, 3, tag, F.neu(feld))


def haut(n, a, b, c, dicke, tag="haut"):
    """Zerrissene, staubige Gewebeflaeche als duennes Dreiecksprisma."""
    a, b, c = Vector(a), Vector(b), Vector(c)
    nrm = (b - a).cross(c - a).normalized() * (dicke / 2)
    k = n.neu()
    name = F.neu("haut")
    e1 = (b - a).normalized()
    e2 = (b - a).cross(c - a).normalized().cross(e1)
    uv = [((p - a).dot(e1), (p - a).dot(e2)) for p in (a, b, c)]
    oben, unten = [a + nrm, b + nrm, c + nrm], [a - nrm, b - nrm, c - nrm]
    n.flaeche(k, oben, tag, name + "o", uv)
    n.flaeche(k, unten[::-1], tag, name + "o", uv[::-1])
    for i in range(3):
        j = (i + 1) % 3
        n.flaeche(k, [oben[j], oben[i], unten[i], unten[j]], tag, flach("Stein", 11))


def spinnweben():
    """Netz in der oberen Raumecke: Speichen von der Nabe zu Waenden und Decke, durchhaengende Ringfaeden,
    zerrissene Gewebefetzen in der Ecke und zwei lose Faeden."""
    n = Netz()
    n.gruppe("web")
    nabe = Vector((0.26, -0.27, 0.26))
    anker = [(1.15, 0.0, 0.02), (0.90, -0.56, 0.008), (0.44, -1.10, 0.008), (0.008, -0.96, 0.42), (0.008, -0.54, 1.02),
             (0.02, 0.0, 1.20), (0.70, 0.0, 0.70)]
    anker = [Vector(p) for p in anker]
    achse = Vector((1, -1, 1)).normalized()
    u = achse.orthogonal().normalized()
    w = achse.cross(u)
    anker.sort(key=lambda p: math.atan2((p - nabe).dot(w), (p - nabe).dot(u)))
    speichen = []
    for i, a in enumerate(anker):
        mitte = nabe.lerp(a, 0.5) + Vector((0, -0.035, 0))
        speichen.append((nabe, mitte, a))
        faden(n, [nabe, mitte, a], [0.014, 0.011, 0.008])
    r = random.Random(12)

    def auf(i, t):
        p0, m, p1 = speichen[i]
        return p0.lerp(m, t * 2) if t <= 0.5 else m.lerp(p1, (t - 0.5) * 2)

    luecken = {(2, 1), (4, 2), (5, 0), (1, 2), (6, 2)}
    for ring, t in enumerate((0.30, 0.55, 0.80)):
        for i in range(len(speichen)):
            j = (i + 1) % len(speichen)
            if (i, ring) in luecken:
                a = auf(i, t)
                faden(n, [a, a + Vector((r.uniform(-0.03, 0.03), -0.14 - 0.05 * ring, r.uniform(-0.03, 0.03)))],
                      [0.0085, 0.0055], "lose")
                continue
            a, b = auf(i, t + r.uniform(-0.04, 0.04)), auf(j, t + r.uniform(-0.04, 0.04))
            m = a.lerp(b, 0.5).lerp(nabe, 0.12) + Vector((0, -0.045 - 0.02 * ring, 0))
            faden(n, [a, m, b], 0.0085)
    # Gewebeschleier in den Feldern an der Nabe: folgen Speichen und Faeden, unterer Rand zerrissen
    for i, ende_a, ende_b, sack in ((0, 0.55, 0.42, 0.05), (2, 0.30, 0.56, 0.08), (3, 0.62, 0.62, 0.11),
                                    (5, 0.42, 0.30, 0.07), (6, 0.30, 0.45, 0.04)):
        j = (i + 1) % len(speichen)
        a0, a1 = auf(i, 0.04), auf(i, ende_a)
        b0, b1 = auf(j, 0.04), auf(j, ende_b)
        unten = a1.lerp(b1, 0.5).lerp(nabe, 0.25) + Vector((0, -sack, 0))
        zahn = a1.lerp(b1, 0.75).lerp(nabe, 0.45) + Vector((0, -sack * 0.2, 0))
        kern = nabe + Vector((0, -0.02, 0))
        for p, q in ((a0, a1), (a1, unten), (unten, zahn), (zahn, b1), (b1, b0)):
            haut(n, kern, p, q, 0.005)
    haut(n, (0.006, -0.006, 0.42), (0.42, -0.006, 0.006), nabe, 0.006)
    # lange, lose Faeden
    faden(n, [auf(1, 0.82), auf(1, 0.82) + Vector((0.02, -0.34, 0.01))], [0.009, 0.006], "strang")
    q = auf(4, 0.66)
    faden(n, [q, q + Vector((0.0, -0.24, 0.03)), q + Vector((0.03, -0.46, 0.02))], [0.009, 0.007, 0.0055], "strang")

    def faden_maler(t):
        # blasses Stein-Grau: hebt sich von der dunklen Decke und der Wand ab, ohne gelblich zu wirken
        s = np.full(t.n, 13.0)
        s += 1.0 * (t.rauschen(9.0, 7) > 0.15) - 1.6 * (t.rauschen(11.0, 17) > 0.45)
        t.setzen(None, "Stein", s)

    def haut_maler(t):
        # gleichmaessig aus dem Ort, damit die Teilflaechen ohne Kanten ineinanderlaufen
        s = np.full(t.n, 11.4)
        s += 1.0 * (t.rauschen(11.0, 8) > 0.2) - 1.4 * (t.rauschen(9.0, 18) > 0.3)
        t.setzen(None, "Stein", s)
        radius = np.sqrt((t.x - nabe.x) ** 2 + (t.y - nabe.y) ** 2 + (t.z - nabe.z) ** 2)
        t.setzen(np.mod(radius + 0.025 * t.rauschen(8.0, 4), 0.095) < 1.8 * PX, "Stein", 13.8)
        t.setzen(t.rauschen(12.0, 27) > 0.64, "Stein", 4.0)

    return n, {"faden": faden_maler, "haut": haut_maler}, {}


# ================================================================================================================ Laterne
def laterne():
    n = Netz()
    n.gruppe("chain")
    n.drehkoerper([(0.0, -0.055), (0.085, -0.050), (0.115, -0.006), (0.0, 0.0)], 6, lage(), "platte",
                  "platte", start=22.5, r_ref=0.115)
    F.eisenring(n, Matrix.Translation((0, -0.082, 0)), 0.038, 0.020, "eisen", "oese", seg=4)
    ende = F.kette_hang(n, 0.0, -0.095, 0.0, 4, 0.162, 0.082, 0.023, "eisen", "kette", zuerst=1)
    n.gruppe("lantern", (0.0, ende, 0.0))
    y = ende + 0.012
    F.eisenring(n, Matrix.Translation((0, y - 0.035, 0)), 0.042, 0.022, "eisen", "bogenoese", seg=4)
    top = y - 0.072
    q = math.radians(45)
    # Spitzdach mit Knauf
    n.drehkoerper([(0.0, top - 0.155), (0.225, top - 0.155), (0.215, top - 0.128), (0.060, top - 0.030), (0.030, top - 0.020),
                   (0.030, top + 0.012), (0.0, top + 0.012)], 4, lage(), "dach", "dach", start=45, r_ref=0.2)
    oben, unten = top - 0.150, top - 0.500
    h = 0.130                                       # halbe Kantenlaenge des Gehaeuses
    for sx in (-1, 1):
        for sz in (-1, 1):
            n.quader((0.030, oben - unten, 0.030), lage(sx * h, (oben + unten) / 2, sz * h), "eisen",
                     F.neu("pfosten"), maser="y")
    for gier in (0, 90, 180, 270):
        m = lage(gier=gier)
        # je Seite ein Spitzbogen unter dem Dach und ein Mittelsprosse-Knauf
        n.rohr([(-h, oben - 0.115, h), (-h * 0.55, oben - 0.050, h), (0, oben - 0.012, h), (h * 0.55, oben - 0.050, h),
                (h, oben - 0.115, h)], 0.011, 3, "eisen", F.neu("bogen"), m=m)
        n.quader((2 * h, 0.026, 0.024), m @ lage(0, unten + 0.085, h), "eisen", F.neu("sprosse"), maser="x")
    n.drehkoerper([(0.0, unten - 0.040), (0.185, unten - 0.010), (0.200, unten + 0.020), (0.0, unten + 0.020)], 4, lage(),
                  "boden", "boden", start=45, r_ref=0.2)
    n.drehkoerper([(0.0, unten - 0.130), (0.038, unten - 0.070), (0.012, unten - 0.050), (0.040, unten - 0.030),
                   (0.0, unten - 0.030)], 4, lage(), "boden", "zapfen", start=0, r_ref=0.05)
    n.gruppe("candle", (0.0, ende, 0.0))
    y0 = unten + 0.018
    n.drehkoerper([(0.0, y0), (0.072, y0 + 0.004), (0.050, y0 + 0.018), (0.0, y0 + 0.018)], 6, lage(), "wachs", "lache",
                  r_ref=0.07)
    sp = kerze(n, 0.0, y0 + 0.015, 0.0, 0.13, 1.50, daten=2)

    def dach(t):
        eisen(2.3, rost=0.36, licht=0)(t)
        winkel = np.arctan2(np.abs(t.z), np.abs(t.x))
        grat = np.abs(winkel - math.pi / 4) < 0.085
        t.setzen(grat & (t.y > oben + 0.004), "Eisen", 4.8)
        t.setzen((t.y < oben + 0.014) & (t.y > oben - 0.006) & (np.abs(t.ny) < 0.8), "Eisen", 5.0)

    return n, {"platte": eisen(2.4, 0.42, licht=4.4), "eisen": eisen(2.2, 0.42, licht=4.4), "dach": dach,
               "boden": eisen(2.6, 0.40, licht=4.8), "wachs": wachs(3.6), "docht": docht}, {"flame_0": (sp.x, sp.y, sp.z)}


# ================================================================================================================ Bauen
STUECKE = {"fassstapel": fassstapel, "statue_kopflos": statue_kopflos, "kerzengruppe": kerzengruppe,
           "kerzenstaender_gross": kerzenstaender_gross, "tonkrug": tonkrug, "schutthaufen": schutthaufen,
           "spinnweben": spinnweben, "laterne": laterne, "fassstapel_zerbrochen": fass_zerbrochen,
           "tonkrug_zerbrochen": tonkrug_zerbrochen}
OHNE_BODEN = ("laterne", "spinnweben")
ANKER_KNOTEN = {"kerzengruppe": "candles", "kerzenstaender_gross": "candles", "laterne": "candle"}


def bauen(name, ordner, schattiert=True):
    netz, maler, anker = STUECKE[name]()
    if name.endswith("_zerbrochen"):
        ueber = BB.ausserhalb(netz)
        if ueber > 0.0005:
            print("WARNUNG %s ragt %.3f m aus der Zone" % (name, ueber))
    os.makedirs(ordner, exist_ok=True)
    z = PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, boden=name not in OHNE_BODEN,
                 max_farben=32, exportieren=False)
    leer_ = []
    for nm, p in anker.items():                                     # Ansatzpunkte als leere Knoten
        e = bpy.data.objects.new("anchor_" + nm, None)
        bpy.context.scene.collection.objects.link(e)
        knoten = ANKER_KNOTEN[name]
        e.parent = next(o for o in z["objekte"] if o.name.split(".")[0] == knoten)
        e.location = psx.G(Vector(p) - netz.drehpunkte.get(knoten, Vector((0, 0, 0))))
        leer_.append(e)
    psx.export_glb(z["objekte"] + leer_, os.path.join(ordner, name + ".glb"))
    if anker:
        z["anker"] = {"anchor_" + k: [round(float(c), 3) for c in v] for k, v in anker.items()}
    z["leer"] = leer_
    return z


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        for o in z["leer"] + z["objekte"]:
            bpy.data.objects.remove(o)
        del z["leer"]
        liste.append(z)
    pfad = os.path.join(ordner, "kennzahlen.json")
    if "--nur" in argv and os.path.exists(pfad):
        alt = {e["name"]: e for e in json.load(open(pfad, encoding="utf-8"))}
        for z in liste:
            alt[z["name"]] = {k: v for k, v in z.items() if k != "objekte"}
        liste = [alt[n] for n in STUECKE if n in alt]
    PB.kennzahlen_schreiben(liste, pfad)


if __name__ == "__main__":
    main()
