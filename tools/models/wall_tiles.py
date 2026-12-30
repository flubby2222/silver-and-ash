"""Wand-Kacheln mit echter Tiefe (Issue #1543): die hohen Module und die zwei niedrigen Gangstuecke als Modelle des
Spiels. Uebernommen aus den abgenommenen Probestuecken design/proben/grafik/modell-kacheln-1517/ (Runde 2, im Gang dazu
Wandgrab und Einsturz aus Runde 1); Geometrie und Maler unveraendert, nur ohne Ansatzpunkte fuer Flammen (keine Kachel
bringt ein Licht mit). Ausnahme "gargoyle": seit Issue #1810 die Betende (siehe dort).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python tools/models/wall_tiles.py -- [--nur name,...]
Danach: python tools/models/checksums.py

Je Modul nach assets/models/: wall_tile_<name>.glb (Geometrie mit der Textur der Wand a), wall_tile_<name>.png und
wall_tile_<name>_b/_c/_d.png (dieselbe Atlas-Aufteilung auf den Waenden b, c, d). Die Geometrie haengt nicht an der
Wandvariante, deshalb liegt sie nur einmal im Repository; das Spiel tauscht die Textur. Ein Lauf ohne --nur schreibt
auch wall_tiles_sources.sha256.

Jedes Modul hat seinen Ursprung am Boden der Wandmitte (x seitlich, y oben, z aus der Wand) und liegt mit seiner
Geometrie auf seiner wirklichen Hoehe. Gestapelte Module schliessen ohne Luecke aneinander an; die Vorderflaechen tragen
die Wandkachel in Weltphase. Welche Module uebereinander stehen, weiss das Spiel (WallTileShape in Core).
"""
import itertools
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import kachel_bausteine as KB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as PF  # noqa: E402
import prop_maler as PM  # noqa: E402
import wall_tile_shapes as R1  # noqa: E402
from pillar_kit import OUT_DIR, TOOLS, WALL_FILES, stein_row, write_sources  # noqa: E402

PX, S = R1.PX, R1.S
vieleck, lage = R1.vieleck_prisma, R1.lage
SOURCES = os.path.join(TOOLS, "wall_tiles_sources.sha256")
TEXTURES = os.path.join(os.path.dirname(OUT_DIR), "textures")

# Die Reihen ausser Stein, mit denen Beiwerk gemalt ist (Prop-Palette, design/proben/grafik/props-paket1-1399).
BEIWERK = {
    "Altholz": [[22, 17, 16], [37, 29, 23], [53, 42, 31], [71, 57, 40], [91, 74, 51], [113, 94, 65], [134, 118, 90],
                [157, 143, 114]],
    "Rusteisen": [[20, 19, 22], [34, 32, 35], [50, 47, 49], [69, 64, 63], [92, 85, 80], [119, 111, 102], [148, 140, 128]],
    "Rost": [[49, 32, 26], [72, 46, 32], [94, 62, 40]],
    "Ton": [[42, 30, 28], [63, 46, 39], [87, 66, 51], [112, 89, 66], [132, 113, 91], [155, 138, 115], [178, 165, 142]],
    "Wachsleinen": [[84, 74, 60], [115, 103, 82], [146, 133, 106], [176, 163, 131], [204, 192, 158], [224, 215, 185]],
    "Tiefe": [[16, 11, 20]],
}


def brocken(n, c, gr, seed, tag, daten=0, drehung=(0, 0, 0)):
    """Bruchstein aus den Formen; nach hinten und (in Bodennaehe) nach unten zeigende Dreiecke ohne Atlasplatz."""
    ab = len(n.flaechen)
    R1.brocken(n, c, gr, seed, tag, daten=daten, drehung=drehung)
    for f in n.flaechen[ab:]:
        a_, b_, c_ = f["pts"]
        nv = (b_ - a_).cross(c_ - a_).normalized()
        if nv.z < -0.3 or (nv.y < -0.6 and c[1] < 0.3):
            f["feld"], f["uv"] = PB.flach("Stein", 3), None


def quader(n, x0, x1, y0, y1, z0, z1, tag, daten=0):
    """Wie in Runde 1, aber ohne Atlasplatz fuer die Rueckseite: Von hinten sieht niemand ein Wandstueck, und die
    grossen Module passen sonst nicht in 256 x 512."""
    PF.block(n, x0, x1, y0, y1, z0, z1, tag, "q", daten=daten, verdeckt=("-z",), ersatz=("Stein", 4))


R1.quader = quader                                   # auch die Liegefigur und das niedrige Wandgrab sparen so
werkstein, nischenlaib, nischengrund, bogen, linie = R1.werkstein, R1.nischenlaib, R1.nischengrund, R1.bogen, R1.linienabstand


# ====================================================================================================== Formteile
def leiste(k, p, q, breit, z0, z1, tag, daten=0):
    """Gerade Steinleiste von p nach q in der Wandebene."""
    p, q = np.array(p, float), np.array(q, float)
    n = np.array((-(q - p)[1], (q - p)[0])) / np.linalg.norm(q - p) * breit / 2
    vieleck(k, [tuple(p - n), tuple(q - n), tuple(q + n), tuple(p + n)], z0, z1, tag, daten)


def kreuzblume(k, y, z=0.0, gross=1.0):
    g = gross
    quader(k, -0.035 * g, 0.035 * g, y - 0.06 * g, y + 0.20 * g, z - S / 2, z + S / 2, "werk", daten=1)
    quader(k, -0.11 * g, 0.11 * g, y + 0.07 * g, y + 0.125 * g, z - S / 2, z + S * 0.7, "werk", daten=1)
    vieleck(k, [(-0.07 * g, y + 0.0), (0.07 * g, y + 0.0), (0.0, y + 0.07 * g)], z - S / 2, z + S * 0.8, "werk", daten=1)


