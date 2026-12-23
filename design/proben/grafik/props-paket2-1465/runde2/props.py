"""Props Paket 2, Runde 2 (#1465): Steinstuecke kontrastreicher, Trauernde und Kohlebecken auf 9 m lesbar,
Knochenhaufen aus Knochen statt bemaltem Huegel, weniger Dreiecke.

Aufruf: blender --background --python props.py [-- --ordner ZIEL --flach --nur altar,statue]
Baut auf ../props.py (Runde 1) auf; hier stehen nur die geaenderten Stuecke. Die Schaedelgruppe ist unveraendert
(Modell in ../modell/). Schreibt nach modell/ neben dieser Datei.
"""
import importlib.util
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("props1465r1", os.path.join(HIER, "..", "props.py"))
R1 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(R1)
PB, F, M, Netz, lage, PALETTE, PX = R1.PB, R1.F, R1.M, R1.Netz, R1.lage, R1.PALETTE, R1.PX


# ====================================================================================================== Stein: Zonen
def zonen(maler, deck=None, kante=None, fuge=None, unten=2):
    """Grundmaler, danach klare Wertzonen: Deckflaechen hell, Lichtzeile an der Oberkante, Schattenfuge unten."""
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


# ============================================================================================================ Sarkophag
def arkade(t, basis, sohle=0.25, kaempfer=0.48, breite=0.29):
    lang = np.abs(t.nz) > 0.7
    for cx in (-0.675, -0.225, 0.225, 0.675):
        innen = lang & M.spitzbogen(t.x, t.y, cx, sohle, breite, kaempfer)
        aussen = lang & M.spitzbogen(t.x, t.y, cx, sohle, breite, kaempfer, plus=2.6 * PX)
        t.setzen(aussen & ~innen, "Stein", 12.8)
        t.setzen(innen, "Stein", 1.6)
        t.setzen(innen & (t.y < sohle + 2 * PX), "Stein", 10.0)
        kreuz = innen & (((np.abs(t.x - cx) < 1.1 * PX) & (t.y > 0.30) & (t.y < 0.56)) |
                         ((np.abs(t.y - 0.49) < 1.1 * PX) & (np.abs(t.x - cx) < 4 * PX)))
        t.setzen(kreuz, "Stein", 9.0)


def kopfseite(t, basis):
    kurz = np.abs(t.nx) > 0.7
    innen = kurz & M.spitzbogen(t.z, t.y, 0.0, 0.25, 0.44, 0.42)
    aussen = kurz & M.spitzbogen(t.z, t.y, 0.0, 0.25, 0.44, 0.42, plus=2.6 * PX)
    t.setzen(aussen & ~innen, "Stein", 12.8)
    t.setzen(innen, "Stein", 1.6)
    kreuz = innen & (((np.abs(t.z) < 2 * PX) & (t.y > 0.32) & (t.y < 0.66)) |
                     ((np.abs(t.y - 0.54) < 2 * PX) & (np.abs(t.z) < 6 * PX)))
    t.setzen(kreuz, "Stein", 10.0)


def kasten_maler(basis=None):
    def maler(t):
        M.stein(6.8, bruch=0.66)(t)
        arkade(t, 0)
        kopfseite(t, 0)
        senk = np.abs(t.ny) < 0.6
        t.setzen(senk & (t.y < 0.238), "Stein", 1.0)                    # Sockelfuge
        t.setzen(senk & (t.y > 0.705), "Stein", 2.4)                    # Schatten unter dem Gesims
    return maler


def deckel_kreuz(t, y0, qx=0.34):
    M.stein(11.4, bruch=0.66)(t)
    schraeg = (t.z > 0.05) & (t.z < 0.45) & (t.y > y0 + 0.10)
    lang = schraeg & (np.abs(t.z - 0.24) < 0.045) & (np.abs(t.x) < 0.66)
    quer = schraeg & (np.abs(t.x - qx) < 0.048) & (np.abs(t.z - 0.24) < 0.17)
    kreuz = lang | quer
    schatten = schraeg & (((np.abs(t.z - 0.30) < 1.5 * PX) & (np.abs(t.x) < 0.66)) |
                          ((np.abs(t.x - qx - 0.062) < 1.5 * PX) & (np.abs(t.z - 0.24) < 0.17))) & ~kreuz
    t.setzen(schatten, "Stein", 3.5)
    t.setzen(kreuz, "Stein", 14.0)
    rand = (np.abs(t.z) > 0.465) & (np.abs(t.nz) > 0.7)                # Traufe: Lichtzeile, darunter Schattenfuge
    t.setzen(rand & (t.y > y0 + 0.055), "Stein", 13.8)
    t.setzen(rand & (t.y < y0 + 2 * PX), "Stein", 2.5)


