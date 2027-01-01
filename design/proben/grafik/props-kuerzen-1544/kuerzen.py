"""Props Paket 5 gekuerzt (Issue #1544): Fassstapel (heil, zerbrochen), kopflose Statue, Laterne, Spinnweben A und
grosser Kerzenstaender unter dem Richtwert.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1544/kuerzen.py
        [-- --ordner ZIEL --flach --nur a,b]
Schreibt je Stueck <name>.glb + <name>.png und kennzahlen.json nach modell/.

Vorlage sind die abgenommenen Stuecke aus ../props-paket5-1521 (Runde 1: props.py, Runde 2: runde2/props2.py): gleiche
Masse, gleicher Ursprung, gleiche Knoten und Ansatzpunkte, gleiche Maler. Gespart wird an verdeckten Flaechen, an
Kleinteilen (gemalt) und mit den schlanken Koerpern aus tools/models/prop_formen.py. Jeder Koerper bleibt geschlossen.
Neue Farbe nur bei den Spinnweben (Reihe Webgrau in palette.json). Achsen wie im Spiel (y oben, z vorn).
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
sys.path.insert(0, os.path.join(HIER, "..", "props-paket5-1521", "runde2"))
sys.dont_write_bytecode = True
import props2 as R  # noqa: E402  (setzt auch die Pfade zu props.py und tools/models)
import bruch_bausteine as BB  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
from prop_bausteine import Netz, flach, lage  # noqa: E402

P = R.P
PX = P.PX
P.PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
EINS = Matrix.Identity(4)
VORLAGE = dict(P.STUECKE, spinnweben=R.spinnweben, fassstapel_zerbrochen=R.fass_zerbrochen)


def maler_von(name):
    _, maler, anker = VORLAGE[name]()
    return dict(maler), anker


def eisen(stufe=2.2, rost=0.44, licht=4.4):
    """Eisen der Vorlage fuer dreikantige Staebe (Maserung laengs v): je Seite eine Lichtkante in Laengsrichtung."""
    def maler(t):
        P.eisen(stufe, rost, licht=0)(t)
        t.setzen((t.u - t.u0 < 1.1 * PX) & (t.ny > -0.6), "Eisen", licht)
    return maler


# ======================================================================================================== Fassstapel heil
# Der Bauch geht bis an die Aussenkante der beiden mittleren Reifen der Vorlage: So tragen sich die Faesser, der Boden
# und die Keile an denselben Stellen, und der Umriss knickt dort, wo der Reif sitzt. Die Reifen selbst sind gemalt.
FASS_PROFIL = [(0.0, 0.278), (0.285, 0.361), (0.675, 0.361), (0.96, 0.278)]


def fass_maler(t):
    alt = P.FASS_RINGE
    P.FASS_RINGE = FASS_PROFIL
    try:
        P.fass_maler(t)
    finally:
        P.FASS_RINGE = alt
    r = np.hypot(t.x, t.z)
    mantel = (t.y > 0.004) & (t.y < 0.956) & (r > 0.25)
    ab = np.min([np.abs(t.y - y) for y in P.REIFEN], axis=0)
    fuge = mantel & (ab > 0.027) & (ab <= 0.027 + 1.1 * PX)
    t.stufe[fuge] -= 1.2                                             # Schattenfuge beidseits: der Reif steht vor
    reif = mantel & (ab <= 0.027)
    t.setzen(reif, "Rusteisen", 1.7 + 0.8 * (t.rauschen(17.0, 2) > 0.2))
    t.setzen(reif & (t.rauschen(9.0, 9) > 0.36), "Rost", 0.8 + (t.rauschen(23.0, 4) > 0.3))
    grad = np.arctan2(t.z, t.x)
    t.setzen(reif & (np.mod(grad * 0.345 + 0.03, 0.217) < 2 * PX) & (ab < PX), "Rusteisen", 4.0)


def fass(n, m, daten):
    """Fass aus 116 Dreiecken: drei Zonen zu zehn Dauben, vorn Rand, Vertiefung und Deckel, hinten eine ebene Flaeche."""
    v, feld = len(n.flaechen), F.neu("fass")
    vorn = [(0.278, 0.96), (0.244, 0.96), (0.244, 0.915)]
    k = n.drehkoerper([(r, y) for y, r in FASS_PROFIL] + vorn[1:], 10, EINS, "fass", feld, start=P.FASS_START,
                      r_ref=P.FASS_REF, daten=daten)
    for r, y, name in ((0.278, 0.0, "hinten"), (0.244, 0.915, "deckel")):
        ring = [Vector((r * math.cos(math.radians(P.FASS_START + 36 * i)), y,
                        r * math.sin(math.radians(P.FASS_START + 36 * i)))) for i in range(10)]
        n.flaeche(k, ring, "fass", feld + name, [(p.x, p.z) for p in ring], daten)
    BB.bewegen(n, v, m)


def fassstapel():
    maler, anker = maler_von("fassstapel")
    maler["fass"] = fass_maler
    n = Netz()
    for k, (name, x, y, z, _) in enumerate(P.FASS_PLAETZE):
        n.gruppe(name)
        fass(n, P.liege(x, y, z), k)
    n.gruppe("chocks")
    for s in (-1, 1):
        for z in (-0.295, 0.295):
            P.keil(n, s * 0.63, z, s)
    return n, maler, anker


# ================================================================================================== Fassstapel zerbrochen
def stab(n, k, unten, oben, seed, daten=0, bauch=1.0, reihen=(0.0, 0.52, 1.0)):
    """Daube des halben Fasses wie R.stab (gleiche Zacken, Breite und Dicke), ein Knick weniger und innen gerade von Ende
    zu Ende: 26 statt 44 Dreiecke. Die losen Dauben behalten R.stab: An ihnen sieht man die Woelbung innen."""
    w = P.daube_winkel(k)
    u = P.jitter(seed, [unten] * 3, 0.055) if unten > 0.001 else 0.0
    o = P.jitter(seed + 1, [oben] * 3, 0.055) if oben < 0.959 else 0.96
    w = [w[0], (w[1] + w[2]) / 2, w[3]]
    mitte, halb = (w[0] + w[-1]) / 2, math.radians((w[-1] - w[0]) / 2)
    a, i, uv = BB.mantel(lambda y: P.FASS_REF - (P.FASS_REF - P.r_bei(y)) * bauch, w, u, o, 0.038, reihen,
                         lambda g: math.cos(halb) / math.cos(math.radians(g - mitte)), P.FASS_REF, P.FASS_START)
    i = [[s[0], s[-1]] for s in i]
    kp, feld = n.neu(), F.neu("daube")
    hell, innen = flach("Altholz", 7), flach("Altholz", 5 if k % 2 else 4)
    for j in (0, 1):
        for q in range(len(reihen) - 1):
            n.flaeche(kp, [a[j][q], a[j + 1][q], a[j + 1][q + 1], a[j][q + 1]], "fass", feld,
                      [uv[j][q], uv[j + 1][q], uv[j + 1][q + 1], uv[j][q + 1]], daten)
        n.flaeche(kp, [i[j + 1][0], i[j][0], i[j][1], i[j + 1][1]], "fass", innen, None, daten)
        for q, e in ((0, 0), (-1, 1)):
            n.flaeche(kp, [a[j][q], a[j + 1][q], i[j + 1][e], i[j][e]], "fass", hell, None, daten)
    for j in (0, 2):
        n.flaeche(kp, a[j] + [i[j][1], i[j][0]], "fass", hell, None, daten)


def reif(n, y, r, teile, daten):
    """Eisenreif mit dreikantigem Querschnitt: Aussenseite und vordere (obere) Kante wie in der Vorlage."""
    v = len(n.flaechen)
    n.ring([(r, y - 0.032), (r, y + 0.032), (r - 0.024, y + 0.032)], teile, EINS, "reif", F.neu("reif"), start=P.FASS_START,
           daten=daten)
    for i, f in enumerate(n.flaechen[v:]):                            # je Feld: aussen, vordere Kante, innen
        if i % 3:
            f["feld"] = flach("Rusteisen", 4 if i % 3 == 1 else 3)


def deckel(n, y0):
    """Ganzer Deckel mit Brandzeichen wie R.deckel; hinten laeuft er flach auf die Mitte zu statt eben zu sein."""
    r, k, feld = 0.262, n.neu(), F.neu("deckel_ganz")
    ring = [Vector((r * math.cos(math.radians(P.FASS_START + 36 * i)), y0 + 0.03,
                    r * math.sin(math.radians(P.FASS_START + 36 * i)))) for i in range(10)]
    n.flaeche(k, ring, "fass", feld, [(p.x + r, p.z + r) for p in ring])
    for a, b in zip(ring, ring[1:] + ring[:1]):
        n.flaeche(k, [b, a, Vector((0, y0, 0))], "fass", flach("Altholz", 3))


def fassstapel_zerbrochen():
    """Aufbau wie R.fass_zerbrochen, Zeile fuer Zeile dieselben Lagen und Zacken."""
    heil, _, _ = fassstapel()
    maler, anker = maler_von("fassstapel_zerbrochen")
    n = Netz()
    n.zone = BB.zone_von(heil)
    n.gruppe("barrel_left")
    v = len(n.flaechen)
    for k, ab in enumerate((0.74, 0.66, 0.46, 0.56, 0.36, 0.46, 0.38, 0.60, 0.50, 0.70)):
        stab(n, k, ab, 0.96, 110 + k, daten=k)
    deckel(n, 0.915)
    reif(n, 0.855, P.r_bei(0.855) + 0.02, 10, 1)
    BB.bewegen(n, v, Matrix.Translation((-0.34, 0, -0.02)) @ Matrix.Rotation(math.radians(R.HALB_GIER), 4, "Y")
               @ Matrix.Translation((0, 0, -0.17)) @ P.liege(0.0, P.FLACHSEITE - 0.012, 0.0))
    BB.aufsetzen(n, v)
    n.gruppe("barrel_right")
    for i, (gx, gz, gier, seite, ab, bis) in enumerate(((0.48, 0.36, 32, -90, 0.10, 0.90), (0.54, -0.08, -10, 90, 0.04, 0.80),
                                                        (0.22, -0.40, 24, 0, 0.12, 0.92))):
        R.daube_legen(n, gx, gz, gier, seite, ab, bis, 140 + i, 10 + i)
    n.gruppe("barrel_top")
    v = len(n.flaechen)
    reif(n, 0.0, 0.27, 11, 4)
    BB.bewegen(n, v, Matrix.Translation((0.17, 0.033, 0.10)) @ Matrix.Rotation(math.radians(5), 4, "Z"))
    BB.aufsetzen(n, v)
    R.daube_legen(n, -0.10, 0.41, 86, -90, 0.28, 0.92, 173, 40)
    n.gruppe("chocks")
    for gx, gz in ((-0.63, -0.10), (0.62, -0.40)):
        P.keil(n, gx, gz, -1 if gx < 0 else 1)
    return n, maler, anker


# ========================================================================================================= Kopflose Statue
def rohr_gebrochen(n, punkte, radien, seg, feld, spitze):
    """Rohr wie Netz.rohr, das letzte Ende laeuft als Bruchflaeche auf eine flache Spitze zu."""
    n.rohr(punkte, radien, seg, "aermel", feld)
    ende = n.flaechen.pop()
    pts, sp = ende["pts"], Vector(spitze)
    for i, a in enumerate(pts):
        b = pts[(i + 1) % seg]
        L = (b - a).length
        n.flaeche(ende["k"], [a, b, sp], "bruch", feld + "bruch", [(0, 0), (L, 0), (L / 2, ((a + b) / 2 - sp).length)])


def zipfel(n, x0, x1, z0, z1, oben, unten):
    """Aermelbehang als Keil: oben ein Rechteck, unten eine schraege Kante (8 Dreiecke)."""
    k, f, zm = n.neu(), F.neu("behang"), (z0 + z1) / 2
    A, B, C, D = (Vector(p) for p in ((x0, oben, z0), (x1, oben, z0), (x1, oben, z1), (x0, oben, z1)))
    U, V = Vector((x0 * 0.7 + x1 * 0.3, unten, zm)), Vector((x0 * 0.3 + x1 * 0.7, unten - 0.04, zm))
    for nr, (pts, achse) in enumerate((([D, C, V, U], 0), ([B, A, U, V], 0), ([A, D, U], 2), ([C, B, V], 2))):
        n.flaeche(k, pts, "zipfel", "%s%d" % (f, nr), [(p[achse], p.y) for p in pts])
    n.flaeche(k, [A, B, C, D], "zipfel", f + "o", [(p.x, p.z) for p in (A, B, C, D)])


def statue_kopflos():
    maler, anker = maler_von("statue_kopflos")
    n = Netz()
    n.gruppe("plinth")
    F.block(n, -0.39, 0.39, 0.0, 0.11, -0.39, 0.39, "sockel", "s1", verdeckt={"-y"})
    F.block(n, -0.31, 0.31, 0.11, 0.43, -0.31, 0.31, "schaft", "s2", verdeckt={"-y", "+y"})
    F.block(n, -0.37, 0.37, 0.43, 0.52, -0.37, 0.37, "gesims", "s3")
    n.gruppe("figure", (0.0, 0.52, 0.0))
    ab = len(n.flaechen)
    # Gewand und Kragen sind ein Koerper; die Falten haben so viele Ecken wie in der Vorlage
    ringe = [F.oval(y, rx, zv, zh, 12, cz=cz, faktoren=[1 + (f - 1) * amp for f in P.FALTEN])
             for y, rx, zv, zh, cz, amp in P.RINGE[:4] + ((1.60, 0.230, 0.14, 0.16, 0.035, 0.08),)]
    kragen = F.oval(1.655, 0.190, 0.118, 0.165, 12, cz=0.025)
    ringe.append([(x, y + (0.065 if z < -0.02 else 0.0), z) for x, y, z in kragen])
    F.loft(n, ringe, "gewand", "gewand", unten_flach=("Stein", 4), spitze=(0.0, 1.665, 0.03))
    for f in n.flaechen[ab:]:
        if min(p.y for p in f["pts"]) > 1.59:
            f["tag"] = "kragen"
    F.loft(n, [P.zackenring(1.64, 0.088, 0.084, 0.05, [0.0], seg=6),
               P.zackenring(1.725, 0.072, 0.070, 0.062, [0.0, 0.040, 0.018, 0.064, 0.036, 0.020], seg=6)],
           "bruch", "hals", spitze=(0.010, 1.752, 0.052), unten_flach=("Stein", 4))
    # linker Arm (bei +x) haelt das Buch, der rechte ist am Unterarm abgebrochen
    n.rohr([(0.19, 1.575, 0.035), (0.270, 1.32, 0.075), (0.150, 1.205, 0.215)], [0.088, 0.084, 0.060], 5, "aermel",
           F.neu("arm_l"))
    rohr_gebrochen(n, [(-0.190, 1.575, 0.035), (-0.272, 1.32, 0.070), (-0.212, 1.283, 0.165)], [0.088, 0.084, 0.058], 5,
                   F.neu("arm_r"), (-0.190, 1.276, 0.200))
    zipfel(n, 0.175, 0.300, 0.03, 0.14, 1.30, 0.94)
    zipfel(n, -0.305, -0.175, 0.02, 0.13, 1.30, 0.99)
    a, b = Vector((0.150, 1.200, 0.230)), Vector((0.050, 1.160, 0.262))
    q = (b - a).normalized().cross(Vector((0, 0, 1))).normalized()
    d = q.cross((b - a).normalized()).normalized()
    F.loft(n, [[c + q * w + d * t, c - q * w + d * t, c - q * w - d * t, c + q * w - d * t]
               for c, w, t in ((a, 0.042, 0.030), (b, 0.034, 0.018))], "hand", "hand")
    F.block(n, -0.130, 0.110, -0.075, 0.075, -0.040, 0.030, "buch", "buch",
            m=lage(-0.012, 1.155, 0.245, gier=-6, nick=-10, roll=-14))
    P.skalieren(n, ab)

    n.gruppe("head_fallen")
    v = len(n.flaechen)
    kr = []
    for y, rx, zv, zh, cz, vorn in ((-0.045, 0.158, 0.125, 0.13, 0.0, 1.0), (0.065, 0.150, 0.170, 0.15, 0.0, 0.16),
                                    (0.175, 0.148, 0.190, 0.16, -0.005, 0.28), (0.265, 0.104, 0.150, 0.12, -0.02, 0.92)):
        r = F.oval(y, rx, zv, zh, 8, cz=cz)
        r[0] = (r[0][0], y, cz + zv * vorn)
        kr.append(r)
    F.loft(n, kr, "kapuze", "kapuze", spitze=(0.0, 0.325, -0.085))
    gesicht = [[(-0.030, 0.015, 0.020), (0.030, 0.015, 0.020), (0.022, 0.012, 0.088), (-0.022, 0.012, 0.088)],
               [(-0.064, 0.085, 0.010), (0.064, 0.085, 0.010), (0.038, 0.085, 0.108), (-0.038, 0.085, 0.108)],
               [(-0.064, 0.175, 0.010), (0.064, 0.175, 0.010), (0.046, 0.180, 0.092), (-0.046, 0.180, 0.092)]]
    F.loft(n, gesicht, "gesicht", "gesicht")
    BB.bewegen(n, v, Matrix.Diagonal((1.2, 1.17, 1.2, 1.0)))
    BB.legen(n, v, x=0.60, z=0.20, gier=-24, roll=14, nick=-62, hoch=0.3, ruhen=False)
    for i, (x, z, s) in enumerate(((0.30, 0.47, 0.060), (0.80, 0.02, 0.046), (0.46, 0.44, 0.038))):
        F.ringform(n, [(s, 0.0), (s * 0.55, s * 0.95)], 3, lage(x, 0, z, gier=20 + 47 * i), "bruch", "splitter%d" % i,
                   unten_flach=("Stein", 2))
    return n, maler, anker


# ================================================================================================================ Kerzen
def kerze(n, m, hoehe, dicke, daten, ecken=5):
    """Kerze der Vorlage (Fuss breiter, gleiche Hoehe), oben eben, der Docht eine schmale Spitze: 20 Dreiecke, 16 mit vier
    Ecken."""
    F.ringform(n, [(0.040 * dicke, 0.0), (0.029 * dicke, hoehe + 0.005)], ecken, m, "wachs", "kerze%d" % daten, daten=daten,
               unten_flach=("Wachsleinen", 1))
    F.ringform(n, [(0.0068, hoehe + 0.004)], 3, m, "docht", "docht%d" % daten, spitze=hoehe + 0.034,
               unten_flach=("Tiefe", 0))


def wachs(oben):
    """Wachs der Vorlage, dazu um den Docht eine dunklere Mulde. oben: [(x, z)] der Kerzen."""
    def maler(t):
        P.wachs(3.5)(t)
        d = np.min([np.hypot(t.x - x, t.z - z) for x, z in oben], axis=0)
        t.setzen((t.ny > 0.7) & (d < 1.1 * PX), "Wachsleinen", 2.4)
    return maler


# =============================================================================================================== Laterne
def laterne():
    maler, anker = maler_von("laterne")
    maler["stab"] = eisen(2.2, 0.42, 4.4)
    n = Netz()
    n.gruppe("chain")
    F.ringform(n, [(0.085, -0.053), (0.115, -0.006)], 6, EINS, "platte", "platte", start=22.5, oben_flach=("Eisen", 1))
    F.eisenring_schlank(n, Matrix.Translation((0, -0.082, 0)), 0.038, 0.020, "eisen", "oese", seg=4)
    L, W, s = 0.162, 0.082, 0.023
    y = -0.095 - L / 2
    for i in range(4):                                                # zuerst=1 wie in der Vorlage
        xa = (1, 0, 0) if i % 2 else (0, 0, 1)
        F.glied_schlank(n, F.basis((0, y, 0), xa, (0, 1, 0)), L, W, s, "eisen", "kette%d" % (i % 2), 6 if i % 2 else 4)
        y -= F.teilung(L, s)
    ende = -0.095 - (L + 3 * F.teilung(L, s))
    n.gruppe("lantern", (0.0, ende, 0.0))
    y = ende + 0.012
    F.eisenring_schlank(n, Matrix.Translation((0, y - 0.035, 0)), 0.042, 0.022, "eisen", "bogenoese", seg=4)
    top = y - 0.072
    F.ringform(n, [(0.225, top - 0.155), (0.215, top - 0.128), (0.036, top - 0.024), (0.030, top + 0.012)], 4, EINS, "dach",
               "dach", start=45)
    oben, unten, h = top - 0.150, top - 0.500, 0.130
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * (h + 0.005), sz * (h + 0.005)
            F.dreikantzug(n, [(x, unten, z), (x, oben, z)], 0.036, 0.030, (sx, 0, sz), "stab", "pfosten")
    for gier in (0, 90, 180, 270):
        m = lage(gier=gier)
        vorn = m.to_3x3() @ Vector((0, 0, 1))
        bogen = [(-h, -0.115), (-h * 0.55, -0.050), (0, -0.012), (h * 0.55, -0.050), (h, -0.115)]
        for (xa, ya), (xb, yb) in zip(bogen, bogen[1:]):
            F.tetrastab(n, m @ Vector((xa, oben + ya, h)), m @ Vector((xb, oben + yb, h)), 0.022, 0.022, vorn, "duenn",
                        F.neu("bogen"))
        F.tetrastab(n, m @ Vector((-h, unten + 0.085, h)), m @ Vector((h, unten + 0.085, h)), 0.028, 0.026, vorn, "duenn",
                    F.neu("sprosse"))
    F.ringform(n, [(0.200, unten + 0.020), (0.185, unten - 0.010)], 4, EINS, "boden", "boden", start=45, spitze=unten - 0.040)
    F.ringform(n, [(0.014, unten - 0.034), (0.038, unten - 0.070)], 4, EINS, "zapfen", "zapfen", start=0,
               spitze=unten - 0.130, unten_flach=("Eisen", 1))
    n.gruppe("candle", (0.0, ende, 0.0))
    y0 = unten + 0.018
    F.ringform(n, [(0.072, y0)], 6, EINS, "wachs", "lache", spitze=y0 + 0.020, unten_flach=("Wachsleinen", 1))
    kerze(n, lage(0, y0 + 0.015, 0, gier=80), 0.13, 1.50, 2)

    def zapfen(t):
        P.eisen(2.6, 0.40, licht=0)(t)
        t.setzen((t.y < unten - 0.070) & (t.y > unten - 0.070 - 1.3 * PX), "Eisen", 4.8)
    maler.update(duenn=lambda t: t.setzen(None, "Eisen", 3.7), zapfen=zapfen, wachs=wachs([(0.0, 0.0)]))
    return n, maler, anker


# ===================================================================================================== Grosser Kerzenstaender
def kerzenstaender_gross():
    maler, anker = maler_von("kerzenstaender_gross")
    ry, rr = 1.46, 0.36
    platz = [(rr * math.cos(math.radians(90 + 72 * i)), rr * math.sin(math.radians(90 + 72 * i))) for i in range(5)]
    n = Netz()
    n.gruppe("stand")
    for k in range(3):
        m = lage(gier=30 + 120 * k)
        pts = [m @ Vector(p) for p in ((0.0, 0.34, 0), (0.12, 0.23, 0), (0.25, 0.030, 0), (0.330, 0.0225, 0),
                                       (0.388, 0.100, 0))]
        F.dreikantzug(n, pts, 0.058, 0.052, m.to_3x3() @ Vector((0.6, 1, 0)), "stab", "bein", spitz=True)
    F.ringform(n, [(0.036, 0.24), (0.036, 1.55)], 4, lage(), "schaft", "schaft", start=0, unten_flach=("Eisen", 1),
               oben_flach=("Eisen", 1))
    for y, r, hh, ecken in ((0.34, 0.090, 0.09, 6), (0.80, 0.066, 0.055, 5), (1.06, 0.056, 0.045, 4)):
        F.doppelspitze(n, r, y - hh, y, y + hh, ecken, EINS, "knauf", "knauf", start=90 if ecken > 4 else 45)
    n.ring([(rr + 0.021, ry - 0.028), (rr + 0.024, ry + 0.028), (rr - 0.024, ry + 0.028)], 10, EINS, "reif", F.neu("reif"),
           start=90)
    for i, (x, z) in enumerate(platz):
        c, s = x / rr, z / rr
        F.dreikantzug(n, [(x, ry - 0.005, z), (0.225 * c, 1.290, 0.225 * s), (0.0, 1.12, 0.0)], 0.036, 0.034, (c, -0.8, s),
                      "stab", "arm%d" % i, spitz=True)
        F.ringform(n, [(0.070, ry + 0.050)], 5, lage(x, 0, z), "pfanne", "pfanne%d" % i, spitze=ry + 0.004)
        F.ringform(n, [(0.031, ry - 0.026)], 3, lage(x, 0, z, gier=-72 * i), "knauf", "tropf%d" % i, spitze=ry - 0.14,
                   unten_flach=("Eisen", 1))
    F.ringform(n, [(0.088, 1.600)], 6, EINS, "pfanne", "mitte", spitze=1.520)
    n.gruppe("candles", (0.0, ry, 0.0))
    for i, hoch in enumerate((0.17, 0.11, 0.23, 0.08, 0.19)):
        x, z = platz[i]
        kerze(n, lage(x, ry + 0.050, z, gier=40 * i), hoch, 1.15, i, 5 if hoch > 0.12 else 4)
    kerze(n, lage(0.0, 1.600, 0.0, gier=200), 0.262, 1.45, 5)

    def pfanne(t):
        """Flache Schale: heller Rand, zur Kerze hin dunkel."""
        P.eisen(2.6, 0.40, licht=0)(t)
        d = np.min([np.hypot(t.x - x, t.z - z) for x, z in platz + [(0.0, 0.0)]], axis=0)
        rand = np.where(np.hypot(t.x, t.z) < 0.2, 0.072, 0.053)
        oben = t.ny > 0.7
        t.setzen(oben, "Eisen", 2.0)
        t.setzen(oben & (d > rand), "Eisen", 4.8)
        kante = np.where(np.hypot(t.x, t.z) < 0.2, 1.600, ry + 0.050)
        t.setzen(~oben & (kante - t.y < 1.2 * PX), "Eisen", 4.8)

    def kranz(t):
        P.eisen(2.2, 0.40, licht=0)(t)
        t.setzen(t.ny > 0.7, "Eisen", 3.4)
        t.setzen((np.abs(t.ny) < 0.6) & (np.hypot(t.x, t.z) > rr) & (ry + 0.028 - t.y < 1.2 * PX), "Eisen", 5.0)

    def schaft(t):
        P.eisen(2.3, 0.42, licht=0)(t)
        t.setzen(np.mod(np.degrees(np.arctan2(t.z, t.x)), 90.0) < 28.0, "Eisen", 4.4)
    maler.update(stab=eisen(2.3, 0.42, 4.4), schaft=schaft, pfanne=pfanne, reif=kranz,
                 wachs=wachs(platz + [(0.0, 0.0)]))
    return n, maler, anker


# ============================================================================================================ Spinnweben A
def spinnweben():
    """Wie R.spinnweben, Faden fuer Faden gleich breit. Die zwei innersten Ringe und die kurzen losen Faeden sind gerade
    (dort lag der Knick unter 2 cm). Farbe: Grau der Vorschau (#1544)."""
    hell, mittel = flach("Webgrau", 1), flach("Webgrau", 0)
    n = Netz()
    n.gruppe("web")
    fr = R.rahmen()
    anz = len(fr)
    for i in range(anz):
        R.band(n, [fr[i], fr[(i + 1) % anz]], 0.027, "rahmen", hell)
        R.band(n, [R.NABE, fr[i]], 0.022, "speiche", hell)
    r = random.Random(7)
    loecher = {(1, 3), (2, 3), (6, 4), (7, 4), (8, 1), (4, 2)}
    for ring, t in enumerate((0.17, 0.33, 0.50, 0.68, 0.85)):
        for i in range(anz):
            a, b = R.ringpunkt(fr, i, t), R.ringpunkt(fr, i + 1, t)
            if (i, ring) in loecher:
                ende = a + Vector((r.uniform(-0.03, 0.03), -0.11 - 0.02 * ring, r.uniform(-0.03, 0.03)))
                R.band(n, [a, ende], 0.017, "lose", mittel)
                continue
            R.band(n, [a, b] if ring < 2 else [a, R.bogenmitte(a, b, t), b], 0.018, "ring", mittel if ring else hell)
    for p, lang in ((fr[2], 0.30), (R.ringpunkt(fr, 6, 0.85), 0.34)):
        R.band(n, [p, p + Vector((0.012, -lang * 0.55, 0.0)), p + Vector((-0.006, -lang, 0.008))], 0.017, "lose", mittel)
    return n, {}, {}


# ================================================================================================================ Bauen
STUECKE = {"fassstapel": fassstapel, "fassstapel_zerbrochen": fassstapel_zerbrochen, "statue_kopflos": statue_kopflos,
           "laterne": laterne, "spinnweben": spinnweben, "kerzenstaender_gross": kerzenstaender_gross}
GRENZE = {"zerbrochen": 600}


def bauen(name, ordner, schattiert=True):
    """Wie props.bauen (Ansatzpunkte, 32 Farben), nur mit den Stuecken von hier."""
    P.STUECKE[name] = STUECKE[name]
    return P.bauen(name, ordner, schattiert)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(argv[argv.index("--ordner") + 1]) if "--ordner" in argv else os.path.join(HIER, "modell")
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else list(STUECKE)
    liste = []
    for name in nur:
        bpy.ops.wm.read_factory_settings(use_empty=True)          # je Stueck frisch: gleiche Namen, gleiche Datei
        z = bauen(name, ordner, schattiert="--flach" not in argv)
        zu = GRENZE.get(name.rsplit("_", 1)[-1], 400)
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
