"""Probestuecke #1517: acht Modell-Kacheln mit echter Tiefe (Wand und Boden).

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python design/proben/grafik/modell-kacheln-1517/kacheln.py -- [--wand a,e,f] [--nur name,...]
Ausgabe: modell/<name>_<wand>.glb/.png (Wandstuecke je Wandtextur), modell/<name>.glb/.png (Bodenstuecke),
modell/kennzahlen.json. Danach bilder.py. Alles per Skript, nichts heruntergeladen.

Koordinaten siehe tools/models/kachel_bausteine.py. Jede Kachel ersetzt ein Rechteck der Zellflaeche ("ausschnitt" in
kennzahlen.json); die Teile ausserhalb der Ausschnitte bleiben die gewoehnliche Wand bzw. der gewoehnliche Boden.
"""
import json
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(HIER, "bausteine"))
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import kachel_bausteine as KB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as PF  # noqa: E402
import prop_maler as PM  # noqa: E402

PX = 1 / 64.0
S = 1 / 16.0
TEXTUR_NEU = os.path.join(ROOT, "design", "proben", "grafik", "texturen-paket2-1400", "texturen")
WAENDE = {"a": os.path.join(ROOT, "assets", "textures", "catacomb_wall.png"),
          "e": os.path.join(TEXTUR_NEU, "catacomb_wall_e.png"),
          "f": os.path.join(TEXTUR_NEU, "catacomb_wall_f.png")}


def palette():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        haupt = json.load(f)
    with open(os.path.join(ROOT, "design", "proben", "grafik", "props-paket1-1399", "palette.json"), encoding="utf-8") as f:
        prop = json.load(f)
    pal = {r["name"]: r["farben"] for k in ("grund", "akzent") for r in prop[k]}
    pal["Stein"] = next(r for r in haupt["grund"] if r["name"] == "Stein")["farben"]
    return pal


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