def wimperg(k, halb, y_fuss, y_spitze, breit=0.09, krabben=4, z=S):
    """Spitzgiebel aus zwei Leisten mit Krabben und Kreuzblume."""
    for s in (-1, 1):
        leiste(k, (s * halb, y_fuss), (s * 0.02, y_spitze), breit, -S, z + s * 0.002, "werk", daten=1)
        for i in range(1, krabben + 1):
            f = i / (krabben + 1)
            x, y = s * halb * (1 - f), y_fuss + (y_spitze - y_fuss) * f
            vieleck(k, [(x + s * 0.01, y + 0.01), (x + s * 0.095, y + 0.035), (x + s * 0.04, y + 0.11)][::s],
                    -S / 2, z * 0.8, "werk", daten=1)
    kreuzblume(k, y_spitze + 0.02, z=z - S / 2)


def fiale(k, x, y0, y1, breit=0.10):
    quader(k, x - breit / 2, x + breit / 2, y0, y1, -S, S, "werk", daten=1)
    quader(k, x - breit * 0.75, x + breit * 0.75, y1, y1 + 0.05, -S, S * 1.3, "werk", daten=1)
    vieleck(k, [(x - breit / 2, y1 + 0.05), (x + breit / 2, y1 + 0.05), (x, y1 + 0.32)], -S, S, "werk", daten=1)


def spitznische(cx, a, y_sohle, ys, c, n):
    """Umriss einer spitzbogigen Nische gegen den Uhrzeigersinn (rechter Fuss zuerst)."""
    return [(cx + a, y_sohle)] + [(cx + x, y) for x, y in bogen(a, ys, c, n)] + [(cx - a, y_sohle)]


def keilsteine(k, maler, a, ys, c, br, n, z=S / 2, cx=0.0, tag="bogen"):
    innen = [(cx + x, y) for x, y in bogen(a, ys, c, n)]
    aussen = [(cx + x, y) for x, y in bogen(a + br, ys, c, n)]
    for i in range(len(innen) - 1):
        vieleck(k, [innen[i], aussen[i], aussen[i + 1], innen[i + 1]], -S / 2, z, tag, daten=i)
    maler[tag] = R1.keilstein_maler(innen, aussen, ys)


def im_spitzbogen(x, y, cx, y_sohle, halb, ys, plus=0.0):
    """Maske: gleichseitiger Spitzbogen (Spannweite 2*halb), um plus vergroessert."""
    R = 2 * halb + plus
    unten = (y >= y_sohle - plus) & (np.abs(x - cx) <= halb + plus)
    bog = (np.hypot(x - (cx - halb), y - ys) <= R) & (np.hypot(x - (cx + halb), y - ys) <= R)
    return unten & ((y <= ys) | bog)


def basis(k, wand):
    return R1.basis_maler(k, wand)


# ====================================================================================================== Grabfaecher
SPALTEN = [(-0.875, -0.125), (0.125, 0.875)]
FH = 0.375


