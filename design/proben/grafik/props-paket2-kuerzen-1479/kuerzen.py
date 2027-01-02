"""Props Paket 2 und Kohlebecken gekuerzt (Issue #1479, #1542): Sarkophag offen, Altar, Trauernde, Schaedelgruppe,
Knochenhaufen und Kohlebecken unter dem Richtwert von 400 Dreiecken.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-paket2-kuerzen-1479/kuerzen.py
        [-- --ordner ZIEL --flach --nur a,b]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/, zum Kohlebecken auch glut_a_00..15.png,
punkte.txt und stats.json.

vorlage/ enthaelt die abgenommenen Erzeuger unveraendert (Paket 2: props.py, runde2/props.py; Effekt-Probe #1524:
kohlebecken/). Hier steht nur, was anders ist: gleiche Masse, Knoten, Ursprung und Maler, weniger Flaechen dort, wo man sie
nicht oder kaum sieht. Jeder Koerper bleibt geschlossen. werkzeug/ sind die Bausteine aus #1863/#1544, solange sie nicht auf
main liegen. Achsen wie im Spiel (y oben, z vorn).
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
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, os.path.join(HIER, "werkzeug"))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, flach, lage  # noqa: E402


def lade(name, *pfad):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HIER, "vorlage", *pfad))
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


R2 = lade("props1465r2", "runde2", "props.py")
K = lade("kohlen1524", "kohlebecken", "kohlen.py")
R1, PX = R2.R1, R2.PX
GRENZE = 400


def ohne(n, weg):
    """Flaechen der Vorlage weglassen; die Reihenfolge der Knoten bleibt (siehe ordnen)."""
    n.reihe = list(dict.fromkeys(f["node"] for f in n.flaechen))
    n.flaechen = [f for f in n.flaechen if not weg(f)]


def tiefer(n, name, z0, z1):
    """Alle Ecken der Felder name* auf z0/z1 setzen: loest gleiche Ebenen auf, die in der Vorlage flimmern."""
    for f in n.flaechen:
        if f["feld"][1].startswith(name):
            mitte = (z0 + z1) / 2
            f["pts"] = [Vector((p[0], p[1], z1 if p[2] > mitte else z0)) for p in f["pts"]]


def aufsetzen(n, vorlage):
    """Koerper, deren Ecken unter den Boden ragen, um genau dieses Stueck anheben; was waagrecht oder nach oben ueber die
    Huelle der Vorlage ragt (hoechstens 12 mm), auf sie zuruecknehmen."""
    punkte = [p for f in vorlage.flaechen for p in f["pts"]]
    unten = [min(p[i] for p in punkte) for i in range(3)]
    oben = [max(p[i] for p in punkte) for i in range(3)]
    koerper = {}
    for f in n.flaechen:
        koerper.setdefault(f["k"], []).append(f)
    for teile in koerper.values():
        tief = min(p[1] for f in teile for p in f["pts"])
        if tief < 0:
            for f in teile:
                f["pts"] = [Vector(p) + Vector((0, -tief, 0)) for p in f["pts"]]
        for f in teile:
            f["pts"] = [Vector([min(max(p[i], unten[i]), oben[i]) for i in range(3)]) for p in f["pts"]]


def ordnen(n):
    n.flaechen.sort(key=lambda f: n.reihe.index(f["node"]))


def hantel(n, a, b, r, tag, daten, seg=3):
    """Knochen mit dicken Enden aus 14 statt 20 Dreiecken."""
    a, b = Vector(a), Vector(b)
    n.rohr([a, a.lerp(b, 0.5), b], [r * 1.9, r * 0.85, r * 1.8], seg, tag, F.neu("kn"), daten=daten)


# ====================================================================================================== Sarkophag offen
def wanne(n):
    """Kasten, Gesims und Grund als ein Koerper: 44 statt 108 Dreiecke. Die Stossflaechen der acht Bloecke fallen weg."""
    k, f = n.neu(), F.neu("wanne")
    ringe = [[Vector((sx * hx, y, sz * hz)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
             for hx, hz, y in ((0.97, 0.40, 0.19), (0.97, 0.40, 0.73), (1.02, 0.47, 0.73), (1.02, 0.47, 0.80),
                               (0.85, 0.28, 0.80), (0.85, 0.28, 0.53))]
    for j, (tag, senkrecht) in enumerate((("kasten", True), ("gesims", False), ("gesims", True), ("gesims", False),
                                          ("kasten", True))):
        for i in range(4):
            i2 = (i + 1) % 4
            pts = [ringe[j][i], ringe[j][i2], ringe[j + 1][i2], ringe[j + 1][i]]
            laengs = i % 2 == 0
            y0 = 0.19 if tag == "kasten" else 0.73
            uv = [((p.x if laengs else p.z), (p.y - y0) if senkrecht else (p.z if laengs else p.x)) for p in pts]
            n.flaeche(k, pts, tag, "%s_%d_%d" % (f, j, i), uv)
    n.flaeche(k, ringe[0], "kasten", flach("Stein", 1))
    n.flaeche(k, ringe[5], "grund", f + "g", [(p.x, p.z) for p in ringe[5]])


def sarkophag_offen():
    n, maler = R2.sarkophag_offen()
    ohne(n, lambda f: f["tag"] in ("kasten", "grund", "gesims") or f["node"] in ("remains", "rubble"))
    n.gruppe("base")
    wanne(n)
    n.gruppe("remains")
    F.kleinschaedel(n, lage(-0.60, 0.53, 0.04, gier=34, nick=-22), daten=3, massstab=1.35)
    for i, (x0, z0, x1, z1, y) in enumerate(((-0.45, -0.14, 0.12, -0.06, 0.555), (-0.40, 0.14, 0.14, 0.05, 0.555),
                                             (0.04, -0.12, 0.62, 0.10, 0.57), (0.10, 0.13, 0.70, -0.05, 0.575))):
        hantel(n, (x0, y, z0), (x1, y, z1), 0.022, "kn_innen", i)
    F.tetrastab(n, (-0.36, 0.565, -0.03), (0.05, 0.565, 0.01), 0.050, 0.040, (0, 1, 0), "kn_innen", F.neu("kn"), daten=4)
    n.gruppe("rubble")                                                   # Brocken der Vorlage, die zwei kleinsten dreieckig
    rnd = random.Random(7)
    for i, (x, z, g) in enumerate(((0.12, 0.66, 0.14), (0.34, 0.80, 0.09), (-0.02, 0.92, 0.08), (0.52, 0.62, 0.07),
                                   (-1.80, 0.55, 0.09))):
        m = lage(x, g * 0.28, z, gier=rnd.uniform(0, 90), nick=rnd.uniform(-14, 14), roll=rnd.uniform(-14, 14))
        unten = [(-g / 2, -g * 0.3, -g * 0.4), (g * 0.55, -g * 0.3, -g * 0.35), (g * 0.4, -g * 0.3, g * 0.45),
                 (-g * 0.45, -g * 0.3, g * 0.3)]
        oben = [(-g * 0.3, g * 0.3, -g * 0.3), (g * 0.25, g * 0.42, -g * 0.2), (g * 0.3, g * 0.2, g * 0.25),
                (-g * 0.35, g * 0.25, g * 0.2)]
        if g < 0.085:
            unten, oben = unten[:3], oben[:3]
        F.loft(n, [unten, oben], "bruch", "brocken", m=m, daten=i)

    def kasten(t):
        R2.kasten_offen(t)
        oben = (np.abs(t.x) < 0.855) & (np.abs(t.z) < 0.285) & (t.y > 0.73)      # Innenkante des Gesimses, jetzt gemalt
        t.setzen(oben, "Stein", 11.8)
        t.setzen(oben & (t.y > 0.80 - 2 * PX), "Stein", 14.0)
    maler["kasten"] = kasten
    ordnen(n)
    return n, maler


# ================================================================================================================ Altar
def altar():
    n, maler = R2.altar()
    fialen = {f["k"] for f in n.flaechen if f["node"] == "retable" and f["tag"] == "lisene"}
    spitzen = {f["k"] for f in n.flaechen if f["node"] == "retable" and f["feld"][1].startswith("spitze")}
    fuss = {f["k"] for f in n.flaechen if f["node"] == "cross" and f["feld"][1].startswith("kreuzfuss")}
    ohne(n, lambda f: f["node"] == "candles" or f["k"] in fialen | spitzen | fuss or f["tag"] == "seite")
    # Giebel 3 mm vor die Fialen, Querbalken beider Kreuze 3 mm hinter den Stamm: keine gleichen Ebenen mehr
    tiefer(n, "g_mitte", -0.35, -0.187)
    tiefer(n, "kreuzq", -0.297, -0.243)
    tiefer(n, "kreuzmq", -0.202, -0.178)
    n.gruppe("retable", (0.0, 1.13, -0.30))
    for x, hoch in ((-0.82, 2.02), (-0.30, 2.16), (0.30, 2.16), (0.82, 2.02)):
        # Schaft und Spitze als ein Koerper (14 statt 20): der Absatz war 1 cm breit, er ist jetzt Schraege und Schattenlinie
        k, f = n.neu(), F.neu("fiale")
        r = [[Vector((x + sx * h, y, -0.245 + sz * 0.055)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
             for h, y in ((0.045, 1.13), (0.055, hoch))]
        spitze = Vector((x, hoch + 0.20, -0.245))
        n.flaeche(k, r[0], "fiale", flach("Stein", 4))
        for i in range(4):
            i2, b = (i + 1) % 4, 0.055
            n.flaeche(k, [r[0][i], r[0][i2], r[1][i2], r[1][i]], "fiale", "%s_%d" % (f, i),
                      [(-0.045, 0), (0.045, 0), (b, hoch - 1.13), (-b, hoch - 1.13)])
            n.flaeche(k, [r[1][i], r[1][i2], spitze], "helm", "%sh%d" % (f, i), [(-b, 0), (b, 0), (0, 0.207)])
    n.gruppe("cross", (0.0, 1.13, -0.19))
    k, f = n.neu(), F.neu("kreuzfuss")                                   # Fuss als Pultkeil: hinten sieht man ihn nicht
    a = [Vector((sx * 0.08, y, z)) for sx in (-1, 1) for y, z in ((1.13, -0.13), (1.168, -0.176), (1.13, -0.22))]
    n.flaeche(k, [a[0], a[3], a[4], a[1]], "messing", f + "v", [(-0.08, 0), (0.08, 0), (0.08, 0.06), (-0.08, 0.06)])
    n.flaeche(k, [a[1], a[4], a[5], a[2]], "messing", flach("Messing", 2))
    n.flaeche(k, [a[2], a[5], a[3], a[0]], "messing", flach("Messing", 1))
    n.flaeche(k, a[:3], "messing", flach("Messing", 3))
    n.flaeche(k, a[3:][::-1], "messing", flach("Messing", 3))
    n.gruppe("candles", (0.0, 1.13, 0.0))
    for i, (sx, hoehe) in enumerate(((-1, 0.24), (1, 0.17))):
        m = lage(sx * 0.62, 1.128, 0.02)
        # Fuss und Teller als Kegel, der Schaft dreikantig dazwischen: 24 statt 40
        F.ringform(n, [(0.085, 0.004)], 5, m, "eisen", "fuss", start=-90, spitze=0.070, unten_flach=("Rusteisen", 1))
        F.ringform(n, [(0.027, 0.02), (0.027, 0.20)], 3, m, "eisen", "schaft", unten_flach=("Rusteisen", 1),
                   oben_flach=("Rusteisen", 1))
        F.ringform(n, [(0.062, 0.224)], 5, m, "eisen", "teller", start=-90, spitze=0.166)
        F.ringform(n, [(0.036, 0.222), (0.030, 0.234 + hoehe)], 5, m, "wachs", "kerze", start=-90, daten=i,
                   unten_flach=("Wachsleinen", 1))
        F.ringform(n, [(0.0075, 0.232 + hoehe)], 3, m, "docht", "docht", spitze=0.266 + hoehe, unten_flach=("Tiefe", 0))
    n.gruppe("book", (0.0, 1.13, 0.14))
    buch = lage(0.0, 1.13, 0.14, nick=18)
    k, f = n.neu(), F.neu("seiten")                                      # beide Buchhaelften ein Koerper: 16 statt 24
    prof = [(0.0, 0.043), (-0.168, 0.067), (-0.172, 0.026), (0.172, 0.026), (0.168, 0.067)]
    v, h = [[buch @ Vector((x, y, z)) for x, y in prof] for z in (0.1175, -0.1175)]
    for name, i, j, u in (("l", 1, 0, -0.17), ("r", 0, 4, 0.0)):
        n.flaeche(k, [v[i], v[j], h[j], h[i]], "seite", f + name, [(u, 0), (u + 0.17, 0), (u + 0.17, 0.235), (u, 0.235)])
    for i, j in ((1, 2), (2, 3), (3, 4)):
        n.flaeche(k, [v[i], v[j], h[j], h[i]], "seite", flach("Wachsleinen", 3))
    n.flaeche(k, v, "seite", flach("Wachsleinen", 3))
    n.flaeche(k, h[::-1], "seite", flach("Wachsleinen", 3))

    def fiale(t):
        M.stein(11.8, streifen=True)(t)
        t.setzen(t.v1 - t.v < 1 * PX, "Stein", 13.6)                     # Absatz: Lichtkante ueber dem Schatten der Traufe
        t.setzen((t.v1 - t.v >= 1 * PX) & (t.v1 - t.v < 3 * PX), "Stein", 2.0)
    maler.update({"fiale": fiale, "helm": M.stein(11.8, kante=False)})
    ordnen(n)
    return n, maler


# =============================================================================================================== Statue
def statue():
    """Gespart an den Aermelzipfeln (unten eine Kante statt einer 2 cm breiten Flaeche) und an der linken Hand."""
    n, maler = R2.statue()
    fuss, s = Vector((0.0, 0.52, 0.0)), Matrix.Diagonal((1.20, 1.17, 1.20, 1.0))
    ohne(n, lambda f: f["tag"] == "zipfel" or (f["tag"] == "hand" and f["feld"][1].startswith("hand_l")))
    ab = len(n.flaechen)
    n.gruppe("figure", (0.0, 0.52, 0.0))
    for name, x0, x1, z0, z1, oben, tief in (("behang_r", -0.310, -0.170, 0.09, 0.24, 1.345, 1.00),
                                             ("behang_l", 0.05, 0.22, 0.13, 0.25, 1.28, 0.91)):
        k, f, zm = n.neu(), F.neu(name), (z0 + z1) / 2
        o = [Vector(p) for p in ((x0, oben, z0), (x1, oben, z0), (x1, oben, z1), (x0, oben, z1))]
        u = [Vector((x0 * 0.7 + x1 * 0.3, tief, zm)), Vector((x0 * 0.3 + x1 * 0.7, tief - 0.04, zm))]
        for nr, pts in enumerate(([u[0], u[1], o[2], o[3]], [u[1], u[0], o[0], o[1]], [u[1], o[1], o[2]], [u[0], o[3], o[0]])):
            quer = nr < 2
            n.flaeche(k, pts, "zipfel", "%s_%d" % (f, nr), [(p.x if quer else p.z, p.y) for p in pts])
        n.flaeche(k, o, "zipfel", flach("Stein", 4))
    a, b = Vector((-0.080, 1.248, 0.258)), Vector((-0.228, 1.262, 0.238))
    u = (b - a).normalized()
    q = u.cross(Vector((0, 0, 1))).normalized()
    d = q.cross(u).normalized()
    ringe = [[a + (b - a) * w + q * 0.040 * br * sq + d * di * sd for sq, sd in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
             for w, br, di in ((0.0, 0.94, 0.031), (1.0, 0.66, 0.018))]
    F.loft(n, ringe, "hand", "hand_l")
    for f in n.flaechen[ab:]:
        f["mal"] = list(f["pts"])
        f["pts"] = [fuss + s @ (p - fuss) for p in f["pts"]]
    ordnen(n)
    return n, maler


# ============================================================================================================== Schaedel
# Wie prop_formen.SCHAEDEL: (y, Steg b, Hoehlenrand s, halbe Breite rx, vorn, hinten). Die beiden oberen Ringe sind einer,
# und hinten traegt eine Flaeche statt einer Mittelkante: 78 statt 104 Dreiecke, Augenhoehlen weiter vertieft.
SCHAEDEL = [(0.030, 0.012, 0.032, 0.042, 0.066, 0.022), (0.070, 0.013, 0.053, 0.066, 0.076, 0.052),
            (0.114, 0.014, 0.058, 0.081, 0.083, 0.086), (0.179, 0.016, 0.041, 0.067, 0.052, 0.080)]


def schaedel(n, m, daten, massstab, kiefer=True):
    ab, mm = len(n.flaechen), m @ Matrix.Scale(massstab, 4)
    ringe = [[(b, y, zv), (s, y, zv * 0.88), (rx, y, 0.0), (rx * 0.60, y, -zh * 0.94), (-rx * 0.60, y, -zh * 0.94), (-rx, y, 0.0),
              (-s, y, zv * 0.88), (-b, y, zv)] for y, b, s, rx, zv, zh in SCHAEDEL]
    F.loft(n, ringe, "knochen", "schaedel", m=mm, daten=daten, spitze=(0.0, 0.206, -0.012),
           vertieft={(1, 0): (0.80, 0.020, "hoehle"), (1, 6): (0.80, 0.020, "hoehle")})
    if kiefer:
        unterkiefer = [[(-0.028, 0.0, -0.004), (-0.026, 0.0, 0.064), (0.026, 0.0, 0.064), (0.028, 0.0, -0.004)],
                       [(-0.050, 0.033, -0.016), (-0.036, 0.033, 0.068), (0.036, 0.033, 0.068), (0.050, 0.033, -0.016)]]
        F.loft(n, unterkiefer, "knochen", "kiefer", m=mm, daten=daten)
    F.lokal(n, ab, mm)


def schaedelgruppe():
    alt, maler = R1.schaedelgruppe()
    n, s = Netz(), 1.3
    n.gruppe("bones")
    F.knochen(n, (-0.27, 0.032, 0.09), (0.22, 0.032, 0.30), 0.022, "bein", "kn", seg=3, daten=1)
    F.knochen(n, (-0.23, 0.068, 0.31), (0.25, 0.068, 0.10), 0.021, "bein", "kn", seg=4, daten=2)
    n.gruppe("skulls")
    schaedel(n, lage(-0.118, 0.0, -0.01, gier=15), 1, s)
    schaedel(n, lage(0.118, 0.0, -0.02, gier=-12), 2, s)
    schaedel(n, lage(0.004, 0.225, -0.045, gier=3, nick=7, roll=-6), 3, s)
    schaedel(n, lage(0.33, 0.104, 0.05, gier=-38, roll=82) @ lage(0, -0.135, 0), 4, s * 0.95, kiefer=False)
    aufsetzen(n, alt)
    return n, maler


# ======================================================================================================== Knochenhaufen
def sparschaedel(n, m, daten, massstab):
    """Kleinschaedel mit 28 statt 54 Dreiecken: vorn eine ebene Gesichtsflaeche (Augen, Nase, Zaehne gemalt), hinten eine
    Kante. Gleiche Hoehe, Breite und Tiefe."""
    ab, mm = len(n.flaechen), m @ Matrix.Scale(massstab, 4)
    ringe = [[(s, y, zv), (rx, y, zs), (0.0, y, -zh), (-rx, y, zs), (-s, y, zv)]
             for y, s, rx, zv, zs, zh in ((0.0, 0.030, 0.044, 0.064, 0.0, 0.034), (0.092, 0.054, 0.082, 0.080, -0.006, 0.090),
                                          (0.176, 0.040, 0.066, 0.058, -0.012, 0.088))]
    F.loft(n, ringe, "kleinkopf", "kleinkopf", m=mm, daten=daten, spitze=(0.0, 0.210, -0.014), unten_flach=("Altholz", 2))
    F.lokal(n, ab, mm)


def knochenhaufen():
    alt, maler = R2.knochenhaufen()
    n = Netz()
    n.gruppe("mound")
    rnd = random.Random(5)
    ringe = []
    for r, y in ((0.37, 0.0), (0.24, 0.13)):
        ringe.append([(1.15 * r * f * math.cos(2 * math.pi * i / 7), y, 0.9 * r * f * math.sin(2 * math.pi * i / 7))
                      for i, f in enumerate([rnd.uniform(0.86, 1.10) for _ in range(7)])])
    F.loft(n, ringe, "schutt", "schutt", spitze=(0.02, 0.23, 0.0), unten_flach=("Tiefe", 0))
    # Knochen der Vorlage: Enden aus ihren Flaechen gelesen, dieselbe Lage und Staerke
    n.gruppe("bones")
    koerper = {}
    for f in alt.flaechen:
        if f["node"] == "bones":
            koerper.setdefault(f["k"], []).append(f)
    for teile in koerper.values():
        i = teile[0]["daten"]
        if i >= 30:
            continue
        kappen = [f["pts"] for f in teile if len(f["pts"]) == 3]
        a, b = [sum(p, Vector()) / 3 for p in kappen]
        r = (kappen[0][0] - a).length / 1.95
        if i in HANTEL:
            hantel(n, a, b, r, "bein", i)
        elif i not in WEG:
            F.tetrastab(n, a, b, r * 3.0, r * 2.6, (0, 0.64, 0.77), "stab", F.neu("kn"), daten=i)
    for i, (x, gier, h) in enumerate(((-0.34, 10, 0.34), (-0.23, 4, 0.39), (-0.12, -4, 0.32))):
        m = lage(x - 0.06, 0.0, -0.08, gier=gier)
        pts = [m @ Vector(p) for p in ((0, 0.07, -0.19), (0, h, -0.09), (0, h + 0.02, 0.04), (0, h - 0.11, 0.14))]
        if i == 2:                                                       # halb unter dem obersten Schaedel: ein Feld weniger
            del pts[1]
        F.dreikantzug(n, pts, 0.036, 0.032, m.to_3x3() @ Vector((0, 1, 0.3)), "rippe", "rippe", spitz=True, daten=30 + i)
    n.gruppe("skulls")
    for i, (x, y, z, gier, nick, roll, s) in enumerate((
            (0.05, 0.285, 0.03, 10, -8, 5, 1.20), (-0.23, 0.075, 0.34, -18, -10, 13, 1.15),
            (0.22, 0.060, 0.37, 16, -18, -24, 1.10), (-0.49, 0.030, 0.02, -58, -6, -14, 1.05),
            (0.45, 0.050, 0.05, 48, -8, 30, 1.08), (-0.02, 0.120, -0.34, 172, -14, -8, 1.05))):
        sparschaedel(n, lage(x, y, z, gier=gier, nick=nick, roll=roll), i, s)

    bein = maler["bein"]

    def stab(t):
        """Gerader Stab, auf dem Knoechel und schmaler Schaft gemalt sind: in der Mitte sind die Raender dunkel."""
        bein(t)
        lang = np.minimum(t.u - t.u0, t.u1 - t.u)
        rand = np.minimum(t.v - t.v0, t.v1 - t.v)
        schaft = lang > 0.055
        t.setzen(schaft & (rand < 0.8 * PX), "Wachsleinen", 1.0)
        t.dazu(~schaft, 0.4)

    def kopf(t):
        """Augen als Rechtecke: auf der ebenen Gesichtsflaeche zerfaellt die Ellipse der Vorlage in einzelne Pixel."""
        M.kleinschaedel(3.5)(t)
        augen = (t.z > 0.028) & (np.abs(t.x) > 0.016) & (np.abs(t.x) < 0.054) & (t.y > 0.093) & (t.y < 0.127)
        t.setzen(augen, "Altholz", 0.5)
    maler.update({"stab": stab, "rippe": bein, "kleinkopf": kopf})
    aufsetzen(n, alt)
    return n, maler


HANTEL = (4, 10, 16, 17, 18, 19)               # frei liegend oder vorn obenauf: volle Form
WEG = (23, 25, 26, 27)                        # aus zwoelf Blickrichtungen am wenigsten zu sehen


# ========================================================================================================== Kohlebecken
def kohlebecken():
    _, maler = R2_KOHLEBECKEN()
    vorher = maler["schale"]

    def schale(t):
        """Der Rand beginnt tiefer als in der Vorlage: eine dunkle Zeile trennt die Lichtkante wieder von den Nieten."""
        vorher(t)
        t.setzen((np.hypot(t.x, t.z) > 0.38) & (t.y > 1.034) & (t.y < 1.050), "Rusteisen", 2.6)
    maler["schale"] = schale
    n = Netz()
    n.gruppe("stand")
    for k in range(3):
        m = lage(gier=120 * k)
        n.rohr([(0, 0.035, 0.40), (0, 0.45, 0.17), (0, 0.82, 0.18)], [0.056, 0.045, 0.050], 3, "eisen", F.neu("bein"), m=m)
        F.ringform(n, [(0.099, 0.0)], 4, m @ lage(0, 0, 0.40), "eisen", "fuss", start=45, spitze=0.115,
                   unten_flach=("Rusteisen", 1))
    ecken = [math.radians(90 + 60 * i) for i in range(6)]
    f = F.neu("ring")
    n.band([(0.208 * math.cos(a), 0.430, 0.208 * math.sin(a)) for a in ecken],
           [(0.194 * math.cos(a), 0.500, 0.194 * math.sin(a)) for a in ecken], "eisen", f, flach("Rusteisen", 1),
           lambda j, o: (j * 0.21, o * 0.07), rundum=True)
    n.gruppe("bowl", (0.0, 0.76, 0.0))
    # Boden eben (unten und unter der Glut), die schmale Stufe unter dem Rand ist gemalt: 96 statt 120
    F.ringform(n, [(0.20, 0.748), (0.452, 0.966), (0.46, 1.065), (0.385, 1.065), (0.33, 0.965)], 10, lage(), "schale", "schale",
               start=-90, unten_flach=("Rusteisen", 1), oben_flach=("Tiefe", 0))
    for i in range(6):
        a = math.radians(60 * i)
        F.ringform(n, [(0.050, 1.060)], 3, lage(0.425 * math.cos(a), 0, 0.425 * math.sin(a), gier=-60 * i), "eisen", "zacke",
                   start=-90, spitze=1.19, unten_flach=("Rusteisen", 1))
    return n, maler


class Formen:
    """prop_formen, nur das Glutbett unter den Brocken ist ein flacher Kegel (14 statt 30)."""

    def __getattr__(self, name):
        return getattr(F, name)

    @staticmethod
    def loft(netz, ringe, tag, feld, spitze=None, **rest):
        if tag == "glut":
            ringe, spitze = ringe[:1], (0.02, 1.118, -0.01)
        F.loft(netz, ringe, tag, feld, spitze=spitze, **rest)


R2_KOHLEBECKEN, LEGEN = R2.kohlebecken, K.kohlen_legen
R2.kohlebecken = kohlebecken
K.kohlen_legen = lambda netz, _, lage_: LEGEN(netz, Formen(), lage_)


def kohlebecken_bauen(ordner):
    """Ablauf von vorlage/kohlebecken/kohlen.py: Modell, 16 Glut-Bilder, Flammen- und Funkenpunkte, Kennzahlen."""
    netz, mitten, umgebung, z = K.bauen(R2, ordner)
    stats = dict(dreiecke=z["dreiecke"], knoten=z["knoten"], ppm=round(z["ppm"], 1), farben=z["farben"], masse=z["masse"],
                 brocken=len(mitten))
    stats.update(K.texturen(R2, netz, mitten, umgebung, ordner))
    stats["flammen"] = K.punkte(netz, ordner)
    with open(os.path.join(ordner, "stats.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(stats, f, indent=1)
        f.write("\n")
    return z


STUECKE = {"sarkophag_offen": sarkophag_offen, "altar": altar, "statue": statue, "schaedelgruppe": schaedelgruppe,
           "knochenhaufen": knochenhaufen, "kohlebecken": None}


def bauen(name, ordner, schattiert=True):
    os.makedirs(ordner, exist_ok=True)
    if name == "kohlebecken":
        return kohlebecken_bauen(ordner)
    netz, maler = STUECKE[name]()
    return PB.bauen(netz, name, R2.PALETTE, maler, ordner, schattiert=schattiert, max_farben=32)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(argv[argv.index("--ordner") + 1]) if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    liste = []
    for name in nur:
        bpy.ops.wm.read_factory_settings(use_empty=True)          # je Stueck frisch: gleiche Namen, gleiche Datei
        F._nummer = F.itertools.count()
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        print("MODELL %s masse=%s unten=%s dreiecke=%d (%s %d) atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], "UEBER" if z["dreiecke"] > GRENZE else "bis", GRENZE, z["atlas"],
            z["ppm"], z["farben"], z["knoten"]))
        liste.append({k: v for k, v in z.items() if k not in ("objekte", "leer")})
    pfad = os.path.join(ordner, "kennzahlen.json")
    if "--nur" in argv and os.path.exists(pfad):
        with open(pfad, encoding="utf-8") as f:
            alt = {e["name"]: e for e in json.load(f)}
        alt.update({z["name"]: z for z in liste})
        liste = [alt[x] for x in STUECKE if x in alt]
    PB.kennzahlen_schreiben(liste, pfad)


if __name__ == "__main__":
    main()