def sarkophag_maler():
    return {"sockel": zonen(M.stein(6.2), deck=11.4, kante=12.2),
            "stufe": zonen(M.stein(8.4), deck=12.4, kante=13.6, fuge=1.5),
            "kasten": kasten_maler(),
            "lisene": zonen(M.stein(11.2, streifen=True), fuge=1.5, unten=4),
            "gesims": zonen(M.stein(11.8), deck=13.4, kante=14.0, fuge=2.0),
            "deckel": lambda t: deckel_kreuz(t, 0.795),
            "first": zonen(M.stein(12.4), deck=14.0, kante=14.0),
            "kreuz": zonen(M.stein(12.6), deck=14.0, kante=14.0)}


R1.kasten_maler, R1.deckel_kreuz, R1.sarkophag_maler = kasten_maler, deckel_kreuz, sarkophag_maler


def sarkophag_zu():
    n, maler = R1.sarkophag_zu()
    # Lisenen durch den Kasten gezogen statt je Seite ein Block: 60 Dreiecke weniger, Ansicht gleich
    n.flaechen = [f for f in n.flaechen if f["tag"] != "lisene"]
    n.gruppe("base")
    for x, b, t in ((-0.93, 0.13, 0.05), (-0.45, 0.07, 0.03), (0.0, 0.07, 0.03), (0.45, 0.07, 0.03),
                    (0.93, 0.13, 0.05)):
        F.block(n, x - b / 2, x + b / 2, 0.19, 0.735, -(0.40 + t), 0.40 + t, "lisene", "lisene", verdeckt={"-y", "+y"})
    return n, maler


def sarkophag_offen():
    n, maler = R1.sarkophag_offen()
    n.flaechen = [f for f in n.flaechen if f["node"] != "remains"]
    n.gruppe("remains")
    F.kleinschaedel(n, lage(-0.60, 0.53, 0.04, gier=34, nick=-22), daten=3, massstab=1.35)
    for i, (x0, z0, x1, z1, y) in enumerate(((-0.45, -0.14, 0.12, -0.06, 0.555), (-0.40, 0.14, 0.14, 0.05, 0.555),
                                             (0.04, -0.12, 0.62, 0.10, 0.57), (0.10, 0.13, 0.70, -0.05, 0.575),
                                             (-0.36, -0.03, 0.05, 0.01, 0.565))):
        F.knochen(n, (x0, y, z0), (x1, y, z1), 0.022, "kn_innen", "kn", seg=3, daten=i)
    maler.update({"grund": M.stein(2.0, kante=False), "bruch": M.stein(13.0, kante=False, bruch=0.3),
                  "kasten": kasten_offen, "kleinkopf": M.kleinschaedel(3.4), "kn_innen": M.knochen(3.4)})
    del maler["knochen"], maler["hoehle"]
    return n, maler


def kasten_offen(t):
    kasten_maler()(t)
    innen = ((np.abs(t.nz) > 0.7) & (np.abs(t.z) < 0.285) & (np.abs(t.x) < 0.86)) | \
            ((np.abs(t.nx) > 0.7) & (np.abs(t.x) < 0.855))
    t.setzen(innen, "Stein", 0.6 + 3.2 * PB.TB.verlauf(t.y, 0.45, 0.74))