def fach(k, maler, sp, y0, inhalt, name):
    x0, x1 = SPALTEN[sp]
    y1 = y0 + FH
    if inhalt in ("kreuz", "zeichen", "glatt"):
        quader(k, x0, x1, y0, y1, -2.5 * S, -S, name)
        maler[name] = R1.platte_maler((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0, inhalt)
    elif inhalt == "leib":
        zc, ringe = -0.21, []
        for dx, ry, rz, hoch in ((0.03, 0.035, 0.040, 0.05), (0.08, 0.085, 0.085, 0.085), (0.15, 0.060, 0.060, 0.062),
                                 (0.23, 0.110, 0.120, 0.11), (0.40, 0.085, 0.100, 0.085), (0.56, 0.065, 0.080, 0.065),
                                 (0.70, 0.030, 0.045, 0.040)):
            ringe.append([(x0 + dx, y0 + max(hoch + ry * math.sin(a), 0.004), zc + rz * math.cos(a))
                          for a in np.linspace(0, 2 * math.pi, 7, endpoint=False) - math.pi / 2])
        PF.loft(k, ringe, "tuch", "leib")
    elif inhalt == "gebein":
        PF.kleinschaedel(k, lage(x0 + 0.17, y0, -0.15, gier=18), massstab=1.0)
        PF.knochen(k, (x0 + 0.27, y0 + 0.021, -0.10), (x0 + 0.70, y0 + 0.021, -0.19), 0.022, "knochen", "kn")
        PF.knochen(k, (x0 + 0.33, y0 + 0.019, -0.24), (x0 + 0.68, y0 + 0.032, -0.12), 0.020, "knochen", "kn")
    elif inhalt == "schaedel":
        for i, (dx, gier) in enumerate(((0.16, 24), (0.38, -8), (0.59, -28))):
            PF.kleinschaedel(k, lage(x0 + dx, y0, -0.15 - 0.03 * (i % 2), gier=gier), massstab=1.05, daten=i)
    elif inhalt == "bruch":
        vieleck(k, [(x0, y0), (x0 + 0.34, y0), (x0 + 0.44, y0 + 0.16), (x0 + 0.40, y0 + 0.22), (x0 + 0.52, y1), (x0, y1)],
                -2.5 * S, -S, name)
        vieleck(k, [(x0 + 0.52, y1), (x0 + 0.62, y0 + 0.24), (x1, y0 + 0.28), (x1, y1)], -2.5 * S, -S, name)
        maler[name] = R1.platte_maler((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0, "glatt")
        brocken(k, (x0 + 0.58, y0 + 0.035, -0.06), (0.17, 0.08, 0.08), 5, name, drehung=(14, 0, 8))
        PF.knochen(k, (x0 + 0.60, y0 + 0.024, -0.34), (x0 + 0.66, y0 + 0.040, -0.19), 0.025, "knochen", "kn")
    elif inhalt == "lampe":
        k.drehkoerper([(0.0, 0.0), (0.05, 0.0), (0.085, 0.035), (0.06, 0.065), (0.022, 0.072), (0.0, 0.06)], 8,
                      lage(x0 + 0.52, y0, -0.12), "ton", PF.neu("lampe"))
        PF.knochen(k, (x0 + 0.10, y0 + 0.013, -0.28), (x0 + 0.32, y0 + 0.013, -0.20), 0.014, "knochen", "kn")


def faecher(wand, unten, oben, reihen, inhalte, sockelgesims):
    D = 0.375
    k = KB.Kachel()
    k.platte("wand", (-1.0, unten, 1.0, oben),
             [KB.Tasche(KB.rechteck(x0, y0, x1, y0 + FH), D) for y0 in reihen for x0, x1 in SPALTEN])
    maler = basis(k, wand)
    maler.update({"laib": nischenlaib(D), "grund": nischengrund()})
    gesimse = ([reihen[0] - 0.125] if sockelgesims else []) + [y0 + FH for y0 in reihen]
    for y0 in gesimse:
        quader(k, -0.9375, 0.9375, y0, y0 + 0.125, -S, S / 2, "werk")
    for i, y0 in enumerate(reihen):
        for x0, x1 in ((-0.9375, -0.875), (0.875, 0.9375), (-0.125, 0.125)):
            quader(k, x0, x1, y0, y0 + FH, -S, S / 4, "werk")
        for sp in (0, 1):
            fach(k, maler, sp, y0, inhalte[i][sp], "platte%d_%d" % (i, sp))
    return k, maler, None


def faecher_unten(wand):
    k, maler, anker = faecher(wand, 0.0, 1.9375, (0.5, 1.0, 1.5),
                              (("kreuz", "leib"), ("gebein", "bruch"), ("lampe", "zeichen")), True)
    quader(k, -0.018, 0.018, 1.06, 1.30, -0.01, S / 2, "werk", daten=1)
    quader(k, -0.07, 0.07, 1.19, 1.225, -0.01, S / 2, "werk", daten=1)
    return k, maler, anker


def faecher_mitte(wand):
    return faecher(wand, 1.9375, 3.9375, (2.0, 2.5, 3.0, 3.5),
                   (("zeichen", "glatt"), ("schaedel", "kreuz"), ("glatt", "leer"), ("kreuz", "zeichen")), False)


def bekroenung(wand, unten, oben, sohle, ys, a, c, giebel_fuss, giebel_spitze, gesims, massstab):
    D = 0.3125
    k = KB.Kachel()
    k.platte("wand", (-1.0, unten, 1.0, oben), [KB.Tasche(spitznische(0.0, a, sohle, ys, c, 4), D)])
    maler = basis(k, wand)
    maler.update({"laib": nischenlaib(D, 8.0, 9.6), "grund": nischengrund(1.2)})
    keilsteine(k, maler, a, ys, c, 0.075, 4)
    quader(k, -a - 0.1, a + 0.1, sohle - 0.0625, sohle, -S, S, "werk")
    if gesims:
        quader(k, -0.9375, 0.9375, gesims, gesims + 0.125, -S, S * 1.5, "werk")
    wimperg(k, 0.875, giebel_fuss, giebel_spitze, krabben=3)
    for s in (-1, 1):
        fiale(k, s * 0.90, giebel_fuss - 0.01, giebel_fuss + (0.40 if gesims else 0.25))
    PF.kleinschaedel(k, lage(0.0, sohle, -0.13, gier=-8), massstab=massstab)
    return k, maler, None


def faecher_krone(wand):
    return bekroenung(wand, 3.9375, 5.25, 4.25, 4.45, 0.25, 0.08, 4.125, 5.03, 4.0, 1.6)


def faecher_krone_gang(wand):
    return bekroenung(wand, 1.9375, 3.0, 2.125, 2.3125, 0.1875, 0.06, 2.0, 2.76, None, 1.25)


# ====================================================================================================== Wandgrab hoch
GA, GYS, GC, GBR, GD, TEIL = 0.75, 3.125, 0.75, 0.15625, 0.4375, 2.625


def grab_rueck(t):
    """Rueckwand beider Module: vermauertes Blendmasswerk, zwei Lanzetten bis zum Boden der Nische und ein Vierpass."""
    nischengrund(3.0)(t)
    x, y = t.x, t.y
    for cx in (-0.36, 0.36):
        innen = im_spitzbogen(x, y, cx, 0.5, 0.29, 3.20, -0.4 * PX)
        t.stufe[innen] -= 1.2
        t.setzen(im_spitzbogen(x, y, cx, 0.5, 0.29, 3.20, 2.2 * PX) & ~innen, "Stein", 8.4)
    r = np.hypot(x, y - 3.90)
    t.setzen((r < 0.27) & (r > 0.27 - 2.4 * PX), "Stein", 9.4)
    pass4 = np.zeros(t.n, bool)
    for dx, dy in ((0.10, 0), (-0.10, 0), (0, 0.10), (0, -0.10)):
        pass4 |= np.hypot(x - dx, y - 3.90 - dy) < 0.095
    t.setzen(pass4 & (r < 0.25), "Stein", 1.0)


def wandgrab_unten(wand):
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, TEIL), [KB.Tasche([(-GA, TEIL), (-GA, 0.5), (GA, 0.5), (GA, TEIL)], GD)])
    maler = basis(k, wand)
    maler.update({"laib": nischenlaib(GD, 8.2, 9.0), "grund": grab_rueck})
    for s in (-1, 1):
        x0, x1 = sorted((s * GA, s * (GA + GBR)))
        quader(k, x0, x1, 0.0, TEIL, -S, S / 2, "werk")
        quader(k, x0 + 0.04, x1 - 0.04, 0.625, TEIL, -S, S * 1.25, "werk", daten=1)      # Dienst
        quader(k, x0 - S / 4, x1 + S / 4, 0.5, 0.625, -S, S * 1.6, "werk")
    quader(k, -0.75, 0.75, 0.0, 0.5, -GD, S / 2, "tumba")
    quader(k, -0.78125, 0.78125, 0.5, 0.625, -GD, S, "deckel")

    def tumba(t):
        PM.stein(10.6, kante=True)(t)
        vorn = t.nz > 0.5
        for cx in (-0.48, 0.0, 0.48):
            innen = PM.spitzbogen(t.x, t.y, cx, 0.08, 0.30, 0.28)
            rand = PM.spitzbogen(t.x, t.y, cx, 0.08, 0.30, 0.28, plus=2 * PX)
            t.setzen(vorn & rand & ~innen, "Stein", 13.0)
            t.setzen(vorn & innen, "Stein", 6.0)
            kreuz = ((np.abs(t.x - cx) < 1.1 * PX) & (np.abs(t.y - 0.25) < 0.1)) | \
                    ((np.abs(t.x - cx) < 0.055) & (np.abs(t.y - 0.28) < 1.1 * PX))
            t.setzen(vorn & kreuz, "Stein", 10.6)

    maler["tumba"] = tumba
    maler["deckel"] = werkstein(10.2, 0.0)
    quader(k, -0.065, 0.065, 1.30, 2.34, -GD, -GD + S * 1.5, "relief")
    quader(k, -0.27, 0.27, 1.92, 2.05, -GD, -GD + S * 1.5, "relief")
    maler["relief"] = werkstein(11.0, 0)
    return k, maler, None


