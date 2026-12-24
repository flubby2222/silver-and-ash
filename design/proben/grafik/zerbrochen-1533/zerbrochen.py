"""Zerbrochene Zustaende zu den Props-Paketen 2, 3 und 4 (Issue #1533).

Aufruf: blender --background --python-exit-code 1 --python zerbrochen.py [-- --flach --nur teller_zerbrochen,...]
Schreibt je Modell <name>.glb/.png und kennzahlen.json nach modell/. Gleiche Knotennamen und Drehpunkte wie beim
heilen Stueck (P10), gleiche Palette, gleiche Maler. Koordinaten wie im Spiel (y oben, z vorn).

Holz und Ton zerbrechen: Sargstapel, Strohbett, Holzteller mit Tonkrug, Karren, Regal, Betbank. Dazu eine
Zwischenstufe "angeschlagen" fuer die schweren Moebel (Karren, Regal, Betbank) und, als Vorschlag zur Teilung des
Sargstapels, ein einzelner Sarg heil (sarg) und zerbrochen (sarg_zerbrochen).

Wenige grosse, erkennbare Reste statt vieler Splitter (Lehre aus #1521). Jedes Teil ist ein geschlossener Koerper.
"""
import importlib.util
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
PROBEN = os.path.abspath(os.path.join(HIER, ".."))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", "tools", "models")))


def modul(name, pfad):
    spec = importlib.util.spec_from_file_location(name, os.path.join(PROBEN, pfad))
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


P2 = modul("paket2", "props-paket2-1465/runde2/props.py")          # setzt auch die grossen Atlasgroessen
P3 = modul("paket3", "props-paket3-1473/runde2/props.py")
P4 = modul("paket4", "props-paket4-1516/props.py")
S = P2.R1                                                           # Sarg-Bausteine stehen in Runde 1
import bruch_bausteine as BB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import prop_maler as M  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

PX = M.PX
BRUCH = ("Altholz", 6)                                  # frische Bruchkante: hell, das traegt im Nebel
INNEN = ("Altholz", 3)


# ================================================================================================================ Helfer
def leer(heil):
    """Leeres Netz mit der Zone und den Drehpunkten des heilen Stuecks."""
    n = Netz()
    n.zone = BB.zone_von(heil)
    for name, p in heil.drehpunkte.items():
        n.drehpunkte[name] = p.copy()
    n.knoten = next(iter(heil.drehpunkte))
    return n


def knoten(n, name):
    n.knoten = name


def anfang(n):
    return len(n.flaechen)


def koerper(netz):
    """{Koerpernummer: [Flaechen]} in Baureihenfolge."""
    k = {}
    for f in netz.flaechen:
        k.setdefault(f["k"], []).append(f)
    return k


def holen(n, teile, *nummern):
    """Koerper aus dem heilen Netz unveraendert uebernehmen (gleicher Ort, gleiche Maserung). Liefert den Anfang."""
    v = anfang(n)
    for nr in nummern:
        k = n.neu()
        for f in teile[nr]:
            g = dict(f)
            g["pts"] = [p.copy() for p in f["pts"]]
            if "mal" in f:
                g["mal"] = [p.copy() for p in f["mal"]]
            g["k"] = k
            n.flaechen.append(g)
    return v


def um(punkt, achse, grad):
    """Drehung um eine Achse durch punkt. z: positiv hebt +x, x: positiv kippt +y nach +z, y: Gieren."""
    p = Vector(punkt)
    return Matrix.Translation(p) @ Matrix.Rotation(math.radians(grad), 4, achse.upper()) @ Matrix.Translation(-p)


def flaechen_umriss(grund):
    return sum(grund[i][0] * grund[(i + 1) % len(grund)][1] - grund[(i + 1) % len(grund)][0] * grund[i][1]
               for i in range(len(grund))) / 2


def klotz(n, grund, y0, y1, tag, feld, daten=0, unten=None, oben=None):
    """Geschlossener Koerper ueber dem Umriss [(x, z)], Boden y0 und Deckel y1 je Punkt (Zahl oder Liste)."""
    N = len(grund)
    a = [y0] * N if isinstance(y0, (int, float)) else list(y0)
    b = [y1] * N if isinstance(y1, (int, float)) else list(y1)
    g = list(grund)
    if flaechen_umriss(g) < 0:
        g, a, b = g[::-1], a[::-1], b[::-1]
    F.loft(n, [[(x, a[i], z) for i, (x, z) in enumerate(g)], [(x, b[i], z) for i, (x, z) in enumerate(g)]], tag, feld,
           daten=daten, unten_flach=unten, oben_flach=oben)


def kappen(umriss, achse, wert, groesser):
    """Konvexen Umriss [(x, z)] an der Geraden achse=wert abschneiden (Sutherland-Hodgman, eine Kante)."""
    aus = []
    for i, p in enumerate(umriss):
        q = umriss[(i + 1) % len(umriss)]
        ip = (p[achse] >= wert) == groesser
        iq = (q[achse] >= wert) == groesser
        if ip:
            aus.append(p)
        if ip != iq:
            t = (wert - p[achse]) / (q[achse] - p[achse])
            aus.append(tuple(p[j] + (q[j] - p[j]) * t for j in (0, 1)))
    return aus


def bruchflaechen(n, v, praed, farbe=BRUCH):
    """Flaechen ab v, deren Punkte alle praed(p) erfuellen, als frische Bruchkante faerben."""
    for f in n.flaechen[v:]:
        if all(praed(p) for p in f["pts"]):
            f["feld"] = flach(*farbe)


def brettstueck(n, laenge, breite, dicke, seed, m, tag, feld, daten=0, links=True, rechts=True, zacke=0.09):
    """Gesplittertes Brett (Laenge x, Breite z, Dicke y) in der Lage m."""
    sp = BB.enden(laenge, breite, seed, 3, links=zacke if links else 0.0, rechts=zacke if rechts else 0.0)
    BB.brett(n, sp, dicke, m, tag, feld, daten=daten, links=links, rechts=rechts)


def brett_zwischen(n, x0, y0, x1, y1, z, breite, dicke, seed, tag, feld, bruch_links, bruch_rechts, zacke=0.09):
    """Gesplittertes Brett von (x0, y0) nach (x1, y1) in der Hoehe seiner Mitte, Breite entlang z."""
    dx, dy = x1 - x0, y1 - y0
    m = lage((x0 + x1) / 2, (y0 + y1) / 2, z, roll=math.degrees(math.atan2(dy, dx)))
    brettstueck(n, math.hypot(dx, dy), breite, dicke, seed, m, tag, feld, daten=seed, links=bruch_links,
                rechts=bruch_rechts, zacke=zacke)


def auflegen(n, v, x, z, gier=0.0, nick=0.0, roll=0.0, hoch=1.5, ruhen=True):
    BB.legen(n, v, x=x, z=z, gier=gier, nick=nick, roll=roll, hoch=hoch, ruhen=ruhen)


# ================================================================================================================== Sarg
def sarg_halb(x):
    """Halbe Sargbreite an der Stelle x (Umriss wie props-paket2-1465)."""
    import numpy as np
    return float(np.interp(x, (-0.925, 0.34, 0.925), (0.175, 0.31, 0.22)))


DICK = 0.04