# ================================================================================================================ Altar
def altar():
    n, maler = R1.altar()
    # Leuchter mit 5 statt 6 Kanten und knapperem Profil
    n.flaechen = [f for f in n.flaechen if f["node"] != "candles"]
    n.gruppe("candles", (0.0, 1.13, 0.0))
    for sx, hoehe in ((-1, 0.24), (1, 0.17)):
        m = lage(sx * 0.62, 1.128, 0.02)
        n.drehkoerper([(0.0, 0.0), (0.085, 0.006), (0.024, 0.05), (0.022, 0.19), (0.062, 0.222), (0.0, 0.232)], 5, m,
                      "eisen", F.neu("leuchter"), r_ref=0.085)
        n.drehkoerper([(0.0, 0.225), (0.036, 0.228), (0.030, 0.230 + hoehe), (0.0, 0.236 + hoehe)], 5, m, "wachs",
                      F.neu("kerze"), r_ref=0.036)
        n.rohr([(0, 0.228 + hoehe, 0), (0.004, 0.262 + hoehe, 0)], 0.007, 3, "docht", F.neu("docht"), m=m)

    def mensa(t):
        M.stein(6.8, bruch=0.66)(t)
        vorn = t.nz > 0.7
        for cx, w in ((-0.44, 0.34), (0.0, 0.42), (0.44, 0.34)):
            ys = 0.62 if w < 0.4 else 0.60
            innen = vorn & M.spitzbogen(t.x, t.y, cx, 0.36, w, ys)
            aussen = vorn & M.spitzbogen(t.x, t.y, cx, 0.36, w, ys, plus=2.6 * PX)
            t.setzen(aussen & ~innen, "Stein", 12.8)
            t.setzen(innen, "Stein", 1.6)
            t.setzen(innen & (t.y < 0.36 + 2 * PX), "Stein", 10.0)
            hoch = 0.86 if w > 0.4 else 0.80
            kreuz = innen & (((np.abs(t.x - cx) < 1.6 * PX) & (t.y > 0.44) & (t.y < hoch)) |
                             ((np.abs(t.y - (hoch - 0.12)) < 1.6 * PX) & (np.abs(t.x - cx) < 7 * PX)))
            t.setzen(kreuz, "Stein", 11.6)
        senk = np.abs(t.ny) < 0.6
        t.setzen(senk & (t.y > 0.995), "Stein", 2.0)
        t.setzen(senk & (t.y < 0.30), "Stein", 1.2)

    def retabel(t):
        M.stein(7.0, lage_h=0.21, lage_b=0.36, kante=False, bruch=0.7)(t)
        vorn = t.nz > 0.7
        for cx, w, ys in ((-0.55, 0.30, 1.46), (0.0, 0.40, 1.60), (0.55, 0.30, 1.46)):
            innen = vorn & M.spitzbogen(t.x, t.y, cx, 1.17, w, ys)
            aussen = vorn & M.spitzbogen(t.x, t.y, cx, 1.17, w, ys, plus=2.8 * PX)
            t.setzen(aussen & ~innen, "Stein", 13.2)
            t.setzen(innen, "Stein", 1.4)
        for cx, cy in ((0.0, 2.07), (-0.55, 1.855), (0.55, 1.855)):
            r = 0.055 if cx == 0.0 else 0.042
            d = np.hypot(t.x - cx, t.y - cy)
            t.setzen(vorn & (d < r + 2.2 * PX), "Stein", 13.0)
            t.setzen(vorn & (d < r), "Stein", 1.4)

    maler.update({"sockel": zonen(M.stein(6.2, lage_b=0.56, lage_h=0.13), deck=11.4, kante=12.4),
                  "stufe": zonen(M.stein(8.2), deck=12.4, kante=13.4, fuge=1.5),
                  "mensa": mensa,
                  "saeule": M.stein(11.8, streifen=True),
                  "gesims": zonen(M.stein(11.8), deck=13.4, kante=14.0, fuge=2.0),
                  "retabel": retabel,
                  "lisene": M.stein(11.8, streifen=True),
                  "kreuz": M.stein(13.6, kante=False)})
    return n, maler


# ========================================================================================================== Sargstapel
def sargstapel():
    n, maler = R1.sargstapel()
    # Griffe im Spalt zwischen den beiden unteren Saergen sieht niemand
    def verdeckt(f):
        return f["tag"] == "griff" and f["node"] in ("coffin_1", "coffin_2") and \
            all(abs(p.z) < 0.11 for p in f["pts"])
    weg = {f["k"] for f in n.flaechen if verdeckt(f)}
    n.flaechen = [f for f in n.flaechen if f["k"] not in weg]
    return n, maler


