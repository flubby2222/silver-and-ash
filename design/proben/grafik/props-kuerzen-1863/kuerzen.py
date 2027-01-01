"""Props Paket 4 gekuerzt (Issue #1863): Kamin, Karren, Kronleuchter, Regal und Buecherstapel unter dem Richtwert.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1863/kuerzen.py
        [-- --ordner ZIEL --flach --nur a,b]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/.

Vorlage sind die abgenommenen Stuecke aus ../props-paket4-1516/props.py: gleiche Masse, gleicher Ursprung, gleiche Knoten
und Ansatzpunkte, gleiche Maler und Palette. Gespart wird an verdeckten Flaechen und Rueckseiten, an Kleinteilen (gemalt)
und mit den schlanken Koerpern aus tools/models/prop_formen.py. Jeder Koerper bleibt rundum geschlossen.
Achsen wie im Spiel (y oben, z vorn).
"""
import importlib.util
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True
import bruch_bausteine as BB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, flach, lage  # noqa: E402

_spec = importlib.util.spec_from_file_location("paket4", os.path.join(HIER, "..", "props-paket4-1516", "props.py"))
P = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(P)
PX = M.PX
VORLAGE = dict(P.STUECKE)                          # die ungekuerzten Erzeuger, ehe main() eigene eintraegt


def maler_von(name):
    _, maler, anker = VORLAGE[name]()
    return dict(maler), anker


# ================================================================================================================ Kamin
KEILE = 4                                          # Keilsteine je Bogenhaelfte, wie in der Vorlage


def front_maler(grund):
    """Quaderwerk der Vorlage, dazu der Bogen aus Keilsteinen: helle Flaeche, Fugen zum Mittelpunkt, dunkler Umriss."""
    def maler(t):
        grund(t)
        x, vorn = np.abs(t.x), (t.z > 0.495) & (t.nz > 0.7)
        r = np.where(t.y > P.YS, np.hypot(x + P.C, t.y - P.YS) - P.RAD, x - P.HW)
        oben = vorn & (t.y > P.YS)
        band = oben & (r < 0.115)
        s = 12.2 + 0.8 * (t.rauschen(9.0, 54) > 0.2) - 0.8 * (t.rauschen(9.0, 54) < -0.25)
        t.setzen(band, "Stein", s)
        ganz = math.acos(P.C / P.RAD)
        w = np.mod(np.arctan2(t.y - P.YS, x + P.C) / ganz * KEILE, 1.0) * ganz / KEILE * (P.RAD + 0.06)
        t.setzen(band & (w < PX * 1.1), "Stein", 7.5)
        t.setzen(band & (r < 1.3 * PX), "Stein", 14.0)
        t.setzen(oben & (r >= 0.115) & (r < 0.115 + 1.3 * PX), "Stein", 8.2)   # weich: sonst sieht man die Treppe
    return maler