def sarg_wand(n, seite, punkte, daten, feld="korpus", innen_farbe=None):
    """Laengswand auf der Seite seite (+1 vorn, -1 hinten): punkte [(x, Hoehe)], Oberkante gezackt und hell."""
    for (x0, h0), (x1, h1) in zip(punkte, punkte[1:]):
        g = [(x0, seite * (sarg_halb(x0) - DICK)), (x1, seite * (sarg_halb(x1) - DICK)), (x1, seite * sarg_halb(x1)),
             (x0, seite * sarg_halb(x0))]
        v = anfang(n)
        klotz(n, g, 0.035, [h0, h1, h1, h0], "seiten", feld, daten=daten, oben=BRUCH)
        if innen_farbe:
            for f in n.flaechen[v:]:
                if all(abs(abs(p.z) - (sarg_halb(p.x) - DICK)) < 1e-4 for p in f["pts"]):
                    f["feld"] = flach(*innen_farbe)


def sarg_boden(n, x0, x1, daten, y=0.04):
    g = kappen(kappen(list(S.UMRISS), 0, x0, True), 0, x1, False)
    klotz(n, g, 0.0, y, "seiten", "boden", daten=daten)
    for f in n.flaechen[-len(g) - 2:]:                               # Deckflaeche innen: dunkles Holz
        if all(abs(p.y - y) < 1e-4 for p in f["pts"]):
            f["feld"] = flach(*INNEN)


def futter(n, x0, x1, daten, lagen=(0.075, 0.095, 0.065, 0.088), rand=0.012):
    """Leinenfutter in Falten: helle Flaeche im offenen Kasten, traegt die Lesbarkeit."""
    schritt = (x1 - x0) / len(lagen)
    for i, h in enumerate(lagen):
        a, b = x0 + i * schritt, x0 + (i + 1) * schritt
        g = [(a, -(sarg_halb(a) - DICK - rand)), (b, -(sarg_halb(b) - DICK - rand)), (b, sarg_halb(b) - DICK - rand),
             (a, sarg_halb(a) - DICK - rand)]
        klotz(n, g, 0.035, h - 0.008 * (i % 2), "futter", "futter%d" % i, daten=daten + i)


def sarg_deckelstueck(n, x_ende, daten, bis=None):
    """Deckel als drei Bretter mit ungleich langen Bruchenden. x_ende: Bruch-x je Brett; bis: rechtes Ende (eine Zahl
    oder je Brett)."""
    bis_je = bis if isinstance(bis, (tuple, list)) else (bis,) * 3
    for i, ((za, zb), xe) in enumerate(zip(((-0.34, -0.08), (-0.08, 0.08), (0.08, 0.34)), x_ende)):
        g = kappen(kappen(kappen([(x * 1.018, z * 1.07) for x, z in S.UMRISS], 1, za, True), 1, zb, False), 0, xe, True)
        if bis_je[i] is not None:
            g = kappen(g, 0, bis_je[i], False)
        oben = 0.40 if i == 1 else 0.378
        v = anfang(n)
        klotz(n, g, 0.33, oben, "deckel", "deckel%d" % i, daten=daten + i, unten=("Altholz", 2))
        bruchflaechen(n, v, lambda p, w=xe: abs(p.x - w) < 1e-3)
        if bis_je[i] is not None:
            bruchflaechen(n, v, lambda p, w=bis_je[i]: abs(p.x - w) < 1e-3)