# ========================================================================================================== Kohlebecken
def kohlebecken():
    n = Netz()
    n.gruppe("stand")
    for k in range(3):
        m = lage(gier=120 * k)
        n.rohr([(0, 0.035, 0.40), (0, 0.45, 0.17), (0, 0.82, 0.18)], [0.050, 0.040, 0.046], 4, "eisen", F.neu("bein"),
               m=m)
        F.block(n, -0.07, 0.07, 0.0, 0.055, 0.33, 0.47, "eisen", "fuss", m=m, verdeckt={"-y"}, ersatz=("Rusteisen", 1))
    n.ring([(0.150, 0.43), (0.210, 0.465), (0.150, 0.50)], 6, lage(), "eisen", "ring", start=90.0)
    n.gruppe("bowl", (0.0, 0.76, 0.0))
    schale = [(0.0, 0.74), (0.22, 0.775), (0.43, 0.955), (0.46, 0.975), (0.46, 1.065), (0.385, 1.065), (0.33, 0.965),
              (0.0, 0.93)]
    n.drehkoerper(schale, 10, lage(), "schale", "schale", start=-90.0, r_ref=0.46, innen_ab=5, innen_feld="innen")
    for i in range(6):                                                    # Zacken: nur sechs, seitlich und hinten
        a = math.radians(60 * i)
        x, z = 0.425 * math.cos(a), 0.425 * math.sin(a)
        n.drehkoerper([(0.0, 1.045), (0.050, 1.065), (0.0, 1.19)], 3, lage(x, 0, z, gier=-60 * i), "eisen",
                      F.neu("zacke"), r_ref=0.05)
    n.gruppe("coals", (0.0, 0.93, 0.0))
    rnd = random.Random(11)
    ringe = []
    for r, y in ((0.375, 1.035), (0.23, 1.095)):
        ringe.append([(r * f * math.cos(2 * math.pi * i / 8), y + rnd.uniform(-0.012, 0.012),
                       r * f * math.sin(2 * math.pi * i / 8))
                      for i, f in enumerate([rnd.uniform(0.92, 1.04) for _ in range(8)])])
    F.loft(n, ringe, "glut", "glut", spitze=(0.02, 1.13, -0.01), unten_flach=("Tiefe", 0))
    # (x, y, z, Radius): Brocken liegen lose auf der Glut; die Luecken dazwischen leuchten
    orte = ((-0.02, 1.215, -0.04, 0.110), (-0.19, 1.160, 0.06, 0.100), (0.17, 1.175, 0.09, 0.092),
            (0.03, 1.125, 0.24, 0.082), (-0.18, 1.125, -0.18, 0.088), (0.17, 1.135, -0.16, 0.088),
            (-0.11, 1.150, 0.17, 0.072), (0.30, 1.095, -0.03, 0.074), (0.12, 1.170, 0.19, 0.060),
            (0.07, 1.290, 0.04, 0.062))
    for i, (x, y, z, r) in enumerate(orte):
        m = lage(x, y, z, gier=rnd.uniform(0, 90), nick=rnd.uniform(-28, 28), roll=rnd.uniform(-28, 28))
        n.drehkoerper([(0.0, -r * 0.6), (r, 0.0), (0.0, r * 0.85)], 4, m, "brocken", F.neu("kohle"), r_ref=r, daten=i)

    def schale_maler(t):
        M.eisen(1.4, rost=0.42)(t)
        aussen = (np.hypot(t.x, t.z) > 0.2) & (t.y < 0.975)
        rippe = np.mod(np.arctan2(t.z, t.x) - math.radians(-90), math.radians(36))
        t.setzen(aussen & ((rippe < math.radians(3.5)) | (rippe > math.radians(32.5))), "Rusteisen", 3.6)
        # Glutschlitze in der Schale: von jeder Seite sichtbar, gemalt, kein Licht
        mitte = np.abs(rippe - math.radians(18))
        schlitz = aussen & (mitte < math.radians(5.5)) & (t.y > 0.825) & (t.y < 0.940)
        t.setzen(schlitz, "Messing", 3.0)
        t.setzen(schlitz & (mitte < math.radians(2.8)) & (t.y > 0.840) & (t.y < 0.915), "Messing", 5.6)
        rand = (np.hypot(t.x, t.z) > 0.38) & (t.y >= 0.972)
        t.setzen(rand, "Rusteisen", 2.6)
        t.setzen(rand & (t.y > 1.040), "Rusteisen", 5.6)                 # Lichtkante zeichnet den Umriss
        t.setzen(rand & (t.y < 0.992), "Rusteisen", 4.4)
        niete = rand & (np.abs(t.y - 1.016) < 1.1 * PX) & (np.abs(rippe - math.radians(18)) < math.radians(3))
        t.setzen(niete, "Rusteisen", 6.0)

    def glut(t):
        mitte = np.hypot(t.x, t.z)
        a = t.rauschen(13.0, 9)
        s = np.where(mitte < 0.14, 5.4, np.where(mitte < 0.30, 4.2, 3.2))
        t.setzen(None, "Messing", s)
        asche = t.rauschen(9.0, 6) > 0.12                                # tote Kruste in Inseln ...
        t.setzen(asche & (mitte > 0.10), "Rusteisen", 0.8 + 0.8 * (a > 0.2))
        t.setzen(np.abs(a) < 0.11, "Messing", 6.1)                       # ... dazwischen die hellen Adern

    def brocken(t):
        # oben schwarze Kruste, an den Flanken und unten durchgegluet; harter Sprung statt Mitteltoene
        t.setzen(None, "Rusteisen", np.clip(0.8 + 1.4 * t.ny + 0.6 * t.nx + 0.4 * t.nz, 0.3, 2.6))
        t.setzen(t.ny < 0.25, "Messing", 4.6)
        t.setzen(t.ny < -0.2, "Messing", 6.0)
        t.setzen((t.ny < 0.25) & (t.ny >= -0.2) & (t.rauschen(11.0, 7) > 0.28), "Rusteisen", 0.8)
        t.setzen(np.abs(t.rauschen(12.0, 19)) < 0.06, "Messing", 6.0)    # Risse

    maler = {"eisen": M.eisen(2.2, rost=0.3, glanz=True), "schale": schale_maler,
             "innen": lambda t: t.setzen(None, "Messing", 1.2), "glut": glut, "brocken": brocken}
    return n, maler