def wandgrab_oben(wand):
    k = KB.Kachel()
    loch = spitznische(0.0, GA, TEIL, GYS, GC, 8)
    k.platte("wand", (-1.0, TEIL, 1.0, 5.25), [KB.Tasche(loch, GD)])
    maler = basis(k, wand)
    maler.update({"laib": nischenlaib(GD, 8.2, 9.0), "eisen": PM.eisen(3.4)})

    maler["grund"] = grab_rueck
    keilsteine(k, maler, GA, GYS, GC, GBR, 8, z=S)
    for s in (-1, 1):
        x0, x1 = sorted((s * GA, s * (GA + GBR)))
        quader(k, x0, x1, TEIL, GYS - S, -S, S / 2, "werk")
        quader(k, x0 + 0.04, x1 - 0.04, TEIL, GYS - S, -S, S * 1.25, "werk", daten=1)
        quader(k, x0 - S / 4, x1 + S / 4, GYS - 0.125, GYS, -S, S * 1.7, "werk")        # Kaempfer
        fiale(k, s * 0.935, GYS, 4.05, breit=0.105)
    wimperg(k, 0.9375, 3.625, 5.02, breit=0.10, krabben=5, z=S * 1.4)
    # haengende Ampel an einer Kette, ohne Flamme
    quader(k, -0.014, 0.014, 3.50, 4.42, -0.21, -0.182, "eisen")
    k.drehkoerper([(0.0, 0.0), (0.04, 0.03), (0.115, 0.13), (0.135, 0.22), (0.085, 0.25), (0.02, 0.33), (0.0, 0.34)], 6,
                  lage(0.0, 3.19, -0.196), "eisen", PF.neu("ampel"))
    return k, maler, None


# ====================================================================================================== Einsturz hoch
RISS_UNTEN = [(-0.625, TEIL), (-0.625, 2.25), (-0.75, 2.25), (-0.75, 1.25), (-0.6875, 1.25), (-0.6875, 0.25),
              (0.6875, 0.25), (0.6875, 0.75), (0.8125, 0.75), (0.8125, 1.5), (0.6875, 1.5), (0.6875, 2.0),
              (0.5625, 2.0), (0.5625, TEIL)]
RISS_OBEN = [(0.5625, TEIL), (0.5625, 3.0), (0.6875, 3.0), (0.6875, 3.5), (0.5625, 3.5), (0.5625, 4.0), (0.6875, 4.0),
             (0.6875, 4.25), (0.4375, 4.25), (0.4375, 4.75), (0.3125, 4.75), (0.3125, 5.0625), (0.1875, 5.0625),
             (0.1875, 4.6875), (0.0625, 4.6875), (0.0625, 4.5), (-0.1875, 4.5), (-0.1875, 4.25), (-0.3125, 4.25),
             (-0.3125, 3.75), (-0.5625, 3.75), (-0.5625, 3.25), (-0.4375, 3.25), (-0.4375, 3.0625), (-0.625, 3.0625),
             (-0.625, TEIL)]


def bruch_maler(k, wand):
    D = 0.4375
    maler = basis(k, wand)
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        d = np.minimum(linie(t.x, t.y, RISS_UNTEN), linie(t.x, t.y, RISS_OBEN))
        r = t.rauschen(18.0, 3)
        t.stufe[(d < 2.6 * PX) & (r > -0.05)] -= 3.0
        t.stufe[(d >= 2.6 * PX) & (d < 6 * PX) & (r > 0.45)] -= 2.0

    def bruch(t):
        tiefe = np.clip(-t.z / D, 0, 1)
        s = 9.6 - 6.0 * tiefe + 2.0 * (t.ny > 0.5) - 2.5 * (t.ny < -0.5)
        s += 2.0 * (t.rauschen(14.0, 11) > 0.2) - 2.0 * (t.rauschen(9.0, 12) > 0.25)
        t.setzen(None, "Stein", s)

    def erde(t):
        s = 0.8 + 0.9 * (t.rauschen(9.0, 14) > 0.3) - 0.7 * (t.rauschen(13.0, 15) > 0.35)
        t.setzen(None, "Altholz", np.clip(s, 0, 7))
        kiesel = t.rauschen(10.0, 16) > 0.55
        t.setzen(kiesel, "Stein", 2.6 + 1.6 * (t.rauschen(10.0, 16) > 0.68))

    def fels(t):
        s = 9.8 + (PM.zufall(t.daten) - 0.5) * 3.6
        s += 1.4 * (t.ny > 0.5) - 2.2 * (t.ny < -0.3)
        s += 0.9 * (t.rauschen(15.0, 17) > 0.3) - 1.2 * (t.rauschen(12.0, 18) > 0.35)
        s -= 3.0 * np.clip(-t.z / D, 0, 1)
        t.setzen(None, "Stein", s)

    maler.update({"wand": front, "bruch": bruch, "erde": erde, "fels": fels,
                  "wurzel": lambda t: t.setzen(None, "Altholz", 2.4 + 1.2 * (t.rauschen(20.0, 19) > 0.1))})
    return maler


def wurzel(k, pts, r):
    k.rohr([Vector(p) for p in pts], [r * (1.0 - 0.6 * i / (len(pts) - 1)) for i in range(len(pts))], 4, "wurzel",
           PF.neu("wurzel"))


