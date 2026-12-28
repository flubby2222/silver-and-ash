"""Zusatzstuecke zu Gorms Halle, Runde 3 (#1585), alle unter 400 Dreiecken; Geometrie und Maler der abgenommenen Stuecke.

  einsturz_fuss, einsturz_kopf, einsturz_niedrig   eingestuerzte Stelle (tools/models/wall_tiles.py, #1517), verdeckte Brocken weg
  graeber_unten, _zu, _offen, _offen_b, _oben       Grabfaecher (ebenso): geschlossene Faecher sind eine vorgesetzte Platte statt
                                                   einer Tasche, Werkstein je Spalte ein Stueck statt drei
  kugelkette                                       Kerkerkette aus Props-Paket 3 (#1473), Runde 1, Glieder dreikantig
  gebein                                           Knochen und ein Schaedel fuer den Wandfuss
  truemmer_wand, truemmer_ecke                     Bruchsteine am Wandfuss und in der Ecke, hoechstens 0,75 m und 1,5 m weit
  flammen_*                                        stehende Flammen fuer die Bilder (Form und Farben #1419 und #1524), Teil "coals"

Aufruf aus der Wurzel des Repositorys (Namen nach -- sind wahlfrei):
    blender -b -t 2 --python-exit-code 1 --python tools/models/gorms_halle/stuecke_bauen.py -- [name ...]
"""
import importlib.util
import itertools
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", ".."))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import wall_tiles as W  # noqa: E402
from pillar_kit import WALL_FILES  # noqa: E402

KB, PB, PF, PM, R1, S, PX = W.KB, W.PB, W.PF, W.PM, W.R1, W.S, W.PX
_spec = importlib.util.spec_from_file_location("kette", os.path.join(HIER, "kettenwand_bauen.py"))
K = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(K)
PROPS = K.R1

ZIEL = os.path.normpath(os.path.join(HIER, "..", "..", "..", "tmp", "gorms_halle"))
PALETTE = dict(W.BEIWERK, Stein=[list(c) for c in W.stein_row()])
GOLD = {"Tiefe": [[38, 21, 13]], "Gold": [[38, 21, 13], [74, 44, 23], [111, 70, 31], [149, 100, 39], [188, 135, 45], [214, 170, 64], [227, 202, 111],
                 [238, 228, 160]]}


def wand():
    return KB.wandkachel(os.path.join(W.TEXTURES, WALL_FILES["d"]), PALETTE["Stein"])


def ohne_brocken(modul, bauer, weg):
    """Das Stueck ohne die Brocken, deren Nummer (daten) in weg steht: sie liegen verdeckt hinter der Halde."""
    echt = modul.brocken
    modul.brocken = lambda n, *a, **kw: None if kw.get("daten") in weg else echt(n, *a, **kw)
    try:
        k, maler, _ = bauer(wand())
    finally:
        modul.brocken = echt
    return k, maler


# ------------------------------------------------------------------------------------------------------------- Grabfaecher
OFFEN = ("leer", "gebein", "schaedel", "bruch")


def graeber(unten, oben, reihen, inhalte, sockel=True, kreuz=False):
    k = KB.Kachel()
    offen = [(i, sp) for i in range(len(reihen)) for sp in (0, 1) if inhalte[i][sp] in OFFEN]
    k.platte("wand", (-1.0, unten, 1.0, oben),
             [KB.Tasche(KB.rechteck(W.SPALTEN[sp][0], reihen[i], W.SPALTEN[sp][1], reihen[i] + W.FH), 0.375) for i, sp in offen])
    maler = W.basis(k, wand())
    maler.update({"laib": W.nischenlaib(0.375), "grund": W.nischengrund()})
    for y0 in ([reihen[0] - 0.125] if sockel else []) + [y + W.FH for y in reihen]:
        W.quader(k, -0.9375, 0.9375, y0, y0 + 0.125, -S, S / 2, "werk")
    for x0, x1 in ((-0.9375, -0.875), (0.875, 0.9375), (-0.125, 0.125)):
        W.quader(k, x0, x1, reihen[0], reihen[-1] + W.FH, -S, S / 4, "werk")
    for i, y0 in enumerate(reihen):
        for sp, (x0, x1) in enumerate(W.SPALTEN):
            art, name = inhalte[i][sp], "platte%d_%d" % (i, sp)
            if (i, sp) in offen:
                if art != "leer":
                    W.fach(k, maler, sp, y0, art, name)
                continue
            W.quader(k, x0, x1, y0, y0 + W.FH, -S, 0.012, name)
            maler[name] = R1.platte_maler((x0 + x1) / 2, y0 + W.FH / 2, x1 - x0, W.FH, art)
    if kreuz:
        W.quader(k, -0.018, 0.018, 1.06, 1.30, -0.01, S / 2, "werk", daten=1)
        W.quader(k, -0.07, 0.07, 1.19, 1.225, -0.01, S / 2, "werk", daten=1)
    return k, maler