def sarg_schaedel(n, x, y, daten):
    """Der Tote: Schaedel auf dem Kissen, Gesicht nach oben und leicht nach vorn."""
    achsen = Matrix(((0, 1, 0, 0), (0, 0, 1, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # Gesicht +y, Scheitel +x
    F.kleinschaedel(n, lage(x, y, 0.0, nick=24) @ achsen, massstab=1.3, daten=daten)


def sarg_bruch(n, daten, variante=0, schaedel=True, gerutscht=False):
    """Ein liegender Sarg, aufgebrochen, in seinem eigenen Raum (Kopf +x, Boden y = 0, offen nach oben).
    Kopfhaelfte steht als offener Kasten, Fusshaelfte ist niedergebrochen, der Deckel liegt schraeg darueber.
    gerutscht: der Deckel ist am Bruch durchgebrochen; beide Haelften sind zum Bruch hin in den Kasten gesackt und
    liegen an beiden Enden auf (Einzelsarg; die Saerge im Stapel bleiben, wie sie angenommen sind)."""
    j = (0.0, 0.03, -0.025, 0.015)[variante % 4]
    sarg_boden(n, -0.02, 0.925, daten)
    sarg_wand(n, -1, [(0.04, 0.17 + j), (0.30, 0.30), (0.62, 0.295), (0.925, 0.295)], daten, "hinten", INNEN)
    sarg_wand(n, 1, [(0.12, 0.07), (0.34, 0.16 + j), (0.55, 0.10), (0.74, 0.19), (0.925, 0.24)], daten, "vorn", INNEN)
    klotz(n, [(0.885, -0.185), (0.925, -0.22), (0.925, 0.22), (0.885, 0.185)], 0.035, [0.295, 0.295, 0.25, 0.25],
          "seiten", "kopfende", daten=daten, oben=BRUCH)
    futter(n, 0.10, 0.87, daten)
    if schaedel:
        klotz(n, [(0.60, -0.13), (0.87, -0.11), (0.87, 0.11), (0.60, 0.13)], 0.06, 0.125, "futter", "kissen",
              daten=daten + 5)
        sarg_schaedel(n, 0.60, 0.19, daten)
    sarg_boden(n, -0.925, -0.10, daten + 1)                          # Fusshaelfte
    sarg_wand(n, -1, [(-0.925, 0.21), (-0.66, 0.11 + j), (-0.45, 0.18), (-0.16, 0.06)], daten + 1, "fhinten", INNEN)
    sarg_wand(n, 1, [(-0.925, 0.13 + j), (-0.70, 0.06)], daten + 1, "fvorn", INNEN)
    klotz(n, [(-0.925, -0.155), (-0.885, -0.15), (-0.885, 0.15), (-0.925, 0.155)], 0.035, [0.19, 0.19, 0.12, 0.12],
          "seiten", "fussende", daten=daten + 1, oben=BRUCH)
    for x in (-0.45, 0.45):                                           # Griffe bleiben an den Waenden
        h = sarg_halb(x)
        if x > 0:
            F.block(n, x - 0.07, x + 0.07, 0.09, 0.135, -h - 0.028, -h + 0.005, "griff", "griff", ersatz=("Rusteisen", 1))
    v = anfang(n)
    brettstueck(n, 0.46, 0.09, 0.028, 40 + variante, lage(0, 0, 0), "seiten", "splitter%d" % variante, daten=daten + 2)
    auflegen(n, v, -0.50, 0.08 - j, gier=18 + 40 * j * 10)
    if gerutscht:
        v = anfang(n)
        sarg_deckelstueck(n, (-2.0, -2.0, -2.0), daten + 1, bis=(-0.34, -0.27, -0.42))
        auflegen(n, v, -0.56, 0.02, nick=8, roll=-14, hoch=0.8)
        v = anfang(n)
        sarg_deckelstueck(n, (0.26, 0.34, 0.19), daten + 1)
        auflegen(n, v, 0.08, 0.0, nick=4, roll=16, hoch=0.8)
        return
    v = anfang(n)
    sarg_deckelstueck(n, (-0.30, -0.52, -0.20), daten + 1)
    auflegen(n, v, -0.16 + j, 0.02, gier=-3 + 60 * j, nick=8, roll=8, hoch=1.2, ruhen=False)
    zuviel = max(p.y for f in n.flaechen[v:] for p in f["pts"]) - 0.398              # nicht hoeher als heil
    if zuviel > 0:
        BB.bewegen(n, v, Matrix.Translation((0, -zuviel, 0)))


def sarg_maler():
    _, maler = S.sargstapel()

    def futterstoff(t):
        import numpy as np
        s = np.full(t.n, 3.2)
        s += 0.8 * (t.rauschen(9.0, 33) > 0.2) - 0.9 * (t.rauschen(7.0, 34) < -0.25)
        s[t.ny < 0.4] -= 1.4
        t.setzen(None, "Wachsleinen", s)
        t.setzen(t.rauschen(5.0, 35) > 0.55, "Altholz", 4.0)          # Stockflecken

    maler.update({"futter": futterstoff, "kleinkopf": M.kleinschaedel(3.4)})
    return maler


def sarg_heil():
    """Vorschlag zur Teilung: ein Sarg fuer sich (derselbe Bau wie im Stapel)."""
    n = Netz()
    n.gruppe("coffin")
    S.sarg(n, lage(0, 0, 0), 10)
    return n, sarg_maler(), P2.PALETTE


def sarg_zerbrochen():
    heil = sarg_heil()[0]
    n = leer(heil)
    knoten(n, "coffin")
    sarg_bruch(n, 10, 0, gerutscht=True)
    return n, sarg_maler(), P2.PALETTE


def sargstapel_zerbrochen():
    heil, _ = P2.sargstapel()
    n = leer(heil)
    teile = koerper(heil)
    versatz = -0.27
    knoten(n, "bearers")
    for nr, fl in teile.items():
        if fl[0]["node"] == "bearers":
            holen(n, teile, nr)
    for name, z, variante, gier in (("coffin_1", 0.375, 0, 1.5), ("coffin_2", -0.375, 1, -2.0)):
        knoten(n, name)
        v = anfang(n)
        sub = Netz()
        sub.zone = None
        sub.gruppe(name)
        sarg_bruch(sub, 10 if variante == 0 else 20, variante, schaedel=variante == 0)
        BB.bewegen(sub, 0, lage(versatz, 0.104, z, gier=gier))
        for f in sub.flaechen:
            f["k"] = 1000 * (variante + 1) + f["k"]
            f["node"] = name
            n.flaechen.append(f)
        BB.einpassen(n, v)
    n.koerper = 4000
    # Sarg 3 (oben): nur sein Deckel und zwei Waende liegen quer ueber den beiden unteren
    knoten(n, "coffin_3")
    v = anfang(n)
    sarg_deckelstueck(n, (-0.40, -0.22, -0.52), 30, bis=0.55)
    auflegen(n, v, -0.60, -0.05, gier=-38, hoch=1.4)
    BB.einpassen(n, v)
    v = anfang(n)
    brettstueck(n, 0.80, 0.22, 0.035, 7, lage(0, 0, 0), "seiten", "wand3a", daten=31)
    auflegen(n, v, 0.20, -0.10, gier=62, hoch=1.4)
    # Sarg 4 (lehnte am Stapel): die untere Haelfte steht noch offen, ihr Deckel liegt davor
    knoten(n, "coffin_4")
    v = anfang(n)
    sarg_boden(n, -0.925, 0.30, 40)
    sarg_wand(n, 1, [(-0.925, 0.29), (-0.40, 0.29), (0.08, 0.27), (0.36, 0.10)], 40, "s4a", INNEN)
    sarg_wand(n, -1, [(-0.925, 0.29), (-0.45, 0.29), (-0.12, 0.29), (0.12, 0.16), (0.30, 0.22)], 40, "s4b", INNEN)
    klotz(n, [(-0.925, -0.155), (-0.885, -0.15), (-0.885, 0.15), (-0.925, 0.155)], 0.035, 0.29, "seiten", "s4fuss",
          daten=40, oben=BRUCH)
    futter(n, -0.86, 0.14, 40, lagen=(0.085, 0.065, 0.095, 0.06, 0.085))
    stehend = Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))       # wie der heile Sarg 4
    BB.bewegen(n, v, lage(1.335 + versatz, 0.028, 0.10, roll=9.0) @ lage(0.0, 0.925 * 0.985, -0.19) @ stehend)
    BB.aufsetzen(n, v)
    return n, sarg_maler(), P2.PALETTE


# ============================================================================================================= Strohbett
def strohbett_zerbrochen():
    """Das Bett ist in der Mitte durchgebrochen: beide Haelften haengen als V zwischen den Pfosten."""
    heil, maler = P3.strohbett()
    n = leer(heil)
    knoten(n, "body")

    def pfosten(x, z, hoehe, neig, seed, feld):
        g = [(x - 0.065, z - 0.065), (x + 0.065, z - 0.065), (x + 0.065, z + 0.065), (x - 0.065, z + 0.065)]
        v = anfang(n)
        klotz(n, g, 0.0, [hoehe, hoehe - 0.07, hoehe - 0.01, hoehe - 0.05], "pfosten", feld, daten=seed, oben=BRUCH)
        BB.bewegen(n, v, um((x + (0.065 if x < 0 else -0.065), 0.0, z), "z", neig))
        BB.aufsetzen(n, v)

    pfosten(-0.975, -0.44, 0.54, -14, 3, "p0")                        # Kopfpfosten stehen, nach innen gezogen
    pfosten(-0.975, 0.44, 0.50, -20, 5, "p2")
    pfosten(0.975, -0.44, 0.36, 15, 8, "p1")
    v = anfang(n)                                                      # vierter Pfosten liegt vor dem Bett
    pfosten(0.0, 0.0, 0.34, 0, 11, "p3")
    auflegen(n, v, 0.80, 0.56, gier=28, roll=90)
    for z, seed in ((0.44, 2), (-0.44, 6)):                            # Laengsbohlen: oben am Pfosten, unten am Boden
        for x0, y0, x1, y1, li, re in ((-0.93, 0.34, -0.03, 0.097, False, True),
                                       (0.07, 0.097, 0.93, 0.27, True, False)):
            x1_, y1_ = x1 - (0.05 if z < 0 else 0.0) if x0 < 0 else x1, y1
            brett_zwischen(n, x0, y0, x1_, y1_, z, 0.085, 0.13, seed + (x0 > 0), "holz_x", "bohle%d%d" % (seed, x0 > 0),
                           li, re, 0.12)
    # Matratze aus Stroh: zwei schraege Haelften mit zerzaustem Rand
    for i, (x0, y0, x1, y1) in enumerate(((-0.89, 0.27, -0.04, 0.012), (0.06, 0.012, 0.88, 0.20))):
        xm = (x0 + x1) / 2
        g = [(x0, -0.34), (xm, -0.385), (x1, -0.31), (x1 + 0.035, -0.02), (x1 - 0.03, 0.33), (xm, 0.385), (x0, 0.34),
             (x0 + 0.04, 0.03)]
        hoch = [y0 + (y1 - y0) * min(max((x - x0) / (x1 - x0), 0.0), 1.0) for x, _ in g]
        klotz(n, g, hoch, [h + (0.115 if k % 2 == 0 else 0.085) for k, h in enumerate(hoch)], "stroh", "matte%d" % i,
              daten=i, unten=("Altholz", 2))

    def halm(mx, my, mz, laenge, gier, neig, daten):
        dick = 0.017
        profil = [(-dick, -dick * 0.45), (dick, -dick * 0.45), (0.0, dick * 0.9)]
        F.strang(n, profil, -laenge / 2, laenge / 2, "halm", "h", m=lage(mx, my, mz, gier=gier, roll=neig), daten=daten)

    def bueschel(x, y, z, gier, laenge, neig, daten):
        for k, dg in enumerate((-22, 0, 24)):
            a, e = math.radians(gier + dg), math.radians(neig + 5 * k)
            c = math.cos(e)
            halm(x + math.cos(a) * c * laenge / 2, y + math.sin(e) * laenge / 2 + 0.008 * k,
                 z - math.sin(a) * c * laenge / 2, laenge * (1.0 - 0.1 * k), gier + dg, neig + 5 * k, daten + k)

    for k, (x, y, z, gier, lang, neig) in enumerate((
            (-0.10, 0.07, -0.20, 120, 0.36, 42), (-0.06, 0.07, 0.08, 60, 0.38, 30), (0.10, 0.07, -0.08, 40, 0.34, 50),
            (-0.60, 0.25, 0.20, 215, 0.34, 4), (0.55, 0.17, -0.20, 70, 0.30, 16), (-0.16, 0.012, 0.52, -25, 0.34, 0),
            (0.30, 0.012, 0.56, 195, 0.28, 0), (-0.72, 0.012, 0.56, 190, 0.28, 0))):
        bueschel(x, y, z, gier, lang, neig, 1 + 3 * k)
    v = anfang(n)                                                      # eine Latte ragt aus dem Bruch
    brettstueck(n, 0.56, 0.09, 0.03, 21, lage(0.06, 0.25, -0.18, gier=18, roll=58), "holz_x", "latte", daten=21,
                links=False)
    BB.aufsetzen(n, v)
    # Kissen ist in den Knick gerutscht
    v = anfang(n)
    kissen = [F.oval(-0.33, 0.07, 0.05, 0.05, 6), F.oval(-0.24, 0.15, 0.10, 0.09, 6),
              F.oval(0.22, 0.14, 0.10, 0.09, 6), F.oval(0.33, 0.06, 0.05, 0.05, 6)]
    F.loft(n, kissen, "sack", "kissen", m=Matrix.Rotation(math.radians(90), 4, "X"))
    auflegen(n, v, -0.56, 0.04, gier=78, roll=-19, hoch=0.8)
    BB.bewegen(n, v, Matrix.Translation((0, -0.02, 0)))                              # sackt ins Stroh
    # Decke: rutscht von der Fusshaelfte ueber die vordere Bohle auf den Boden
    xs = (0.10, 0.23, 0.36, 0.49, 0.62, 0.74, 0.84)
    falte = (0.015, -0.02, 0.025, -0.02, 0.025, -0.015, 0.01)
    gitter = []
    for i, x in enumerate(xs):
        f = falte[i]
        h = 0.012 + (0.20 - 0.012) * (x - 0.06) / 0.82 + 0.135
        reihen = [(x - 0.04, h + f, -0.30), (x, h + 0.03 + f, -0.10), (x + 0.01, h + 0.02 + f, 0.12),
                  (x + 0.02, h + f * 0.7, 0.34), (x + 0.03, h + f * 0.5, 0.47), (x + 0.04, h * 0.45 + f * 0.3, 0.55),
                  (x + 0.05 + 0.02 * (i % 2), 0.042, 0.66 - 0.04 * (i % 3))]
        gitter.append([Vector((px, max(py, 0.031), pz)) for px, py, pz in reihen])
    P3.tuch(n, gitter, 0.028, "decke", "d")
    return n, maler, P3.R1.PALETTE


# ================================================================================================================ Teller
def teller_zerbrochen():
    heil, maler = P3.teller()
    n = leer(heil)
    knoten(n, "body")
    mx, mz = -0.12, 0.04

    def haelfte(a0, a1, feld, daten):
        def ring(r, y):
            return [(mx + r * math.cos(math.radians(a0 + (a1 - a0) * k / 5)), y,
                     mz + r * math.sin(math.radians(a0 + (a1 - a0) * k / 5))) for k in range(6)]
        F.loft(n, [ring(0.19, 0.0), ring(0.27, 0.07), ring(0.215, 0.072), ring(0.175, 0.03)], "teller", feld,
               daten=daten)

    v = anfang(n)                                                      # linke Haelfte bleibt liegen
    haelfte(100, 265, "halb_l", 1)
    BB.bewegen(n, v, lage(0.006, 0.0, 0.0))
    for f in n.flaechen[v:]:
        ecken = f["mal"]
        if len(ecken) == 4 and any(abs(math.degrees(math.atan2(p.z - mz, p.x - mx)) % 360 - 100) < 1 for p in ecken) \
                and any(abs(math.degrees(math.atan2(p.z - mz, p.x - mx)) % 360 - 265) < 1 for p in ecken):
            f["feld"] = flach(*BRUCH)
    v = anfang(n)                                                      # rechte Haelfte hochgekippt an der linken
    haelfte(-75, 80, "halb_r", 2)
    for f in n.flaechen[v:]:
        w = [round(math.degrees(math.atan2(p.z - mz, p.x - mx))) for p in f["pts"]]
        if len(w) == 4 and -75 in w and 80 in w:
            f["feld"] = flach(*BRUCH)
    BB.bewegen(n, v, um((mx + 0.27, 0.0, mz), "z", -17) @ lage(0.035, 0.0, 0.0))
    BB.aufsetzen(n, v)

    def brocken(x, z, a, b, h, gier, name, daten):
        m = lage(x, 0.0, z, gier=gier)
        ringe = [F.oval(0.0, a * 0.85, b * 0.85, b * 0.85, 6), F.oval(h * 0.55, a, b, b, 6),
                 F.oval(h, a * 0.6, b * 0.6, b * 0.55, 6, faktoren=(1.0, 1.15, 0.9, 1.0, 0.85, 1.1))]
        v = anfang(n)
        F.loft(n, ringe, "brot", name, m=m, unten=False, unten_flach=("Altholz", 3), daten=daten)
        BB.fallen(n, v)

    brocken(-0.21, 0.03, 0.105, 0.085, 0.13, 24, "b1", 1)
    brocken(-0.02, 0.21, 0.06, 0.05, 0.06, -40, "b2", 2)
    v = anfang(n)
    F.knochen(n, (-0.10, 0.03, -0.14), (0.08, 0.03, -0.20), 0.019, "bein", "kn", daten=1)
    BB.aufsetzen(n, v)

    # Krug: Boden mit Zackenrand steht, Hals mit Henkel liegt davor, eine Bauchscherbe offen nach oben
    def radius(y):
        import numpy as np
        return float(np.interp(y, (0.0, 0.14, 0.29, 0.365, 0.46), (0.11, 0.168, 0.138, 0.074, 0.115)))

    def heller_bruch(v):
        for f in n.flaechen[v:]:
            if f["feld"][0] == "flach":
                f["feld"] = flach("Wachsleinen", 4)

    winkel = [i * 45 - 90 for i in range(8)]                         # halber Krug: hinten hoch, vorn offen
    oben = [0.36, 0.29, 0.22, 0.13, 0.10, 0.15, 0.23, 0.31]
    a, i, uv = BB.mantel(radius, winkel, 0.02, oben, 0.022, (0.0, 0.5, 1.0), None, 0.168, -90.0)
    v = anfang(n)
    BB.schale(n, a, i, "ton", "boden_a", "boden_i", flach("Wachsleinen", 4), uv, rundum=True)
    for f in n.flaechen[v:]:
        if f["feld"] == ("feld", "boden_i"):
            f["feld"] = flach("Wachsleinen", 0)
    n.drehkoerper([(0.0, 0.0), (0.11, 0.0), (radius(0.03), 0.03), (0.0, 0.035)], 8, lage(), "ton", "fuss", start=-90)
    BB.bewegen(n, v, lage(0.33, 0.0, -0.108))
    winkel = [i * 45 for i in range(8)]                               # Hals mit Muendung und Henkel
    unten = [0.29, 0.34, 0.28, 0.33, 0.30, 0.35, 0.28, 0.33]
    a, i, uv = BB.mantel(radius, winkel, unten, 0.462, 0.028, (0.0, 0.5, 1.0), None, 0.168, -90.0)
    v = anfang(n)
    BB.schale(n, a, i, "ton", "hals_a", "hals_i", flach("Wachsleinen", 4), uv, rundum=True)
    for f in n.flaechen[v:]:
        if f["feld"] == ("feld", "hals_i"):
            f["feld"] = flach("Wachsleinen", 0)
    n.rohr([(0.085, 0.43, 0.0), (0.22, 0.39, 0.0), (0.23, 0.25, 0.0), (0.14, 0.15, 0.0)], 0.036, 4, "ton", "henkel")
    auflegen(n, v, 0.36, 0.18, gier=14, roll=90, hoch=0.5, ruhen=False)
    return n, maler, P3.R1.PALETTE


# ================================================================================================================ Karren
def karren_netz():
    n, maler, _ = P4.karren()
    return n, maler


RAD_L, RAD_R_, NABE_L, NABE_R = tuple(range(1, 10)), tuple(range(11, 20)), 10, 20
BODEN = (22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37)


def raumvolumen(flaechen):
    return sum(f["pts"][0].dot(f["pts"][i].cross(f["pts"][i + 1]))
               for f in flaechen for i in range(1, len(f["pts"]) - 1)) / 6


def bogen(n, a0, a1, seg, tag="rad", feld="felge", daten=0):
    """Felgenstueck im Raum des Rades (Achse y) von a0 bis a1 Grad, beide Enden frisch gebrochen."""
    v = anfang(n)
    profil = ((0.40, -0.045), (0.50, -0.045), (0.50, 0.045), (0.40, 0.045))
    winkel = [math.radians(a0 + (a1 - a0) * j / seg) for j in range(seg + 1)]
    F.loft(n, [[(r * math.cos(a), y, r * math.sin(a)) for r, y in profil] for a in winkel], tag, feld, daten=daten,
           unten_flach=BRUCH, oben_flach=BRUCH)
    if raumvolumen(n.flaechen[v:]) < 0:
        for f in n.flaechen[v:]:
            f["pts"] = f["pts"][::-1]
            if f.get("uv"):
                f["uv"] = f["uv"][::-1]
    return v


def speiche(n, von, nach, m=None):
    """Speiche von Punkt von nach Punkt nach (Weltraum des Netzes), das Ende bei nach ist eine Bruchkante."""
    von, nach = Vector(von), Vector(nach)
    d = nach - von
    q = d.to_track_quat("X", "Z").to_matrix().to_4x4()
    v = anfang(n)
    n.quader((d.length, 0.056, 0.068), Matrix.Translation((von + nach) / 2) @ q, "rad", "speiche", maser="x")
    f = n.flaechen[v + 1]                                              # Reihenfolge -x, +x: die Stirn bei nach
    f["feld"] = flach(*BRUCH)
    return v


def lokal_setzen(n, v, m):
    """Am Ursprung gebaute Teile mit der Lage m hinstellen; bemalt wird im Raum des Teils."""
    for f in n.flaechen[v:]:
        f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [m @ p for p in f["pts"]]


NEIGUNG = 14.0                                                          # so weit sackt die rechte Seite ab


def karren_angeschlagen():
    """Das rechte Rad ist unten weggebrochen: der Karren steht sichtbar schief auf dem linken Rad und den
    Speichenstuempfen, die rechte Deichsel ist abgebrochen und liegt mit dem Felgenstueck davor."""
    heil, maler = karren_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, *RAD_L, NABE_L)
    nach_rad = anfang(n)
    holen(n, t, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 35, 36, 37)
    for nr, weg in ((41, (0.12, 0.0, 0.0)), (42, (0.05, 0.0, 0.04)), (43, (0.10, -0.01, 0.0))):   # Saecke verrutscht
        v = holen(n, t, nr)
        BB.bewegen(n, v, Matrix.Translation(weg))
    v = holen(n, t, 34)                                                # mittlere Runge rechts abgeknickt
    BB.verformen(n, v, lambda p: Vector((p.x, min(p.y, 0.72), p.z)))
    bruchflaechen(n, v, lambda p: p.y > 0.715)
    links_deichsel = anfang(n)
    holen(n, t, 38)
    nach_deichsel = anfang(n)
    # rechtes Rad: oberer Bogen mit fuenf Speichen und halber Nabe; lose auf der Achse, steht fast lotrecht
    m_rad = lage(0.56, 0.5, -0.28, roll=90)
    loses = um((0.56, 0.5, -0.28), "z", NEIGUNG)
    v_rad = anfang(n)
    bogen(n, -108, 108, 7)
    lokal_setzen(n, v_rad, m_rad)
    holen(n, t, 12, 13, 14, 18, 19)                                    # Speichen bei 12, 57, 102, 282, 327 Grad
    v = holen(n, t, NABE_R)
    BB.verformen(n, v, lambda p: Vector((min(p.x, 0.56 + 0.07), p.y, p.z)))
    BB.bewegen(n, v_rad, loses)
    # Stumpf der rechten Deichsel, Ende gesplittert
    v = anfang(n)
    a, b = Vector((0.34, 0.585, 0.45)), Vector((0.33, 0.566, 0.84))
    q = (b - a).to_track_quat("X", "Z").to_matrix().to_4x4()
    brettstueck(n, (b - a).length, 0.09, 0.08, 81, Matrix.Translation((a + b) / 2) @ q, "balken", "stumpf", daten=81,
                links=False, zacke=0.12)

    # alles kippt um die Standflaeche des linken Rades
    T = um((-0.56, 0.0, 0.0), "z", -NEIGUNG)
    BB.bewegen(n, 0, T)
    lo = min(p.y for f in n.flaechen[:nach_rad] for p in f["pts"])
    BB.bewegen(n, 0, Matrix.Translation((0, -lo, 0)))
    dx = min(0.0, n.zone[1] - max(p.x for f in n.flaechen for p in f["pts"]))
    BB.bewegen(n, 0, Matrix.Translation((dx, 0, 0)))
    T = Matrix.Translation((dx, -lo, 0)) @ T
    for f in n.flaechen[links_deichsel:nach_deichsel]:
        f["pts"] = [Vector((p.x, max(p.y, 0.0), p.z)) for p in f["pts"]]

    # Speichenstuempfe: der mittlere reicht bis auf den Boden, darauf liegt die rechte Seite
    mitte = T @ Vector((0.56, 0.5, -0.28))
    dreh = (T @ loses @ m_rad).to_3x3()
    for grad, lang in ((147, 0.17), (192, None), (237, 0.14)):
        a = math.radians(grad)
        d = (dreh @ Vector((math.cos(a), 0.0, math.sin(a)))).normalized()
        L = lang if lang is not None else (mitte.y - 0.012) / -d.y
        speiche(n, mitte + d * 0.05, mitte + d * L)

    # am Boden: herausgebrochenes Felgenstueck mit zwei Speichenresten, Deichsel, Querholz, ein Sack
    v = bogen(n, 128, 232, 4, feld="felge_los", daten=1)
    for grad, innen in ((150, 0.22), (205, 0.17)):
        a = math.radians(grad)
        d = Vector((math.cos(a), 0.0, math.sin(a)))
        speiche(n, d * 0.42 - Vector((0, 0.017, 0)), d * innen - Vector((0, 0.017, 0)))
    auflegen(n, v, 0.20, 1.02, gier=108)
    v = anfang(n)
    brettstueck(n, 0.80, 0.09, 0.075, 82, lage(), "balken", "deich_los", daten=82, zacke=0.12, rechts=False)
    auflegen(n, v, 0.50, 1.28, gier=-74, roll=0)
    v = anfang(n)
    brettstueck(n, 0.44, 0.06, 0.05, 83, lage(), "balken", "holm_los", daten=83, zacke=0.09)
    auflegen(n, v, 0.02, 1.50, gier=22)
    v = holen(n, t, 44)
    auflegen(n, v, 0.34, 0.36, gier=12, roll=84, hoch=0.3)
    v = holen(n, t, 45, 46)                                            # der Spaten ist von der Ladung gerutscht
    BB.bewegen(n, v, um((0.20, 0.67, 0.42), "x", 90))
    auflegen(n, v, -0.30, 0.90, gier=-12, hoch=0.5)
    return n, maler, P4.PALETTE


