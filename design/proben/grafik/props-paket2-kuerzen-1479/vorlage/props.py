"""Props Paket 2 (Issue #1465): Sarkophag geschlossen, Sarkophag aufgebrochen, Altar, Sargstapel, Kohlebecken,
trauernde Statue, Knochenhaufen, Schaedelgruppe.

Aufruf: blender --background --python props.py [-- --ordner ZIEL --flach --nur altar,statue]
Schreibt je Stueck <name>.glb und <name>.png nach modell/ und kennzahlen.json. Koordinaten wie im Spiel (x, y oben,
z vorn), Ursprung mittig auf dem Boden. Bausteine: tools/models/prop_bausteine, prop_formen, prop_maler.
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", "tools", "models")))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, lage  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PB.ATLAS_GROESSEN = PB.ATLAS_GROESSEN + ((512, 256),)        # grosse Steinstuecke (Regel 36: <= 131072 px, Seite <= 512)
PX = 1 / 64.0


# ============================================================================================================ Sarkophag
def sarkophag_unterbau(n, offen=False):
    """Zweistufiger Sockel, Kasten mit Blendarkade, Ecklisenen, Gesims. offen: Kasten aus vier Waenden."""
    n.gruppe("base")
    F.block(n, -1.11, 1.11, 0.0, 0.12, -0.53, 0.53, "sockel", "sockel", verdeckt={"-y"})
    F.block(n, -1.04, 1.04, 0.12, 0.20, -0.47, 0.47, "stufe", "stufe", verdeckt={"-y"})
    if offen:
        F.block(n, -0.97, 0.97, 0.19, 0.74, 0.28, 0.40, "kasten", "wand_v", verdeckt={"-y"})
        F.block(n, -0.97, 0.97, 0.19, 0.74, -0.40, -0.28, "kasten", "wand_h", verdeckt={"-y"})
        for sx in (-1, 1):
            F.block(n, min(sx * 0.85, sx * 0.97), max(sx * 0.85, sx * 0.97), 0.19, 0.74, -0.29, 0.29, "kasten",
                    "wand_s", verdeckt={"-y", "+z", "-z"})
        F.block(n, -0.86, 0.86, 0.19, 0.53, -0.29, 0.29, "grund", "grund", verdeckt={"-y", "+x", "-x", "+z", "-z"})
    else:
        F.block(n, -0.97, 0.97, 0.19, 0.74, -0.40, 0.40, "kasten", "kasten", verdeckt={"-y", "+y"})
    # Lisenen: Ecken kraeftig, dazwischen schmal (vier Blendboegen je Langseite)
    for sz in (-1, 1):
        for x, b, t in ((-0.93, 0.13, 0.05), (-0.45, 0.07, 0.03), (0.0, 0.07, 0.03), (0.45, 0.07, 0.03),
                        (0.93, 0.13, 0.05)):
            z0, z1 = sorted((sz * 0.39, sz * (0.40 + t)))
            F.block(n, x - b / 2, x + b / 2, 0.19, 0.735, z0, z1, "lisene", "lisene", verdeckt={"-y", "+y"})
    # Gesims (offen: als Rahmen)
    if offen:
        for z0, z1 in ((0.27, 0.47), (-0.47, -0.27)):
            F.block(n, -1.02, 1.02, 0.73, 0.80, z0, z1, "gesims", "gesims")
        for sx in (-1, 1):
            F.block(n, min(sx * 0.84, sx * 1.02), max(sx * 0.84, sx * 1.02), 0.73, 0.80, -0.28, 0.28, "gesims",
                    "gesims_s", verdeckt={"+z", "-z"})
    else:
        F.block(n, -1.02, 1.02, 0.73, 0.80, -0.47, 0.47, "gesims", "gesims")


DECKEL = [(0.48, 0.0), (0.48, 0.08), (0.0, 0.34), (-0.48, 0.08), (-0.48, 0.0)]      # (z, y) Satteldach


def deckel_kreuz(t, y0, qx=0.34):
    """Flachrelief auf der vorderen Dachschraege (y0 = Unterseite des Deckels im Malraum): langes Kreuz entlang des
    Firsts, Schatten darunter."""
    M.stein(9.6, bruch=0.66)(t)
    schraeg = (t.z > 0.05) & (t.z < 0.45) & (t.y > y0 + 0.10)
    lang = schraeg & (np.abs(t.z - 0.24) < 0.04) & (np.abs(t.x) < 0.66)
    quer = schraeg & (np.abs(t.x - qx) < 0.045) & (np.abs(t.z - 0.24) < 0.17)
    kreuz = lang | quer
    schatten = schraeg & (((np.abs(t.z - 0.29) < 1.2 * PX) & (np.abs(t.x) < 0.66)) |
                          ((np.abs(t.x - qx - 0.055) < 1.2 * PX) & (np.abs(t.z - 0.24) < 0.17))) & ~kreuz
    t.setzen(schatten, "Stein", 5.0)
    t.setzen(kreuz, "Stein", 12.6)


def arkade(t, basis, sohle=0.25, kaempfer=0.48, breite=0.29):
    """Vier Blendboegen auf den Langseiten."""
    lang = np.abs(t.nz) > 0.7
    for cx in (-0.675, -0.225, 0.225, 0.675):
        innen = lang & M.spitzbogen(t.x, t.y, cx, sohle, breite, kaempfer)
        aussen = lang & M.spitzbogen(t.x, t.y, cx, sohle, breite, kaempfer, plus=2.2 * PX)
        t.setzen(aussen & ~innen, "Stein", basis + 2.6)
        t.setzen(innen, "Stein", basis - 3.8)
        t.setzen(innen & (t.y < sohle + 2 * PX), "Stein", basis + 0.6)
        # Kreuz in der Nische
        kreuz = innen & (((np.abs(t.x - cx) < 1.1 * PX) & (t.y > 0.30) & (t.y < 0.56)) |
                         ((np.abs(t.y - 0.49) < 1.1 * PX) & (np.abs(t.x - cx) < 4 * PX)))
        t.setzen(kreuz, "Stein", basis + 0.4)


def kopfseite(t, basis):
    kurz = np.abs(t.nx) > 0.7
    innen = kurz & M.spitzbogen(t.z, t.y, 0.0, 0.25, 0.44, 0.42)
    aussen = kurz & M.spitzbogen(t.z, t.y, 0.0, 0.25, 0.44, 0.42, plus=2.2 * PX)
    t.setzen(aussen & ~innen, "Stein", basis + 2.6)
    t.setzen(innen, "Stein", basis - 3.6)
    kreuz = innen & (((np.abs(t.z) < 2 * PX) & (t.y > 0.32) & (t.y < 0.66)) |
                     ((np.abs(t.y - 0.54) < 2 * PX) & (np.abs(t.z) < 6 * PX)))
    t.setzen(kreuz, "Stein", basis + 1.4)


def kasten_maler(basis):
    def maler(t):
        M.stein(basis, bruch=0.66)(t)
        arkade(t, basis)
        kopfseite(t, basis)
    return maler


def sarkophag_maler():
    return {"sockel": M.stein(7.6, lage_h=0.0), "stufe": M.stein(8.8), "kasten": kasten_maler(8.6),
            "lisene": M.stein(10.0, streifen=True), "gesims": M.stein(10.4), "deckel": lambda t: deckel_kreuz(t, 0.795),
            "first": M.stein(11.0), "kreuz": M.stein(10.6)}


def giebelkreuz(n, x, y):
    """Steinkreuz auf dem Giebel (Spitze der Silhouette)."""
    F.block(n, x - 0.035, x + 0.035, y - 0.03, y + 0.26, -0.035, 0.035, "kreuz", "kreuzs", verdeckt={"-y"})
    F.block(n, x - 0.035, x + 0.035, y + 0.13, y + 0.20, -0.11, 0.11, "kreuz", "kreuzq")


def sarkophag_zu():
    n = Netz()
    sarkophag_unterbau(n)
    n.gruppe("lid", (0.0, 0.80, 0.0))
    deckel = [(z, y + 0.795) for z, y in DECKEL]
    F.strang(n, deckel, -1.03, 1.03, "deckel", "deckel")
    F.block(n, -1.06, 1.06, 1.105, 1.165, -0.04, 0.04, "first", "first", verdeckt={"-y"})
    for x in (-1.02, 1.02):
        giebelkreuz(n, x, 1.165)
    return n, sarkophag_maler()


def sarkophag_offen():
    n = Netz()
    sarkophag_unterbau(n, offen=True)
    # ein Toter liegt darin: Schaedel links, ein paar Knochen
    n.gruppe("remains")
    F.schaedel(n, lage(-0.60, 0.53, 0.04, gier=34, nick=-22), daten=3, massstab=1.3)
    for i, (x0, z0, x1, z1, y) in enumerate(((-0.45, -0.14, 0.12, -0.06, 0.555), (-0.40, 0.14, 0.14, 0.05, 0.555),
                                             (0.04, -0.12, 0.62, 0.10, 0.57), (0.10, 0.13, 0.70, -0.05, 0.575),
                                             (-0.36, -0.03, 0.05, 0.01, 0.565))):
        F.knochen(n, (x0, y, z0), (x1, y, z1), 0.022, "knochen", "kn", daten=i)
    # Deckel: groesseres Stueck verschoben auf dem Rand, kleineres vorn heruntergekippt
    bruch_a = [0.09, 0.02, -0.11, 0.05, 0.13]
    bruch_b = [0.11, 0.04, -0.09, 0.07, 0.15]
    n.gruppe("lid_rest", (0.45, 0.80, -0.1))
    deckel = [(z, y) for z, y in DECKEL]
    ma = lage(0.36, 0.80, -0.14, gier=9)
    ab = len(n.flaechen)
    F.strang(n, deckel, [-0.42 + v for v in bruch_a], 0.66, "deckel", "deckel_a", m=ma, endtag="bruch")
    F.block(n, -0.34, 0.68, 0.31, 0.37, -0.04, 0.04, "first", "first_a", m=ma, verdeckt={"-y"})
    F.lokal(n, ab, ma)
    # Bruchstueck B: lehnt mit der Unterseite am Kasten, Unterkante auf dem Boden
    n.gruppe("lid_fallen", (-0.6, 0.0, 0.9))
    neig = 30.0                                                  # Grad gegen den Boden
    c, s = math.cos(math.radians(neig)), math.sin(math.radians(neig))
    mb = lage(-1.18, 0.0, 0.495 + 0.96 * c, gier=-34) @ lage(0.0, 0.48 * s, -0.48 * c, nick=neig)
    ab = len(n.flaechen)
    F.strang(n, deckel, -0.36, [0.34 + v for v in bruch_b], "deckel2", "deckel_b", m=mb, endtag="bruch")
    F.lokal(n, ab, mb)
    # Brocken
    n.gruppe("rubble")
    rnd = random.Random(7)
    for i, (x, z, g) in enumerate(((0.12, 0.66, 0.14), (0.34, 0.80, 0.09), (-0.02, 0.92, 0.08), (0.52, 0.62, 0.07),
                                   (-1.80, 0.55, 0.09))):
        ab = len(n.flaechen)
        m = lage(x, g * 0.28, z, gier=rnd.uniform(0, 90), nick=rnd.uniform(-14, 14), roll=rnd.uniform(-14, 14))
        unten = [(-g / 2, -g * 0.3, -g * 0.4), (g * 0.55, -g * 0.3, -g * 0.35), (g * 0.4, -g * 0.3, g * 0.45),
                 (-g * 0.45, -g * 0.3, g * 0.3)]
        oben = [(-g * 0.3, g * 0.3, -g * 0.3), (g * 0.25, g * 0.42, -g * 0.2), (g * 0.3, g * 0.2, g * 0.25),
                (-g * 0.35, g * 0.25, g * 0.2)]
        F.loft(n, [unten, oben], "bruch", "brocken", m=m, daten=i)
    maler = sarkophag_maler()
    maler.update({"grund": M.stein(3.4, kante=False), "bruch": M.stein(11.6, kante=False, bruch=0.3),
                  "deckel": lambda t: deckel_kreuz(t, 0.0),
                  "deckel2": lambda t: deckel_kreuz(t, 0.0, qx=-0.02),
                  "knochen": M.knochen(3.4), "hoehle": M.hoehle,
                  "kasten": kasten_offen})
    # Schaedel und Knochen teilen den Tag "knochen": der Schaedel wird in seinem Raum bemalt
    maler["knochen"] = M.schaedel(3.5)
    return n, maler


def kasten_offen(t):
    """Wie der geschlossene Kasten, aber die Innenseiten fast schwarz."""
    kasten_maler(8.6)(t)
    innen = ((np.abs(t.nz) > 0.7) & (np.abs(t.z) < 0.285) & (np.abs(t.x) < 0.86)) | \
            ((np.abs(t.nx) > 0.7) & (np.abs(t.x) < 0.855))
    t.setzen(innen, "Stein", 0.6 + 3.2 * PB.TB.verlauf(t.y, 0.45, 0.74))


# ================================================================================================================ Altar
def altar():
    n = Netz()
    n.gruppe("dais")
    F.block(n, -1.12, 1.12, 0.0, 0.13, -0.52, 0.66, "sockel", "dais1", verdeckt={"-y"})
    F.block(n, -0.98, 0.98, 0.13, 0.26, -0.48, 0.44, "stufe", "dais2", verdeckt={"-y"})
    n.gruppe("mensa")
    F.block(n, -0.74, 0.74, 0.255, 1.04, -0.30, 0.24, "mensa", "mensa", verdeckt={"-y", "+y"})
    for sx in (-1, 1):                                                   # Ecksaeulchen mit Kapitell
        x = sx * 0.78
        F.block(n, x - 0.075, x + 0.075, 0.26, 0.34, 0.17, 0.32, "stufe", "basis", verdeckt={"-y"})
        n.rohr([(x, 0.33, 0.245), (x, 0.95, 0.245)], 0.052, 6, "saeule", F.neu("saeule"))
        F.block(n, x - 0.078, x + 0.078, 0.94, 1.045, 0.167, 0.323, "gesims", "kapitell", verdeckt={"+y"})
    F.block(n, -0.90, 0.90, 1.04, 1.13, -0.36, 0.36, "gesims", "platte")
    # Retabel: Rueckwand mit drei Spitzgiebeln, Fialen, Kreuz
    n.gruppe("retable", (0.0, 1.13, -0.30))
    F.block(n, -0.82, 0.82, 1.125, 1.72, -0.34, -0.22, "retabel", "rueck", verdeckt={"-y"})

    def giebel(cx, halb, y0, spitze, z0, z1, name):
        prof = [(cx - halb, y0), (cx + halb, y0), (cx, spitze)]
        k = n.neu()
        v = [Vector((x, y, z1)) for x, y in prof]
        h = [Vector((x, y, z0)) for x, y in prof]
        f = F.neu(name)
        n.flaeche(k, v, "retabel", f + "v", [(x, y) for x, y in prof])
        n.flaeche(k, h[::-1], "retabel", f + "h", [(x, y) for x, y in prof][::-1])
        for i in range(3):
            j = (i + 1) % 3
            lang = math.dist(prof[i], prof[j])
            n.flaeche(k, [v[i], v[j], h[j], h[i]], "gesims", "%ss%d" % (f, i),
                      [(0, z1 - z0), (lang, z1 - z0), (lang, 0), (0, 0)])

    giebel(0.0, 0.30, 1.70, 2.30, -0.35, -0.19, "g_mitte")
    for sx in (-1, 1):
        giebel(sx * 0.55, 0.25, 1.70, 2.06, -0.345, -0.205, "g_seite")
    for x, hoch in ((-0.82, 2.02), (-0.30, 2.16), (0.30, 2.16), (0.82, 2.02)):   # Fialen
        F.block(n, x - 0.045, x + 0.045, 1.13, hoch, -0.30, -0.19, "lisene", "fiale", verdeckt={"-y", "+y"})
        n.drehkoerper([(0.0, hoch - 0.01), (0.078, hoch), (0.0, hoch + 0.20)], 4, lage(x, 0, -0.245), "gesims",
                      F.neu("spitze"), start=-45.0, r_ref=0.08)
    F.block(n, -0.033, 0.033, 2.26, 2.60, -0.30, -0.24, "kreuz", "kreuzs", verdeckt={"-y"})
    F.block(n, -0.12, 0.12, 2.44, 2.505, -0.30, -0.24, "kreuz", "kreuzq")
    # Messingkreuz in der Mittelnische
    n.gruppe("cross", (0.0, 1.13, -0.19))
    F.block(n, -0.022, 0.022, 1.13, 1.66, -0.205, -0.175, "messing", "kreuzm", ersatz=("Messing", 2))
    F.block(n, -0.13, 0.13, 1.48, 1.524, -0.205, -0.175, "messing", "kreuzmq", ersatz=("Messing", 2))
    F.block(n, -0.08, 0.08, 1.13, 1.165, -0.22, -0.13, "messing", "kreuzfuss", verdeckt={"-y"}, ersatz=("Messing", 1))
    # lose Stuecke auf der Platte: zwei Leuchter mit Kerzen (ohne Flamme), aufgeschlagenes Buch
    n.gruppe("candles", (0.0, 1.13, 0.0))
    for sx, hoehe in ((-1, 0.24), (1, 0.17)):
        m = lage(sx * 0.62, 1.128, 0.02)
        n.drehkoerper([(0.0, 0.0), (0.085, 0.004), (0.028, 0.045), (0.022, 0.19), (0.062, 0.215), (0.052, 0.235),
                       (0.0, 0.23)], 6, m, "eisen", F.neu("leuchter"), r_ref=0.085)
        n.drehkoerper([(0.0, 0.225), (0.035, 0.228), (0.030, 0.228 + hoehe), (0.012, 0.238 + hoehe),
                       (0.0, 0.232 + hoehe)], 6, m, "wachs", F.neu("kerze"), r_ref=0.035)
        n.rohr([(0, 0.228 + hoehe, 0), (0.004, 0.262 + hoehe, 0)], 0.006, 3, "docht", F.neu("docht"), m=m)
    n.gruppe("book", (0.0, 1.13, 0.14))
    buch = lage(0.0, 1.13, 0.14, nick=18)
    F.block(n, -0.19, 0.19, 0.0, 0.028, -0.13, 0.13, "einband", "einband", m=buch, ersatz=("Altholz", 1))
    for sx in (-1, 1):
        n.quader((0.17, 0.03, 0.235), buch @ lage(sx * 0.087, 0.04, 0, roll=sx * 8), "seite", F.neu("seite"),
                 maser="x", verdeckt={"-y"}, ersatz=("Wachsleinen", 3))

    def mensa(t):
        M.stein(8.8, bruch=0.66)(t)
        vorn = t.nz > 0.7
        for cx, w in ((-0.44, 0.34), (0.0, 0.42), (0.44, 0.34)):
            innen = vorn & M.spitzbogen(t.x, t.y, cx, 0.36, w, 0.62 if w < 0.4 else 0.60)
            aussen = vorn & M.spitzbogen(t.x, t.y, cx, 0.36, w, 0.62 if w < 0.4 else 0.60, plus=2.4 * PX)
            t.setzen(aussen & ~innen, "Stein", 12.0)
            t.setzen(innen, "Stein", 4.8)
            t.setzen(innen & (t.y < 0.36 + 2 * PX), "Stein", 9.5)
            hoch = 0.86 if w > 0.4 else 0.80
            kreuz = innen & (((np.abs(t.x - cx) < 1.6 * PX) & (t.y > 0.44) & (t.y < hoch)) |
                             ((np.abs(t.y - (hoch - 0.12)) < 1.6 * PX) & (np.abs(t.x - cx) < 7 * PX)))
            t.setzen(kreuz, "Stein", 10.6)

    def retabel(t):
        M.stein(8.6, lage_h=0.21, lage_b=0.36, kante=False, bruch=0.7)(t)
        vorn = t.nz > 0.7
        for cx, w, ys in ((-0.55, 0.30, 1.46), (0.0, 0.40, 1.60), (0.55, 0.30, 1.46)):
            innen = vorn & M.spitzbogen(t.x, t.y, cx, 1.17, w, ys)
            aussen = vorn & M.spitzbogen(t.x, t.y, cx, 1.17, w, ys, plus=2.4 * PX)
            t.setzen(aussen & ~innen, "Stein", 12.2)
            t.setzen(innen, "Stein", 3.4)
        # Vierpass-Auge in den Giebeln
        for cx, cy in ((0.0, 2.07), (-0.55, 1.855), (0.55, 1.855)):
            r = 0.055 if cx == 0.0 else 0.042
            d = np.hypot(t.x - cx, t.y - cy)
            t.setzen(vorn & (d < r + 2.2 * PX), "Stein", 12.0)
            t.setzen(vorn & (d < r), "Stein", 3.4)

    def messing(t):
        s = np.full(t.n, 3.0)
        s += 1.0 * (t.rauschen(19.0, 3) > 0.25) - 1.0 * (t.rauschen(15.0, 8) > 0.35)
        s[(t.v1 - t.v < PX) | (t.u1 - t.u < PX)] += 1.0
        t.setzen(None, "Messing", s)

    def buchseite(t):
        s = np.full(t.n, 4.2)
        s -= 1.0 * (t.rauschen(16.0, 12) < -0.4)
        t.setzen(None, "Wachsleinen", s)
        rand = np.minimum(t.u - t.u0, t.u1 - t.u)
        rv = np.minimum(t.v - t.v0, t.v1 - t.v)
        zeilen = (np.mod(np.floor(t.v / PX), 3) == 1) & (rand > 2 * PX) & (rv > 2 * PX) & (t.rauschen(30.0, 14) > -0.4)
        t.setzen(zeilen & (t.ny > 0.5), "Wachsleinen", 0.6)

    def wachs(t):
        s = np.full(t.n, 3.8)
        n_ = t.rauschen(24.0, 4, streck=(1.0, 3.5, 1.0))
        s += 0.9 * (n_ > 0.3) - 0.9 * (n_ < -0.35)
        t.setzen(None, "Wachsleinen", s)

    maler = {"sockel": M.stein(7.4, lage_b=0.56, lage_h=0.13, kante=True), "stufe": M.stein(8.8),
             "mensa": mensa, "saeule": M.stein(10.4, streifen=True), "gesims": M.stein(10.6), "retabel": retabel,
             "lisene": M.stein(10.0, streifen=True), "kreuz": M.stein(12.0, kante=False), "messing": messing,
             "eisen": M.eisen(2.8, rost=0.45), "wachs": wachs, "docht": lambda t: t.setzen(None, "Tiefe", 0),
             "einband": M.holz(2.0, brett=0.0, strich=0.7), "seite": buchseite}
    return n, maler


# ========================================================================================================== Sargstapel
UMRISS = [(-0.925, -0.175), (0.34, -0.31), (0.925, -0.22), (0.925, 0.22), (0.34, 0.31), (-0.925, 0.175)]  # (x, z)


def sarg(n, m, daten):
    """Sechseckiger Sarg, Kopf bei +x, Boden y=0, Hoehe 0.40. Gemalt in seinem eigenen Raum."""
    ab = len(n.flaechen)

    def ring(y, sx, sz):
        return [(x * sx, y, z * sz) for x, z in UMRISS]

    F.loft(n, [ring(0.0, 0.985, 0.88), ring(0.295, 1.0, 1.0)], "seiten", "korpus", m=m, daten=daten)
    F.loft(n, [ring(0.285, 1.018, 1.07), ring(0.33, 1.018, 1.07), ring(0.40, 0.955, 0.66)], "deckel", "deckel", m=m,
           daten=daten + 1)
    for sz in (-1, 1):                                                    # Griffe
        for x in (-0.38, 0.30):
            halb = 0.175 + (x + 0.925) / 1.265 * 0.135
            z0, z1 = sorted((sz * (halb * 0.9), sz * (halb + 0.028)))
            F.block(n, x - 0.075, x + 0.075, 0.15, 0.195, z0, z1, "griff", "griff", m=m, ersatz=("Rusteisen", 1))
    F.lokal(n, ab, m)


def sarg_seiten(t):
    M.holz(3.0, brett=1.1, strich=1.0, achse="u", bretter=0.148, fuge=1.7)(t)
    band = (np.abs(t.x + 0.60) < 0.035) | (np.abs(t.x - 0.58) < 0.035)
    t.setzen(band, "Rusteisen", 2.2 + 1.0 * (t.rauschen(17.0, 2) > 0.2))
    niete = band & (np.abs(np.mod(t.y, 0.1) - 0.05) < 1.1 * PX)
    t.setzen(niete, "Rusteisen", 4.6)
    t.setzen(t.y < 2 * PX, "Altholz", 1.0)


def sarg_deckel(t):
    M.holz(4.3, brett=1.3, strich=1.0, achse="u", fuge=1.6)(t)
    oben = t.ny > 0.3
    quer = t.z + 0.0
    fuge = oben & (np.abs(np.abs(quer) - 0.075) < 0.6 * PX)
    t.setzen(fuge, "Altholz", 2.0)
    band = (np.abs(t.x + 0.60) < 0.035) | (np.abs(t.x - 0.58) < 0.035)
    t.setzen(band, "Rusteisen", 2.4 + 1.0 * (t.rauschen(17.0, 2) > 0.2))
    t.setzen(band & (np.abs(np.abs(t.z) - 0.11) < 1.1 * PX), "Rusteisen", 5.0)
    kreuz = oben & (((np.abs(t.z) < 0.028) & (t.x > -0.34) & (t.x < 0.46)) |
                    ((np.abs(t.x - 0.26) < 0.028) & (np.abs(t.z) < 0.135)))
    t.setzen(kreuz, "Altholz", 0.7)
    rand = oben & (t.y < 0.337) & (t.y > 0.313)
    t.setzen(rand, "Altholz", 5.6)


def sargstapel():
    n = Netz()
    versatz = -0.27
    n.gruppe("bearers")
    for i, x in enumerate((-0.56, 0.56)):
        F.block(n, x - 0.06 + versatz, x + 0.06 + versatz, 0.0, 0.105, -0.70, 0.70, "balken", "trag", daten=i,
                verdeckt={"-y"}, ersatz=("Altholz", 2))
    n.gruppe("coffin_1", (versatz, 0.1, 0.375))
    sarg(n, lage(versatz, 0.10, 0.375, gier=1.5), 10)
    n.gruppe("coffin_2", (versatz, 0.1, -0.375))
    sarg(n, lage(versatz + 0.05, 0.10, -0.375, gier=-2.0), 20)
    n.gruppe("coffin_3", (versatz, 0.5, 0.0))
    sarg(n, lage(versatz - 0.06, 0.502, 0.02, gier=-17.0), 30)
    # vierter Sarg steht und lehnt am Stapel
    n.gruppe("coffin_4", (1.2 + versatz, 0.0, 0.18))
    stehend = Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))       # x -> oben, y -> vorn, z -> quer
    m = lage(1.335 + versatz, 0.028, 0.16, roll=9.0) @ lage(0.0, 0.925 * 0.985, -0.19) @ stehend
    sarg(n, m, 40)
    maler = {"seiten": sarg_seiten, "deckel": sarg_deckel, "griff": M.eisen(3.6, rost=0.4),
             "balken": M.holz(2.6, brett=0.8, strich=0.9, achse="u")}
    return n, maler


# ========================================================================================================== Kohlebecken
def kohlebecken():
    n = Netz()
    n.gruppe("stand")
    for k in range(3):
        m = lage(gier=120 * k)
        n.rohr([(0, 0.022, 0.40), (0, 0.06, 0.33), (0, 0.46, 0.15), (0, 0.80, 0.14)], [0.038, 0.030, 0.028, 0.032], 4,
               "eisen", F.neu("bein"), m=m)
        F.block(n, -0.052, 0.052, 0.0, 0.04, 0.352, 0.452, "eisen", "fuss", m=m, verdeckt={"-y"},
                ersatz=("Rusteisen", 1))
    n.ring([(0.138, 0.43), (0.180, 0.455), (0.138, 0.48)], 9, lage(), "eisen", "ring", start=90.0)
    n.drehkoerper([(0.0, 0.66), (0.05, 0.70), (0.035, 0.74), (0.085, 0.79), (0.0, 0.80)], 8, lage(), "eisen",
                  F.neu("knauf"), r_ref=0.085)
    n.gruppe("bowl", (0.0, 0.78, 0.0))
    schale = [(0.0, 0.765), (0.19, 0.79), (0.35, 0.89), (0.41, 1.005), (0.435, 1.015), (0.435, 1.055),
              (0.375, 1.06), (0.31, 0.97), (0.18, 0.915), (0.0, 0.905)]
    n.drehkoerper(schale, 10, lage(), "schale", "schale", start=-90.0, r_ref=0.435, innen_ab=6, innen_feld="innen")
    for i in range(10):                                                   # Kronenzacken auf dem Rand
        a = math.radians(-90 + 36 * i)
        x, z = 0.408 * math.cos(a), 0.408 * math.sin(a)
        n.drehkoerper([(0.0, 1.035), (0.043, 1.05), (0.0, 1.18 if i % 2 == 0 else 1.13)], 4, lage(x, 0, z, gier=36 * i),
                      "eisen", F.neu("zacke"), r_ref=0.045)
    n.gruppe("coals", (0.0, 0.93, 0.0))
    rnd = random.Random(11)
    orte = [(0.0, 0.0, 1.095, 0.12)]
    for i in range(6):
        a = math.radians(60 * i + 12)
        orte.append((0.155 * math.cos(a), 0.155 * math.sin(a), 1.035, 0.092))
    for i in range(5):
        a = math.radians(72 * i + 40)
        orte.append((0.255 * math.cos(a), 0.255 * math.sin(a), 0.995, 0.07))
    for i, (x, z, y, r) in enumerate(orte):
        m = lage(x, y, z, gier=rnd.uniform(0, 90), nick=rnd.uniform(-20, 20), roll=rnd.uniform(-20, 20))
        n.drehkoerper([(0.0, -r * 0.7), (r, -r * 0.1), (r * 0.72, r * 0.42), (0.0, r * 0.62)], 4, m, "kohle",
                      F.neu("kohle"), r_ref=r, daten=i, rmod=lambda s, seg, q=i: 1.0 - 0.22 * ((s * 3 + q) % 3 == 0))

    def schale_maler(t):
        M.eisen(2.6, rost=0.3)(t)
        aussen = (np.hypot(t.x, t.z) > 0.2) & (t.y < 1.0)
        rippe = np.mod(np.arctan2(t.z, t.x) - math.radians(-90), math.radians(36))
        t.setzen(aussen & ((rippe < math.radians(3.5)) | (rippe > math.radians(32.5))), "Rusteisen", 4.0)
        t.setzen((t.y > 1.04), "Rusteisen", 4.6)
        niete = (np.abs(t.y - 1.032) < 1.1 * PX) & (np.abs(rippe - math.radians(18)) < math.radians(3))
        t.setzen(niete, "Rusteisen", 6.0)

    def kohle(t):
        # Kohle schwarz, Glut nur in Rissen und von unten (keine Flamme, kein Licht: das kommt aus der Effekt-Technik)
        s = 1.0 + 1.4 * (t.rauschen(16.0, 5) > 0.2) - 1.0 * (t.rauschen(13.0, 6) > 0.3)
        t.setzen(None, "Rusteisen", s)
        riss = np.abs(t.rauschen(12.0, 9)) < 0.11
        mitte = np.hypot(t.x, t.z) < 0.30
        t.setzen(riss & mitte, "Kuerbis", 6.0)
        t.setzen((np.abs(t.rauschen(12.0, 9)) < 0.045) & mitte, "Kuerbis", 8.0)
        t.setzen((t.ny < -0.05) & mitte, "Kuerbis", 5.0)

    maler = {"eisen": M.eisen(2.8, rost=0.24, glanz=True), "schale": schale_maler,
             "innen": lambda t: t.setzen(None, "Tiefe", 0), "kohle": kohle}
    return n, maler


# =============================================================================================================== Statue
def statue():
    n = Netz()
    n.gruppe("plinth")
    F.block(n, -0.39, 0.39, 0.0, 0.11, -0.39, 0.39, "sockel", "s1", verdeckt={"-y"})
    F.block(n, -0.31, 0.31, 0.11, 0.43, -0.31, 0.31, "schaft", "s2", verdeckt={"-y", "+y"})
    F.block(n, -0.37, 0.37, 0.43, 0.52, -0.37, 0.37, "gesims", "s3")
    n.gruppe("figure", (0.0, 0.52, 0.0))
    # Gewand: Ringe mit Falten, Saum staut sich auf dem Sockel und schleppt nach hinten
    falten = [1.0, 0.84, 1.10, 0.86, 1.06, 0.88, 1.04, 0.86, 1.08, 0.83, 1.09, 0.85, 1.02, 0.90]
    ringe = []
    for y, rx, zv, zh, cz, amp in ((0.515, 0.315, 0.29, 0.34, -0.02, 1.0), (0.62, 0.25, 0.22, 0.28, -0.015, 1.0),
                                   (0.98, 0.195, 0.165, 0.19, 0.0, 0.85), (1.27, 0.165, 0.135, 0.14, 0.01, 0.55),
                                   (1.47, 0.235, 0.15, 0.165, 0.025, 0.25), (1.62, 0.245, 0.14, 0.16, 0.045, 0.08),
                                   (1.71, 0.12, 0.11, 0.11, 0.075, 0.0)):
        ringe.append(F.oval(y, rx, zv, zh, 14, cz=cz, faktoren=[1 + (f - 1) * amp for f in falten]))
    F.loft(n, ringe, "gewand", "gewand", unten_flach=("Stein", 4), oben_flach=("Stein", 6))
    # Kapuze: tief geneigter Kopf, leicht zur Seite; die vordere Mitte liegt zurueck (Schattenhoehle)
    kopf = lage(0.012, 1.685, 0.085, gier=7, nick=20, roll=-10)
    kr = []
    for y, rx, zv, zh, cz, vorn in ((-0.045, 0.150, 0.125, 0.13, 0.0, 1.0), (0.065, 0.140, 0.160, 0.15, 0.0, 0.18),
                                    (0.175, 0.138, 0.175, 0.16, -0.005, 0.30), (0.265, 0.098, 0.140, 0.12, -0.02, 0.92)):
        r = F.oval(y, rx, zv, zh, 10, cz=cz)
        x, yy, z = r[0]
        r[0] = (x, yy, cz + zv * vorn)
        kr.append(r)
    ab = len(n.flaechen)
    F.loft(n, kr, "kapuze", "kapuze", m=kopf, spitze=(0.0, 0.325, -0.085))
    F.lokal(n, ab, kopf)
    ab = len(n.flaechen)
    gesicht = [[(-0.030, 0.015, 0.020), (0.030, 0.015, 0.020), (0.022, 0.012, 0.085), (-0.022, 0.012, 0.085)],
               [(-0.064, 0.085, 0.010), (0.064, 0.085, 0.010), (0.038, 0.085, 0.108), (-0.038, 0.085, 0.108)],
               [(-0.064, 0.175, 0.010), (0.064, 0.175, 0.010), (0.046, 0.180, 0.092), (-0.046, 0.180, 0.092)]]
    F.loft(n, gesicht, "gesicht", "gesicht", m=kopf)
    F.lokal(n, ab, kopf)

    def aermel(punkte, radien, name):
        n.rohr(punkte, radien, 7, "gewand", F.neu(name))

    def hand(von, nach, breit, name):
        a, b = Vector(von), Vector(nach)
        u = (b - a).normalized()
        q = u.cross(Vector((0, 0, 1))).normalized()
        d = q.cross(u).normalized()
        ringe_h = []
        for s, w, t_ in ((0.0, 0.72, 0.030), (0.42, 1.0, 0.026), (1.0, 0.60, 0.014)):
            c = a + (b - a) * s
            ringe_h.append([c + q * breit * w + d * t_, c - q * breit * w + d * t_, c - q * breit * w - d * t_,
                            c + q * breit * w - d * t_])
        F.loft(n, ringe_h, "hand", name)

    def behang(x0, x1, z0, z1, oben, spitze_y, name):
        """Weite Aermelstulpe: Tuchzipfel, der unter dem Ellbogen haengt."""
        ringe_b = [[(x0 * 0.7 + x1 * 0.3, spitze_y, z0 * 0.6 + z1 * 0.4), (x0 * 0.3 + x1 * 0.7, spitze_y - 0.04, z0 * 0.6 + z1 * 0.4),
                    (x0 * 0.3 + x1 * 0.7, spitze_y - 0.04, z0 * 0.4 + z1 * 0.6), (x0 * 0.7 + x1 * 0.3, spitze_y, z0 * 0.4 + z1 * 0.6)],
                   [(x0, oben, z0), (x1, oben, z0), (x1, oben, z1), (x0, oben, z1)]]
        F.loft(n, ringe_b, "gewand", name)

    # rechter Arm (bei -x): Hand vor dem Gesicht
    aermel([(-0.185, 1.585, 0.035), (-0.215, 1.34, 0.185), (-0.085, 1.565, 0.265)], [0.086, 0.086, 0.052], "arm_r")
    hand((-0.092, 1.552, 0.262), (-0.008, 1.755, 0.262), 0.046, "hand_r")
    behang(-0.275, -0.145, 0.09, 0.24, 1.355, 1.02, "behang_r")
    # linker Arm quer vor dem Leib, stuetzt den Ellbogen
    aermel([(0.19, 1.575, 0.035), (0.245, 1.30, 0.135), (-0.085, 1.295, 0.245)], [0.084, 0.082, 0.064], "arm_l")
    hand((-0.075, 1.295, 0.248), (-0.215, 1.31, 0.232), 0.038, "hand_l")
    behang(0.04, 0.21, 0.13, 0.25, 1.29, 0.93, "behang_l")

    # Figur ueber dem Sockel vergroessern (Merkzeichen: groesser als der Jaeger), Bemalung bleibt im alten Raum
    s = Matrix.Diagonal((1.20, 1.17, 1.20, 1.0))
    fuss = Vector((0.0, 0.52, 0.0))
    for f in n.flaechen:
        if f["node"] == "figure":
            f.setdefault("mal", list(f["pts"]))
            f["pts"] = [fuss + s @ (p - fuss) for p in f["pts"]]

    def gewand(t):
        M.stein(10.8, kante=False, bruch=0.72, streifen=True)(t)
        saum = (t.y > 0.555) & (t.y < 0.585) & (np.hypot(t.x, t.z) > 0.16)
        t.setzen(saum, "Stein", 13.4)

    def kapuze(t):
        M.stein(11.4, kante=False, bruch=0.72, streifen=True)(t)
        hoehlung = (t.z > -0.0) & (np.abs(t.x) < 0.105) & (t.y > 0.0) & (t.y < 0.215) & (t.z < 0.14)
        t.setzen(hoehlung, "Stein", 5.0)

    def gesicht_maler(t):
        M.stein(13.0, kante=False, bruch=0.95)(t)
        vorn = t.z > 0.06
        lid = vorn & (np.abs(np.abs(t.x) - 0.025) < 0.019)
        t.setzen(lid & (t.y > 0.098) & (t.y < 0.142), "Stein", 11.0)             # flache Augenhoehlen
        t.setzen(lid & (np.abs(t.y - 0.112) < 0.6 * PX), "Stein", 6.5)          # geschlossene Lider
        t.setzen(vorn & (np.abs(t.x) < 0.8 * PX) & (t.y > 0.075) & (t.y < 0.125), "Stein", 11.5)
        t.setzen(vorn & (np.abs(t.y - 0.050) < 0.8 * PX) & (np.abs(t.x) < 0.014), "Stein", 8.0)
        t.setzen(t.y > 0.15, "Stein", 6.0)

    def hand_maler(t):
        M.stein(12.4, kante=False, bruch=0.9)(t)
        lang = np.mod(t.u + 0.004, 0.022) < PX * 0.9
        t.setzen(lang & (t.v > (t.v0 + t.v1) / 2), "Stein", 7.6)

    def schaft(t):
        M.stein(8.4, bruch=0.68)(t)
        for achse, normal in ((t.x, np.abs(t.nz) > 0.7), (t.z, np.abs(t.nx) > 0.7)):
            innen = normal & M.spitzbogen(achse, t.y, 0.0, 0.15, 0.30, 0.22)
            aussen = normal & M.spitzbogen(achse, t.y, 0.0, 0.15, 0.30, 0.22, plus=2.2 * PX)
            t.setzen(aussen & ~innen, "Stein", 12.0)
            t.setzen(innen, "Stein", 4.6)

    maler = {"sockel": M.stein(7.4), "schaft": schaft, "gesims": M.stein(11.4), "gewand": gewand, "kapuze": kapuze,
             "gesicht": gesicht_maler, "hand": hand_maler}
    return n, maler


# ======================================================================================================== Knochenhaufen
def haufen_hoehe(x, z):
    r = math.hypot(x / 1.15, z / 0.9)
    for (r0, y0), (r1, y1) in zip(((0.0, 0.39), (0.22, 0.32), (0.37, 0.17), (0.48, 0.0)),
                                  ((0.22, 0.32), (0.37, 0.17), (0.48, 0.0), (9.0, 0.0))):
        if r <= r1:
            return y0 + (y1 - y0) * (r - r0) / (r1 - r0)
    return 0.0


def knochenhaufen():
    n = Netz()
    n.gruppe("mound")
    rnd = random.Random(5)
    ringe = []
    for r, y in ((0.47, 0.0), (0.37, 0.17), (0.21, 0.32)):
        ringe.append([(1.15 * r * f * math.cos(2 * math.pi * i / 11), y, 0.9 * r * f * math.sin(2 * math.pi * i / 11))
                      for i, f in enumerate([(rnd.uniform(0.62, 0.8) if k % 2 else rnd.uniform(0.95, 1.18)) if y == 0.0 else rnd.uniform(0.86, 1.14) for k in range(11)])])
    F.loft(n, ringe, "schutt", "schutt", spitze=(0.02, 0.40, 0.0), unten_flach=("Rusteisen", 0))
    n.gruppe("bones")
    # (Mitte x, z, Richtung Grad, Laenge, Lage: 0 unten / 1 oben, Radius)
    lagen = ((-0.34, 0.20, 20, 0.46, 0, 0.022), (0.30, 0.26, -30, 0.44, 0, 0.024), (0.40, -0.10, 72, 0.42, 0, 0.022),
             (-0.42, -0.12, -58, 0.40, 0, 0.020), (0.00, -0.30, 8, 0.48, 0, 0.024), (-0.10, 0.34, -6, 0.36, 0, 0.018),
             (-0.16, 0.02, 48, 0.52, 1, 0.026), (0.16, 0.04, -52, 0.50, 1, 0.023), (0.06, -0.14, 16, 0.42, 1, 0.020),
             (0.56, 0.16, 25, 0.26, 0, 0.016), (-0.58, 0.08, 100, 0.24, 0, 0.015),
             (-0.26, -0.22, 40, 0.34, 0, 0.018), (0.24, -0.22, -20, 0.36, 0, 0.020), (0.12, 0.30, 62, 0.30, 0, 0.018),
             (-0.02, 0.10, -14, 0.40, 1, 0.018), (0.70, -0.20, 140, 0.20, 0, 0.016), (-0.66, 0.30, 25, 0.22, 0, 0.017),
             (0.10, 0.52, -8, 0.20, 0, 0.015), (-0.50, -0.34, 70, 0.18, 0, 0.015), (-0.30, -0.02, -74, 0.34, 0, 0.018),
             (0.30, 0.06, 40, 0.30, 0, 0.019), (0.02, 0.22, 24, 0.36, 0, 0.017))
    for i, (x, z, grad, lang, oben, r) in enumerate(lagen):
        dx, dz = math.cos(math.radians(grad)) * lang / 2, math.sin(math.radians(grad)) * lang / 2
        p = []
        for s in (-1, 1):
            px, pz = x + s * dx, z + s * dz
            p.append((px, haufen_hoehe(px, pz) + r * 1.5 + oben * 0.045, pz))
        F.knochen(n, p[0], p[1], r, "bein", "kn", seg=3, daten=i)
    for i, (x, gier, h) in enumerate(((-0.24, 8, 0.31), (-0.14, 2, 0.35), (-0.04, -6, 0.29))):     # Rippenbogen
        m = lage(x - 0.14, 0.0, -0.12, gier=gier)
        n.rohr([(0, 0.08, -0.14), (0, h, -0.09), (0, h + 0.04, 0.02), (0, h - 0.02, 0.11), (0, 0.11, 0.15)],
               [0.017, 0.016, 0.015, 0.013, 0.008], 3, "bein", F.neu("rippe"), m=m, daten=20 + i)
    n.gruppe("skulls")
    F.schaedel(n, lage(0.13, 0.30, 0.14, gier=-14, nick=-6, roll=9), daten=1, massstab=1.2)
    F.schaedel(n, lage(0.44, 0.10, 0.20, gier=34, roll=-24), daten=2, massstab=1.05, kiefer=False)
    F.schaedel(n, lage(-0.36, 0.14, 0.17, gier=-30, nick=-12, roll=-16), daten=3, massstab=1.0, kiefer=False)

    def schutt(t):
        # Gebeine im Haufen, gemalt: Gelenkkugeln mit dunklem Mark, kurze Knochen und halb begrabene Schaedel
        t.setzen(None, "Altholz", 2.8 - 1.0 * (t.rauschen(9.0, 4) > 0.2))
        # abgewickelt: Bogenlaenge von der Kuppe statt Draufsicht, sonst ziehen sich die Knochen an den Flanken lang
        r = np.hypot(t.x / 1.15, t.z / 0.9)
        phi = np.arctan2(t.z / 0.9, t.x / 1.15)
        bogen = np.interp(r, (0.0, 0.22, 0.37, 0.48, 0.6), (0.0, 0.25, 0.48, 0.68, 0.81))
        u, w_ = bogen * np.cos(phi), bogen * np.sin(phi)
        wurf = random.Random(17)
        dinge = ["knochen"] * 26 + ["ende"] * 34 + ["kopf"] * 13
        wurf.shuffle(dinge)
        for i, art in enumerate(dinge):
            radius, richtung = math.sqrt((i + 0.5) / len(dinge)) * 0.66, i * 2.39996 + wurf.uniform(-0.3, 0.3)
            x, z = radius * math.cos(richtung), radius * math.sin(richtung)
            du, dw = u - x, w_ - z
            ton = wurf.choice((1.0, 2.0, 2.0))
            if art == "knochen":
                lage_, halb = wurf.uniform(0, math.pi), wurf.uniform(0.05, 0.085)
                dx, dz = math.cos(lage_) * halb, math.sin(lage_) * halb
                k = np.clip(((du + dx) * dx + (dw + dz) * dz) / (2 * halb * halb), 0, 1)
                quer = np.hypot(du + dx - 2 * k * dx, dw + dz - 2 * k * dz)
                enden = np.minimum(np.hypot(du - dx, dw - dz), np.hypot(du + dx, dw + dz))
                t.setzen((quer < 1.9 * PX) | (enden < 2.5 * PX), "Altholz", 0.8)
                t.setzen((quer < 0.8 * PX) | (enden < 1.5 * PX), "Wachsleinen", ton)
            elif art == "ende":
                d = np.hypot(du, dw)
                t.setzen(d < 3.2 * PX, "Altholz", 0.8)
                t.setzen(d < 2.2 * PX, "Wachsleinen", ton)
                t.setzen(d < 0.9 * PX, "Altholz", 0.0)
            else:
                # oben = zur Kuppe hin, so steht der Schaedel fuer den Betrachter aufrecht
                ox, oz = (-x / radius, -z / radius) if radius > 0.05 else (0.0, -1.0)
                hoch, quer = du * ox + dw * oz, du * oz - dw * ox
                kalotte = np.hypot(quer, hoch - 0.8 * PX) < 4.0 * PX
                kiefer = (np.abs(quer) < 2.2 * PX) & (hoch < -1.5 * PX) & (hoch > -4.8 * PX)
                t.setzen((np.hypot(quer, hoch - 0.8 * PX) < 5.0 * PX) | ((np.abs(quer) < 3.2 * PX) & (hoch < 0) & (hoch > -5.8 * PX)), "Altholz", 0.8)
                t.setzen(kalotte | kiefer, "Wachsleinen", 1.0 + ton)
                t.setzen((np.abs(np.abs(quer) - 1.7 * PX) < 1.0 * PX) & (np.abs(hoch) < 1.0 * PX), "Altholz", 0.0)
                t.setzen((np.abs(quer) < 0.6 * PX) & (hoch < -1.4 * PX) & (hoch > -2.6 * PX), "Altholz", 0.0)
                t.setzen(kiefer & (hoch < -3.4 * PX) & (np.mod(quer, 2 * PX) < PX), "Altholz", 1.0)

    maler = {"schutt": schutt, "bein": M.knochen(2.6), "knochen": M.schaedel(2.9), "hoehle": M.hoehle}
    return n, maler


# ======================================================================================================= Schaedelgruppe
def schaedelgruppe():
    n = Netz()
    n.gruppe("bones")
    F.knochen(n, (-0.27, 0.032, 0.09), (0.22, 0.032, 0.30), 0.021, "bein", "kn", daten=1)
    F.knochen(n, (-0.23, 0.068, 0.31), (0.25, 0.068, 0.10), 0.021, "bein", "kn", daten=2)
    n.gruppe("skulls")
    s = 1.3
    F.schaedel(n, lage(-0.118, 0.0, -0.01, gier=15), daten=1, massstab=s)
    F.schaedel(n, lage(0.118, 0.0, -0.02, gier=-12), daten=2, massstab=s)
    F.schaedel(n, lage(0.004, 0.225, -0.045, gier=3, nick=7, roll=-6), daten=3, massstab=s)
    # einer liegt auf der Seite
    F.schaedel(n, lage(0.33, 0.104, 0.05, gier=-38, roll=82) @ lage(0, -0.135, 0), daten=4, massstab=s * 0.95,
               kiefer=False)
    maler = {"bein": M.knochen(2.4), "knochen": M.schaedel(2.9), "hoehle": M.hoehle}
    return n, maler


STUECKE = {"sarkophag_zu": sarkophag_zu, "sarkophag_offen": sarkophag_offen, "altar": altar,
           "sargstapel": sargstapel, "kohlebecken": kohlebecken, "statue": statue,
           "knochenhaufen": knochenhaufen, "schaedelgruppe": schaedelgruppe}


def bauen(name, ordner, schattiert=True, exportieren=True):
    netz, maler = STUECKE[name]()
    return PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, exportieren=exportieren, max_farben=32)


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