# ------------------------------------------------------------------------------------------------------------- lose Stuecke
def kugelkette():
    """Kugel, sechs Glieder in einer Schlinge, offene Fessel: Masse der Kerkerkette, Eisen dreikantig, Kugel achteckig."""
    n = PROPS.Netz()
    n.gruppe("body")
    n.drehkoerper([(0.0, 0.0), (0.10, 0.03), (0.155, 0.12), (0.145, 0.215), (0.09, 0.285), (0.0, 0.31)], 8,
                  PF.lage(-0.46, 0.0, -0.1) if hasattr(PF, "lage") else PB.lage(-0.46, 0.0, -0.1), "kugel", "kugel", glatt=True, start=-90)
    K.dreikant(n, PB.lage(-0.37, 0.27, -0.08, gier=20, roll=-38), kreis(0.035, 5), kreis(0.068, 5), 0.034, "eisen", "oese")
    zug = [(-0.31, 0.20, -0.06), (-0.27, 0.035, 0.03), (-0.15, 0.02, 0.15), (0.0, 0.02, 0.21), (0.15, 0.02, 0.16), (0.26, 0.02, 0.05),
           (0.33, 0.02, -0.08)]
    for i, (a, b) in enumerate(zip(zug, zug[1:])):
        a, b = Vector(a), Vector(b)
        u = (b - a).normalized()
        if i % 2:                                                            # flach liegendes Glied: Rahmen
            m = PF.basis((a + b) / 2, u, Vector((0, 1, 0)).cross(u))
            L, w = (b - a).length / 2 + 0.03, 0.045
            um = lambda e: [(-L - e, 0), (-L * 0.6, -w - e), (L * 0.6, -w - e), (L + e, 0), (L * 0.6, w + e), (-L * 0.6, w + e)]  # noqa: E731
            K.dreikant(n, m, um(-0.012), um(0.018), 0.030, "eisen", "glied")
        else:                                                                # hochkant stehendes: Stab
            K.stab(n, a - u * 0.02, b + u * 0.02, 0.032, 0.075, "steg")
    K.fessel(n, PB.lage(0.44, 0.035, -0.17, gier=60) @ Matrix.Rotation(math.radians(90), 4, "X"), 0.10, 0.062, 0.042, 70, "ff", 5)

    def kugel(t):
        PROPS.eisen(1.8, 0.5)(t)
        t.setzen(np.abs(t.y - 0.155) < 1.5 * PX, "Eisen", 0.6)
        t.setzen((t.ny > 0.45) & (t.rauschen(30.0, 8) > -0.3), "Eisen", 4.4)

    def glieder(t):
        PROPS.eisen(2.2)(t)
        t.setzen(t.ny > 0.55, "Eisen", 3.8)
    return n, {"kugel": kugel, "eisen": glieder, "fessel": PROPS.eisen(2.8, 0.3)}, PROPS.PALETTE