def karren_zerbrochen():
    heil, maler = karren_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, *RAD_L, NABE_L, 21)                                    # linkes Rad steht noch auf der Achse
    # Ladeflaeche: rechts abgesackt, bis die Kante auf dem Boden liegt
    v = holen(n, t, 22, 23, 24, 25, 28, 29, 30, 31, 36)
    for i, (x0, x1, z0, z1) in enumerate(((0.0, 0.22, -0.94, -0.10), (0.22, 0.44, -0.94, -0.42))):
        m = lage((x0 + x1) / 2, 0.64, (z0 + z1) / 2, gier=-90)
        brettstueck(n, z1 - z0, x1 - x0 - 0.012, 0.04, 30 + i, m, "boden", "kurz%d" % i, daten=2 + i, links=False,
                    zacke=0.14)
    m = lage(0.425, 0.78, -0.66, gier=-90) @ Matrix.Rotation(math.radians(90), 4, "X")
    brettstueck(n, 0.56, 0.24, 0.05, 3, m, "wand", "bord_rest", daten=3, links=False, zacke=0.14)
    holen(n, t, 41, 43)
    dreh = um((-0.46, 0.55, 0.0), "z", -27)
    BB.bewegen(n, v, dreh)
    tief = min(p.y for f in n.flaechen[v:] for p in f["pts"])
    BB.bewegen(n, v, Matrix.Translation((0.02, -tief, 0)))
    # rechtes Rad liegt flach vor dem Karren, eine Speiche fehlt
    v = holen(n, t, 11, 12, 13, 14, 16, 17, 18, 19, NABE_R)
    BB.bewegen(n, v, um((0.56, 0.5, -0.28), "z", 90))
    BB.legen(n, v, x=0.10, z=1.12, gier=14, hoch=0.5, faellt=False)
    BB.aufsetzen(n, v)
    # Deichseln: eine liegt, eine ist gebrochen und ragt
    v = holen(n, t, 38)
    BB.bewegen(n, v, um((-0.30, 0.0, 0.45), "y", -5) @ um((-0.30, 0.60, 0.45), "x", 16))
    BB.aufsetzen(n, v)
    for i, (lang, x, z, gier, roll) in enumerate(((0.52, 0.28, 0.66, -82, 32), (0.60, 0.34, 1.30, -66, 0))):
        v = anfang(n)
        brettstueck(n, lang, 0.08, 0.075, 50 + i, lage(), "balken", "deich%d" % i, daten=50 + i, zacke=0.11)
        auflegen(n, v, x, z, gier=gier, roll=roll, ruhen=roll == 0)
    # Saecke, Spaten, Bretter
    v = holen(n, t, 42)
    auflegen(n, v, 0.42, -0.42, gier=25, roll=-24, hoch=0.9)
    v = holen(n, t, 44)
    auflegen(n, v, 0.44, 0.22, gier=-30, roll=86, hoch=0.9)
    v = holen(n, t, 45, 46)
    BB.bewegen(n, v, um((0.20, 0.67, 0.42), "x", 90))
    auflegen(n, v, -0.30, 0.55, gier=-28, hoch=1.6)
    for x, z, lang, gier, seed in ((0.40, -0.90, 0.50, 20, 61), (-0.38, 0.98, 0.46, -48, 62)):
        v = anfang(n)
        brettstueck(n, lang, 0.17, 0.045, seed, lage(), "wand", "los%d" % seed, daten=seed)
        auflegen(n, v, x, z, gier=gier)
    return n, maler, P4.PALETTE