def einsturz_unten(wand):
    D = 0.4375
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.0, 1.0, TEIL), [KB.Tasche(RISS_UNTEN, D, "bruch", "erde")])
    maler = bruch_maler(k, wand)
    # Halde: hinten in der Bresche hoch aufgetuermt, vorn auf den Boden ausgelaufen
    haufen = [(-0.45, 0.14, -0.06, 0.40, 0.30, 0.34), (-0.02, 0.15, -0.04, 0.46, 0.32, 0.34),
              (0.43, 0.13, -0.05, 0.40, 0.28, 0.32), (-0.56, 0.42, -0.20, 0.28, 0.28, 0.28),
              (-0.22, 0.44, -0.14, 0.40, 0.30, 0.32), (0.18, 0.40, -0.16, 0.36, 0.28, 0.30),
              (0.55, 0.38, -0.22, 0.28, 0.28, 0.28), (-0.40, 0.68, -0.28, 0.34, 0.26, 0.24),
              (0.00, 0.66, -0.26, 0.36, 0.28, 0.26), (0.36, 0.60, -0.30, 0.30, 0.24, 0.22),
              (-0.20, 0.90, -0.33, 0.30, 0.24, 0.20), (0.14, 0.86, -0.36, 0.26, 0.22, 0.18),
              (-0.55, 0.80, -0.35, 0.22, 0.26, 0.18), (-0.04, 1.10, -0.38, 0.24, 0.20, 0.14),
              (0.62, 0.07, 0.11, 0.20, 0.14, 0.18), (-0.16, 0.06, 0.14, 0.18, 0.12, 0.16),
              (0.22, 0.05, 0.19, 0.13, 0.10, 0.12), (-0.66, 0.07, 0.10, 0.18, 0.13, 0.17),
              (0.44, 0.04, 0.24, 0.09, 0.07, 0.09), (-0.38, 0.04, 0.22, 0.10, 0.07, 0.10)]
    for i, (x, y, z, bx, by, bz) in enumerate(haufen):
        rng = np.random.default_rng(300 + i)
        brocken(k, (x, y, z), (bx, by, bz), 140 + i, "fels", daten=i,
                drehung=(rng.uniform(-30, 30), rng.uniform(-14, 14), rng.uniform(-20, 20)))
    # gestuerzter Sturzstein, schraeg verkeilt
    PF.block(k, -0.66, 0.78, -0.11, 0.11, -0.11, 0.11, "balken", "sturz", m=lage(0.04, 1.62, -0.19, roll=31, gier=9))

    def balken(t):
        s = np.full(t.n, 10.0) + 0.8 * (t.rauschen(9.0, 26) > 0.25) - 1.2 * (t.rauschen(14.0, 27) > 0.35)
        c, sn = math.cos(math.radians(31)), math.sin(math.radians(31))
        u = (t.x - 0.04) * c + (t.y - 1.62) * sn
        v = -(t.x - 0.04) * sn + (t.y - 1.62) * c
        s[v > 0.07] += 1.8
        s[v < -0.07] -= 2.0
        s[np.abs(np.abs(u - 0.02) - 0.34) < 1.1 * PX] -= 3.0
        s[linie(u, v, [(-0.16, 0.11), (-0.11, 0.02), (-0.14, -0.04), (-0.08, -0.11)]) < 1.1 * PX] = 4.0
        t.setzen(None, "Stein", s)

    maler["balken"] = balken
    brocken(k, (-0.46, 1.18, -0.22), (0.34, 0.30, 0.24), 188, "fels", daten=40, drehung=(0, 0, 12))
    for i, (x, y, b, h, roll) in enumerate(((-0.75, 2.28, 0.22, 0.14, -9), (0.84, 1.48, 0.22, 0.12, -14),
                                            (-0.74, 1.24, 0.20, 0.12, 8), (0.58, 2.04, 0.24, 0.12, -18))):
        brocken(k, (x, y, -0.07), (b, h, 0.17), 170 + i, "fels", daten=30 + i, drehung=(0, 0, roll))
    wurzel(k, [(-0.48, 2.62, -0.36), (-0.55, 2.15, -0.31), (-0.46, 1.80, -0.35), (-0.52, 1.55, -0.30)], 0.020)
    wurzel(k, [(0.30, 2.62, -0.38), (0.42, 2.20, -0.33), (0.40, 1.92, -0.36)], 0.016)
    return k, maler, None


def einsturz_oben(wand):
    D = 0.4375
    k = KB.Kachel()
    k.platte("wand", (-1.0, TEIL, 1.0, 5.25), [KB.Tasche(RISS_OBEN, D, "bruch", "erde")])
    maler = bruch_maler(k, wand)
    # haengende, herausgebrochene Steine an den Raendern, halb noch im Verband
    for i, (x, y, b, h, t, roll) in enumerate(((-0.54, 2.90, 0.28, 0.16, 0.20, 12), (0.66, 3.20, 0.28, 0.22, 0.22, -16),
                                               (-0.52, 3.68, 0.28, 0.16, 0.20, -8), (0.58, 3.86, 0.30, 0.18, 0.22, 9),
                                               (-0.28, 4.22, 0.26, 0.17, 0.18, 22), (0.50, 4.36, 0.26, 0.15, 0.20, -24),
                                               (-0.02, 4.55, 0.22, 0.14, 0.16, 10), (0.22, 5.08, 0.24, 0.11, 0.16, -6),
                                               (0.10, 3.02, 0.20, 0.14, 0.14, 34))):
        brocken(k, (x, y, -0.06 if i != 8 else -0.3), (b, h, t), 210 + i, "fels", daten=50 + i, drehung=(0, 0, roll))
    # Rest eines alten Entlastungsbogens: die Keilsteine ragen von links in die Bresche und sind abgerissen
    for i, (x, y, roll) in enumerate(((-0.30, 3.86, 26), (-0.11, 3.92, 10), (0.075, 3.91, -12))):
        PF.block(k, -0.095, 0.095, -0.085, 0.085, -0.09, 0.09, "fels", "bogen%d" % i,
                 m=lage(x, y - 0.012 * i * i, -0.14 - 0.02 * i, roll=roll), daten=70 + i)
    wurzel(k, [(0.22, 5.02, -0.36), (0.14, 4.45, -0.29), (0.02, 4.05, -0.20), (0.12, 3.55, -0.27), (0.02, 3.10, -0.32)], 0.034)
    wurzel(k, [(-0.12, 4.45, -0.38), (-0.24, 4.05, -0.33), (-0.20, 3.75, -0.30), (-0.30, 3.35, -0.36)], 0.020)
    wurzel(k, [(0.30, 4.60, -0.38), (0.44, 4.10, -0.34), (0.38, 3.70, -0.33), (0.48, 3.20, -0.35), (0.40, 2.80, -0.34)], 0.019)
    return k, maler, None