def kreis(r, n):
    return [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def gebein():
    """Abgenagtes am Wandfuss: ein Schaedel, sechs lange Knochen, zwei davon gekreuzt uebereinander."""
    n = PROPS.Netz()
    n.gruppe("body")
    PF.kleinschaedel(n, PB.lage(-0.14, 0.0, 0.05, gier=-24, roll=8), massstab=1.15)
    PF.kleinschaedel(n, PB.lage(0.27, 0.05, -0.12, gier=40, roll=70), massstab=1.05, daten=1)
    for a, b, r in (((-0.42, 0.026, 0.10), (0.02, 0.026, 0.26), 0.024), ((-0.05, 0.026, -0.10), (0.40, 0.026, 0.12), 0.026),
                    ((0.10, 0.072, 0.20), (0.22, 0.072, -0.16), 0.022), ((-0.36, 0.022, -0.14), (-0.05, 0.022, -0.22), 0.020),
                    ((0.34, 0.022, 0.24), (0.55, 0.022, 0.05), 0.020)):
        PF.knochen(n, a, b, r, "knochen", "kn", seg=3)
    return n, {"kleinkopf": PM.kleinschaedel(), "knochen": PM.knochen(2.9)}, PROPS.PALETTE


def truemmer(steine):
    """Bruchsteine der Wand, wie sie unter dem Einsturz liegen: (x, z, Breite, Hoehe, Tiefe, Unterkante, Drehung)."""
    n = PROPS.Netz()
    n.gruppe("body")
    for i, (x, z, b, h, t, y, gier) in enumerate(steine):
        R1.brocken(n, (x, y + h * 0.42, z), (b, h, t), 300 + i, "fels", daten=i, drehung=(gier, (i % 3 - 1) * 7, (i % 4 - 1.5) * 6))

    def fels(t):
        s = 9.4 + (PM.zufall(t.daten) - 0.5) * 3.4 + 1.6 * (t.ny > 0.5) - 2.2 * (t.ny < -0.3)
        s += 0.9 * (t.rauschen(15.0, 17) > 0.3) - 1.2 * (t.rauschen(12.0, 18) > 0.35)
        t.setzen(None, "Stein", s)
    return n, {"fels": fels}, dict(PALETTE, Stein=[tuple(c) for c in PALETTE["Stein"]])


WANDFUSS = [(-0.62, 0.22, 0.34, 0.24, 0.30, 0, 14), (-0.22, 0.20, 0.42, 0.30, 0.34, 0, -8), (0.24, 0.24, 0.36, 0.22, 0.32, 0, 22),
            (0.66, 0.18, 0.26, 0.18, 0.24, 0, -30), (-0.42, 0.17, 0.30, 0.22, 0.24, 0.20, 35), (0.02, 0.16, 0.28, 0.20, 0.24, 0.22, -20),
            (-0.44, 0.56, 0.17, 0.12, 0.15, 0, 40), (0.06, 0.58, 0.20, 0.13, 0.17, 0, 10), (0.50, 0.52, 0.13, 0.09, 0.12, 0, 60),
            (0.92, 0.40, 0.14, 0.10, 0.12, 0, 25), (-0.90, 0.38, 0.12, 0.09, 0.11, 0, 5)]
# Ecke im Ursprung, Waende bei x = 0 und z = 0, der Haufen liegt in +x, +z
ECKE = [(0.24, 0.24, 0.46, 0.34, 0.44, 0, 12), (0.66, 0.22, 0.38, 0.28, 0.36, 0, -16), (0.22, 0.68, 0.36, 0.26, 0.40, 0, 30),
        (0.60, 0.60, 0.30, 0.20, 0.28, 0, 45), (0.34, 0.26, 0.36, 0.26, 0.32, 0.28, 50), (0.24, 0.54, 0.26, 0.20, 0.24, 0.22, 10),
        (0.22, 0.22, 0.24, 0.20, 0.22, 0.52, -25), (1.06, 0.20, 0.22, 0.16, 0.24, 0, 20), (0.20, 1.10, 0.24, 0.17, 0.20, 0, -35),
        (0.92, 0.48, 0.14, 0.10, 0.13, 0, 70), (0.50, 0.94, 0.16, 0.11, 0.14, 0, 5), (1.42, 0.26, 0.13, 0.09, 0.12, 0, 33)]


# ------------------------------------------------------------------------------------------------------------- Flammen
def flammen(orte):
    """Je Ort (x, y, z, Hoehe) eine Flamme: Spindel, Kern hell, Rand und Spitze dunkler, unbeleuchtet."""
    n = PROPS.Netz()
    n.gruppe("coals")
    for i, (x, y, z, h) in enumerate(orte):
        f = h / 0.121
        n.drehkoerper([(0.0, 0.0), (0.024 * f, 0.022 * f), (0.030 * f, 0.040 * f), (0.013 * f, 0.082 * f), (0.0, h)], 4,
                      PB.lage(x, y, z, gier=20 + 37 * i, roll=(-4, 5, 0)[i % 3]), "flamme%d" % i, "flamme%d" % i)

    def maler(fuss, h, x, z):
        def m(t):
            v = (t.y - fuss) / h
            r = np.hypot(t.x - x, t.z - z) / (0.030 * h / 0.121)
            s = np.full(t.n, 7.0)
            s[v > 0.34] = 6.0
            s[v > 0.56] = 5.0
            s[v > 0.80] = 3.0
            s[(v < 0.60) & (r > 0.80)] = 4.0
            s[(v < 0.12)] = 5.0
            t.setzen(None, "Gold", s)
        return m
    return n, {"flamme%d" % i: maler(y, h, x, z) for i, (x, y, z, h) in enumerate(orte)}, GOLD


GRUPPE = [(-0.031, 0.40, -0.035, 0.125), (0.078, 0.295, -0.058, 0.115), (-0.124, 0.215, 0.046, 0.11), (0.221, 0.232, 0.084, 0.115)]
NISCHE = [(-0.198, 0.272, 0.10, 0.125), (-0.078, 0.162, 0.07, 0.115), (0.032, 0.232, 0.12, 0.12)]     # die zwei Stummel sind aus
BECKEN = [(0.08, 1.02, -0.03, 0.34), (-0.10, 1.00, 0.08, 0.24), (0.0, 1.00, -0.13, 0.28)]

KACHELN = {
    "einsturz_fuss": lambda: ohne_brocken(W, W.einsturz_unten, (3, 7, 12)),
    "einsturz_kopf": lambda: ohne_brocken(W, W.einsturz_oben, ()),
    "einsturz_niedrig": lambda: ohne_brocken(R1, R1.einsturz, (3, 6, 10, 11)),
    "graeber_unten": lambda: graeber(0.0, 1.9375, (0.5, 1.0, 1.5), (("kreuz", "zeichen"), ("gebein", "glatt"), ("zeichen", "kreuz")), kreuz=True),
    "graeber_offen": lambda: graeber(0.0, 1.9375, (0.5, 1.0, 1.5), (("zeichen", "leer"), ("glatt", "bruch"), ("leer", "zeichen"))),
    "graeber_zu": lambda: graeber(0.0, 1.9375, (0.5, 1.0, 1.5), (("glatt", "kreuz"), ("kreuz", "zeichen"), ("zeichen", "glatt")), kreuz=True),
    "graeber_offen_b": lambda: graeber(0.0, 1.9375, (0.5, 1.0, 1.5), (("leer", "glatt"), ("zeichen", "leer"), ("bruch", "kreuz"))),
    "graeber_oben": lambda: graeber(1.9375, 3.0625, (2.0, 2.5), (("zeichen", "schaedel"), ("kreuz", "glatt")), sockel=False),
}
LOSE = {
    "kugelkette": kugelkette, "gebein": gebein, "truemmer_wand": lambda: truemmer(WANDFUSS),
    "truemmer_ecke": lambda: truemmer(ECKE), "flammen_gruppe": lambda: flammen(GRUPPE), "flammen_nische": lambda: flammen(NISCHE),
    "flammen_becken": lambda: flammen(BECKEN), "flammen_staender": lambda: flammen(STAENDER),
}
STAENDER = [(-0.177, 0.955, 0.0, 0.115), (0.0, 1.048, 0.0, 0.125), (0.175, 0.988, 0.0, 0.115)]


def main():
    namen = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [*KACHELN, *LOSE]
    for name in namen:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        PF._nummer = itertools.count()
        if name in KACHELN:
            z = KB.bauen(*(lambda k, m: (k, name, PALETTE, m, ZIEL))(*KACHELN[name]()))
        else:
            netz, maler, palette = LOSE[name]()
            z = PB.bauen(netz, name, palette, maler, ZIEL, **({"schattiert": False, "boden": False} if name.startswith("flammen") else {}))
        print("Modell: %-18s %4d Dreiecke, Atlas %s, %d Farben, Masse %s" % (name, z["dreiecke"], z["atlas"], z["farben"], z["masse"]))


if __name__ == "__main__":
    main()