# ================================================================================================================= Regal
def regal_netz():
    n, maler, _ = P4.regal()
    return n, maler


def regal_bruch_wange(n, x0, x1, y_bruch, daten, feld):
    """Wange bis zum Bruch: zwei Zacken nebeneinander, Bruchkante hell."""
    for z0, z1, h0, h1, nm in ((-0.23, -0.02, y_bruch + 0.20, y_bruch - 0.10, "a"),
                               (-0.02, 0.23, y_bruch + 0.08, y_bruch - 0.16, "b")):
        klotz(n, [(x0, z0), (x1, z0), (x1, z1), (x0, z1)], 0.0, [h0, h0, h1, h1], "wange", feld + nm, daten=daten,
              oben=BRUCH)


def regal_rueckbretter(n, hoehen, x0=-0.69, breite=0.1725):
    """Rueckwand als senkrechte Bretter mit schraeg gebrochenem Kopf. hoehen: (links, rechts) je Brett oder None."""
    for i, h in enumerate(hoehen):
        if h is None:
            continue
        a, b = x0 + i * breite + 0.004, x0 + (i + 1) * breite - 0.004
        klotz(n, [(a, -0.23), (b, -0.23), (b, -0.20), (a, -0.20)], 0.02, [h[0], h[1], h[1], h[0]], "rueck",
              "rueck%d" % i, daten=i, oben=BRUCH if min(h) < 2.0 else None)