# ====================================================================================================== Betende hoch
# Die Kachel "gargoyle" (so heisst sie in Core weiter) ist seit Issue #1810 keine Speierfigur mehr, sondern eine steinerne
# Betende in der Spitznische; uebernommen aus design/proben/grafik/wasserspeier-1810/speier_kacheln.py (Fassung b).
def achsring(c, achse, rx, ry, seg, start=90.0):
    """Ring um eine beliebige Achse: rx seitlich (x), ry quer dazu (nach oben)."""
    c, t = Vector(c), Vector(achse).normalized()
    seite = Vector((1, 0, 0))
    seite = (seite - t * seite.dot(t)).normalized()
    hoch = t.cross(seite)
    if hoch.y < 0:
        hoch = -hoch
    return [tuple(c + seite * (rx * math.cos(a)) + hoch * (ry * math.sin(a)))
            for a in (math.radians(start + 360.0 * i / seg) for i in range(seg))]


def bewegen(k, ab, m):
    """Alle Flaechen ab `ab` mit m an ihren Platz; gemalt wird in den alten Koordinaten."""
    for f in k.flaechen[ab:]:
        f["mal"] = [p.copy() for p in f.get("mal", f["pts"])]
        f["pts"] = [m @ p for p in f["pts"]]


def mulden_verbinden(k, ab):
    """Zwei uebereinander vertiefte Flaechen (PF.loft, vertieft) haben je eine eigene Zwischenwand, und die beiden
    Waende schneiden sich. Beide Waende raus, die inneren Kanten zusammen: eine durchgehende, geschlossene Mulde."""
    def ort(p):
        return tuple(round(v, 5) for v in p)

    waende = [f for f in k.flaechen[ab:] if f["tag"] == "schatten" and len(f["pts"]) == 4]
    doppelt = [(f, g) for f, g in itertools.combinations(waende, 2)
               if ort(f["pts"][0]) == ort(g["pts"][1]) and ort(f["pts"][1]) == ort(g["pts"][0])]
    assert len(doppelt) == 1, "Kapuze: eine gemeinsame Zwischenwand erwartet, %d gefunden" % len(doppelt)
    (f, g), = doppelt
    ziel = {ort(g["pts"][3]): f["pts"][2], ort(g["pts"][2]): f["pts"][3]}
    k.flaechen[:] = [h for h in k.flaechen if h is not f and h is not g]
    for h in k.flaechen[ab:]:
        h["pts"] = [ziel.get(ort(p), p).copy() for p in h["pts"]]


def stein_figur(basis, korn=0.8, seed=30):
    """Gehauener heller Stein: zwei Fleckengroessen, Oberseiten hell, Unterseiten dunkel."""
    def maler(t):
        s = np.full(t.n, float(basis))
        s += korn * (t.rauschen(9.0, seed) > 0.25) - 1.1 * (t.rauschen(14.0, seed + 1) > 0.4)
        s += 0.8 * (t.ny > 0.55) - 1.6 * (t.ny < -0.45)
        t.setzen(None, "Stein", s)
    return maler


def keilbogen_front(wand, a, sohle, ys, c, n, br):
    """Wandmaler: eingemeisselter Bogen aus hellen Keilsteinen um die Nische (flach, kostet keine Dreiecke)."""
    grund = KB.maler_wand(wand)
    rand = [(a, sohle)] + bogen(a, ys, c, n) + [(-a, sohle)]
    aussen = [(a + br, sohle)] + bogen(a + br, ys, c, n) + [(-a - br, sohle)]

    def front(t):
        grund(t)
        d = linie(t.x, t.y, rand)
        ring = (d < br - 0.005) & (t.y > sohle - 0.001)
        stufe = np.full(t.n, 11.4) + 0.8 * (t.rauschen(8.0, 61) > 0.25) - 0.9 * (t.rauschen(13.0, 62) > 0.4)
        stufe[d < 2.0 * PX] += 1.6
        fugen = d > br - 0.022
        for p, q in zip(rand, aussen):
            fugen |= linie(t.x, t.y, [p, q]) < 0.9 * PX
        for yq in np.arange(sohle + 0.45, ys, 0.45):
            fugen |= np.abs(t.y - yq) < 0.9 * PX
        stufe[fugen] = 5.0
        t.setzen(ring, "Stein", stufe)

    return front