def kamin_front(n):
    """Wangen, Bogenfeld und Feuerraum mit Rueckwand als ein Koerper: eine Nische, aussen ein Quader."""
    k = n.neu()
    X, Z, T, Y0, H = 1.01, 0.50, 0.055, 0.11, P.SIMS - 0.08
    innen = [(P.HW, Y0)] + [P.bogenpunkt(1, i, 4) for i in range(5)] + [P.bogenpunkt(-1, i, 4) for i in (3, 2, 1, 0)] \
        + [(-P.HW, Y0)]

    def v(p, z):
        return Vector((p[0], p[1], z))

    def front(*pts):
        n.flaeche(k, [v(p, Z) for p in pts], "front", "front", pts)
    for s, kette in ((1, innen[:6]), (-1, innen[:4:-1])):
        oben, unten = (s * X, H), (s * X, Y0)
        front(unten, oben, kette[1], kette[0])
        for a, b in zip(kette[1:], kette[2:]):
            front(oben, a, b)
        n.flaeche(k, [v(unten, 0), v(unten, Z), v(oben, Z), v(oben, 0)], "stein", "seite%d" % s,
                  [(0, Y0), (Z, Y0), (Z, H), (0, H)])
        n.flaeche(k, [v(unten, Z), v(unten, 0), v(kette[0], T), v(kette[0], Z)], "stein", flach("Stein", 3))
    front((X, H), (-X, H), innen[5])
    n.flaeche(k, [v((X, H), Z), v((X, H), 0), v((-X, H), 0), v((-X, H), Z)], "stein", flach("Stein", 3))
    n.flaeche(k, [v((X, Y0), 0), v((X, H), 0), v((-X, H), 0), v((-X, Y0), 0)], "stein", flach("Stein", 3))
    n.flaeche(k, [v((X, Y0), 0), v((-X, Y0), 0), v(innen[-1], T), v(innen[0], T)], "stein", flach("Stein", 3))
    s = 0.0
    for i, (a, b) in enumerate(zip(innen, innen[1:])):
        d = math.dist(a, b)
        n.flaeche(k, [v(a, Z), v(b, Z), v(b, T), v(a, T)], "stein", "laibung%d" % (i // 5),
                  [(s, Z), (s + d, Z), (s + d, T), (s, T)])
        s += d
    n.flaeche(k, [v(p, T) for p in innen], "rueck", "rueck", [(x * 0.5, y * 0.5) for x, y in innen])


def kamin():
    maler, anker = maler_von("kamin")
    maler["front"] = front_maler(maler["stein"])
    n = Netz()
    n.gruppe("body")
    P.zug(n, [(0.0, 0.0), (0.78, 0.0), (0.75, 0.11), (0.0, 0.11)], -1.14, 1.14, "herd", "herd", still=(0, 3))
    kamin_front(n)
    for s, nm in ((-1, "l"), (1, "r")):
        a, b = sorted((s * 0.64, s * 1.08))
        P.kloetze(n, a, b, 0.11, 0.30, 0.0, 0.58, "stein", "sockel" + nm, verdeckt=("-z", "-y"))
        dienst = [[(s * 0.85 + x, y, z) for x, z in ((0.062, 0.495), (0.034, 0.572), (-0.034, 0.572), (-0.062, 0.495))]
                  for y in (0.30, P.YS - 0.10)]
        F.loft(n, dienst, "dienst", "dienst" + nm, unten_flach=("Stein", 8), oben_flach=("Stein", 8))
        a, b = sorted((s * 0.66, s * 1.07))
        P.zug(n, [(0.0, P.YS - 0.11), (0.54, P.YS - 0.11), (0.60, P.YS - 0.04), (0.60, P.YS + 0.02), (0.0, P.YS + 0.02)],
              a, b, "kapitell", "kap", still=(0, 4), teilen=True)
    P.platte(n, [(-0.08, P.APEX - 0.02), (0.08, P.APEX - 0.02), (0.11, P.SIMS - 0.08), (-0.11, P.SIMS - 0.08)], 0.49, 0.60,
             "kapitell", "schluss", hinten=("Stein", 8))
    P.zug(n, [(0.0, P.SIMS - 0.08), (0.56, P.SIMS - 0.08), (0.64, P.SIMS), (0.64, P.SIMS + 0.10), (0.0, P.SIMS + 0.10)],
          -1.14, 1.14, "sims", "sims", still=(3, 4), seite=("Stein", 9))
    haube = [[(-0.96, P.SIMS + 0.10, 0.0), (-0.96, P.SIMS + 0.10, 0.50), (0.96, P.SIMS + 0.10, 0.50), (0.96, P.SIMS + 0.10, 0.0)],
             [(-0.56, 3.30, 0.0), (-0.56, 3.30, 0.28), (0.56, 3.30, 0.28), (0.56, 3.30, 0.0)]]
    k = n.neu()
    (a0, a1, a2, a3), (b0, b1, b2, b3) = [[Vector(p) for p in r] for r in haube]
    n.flaeche(k, [a1, a2, b2, b1], "haube", "haube", [(p.x, p.y) for p in (a1, a2, b2, b1)])
    n.flaeche(k, [a0, a1, b1, b0], "stein", "haube_l", [(p.z, p.y) for p in (a0, a1, b1, b0)])
    n.flaeche(k, [a2, a3, b3, b2], "stein", "haube_r", [(p.z, p.y) for p in (a2, a3, b3, b2)])
    n.flaeche(k, [a3, a0, b0, b3], "stein", flach("Stein", 3))
    n.flaeche(k, [a0, a3, a2, a1], "stein", flach("Stein", 4))
    n.flaeche(k, [b0, b1, b2, b3], "stein", flach("Stein", 8))
    P.zug(n, [(0.0, 3.28), (0.33, 3.28), (0.38, 3.34), (0.38, 3.46), (0.0, 3.46)], -0.66, 0.66, "sims", "kopf",
          still=(3, 4), seite=("Stein", 9))
    # Feuerboecke: dreikantiger Pfosten, flacher Fuss, Knauf
    for s, nm in ((-1, "l"), (1, "r")):
        x = s * 0.42
        F.dreikantzug(n, [(x, 0.11, 0.555), (x, 0.60, 0.555)], 0.085, 0.08, (0, 0, 1), "eisen", "bock" + nm)
        F.ringform(n, [(0.125, 0.11)], 4, lage(x, 0, 0.56), "eisen", "fuss" + nm, start=45, spitze=0.25,
                   unten_flach=("Eisen", 1))
        F.tetrastab(n, (x, 0.22, 0.08), (x, 0.22, 0.55), 0.06, 0.06, (0, 1, 0), "eisen", F.neu("stange"))
        F.doppelspitze(n, 0.066, 0.55, 0.615, 0.70, 4, lage(x, 0, 0.555), "knauf", "knauf" + nm)
    for i, (x0, x1, y, z, r) in enumerate(((-0.56, 0.52, 0.325, 0.19, 0.085), (-0.50, 0.58, 0.32, 0.37, 0.075),
                                           (-0.46, 0.40, 0.45, 0.28, 0.07))):
        P.stab(n, [(x0, y + 0.015 * i, z - 0.02), (x1, y - 0.02, z + 0.03)], r, 5, "scheit", "scheit%d" % i, daten=i)
    F.loft(n, [F.oval(0.108, 0.52, 0.28, 0.20, 8, 0.02, 0.29)], "asche", "asche", spitze=(-0.03, 0.20, 0.28),
           unten_flach=("Stein", 5))
    # Kesselschwenker
    F.dreikantzug(n, [(P.HW + 0.02, 1.34, 0.30), (0.06, 1.34, 0.34)], 0.055, 0.05, (0, 0, 1), "eisen", "arm")
    F.tetrastab(n, (P.HW + 0.02, 0.96, 0.30), (0.28, 1.33, 0.33), 0.042, 0.042, (0, 0, 1), "eisen", F.neu("strebe"))
    F.tetrastab(n, (0.10, 1.37, 0.34), (0.10, 1.16, 0.34), 0.042, 0.042, (0, 0, 1), "eisen", F.neu("haken"))
    for s in (-1, 1):
        F.tetrastab(n, (0.10 + s * 0.18, 0.92, 0.34), (0.10, 1.19, 0.34), 0.042, 0.042, (0, 0, 1), "eisen", F.neu("buegel"))
    F.ringform(n, [(0.14, 0.615), (0.22, 0.73), (0.215, 0.85), (0.175, 0.90), (0.205, 0.95)], 6, lage(0.10, 0, 0.34),
               "kessel", "kessel", start=60, unten_flach=("Eisen", 0))
    return n, maler, anker


# ================================================================================================================ Karren
RAD_SEG = 12


def reifen(n, aussen, winkel=None, feld="felge", daten=0):
    """Felge mit Eisenreif als schraeges Band im Raum des Rades (Achse y): es zeigt Lauf- und Aussenflaeche zugleich.
    aussen: +1/-1, Seite der oertlichen y-Achse, die nach aussen zeigt. winkel: Grad je Spalte fuer ein Bruchstueck."""
    rund = winkel is None
    w = winkel or [360.0 * i / RAD_SEG for i in range(RAD_SEG)]
    schritt = math.radians(360.0 / RAD_SEG if rund else w[1] - w[0]) * P.RAD_R
    U, O = [[Vector((r * math.cos(math.radians(g)), y, r * math.sin(math.radians(g)))) for g in w]
            for r, y in ((P.RAD_R, -0.05 * aussen), (P.RAD_R - 0.12, 0.05 * aussen))]
    ab = len(n.flaechen)
    innen = flach("Altholz", 3)
    n.band(U, O, "reif", feld, innen, lambda j, q: (j * schritt, q * 0.155), daten, rundum=rund)
    felder = len(w) if rund else len(w) - 1
    for nr, f in enumerate(n.flaechen[ab + 2 * felder:][:2 * (len(w) if rund else len(w) - 2)]):       # Innenhaut: auch Holz
        i = nr // 2
        lauf = ((i, 0.155), (i + 2, 0.0), (i + 1, 0.0)) if nr % 2 == 0 else ((i, 0.155), (i + 1, 0.155), (i + 2, 0.0))
        f["tag"], f["feld"], f["uv"] = "reif_innen", ("feld", feld + "_innen"), [(j * schritt, v) for j, v in lauf]
    if rund:
        return
    for i, (o, u, nach) in ((len(n.flaechen) - 2, (O[0], U[0], U[1])), (len(n.flaechen) - 1, (O[-1], U[-1], O[-2]))):
        alt = n.flaechen[i]                                    # Bruchenden: Keil statt Haut auf Haut (flimmert sonst)
        e = (o + u) / 2
        e = e + (nach - e) * 0.12 - Vector((e.x, 0, e.z)).normalized() * 0.05
        k = alt["k"]
        kanten = ((o, u, flach(*BRUCH)), (u, nach, innen), (nach, o, innen))
        for p, q, farbe in kanten:
            n.flaeche(k, [p, q, e], "rad", farbe, None, daten)
    del n.flaechen[ab + 4 * (len(w) - 1) - 2:ab + 4 * (len(w) - 1)]


def radspeiche(n, grad, von=0.05, bis=0.455, feld="speiche"):
    a = math.radians(grad)
    d = Vector((math.cos(a), 0, math.sin(a)))
    F.tetrastab(n, d * von, d * bis, 0.076, 0.065, (0, 1, 0), "rad", feld)


def nabe(n, aussen):
    r = [(0.095, -0.08 * aussen), (0.060, 0.12 * aussen)]
    F.ringform(n, r if aussen > 0 else r[::-1], 5, Matrix.Identity(4), "nabe", "nabe")


SPEICHEN = tuple(i * 45 + 12 for i in range(8))


def rad(n, seite, speichen=SPEICHEN, m=None):
    """seite: -1 links, +1 rechts."""
    m = m or lage(seite * P.RAD_X, P.RAD_R, P.RAD_Z, roll=90)
    ab = len(n.flaechen)
    reifen(n, -seite)
    for g in speichen:
        radspeiche(n, g)
    nabe(n, -seite)
    P.gedreht(n, ab, m)
    return ab


ECK5 = ((1.0, -0.55), (0.80, 0.75), (0.0, 1.0), (-0.80, 0.75), (-1.0, -0.55))
ECK4 = ((1.0, -0.75), (0.72, 1.0), (-0.72, 1.0), (-1.0, -0.75))


def sack_liegend(n, m, voll, daten):
    """Sack auf der Seite, im eigenen Raum (Boden y = 0). voll: mit abgebundenem Zipfel, sonst nur der Leib."""
    ab = len(n.flaechen)
    if voll:
        stufen, ecken = ((0.0, 0.085, 0.06), (0.09, 0.035, 0.035), (0.17, 0.175, 0.13), (0.53, 0.165, 0.12)), ECK5
    else:
        stufen, ecken = ((0.10, 0.06, 0.05), (0.19, 0.18, 0.13), (0.55, 0.15, 0.10)), ECK4
    F.loft(n, [[(rx * c, 0.10 + ry * s, z - 0.28) for c, s in ecken] for z, rx, ry in stufen], "sack", "sack%d" % daten,
           daten=daten)
    for f in n.flaechen[-2:]:                                  # Deckel stehen senkrecht: Abwicklung aus x und y
        f["uv"] = [(p.x, p.y) for p in f["pts"]]
    tief = min(p.y for f in n.flaechen[ab:] for p in f["pts"])
    P.gedreht(n, ab, m @ Matrix.Translation((0, -tief, 0)))
    return ab


def sack_stehend(n, m, daten=3, liegt=False):
    ab = len(n.flaechen)
    stufen = ((0.0, 0.17, 0.13), (0.15, 0.195, 0.16), (0.33, 0.045, 0.035), (0.44, 0.125, 0.07))
    F.loft(n, [[(rx * c, y, rz * s) for c, s in ECK5] for y, rx, rz in stufen], "sack", "sack%d" % daten, daten=daten,
           unten_flach=None if liegt else ("Altholz", 2))
    P.gedreht(n, ab, m)
    return ab


def spaten(n):
    a, b = Vector((0.20, 0.67, 0.42)), Vector((0.34, 1.33, -0.02))
    ab = len(n.flaechen)
    F.tetrastab(n, a, b + (b - a).normalized() * 0.03, 0.05, 0.05, (0, 0, 1), "balken", F.neu("stiel"))
    d = (b - a).normalized()
    m = F.basis(b, Vector((1, 0, 0)) - d * d.x, d)
    c = len(n.flaechen)
    k, f = n.neu(), F.neu("spaten")
    um = [(-0.105, 0.0), (0.105, 0.0), (0.095, 0.20), (0.0, 0.29), (-0.095, 0.20)]
    n.flaeche(k, [Vector((x, y, 0.014)) for x, y in um], "blatt", f + "v", um)
    for i in range(5):
        p, q = um[i], um[(i + 1) % 5]
        n.flaeche(k, [Vector((*q, 0.014)), Vector((*p, 0.014)), Vector((0.0, 0.10, -0.022))], "blatt", f + "h",
                  [q, p, (0.0, 0.10)])
    P.gedreht(n, c, m)
    return ab


SAECKE = ((-0.17, -0.55, 14, 0.0), (0.17, -0.45, -10, 0.0), (0.0, -0.52, 62, 0.22), (-0.14, 0.22, 40, 0.0))


def karren_maler():
    maler, anker = maler_von("karren")
    maler["boden"] = P.holz(3.6, "v", bretter=0.21, kante="")
    maler["stange"] = P.holz(4.0, "v", kante="")                       # Dreikant: die Maserung laeuft entlang v

    def reif(t, eisen=4 * PX):
        """Schraeges Band, v = 0 an der Laufkante: erst der Eisenreif mit Nieten, dann Holz mit Felgenstoessen. Nach v statt
        nach dem Radius gemalt, sonst franst die Grenze an den zwoelf geraden Feldern aus."""
        s = 4.6 + 0.9 * (t.rauschen(14.0, 23) > 0.28) - 0.9 * (t.rauschen(14.0, 23) < -0.28)
        s = s - 2.0 * (np.mod(t.u + 0.02, 0.5) < 0.9 * PX) - 1.4 * ((t.v >= eisen) & (t.v < eisen + PX))
        t.setzen(None, "Altholz", s)
        am = t.v < eisen
        t.setzen(am, "Eisen", 3.0 + 0.9 * (t.rauschen(11.0, 24) > 0.2) + 1.2 * (t.v < PX))
        t.setzen(am & (t.rauschen(10.0, 25) > 0.45), "Rost", 1.2)
        t.setzen(am & (t.v >= 1.9 * PX) & (t.v < 3.1 * PX) & (np.mod(t.u, 0.25) < PX), "Eisen", 5.4)

    def reif_innen(t):
        """Die Seite zum Kasten: Holz, hell angesetzt, weil die gebackene Verdeckung sie stark abdunkelt."""
        t.setzen(None, "Altholz", 5.8 + 0.9 * (t.rauschen(14.0, 23) > 0.28) - 0.9 * (t.rauschen(14.0, 23) < -0.28))
        t.setzen(t.v < PX, "Eisen", 3.0)
    maler.update(reif=reif, reif_innen=reif_innen)
    return maler, anker


def kasten(n):
    F.trog(n, -0.45, 0.45, -0.94, 0.60, 0.62, (0.90, 0.87), 0.05, 0.04, "wand", "boden", "kasten", ("Altholz", 6),
           ("Altholz", 1), daten=3)


def runge(n, s, z):
    F.tetrastab(n, (s * 0.478, 0.57, z), (s * 0.478, 1.03, z), 0.075, 0.055, (s, 0, 0), "balken", F.neu("runge"))


def achse(n, frei=False):
    """frei: die Ladeflaeche liegt nicht mehr darueber, die Oberseite bekommt Textur."""
    P.zug(n, [(P.RAD_Z - 0.055, 0.625), (P.RAD_Z + 0.055, 0.625), (P.RAD_Z, 0.45)], -0.55, 0.55, "balken", "achse",
          still=() if frei else (0,), enden=("Altholz", 2))


def deichsel(n, s):
    F.dreikantzug(n, [(s * 0.34, 0.60, 0.50), (s * 0.27, 0.050, 1.655)], 0.078, 0.068, (0, 1, 0), "stange", "deichsel")


def karren():
    maler, anker = karren_maler()
    n = Netz()
    n.gruppe("body")
    for s in (-1, 1):
        rad(n, s)
    achse(n)
    kasten(n)
    for s in (-1, 1):
        for z in (-0.86, -0.14, 0.50):
            runge(n, s, z)
        deichsel(n, s)
    F.tetrastab(n, (-0.33, 0.205, 1.355), (0.33, 0.205, 1.355), 0.06, 0.06, (0, 1, 0), "balken", F.neu("holm"))
    for i, (x, z, gier, y) in enumerate(SAECKE):
        if i < 3:
            sack_liegend(n, lage(x, 0.66 + y, z, gier=gier), i == 2, i)
        else:
            sack_stehend(n, lage(x, 0.66, z, gier=gier))
    spaten(n)
    return n, maler, anker


# ========================================================================================================= Kronleuchter
def kronleuchter():
    maler, anker = maler_von("kronleuchter")
    n = Netz()
    n.gruppe("chain")
    F.ringform(n, [(0.20, 0.0)], 8, Matrix.Identity(4), "platte", "deckel", start=22.5, spitze=-0.075,
               unten_flach=("Eisen", 1))
    ende = -0.8432                                                  # Unterkante der Kette wie in der Vorlage
    L, W, s = 0.322, 0.165, 0.05
    y = -0.06 - L / 2
    for i in range(3):
        xa = (1, 0, 0) if i % 2 else (0, 0, 1)
        F.glied_schlank(n, F.basis((0, y, 0), xa, (0, 1, 0)), L, W, s, "eisen", "kette", 4)
        y -= F.teilung(L, s)
    F.doppelspitze(n, 0.095, ende - 0.14, ende - 0.045, ende + 0.03, 5, Matrix.Identity(4), "knoten", "knoten")
    y = P.LEUCHTER_Y
    n.gruppe("crown", (0.0, ende - 0.08, 0.0))
    for i in range(3):
        a = math.radians(90 + 120 * i)
        c, sn = math.cos(a), math.sin(a)
        F.dreikantzug(n, [(0.03 * c, ende - 0.06, 0.03 * sn), (0.70 * c, y + 0.01, 0.70 * sn)], 0.055, 0.05, (c, 1, sn),
                      "eisen", "gest%d" % i)
        F.tetrastab(n, (0.05 * c, y - 0.01, 0.05 * sn), (0.69 * c, y - 0.01, 0.69 * sn), 0.05, 0.045, (0, 1, 0), "eisen",
                    F.neu("speiche"))
    n.ring([(0.66, y - 0.06), (0.76, y - 0.06), (0.735, y + 0.06)], 12, Matrix.Identity(4), "reif", F.neu("reif"), start=15,
           spiegeln=True)
    F.doppelspitze(n, 0.09, y - 0.24, y - 0.04, y + 0.07, 5, Matrix.Identity(4), "knoten", "mitte")
    for i, (grad, h) in enumerate(P.KERZEN):
        a = math.radians(grad)
        x, z = 0.72 * math.cos(a), 0.72 * math.sin(a)
        F.ringform(n, [(0.085, y + 0.105)], 5, lage(x, 0, z, gier=-grad), "tuelle", "tuelle%d" % i, spitze=y + 0.0)
        F.ringform(n, [(0.046, y + 0.10), (0.040, y + 0.113 + h)], 4, lage(x, 0, z, gier=-grad), "wachs", "kerze%d" % i,
                   start=45, unten_flach=("Wachsleinen", 2))
    for i in range(4):
        a = math.radians(90 * i)
        F.ringform(n, [(0.05, y - 0.055)], 4, lage(0.71 * math.cos(a), 0, 0.71 * math.sin(a)), "zapfen", "zapfen%d" % i,
                   start=45, spitze=y - 0.22, unten_flach=("Eisen", 1))
    return n, maler, anker


# ================================================================================================================ Regal
EINBAND = {"einb_a": ("Altholz", 2), "einb_b": ("Rost", 1), "einb_c": ("Ranke", 1)}


def keilbuch(n, x0, x1, y0, y1, z0, z1, farbe, daten=0):
    """Stehendes Buch zwischen anderen: Ruecken und Oberschnitt, dahinter laeuft es schraeg zu (8 Dreiecke)."""
    P.zug(n, [(z1, y0), (z1, y1), (z0, y1)], x0, x1, farbe, "buch", still=(2,), seite=("Altholz", 1),
          enden=EINBAND[farbe], daten=daten)


ROLLEN = ((0.13, 1.262), (0.25, 1.262), (0.37, 1.262), (0.19, 1.362), (0.31, 1.362))


def rollen_maler(t):
    """Stapel aus fuenf Schriftrollen als ein Koerper: die Stirnseiten sind gemalt, mit Wickel und dunkler Fuge."""
    s = np.full(t.n, 3.0)
    s += 0.8 * (t.rauschen(16.0, 113) > 0.2)
    t.setzen(None, "Wachsleinen", s)
    d = np.min([np.hypot(t.mx - x, t.my - y) for x, y in ROLLEN], axis=0)
    stirn = np.abs(t.nz) > 0.8
    t.setzen(stirn, "Altholz", 1.5)
    t.setzen(stirn & (d < 0.056), "Wachsleinen", 3.0)
    t.setzen(stirn & (d < 0.040), "Wachsleinen", 4.6)
    t.setzen((np.abs(t.nz) < 0.3) & (np.abs(t.mz - 0.03) < 0.02), "Rost", 1.0)


def rollenstapel(n):
    um = [(0.25, 1.385), (0.19, 1.42), (0.128, 1.335), (0.070, 1.27), (0.09, 1.21), (0.41, 1.21), (0.430, 1.27),
          (0.372, 1.335), (0.31, 1.42)]
    P.platte(n, um, -0.14, 0.18, "rollen", "rollen", hinten=("Altholz", 2), still=(4,), seite=("Altholz", 2))


def sparschaedel(n, m, massstab=1.0, daten=0):
    """Schaedel fuers Regal, 26 Dreiecke; Gesicht gemalt wie bei prop_formen.kleinschaedel."""
    ab = len(n.flaechen)
    ringe = [[(s, y, zv * 0.9), (rx, y, 0.0), (0.0, y, -zh), (-rx, y, 0.0), (-s, y, zv * 0.9)]
             for y, s, rx, zv, zh in ((0.0, 0.038, 0.046, 0.068, 0.035), (0.118, 0.062, 0.084, 0.086, 0.092),
                                      (0.200, 0.036, 0.050, 0.044, 0.056))]
    F.loft(n, ringe, "kleinkopf", "kleinkopf", m=m @ Matrix.Scale(massstab, 4), daten=daten, unten_flach=("Altholz", 2))
    F.lokal(n, ab, m @ Matrix.Scale(massstab, 4))


VORN5, VORN4, VORN3 = (0, 60, 120, 180, 270), (0, 60, 120, 180), (0, 90, 180)

BUCHREIHE = ((0.085, 0.40, "einb_a"), (0.060, 0.34, "einb_b"), (0.095, 0.42, "einb_c"), (0.055, 0.31, "einb_a"),
             (0.075, 0.38, "einb_c"), (0.150, 0.345, "einb_b"))


def regal_maler():
    maler, anker = maler_von("regal")
    maler["rollen"] = rollen_maler
    maler["krug_lose"] = maler["krug2"]

    def kiste_mitte(t, grund=maler["kiste"]):                         # dieselbe Kiste, 0,44 m weiter links
        t.x = t.x + 0.44
        grund(t)
        t.x = t.x - 0.44
    maler["kiste_mitte"] = kiste_mitte

    def paar(grund, teilung, achse):
        """Zwei Buecher auf einem Koerper: dunkle Fuge, zweites in anderer Farbe."""
        def m(t):
            grund[0](t)
            zwei = (t.mx if achse == "x" else t.my) > teilung
            sub = PB.Texel(np.nonzero(zwei)[0], {k: getattr(t, k) for k in
                                                 ("x", "y", "z", "nx", "ny", "nz", "u", "v", "u0", "u1", "v0", "v1", "daten",
                                                  "mx", "my", "mz")})
            grund[1](sub)
            t.reihe[zwei], t.stufe[zwei] = sub.reihe, sub.stufe
            wert = t.mx if achse == "x" else t.my
            t.setzen((np.abs(wert - teilung) < PX * 0.7) & (t.ny < 0.7), "Altholz", 0.0)
        return m
    maler["paar"] = paar((maler["einb_b"], maler["einb_a"]), -0.66 + 0.37 + 0.065, "x")
    maler["folianten"] = paar((maler["einb_b"], maler["einb_c"]), 1.80, "y")
    return maler, anker


def knauf(n, s):
    F.doppelspitze(n, 0.052, 2.27, 2.375, 2.45, 4, lage(s * 0.73, 0, 0), "knauf", "knauf", start=45)


def boden_unten(n):
    P.zug(n, [(-0.21, 0.15), (0.23, 0.15), (0.23, 0.0)], -0.69, 0.69, "brett", "brett", still=(2,), seite=("Altholz", 2),
          enden=("Altholz", 2))


def gestell(n, rueckwand=True, ohne_boden=(), knaeufe=(-1, 1)):
    for s in (-1, 1):
        a, b = sorted((s * 0.69, s * 0.77))
        P.zug(n, [(-0.23, 0.0), (0.23, 0.0), (0.23, 2.06), (0.0, 2.32), (-0.23, 2.06)], a, b, "wange", "wange",
              still=(0, 4), seite=("Altholz", 2), teilen=True)
    for s in knaeufe:
        knauf(n, s)
    boden_unten(n)
    for i, y in ((1, 0.63), (2, 1.16), (3, 1.66)):
        if i not in ohne_boden:
            P.zug(n, [(-0.21, y + 0.05), (0.23, y + 0.05), (0.23, y)], -0.69, 0.69, "brett", "brett",
                  still=(2,) if i < 3 else (0,), seite=("Altholz", 3), enden=("Altholz", 2), daten=i)
    P.zug(n, [(-0.23, 2.09), (0.24, 2.09), (0.24, 2.02)], -0.69, 0.69, "brett", "deckel", still=(0,), seite=("Altholz", 3),
          enden=("Altholz", 2), daten=5)
    if rueckwand:
        P.zug(n, [(-0.20, 0.02), (-0.20, 2.085), (-0.23, 0.02)], -0.69, 0.69, "rueck", "rueck", still=(1, 2),
              seite=("Altholz", 1), enden=("Altholz", 1))
    k = n.neu()
    g = [Vector(p) for p in ((-0.40, 2.085, 0.19), (0.40, 2.085, 0.19), (0.0, 2.36, 0.19), (0.0, 2.085, 0.10))]
    n.flaeche(k, g[:3], "giebel", "giebel", [(p.x, p.y) for p in g[:3]])
    for a, b in ((0, 1), (1, 2), (2, 0)):
        n.flaeche(k, [g[a], g[b], g[3]], "giebel", flach("Altholz", 3))


def fach_unten(n):
    """Zwei Kruege und die Kiste."""
    F.ringform(n, [(0.145, 0.0), (0.195, 0.16), (0.085, 0.31), (0.10, 0.37)], 5, lage(-0.42, 0.15, 0.0), "krug", "krug0",
               winkel=VORN5, unten_flach=("Altholz", 1))
    F.ringform(n, [(0.105, 0.0), (0.145, 0.12), (0.060, 0.235), (0.078, 0.28)], 4, lage(-0.02, 0.15, 0.04), "krug2", "krug1",
               winkel=VORN4,
               unten_flach=("Altholz", 1))
    P.kloetze(n, 0.22, 0.62, 0.15, 0.40, -0.16, 0.155, "kiste", "kiste", verdeckt=("-y", "-z"))


def fach_oben(n, flaschen=2):
    """Krug, Flaschen, Folianten: ueber Augenhoehe, nur von vorn und unten zu sehen."""
    F.ringform(n, [(0.105, 0.0), (0.138, 0.13), (0.055, 0.27)], 4, lage(0.42, 1.71, 0.0), "krug", "krug3", winkel=VORN4,
               unten_flach=("Altholz", 1))
    for i, (x_, h) in enumerate(((-0.50, 0.29), (-0.36, 0.24))[:flaschen]):
        F.ringform(n, [(0.060, 0.0), (0.060, h * 0.58), (0.022, h * 0.75), (0.027, h)], 3, lage(x_, 1.71, 0.05), "flasche",
                   "flasche%d" % i, winkel=VORN3, unten_flach=("Altholz", 1))
    P.buch(n, -0.20, 0.20, 1.71, 1.87, -0.14, 0.13, "folianten", daten=13)


def liegende(n):
    P.buch(n, 0.22, 0.62, 0.68, 0.76, -0.14, 0.12, "einb_c", daten=10)
    keilbuch(n, 0.26, 0.59, 0.755, 0.83, -0.12, 0.11, "einb_a", daten=11)


def regal():
    maler, anker = regal_maler()
    n = Netz()
    n.gruppe("body")
    gestell(n)
    fach_unten(n)
    x = -0.66                                                         # Fach 1: Buecherreihe, eins schraeg, zwei liegend
    for i, (b_, h, farbe) in enumerate(BUCHREIHE):
        keilbuch(n, x, x + b_ - 0.004, 0.68, 0.68 + h, -0.14, 0.13 - 0.02 * (i % 2), farbe, daten=i)
        if b_ > 0.1:
            for f in n.flaechen[-5:]:
                f["tag"] = "paar"
        x += b_
    ab = len(n.flaechen)
    P.buch(n, 0.0, 0.07, 0.0, 0.36, -0.14, 0.12, "einb_b", daten=9)
    P.gedreht(n, ab, lage(x + 0.015, 0.685, 0.0) @ Matrix.Rotation(math.radians(17), 4, "Z"))
    liegende(n)
    sparschaedel(n, lage(-0.40, 1.21, 0.03, gier=4), 1.15)           # Fach 2: Schaedel, Buch, Schriftrollen
    keilbuch(n, -0.13, -0.05, 1.21, 1.50, -0.14, 0.10, "einb_c", daten=12)
    rollenstapel(n)
    fach_oben(n)
    return n, maler, anker


# ========================================================================================================= Buecherstapel
def foliant(n, m, w, d, h, farbe, feld, daten=0, voll=True, unterseite=False):
    """Liegendes Buch wie in der Vorlage. voll=False: der untere Deckel ist auf den Block gemalt, der obere steht ueber."""
    if voll:
        P.foliant(n, m, w, d, h, farbe, feld, daten=daten, unterseite=unterseite)
        return
    ab = len(n.flaechen)
    dk = min(0.018, h * 0.22)
    P.kloetze(n, -w / 2 + 0.018, w / 2 - 0.018, 0.0, h - dk, -d / 2, d / 2 - 0.018, "schnittu_" + farbe, feld + "s",
              verdeckt=("-y", "+y"), ersatz=("Altholz", 1), daten=daten)
    P.kloetze(n, -w / 2, w / 2, h - dk, h, -d / 2, d / 2, farbe, feld + "o", daten=daten)
    P.gedreht(n, ab, m)


def buecher_maler():
    maler, anker = maler_von("buecherstapel")
    for farbe, (reihe, stufe) in (("einb_a", ("Altholz", 3.0)), ("einb_b", ("Rost", 1.2)), ("einb_c", ("Ranke", 2.0))):
        def unten(t, grund=maler["schnitt_" + farbe], reihe=reihe, stufe=stufe):
            grund(t)
            t.setzen((t.v - t.v0 < 1.2 * PX) & (np.abs(t.ny) < 0.7), reihe, stufe)
        maler["schnittu_" + farbe] = unten
    return maler, anker


STAPEL = ((0.44, 0.33, 0.115, 8, 0.0, 0.0, 0), (0.40, 0.30, 0.095, -14, 0.015, 0.0, 1), (0.42, 0.31, 0.120, 3, -0.02, 0.01, 2),
          (0.34, 0.27, 0.085, 21, 0.01, -0.01, 0), (0.37, 0.28, 0.100, -7, -0.01, 0.0, 1), (0.32, 0.25, 0.095, 12, 0.02, 0.0, 2),
          (0.35, 0.27, 0.090, -18, -0.015, 0.01, 0), (0.30, 0.24, 0.105, 6, 0.01, -0.005, 1), (0.27, 0.21, 0.080, 27, -0.01, 0.0, 2))
FARBEN = ("einb_a", "einb_b", "einb_c")


def seite(n, s):
    """Aufgeschlagene Buchhaelfte: 16 Dreiecke."""
    um = [(0.004, 0.012), (0.184, 0.012), (0.176, 0.042), (0.085, 0.066), (0.004, 0.036)]
    um = [(s * x, y) for x, y in um]
    P.platte(n, um if s > 0 else um[::-1], -0.122, 0.122, "seiten", "seite%d" % (s + 1))


def offenes_buch(n):
    P.kloetze(n, -0.20, 0.20, 0.0, 0.014, -0.135, 0.135, "einb_b", "offen_d", verdeckt=("-y",), ersatz=("Altholz", 1))
    for s in (-1, 1):
        seite(n, s)


def lehnbuch(n):
    foliant(n, lage(-0.14, 0.027, 0.215, gier=-6) @ Matrix.Rotation(math.radians(-74), 4, "X")
            @ Matrix.Translation((0.0, -0.03, 0.15)), 0.27, 0.34, 0.075, "einb_a", "lehn", daten=12, unterseite=True)


def buecherstapel():
    maler, anker = buecher_maler()
    n = Netz()
    n.gruppe("body")
    y = 0.0
    for i, (w, d, h, gier, dx, dz, f) in enumerate(STAPEL):
        foliant(n, lage(-0.18 + dx, y, -0.04 + dz, gier=gier), w, d, h, FARBEN[f], "a%d" % i, daten=i, voll=i in (3, 6, 8))
        y += h
    y2 = 0.0
    for i, (w, d, h, gier, f) in enumerate(((0.38, 0.29, 0.10, -20, 2), (0.34, 0.26, 0.085, -8, 0))):
        foliant(n, lage(0.27, y2, 0.03, gier=gier), w, d, h, FARBEN[f], "b%d" % i, daten=7 + i, voll=i == 1)
        y2 += h
    ab = len(n.flaechen)
    offenes_buch(n)
    P.gedreht(n, ab, lage(0.27, y2, 0.03, gier=14))
    lehnbuch(n)
    return n, maler, anker


# ============================================================================================================== Zustaende
# Gleiche Knoten wie heil (P10). Die Truemmer bleiben in der Grundflaeche des heilen Stuecks und liegen auf.
BRUCH = ("Altholz", 6)                                  # frische Bruchkante: hell, das traegt im Nebel


def leer(heil):
    n = Netz()
    n.zone = BB.zone_von(heil)
    n.gruppe("body")
    return n


def um(punkt, achse, grad):
    """Drehung um eine Achse durch punkt. z: positiv hebt +x, x: positiv kippt +y nach +z, y: Gieren."""
    p = Vector(punkt)
    return Matrix.Translation(p) @ Matrix.Rotation(math.radians(grad), 4, achse.upper()) @ Matrix.Translation(-p)


def auflegen(n, v, x, z, gier=0.0, nick=0.0, roll=0.0, hoch=1.5, ruhen=True):
    BB.legen(n, v, x=x, z=z, gier=gier, nick=nick, roll=roll, hoch=hoch, ruhen=ruhen)
    if "--teile" in sys.argv:                                          # Suche: welches Teil ragt hinaus oder zu tief?
        p = [q for f in n.flaechen[v:] for q in f["pts"]]
        print("TEIL v=%d x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (v, *[g(q[i] for q in p) for i in range(3) for g in (min, max)]),
              "zone", [round(c, 3) for c in n.zone])


def brett(n, laenge, breite, dicke, seed, m, tag, feld, zacke=0.09, spalten=3, beide=False):
    """Gesplittertes Brett (Laenge x, Breite z, Dicke y), gezackt am rechten Ende oder an beiden."""
    sp = BB.enden(laenge, breite, seed, spalten, links=zacke if beide else 0.0, rechts=zacke)
    (BB.brett if beide else BB.brett_schlank)(n, sp, dicke, m, tag, F.neu(feld), daten=seed, **({"links": True} if beide else {}))


def stange(n, laenge, tag="stange"):
    """Abgebrochene Stange entlang x, das rechte Ende laeuft in einen Splitter aus: 10 Dreiecke."""
    F.dreikantzug(n, [(-laenge / 2, 0, 0), (laenge * 0.40, 0, 0), (laenge / 2, 0.012, 0.01)], 0.085, 0.075, (0, 1, 0), tag,
                  "stange", spitz=True)


def karren_angeschlagen():
    """Das rechte Rad ist unten weggebrochen: der Karren steht schief auf dem linken Rad und dem Speichenstumpf, die rechte
    Deichsel ist abgebrochen und liegt mit dem Felgenstueck davor."""
    heil, maler, anker = karren()
    n = leer(heil)
    rad(n, -1)
    nach_rad = len(n.flaechen)
    achse(n)
    kasten(n)
    for s in (-1, 1):
        for z in (-0.86, -0.14, 0.50):
            if (s, z) == (1, -0.14):                                  # abgeknickt
                F.tetrastab(n, (0.462, 0.57, z), (0.485, 0.80, z), 0.075, 0.055, (1, 0, 0), "balken", F.neu("runge"))
            else:
                runge(n, s, z)
    for i, weg in ((0, (0.12, 0, 0)), (1, (0.05, 0, 0.04)), (2, (0.10, -0.01, 0))):                     # verrutscht
        x, z, gier, y = SAECKE[i]
        sack_liegend(n, lage(x + weg[0], 0.66 + y + weg[1], z + weg[2], gier=gier), False, i)
    v_deichsel = len(n.flaechen)
    deichsel(n, -1)
    nach_deichsel = len(n.flaechen)
    m_rad = lage(P.RAD_X, P.RAD_R, P.RAD_Z, roll=90)
    lose = um((P.RAD_X, P.RAD_R, P.RAD_Z), "z", NEIGUNG)
    v_rad = len(n.flaechen)
    reifen(n, -1, [-108 + 36 * i for i in range(7)], "bogen")
    for g in (12, 57, 102, 282, 327):
        radspeiche(n, g)
    nabe(n, -1)
    P.gedreht(n, v_rad, m_rad)
    BB.bewegen(n, v_rad, lose)
    F.tetrastab(n, (0.34, 0.60, 0.50), (0.318, 0.475, 0.80), 0.085, 0.075, (0, 1, 0), "balken", F.neu("stumpf"))
    T = um((-P.RAD_X, 0.0, 0.0), "z", -NEIGUNG)                       # alles kippt um die Standflaeche des linken Rades
    BB.bewegen(n, 0, T)
    lo = min(p.y for f in n.flaechen[:nach_rad] for p in f["pts"])
    dx = min(0.0, n.zone[1] - max(p.x for f in n.flaechen for p in f["pts"]))
    schub = Matrix.Translation((dx, -lo, 0))
    BB.bewegen(n, 0, schub)
    T = schub @ T
    for f in n.flaechen[v_deichsel:nach_deichsel]:
        f["pts"] = [Vector((p.x, max(p.y, 0.0), p.z)) for p in f["pts"]]
    mitte = T @ Vector((P.RAD_X, P.RAD_R, P.RAD_Z))
    dreh = (T @ lose @ m_rad).to_3x3()
    quer = dreh @ Vector((0, 1, 0))
    for grad, lang in ((147, 0.19), (192, None), (237, 0.16)):         # der mittlere Stumpf traegt die rechte Seite
        a = math.radians(grad)
        d = (dreh @ Vector((math.cos(a), 0.0, math.sin(a)))).normalized()
        lang = lang or (mitte.y - 0.012) / -d.y
        F.tetrastab(n, mitte + d * 0.05, mitte + d * lang, 0.066, 0.06, quer, "balken", F.neu("stumpf"))
    v = len(n.flaechen)                                               # am Boden
    reifen(n, 1, [128 + 34 * i for i in range(4)], "felge_los", 1)
    for g, innen in ((150, 0.22), (205, 0.17)):
        radspeiche(n, g, 0.455, innen, "sp_los")
    auflegen(n, v, 0.20, 1.02, gier=108)
    v = len(n.flaechen)
    stange(n, 0.80)
    auflegen(n, v, 0.50, 1.28, gier=-74)
    v = len(n.flaechen)
    F.dreikantzug(n, [(-0.22, 0, 0), (0.22, 0, 0)], 0.07, 0.06, (0, 1, 0), "stange", "holm")
    auflegen(n, v, 0.02, 1.50, gier=22)
    v = sack_stehend(n, lage(), liegt=True)
    auflegen(n, v, 0.34, 0.36, gier=12, roll=84, hoch=0.3)
    v = spaten(n)
    BB.bewegen(n, v, um((0.20, 0.67, 0.42), "x", 90))
    auflegen(n, v, -0.30, 0.90, gier=-12, hoch=0.5)
    return n, maler, anker


NEIGUNG = 14.0                                                          # so weit sackt die rechte Seite ab


def karren_zerbrochen():
    """Zusammengebrochen: das linke Rad steht noch, die Ladeflaeche ist nach rechts auf den Boden gesackt, das rechte Rad
    liegt flach davor."""
    heil, maler, anker = karren()
    n = leer(heil)
    rad(n, -1)
    achse(n, frei=True)
    v = len(n.flaechen)
    P.kloetze(n, -0.45, 0.0, 0.62, 0.66, -0.94, 0.60, "boden", "boden", ersatz=("Altholz", 1), verdeckt=("-y",))
    P.kloetze(n, -0.45, -0.40, 0.66, 0.90, -0.94, 0.60, "wand", "bord", daten=5)
    P.kloetze(n, -0.40, 0.0, 0.66, 0.88, -0.94, -0.89, "wand", "heck", daten=7)
    P.kloetze(n, -0.40, 0.06, 0.66, 0.86, 0.55, 0.60, "wand", "front", daten=9)
    for z in (-0.86, -0.14, 0.50):
        runge(n, -1, z)
    for i, (x0, x1, z1) in enumerate(((0.004, 0.22, -0.10), (0.224, 0.44, -0.42))):
        brett(n, z1 + 0.94, x1 - x0, 0.04, 30 + i, lage((x0 + x1) / 2, 0.64, (z1 - 0.94) / 2, gier=-90), "boden", "kurz", 0.14)
    brett(n, 0.56, 0.24, 0.05, 3, lage(0.425, 0.78, -0.66, gier=-90) @ Matrix.Rotation(math.radians(90), 4, "X"), "wand",
          "bordrest", 0.14)
    for i in (0, 2):
        x, z, gier, y = SAECKE[i]
        sack_liegend(n, lage(x, 0.66 + y * 0.9, z, gier=gier), i == 2, i)
    BB.bewegen(n, v, um((-0.46, 0.55, 0.0), "z", -27))
    tief = min(p.y for f in n.flaechen[v:] for p in f["pts"])
    BB.bewegen(n, v, Matrix.Translation((0.02, -tief, 0)))
    v = rad(n, 1, tuple(g for i, g in enumerate(SPEICHEN) if i != 4))  # eine Speiche fehlt
    BB.bewegen(n, v, um((P.RAD_X, P.RAD_R, P.RAD_Z), "z", 90))
    BB.legen(n, v, x=0.10, z=1.12, gier=14, hoch=0.5, faellt=False)
    BB.aufsetzen(n, v)
    v = len(n.flaechen)
    deichsel(n, -1)
    BB.bewegen(n, v, um((-0.30, 0.0, 0.45), "y", -5) @ um((-0.30, 0.60, 0.45), "x", 10))
    BB.aufsetzen(n, v)
    for lang, x, z, gier, roll in ((0.52, 0.28, 0.66, -82, 32), (0.60, 0.34, 1.30, -66, 0)):
        v = len(n.flaechen)
        stange(n, lang)
        auflegen(n, v, x, z, gier=gier, roll=roll, ruhen=roll == 0)
    v = sack_liegend(n, lage(), False, 1)
    auflegen(n, v, 0.42, -0.42, gier=25, roll=-24, hoch=0.9)
    v = sack_stehend(n, lage(), liegt=True)
    auflegen(n, v, 0.44, 0.22, gier=-30, roll=86, hoch=0.9)
    v = spaten(n)
    BB.bewegen(n, v, um((0.20, 0.67, 0.42), "x", 90))
    auflegen(n, v, -0.30, 0.55, gier=-28, hoch=1.6)
    for x, z, lang, gier, seed in ((0.40, -0.90, 0.50, 20, 61), (-0.38, 0.98, 0.46, -48, 62)):
        v = len(n.flaechen)
        brett(n, lang, 0.17, 0.045, seed, lage(), "wand", "los", beide=True)
        auflegen(n, v, x, z, gier=gier)
    return n, maler, anker


# ------------------------------------------------------------------------------------------------------------------ Regal
def zackenwand(n, punkte, y, feld, hinten=-0.23, vorn=-0.20):
    """Stueck Rueckwand: punkte [(x, Hoehe)] ist die gebrochene Kante, y die gerade. Hinten laeuft es in einen Punkt zu
    (an der Wand nie zu sehen): 4 Dreiecke je Spalte + 2."""
    k, f = n.neu(), F.neu(feld)
    a = [Vector((x, y, vorn)) for x, _ in punkte]
    b = [Vector((x, h, vorn)) for x, h in punkte]
    for i in range(len(punkte) - 1):
        q = [a[i], a[i + 1], b[i + 1], b[i]]
        n.flaeche(k, q, "rueck", f, [(p.x, p.y) for p in q])
    rand = a + b[::-1]
    hoch = sum(h for _, h in punkte) / len(punkte)
    spitze = Vector(((punkte[0][0] + punkte[-1][0]) / 2, y + (hoch - y) * 0.15, hinten))   # sieht jede Ecke
    for i, p in enumerate(rand):
        q = rand[(i + 1) % len(rand)]
        kante = len(a) <= i < len(rand) - 1 and max(p.y, q.y) < 2.05
        n.flaeche(k, [p, q, spitze], "rueck", flach(*(BRUCH if kante else ("Altholz", 1))))


def rolle(n, daten=0):
    """Eine lose Schriftrolle entlang z."""
    P.stab(n, [(0, 0, -0.16), (0, 0, 0.16)], 0.055, 5, "rolle", "rolle", daten=daten)


def buch_los(n, farbe, breit, hoch, tief, daten):
    v = len(n.flaechen)
    P.buch(n, -breit / 2, breit / 2, 0.0, hoch, -tief / 2, tief / 2, farbe, daten=daten)
    return v


SCHERE, ENGER = 0.07, 0.875                                            # verzogenes Regal: Neigung, Breite


def regal_angeschlagen():
    """Der dritte Boden ist in der Mitte durchgebrochen und haengt als V auf den Boden darunter, sein Inhalt ist in den
    Knick gerutscht. Darueber klafft die Rueckwand, das Gestell steht schief, ein Knauf ist abgefallen."""
    heil, maler, anker = regal()
    n = leer(heil)
    gestell(n, rueckwand=False, ohne_boden=(2,), knaeufe=(-1,))
    for x0, x1 in ((-0.69, -0.345), (0.345, 0.69)):
        zackenwand(n, [(x0, 2.085), (x1, 2.085)], 0.02, "rueck")
    zackenwand(n, [(-0.345, 0.98), (-0.13, 0.72), (0.06, 0.92), (0.345, 1.16)], 0.02, "rueck")
    zackenwand(n, [(-0.345, 1.76), (-0.12, 1.93), (0.345, 1.74)], 2.085, "rueck")
    fach_unten(n)
    fach_oben(n, flaschen=1)
    for i in (0, 1):
        b_, h, farbe = BUCHREIHE[i]
        keilbuch(n, -0.66 + (0.085 if i else 0), -0.66 + (0.141 if i else 0.081), 0.68, 0.68 + h, -0.14, 0.13 - 0.02 * i,
                 farbe, daten=i)
    liegende(n)
    for x0, x1, seed in ((-0.69, -0.02, 91), (0.69, 0.07, 92)):        # das V
        a, b = Vector((x0, 1.185, 0.01)), Vector((x1, 0.765, 0.01))
        w = math.degrees(math.atan2(b.y - a.y, b.x - a.x))
        brett(n, (b - a).length, 0.43, 0.05, seed, lage(*((a + b) / 2), roll=w), "brett", "v", 0.11, spalten=2)
    v = buch_los(n, "einb_c", 0.085, 0.33, 0.22, 50)
    auflegen(n, v, -0.36, 0.08, gier=20, roll=90, hoch=0.75)
    v = buch_los(n, "einb_b", 0.065, 0.34, 0.22, 52)
    auflegen(n, v, 0.12, 0.08, gier=-60, roll=90, hoch=0.75)
    for x, z, gier in ((-0.20, 0.02, 80), (0.16, 0.0, 104)):
        v = len(n.flaechen)
        rolle(n)
        auflegen(n, v, x, z, gier=gier, hoch=1.35)
    v = len(n.flaechen)
    sparschaedel(n, lage(), 1.15)
    auflegen(n, v, 0.0, 0.08, gier=-24, roll=16, hoch=1.4)
    BB.verformen(n, 0, lambda p: Vector((p.x * ENGER + SCHERE * (p.y - 1.2), p.y, p.z)))
    v = len(n.flaechen)
    knauf(n, 1)
    auflegen(n, v, 0.56, 0.18, gier=30, roll=90, hoch=0.3)
    return n, maler, anker


def regal_zerbrochen():
    """Zusammengebrochen: vom Gestell stehen zwei Stuempfe, Boeden und die obere Wange liegen uebereinander, Deckel und
    Giebel sind nach rechts abgerutscht, Buecher, Rollen und der Schaedel liegen dazwischen."""
    heil, maler, anker = regal()
    n = leer(heil)
    boden_unten(n)
    P.kloetze(n, -0.22, 0.18, 0.15, 0.40, -0.16, 0.155, "kiste_mitte", "kiste", verdeckt=("-y",))
    for x0, x1, hoch, d in ((-0.77, -0.69, 0.70, 0), (0.69, 0.77, 0.34, 1)):
        for z0, z1, h0, h1 in ((-0.23, -0.02, hoch + 0.20, hoch - 0.10), (-0.02, 0.23, hoch + 0.08, hoch - 0.16)):
            grund = [(x0, z0), (x0, z1), (x1, z1), (x1, z0)]
            F.loft(n, [[(x, 0.0, z) for x, z in grund], [(x, h0 if z == z0 else h1, z) for x, z in grund]], "wange", "stumpf",
                   daten=d, unten_flach=("Altholz", 1), oben_flach=BRUCH)
    zackenwand(n, [(-0.69, 0.62), (-0.52, 0.42), (-0.345, 0.36)], 0.02, "rueck")
    zackenwand(n, [(0.52, 0.22), (0.69, 0.33)], 0.02, "rueck")
    v = len(n.flaechen)
    F.ringform(n, [(0.09, 0.0), (0.14, 0.08), (0.12, 0.19), (0.06, 0.24), (0.075, 0.28)], 6, lage(), "krug_lose", "krug")
    auflegen(n, v, -0.42, 0.04, gier=20, roll=96, hoch=0.6)
    for i, (farbe, breit, hoch, x, z, gier) in enumerate((("einb_a", 0.085, 0.40, 0.42, 0.04, 66),
                                                          ("einb_c", 0.095, 0.42, -0.08, 0.02, -30))):
        auflegen(n, buch_los(n, farbe, breit, hoch, 0.22, 40 + i), x, z, gier=gier, roll=90, hoch=0.9)
    for x, z, gier in ((0.50, 0.12, 64), (0.30, -0.10, 18)):
        v = len(n.flaechen)
        rolle(n)
        auflegen(n, v, x, z, gier=gier, hoch=0.5)
    for lang, seed, wie in ((1.22, 71, dict(x=0.04, z=-0.11, gier=6, roll=15, hoch=0.8)),
                            (1.30, 72, dict(x=-0.06, z=0.10, gier=-7, roll=-18, hoch=0.8))):
        v = len(n.flaechen)
        brett(n, lang, 0.19, 0.05, seed, lage(), "brett", "boden", 0.12, beide=True)
        auflegen(n, v, **wie)
    v = len(n.flaechen)                                                # obere Haelfte der rechten Wange samt Knauf
    F.strang(n, [(-0.22, 1.20), (0.22, 1.34), (0.22, 2.06), (0.0, 2.32), (-0.22, 2.06)], 0.69, 0.77, "wange", "kopf", daten=1)
    knauf(n, 1)
    auflegen(n, v, x=-0.02, z=-0.02, roll=73, hoch=0.7)
    v = len(n.flaechen)
    brett(n, 0.70, 0.34, 0.06, 73, lage(), "brett", "deckel", 0.13, beide=True)
    auflegen(n, v, x=0.28, z=-0.07, gier=-10, roll=-22, hoch=1.1)
    v = len(n.flaechen)
    P.platte(n, [(-0.40, 2.09), (0.40, 2.09), (0.0, 2.36)], -0.025, 0.025, "giebel", "giebel", seite=("Altholz", 4))
    BB.bewegen(n, v, Matrix.Translation(-BB.mitte(n, v)))
    auflegen(n, v, x=0.32, z=0.16, gier=10, nick=-16, roll=-26, hoch=1.1, ruhen=False)
    for i, (farbe, breit, hoch, x, z, gier) in enumerate((("einb_b", 0.075, 0.36, -0.40, 0.07, 24),
                                                          ("einb_a", 0.065, 0.34, 0.14, 0.10, 62),
                                                          ("einb_c", 0.085, 0.33, -0.56, -0.08, -40),
                                                          ("einb_b", 0.070, 0.30, 0.06, -0.10, -30))):
        auflegen(n, buch_los(n, farbe, breit, hoch, 0.22, 42 + i), x, z, gier=gier, roll=90, hoch=0.9)
    v = len(n.flaechen)
    sparschaedel(n, lage(), 1.15)
    auflegen(n, v, x=-0.30, z=0.09, gier=-28, roll=14, hoch=1.0)
    return n, maler, anker


# ---------------------------------------------------------------------------------------------------------- Buecherstapel
def blatt(n, b=0.15, l=0.20, daten=0):
    """Loses Blatt: flache Pyramide, die Mitte woelbt sich (6 Dreiecke)."""
    k, f = n.neu(), F.neu("blatt")
    e = [Vector((x * b / 2, 0.0, z * l / 2)) for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    o = Vector((0.02, 0.014, -0.01))
    n.flaeche(k, e[::-1], "blatt", flach("Wachsleinen", 1))
    for i in range(4):
        q = [e[i], e[(i + 1) % 4], o]
        n.flaeche(k, q, "blatt", f, [(p.x, p.z) for p in q], daten)


def blatt_maler(t):
    """Herausgerissenes Blatt: Zeilen, dunkler Rand unten; jedes mit eigener Helligkeit."""
    s = 2.8 + 0.5 * np.mod(t.daten, 3)
    s = s - 0.9 * (t.rauschen(9.0, 131) > 0.3)
    t.setzen(None, "Wachsleinen", s)
    innen = (np.abs(t.mx) < 0.052) & (np.abs(t.mz) < 0.075)
    t.setzen(innen & (np.mod(t.mz + 0.08, 0.042) < 1.2 * PX), "Altholz", 4.0)


def dachbuch(n, farbe, w, d, h, daten):
    """Aufgeklappt aufs Gesicht gefallen: zwei Deckel als Dach, vorn und hinten die aufgefaecherten Seiten (8 Dreiecke)."""
    ab = len(n.flaechen)
    P.platte(n, [(-w / 2, 0.0), (w / 2, 0.0), (0.0, h)], -d / 2, d / 2, farbe, "dach", daten=daten, still=(0,),
             seite=("Altholz", 1))
    for f in n.flaechen[ab:ab + 2]:
        f["tag"] = "faecher"


def faecher_maler(t):
    """Schnitt des aufgeklappten Buchs: Seiten laufen zum Ruecken zusammen, aussen der Deckel."""
    w = np.arctan2(np.abs(t.mx), np.maximum(t.v1 - t.my, 0.004))
    s = np.where(np.mod(w / 0.16, 1.0) < 0.4, 2.2, 4.4)
    t.setzen(None, "Wachsleinen", s)
    h = np.maximum(t.v1 - t.v0, 0.01)
    t.setzen(np.abs(t.mx) > (t.v1 - t.my) / h * np.maximum(np.abs(t.u0), t.u1) - 1.6 * PX, "Altholz", 2.0)


def buecherstapel_zerbrochen():
    """Der Turm ist umgefallen und liegt als flacher Haufen: links noch drei Baende uebereinander, rechts die
    herabgerutschten, einer bruecket beide, zwei lehnen vorn daran. Das offene Buch ist in zwei Haelften gerissen."""
    heil, maler, anker = buecherstapel()
    maler.update({"blatt": blatt_maler, "faecher": faecher_maler})
    n = leer(heil)

    def stehen(i, x, y, z, gier, voll=False, nick=0.0, roll=0.0):
        w, d, h, _, _, _, f = STAPEL[i]
        foliant(n, lage(x, y, z, gier=gier, nick=nick, roll=roll), w, d, h, FARBEN[f], "a%d" % i, daten=i, voll=voll,
                unterseite=bool(nick or roll))
        return y + h
    y = stehen(0, -0.17, 0.0, -0.035, 8)
    y = stehen(1, -0.16, y, -0.02, -16)
    stehen(5, -0.22, y, -0.02, 22)
    y = stehen(2, 0.225, 0.0, -0.03, -7)
    stehen(4, 0.25, y, -0.045, 17)

    def band(w, d, h, farbe, feld, daten, x, z, hoch=0.9, **dreh):
        v = len(n.flaechen)
        foliant(n, lage(), w, d, h, farbe, feld, daten=daten, voll=False, unterseite=True)
        auflegen(n, v, x, z, hoch=hoch, **dreh)
    band(*STAPEL[3][:3], "einb_a", "a3", 3, 0.03, -0.05, gier=28)                 # bruecket beide Haufen
    band(*STAPEL[8][:3], "einb_c", "a8", 8, 0.29, -0.06, gier=-30)
    v = len(n.flaechen)                                                           # lehnt vorn am linken Haufen
    foliant(n, lage(-0.26, 0.030, 0.185, gier=10) @ Matrix.Rotation(math.radians(-66), 4, "X")
            @ Matrix.Translation((0.0, -0.03, 0.13)), 0.25, 0.27, 0.075, "einb_b", "lehn", daten=12, unterseite=True)
    BB.aufsetzen(n, v)
    band(0.27, 0.21, 0.075, "einb_a", "b0", 7, 0.30, 0.17, hoch=0.06, gier=-18)   # rutscht nach vorn aus
    v = len(n.flaechen)
    dachbuch(n, "einb_c", 0.30, 0.20, 0.085, 9)
    auflegen(n, v, 0.02, 0.18, gier=32, hoch=0.06)
    for s, x, z, gier, hoch in ((1, 0.30, 0.185, 82, 0.3), (-1, -0.20, -0.06, -28, 0.9)):   # das offene Buch, zerrissen
        v = len(n.flaechen)
        P.kloetze(n, *sorted((0.0, s * 0.20)), 0.0, 0.014, -0.135, 0.135, "einb_b", "halb", verdeckt=("-y",),
                  ersatz=("Altholz", 1))
        seite(n, s)
        auflegen(n, v, x, z, gier=gier, hoch=hoch, ruhen=s < 0)
    for i, (x, z, gier) in enumerate(((-0.10, 0.20, 20), (0.13, 0.20, 75), (0.38, -0.14, 10), (0.03, -0.10, -40),
                                      (-0.34, 0.02, 50))):
        v = len(n.flaechen)
        blatt(n, daten=i)
        auflegen(n, v, x, z, gier=gier, hoch=0.9)
    return n, maler, anker


# ================================================================================================================ Ausgabe
STUECKE = {"kamin": kamin, "karren": karren, "karren_angeschlagen": karren_angeschlagen,
           "karren_zerbrochen": karren_zerbrochen, "kronleuchter": kronleuchter, "regal": regal,
           "regal_angeschlagen": regal_angeschlagen, "regal_zerbrochen": regal_zerbrochen, "buecherstapel": buecherstapel,
           "buecherstapel_zerbrochen": buecherstapel_zerbrochen}
GRENZE = {"heil": 400, "angeschlagen": 400, "zerbrochen": 600}


def bauen(name, ordner, schattiert=True):
    """Wie props.bauen (Ansatzpunkte, 32 Farben), nur mit den Stuecken von hier."""
    P.STUECKE[name] = STUECKE[name]
    try:
        return P.bauen(name, ordner, schattiert)
    finally:
        P.STUECKE.pop(name)
        P.STUECKE.update(VORLAGE)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(argv[argv.index("--ordner") + 1]) if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    liste = []
    for name in nur:
        bpy.ops.wm.read_factory_settings(use_empty=True)          # je Stueck frisch: gleiche Namen, gleiche Datei
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        zu = GRENZE.get(name.rsplit("_", 1)[-1], GRENZE["heil"])
        print("MODELL %s masse=%s unten=%s dreiecke=%d (%s %d) atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], "UEBER" if z["dreiecke"] > zu else "bis", zu, z["atlas"], z["ppm"],
            z["farben"], z["knoten"]))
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