def buch_liegt(n, farbe, breit, hoch, tief, x, z, gier=0.0, daten=0, roll=90.0, nick=0.0):
    v = anfang(n)
    P4.buch(n, -breit / 2, breit / 2, 0.0, hoch, -tief / 2, tief / 2, farbe, daten=daten, feld="buch%d" % daten)
    auflegen(n, v, x, z, gier=gier, roll=roll, nick=nick, hoch=1.5)


SCHERE, ENGER = 0.07, 0.875                                            # verzogenes Regal: Neigung, Breite


def verzogen(p):
    return Vector((p.x * ENGER + SCHERE * (p.y - 1.2), p.y, p.z))


def regal_angeschlagen():
    """Der zweite Boden ist in der Mitte durchgebrochen und haengt als V auf den Boden darunter, sein Inhalt ist in
    den Knick gerutscht. Darueber klafft die Luecke bis durch die Rueckwand, das Gestell steht schief."""
    heil, maler = regal_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, 1, 2, 3, 5, 6, 8, 9, 10, 12, 13, 14, 15, 16, 17, 18, 25, 26, 34, 35, 37, 38)
    regal_rueckbretter(n, ((2.04, 2.04), (2.04, 2.04), (0.92, 0.80), (0.66, 0.60), (0.64, 0.86), (1.20, 1.02),
                           (2.04, 2.04), (2.04, 2.04)))
    for i, (tief, tief2) in ((2, (1.78, 1.94)), (3, (1.96, 1.80)), (4, (1.84, 1.90)), (5, (1.76, 1.72))):
        x0, x1 = -0.69 + i * 0.1725 + 0.004, -0.69 + (i + 1) * 0.1725 - 0.004     # oben haengen die Reste am Deckel
        klotz(n, [(x0, -0.23), (x1, -0.23), (x1, -0.20), (x0, -0.20)], [tief, tief2, tief2, tief], 2.04, "rueck",
              "oben%d" % i, daten=i, unten=BRUCH)
    brett_zwischen(n, -0.69, 1.185, -0.02, 0.755, 0.01, 0.44, 0.05, 91, "brett", "v_l", False, True, zacke=0.11)
    brett_zwischen(n, 0.69, 1.185, 0.07, 0.775, 0.01, 0.44, 0.05, 92, "brett", "v_r", False, True, zacke=0.11)
    for i, (farbe, breit, hoch, x, gier) in enumerate((("einb_c", 0.085, 0.33, -0.36, 20), ("einb_a", 0.075, 0.38, -0.12, -68),
                                                       ("einb_b", 0.065, 0.34, 0.14, 40))):
        v = anfang(n)
        P4.buch(n, -breit / 2, breit / 2, 0.0, hoch, -0.11, 0.11, farbe, daten=50 + i, feld="buch%d" % (50 + i))
        auflegen(n, v, x, 0.08, gier=gier, roll=90, hoch=0.75)
    # der Inhalt liegt im Knick
    for nr, x, z, gier, roll in ((28, -0.20, 0.00, 80, 0), (29, 0.18, 0.02, 100, 0), (30, 0.04, -0.08, 55, 0),
                                 (33, -0.14, 0.10, 35, 80), (31, 0.02, 0.06, 118, 0)):
        v = holen(n, t, nr)
        auflegen(n, v, x, z, gier=gier, roll=roll, hoch=1.35)
    v = holen(n, t, 27)
    BB.bewegen(n, v, Matrix.Translation(-BB.mitte(n, v)))
    auflegen(n, v, -0.06, 0.13, gier=-24, roll=16, hoch=1.35)
    BB.verformen(n, 0, verzogen)
    v = holen(n, t, 4)                                                 # der rechte Knauf ist abgefallen
    auflegen(n, v, 0.56, 0.18, gier=30, roll=90, hoch=0.3)
    buch_liegt(n, "einb_b", 0.07, 0.30, 0.22, -0.56, 0.12, gier=70, daten=40)
    return n, maler, P4.PALETTE