# =============================================================================================================== Statue
# (y, rx, zv, zh, cz, Faltenstaerke)
RINGE = ((0.515, 0.315, 0.29, 0.34, -0.02, 1.0), (0.62, 0.25, 0.22, 0.28, -0.015, 1.0),
         (0.98, 0.195, 0.165, 0.19, 0.0, 0.85), (1.27, 0.165, 0.135, 0.14, 0.01, 0.55),
         (1.47, 0.240, 0.15, 0.165, 0.025, 0.25), (1.62, 0.250, 0.14, 0.16, 0.045, 0.08),
         (1.70, 0.12, 0.11, 0.11, 0.080, 0.0))
FALTEN = [1.0, 0.82, 1.12, 0.84, 1.08, 0.86, 1.04, 0.86, 1.10, 0.82, 1.12, 0.84]


def statue():
    n = Netz()
    n.gruppe("plinth")
    F.block(n, -0.39, 0.39, 0.0, 0.11, -0.39, 0.39, "sockel", "s1", verdeckt={"-y"})
    F.block(n, -0.31, 0.31, 0.11, 0.43, -0.31, 0.31, "schaft", "s2", verdeckt={"-y", "+y"})
    F.block(n, -0.37, 0.37, 0.43, 0.52, -0.37, 0.37, "gesims", "s3")
    n.gruppe("figure", (0.0, 0.52, 0.0))
    ringe = [F.oval(y, rx, zv, zh, 12, cz=cz, faktoren=[1 + (f - 1) * amp for f in FALTEN])
             for y, rx, zv, zh, cz, amp in RINGE]
    F.loft(n, ringe, "gewand", "gewand", unten_flach=("Stein", 4), oben_flach=("Stein", 6))
    # Kapuze: tief gebeugt und zur Seite geneigt, die Oeffnung zeigt nach unten
    kopf = lage(0.014, 1.668, 0.105, gier=9, nick=29, roll=-21)
    kr = []
    for y, rx, zv, zh, cz, vorn in ((-0.045, 0.158, 0.125, 0.13, 0.0, 1.0), (0.065, 0.150, 0.170, 0.15, 0.0, 0.16),
                                    (0.175, 0.148, 0.190, 0.16, -0.005, 0.28), (0.265, 0.104, 0.150, 0.12, -0.02, 0.92)):
        r = F.oval(y, rx, zv, zh, 10, cz=cz)
        x, yy, z = r[0]
        r[0] = (x, yy, cz + zv * vorn)
        kr.append(r)
    ab = len(n.flaechen)
    F.loft(n, kr, "kapuze", "kapuze", m=kopf, spitze=(0.0, 0.325, -0.085))
    F.lokal(n, ab, kopf)
    ab = len(n.flaechen)
    gesicht = [[(-0.030, 0.015, 0.020), (0.030, 0.015, 0.020), (0.022, 0.012, 0.088), (-0.022, 0.012, 0.088)],
               [(-0.064, 0.085, 0.010), (0.064, 0.085, 0.010), (0.038, 0.085, 0.108), (-0.038, 0.085, 0.108)],
               [(-0.064, 0.175, 0.010), (0.064, 0.175, 0.010), (0.046, 0.180, 0.092), (-0.046, 0.180, 0.092)]]
    F.loft(n, gesicht, "gesicht", "gesicht", m=kopf)
    F.lokal(n, ab, kopf)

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

    # rechter Arm (bei -x): Hand vor dem Gesicht; Ellbogen weit genug aussen, dass die Luecke im Umriss bleibt
    aermel([(-0.190, 1.580, 0.035), (-0.250, 1.33, 0.190), (-0.062, 1.545, 0.290)], [0.088, 0.088, 0.054], "arm_r")
    hand((-0.070, 1.532, 0.294), (0.022, 1.738, 0.302), 0.050, "hand_r")
    behang(-0.310, -0.170, 0.09, 0.24, 1.345, 1.00, "behang_r")
    # linker Arm quer vor dem Leib, stuetzt den Ellbogen
    aermel([(0.19, 1.570, 0.035), (0.265, 1.34, 0.135), (-0.090, 1.245, 0.255)], [0.086, 0.084, 0.064], "arm_l")
    hand((-0.080, 1.248, 0.258), (-0.228, 1.262, 0.238), 0.040, "hand_l")
    behang(0.05, 0.22, 0.13, 0.25, 1.28, 0.91, "behang_l")

    s = Matrix.Diagonal((1.20, 1.17, 1.20, 1.0))
    fuss = Vector((0.0, 0.52, 0.0))
    for f in n.flaechen:
        if f["node"] == "figure":
            f.setdefault("mal", list(f["pts"]))
            f["pts"] = [fuss + s @ (p - fuss) for p in f["pts"]]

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

    def kapuze(t):
        M.stein(11.6, kante=False, bruch=0.75, streifen=True)(t)
        t.setzen(t.ny > 0.55, "Stein", 13.0)
        hoehlung = (t.z > 0.0) & (np.abs(t.x) < 0.110) & (t.y > -0.005) & (t.y < 0.222) & (t.z < 0.15)
        t.setzen(hoehlung, "Stein", 1.2)
        t.setzen(hoehlung & (np.abs(t.x) > 0.074), "Stein", 12.6)

    def gesicht_maler(t):
        t.setzen(None, "Stein", 2.8)                                  # tief im Schatten der Kapuze
        vorn = t.z > 0.06
        t.setzen(vorn & (t.y < 0.072), "Stein", 8.4)                  # nur Kinn und Mund fangen Licht
        t.setzen(vorn & (np.abs(t.y - 0.050) < 0.8 * PX) & (np.abs(t.x) < 0.016), "Stein", 3.6)
        t.setzen(vorn & (np.abs(t.x) < 0.8 * PX) & (t.y >= 0.072) & (t.y < 0.115), "Stein", 5.4)
        t.setzen(vorn & (t.y > 0.135), "Stein", 1.4)

    def aermel_maler(t):
        M.stein(10.6, kante=False, bruch=0.8, streifen=True)(t)
        t.setzen(t.ny > 0.45, "Stein", 13.2)
        t.setzen((t.ny > 0.45) & (t.y < 1.40) & (t.z > 0.11), "Stein", 10.0)      # Unterarm quer: sonst liest er als Brett
        t.setzen(t.ny < -0.45, "Stein", 3.0)

    def zipfel(t):
        M.stein(9.0, kante=False, bruch=0.8, streifen=True)(t)
        t.setzen((t.v - t.v0 < 2 * PX) & (np.abs(t.ny) < 0.6), "Stein", 12.6)

    def hand_maler(t):
        M.stein(14.0, kante=False, bruch=0.95)(t)
        lang = np.mod(t.u + 0.004, 0.032) < PX * 0.9
        t.setzen(lang & (t.v > (t.v0 + 2 * t.v1) / 3), "Stein", 10.0)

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
             "gesims": zonen(M.stein(11.8), deck=13.4, kante=14.0, fuge=2.0), "gewand": gewand, "kapuze": kapuze,
             "gesicht": gesicht_maler, "aermel": aermel_maler, "zipfel": zipfel, "hand": hand_maler}
    return n, maler