def betende(wand):
    """Figur mit tiefer Kapuze, gefalteten Haenden und Gebetsschnur auf einer Sohlbank mit Kragstein."""
    D, a, sohle, ys, c = 0.375, 0.625, 3.25, 4.55, 0.20
    k = KB.Kachel()
    maler = basis(k, wand)
    k.platte("wand", (-1.0, 3.0, 1.0, 5.5), [KB.Tasche(spitznische(0.0, a, sohle, ys, c, 4), D)])
    maler.update({"wand": keilbogen_front(wand, a, sohle, ys, c, 4, br=0.145),
                  "laib": nischenlaib(D, 6.6, 8.4), "grund": nischengrund(0.5)})
    # Sohlbank und verjuengter Kragstein
    quader(k, -0.80, 0.80, sohle - 0.085, sohle, -0.04, 0.17, "werk")
    PF.loft(k, [[(-0.16, sohle - 0.245, -0.03), (0.16, sohle - 0.245, -0.03), (0.16, sohle - 0.245, 0.03),
                 (-0.16, sohle - 0.245, 0.03)],
                [(-0.40, sohle - 0.085, -0.03), (0.40, sohle - 0.085, -0.03), (0.40, sohle - 0.085, 0.14),
                 (-0.40, sohle - 0.085, 0.14)]], "werk", "krag")
    maler["werk"] = werkstein(11.0, 0)

    ab = len(k.flaechen)                       # die Figur entsteht am Ursprung und wird dann in die Nische gestellt
    seg = 10
    falten = [1.0, 0.82, 1.06, 0.80, 1.0, 1.0, 1.0, 0.80, 1.06, 0.82]
    glatt = [1.0, 0.92, 1.02, 0.94, 1.0, 1.0, 1.0, 0.94, 1.02, 0.92]

    def ring(y, rx, rz, cz, f):
        return PF.oval(y, rx, rz, rz * 0.72, seg, cz=cz, start=90.0, faktoren=f)

    # Gewand: weit am Saum, Guertel schmal, Schultern breit, Nacken gebeugt
    PF.loft(k, [ring(0.00, 0.370, 0.250, 0.00, falten), ring(0.10, 0.320, 0.225, 0.00, falten),
                ring(0.72, 0.232, 0.160, 0.00, falten), ring(0.98, 0.285, 0.180, 0.02, glatt),
                ring(1.12, 0.305, 0.185, 0.04, glatt), ring(1.27, 0.155, 0.125, 0.10, glatt)],
            "gewand", "gewand", unten_flach=("Stein", 3))

    # Kapuze: nach vorn gebeugt, spitz, mit tiefem Gesichtsschatten
    def kr(mitte, achse, rx, ry):
        ecken = achsring(mitte, achse, rx, ry, 36, start=0.0)                  # 36 Stellen, davon acht Ecken
        return [ecken[w // 10] for w in (90, 140, 190, 230, 310, 350, 40, 70)]

    haube = len(k.flaechen)
    PF.loft(k, [kr((0, 1.20, 0.07), (0, 1, 0.25), 0.215, 0.140), kr((0, 1.38, 0.125), (0, 1, 0.45), 0.215, 0.180),
                kr((0, 1.54, 0.14), (0, 1, 0.60), 0.150, 0.150)],
            "kapuze", "kapuze", spitze=(0, 1.70, 0.09),
            vertieft={(0, 3): (0.93, 0.085, "schatten"), (1, 3): (0.90, 0.095, "schatten")})
    mulden_verbinden(k, haube)
    # Untergesicht im Schatten der Kapuze: Wangen, Nase, Kinn
    k.prisma([(-0.026, 1.222), (0.026, 1.222), (0.070, 1.30), (0.062, 1.385), (-0.062, 1.385), (-0.070, 1.30)], 0.06,
             Matrix.Translation((0, 0, 0.230)), "gesicht", PF.neu("ges"), seiten=("Stein", 7), rueck=("Stein", 3))
    # Aermel: von den Schultern zu den gefalteten Haenden
    for s in (-1, 1):
        k.rohr([(s * 0.265, 1.08, 0.04), (s * 0.285, 0.80, 0.14), (s * 0.085, 0.90, 0.235)], [0.075, 0.080, 0.052], 4,
               "aermel", PF.neu("arm"))
    # gefaltete Haende (ein spitzes Dach) und eine lange Gebetsschnur
    k.prisma([(-0.060, 0.865), (0.060, 0.865), (0.052, 0.95), (0.0, 1.06), (-0.052, 0.95)], 0.075,
             Matrix.Translation((0, 0, 0.255)), "hand", PF.neu("hand"), seiten=("Stein", 11), rueck=("Stein", 6))
    k.rohr([(0.0, 0.89, 0.27), (0.045, 0.62, 0.235), (0.02, 0.36, 0.225)], [0.014, 0.014, 0.012], 3, "schnur",
           PF.neu("schnur"))
    PF.block(k, -0.012, 0.052, 0.20, 0.37, 0.215, 0.240, "schnur", "kreuz")
    PF.block(k, -0.040, 0.080, 0.28, 0.315, 0.217, 0.242, "schnur", "kreuz2")
    bewegen(k, ab, Matrix.Translation((0.0, sohle, -0.135)) @ Matrix.Rotation(math.radians(-9), 4, "Y")
            @ Matrix.Scale(1.07, 4))

    def gewand(t):
        stein_figur(11.2, 0.6, 50)(t)
        falte = np.abs(np.mod(t.x + 0.03 * np.sin(t.y * 5.0), 0.155) - 0.0775)
        unten = t.y < 0.70
        t.stufe[unten & (falte < 1.3 * PX)] -= 3.0
        t.stufe[unten & (falte >= 1.3 * PX) & (falte < 2.8 * PX)] += 1.2
        t.stufe[np.abs(t.y - 0.735) < 2.0 * PX] -= 3.6                  # Guertelschnur
        t.stufe[(t.y < 0.06)] -= 2.0

    def kapuze(t):
        stein_figur(12.0, 0.6, 52)(t)
        t.stufe[(t.ny < -0.1) & (t.z > 0.12)] -= 2.0

    def gesicht(t):
        s = np.full(t.n, 12.4)
        s[t.y > 1.355] = 4.0                                           # Augen im Kapuzenschatten
        s[(np.abs(t.x) < 1.0 * PX) & (t.y < 1.36) & (t.y > 1.30)] = 14.0
        s[(np.abs(t.y - 1.278) < 0.9 * PX) & (np.abs(t.x) < 0.024)] = 6.0
        t.setzen(None, "Stein", s)

    def hand(t):
        s = np.full(t.n, 13.2)
        s[np.abs(t.x) < 0.9 * PX] = 7.0
        s[(np.mod(t.y, 0.035) < 0.9 * PX) & (np.abs(t.x) > 0.012)] -= 2.0
        t.setzen(None, "Stein", s)

    maler.update({"gewand": gewand, "kapuze": kapuze, "schatten": lambda t: t.setzen(None, "Stein", 1.0),
                  "gesicht": gesicht, "aermel": stein_figur(10.6, 0.6, 54), "hand": hand,
                  "schnur": stein_figur(13.0, 0.3, 55)})
    return k, maler, None


# ====================================================================================================== Blendfenster
def blendfenster(wand):
    D, a, sohle, ys, c, br = 0.1875, 0.625, 3.0, 4.5, 0.30, 0.09375
    k = KB.Kachel()
    k.platte("wand", (-1.0, 2.75, 1.0, 5.5), [KB.Tasche(spitznische(0.0, a, sohle, ys, c, 7), D)])
    maler = basis(k, wand)
    maler["laib"] = nischenlaib(D, 7.0, 10.0)

    def vermauert(t):
        """Kleinsteinige Vermauerung mit zwei ausgefallenen Steinen; darauf die Schatten des alten Masswerks."""
        x, y = t.x, t.y
        reihe = np.floor(y / 0.125)
        u = x + 0.13 * np.mod(reihe, 2) + 1.0
        stein = np.floor(u / 0.25)
        w = PM.zufall(reihe * 13.0 + stein)
        s = 4.6 + np.round((w - 0.5) * 2.6)
        s += 1.0 * (t.rauschen(16.0, 120) > 0.35) - 1.0 * (t.rauschen(11.0, 121) > 0.4)
        s[np.mod(y, 0.125) < 1.1 * PX] = 2.0
        s[np.mod(u, 0.25) < 1.1 * PX] = 2.0
        for r_, st in ((28, 3), (27, 3), (34, 5), (25, 6)):
            s[(reihe == r_) & (stein == st)] = 0.0
        t.setzen(None, "Stein", s)
        rahmen = np.zeros(t.n, bool)
        for cx in (-0.3125, 0.3125):
            rahmen |= im_spitzbogen(x, y, cx, sohle, 0.27, 4.28, 1.6 * PX) & ~im_spitzbogen(x, y, cx, sohle, 0.27, 4.28, -1.2 * PX)
        r = np.hypot(x, y - 4.90)
        rahmen |= (r < 0.235) & (r > 0.235 - 2.8 * PX)
        for dx, dy in ((0.085, 0.085), (-0.085, 0.085), (0.085, -0.085), (-0.085, -0.085)):
            q = np.hypot(x - dx * 0.95, y - 4.90 - dy * 0.95)
            rahmen |= (q < 0.082) & (q > 0.082 - 2.0 * PX) & (r < 0.22)
        t.setzen(rahmen, "Stein", 9.6)

    maler["grund"] = vermauert
    keilsteine(k, maler, a, ys, c, br, 7, z=S)
    for s in (-1, 1):
        x0, x1 = sorted((s * a, s * (a + br)))
        quader(k, x0, x1, sohle, ys - S, -S, S, "werk")
        quader(k, x0 - S / 4, x1 + S / 4, ys - S, ys + S / 2, -S, S * 1.5, "werk")
    quader(k, -a - br - S, a + br + S, sohle - 0.125, sohle, -S, S * 2.5, "werk")          # Sohlbank
    quader(k, -0.04, 0.04, sohle, 4.66, -D, -D + S * 1.5, "werk", daten=1)                  # Mittelpfosten
    return k, maler, None


# ====================================================================================================== Schaedelfries
def schaedelfries(wand):
    D, a, sohle, ys, c = 0.25, 0.13, 3.5, 3.80, 0.05
    mitten = (-0.72, -0.36, 0.0, 0.36, 0.72)
    k = KB.Kachel()
    k.platte("wand", (-1.0, 3.25, 1.0, 4.375), [KB.Tasche(spitznische(cx, a, sohle, ys, c, 3), D) for cx in mitten])
    maler = basis(k, wand)
    maler.update({"laib": nischenlaib(D, 7.6, 9.6), "grund": nischengrund(1.0)})
    for cx in mitten:
        keilsteine(k, maler, a, ys, c, 0.045, 3, cx=cx)
    for i, (cx, gier, roll) in enumerate(zip(mitten, (24, -8, 2, -34, 12), (0, 0, -12, 27, 0))):
        PF.kleinschaedel(k, lage(cx, sohle + (0.015 if roll else 0.0), -0.12, gier=gier, roll=roll), massstab=1.45, daten=i)
    quader(k, -0.9375, 0.9375, sohle - 0.125, sohle, -S, S * 1.5, "werk")
    quader(k, -0.9375, 0.9375, 4.125, 4.25, -S, S * 1.5, "werk")
    for i in range(12):
        x = -0.875 + i * 1.75 / 11
        quader(k, x - 0.035, x + 0.035, 4.0625, 4.125, -S, S, "werk", daten=1)
    return k, maler, None


# ====================================================================================================== Lauf
MODULE = {"fan_foot": faecher_unten, "fan_middle": faecher_mitte, "fan_crown": faecher_krone,
          "fan_crown_low": faecher_krone_gang, "tomb_foot": wandgrab_unten, "tomb_top": wandgrab_oben,
          "tomb_low": R1.wandgrab, "collapse_foot": einsturz_unten, "collapse_top": einsturz_oben,
          "collapse_low": R1.einsturz, "gargoyle": betende, "blind_window": blendfenster,
          "skull_frieze": schaedelfries}


def waende():
    """Je Wandvariante die Stein-Stufen ihrer Kachel [64][64], Zeile 0 oben."""
    stein = stein_row()
    return {v: KB.wandkachel(os.path.join(TEXTURES, datei), stein) for v, datei in WALL_FILES.items()}


def modul(name):
    pal = dict(BEIWERK, Stein=[list(c) for c in stein_row()])
    basis = "wall_tile_" + name
    erst = None
    for variante in sorted(WALL_FILES):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        # Feldnamen wie "platte#12" sortieren den Atlas: jeder Bau zaehlt von vorn, sonst liegt er je Wand anders.
        PF._nummer = itertools.count()
        kachel = KB.wandkachel(os.path.join(TEXTURES, WALL_FILES[variante]), pal["Stein"])
        k, maler, _ = MODULE[name](kachel)
        if variante == "a":
            z = KB.bauen(k, basis, pal, maler, OUT_DIR)
            erst = k.uv
            print("KACHEL", basis, "tris", z["dreiecke"], "atlas", z["atlas"], "farben", z["farben"], "min", z["min"],
                  "max", z["max"])
        else:
            uv = KB.anstrich(k, basis + "_" + variante, pal, maler, OUT_DIR)
            assert uv == erst, "%s: Atlas der Wand %s liegt anders als der der Wand a" % (basis, variante)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = dict(zip(args[::2], args[1::2]))
    nur = opt["--nur"].split(",") if "--nur" in opt else list(MODULE)
    for name in nur:
        modul(name)
    if "--nur" not in opt:
        write_sources(SOURCES, "tools/models/wall_tiles.py", "wall tiles")


if __name__ == "__main__":
    main()