# Lagen des oberen Haufens (Argumente fuer auflegen; buecher: x, z, gier)
HAUFEN = {
    "boden1": dict(x=0.04, z=-0.11, gier=6, roll=15, hoch=0.8),       # gegen die anderen Bretter gekreuzt
    "boden2": dict(x=-0.06, z=0.10, gier=-7, roll=-18, hoch=0.8),
    "kopf": dict(x=-0.02, z=-0.02, roll=73, hoch=0.7),
    "deckel": dict(x=0.28, z=-0.07, gier=-10, roll=-22, hoch=1.1),
    "giebel": dict(x=0.32, z=0.16, gier=10, nick=-16, roll=-26, hoch=1.1, ruhen=False),
    "rolle_a": dict(x=0.50, z=0.12, gier=64, hoch=0.5),
    "rolle_b": dict(x=0.30, z=-0.10, gier=18, hoch=0.5),
    "buecher": ((-0.40, 0.07, 24), (0.14, 0.10, 62), (-0.56, -0.08, -40), (0.06, -0.10, -30)),
    "schaedel": dict(x=-0.30, z=0.09, gier=-28, roll=14, hoch=1.0),
}


def regal_zerbrochen():
    """Zusammengebrochen: das Gestell ist nur noch zwei Stuempfe, Boeden und obere Wange liegen uebereinander, Deckel und
    Giebel sind nach rechts abgerutscht, die Schriftrollen liegen ganz unten, Buecher und der Schaedel sind verstreut."""
    heil, maler = regal_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, 5, 10)                                                 # unterster Boden und Fussblende bleiben
    v = holen(n, t, 15, 16)                                            # die Kiste liegt mitten darunter und traegt
    BB.bewegen(n, v, Matrix.Translation((-0.44, 0.0, 0.0)))
    regal_bruch_wange(n, -0.77, -0.69, 0.70, 0, "wl")                 # zwei Stuempfe: hier stand das Regal
    regal_bruch_wange(n, 0.69, 0.77, 0.34, 1, "wr")
    regal_rueckbretter(n, ((0.60, 0.44), (0.30, 0.38), None, None, None, None, None, (0.30, 0.22)))

    def buch_hin(i, farbe, breit, hoch, x, z, gier, h=0.9):
        v = anfang(n)
        P4.buch(n, -breit / 2, breit / 2, 0.0, hoch, -0.11, 0.11, farbe, daten=40 + i, feld="buch%d" % (40 + i))
        auflegen(n, v, x, z, gier=gier, roll=90, hoch=h)

    v = holen(n, t, 14)                                                # der kleine Krug liegt auf der Seite
    auflegen(n, v, -0.42, 0.04, gier=20, roll=96, hoch=0.6)
    buch_hin(0, "einb_a", 0.085, 0.40, 0.42, 0.04, 66)                 # was zuunterst liegt
    buch_hin(1, "einb_c", 0.095, 0.42, -0.08, 0.02, -30)
    for nr, wie in ((28, "rolle_a"), (31, "rolle_b")):                 # die Rollen zuerst: ganz unten
        v = holen(n, t, nr)
        auflegen(n, v, **HAUFEN[wie])
    # Boeden und obere Wange uebereinander, alles zwischen den Stuempfen
    for wie, lang, seed, feld in (("boden1", 1.22, 71, "boden1"), ("boden2", 1.30, 72, "boden2")):  # einer haengt schraeg
        v = anfang(n)
        brettstueck(n, lang, 0.19, 0.05, seed, lage(), "brett", feld, daten=seed % 4, zacke=0.12)
        auflegen(n, v, **HAUFEN[wie])
    v = anfang(n)                                                      # obere Haelfte der rechten Wange samt Knauf
    F.strang(n, [(-0.22, 1.20), (0.22, 1.34), (0.22, 2.06), (0.0, 2.32), (-0.22, 2.06)], 0.69, 0.77, "wange", "kopf",
             daten=1)
    holen(n, t, 4)
    auflegen(n, v, **HAUFEN["kopf"])
    v = anfang(n)                                                      # Deckel und Giebel rutschen nach rechts ab
    brettstueck(n, 0.70, 0.34, 0.06, 73, lage(), "brett", "deckel_los", daten=1, zacke=0.13)
    auflegen(n, v, **HAUFEN["deckel"])
    v = holen(n, t, 12)                                                # Loecher nach vorn
    BB.bewegen(n, v, Matrix.Translation(-BB.mitte(n, v)))
    auflegen(n, v, **HAUFEN["giebel"])
    for i, lage_b in enumerate(HAUFEN["buecher"]):
        farbe, breit, hoch = (("einb_b", 0.075, 0.36), ("einb_a", 0.065, 0.34), ("einb_c", 0.085, 0.33),
                              ("einb_b", 0.070, 0.30))[i]
        buch_hin(2 + i, farbe, breit, hoch, *lage_b)
    v = holen(n, t, 27)
    BB.bewegen(n, v, Matrix.Translation(-BB.mitte(n, v)))
    auflegen(n, v, **HAUFEN["schaedel"])
    return n, maler, P4.PALETTE