# ======================================================================================================== Knochenhaufen
def haufen_hoehe(x, z):
    r = math.hypot(x / 1.15, z / 0.9)
    return float(np.interp(r, (0.0, 0.20, 0.36, 0.50), (0.31, 0.24, 0.12, 0.0)))


def knochenhaufen():
    n = Netz()
    n.gruppe("mound")                                                    # nur ein dunkler Kern hinter den Knochen
    rnd = random.Random(5)
    ringe = []
    for r, y in ((0.36, 0.0), (0.22, 0.12)):
        ringe.append([(1.15 * r * f * math.cos(2 * math.pi * i / 9), y, 0.9 * r * f * math.sin(2 * math.pi * i / 9))
                      for i, f in enumerate([rnd.uniform(0.82, 1.12) for _ in range(9)])])
    F.loft(n, ringe, "schutt", "schutt", spitze=(0.02, 0.21, 0.0), unten_flach=("Tiefe", 0))
    n.gruppe("bones")
    # (Mitte x, z, Richtung Grad, Laenge, Anheben Ende 0 / Ende 1, Radius, ganz = 4 Ringe)
    lagen = ((-0.33, 0.25, 24, 0.46, 0.00, 0.00, 0.025, 1), (0.31, 0.27, -34, 0.44, 0.00, 0.02, 0.026, 1),
             (0.03, 0.40, 4, 0.40, 0.00, 0.00, 0.022, 1), (-0.13, 0.15, 52, 0.46, 0.03, 0.08, 0.025, 1),
             (0.15, 0.17, -56, 0.44, 0.03, 0.07, 0.024, 1), (0.44, -0.08, 74, 0.42, 0.00, 0.00, 0.022, 0),
             (-0.45, -0.08, -60, 0.40, 0.00, 0.00, 0.022, 0), (0.02, -0.34, 8, 0.48, 0.00, 0.00, 0.024, 0),
             (-0.20, -0.10, 14, 0.44, 0.04, 0.05, 0.022, 0), (0.22, -0.12, -12, 0.42, 0.04, 0.06, 0.022, 0),
             (0.54, 0.15, 22, 0.32, 0.00, 0.00, 0.020, 0), (-0.57, 0.14, 108, 0.28, 0.00, 0.00, 0.020, 0),
             (-0.40, 0.04, 6, 0.40, 0.00, 0.14, 0.020, 0), (0.42, 0.06, 172, 0.40, 0.00, 0.16, 0.020, 0),
             (0.00, 0.02, -28, 0.40, 0.06, 0.12, 0.022, 0), (-0.15, -0.22, 116, 0.36, 0.00, 0.13, 0.019, 0),
             (0.66, -0.20, 140, 0.22, 0.00, 0.00, 0.017, 0), (-0.68, 0.34, 28, 0.24, 0.00, 0.00, 0.018, 0),
             (0.12, 0.54, -10, 0.24, 0.00, 0.00, 0.017, 0), (-0.28, 0.45, -38, 0.24, 0.00, 0.00, 0.017, 0),
             # quer ueber dem Kern, damit dort keine dunkle Flaeche stehen bleibt
             (-0.22, 0.12, -22, 0.34, -0.03, 0.00, 0.020, 0), (0.24, 0.08, 38, 0.34, -0.02, -0.02, 0.020, 0),
             (0.02, -0.17, 96, 0.36, -0.04, -0.02, 0.020, 0), (-0.29, -0.19, -36, 0.34, 0.00, 0.00, 0.019, 0),
             (0.31, -0.22, 62, 0.32, 0.00, 0.00, 0.019, 0), (0.09, 0.24, 72, 0.30, -0.03, 0.00, 0.019, 0),
             (-0.08, -0.04, 152, 0.36, -0.05, -0.03, 0.019, 0), (0.31, 0.00, -74, 0.30, 0.00, 0.00, 0.018, 0),
             (0.14, -0.03, 24, 0.38, -0.02, -0.04, 0.020, 0),
             (0.12, 0.13, -28, 0.34, 0.00, -0.02, 0.020, 0), (0.20, -0.08, 118, 0.30, 0.00, -0.01, 0.019, 0))
    for i, (x, z, grad, lang, h0, h1, r, ganz) in enumerate(lagen):
        dx, dz = math.cos(math.radians(grad)) * lang / 2, math.sin(math.radians(grad)) * lang / 2
        a, b = [(x + s * dx, haufen_hoehe(x + s * dx, z + s * dz) + r * 1.7 + h, z + s * dz)
                for s, h in ((-1, h0), (1, h1))]
        if ganz:
            F.knochen(n, a, b, r, "bein", "kn", seg=3, knopf=2.0, daten=i)
        else:                                                            # Hantelform: 14 statt 20 Dreiecke
            a, b = Vector(a), Vector(b)
            n.rohr([a, a.lerp(b, 0.5), b], [r * 1.9, r * 0.85, r * 1.8], 3, "bein", F.neu("kn"), daten=i)
    for i, (x, gier, h) in enumerate(((-0.34, 10, 0.34), (-0.23, 4, 0.39), (-0.12, -4, 0.32))):      # Rippenbogen
        m = lage(x - 0.06, 0.0, -0.08, gier=gier)
        n.rohr([(0, 0.07, -0.19), (0, h, -0.09), (0, h + 0.02, 0.05), (0, h - 0.11, 0.13)],
               [0.020, 0.018, 0.016, 0.009], 3, "bein", F.neu("rippe"), m=m, daten=30 + i)
    n.gruppe("skulls")
    for i, (x, y, z, gier, nick, roll, s) in enumerate((
            (0.05, 0.285, 0.03, 10, -8, 5, 1.20), (-0.23, 0.075, 0.34, -18, -10, 13, 1.15),
            (0.22, 0.060, 0.37, 16, -18, -24, 1.10), (-0.49, 0.030, 0.02, -58, -6, -14, 1.05),
            (0.45, 0.050, 0.05, 48, -8, 30, 1.08), (-0.02, 0.120, -0.34, 172, -14, -8, 1.05))):
        F.kleinschaedel(n, lage(x, y, z, gier=gier, nick=nick, roll=roll), daten=i, massstab=s)

    def schutt(t):                                                       # tiefer liegende Gebeine im Halbdunkel
        t.setzen(None, "Altholz", 2.4 + 1.2 * (t.rauschen(14.0, 4) > 0.2))
        a = t.rauschen(9.0, 14, streck=(1.0, 3.5, 3.5))
        b_ = t.rauschen(9.0, 23, streck=(3.5, 3.5, 1.0))
        t.setzen((a > 0.22) | (b_ > 0.22), "Wachsleinen", 1.4)
        t.setzen((a > 0.42) | (b_ > 0.42), "Wachsleinen", 2.8)

    def bein(t):
        M.knochenstoff(t, 3.1)
        knochen_ = t.reihe == "Wachsleinen"
        t.stufe[knochen_] += ((M.zufall(t.daten + 0.5) - 0.5) * 2.0)[knochen_]

    maler = {"schutt": schutt, "bein": bein, "kleinkopf": M.kleinschaedel(3.5)}
    return n, maler


STUECKE = {"sarkophag_zu": sarkophag_zu, "sarkophag_offen": sarkophag_offen, "altar": altar,
           "sargstapel": sargstapel, "kohlebecken": kohlebecken, "statue": statue,
           "knochenhaufen": knochenhaufen}
LEUCHTEND = {"kohlebecken": ("glut", "brocken")}


def bauen(name, ordner, schattiert=True, exportieren=True):
    netz, maler = STUECKE[name]()
    return PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, exportieren=exportieren, max_farben=32,
                    leuchtend=LEUCHTEND.get(name, ()))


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
        liste.append(z)
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
    if "--nur" not in argv:
        PB.kennzahlen_schreiben(liste, os.path.join(ordner, "kennzahlen.json"))


if __name__ == "__main__":
    main()