# ====================================================================================================== 1 Grabfaecher
def grabfaecher(wand):
    D = 0.375
    spalten = [(-0.875, -0.125), (0.125, 0.875)]
    reihen = [(0.5, 0.875), (1.0, 1.375), (1.5, 1.875)]
    k = KB.Kachel()
    faecher = [KB.Tasche(KB.rechteck(x0, y0, x1, y1), D) for y0, y1 in reihen for x0, x1 in spalten]
    k.platte("wand", (-1.0, 0.0, 1.0, 2.25), faecher)
    maler = basis_maler(k, wand)
    maler.update({"laib": nischenlaib(D), "grund": nischengrund()})
    # Gesimse je Reihe und oberer Sturz; Pfosten an den Seiten und in der Mitte
    for y0, y1, vor in ((0.375, 0.5, S / 2), (0.875, 1.0, S / 2), (1.375, 1.5, S / 2), (1.875, 2.0625, S)):
        quader(k, -0.9375, 0.9375, y0, y1, -S, vor, "werk")
    for x0, x1 in ((-0.9375, -0.875), (0.875, 0.9375), (-0.125, 0.125)):
        for y0, y1 in reihen:
            quader(k, x0, x1, y0, y1, -S, S / 4, "werk")
    quader(k, -0.018, 0.018, 1.06, 1.30, -0.01, S / 2, "werk", daten=1)
    quader(k, -0.07, 0.07, 1.19, 1.225, -0.01, S / 2, "werk", daten=1)

    def platte(sp, rh, art, tag):
        x0, x1 = spalten[sp]
        y0, y1 = reihen[rh]
        quader(k, x0, x1, y0, y1, -2.5 * S, -S, tag)
        maler[tag] = platte_maler((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0, art)

    platte(0, 0, "kreuz", "platte_a")
    platte(1, 2, "zeichen", "platte_b")
    # (1,0): eingewickelter Leib, Kopf links
    x0, x1 = spalten[1]
    y0 = reihen[0][0]
    zc = -0.21
    ringe = []
    for dx, ry, rz, hoch in ((0.03, 0.035, 0.040, 0.05), (0.08, 0.085, 0.085, 0.085), (0.15, 0.060, 0.060, 0.062),
                             (0.23, 0.110, 0.120, 0.11), (0.40, 0.085, 0.100, 0.085), (0.56, 0.065, 0.080, 0.065),
                             (0.70, 0.030, 0.045, 0.040)):
        x = x0 + dx
        ringe.append([(x, y0 + max(hoch + ry * math.sin(a), 0.004), zc + rz * math.cos(a))
                      for a in np.linspace(0, 2 * math.pi, 7, endpoint=False) - math.pi / 2])
    PF.loft(k, ringe, "tuch", "leib")
    # (0,1): Schaedel links, lange Knochen
    x0, x1 = spalten[0]
    y0 = reihen[1][0]
    PF.kleinschaedel(k, lage(x0 + 0.17, y0, -0.15, gier=18), massstab=1.0)
    PF.knochen(k, (x0 + 0.27, y0 + 0.021, -0.10), (x0 + 0.70, y0 + 0.021, -0.19), 0.022, "knochen", "kn")
    PF.knochen(k, (x0 + 0.33, y0 + 0.019, -0.24), (x0 + 0.68, y0 + 0.032, -0.12), 0.020, "knochen", "kn")
    PF.knochen(k, (x0 + 0.46, y0 + 0.048, -0.22), (x0 + 0.66, y0 + 0.052, -0.15), 0.017, "knochen", "kn")
    # (1,1): zerbrochene Platte, rechte untere Ecke fehlt; dahinter ein Knochenende
    x0, x1 = spalten[1]
    y0, y1 = reihen[1]
    vieleck_prisma(k, [(x0, y0), (x0 + 0.34, y0), (x0 + 0.44, y0 + 0.16), (x0 + 0.40, y0 + 0.22),
                       (x0 + 0.52, y1), (x0, y1)], -2.5 * S, -S, "platte_c")
    vieleck_prisma(k, [(x0 + 0.52, y1), (x0 + 0.62, y0 + 0.24), (x1, y0 + 0.28), (x1, y1)], -2.5 * S, -S, "platte_c")
    maler["platte_c"] = platte_maler((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0, "glatt")
    brocken(k, (x0 + 0.58, y0 + 0.035, -0.06), (0.17, 0.08, 0.08), 5, "platte_c", drehung=(14, 0, 8))
    PF.knochen(k, (x0 + 0.60, y0 + 0.024, -0.34), (x0 + 0.66, y0 + 0.040, -0.19), 0.025, "knochen", "kn")
    # (0,2): leeres Fach mit erloschener Oellampe
    x0, x1 = spalten[0]
    y0 = reihen[2][0]
    k.drehkoerper([(0.0, 0.0), (0.05, 0.0), (0.085, 0.035), (0.06, 0.065), (0.022, 0.072), (0.0, 0.06)], 8,
                  lage(x0 + 0.52, y0, -0.12), "ton", PF.neu("lampe"))
    PF.knochen(k, (x0 + 0.10, y0 + 0.013, -0.28), (x0 + 0.32, y0 + 0.013, -0.20), 0.014, "knochen", "kn")
    return k, maler, None


# ====================================================================================================== 2 Schaedelreihe
def schaedelreihe(wand):
    D = 0.25
    k = KB.Kachel()
    k.platte("wand", (-1.0, 0.75, 1.0, 2.0), [KB.Tasche(KB.rechteck(-0.875, 1.25, 0.875, 1.625), D),
                                              KB.Tasche(KB.rechteck(-0.875, 0.875, 0.875, 1.125), 0.125, "laib2", "grund2")])
    maler = basis_maler(k, wand)
    maler.update({"laib": nischenlaib(D, 7.6, 9.0), "grund": nischengrund(2.0), "laib2": nischenlaib(0.125, 7.0, 8.0),
                  "grund2": nischengrund(2.0), "enden": knochenenden})
    quader(k, -0.9375, 0.9375, 1.125, 1.25, -S, S, "werk")            # Bord
    quader(k, -0.9375, 0.9375, 1.625, 1.75, -S, S / 2, "werk")        # Sturz
    quader(k, -0.9375, 0.9375, 0.8125, 0.875, -S, S / 4, "werk")
    for x0, x1 in ((-0.9375, -0.875), (0.875, 0.9375)):
        quader(k, x0, x1, 0.875, 1.125, -S, S / 4, "werk")
        quader(k, x0, x1, 1.25, 1.625, -S, S / 4, "werk")
    quader(k, -0.02, 0.02, 1.645, 1.82, -0.02, S * 0.75, "werk", daten=1)
    quader(k, -0.065, 0.065, 1.735, 1.775, -0.02, S * 0.75, "werk", daten=1)
    # sechs Schaedel, einer schief, einer mit fehlendem Unterkiefer auf der Seite
    for i, (x, gier, roll, sk) in enumerate(((-0.71, 12, 0, 0.98), (-0.43, -6, 0, 1.0), (-0.15, 4, -13, 0.95),
                                             (0.14, -14, 0, 1.02), (0.43, 8, 4, 0.96), (0.71, -22, 16, 0.94))):
        PF.kleinschaedel(k, lage(x, 1.25 + (0.012 if roll else 0.0), -0.135, gier=gier, roll=roll), massstab=sk * 1.08,
                         daten=i)
    # Gelenkkoepfe langer Knochen, quer gestapelt: laenglich, je zwei Hoecker mit Furche, verschieden gedreht
    rng = np.random.default_rng(12)
    enden = []
    for reihe, (y, n, ab) in enumerate(((0.945, 12, -0.79), (1.055, 11, -0.72))):
        for i in range(n):
            x = ab + i * 1.58 / 11 + rng.uniform(-0.014, 0.014)
            r = rng.uniform(0.050, 0.064)
            w = rng.uniform(-0.6, 0.6) + (math.pi / 2 if rng.random() < 0.25 else 0.0)
            vor = rng.uniform(0.0, 0.035)
            ecken = []
            for a in np.linspace(0, 2 * math.pi, 6, endpoint=False):
                u, v = 1.22 * r * math.cos(a), 0.82 * r * math.sin(a)
                ecken.append((x + u * math.cos(w) - v * math.sin(w), y + u * math.sin(w) + v * math.cos(w)))
            vieleck_prisma(k, ecken, -0.125, -0.085 + vor, "enden", daten=len(enden))
            enden.append((x, y, w, r))
    maler["enden"] = knochenenden(np.array(enden))
    return k, maler, None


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
    liegefigur(k, maler, z=-0.19, y=0.625)
    quader(k, -0.69, 0.71, 0.625, 0.74, -D, -0.27, "fig_lager")           # Ruecklage, traegt die gekippte Figur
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
    Die Figur ist wie bei alten Wandgraebern zum Betrachter gekippt (20 Grad um die vordere Kante)."""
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


# ====================================================================================================== Boden
def bodenstein(basis=8.4):
    def maler(t):
        s = np.full(t.n, float(basis))
        s += 0.9 * (t.rauschen(7.0, 41) > 0.25) - 1.0 * (t.rauschen(12.0, 42) > 0.35)
        s -= 2.0 * (t.rauschen(17.0, 43) > 0.62)
        t.setzen(None, "Stein", s)
    return maler


def schacht(D, basis=6.0):
    def maler(t):
        tiefe = np.clip(-t.y / D, 0, 1)
        s = basis - 5.4 * tiefe + 1.0 * (t.rauschen(10.0, 44) > 0.2) - 1.0 * (t.rauschen(8.0, 45) > 0.3)
        lage_ = np.mod(-t.y, 0.125) < PX
        s[lage_] -= 1.6
        t.setzen(None, "Stein", np.maximum(s, 0.0))
    return maler


def abfluss(_):
    D, R, n = 0.375, 0.34375, 16
    kreis = [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    k = KB.Kachel()
    k.platte("boden", (-0.5, -0.5, 0.5, 0.5), [KB.Tasche(kreis, D, "schacht", "tiefe")], front_tag="rahmen")

    def rahmen(t):
        bodenstein(7.4)(t)
        r = np.hypot(t.x, t.z)
        w = np.arctan2(t.z, t.x)
        ring = (r >= R) & (r < 0.455)
        t.stufe[ring] += 1.8
        t.stufe[ring & (r < R + 1.6 * PX)] += 1.4                                     # Lichtkante zum Loch
        t.stufe[np.abs(r - 0.462) < 1.0 * PX] -= 3.0
        fugen = ring & (np.abs(np.mod(w + math.pi / 8, math.pi / 4) - math.pi / 8) * r < 0.9 * PX)
        t.stufe[fugen] -= 3.0
        rand = np.maximum(np.abs(t.x), np.abs(t.z))
        t.stufe[rand > 0.5 - 1.1 * PX] -= 3.0                                          # Fuge zum Boden

    def tiefe(t):
        s = np.full(t.n, 0.6)
        glanz = (t.rauschen(8.0, 46, streck=(2.5, 1.0, 1.0)) > 0.42)
        s[glanz] = 4.0
        t.setzen(None, "Stein", s)

    maler = {"rahmen": rahmen, "schacht": schacht(D), "tiefe": tiefe, "verdeckt": nischengrund(2.0),
             "rost": PM.eisen(2.5, 0.52, glanz=True)}
    y0, y1 = -0.047, -0.006
    for i in range(n):                                                                 # Aussenring
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        ring_prisma(k, [(r * math.cos(w), r * math.sin(w)) for r, w in
                        ((R + 0.008, a), (R + 0.008, b), (R - 0.05, b), (R - 0.05, a))], y0, y1, "rost", daten=i)
    for i in range(8):                                                                 # Speichen
        w = 2 * math.pi * i / 8 + math.pi / 8
        ax, az, qx, qz = math.cos(w), math.sin(w), -math.sin(w) * 0.022, math.cos(w) * 0.022
        ring_prisma(k, [(ax * r + s * qx, az * r + s * qz) for r, s in
                        ((0.06, -1), (R - 0.03, -1), (R - 0.03, 1), (0.06, 1))], y0, y1 - 0.004, "rost", daten=20 + i)
    ring_prisma(k, [(0.085 * math.cos(2 * math.pi * i / 8), 0.085 * math.sin(2 * math.pi * i / 8)) for i in range(8)],
                y0, y1 + 0.003, "rost", daten=40)
    return k, maler, None


def ablaufrinne(_):
    D = 0.25
    k = KB.Kachel()
    k.platte("boden", (-1.0, -0.3125, 1.0, 0.3125),
             [KB.Tasche(KB.rechteck(-0.9375, -0.1875, 0.9375, 0.1875), D, "schacht", "tiefe")], front_tag="rahmen")

    def rahmen(t):
        bodenstein(7.8)(t)
        t.stufe[np.abs(np.abs(t.z) - 0.1875) < 2.1 * PX] += 1.8
        t.stufe[np.abs(t.z) > 0.3125 - 1.1 * PX] -= 3.2
        t.stufe[np.abs(np.mod(t.x + 0.25, 0.5) - 0.25) < 0.9 * PX] -= 3.2
        t.stufe[np.abs(t.x) > 1.0 - 1.1 * PX] -= 3.2

    def tiefe(t):
        s = np.full(t.n, 1.0)
        s[t.rauschen(7.0, 48, streck=(4.0, 1.0, 0.6)) > 0.35] = 4.4
        s[t.rauschen(13.0, 49, streck=(3.0, 1.0, 0.8)) > 0.55] = 6.0
        t.setzen(None, "Stein", s)

    maler = {"rahmen": rahmen, "schacht": schacht(D), "tiefe": tiefe, "verdeckt": nischengrund(2.0),
             "rost": PM.eisen(2.5, 0.52, glanz=True)}
    y0, y1 = -0.047, -0.006
    for s in (-1, 1):                                                                  # Laengsholme im Falz
        PF.block(k, -0.9375, 0.9375, y0, y1 - 0.004, s * 0.1875 - 0.022, s * 0.1875 + 0.022, "rost", "holm")
    for i in range(13):
        x = -0.8125 + i * 1.625 / 12
        PF.block(k, x - 0.030, x + 0.030, y0 + 0.006, y1, -0.182, 0.182, "rost", "stab", daten=i)
    return k, maler, None


def grabplatte(_):
    D = 0.5
    k = KB.Kachel()
    k.platte("boden", (-0.625, -1.0, 0.625, 1.0),
             [KB.Tasche(KB.rechteck(-0.5, -0.875, 0.5, 0.875), D, "schacht", "tiefe")], front_tag="rahmen")

    def rahmen(t):
        bodenstein(7.6)(t)
        ax, az = np.abs(t.x), np.abs(t.z)
        t.stufe[(np.maximum(ax - 0.5, az - 0.875) < 2.1 * PX)] += 1.8
        t.stufe[np.maximum(ax - 0.625, az - 1.0) > -1.1 * PX] -= 3.2
        t.stufe[(np.abs(az - 0.875) < 0.9 * PX) & (ax > 0.5)] -= 3.0
        t.stufe[(np.abs(t.z) < 0.9 * PX) & (ax > 0.5)] -= 3.0

    def tiefe(t):
        s = 0.8 + 1.6 * (t.rauschen(6.0, 51) > 0.2) - 0.8 * (t.rauschen(11.0, 52) > 0.3)
        t.setzen(None, "Altholz", np.clip(s, 0, 4))

    maler = {"rahmen": rahmen, "schacht": schacht(D, 6.4), "tiefe": tiefe, "verdeckt": nischengrund(2.0),
             "falz": werkstein(5.6, 0.0), "knochen": PM.knochen(3.4), "kleinkopf": PM.kleinschaedel(3.2)}
    # Falz: Auflager der Platte ringsum
    for x0, x1, z0, z1 in ((-0.5, -0.4375, -0.875, 0.875), (0.4375, 0.5, -0.875, 0.875),
                           (-0.4375, 0.4375, -0.875, -0.8125), (-0.4375, 0.4375, 0.8125, 0.875)):
        PF.block(k, x0, x1, -0.1875, -0.1094, z0, z1, "falz", "falz")
    # die Platte: nach rechts verschoben und leicht verdreht
    m = lage(0.098, -0.0625, 0.0, gier=3.0)
    ab = len(k.flaechen)
    PF.block(k, -0.34375, 0.34375, -0.0469, 0.0547, -0.84, 0.84, "platte", "grab", m=m)
    PF.lokal(k, ab, m)

    def platte(t):
        s = np.full(t.n, 9.4)
        s += 0.9 * (t.rauschen(6.0, 54) > 0.2) - 1.0 * (t.rauschen(10.0, 55) > 0.35)
        oben = t.ny > 0.5
        ax, az = np.abs(t.x), np.abs(t.z)
        rand = np.maximum(ax - 0.34375, az - 0.84)
        s[oben & (rand > -2.1 * PX)] += 2.2
        s[oben & (np.abs(rand + 4.5 * PX) < 1.0 * PX)] = 7.2
        kreuz = ((ax < 2.6 * PX) & (t.z > -0.66) & (t.z < 0.12)) | ((ax < 0.19) & (np.abs(t.z + 0.45) < 2.6 * PX))
        s[oben & kreuz] = 6.0
        for i, zz in enumerate((0.34, 0.44, 0.54)):
            zeile = (np.abs(t.z - zz) < 2.0 * PX) & (ax < (0.23, 0.19, 0.12)[i])
            w = PM.zufall(np.floor((t.x + 1.0) / (3 * PX)) + i * 13.7)
            s[oben & zeile & (w > 0.35)] = 7.0
        riss = linienabstand(t.x, t.z, [(-0.35, 0.16), (-0.14, 0.21), (-0.02, 0.17), (0.12, 0.27), (0.35, 0.24)])
        s[oben & (riss < 1.0 * PX)] = 4.6
        t.setzen(None, "Stein", s)

    maler["platte"] = platte
    # im Spalt: Schaedel und Gebein
    PF.kleinschaedel(k, lage(-0.33, -0.47, -0.30, gier=20, nick=-68), massstab=1.15)
    PF.knochen(k, (-0.38, -0.45, -0.02), (-0.20, -0.47, 0.48), 0.028, "knochen", "kn")
    PF.knochen(k, (-0.14, -0.47, 0.08), (-0.42, -0.45, 0.30), 0.024, "knochen", "kn")
    PF.knochen(k, (-0.40, -0.46, -0.70), (-0.24, -0.47, -0.48), 0.022, "knochen", "kn")
    return k, maler, None


WAND = {"grabfaecher": grabfaecher, "schaedelreihe": schaedelreihe, "wandgrab": wandgrab, "einsturz": einsturz,
        "wasserspeier": wasserspeier}
BODEN = {"abfluss": abfluss, "ablaufrinne": ablaufrinne, "grabplatte": grabplatte}


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    opt = dict(zip(args[::2], args[1::2]))
    wandsorten = opt.get("--wand", "e,f,a").split(",")
    nur = opt.get("--nur", "").split(",") if opt.get("--nur") else list(WAND) + list(BODEN)
    schatten = opt.get("--schatten", "1") != "0"
    ordner = os.path.join(HIER, "modell") if schatten else os.path.join(ROOT, "tmp", "ohne")
    pfad = os.path.join(ordner, "kennzahlen.json")
    alle = {}
    if os.path.exists(pfad):
        with open(pfad, encoding="utf-8") as f:
            alle = {z["name"]: z for z in json.load(f)}
    pal = palette()
    auftraege = [(n, v) for n in nur if n in WAND for v in wandsorten] + [(n, None) for n in nur if n in BODEN]
    for name, variante in auftraege:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        kachel = KB.wandkachel(WAENDE[variante], pal["Stein"]) if variante else None
        k, maler, anker = (WAND if variante else BODEN)[name](kachel)
        datei = "%s_%s" % (name, variante) if variante else name
        z = KB.bauen(k, datei, pal, maler, ordner, anker=anker, schatten=schatten)
        alle[datei] = z
        print("KACHEL", datei, "tris", z["dreiecke"], "atlas", z["atlas"], "farben", z["farben"], "masse", z["masse"])
    os.makedirs(ordner, exist_ok=True)
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        json.dump([alle[k] for k in sorted(alle)], f, indent=1, ensure_ascii=False)
        f.write("\n")


if __name__ == "__main__":
    main()