# =============================================================================================================== Betbank
def betbank_netz():
    n, maler, _ = P4.betbank()
    return n, maler


def betbank_angeschlagen():
    heil, maler = betbank_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, 1, 2, 4, 5, 6, 7, 8, 11, 12, 13, 16, 18, 22, 23)
    # Sitz in der Mitte durchgebrochen: beide Haelften haengen ein wenig
    brett_zwischen(n, -0.86, 0.45, 0.02, 0.36, 0.04, 0.42, 0.06, 81, "sitz", "sitz_l", False, True, 0.14)
    brett_zwischen(n, 0.02, 0.38, 0.86, 0.45, 0.04, 0.42, 0.06, 82, "sitz", "sitz_r", True, False, 0.14)
    brett_zwischen(n, -0.86, 0.365, -0.05, 0.29, 0.19, 0.04, 0.11, 83, "brett", "zarge_l", False, True)
    brett_zwischen(n, 0.08, 0.31, 0.86, 0.365, 0.19, 0.04, 0.11, 84, "brett", "zarge_r", True, False)
    v = holen(n, t, 19, 21, 20)                                       # Pult links ausgehaengt
    BB.bewegen(n, v, um((0.86, 0.98, -0.2), "z", 5.5))
    v = holen(n, t, 14)                                                # eine Lehne liegt vorn auf dem Boden
    BB.bewegen(n, v, um((-0.24, 0.7, -0.165), "x", -90))
    auflegen(n, v, -0.55, 0.10, gier=38, hoch=0.28)
    v = holen(n, t, 17)                                                # eine haengt schief
    BB.bewegen(n, v, um((0.48, 0.50, -0.165), "z", 16) @ lage(0.0, -0.05, 0.0))
    holen(n, t, 24)
    BB.bewegen(n, len(n.flaechen) - len(t[24]), um((0.47, 0.48, 0.06), "z", 4.8) @ lage(0.0, -0.033, 0.0))
    v = holen(n, t, 3)                                                 # linker Knauf abgeschlagen
    auflegen(n, v, -0.62, 0.14, roll=90, hoch=0.8)
    return n, maler, P4.PALETTE


def betbank_zerbrochen():
    heil, maler = betbank_netz()
    n = leer(heil)
    t = koerper(heil)
    knoten(n, "body")
    holen(n, t, 5, 6, 7, 8)                                            # rechte Wange steht
    v = holen(n, t, 1, 2, 3)                                           # linke Wange ist nach innen gekippt
    BB.bewegen(n, v, um((-0.86, 0.0, 0.0), "z", -40))
    BB.aufsetzen(n, v)
    holen(n, t, 4)
    brett_zwischen(n, -0.56, 0.07, 0.02, 0.22, 0.05, 0.42, 0.06, 91, "sitz", "sitz_l", True, True, 0.14)
    brett_zwischen(n, 0.06, 0.07, 0.86, 0.45, 0.04, 0.42, 0.06, 92, "sitz", "sitz_r", True, False, 0.14)
    brett_zwischen(n, 0.16, 0.07, 0.86, 0.37, 0.19, 0.04, 0.11, 93, "brett", "zarge_r", True, False)
    holen(n, t, 18)                                                    # letzte Lehne haengt noch
    v = holen(n, t, 17)
    BB.bewegen(n, v, um((0.48, 0.48, -0.165), "z", 30) @ lage(0.0, -0.10, 0.0))
    BB.aufsetzen(n, v, 0.14)
    # Pult: eine lange Planke von der rechten Wange bis auf den Boden
    brett_zwischen(n, -0.55, 0.07, 0.88, 0.98, -0.17, 0.17, 0.05, 94, "pult", "pult_s", True, False, 0.12)
    for i, (nr, x, z, gier) in enumerate(((12, -0.55, -0.34, 58), (14, -0.12, -0.30, -72), (15, 0.30, -0.36, 24))):
        v = holen(n, t, nr)
        BB.bewegen(n, v, um((0.0, 0.7, -0.165), "x", -90))
        auflegen(n, v, x, z, gier=gier, hoch=0.5)
    v = holen(n, t, 23)
    auflegen(n, v, -0.30, -0.42, gier=12, hoch=0.3)
    brett_zwischen(n, -0.90, 0.03, -0.12, 0.03, -0.45, 0.18, 0.05, 95, "brett", "knie_l", False, True)
    v = anfang(n)
    brettstueck(n, 0.58, 0.20, 0.05, 96, lage(), "brett", "knie_r", daten=96)
    auflegen(n, v, 0.34, -0.42, gier=-18)
    v = anfang(n)
    brettstueck(n, 0.66, 0.08, 0.04, 97, lage(), "brett", "leiste", daten=97)
    auflegen(n, v, -0.05, 0.19, gier=9)
    v = holen(n, t, 24)
    auflegen(n, v, -0.72, 0.13, gier=35, hoch=0.8)
    return n, maler, P4.PALETTE


STUECKE = {
    "sarg": sarg_heil,
    "sarg_zerbrochen": sarg_zerbrochen,
    "sargstapel_zerbrochen": sargstapel_zerbrochen,
    "strohbett_zerbrochen": strohbett_zerbrochen,
    "teller_zerbrochen": teller_zerbrochen,
    "karren_angeschlagen": karren_angeschlagen,
    "karren_zerbrochen": karren_zerbrochen,
    "regal_angeschlagen": regal_angeschlagen,
    "regal_zerbrochen": regal_zerbrochen,
    "betbank_angeschlagen": betbank_angeschlagen,
    "betbank_zerbrochen": betbank_zerbrochen,
}


def bauen(name, ordner, schattiert=True):
    netz, maler, palette = STUECKE[name]()
    os.makedirs(ordner, exist_ok=True)
    zone = getattr(netz, "zone", None)
    if zone:
        print("UEBERSTAND %s %.3f" % (name, BB.ausserhalb(netz)))
    return PB.bauen(netz, name, palette, maler, ordner, schattiert=schattiert, max_farben=32)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    ordner = os.path.join(HIER, "modell")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
        liste.append({k: v for k, v in z.items() if k != "objekte"})
    pfad = os.path.join(ordner, "kennzahlen.json")
    if "--nur" in argv and os.path.exists(pfad):
        import json
        alt = {e["name"]: e for e in json.load(open(pfad, encoding="utf-8"))}
        for z in liste:
            alt[z["name"]] = z
        liste = [alt[x] for x in STUECKE if x in alt]
    PB.kennzahlen_schreiben(liste, pfad)


if __name__ == "__main__":
    main()
