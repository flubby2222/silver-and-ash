"""Zerbrochene Zustaende zu Props Paket 1 (Issue #1418): Fass, Kuerbis, Kistenstapel, Tisch, Stuhl, Eimer, Urne.

Aufruf: blender --background --python zerbrochen.py [-- --runde 3 --ordner ZIEL --flach --nur fass,urne]
Runde 2 baut Kuerbis, Kistenstapel, Stuhl und Urne neu (Funktionen *_2) nach modell_r2/; Fass, Tisch und Eimer
gelten aus Runde 1. Ohne --runde entsteht Runde 1 unveraendert.
Runde 3 (Issue #1443, Urteil des Menschen vom 26.12.2026: "Kuerzen") baut alle sieben mit hoechstens 600 Dreiecken nach
assets/models/ (prop_<name>_broken), Funktionen *_3; Bruchbild, Farben, Knoten und Drehpunkte wie zuvor.
Schreibt je Stueck <name>_zerbrochen.glb/.png nach modell/ und kennzahlen.json. Gleiche Knotennamen und Drehpunkte wie
beim heilen Stueck (props-paket1-1399/props.py), gleiche Palette, gleiche Maler. Koordinaten wie im Spiel.

Jedes Truemmerstueck wird dort gebaut, wo es heil sass, und dann abgelegt (tools/models/bruch_bausteine.py).
"""
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "props-paket1-1399")))
import props as P  # noqa: E402  (legt auch tools/models in den Pfad)
import prop_bausteine as PB  # noqa: E402
import bruch_bausteine as BB  # noqa: E402
from prop_bausteine import Netz, flach, lage  # noqa: E402

PX = P.PX
BRUCH_HOLZ = flach("Altholz", 6)                      # frische Bruchkante: hell, das traegt im Nebel
INNEN_HOLZ = flach("Altholz", 3)


def heil(name, runde=1):
    """(netz, maler) des heilen Stuecks."""
    return P.stuecke(runde)[name]()


def neu(name, runde=1):
    """(leeres Netz mit der Zone des heilen Stuecks, Maler des heilen Stuecks)."""
    netz, maler = heil(name, runde)
    n = Netz()
    n.zone = BB.zone_von(netz)
    return n, maler


def teil(n):
    """Merkt den Beginn eines Truemmerstuecks."""
    return len(n.flaechen)


def jitter(seed, werte, hub):
    r = random.Random(seed)
    return [w + (hub if j % 2 else -hub) * r.uniform(0.35, 1.0) for j, w in enumerate(werte)]


def stab(n, winkel, unten, oben, ringe, dicke, feld, tag="daube", daten=0, kante=BRUCH_HOLZ, innen=INNEN_HOLZ,
         r_ref=0.345, start=-108.0):
    """Fassdaube (oder ein Stueck davon) als geschlossener Koerper mit gezackten Enden; flach wie die heile Daube."""
    mitte = (winkel[0] + winkel[-1]) / 2
    halb = math.radians((winkel[-1] - winkel[0]) / 2)
    sehne = lambda g: math.cos(halb) / math.cos(math.radians(g - mitte))
    a, i, uv = BB.mantel(lambda y: P.r_bei(ringe, y), winkel, unten, oben, dicke, (0.0, 0.34, 0.67, 0.85, 1.0), sehne,
                         r_ref, start)
    v = teil(n)
    BB.schale(n, a, i, tag, feld, "", kante, uv, daten=daten)
    innenseite = [f for f in n.flaechen[v:] if f["feld"] == ("feld", "")]
    for nr, f in enumerate(innenseite):                                 # je Spalte vier Reihen, die oberste splittert
        f["feld"] = flach("Altholz", 5) if nr % 4 == 3 else innen


def stehend(x, z, laenge, gier=0.0):
    """Lage fuer BB.brett als stehendes Brett: Laenge nach oben, Breite entlang x, Dicke entlang z, Fuss bei y = 0."""
    s = Matrix(((0, 0, 1, 0), (1, 0, 0, laenge / 2), (0, 1, 0, 0), (0, 0, 0, 1)))
    return lage(x, 0, z, gier=gier) @ s


def bogen(n, r, y, grad0, grad1, hoehe, dicke, feld, daten=0, teile=8):
    """Gesprungener Reif: offenes Band aus Rusteisen von grad0 bis grad1, Mitte auf Hoehe y."""
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile + 1)]
    a, i, uv = BB.mantel(lambda _: r, winkel, y - hoehe / 2, y + hoehe / 2, dicke, (0.0, 0.5, 1.0), None, r, grad0)
    BB.schale(n, a, i, "eisen", feld, feld + "i", flach("Rusteisen", 3), uv, daten=daten)


def pfosten(n, x, z, hoch, breit, tag, feld, daten=0, seed=1, zacke=0.04, m=None):
    """Stehendes, oben abgebrochenes Kantholz."""
    m = m or Matrix.Identity(4)
    BB.brett(n, BB.enden(hoch, breit, seed, 2, 0.0, zacke), breit, m @ stehend(x, z, hoch), tag, feld, daten)


# ================================================================================================================== Fass
def fass():
    n, maler = neu("fass")
    ringe = [(0.0, 0.278), (0.29, 0.345), (0.67, 0.345), (0.96, 0.278)]
    start, seg, rref = -108.0, 10, 0.345
    n.gruppe("staves")
    # Rueckwand steht gezackt (Grad 180..360 = hinten), vorn bleiben nur zwei kurze Zaehne
    hoehen = {0: 0.54, 1: 0.40, 2: 0.19, 3: 0.055, 7: 0.10, 8: 0.31, 9: 0.45}
    for i, h in hoehen.items():
        a0 = start + i * 36
        oben = jitter(100 + i, [h] * 4, 0.07 if h > 0.2 else 0.025)
        stab(n, [a0, a0 + 12, a0 + 24, a0 + 36], 0.0, oben, ringe, 0.036, "aussen", daten=i)
    n.scheibe(0.252, 0.022, 0.045, seg, lage(), "boden", "boden", start=start, unten=("Altholz", 1),
              rand=("Altholz", 1))
    maler["boden"] = P.holz(2.4, brett=1.0, strich=0.9, achse="u", bretter=0.13)

    n.gruppe("hoops")                                   # unterer Reif haelt nur noch die Rueckwand
    bogen(n, P.r_bei(ringe, 0.075) + 0.006, 0.075, 140.0, 392.0, 0.045, 0.011, "reif_u", teile=9)
    v = teil(n)                                         # zweiter Reif: gesprungen, liegt flach unter den Truemmern
    bogen(n, 0.30, 0.0, -30.0, 222.0, 0.045, 0.012, "reif_o", daten=1, teile=9)
    BB.legen(n, v, x=0.0, z=0.05, gier=-14)

    n.gruppe("lid")                                     # Deckel in zwei Haelften: eine flach vorn, eine lehnt hinten
    r = 0.264
    for nr, (zs, seite) in enumerate((((-0.245, -0.16, -0.075, 0.0, 0.075, 0.16, 0.245), 1),
                                      ((-0.23, -0.12, -0.02, 0.09, 0.23), -1))):
        rnd = random.Random(7 + nr)
        spalten = [(z, (0.0 if j % 2 else -0.05) + rnd.uniform(-0.015, 0.015), math.sqrt(max(r * r - z * z, 0.004)))
                   for j, z in enumerate(zs)]
        v = teil(n)
        BB.brett(n, spalten, 0.023, lage(0, 0.907, 0, gier=0 if seite > 0 else 180), "deckel", "deckel%d" % nr, nr,
                 links=True, rechts=False, seite=("Altholz", 2))
        if nr == 0:
            BB.legen(n, v, x=0.10, z=0.14, gier=-68, roll=4)
        else:
            BB.legen(n, v, x=-0.09, z=-0.09, gier=90, nick=52, ruhen=False)

    n.gruppe("staves")                                  # zwei abgebrochene obere Daubenhaelften, gekreuzt
    v = teil(n)
    stab(n, [-108, -96, -84, -72], jitter(8, [0.52] * 4, 0.06), 0.96, ringe, 0.036, "stueck_b", daten=4)
    BB.legen(n, v, x=-0.13, z=0.14, nick=-90, gier=-24, hoch=1.0)
    v = teil(n)
    stab(n, [-108, -96, -84, -72], jitter(3, [0.56] * 4, 0.06), 0.96, ringe, 0.036, "stueck_a", daten=11)
    BB.legen(n, v, x=0.03, z=0.20, nick=90, gier=74, hoch=1.0)
    v = teil(n)                                         # Spund auf dem Boden
    r0 = P.r_bei(ringe, 0.45) * math.cos(math.radians(18))
    n.rohr([(0, 0.45, r0 - 0.012), (0, 0.45, r0 + 0.014)], 0.027, 6, "spund", "spund")
    BB.legen(n, v, x=0.27, z=0.27, gier=35)
    return n, maler


# ================================================================================================================ Kuerbis
K_RINGE = [(0.0, 0.15), (0.07, 0.258), (0.19, 0.288), (0.31, 0.248), (0.385, 0.135)]


def rippe(grad):
    x = (grad + 90.0) / 18.0
    k = math.floor(x + 1e-6)
    f = lambda j: 0.855 if j % 2 == 0 else 1.0
    return f(k) + (f(k + 1) - f(k)) * max(0.0, x - k)


def fleisch(t, kern_farbe=4.0):
    s = np.full(t.n, 4.2)
    n = t.rauschen(17.0, 31)
    s += 0.8 * (n > 0.28) - 1.2 * (n < -0.26)
    s -= 1.6 * (t.y < 0.05)
    t.setzen(None, "Kuerbis", s)
    kern = t.rauschen(30.0, 41) > 0.5
    t.setzen(kern, "Wachsleinen", kern_farbe)


def mus(t, kern_farbe=4.0):
    s = np.full(t.n, 2.6)
    n = t.rauschen(22.0, 33)
    s += 1.2 * (n > 0.25) - 1.0 * (n < -0.25)
    t.setzen(None, "Kuerbis", s)
    t.setzen(t.rauschen(31.0, 43) > 0.42, "Wachsleinen", kern_farbe)


K_SCHNITT = flach("Wachsleinen", 2)                  # mattes Fruchtfleisch an der Bruchkante: heller als die Haut, leuchtet nicht


def scherbe_k(n, grad0, spalten, y0, y1, feld, seed, schritt=18.0, hub=0.03, schnitt=K_SCHNITT):
    winkel = [grad0 + schritt * j for j in range(spalten + 1)]
    unten = jitter(seed, [y0] * len(winkel), hub)
    oben = jitter(seed + 50, [y1] * len(winkel), hub * 0.6)
    oben[0] = oben[-1] = y1 - 0.06                                           # Spitze in der Mitte: Scherbe, kein Kasten
    a, i, uv = BB.mantel(lambda y: P.r_bei(K_RINGE, y), winkel, unten, oben, 0.034, (0.0, 0.5, 1.0), rippe, 0.27)
    BB.schale(n, a, i, "haut", feld, feld + "i", schnitt, uv, tag_i="fleisch", glatt=False)


K_BASIS = [0.19, 0.20, 0.17, 0.12, 0.13, 0.08, 0.065, 0.055, 0.045, 0.055, 0.045, 0.06, 0.07, 0.085, 0.11, 0.09, 0.13, 0.15,
           0.16, 0.18]


def kuerbis(schnitt=K_SCHNITT):
    n, maler = neu("kuerbis")
    maler.update({"fleisch": fleisch, "mus": mus})
    n.gruppe("body")
    # Schale unten: kleiner als der heile Bauch (Faktor 0.78), hinten hoch, vorn aufgerissen
    eng = lambda y: P.r_bei(K_RINGE, y) * 0.8
    winkel = [-90 + 18 * j for j in range(20)]
    oben = jitter(9, K_BASIS, 0.028)
    v = teil(n)
    a, i, uv = BB.mantel(eng, winkel, 0.0, oben, 0.036, (0.0, 0.3, 0.65, 1.0), rippe, 0.27)
    BB.schale(n, a, i, "haut", "haut", "innen", schnitt, uv, rundum=True, tag_i="fleisch")
    n.drehkoerper([(0.0, 0.004), (0.104, 0.004), (0.104, 0.032), (0.0, 0.038)], 10, lage(), "fleisch", "grund")
    n.drehkoerper([(0.0, 0.03), (0.10, 0.035), (0.062, 0.07), (0.0, 0.085)], 8, lage(-0.012, 0, -0.015), "mus", "mus",
                  r_ref=0.12)
    BB.bewegen(n, v, Matrix.Translation((-0.02, 0, -0.045)))

    v = teil(n)                                                             # grosse Spalte, Fleisch nach oben
    scherbe_k(n, 54, 3, 0.10, 0.35, "s1", 21, schnitt=schnitt)
    BB.legen(n, v, x=0.12, z=0.17, nick=-94, gier=28)
    v = teil(n)                                                             # Spalte, Haut nach oben
    scherbe_k(n, 126, 3, 0.11, 0.35, "s2", 27, schnitt=schnitt)
    BB.legen(n, v, x=-0.15, z=0.15, nick=82, gier=-36)
    v = teil(n)                                                             # kleine Spalte, seitlich
    scherbe_k(n, -18, 2, 0.14, 0.33, "s3", 33, schnitt=schnitt)
    BB.legen(n, v, x=0.21, z=-0.02, nick=-90, gier=100)

    # Deckel mit Stiel: liegt gekippt hinten rechts
    v = teil(n)
    kappe = [(0.0, 0.318), (0.19, 0.322), (0.12, 0.38), (0.05, 0.376), (0.0, 0.362)]
    n.drehkoerper(kappe, 20, lage(), "haut", "kappe", rmod=lambda i, s: 0.855 if i % 2 == 0 else 1.0, start=-90.0,
                  r_ref=0.27, glatt=False)
    zacken = jitter(61, [0.0] * 20, 0.03)
    for f in n.flaechen[v:]:
        for p in f["pts"]:
            if abs(p.y - 0.322) < 1e-4:
                grad = math.degrees(math.atan2(p.z, p.x))
                p.y += zacken[int(round((grad + 90) / 18)) % 20]
    for f in n.flaechen[v:v + 20]:
        f["tag"], f["feld"] = "fleisch", ("feld", "kappe_unten")
    n.gruppe("stem", (0.0, 0.37, 0.0))
    n.rohr([(0, 0.35, 0), (0.008, 0.425, 0.004), (0.04, 0.47, 0.01), (0.095, 0.483, 0.016)],
           [0.05, 0.03, 0.022, 0.025], 6, "stiel", "stiel")
    umriss = [(-0.01, 0.0), (0.05, -0.062), (0.13, -0.045), (0.175, 0.0), (0.11, 0.064), (0.03, 0.05)]
    n.prisma(umriss, 0.01, lage(-0.015, 0.392, 0.02, gier=215) @ lage(roll=-15) @ lage(nick=-90), "blatt", "blatt",
             seiten=("Ranke", 1), rueck=("Ranke", 1))
    BB.legen(n, v, x=0.14, z=-0.14, roll=-52, gier=14)
    return n, maler


# ========================================================================================================== Kistenstapel
def riegel(n, x, y, z, lang, gier, tag, feld, daten, hoch=0.07, dick=0.035):
    n.quader((lang, hoch, dick), lage(x, y, z, gier=gier), tag, feld, maser="x", daten=daten, teilfeld=False,
             verdeckt={"-y"}, ersatz=("Altholz", 3))


def tafel(n, s, hoehen, tag, feld, daten, seed, pfosten_h=None, strebe=True, zacke=0.035, schlank=False):
    """Eine Kistenwand in der xy-Ebene, Fuss bei y = 0, Aussenseite +z: vier Bretter, Riegel unten, Pfosten, Strebe."""
    v = teil(n)
    w = (s - 0.14) / len(hoehen)
    for i, h in enumerate(hoehen):
        x = -(s - 0.14) / 2 + w * (i + 0.5)
        (BB.brett_schlank if schlank else BB.brett)(
            n, BB.enden(h, w - 0.004, seed + i, 3 if schlank else 2, 0.0, zacke), 0.02, stehend(x, 0.0, h), "brett" + tag,
            "%s_w%d" % (feld, i), daten + i, unten="%s_r%d" % (feld, i))
    riegel(n, 0, 0.035, 0.022, s - 0.14, 0, "latte" + tag, feld + "_u", daten + 7, dick=0.028)
    if pfosten_h:
        for k, (sx, h) in enumerate(zip((-1, 1), pfosten_h)):
            if h > 0:
                pfosten(n, sx * (s / 2 - 0.035), 0.012, h, 0.07, "latte" + tag, "%s_p%d" % (feld, k), daten + 9 + k,
                        seed + 20 + k)
    if strebe:
        lang = min(max(hoehen) - 0.08, s - 0.2) * 1.15
        if lang > 0.18:
            BB.brett(n, BB.enden(lang, 0.06, seed + 40, 2, 0.0, 0.035), 0.014,
                     lage(-s / 2 + 0.11 + lang * 0.34, 0.07 + lang * 0.34, 0.018) @ lage(roll=45) @ lage(nick=90),
                     "latte" + tag, feld + "_s", daten + 8)
    return v


def rahmen_unten(n, s, m, tag, feld, daten):
    """Stehengebliebener Bodenrahmen mit Bodenbrettern."""
    h, b = s / 2, 0.07
    for sz in (-1, 1):
        n.quader((s - 0.004, b, b - 0.001), m @ lage(0, b / 2, sz * (h - b / 2)), "latte" + tag,
                 feld + "r%d" % sz, maser="x", daten=daten + 2 + sz, teilfeld=False, verdeckt={"-y"},
                 ersatz=("Altholz", 3))
    for sx in (-1, 1):
        n.quader((b - 0.0015, b - 0.001, s - 2 * b), m @ lage(sx * (h - b / 2), b / 2, 0), "latte" + tag,
                 feld + "q%d" % sx, maser="z", daten=daten + 4 + sx, teilfeld=False, verdeckt={"-y", "+z", "-z"},
                 ersatz=("Altholz", 3))
    breit = (s - 2 * b) / 3
    for i in range(3):
        n.quader((s - 2 * b + 0.004, 0.018, breit - 0.006), m @ lage(0, 0.012, -(s - 2 * b) / 2 + breit * (i + 0.5)),
                 "brett" + tag, feld + "b%d" % i, maser="x", daten=daten + 11 + i, teilfeld=False,
                 verdeckt={"-y", "+x", "-x"}, ersatz=("Altholz", 2))


def legen_tafel(n, v, x, z, gier=0.0, neigung=-90.0, faellt=True):
    """Wand flach (oder schraeg) hinlegen: neigung = -90 liegt mit der Aussenseite oben."""
    BB.legen(n, v, x=x, z=z, gier=gier, nick=neigung, faellt=faellt, hoch=1.6)


def kistenstapel():
    n, _ = neu("kistenstapel")
    A, B, C = 0.70, 0.56, 0.46
    maler = {}
    for name, basis in (("a", 2.9), ("b", 3.6), ("c", 3.2)):
        maler["brett" + name] = P.holz(basis, brett=1.3, strich=0.9, achse="u", kante="v", fuge=1.5)
        maler["latte" + name] = P.holz(basis + 1.0, brett=0.6, strich=0.8, achse="u", kante="v", fuge=1.6,
                                       naegel=True)
    maler["marke"] = P.holz(2.9, brett=0.0, strich=0.9, achse="u", kante="v", marke=(0.20, 0.135))
    maler["seil"] = P.seil(0.4)

    # ---- Kiste 1 (gross, links): Rumpf steht noch, hinten und links hoch, vorn und rechts weggebrochen
    n.gruppe("crate_1", (-0.36, 0.0, 0.0))
    xa, h = -0.36, A / 2
    rahmen_unten(n, A, lage(xa, 0, 0), "a", "a", 10)
    wand = h - 0.028

    def reihe(hoehen, gier, feld, daten, seed, tag="bretta"):
        w = (A - 0.14) / len(hoehen)
        for i, hh in enumerate(hoehen):
            BB.brett(n, BB.enden(hh, w - 0.004, seed + i, 2, 0.0, 0.045), 0.02,
                     lage(xa, 0, 0, gier=gier) @ stehend(-(A - 0.14) / 2 + w * (i + 0.5), wand, hh), tag,
                     "%s%d" % (feld, i), daten + i, unten="%sr%d" % (feld, i))

    reihe([0.48, 0.42, 0.26], 180, "hi", 1, 200)                     # hinten
    reihe([0.34, 0.38, 0.17], 270, "li", 5, 210)                     # links
    reihe([0.13, 0.09, 0.11], 0, "vo", 9, 220)                       # vorn
    reihe([0.09, 0.11, 0.15], 90, "re", 13, 230)                     # rechts
    for k, (sx, sz, hh) in enumerate(((-1, -1, 0.58), (1, -1, 0.30), (-1, 1, 0.34), (1, 1, 0.14))):
        pfosten(n, xa + sx * (h - 0.035), sz * (h - 0.035), hh, 0.07, "lattea", "ap%d" % k, 17 + k, 240 + k, 0.045)
    riegel(n, xa, 0.30, -(h - 0.012), A - 0.14, 0, "lattea", "a_mitte", 22, hoch=0.06, dick=0.022)

    # ---- Kiste 2 (rechts): zerfallen, eine Ecke steht schief, die anderen Waende liegen
    n.gruppe("crate_2", (0.34, 0.0, 0.03))
    xb, hb = 0.34, B / 2
    rahmen_unten(n, B, lage(xb, 0, 0.03, gier=-7), "b", "b", 40)
    v = tafel(n, B, [0.44, 0.38, 0.24], "b", "bh", 41, 300, pfosten_h=(0.50, 0.30))       # Rueckwand, gekippt
    BB.bewegen(n, v, lage(xb, 0.015, -hb + 0.07, gier=-7) @ lage(nick=-13))
    BB.aufsetzen(n, v)
    v = tafel(n, B, [0.40, 0.42, 0.30], "b", "br", 51, 320, pfosten_h=(0.30, 0.0))        # rechte Wand, nach innen
    BB.bewegen(n, v, lage(xb + hb - 0.09, 0.02, 0.05, gier=88) @ lage(nick=-38))
    BB.aufsetzen(n, v)
    v = tafel(n, B, [0.40, 0.43, 0.34], "b", "bv", 61, 340, pfosten_h=(0.42, 0.0))        # Vorderwand liegt
    legen_tafel(n, v, xb - 0.04, 0.11, gier=-19)
    v = teil(n)                                                                                # Seil vom Deckel
    n.ring([(0.092, B - 0.019), (0.122, B + 0.022), (0.152, B - 0.019)], 8, lage(xb, 0, 0.03), "seil", "seil")
    BB.legen(n, v, x=0.45, z=0.19, roll=-6)
    v = teil(n)
    n.rohr([(0.44, B + 0.004, 0.08), (0.56, B + 0.006, 0.20), (0.585, B - 0.012, 0.32), (0.59, B - 0.17, 0.335)],
           0.016, 4, "seil", "seil2")
    BB.legen(n, v, x=0.33, z=0.30, roll=-78, gier=65)

    # ---- Kiste 3 (oben): heruntergefallen und geplatzt, zwei Waende als Keil in der Mitte, Deckel lehnt
    n.gruppe("crate_3", (-0.38, A, -0.03))
    v = tafel(n, C, [0.33, 0.37, 0.28], "c", "ch", 71, 400, pfosten_h=(0.36, 0.24))
    BB.bewegen(n, v, lage(-0.02, 0, -0.20, gier=28) @ lage(nick=-30))
    BB.aufsetzen(n, v)
    v = tafel(n, C, [0.40, 0.35, 0.37], "c", "cl", 81, 420, pfosten_h=(0.40, 0.0))
    legen_tafel(n, v, -0.30, 0.09, gier=33, neigung=-90)
    v = teil(n)                                                             # Brett mit Brandzeichen, lehnt vorn am Rumpf
    BB.brett(n, BB.enden(0.40, 0.27, 450, 5, 0.0, 0.07), 0.02, stehend(0.0, 0.0, 0.40), "marke", "marke", 0,
             unten="marke_r")
    BB.bewegen(n, v, lage(-0.47, 0, 0.345, gier=-6) @ lage(nick=-20))
    BB.aufsetzen(n, v)
    for k, (x, z, gier, lang) in enumerate(((0.08, 0.27, -52, 0.40), (0.52, -0.17, 79, 0.34), (-0.13, -0.02, 8, 0.44))):
        v = teil(n)
        BB.brett(n, BB.enden(lang, 0.085, 460 + k, 3, 0.05, 0.06), 0.022, lage(x, 1.0, z), "brettc", "lose%d" % k,
                 30 + k, links=True)
        BB.legen(n, v, gier=gier, roll=(0, 3, -9)[k])
    return n, maler


# ================================================================================================================= Tisch
def bock_teile(n, x, hoch_h, hoch_v, seite, seed):
    """Tischbock: Beine (hoch_h hinten, hoch_v vorn; 0.606 = ganz), Fuss, Querholz."""
    for sz, hh in ((-1, hoch_h), (1, hoch_v)):
        if hh >= 0.606:
            n.quader((0.085, 0.606, 0.085), lage(x, 0.367, sz * 0.262), "balken", "bein" + seite, maser="y",
                     daten=4 + sz, verdeckt={"+y", "-y"}, teilfeld=True)
        else:
            BB.brett(n, BB.enden(hh, 0.085, seed + sz, 3, 0.0, 0.08), 0.085,
                     lage(x, 0.064, 0) @ stehend(0.0, sz * 0.262, hh), "balken", "stumpf%s%d" % (seite, sz), 4 + sz,
                     seite=("Altholz", 4), unten="stumpfr%s%d" % (seite, sz))
    n.quader((0.11, 0.07, 0.74), lage(x, 0.035, 0), "balken", "fuss" + seite, maser="z", daten=8, verdeckt={"-y"})
    n.quader((0.05, 0.084, 0.46), lage(x, 0.24, 0), "balken", "quer" + seite, maser="z", daten=9,
             verdeckt={"+z", "-z"})


def tisch():
    n, maler = neu("tisch")
    maler["stumpf"] = P.holz(2.9, brett=0.8, strich=0.9, kante="v", fuge=1.0)
    top = 0.779

    n.gruppe("frame")
    bock_teile(n, -0.55, 0.43, 0.27, "l", 500)                              # linker Bock: abgeknickt, steht noch
    v = teil(n)                                                             # sein Kopfholz liegt schief darauf
    n.quader((0.09, 0.07, 0.70), lage(-0.55, 0.7, 0), "balken", "kopfl", maser="z", daten=3)
    BB.legen(n, v, x=-0.55, z=0.0, nick=17, hoch=0.425, faellt=False)
    v = teil(n)                                                             # rechter Bock: umgestuerzt
    n.quader((0.09, 0.07, 0.70), lage(0.55, 0.7, 0), "balken", "kopfr", maser="z", daten=3)
    bock_teile(n, 0.55, 0.606, 0.606, "r", 510)
    BB.legen(n, v, x=0.33, z=-0.015, roll=93, gier=-4)
    v = teil(n)                                                             # Steg, einseitig herausgerissen
    n.quader((1.05, 0.07, 0.044), lage(0, 0.24, 0), "balken", "steg", daten=11)
    BB.legen(n, v, x=-0.02, z=-0.355, gier=1)
    v = teil(n)
    n.quader((0.026, 0.13, 0.026), lage(0.618, 0.245, 0), "keil", "keil", maser="y", teilfeld=False, daten=2)
    BB.legen(n, v, x=-0.40, z=0.30, roll=90, gier=33)

    n.gruppe("top", (0, 0.75, 0))
    bruch_x = (-0.02, 0.14, 0.05, 0.22)
    z_reihe = (-0.2925, -0.0975, 0.0975, 0.2925)
    stuetze = lambda z: 0.458 - (z + 0.262) * math.tan(math.radians(17))     # Oberkante des schiefen Kopfholzes
    for i, z in enumerate(z_reihe):                                         # linke Haelften: V zum Boden hin
        L = bruch_x[i] + 0.75
        xf = (-0.01, 0.09, -0.03, 0.10)[i]
        winkel = math.degrees(math.atan2(max(stuetze(z), 0.12), xf + 0.55))
        cw = math.cos(math.radians(winkel))
        L = min(L, (xf + 0.745) / cw)
        v = teil(n)
        sp = BB.enden(L, 0.19, 520 + i, 4, 0.09, 0.0)
        BB.brett(n, sp, 0.048, lage(0.375 - 0.75, 0.756, z), "platte", "platte_l%d" % i, i, links=True, rechts=False)
        c = BB.mitte(n, v)
        ziel = Matrix.Translation((xf, 0.03, z)) @ lage(gier=180) @ lage(roll=winkel) @ Matrix.Translation((L / 2, 0, 0))
        BB.bewegen(n, v, ziel @ Matrix.Translation(-c))
        BB.aufsetzen(n, v)
    for i, z in enumerate(z_reihe):                                         # rechte Haelften: am Boden
        L = 0.75 - bruch_x[i]
        v = teil(n)
        BB.brett(n, BB.enden(L, 0.19, 540 + i, 4, 0.09, 0.0), 0.048, lage(bruch_x[i] + L / 2, 0.756, z), "platte",
                 "platte_r%d" % i, i + 4, links=True, rechts=False)
        x, zz, gier, roll = ((0.33, -0.29, 2, 0), (0.40, -0.092, -2, 3), (0.34, 0.10, 1, -5), (0.42, 0.29, -3, 0))[i]
        BB.legen(n, v, x=x, z=zz, gier=gier, roll=roll, hoch=1.0)

    # ---- Kram: am vorderen Ende auf die Truemmer und den Boden gefallen
    n.gruppe("clutter", (0.4, 0.78, 0.0))
    krug_ringe = [(top, 0.058), (top + 0.065, 0.088), (top + 0.135, 0.076), (top + 0.19, 0.036)]
    v = teil(n)                                                             # Krug: Unterteil und zwei Scherben
    winkel = [-90 + 45 * j for j in range(8)]
    a, i, uv = BB.mantel(lambda y: P.r_bei(krug_ringe, y), winkel, top + 0.004,
                         jitter(71, [top + 0.095] * 8, 0.035), 0.012, (0.0, 0.5, 1.0), None, 0.088)
    a = [[p + Vector((0.50, 0, -0.17)) for p in s] for s in a]
    i = [[p + Vector((0.50, 0, -0.17)) for p in s] for s in i]
    BB.schale(n, a, i, "krug", "krug", "krug_i", flach("Ton", 5), uv, rundum=True)
    n.scheibe(0.056, top, top + 0.012, 8, lage(0.50, 0, -0.17), "krug", "krug_b", start=-90, unten=("Ton", 1),
              rand=("Ton", 1))
    BB.legen(n, v, x=0.57, z=0.27, gier=20)
    for k, (g0, x, z, nick, gier) in enumerate(((0, 0.40, 0.31, -84, 40), (140, 0.66, 0.12, 80, -60))):
        v = teil(n)
        wk = [g0 + 40 * j for j in range(4)]
        a, i, uv = BB.mantel(lambda y: P.r_bei(krug_ringe, y), wk, jitter(80 + k, [top + 0.07] * 4, 0.025),
                             jitter(90 + k, [top + 0.17] * 4, 0.02), 0.012, (0.0, 0.5, 1.0), None, 0.088)
        BB.schale(n, a, i, "krug", "scherbe%d" % k, "scherbe%di" % k, flach("Ton", 5), uv)
        BB.legen(n, v, x=x, z=z, nick=nick, gier=gier)
    v = teil(n)                                                             # Schale, umgekippt
    n.drehkoerper([(0.0, top), (0.05, top), (0.098, top + 0.058), (0.083, top + 0.062), (0.052, top + 0.022),
                   (0.0, top + 0.018)], 8, lage(), "schale", "schale", start=-90, r_ref=0.098)
    BB.legen(n, v, x=0.19, z=0.29, roll=118, gier=25)
    v = teil(n)                                                             # Teller, Kerze, Rolle, Buch, Messer
    n.scheibe(0.075, top, top + 0.014, 8, lage(0.60, 0, 0.19), "teller", "teller", unten=("Rusteisen", 1),
              rand=("Rusteisen", 3))
    BB.legen(n, v, x=0.04, z=0.29, roll=4)
    v = teil(n)
    n.drehkoerper([(0.0, top + 0.01), (0.03, top + 0.012), (0.022, top + 0.028), (0.021, top + 0.095),
                   (0.013, top + 0.103), (0.0, top + 0.098)], 6, lage(), "wachs", "kerze", r_ref=0.024)
    n.rohr([(0.0, top + 0.096, 0.0), (0.003, top + 0.122, 0.0)], 0.005, 3, "docht", "docht")
    BB.legen(n, v, x=0.50, z=0.11, roll=90, gier=-35)
    v = teil(n)
    n.quader((0.165, 0.016, 0.235), lage(0, top + 0.008, 0), "einband", "einband")
    n.quader((0.15, 0.02, 0.21), lage(0.004, top + 0.026, 0), "seite", "seitel", maser="x", verdeckt={"-y"},
             ersatz=("Wachsleinen", 3))
    BB.legen(n, v, x=-0.17, z=0.24, gier=38, roll=-8)
    v = teil(n)
    n.rohr([(-0.11, top, 0), (0.11, top, 0)], 0.025, 6, "rolle", "rolle")
    n.rohr([(-0.012, top, 0), (0.012, top, 0)], 0.029, 6, "band", "band")
    BB.legen(n, v, x=0.27, z=0.14, gier=64)
    v = teil(n)
    messer = lage(-0.07, top + 0.012, -0.09)
    n.prisma([(0.0, -0.022), (0.125, -0.022), (0.19, 0.0), (0.125, 0.016), (0.0, 0.016)], 0.012,
             messer @ lage(nick=-90), "klinge", "klinge", seiten=("Rusteisen", 3), rueck=("Rusteisen", 2))
    n.quader((0.1, 0.028, 0.038), messer @ lage(-0.049, 0.002, 0.002), "keil", "heft", verdeckt={"-y"})
    BB.legen(n, v, x=-0.02, z=0.33, gier=-14)
    return n, maler


# ================================================================================================================= Stuhl
def stuhl():
    n, maler = neu("stuhl")
    maler["rahmen"] = P.holz(3.3, brett=0.8, strich=0.9, kante="v", fuge=0.8)
    maler["pfosten"] = maler["rahmen"]
    rueck = lage(0, 0.45, -0.18, nick=-7)                                   # Lage der heilen Lehne

    def holm(sx, unten, oben, feld, daten, seed, oben_bruch=False):
        lang = oben - unten
        BB.brett(n, BB.enden(lang, 0.055, seed, 2, 0.06, 0.06 if oben_bruch else 0.0), 0.054,
                 rueck @ Matrix(((0, 1, 0, sx * 0.2), (1, 0, 0, unten + lang / 2), (0, 0, -1, 0), (0, 0, 0, 1))),
                 "pfosten", feld, daten, links=True, rechts=oben_bruch, unten=feld + "_r")

    n.gruppe("legs")                                                        # nur noch Stuempfe, hinten hoeher
    pfosten(n, -0.195, -0.18, 0.21, 0.056, "rahmen", "bh", 5, 600, 0.06)
    pfosten(n, -0.195, 0.17, 0.05, 0.056, "rahmen", "bv", 3, 605, 0.035)
    pfosten(n, 0.195, -0.19, 0.10, 0.056, "rahmen", "bh2", 8, 610, 0.045)
    pfosten(n, 0.195, 0.18, 0.04, 0.056, "rahmen", "bv3", 9, 615, 0.03)

    n.gruppe("legs")
    v = teil(n)                                                             # Zargen und abgerissenes Bein hinten
    n.quader((0.03, 0.032, 0.296), lage(-0.195, 0.11, -0.005), "rahmen", "ss", maser="z", daten=7, teilfeld=False)
    BB.legen(n, v, x=-0.17, z=-0.08, gier=14)
    v = teil(n)
    n.quader((0.33, 0.03, 0.03), lage(0, 0.136, 0.0), "rahmen", "sm", daten=10)
    BB.legen(n, v, x=0.05, z=-0.17, gier=-40)
    v = teil(n)
    n.quader((0.056, 0.34, 0.056), lage(0.2, 0.2, 0.19), "rahmen", "bv2", maser="y", daten=4, teilfeld=False)
    BB.legen(n, v, x=0.04, z=-0.23, roll=90, gier=9)

    n.gruppe("back", (0, 0.45, -0.18))                                      # untere Holmstuecke: flach an den Seiten
    for sx, x, z, gier in ((-1, -0.215, -0.02, -3), (1, 0.215, -0.02, 5)):
        v = teil(n)
        holm(sx, 0.22 if sx < 0 else 0.24, 0.42, "ru%d" % sx, 14 + sx, 632 + sx, True)
        BB.legen(n, v, x=x, z=z, nick=-90, gier=gier)

    n.gruppe("seat", (0, 0.45, 0))                                          # ein Brett am Boden, zwei noch verbunden, schief
    v = teil(n)                                                             # zuerst: liegt flach vorn
    sp = BB.enden(0.30, 0.140, 622, 2, 0.0, 0.09)
    BB.brett(n, sp, 0.04, lage(0, 0.4475, 0.152), "sitz", "sitz2", 2, rechts=True)
    BB.legen(n, v, x=-0.02, z=0.14, gier=-12)
    v = teil(n)
    n.quader((0.44, 0.04, 0.140), lage(0, 0.4475, -0.0695), "sitz", "sitz0", daten=0)
    sp = BB.enden(0.40, 0.140, 621, 2, 0.0, 0.09)
    BB.brett(n, sp, 0.04, lage(0, 0.4475, 0.0695), "sitz", "sitz1", 1, rechts=True)
    BB.legen(n, v, x=-0.01, z=-0.08, nick=24, gier=-6, kippen=12)

    n.gruppe("back", (0, 0.45, -0.18))           # Drehpunkt wiederholen: gruppe() setzt ihn sonst zurueck
    # Lehne oben mit Kreuz: lehnt vorn am Sitz
    v = teil(n)
    for sx in (-1, 1):
        holm(sx, 0.34 if sx < 0 else 0.42, 0.645, "rp%d" % sx, 12 + sx, 630 + sx, False)
        n.drehkoerper([(0.0, 0.64), (0.02, 0.645), (0.038, 0.675), (0.0, 0.735)], 4, rueck @ lage(sx * 0.2, 0, 0),
                      "knauf", "knauf", start=45.0, r_ref=0.04)
    n.prisma([(-0.175, 0.505), (0.175, 0.505), (0.175, 0.575), (0.0, 0.675), (-0.175, 0.575)], 0.036, rueck,
             "giebel", "giebel", seiten=("Altholz", 5), rueck=None)
    BB.legen(n, v, x=0.0, z=0.088, nick=-40, gier=-4, ruhen=False)

    return n, maler


# ================================================================================================================= Eimer
def eimer():
    n, maler = neu("eimer")
    seg, start, rref = 10, -18.0, 0.18
    ringe = [(0.0, 0.150), (0.36, 0.180)]
    n.gruppe("hoops")                                                       # oberer Reif faellt vor allem anderen: flach
    v = teil(n)                                                             # gesprungen, liegt um den Fuss
    bogen(n, 0.18, 0.0, -38.0, 214.0, 0.03, 0.01, "reif_o", daten=1, teile=8)
    BB.legen(n, v, x=0.0, z=0.03, gier=12)
    n.gruppe("staves")
    aussen = maler["daube"]
    # Rueckwand (Grad 180..360) steht als Schale, ein Ohrstab ragt mit dem Seil; vorn nur zwei Zaehne
    hoehen = {0: 0.09, 3: 0.04, 5: 0.27, 6: 0.22, 7: 0.15, 8: 0.20, 9: 0.12}
    for i, h in hoehen.items():
        a0 = start + i * 36
        stab(n, [a0, a0 + 12, a0 + 24, a0 + 36], 0.0, jitter(700 + i, [h] * 4, 0.035 if h > 0.12 else 0.016),
             ringe, 0.026, "aussen", daten=i, innen=flach("Altholz", 4), r_ref=rref, start=start)
    n.scheibe(0.145, 0.035, 0.055, seg, lage(), "boden", "boden", start=start, unten=("Altholz", 1),
              rand=("Altholz", 1))
    maler["daube"] = aussen

    n.gruppe("hoops")
    bogen(n, P.r_bei(ringe, 0.055) + 0.008, 0.055, 150.0, 385.0, 0.03, 0.01, "reif_u", teile=8)

    n.gruppe("staves")                                                      # vordere Dauben flach nach vorn aufgeklappt
    for k, (mitte, y0, x, z, gier) in enumerate(((72, 0.20, 0.105, 0.085, 46), (108, 0.17, -0.055, 0.10, -20),
                                                 (90, 0.21, 0.035, 0.12, 6))):
        v = teil(n)
        stab(n, [mitte - 18, mitte - 6, mitte + 6, mitte + 18], jitter(720 + k, [y0] * 4, 0.025), 0.36, ringe, 0.026,
             "los%d" % k, daten=2 + k, innen=flach("Altholz", 3), r_ref=rref, start=start)
        BB.legen(n, v, x=x, z=z, nick=-90, gier=gier, hoch=1.0)             # Aussenseite mit Maserung oben

    n.gruppe("handle", (0, 0.41, 0))                                        # Seil haengt noch am Ohrstab, Rest am Boden
    strang = [(-0.183, 0.215, 0.0), (-0.200, 0.15, 0.035), (-0.195, 0.06, 0.09), (-0.150, 0.015, 0.145),
              (-0.05, 0.014, 0.175), (0.05, 0.075, 0.170), (0.150, 0.014, 0.172)]
    n.rohr(strang, 0.012, 5, "seil", "seil")
    n.drehkoerper([(0.0, -0.022), (0.022, 0.0), (0.0, 0.022)], 5, lage(-0.183, 0.222, 0.0), "seil", "knoten")
    n.drehkoerper([(0.0, 0.0), (0.022, 0.022), (0.0, 0.044)], 5, lage(0.165, 0, 0.172), "seil", "knoten2")
    return n, maler


# ================================================================================================================== Urne
U_RINGE = [(0.062, 0.072), (0.14, 0.142), (0.29, 0.19), (0.39, 0.178), (0.462, 0.126), (0.497, 0.085),
           (0.535, 0.082), (0.556, 0.11)]


def scherbe_u(n, winkel, unten, oben, feld, tag="bauch", rundum=False, reihen=(0.0, 0.5, 1.0), kante=None):
    halb = math.radians(18)
    facette = lambda g: math.cos(halb) / math.cos(math.radians((g + 108.0) % 36.0) - halb)
    a, i, uv = BB.mantel(lambda y: P.r_bei(U_RINGE, y), winkel, unten, oben, 0.018, reihen, facette, 0.19, -108.0)
    BB.schale(n, a, i, tag, feld, feld + "i", kante or flach("Ton", 5), uv, rundum=rundum, tag_i="innen")


def urne():
    n, maler = neu("urne")

    def innen(t):
        s = np.full(t.n, 1.6)
        n = t.rauschen(19.0, 25)
        s += 0.9 * (n > 0.3) - 0.9 * (n < -0.3)
        t.setzen(None, "Ton", s)

    maler["innen"] = innen
    maler["oben"] = maler["bauch"]
    n.gruppe("body")                                                        # Fuss mit halbem Kelch: hinten steht er
    n.drehkoerper([(0.0, 0.0), (0.108, 0.0), (0.10, 0.035), (0.072, 0.064), (0.0, 0.068)], 10, lage(), "bauch", "fuss",
                  start=-108.0, r_ref=0.19)
    winkel = [162 + 18 * j for j in range(13)]
    basis = [0.10, 0.12, 0.15, 0.21, 0.19, 0.27, 0.23, 0.25, 0.17, 0.20, 0.13, 0.11, 0.09]
    scherbe_u(n, winkel, 0.062, jitter(31, basis, 0.024), "bauch", reihen=(0.0, 0.3, 0.62, 1.0))

    def scherbe(winkel, unten, oben, feld, seed, spitz=0.05, **lege):
        v = teil(n)
        u = jitter(seed, [unten] * len(winkel), 0.022)
        o = jitter(seed + 1, [oben] * len(winkel), 0.022)
        o[0] -= spitz
        o[-1] -= spitz * 0.6
        scherbe_u(n, winkel, u, o, feld, "oben")
        BB.legen(n, v, **lege)

    n.gruppe("lid", (0, 0.555, 0))                                          # Deckel: vorn auf den Fuss gerutscht
    v = teil(n)
    deckel = [(0.0, 0.552), (0.102, 0.553), (0.092, 0.575), (0.035, 0.602), (0.02, 0.612), (0.034, 0.632),
              (0.0, 0.652)]
    n.drehkoerper(deckel, 10, lage(), "deckel", "deckel", start=-108.0, r_ref=0.10)
    BB.legen(n, v, x=0.055, z=0.07, roll=-24, nick=16)

    n.gruppe("body")
    scherbe([36, 54, 72], 0.23, 0.40, "gross", 41, x=-0.10, z=0.11, nick=86, gier=-38)      # Scherben mit Fries
    scherbe([108, 126, 144], 0.24, 0.39, "links", 43, x=0.11, z=-0.02, nick=-86, gier=104)
    scherbe([-72, -54], 0.22, 0.37, "klein", 45, x=0.14, z=0.13, nick=-88, gier=40)
    scherbe([198, 216], 0.14, 0.27, "bauchig", 47, x=-0.15, z=-0.01, nick=84, gier=-96)

    v = teil(n)                                                             # Hals mit Henkel, vorn am Boden
    scherbe_u(n, [144, 162, 180, 198, 216], jitter(49, [0.45] * 5, 0.018), 0.556, "hals",
              reihen=(0.0, 0.5, 1.0))
    n.rohr([(-0.11, 0.455, 0), (-0.185, 0.468, 0), (-0.187, 0.525, 0), (-0.068, 0.54, 0)], 0.017, 5, "henkel",
           "henkel")
    BB.legen(n, v, x=-0.02, z=0.15, roll=78, gier=-55)
    return n, maler


# =============================================================================================================== Runde 2
# Auftrag der Leitung: weniger und groessere Teile, Stuhl und Urne muessen aus 2 m als solche zu erkennen sein.
# Fass, Eimer und Tisch bleiben wie in Runde 1; vom Kuerbis aendert sich nur die Farbe der Bruchkante.
K_SCHNITT_2 = flach("Kuerbis", 5)
K_KERN_2 = 1.0


def kuerbis_2():
    """Wie Runde 1, aber ohne weissen Saum: Bruchkante in Fruchtfleisch, die Kerne eine Stufe Leinen statt Weiss."""
    netz, maler = kuerbis(K_SCHNITT_2)
    maler["fleisch"] = lambda t: fleisch(t, K_KERN_2)
    maler["mus"] = lambda t: mus(t, K_KERN_2)
    return netz, maler


def stuhl_2(schlank=False):
    """Vorn eingesackt: Hinterbeine und linkes Vorderbein kurz abgebrochen, rechtes Vorderbein mit halbem Brett weg.
    Lehne und Sitz bleiben ganz zusammen und kippen als ein Stueck nach vorn."""
    n, maler = neu("stuhl")
    maler["rahmen"] = P.holz(3.3, brett=0.8, strich=0.9, kante="v", fuge=0.8)
    maler["pfosten"] = maler["rahmen"]
    rueck = lage(0, 0.45, -0.18, nick=-7)
    y_h, y_fl = 0.14, 0.30                                                  # Bruchhoehe hinten und vorn links

    def stumpf(x, z, unten, breit, feld, daten, seed, zacke=0.05):
        """Beinrest unter dem Sitz: oben glatt, unten gesplittert."""
        lang = 0.43 - unten
        m = Matrix(((0, 1, 0, x), (1, 0, 0, unten + lang / 2), (0, 0, -1, z), (0, 0, 0, 1)))
        if schlank:
            BB.brett_schlank(n, BB.enden(lang, breit, seed, 2, zacke, 0.0), breit, m, "pfosten", feld, daten, links=True,
                             unten=feld + "_r")
        else:
            BB.brett(n, BB.enden(lang, breit, seed, 2, zacke, 0.0), breit, m, "pfosten", feld, daten, links=True,
                     rechts=False, unten=feld + "_r")

    v0 = teil(n)
    n.gruppe("legs")
    for sx in (-1, 1):
        stumpf(sx * 0.2, -0.18, y_h, 0.056, "bh%d" % sx, 5 + sx, 700 + sx)
        n.quader((0.026, 0.06, 0.318), lage(sx * 0.2, 0.397, 0.005), "rahmen", "zs", maser="z", daten=6,
                 teilfeld=False)
    stumpf(-0.2, 0.19, y_fl, 0.056, "bv", 3, 710)
    n.quader((0.348, 0.058, 0.025), lage(0, 0.396, 0.19), "rahmen", "zv", daten=8)
    n.quader((0.348, 0.058, 0.025), lage(0, 0.396, -0.18), "rahmen", "zh", daten=9)

    n.gruppe("seat", (0, 0.45, 0))
    for i, (z, ab, roll) in enumerate(((-0.152, 0.0, 0), (0.0, 0.017, -5))):      # das zweite Brett ist abgesackt
        n.quader((0.462, 0.045, 0.149), lage(0, 0.4475 - ab, z + 0.012, roll=roll), "sitz", "sitz%d" % i, daten=i,
                 ersatz=("Altholz", 1))

    n.gruppe("back", (0, 0.45, -0.18))
    knauf = [(0.0, 0.64), (0.02, 0.645), (0.038, 0.675), (0.0, 0.735)]
    for sx in (-1, 1):
        if schlank and sx > 0:                                              # rechter Holm: auf halber Hoehe abgebrochen
            BB.brett_schlank(n, BB.enden(0.31, 0.054, 741, 3, 0.0, 0.10), 0.055,
                             rueck @ Matrix(((0, 1, 0, 0.2), (1, 0, 0, 0.155), (0, 0, -1, 0), (0, 0, 0, 1))), "pfosten",
                             "rpb", 12, unten="rpb_r")
            continue
        n.quader((0.055, 0.645, 0.054), rueck @ lage(sx * 0.2, 0.3225, 0), "rahmen", "rp", maser="y", daten=12,
                 teilfeld=False)
    n.drehkoerper(knauf, 4, rueck @ lage(-0.2, 0, 0), "knauf", "knauf", start=45.0, r_ref=0.04)
    ecke = lage(-0.175, 0.54, 0) @ lage(roll=-48 if schlank else -13) @ lage(0.175, -0.54, 0)     # Giebel: rechts aus dem Holm gesprungen
    n.prisma([(-0.175, 0.505), (0.175, 0.505), (0.175, 0.575), (0.0, 0.675), (-0.175, 0.575)], 0.036, rueck @ ecke,
             "giebel", "giebel", seiten=("Altholz", 5), rueck=None)
    n.quader((0.346, 0.055, 0.03), rueck @ lage(0, 0.17, 0), "rahmen", "rr", daten=13)
    (BB.brett_schlank if schlank else BB.brett)(
        n, BB.enden(0.17, 0.096, 735, 3, 0.0, 0.09), 0.022,               # Latz: nur der Fuss steht noch
             rueck @ Matrix(((0, 1, 0, 0), (1, 0, 0, 0.275), (0, 0, -1, 0), (0, 0, 0, 1))), "brettv", "latz", 14,
             unten="latz_r")

    # Ganzes Oberteil kippt um die Bruchstelle der Hinterbeine nach vorn, bis der linke Vorderstumpf aufsetzt
    winkel = math.degrees(math.atan2(y_fl - y_h, 0.37))
    dreh = lage(0, y_h, -0.18) @ lage(nick=winkel) @ lage(0, -y_h, 0.18)
    BB.bewegen(n, v0, lage(gier=-1) @ dreh)
    BB.aufsetzen(n, v0)

    n.gruppe("legs")                                                        # die abgebrochenen Teile, unter der
    v = teil(n)                                                             # gekippten Lehne hindurch gelegt (hoch)
    BB.brett(n, BB.enden(0.34, 0.056, 720, 2, 0.0, 0.06), 0.056, lage(0, 0.4, 0), "rahmen", "bv2", 4)
    BB.legen(n, v, x=0.19, z=0.03, gier=82, hoch=0.1)
    v = teil(n)
    BB.brett(n, BB.enden(0.17, 0.056, 725, 2, 0.0, 0.05), 0.056, lage(0, 0.4, 0), "rahmen", "bh2", 7)
    BB.legen(n, v, x=-0.12, z=0.22, gier=14, hoch=0.1)

    n.gruppe("seat", (0, 0.45, 0))
    v = teil(n)                                                             # das abgebrochene vordere Sitzbrett
    BB.brett(n, BB.enden(0.40, 0.140, 730, 4, 0.08, 0.0), 0.045, lage(0, 0.4475, 0), "sitz", "sitz2", 2,
             links=True, rechts=False)
    BB.legen(n, v, x=0.03, z=0.17, gier=-9, hoch=0.1)
    n.gruppe("back", (0, 0.45, -0.18))
    v = teil(n)                                                             # der rechte Knauf
    n.drehkoerper(knauf, 4, lage(), "knauf", "knauf", start=45.0, r_ref=0.04)
    BB.legen(n, v, x=0.13, z=-0.21, nick=80, gier=30, hoch=0.1)
    return n, maler


U2_WINKEL = [-108.0 + 18.0 * j for j in range(20)]                          # ganzer Ring, Spalte 11 = vorn
U2_OBEN = [0.37, 0.39, 0.35, 0.38, 0.34, 0.31,            # -108..-18: hinten
           0.26, 0.20, 0.17, 0.22, 0.36, 0.40,            # 0..90: vorn rechts die Bresche
           0.385, 0.40, 0.42, 0.50, 0.555, 0.55,          # 108..198: links hoch, traegt den Henkel
           0.46, 0.39]


def urne_2():
    """Fuss mit grossem Bauchstueck steht: Fries ringsum, offen, links ragt der Halsrest mit Henkel auf. Drei
    gewoelbte Scherben und der Deckel liegen unter dem Bauch."""
    n, maler = neu("urne")

    def innen(t):
        s = np.full(t.n, 1.6)
        r = t.rauschen(19.0, 25)
        s += 0.9 * (r > 0.3) - 0.9 * (r < -0.3)
        t.setzen(None, "Ton", s)

    maler["innen"] = innen
    n.gruppe("body")
    n.drehkoerper([(0.0, 0.0), (0.108, 0.0), (0.10, 0.035), (0.072, 0.064), (0.0, 0.068)], 10, lage(), "bauch", "fuss",
                  start=-108.0, r_ref=0.19)
    scherbe_u(n, U2_WINKEL, 0.062, U2_OBEN, "bauch", rundum=True, reihen=(0.0, 0.3, 0.6, 0.82, 1.0),
              kante=flach("Ton", 4))
    n.rohr([(-0.11, 0.445, 0), (-0.188, 0.462, 0), (-0.19, 0.522, 0), (-0.068, 0.54, 0)], 0.017, 5, "henkel",
           "henkel")

    def scherbe(winkel, unten, oben, feld, **lege):
        v = teil(n)
        scherbe_u(n, winkel, unten, oben, feld, kante=flach("Ton", 4))
        BB.legen(n, v, hoch=0.05, **lege)

    scherbe([54, 72, 90, 108], [0.22, 0.19, 0.18, 0.23], [0.39, 0.43, 0.41, 0.37], "gross",     # Woelbung oben
            x=0.10, z=0.11, nick=-90, gier=34)
    scherbe([-54, -36, -18], [0.16, 0.13, 0.19], [0.36, 0.40, 0.33], "klein", x=0.13, z=-0.09, nick=90, gier=-50)
    scherbe([180, 198, 216], [0.17, 0.14, 0.18], [0.34, 0.37, 0.31], "links", x=-0.13, z=0.11, nick=90, gier=40)

    n.gruppe("lid", (0, 0.555, 0))                                          # Deckel: vorn auf der Kante
    v = teil(n)
    deckel = [(0.0, 0.552), (0.102, 0.553), (0.092, 0.575), (0.035, 0.602), (0.02, 0.612), (0.034, 0.632),
              (0.0, 0.652)]
    n.drehkoerper(deckel, 10, lage(), "deckel", "deckel", start=-108.0, r_ref=0.10)
    BB.legen(n, v, x=-0.02, z=0.13, roll=18, nick=62, hoch=0.09)
    return n, maler


def kistenstapel_2(schlank=False):
    """Die grosse Kiste steht eingedrueckt, mit Loch in der Vorderwand; von den beiden anderen liegen wenige grosse
    Bretter, zwei Eckleisten und das Seil."""
    n, maler = neu("kistenstapel")
    for name, basis in (("b", 3.6), ("c", 3.2)):
        maler["brett" + name] = P.holz(basis, brett=1.3, strich=0.9, achse="u", kante="v", fuge=1.5)
        maler["latte" + name] = P.holz(basis + 1.0, brett=0.6, strich=0.8, achse="u", kante="v", fuge=1.6,
                                       naegel=True)
    A, B, C = 0.70, 0.56, 0.46
    xa, h = -0.36, A / 2

    n.gruppe("crate_1", (-0.36, 0.0, 0.0))
    v = teil(n)
    P.kiste(n, A, lage(xa, 0, 0), "a", "A", 10)
    weg = []
    for f in n.flaechen[v:]:
        m = sum(f["pts"], Vector()) / len(f["pts"])
        vorderwand = f["tag"] == "wandA" and min(p.z for p in f["pts"]) > h - 0.04       # nicht die Seitenenden
        deckel = f["tag"] == "wandAd"
        strebe = f["feld"][1].startswith("latteAs") and m.z > h - 0.05
        if vorderwand or deckel or strebe:
            weg.append(f)
    if schlank:
        for k in sorted({f["k"] for f in n.flaechen[v:]}):
            latte = [f for f in n.flaechen[v:] if f["k"] == k]
            if vorn_rechts_oben([p for f in latte for p in f["pts"]], xa, h, A):
                weg.extend(latte)
    n.flaechen[v:] = [f for f in n.flaechen[v:] if f not in weg]
    brett = BB.brett_schlank if schlank else BB.brett                               # gleiche Form, weniger Dreiecke
    vorn = ((0.43, -0.195), (0.20, 0.0), (0.33 if not schlank else 0.15, 0.195))
    for i, (hh, x) in enumerate(vorn):                                              # Vorderwand: aufgebrochen
        brett(n, BB.enden(hh, 0.19, 800 + i, 3, 0.0, 0.10), 0.02, stehend(xa + x, h - 0.028, hh), "wandA",
                 "vor%d" % i, 20 + i)
    for i, (lang, z, roll) in enumerate(((0.44, -0.20, -8), (0.33, -0.02, -27))):   # Deckel: eingebrochen
        brett(n, BB.enden(lang, 0.17, 810 + i, 3, 0.0, 0.09), 0.02,
                 lage(xa - h + lang / 2 + 0.04, A - 0.06 - 0.09 * i, z, roll=roll), "wandAd", "dk%d" % i, 30 + i)
    maler["vor"] = maler["wandA"]

    def eindruecken(p):
        u, w, t = (p.x - xa) / h, p.z / h, min(1.0, max(0.0, p.y / A))
        hoch = 0.80 - 0.13 * u - 0.11 * w                                    # vorn rechts am tiefsten
        return Vector((p.x + 0.075 * t * t * max(0.0, 1 - w * 0.3), p.y * hoch, p.z))

    BB.verformen(n, v, eindruecken)
    BB.einpassen(n, v)

    n.gruppe("crate_2", (0.34, 0.0, 0.03))
    xb = 0.34

    def brett_lose(lang, breit, feld, tag, daten, seed, links=0.0, dicke=0.022, spalten=5, **lege):
        v = teil(n)
        if schlank:                                                         # 28 Dreiecke: das Spiel sucht sie danach
            BB.brett_schlank(n, BB.enden(lang, breit, seed, spalten, 0.0, 0.09), dicke, lage(0, 1.0, 0), tag, feld, daten)
        else:
            BB.brett(n, BB.enden(lang, breit, seed, 3, links, 0.09), dicke, lage(0, 1.0, 0), tag, feld, daten,
                     links=links > 0)
        BB.legen(n, v, **lege)

    def leiste(lang, feld, tag, daten, seed, **lege):
        v = teil(n)
        brett(n, BB.enden(lang, 0.07, seed, 3 if schlank else 2, 0.0, 0.06), 0.07, lage(0, 1.0, 0), tag, feld, daten)
        BB.legen(n, v, **lege)

    v = tafel(n, B, [0.42, 0.33, 0.24], "b", "bh", 41, 300, pfosten_h=(0.48, 0.0), strebe=False,
              schlank=schlank)                                              # eine Wand
    BB.bewegen(n, v, lage(0.29, 0.02, -0.13, gier=30) @ lage(nick=-9))                                 # steht schief
    BB.aufsetzen(n, v)
    brett_lose(0.50, 0.17, "b2", "brettb", 42, 822, x=0.36, z=-0.04, gier=-16)
    brett_lose(0.46, 0.16, "b3", "brettb", 44, 824, x=0.34, z=0.14, gier=4, roll=14)
    leiste(0.50, "lb1", "latteb", 46, 826, x=0.27, z=0.05, gier=62)
    v = teil(n)                                                             # Seilbund
    n.ring([(0.092, -0.009), (0.122, 0.032), (0.152, -0.009)], 8, lage(), "seil", "seil")
    BB.legen(n, v, x=0.42, z=0.19, roll=-6)

    n.gruppe("crate_3", (-0.38, A, -0.03))
    brett_lose(0.45, 0.19, "c1", "brettc", 30, 830, spalten=3, x=0.07, z=0.20, gier=-58)
    leiste(0.44, "lc1", "lattec", 34, 832, x=-0.40, z=0.04, gier=24, hoch=1.5)
    return n, maler


# =============================================================================================================== Runde 3
# Issue #1443: zerbrochen hoechstens 600 Dreiecke. Gekuerzt wird innen und an glatten Enden, nicht am Umriss; alle
# Koerper bleiben geschlossen (Art Bible, Regel 21). Die Bruchbewegung im Spiel (Rendering/Breaking/PropBreak.*.cs) sucht
# manche Teile nach ihrer Dreieckszahl; diese Zahlen bleiben: lose Dauben 76, Boeden 36, Spund 20, Seil 66, Knoten 10,
# Urnenfuss 60, Henkel 36, Scherben 44/32, Kuerbis 120/44/40/32, Krugscherben 44, Kistenbretter 28 und 20, Seilbund 48.
# Der stehende Rest ist jeweils das groesste Teil seines Knotens.
def reste(ringe, start, hoehen, teile, hub, seed, dicke, unten=0.0, knick=None):
    """Stehender Daubenrest als eine durchgehende Schale. hoehen [(Daube, Hoehe)] nebeneinander, teile Felder je Daube.
    Liefert (aussen, uv, daten je Feld, Fassung) mit fassung(j, y, dicke) fuer Innenpunkte."""
    r = random.Random(seed)
    n = len(hoehen) * teile
    i0 = hoehen[0][0]
    winkel = [start + 36.0 * i0 + 36.0 / teile * j for j in range(n + 1)]
    oben = []
    for j in range(n + 1):
        i = min(j // teile, len(hoehen) - 1)
        h = hoehen[i][1] if j % teile or j in (0, n) else (hoehen[i][1] + hoehen[i - 1][1]) / 2
        w = (hub if h > 0.12 else hub * 0.4) * r.uniform(0.45, 1.0)
        oben.append(max(unten + 0.02, h + (w if j % 2 else -w)))

    def punkt(j, y, tief=0.0):
        g = winkel[j]
        sehne = math.cos(math.radians(18)) / math.cos(math.radians((g - start) % 36.0 - 18.0))
        rr = P.r_bei(ringe, y) * sehne - tief
        return Vector((rr * math.cos(math.radians(g)), y, rr * math.sin(math.radians(g))))

    return winkel, oben, punkt, [hoehen[j // teile][0] % 10 for j in range(n)]


REIF_LAGE = (0.04, 0.02, 20)


def fass_3():
    """Wie Runde 1; der stehende Rest ist eine Schale statt sieben einzelner Dauben, die Reifen sind Blechbaender."""
    voll, maler = fass()
    n = Netz()
    n.zone, n.drehpunkte = voll.zone, voll.drehpunkte
    ringe = [(0.0, 0.278), (0.29, 0.345), (0.67, 0.345), (0.96, 0.278)]
    start, rref = -108.0, 0.345
    n.gruppe("staves")
    winkel, oben, punkt, daten = reste(ringe, start, [(7, 0.10), (8, 0.31), (9, 0.45), (10, 0.54), (11, 0.40), (12, 0.19),
                                                      (13, 0.055)], 3, 0.07, 100, 0.036)
    mitten = [min(0.29, o * 0.5) for o in oben]
    aussen = [[punkt(j, y) for y in (0.0, m, o)] for j, (m, o) in enumerate(zip(mitten, oben))]
    innen = [[punkt(j, o * 0.84, 0.036), punkt(j, o, 0.036)] for j, o in enumerate(oben)]
    uv = [[(math.radians(g - start) * rref, y) for y in (0.0, m, o)] for g, m, o in zip(winkel, mitten, oben)]
    BB.schale_schlank(n, aussen, innen, "daube", "aussen", BRUCH_HOLZ, uv, [INNEN_HOLZ, flach("Altholz", 5)], daten=daten)
    n.scheibe(0.252, 0.022, 0.045, 10, lage(), "boden", "boden", start=start, unten=("Altholz", 1), rand=("Altholz", 1))

    n.gruppe("hoops")                                   # unterer Reif haelt nur noch die Rueckwand
    r0 = P.r_bei(ringe, 0.075)
    BB.bogen_schlank(n, r0 + 0.012, r0 + 0.008, 0.075, [144.0 + 36 * k for k in range(8)], 0.045, "eisen", "reif_u",
                     flach("Rusteisen", 2))
    v = teil(n)                                         # zweiter Reif: gesprungen, liegt flach unter den Truemmern
    BB.bogen_schlank(n, 0.30, 0.297, 0.0, [-30.0 + 28 * k for k in range(10)], 0.045, "eisen", "reif_o",
                     flach("Rusteisen", 2), daten=1)
    BB.legen(n, v, x=REIF_LAGE[0], z=REIF_LAGE[1], gier=REIF_LAGE[2])
    uebernehmen(n, voll, "lid", ("deckel0", "deckel1"))
    uebernehmen(n, voll, "staves", ("stueck_b", "stueck_a", "spund"))
    return n, maler


def uebernehmen(n, voll, knoten, felder):
    """Fertig abgelegte Koerper aus der frueheren Runde unveraendert uebernehmen (an ihren Feldnamen erkannt)."""
    k = {f["k"] for f in voll.flaechen if f["node"] == knoten and f["feld"][0] == "feld" and f["feld"][1] in felder}
    n.flaechen.extend(dict(f, k="%s_%s" % (knoten, f["k"])) for f in voll.flaechen if f["node"] == knoten and f["k"] in k)


def eimer_3():
    """Wie Runde 1; der stehende Rest ist eine Schale, die Reifen sind Blechbaender."""
    voll, maler = eimer()
    n = Netz()
    n.zone, n.drehpunkte = voll.zone, voll.drehpunkte
    start, rref = -18.0, 0.18
    ringe = [(0.0, 0.150), (0.36, 0.180)]
    n.gruppe("staves")
    winkel, oben, punkt, daten = reste(ringe, start, [(5, 0.27), (6, 0.22), (7, 0.15), (8, 0.20), (9, 0.12), (10, 0.09)],
                                       3, 0.035, 706, 0.026)
    aussen = [[punkt(j, 0.0), punkt(j, o)] for j, o in enumerate(oben)]
    innen = [[punkt(j, o, 0.026)] for j, o in enumerate(oben)]
    uv = [[(math.radians(g - start) * rref, y) for y in (0.0, o)] for g, o in zip(winkel, oben)]
    BB.schale_schlank(n, aussen, innen, "daube", "aussen", BRUCH_HOLZ, uv, flach("Altholz", 4), daten=daten)
    vorhanden = teil(n)
    uebernehmen(n, voll, "staves", ("boden", "los0", "los1", "los2"))
    zahn = {f["k"] for f in voll.flaechen if f["node"] == "staves" and f["daten"] == 3 and f["feld"] == ("feld", "aussen")}
    n.flaechen.extend(dict(f, k="zahn%s" % f["k"]) for f in voll.flaechen if f["k"] in zahn)
    assert teil(n) > vorhanden
    n.gruppe("hoops")
    v = teil(n)
    r0 = P.r_bei(ringe, 0.055)
    BB.bogen_schlank(n, r0 + 0.009, r0 + 0.006, 0.055, [162.0 + 27 * k for k in range(9)], 0.03, "eisen", "reif_u",
                     flach("Rusteisen", 2))
    v = teil(n)
    BB.bogen_schlank(n, 0.18, 0.178, 0.0, [-38.0 + 31.5 * k for k in range(9)], 0.03, "eisen", "reif_o",
                     flach("Rusteisen", 2), daten=1)
    BB.bewegen(n, v, Matrix.Translation((0.0, 0.0, 0.03)) @ lage(gier=12))
    BB.aufsetzen(n, v)
    uebernehmen(n, voll, "handle", ("seil", "knoten", "knoten2"))
    return n, maler


def urne_3():
    """Wie Runde 2; das stehende Bauchstueck hat innen zwei statt fuenf Reihen."""
    voll, maler = urne_2()
    n = Netz()
    n.zone, n.drehpunkte = voll.zone, voll.drehpunkte
    n.gruppe("body")
    halb = math.radians(18)
    facette = lambda g: math.cos(halb) / math.cos(math.radians((g + 108.0) % 36.0) - halb)
    r_y = lambda y: P.r_bei(U_RINGE, y)
    a, _, uv = BB.mantel(r_y, U2_WINKEL, 0.062, U2_OBEN, 0.018, (0.0, 0.3, 0.6, 0.82, 1.0), facette, 0.19, -108.0)
    _, i, uv_i = BB.mantel(r_y, U2_WINKEL, 0.062, U2_OBEN, 0.018, (0.55, 1.0), facette, 0.19, -108.0)
    BB.schale_schlank(n, a, i, "bauch", "bauch", flach("Ton", 4), uv, "bauchi", uv_i, rundum=True, tag_i="innen")
    uebernehmen(n, voll, "body", ("fuss", "henkel", "gross", "klein", "links"))
    uebernehmen(n, voll, "lid", ("deckel",))
    return n, maler


def kuerbis_3():
    """Wie Runde 2; die stehende Schale hat innen nur noch eine schraege Flaeche."""
    voll, maler = kuerbis_2()
    n = Netz()
    n.zone, n.drehpunkte = voll.zone, voll.drehpunkte
    n.gruppe("body")
    eng = lambda y: P.r_bei(K_RINGE, y) * 0.8
    winkel = [-90 + 18 * j for j in range(20)]
    oben = jitter(9, K_BASIS, 0.028)
    v = teil(n)
    a, i, uv = BB.mantel(eng, winkel, 0.0, oben, 0.036, (0.0, 0.3, 0.65, 1.0), rippe, 0.27)
    BB.schale_schlank(n, a, [s[-1:] for s in i], "haut", "haut", K_SCHNITT_2, uv, "innen",
                      [[q[-1]] for q in uv], rundum=True, tag_i="fleisch")
    BB.bewegen(n, v, Matrix.Translation((-0.02, 0, -0.045)))
    uebernehmen(n, voll, "body", ("grund", "mus", "s1", "s2", "s3", "kappe"))
    uebernehmen(n, voll, "stem", ("stiel", "blattv"))
    return n, maler


def vorn_rechts_oben(pts, xa, h, A):
    """Latten an der oberen vorderen Kante und der vordere rechte Pfosten: sie sind weggebrochen (Runde 3)."""
    q = lambda i: (min(p[i] for p in pts), max(p[i] for p in pts))
    (x0, x1), (y0, _), (z0, _) = q(0), q(1), q(2)
    oben_vorn = y0 > A - 0.075 and z0 > h - 0.075
    pfosten_vr = x0 > xa + h - 0.075 and z0 > h - 0.075
    return oben_vorn or pfosten_vr


def kistenstapel_3():
    """Wie Runde 2; der grossen Kiste fehlt jetzt die ganze Vorderecke rechts, damit sie auch aus 10 m kaputt aussieht."""
    return kistenstapel_2(schlank=True)


def tisch_3():
    """Wie Runde 1: gleiche Lage, Bretter ohne Teilung am glatten Ende, Kram aus den schlanken Koerpern des heilen Tischs."""
    voll, maler = tisch()
    n = Netz()
    n.zone, n.drehpunkte = voll.zone, voll.drehpunkte
    maler = dict(P.tisch_maler_3(), stumpf=maler["stumpf"])
    n.flaechen = schlanke_bretter(voll, ("platte_l", "platte_r", "stumpfl"))
    n.flaechen = [f for f in n.flaechen if f["node"] != "clutter" and f["tag"] != "keil"]
    n.koerper = voll.koerper
    top = 0.779
    n.gruppe("frame")
    platten = [f for f in n.flaechen if f["node"] == "top"]                  # der Keil liegt unter den Platten am Boden
    n.flaechen = [f for f in n.flaechen if f["node"] != "top"]
    v = teil(n)
    P.keil_3(n, lage(0.618, 0.245, 0))
    BB.legen(n, v, x=-0.40, z=0.30, roll=90, gier=33)
    n.flaechen.extend(platten)

    n.gruppe("clutter", (0.4, 0.78, 0.0))
    v = teil(n)                                                             # Krug: Unterteil (64) und zwei Scherben (44)
    profil = [(0.0, 0.0), (0.058, 0.0), (0.0765, 0.045), (0.082, 0.095), (0.070, 0.095), (0.0, 0.012)]
    n.drehkoerper(profil, 8, lage(0.50, top, -0.17), "krug", "krug", start=-90, r_ref=0.088, innen_ab=4,
                  innen_feld=flach("Ton", 1))
    zacken = jitter(71, [0.0] * 8, 0.035)
    for f in n.flaechen[v:]:
        for p in f["pts"]:
            if abs(p.y - top - 0.095) < 1e-4:
                p.y += zacken[int(round((math.degrees(math.atan2(p.z + 0.17, p.x - 0.50)) + 90) / 45)) % 8]
    BB.legen(n, v, x=0.57, z=0.27, gier=20)
    krug_ringe = [(top, 0.058), (top + 0.065, 0.088), (top + 0.135, 0.076), (top + 0.19, 0.036)]
    for k, (g0, x, z, nick, gier) in enumerate(((0, 0.40, 0.31, -84, 40), (140, 0.66, 0.12, 80, -60))):
        v = teil(n)
        wk = [g0 + 40 * j for j in range(4)]
        a, i, uv = BB.mantel(lambda y: P.r_bei(krug_ringe, y), wk, jitter(80 + k, [top + 0.07] * 4, 0.025),
                             jitter(90 + k, [top + 0.17] * 4, 0.02), 0.012, (0.0, 0.5, 1.0), None, 0.088)
        BB.schale(n, a, i, "krug", "scherbe%d" % k, "scherbe%di" % k, flach("Ton", 5), uv)
        BB.legen(n, v, x=x, z=z, nick=nick, gier=gier)
    for bauplan, lege in ((lambda m: P.schale_3(n, m), dict(x=0.19, z=0.29, roll=118, gier=25)),
                          (lambda m: P.teller_3(n, m), dict(x=0.04, z=0.29, roll=4)),
                          (lambda m: P.kerze_3(n, m), dict(x=0.50, z=0.11, roll=90, gier=-35)),
                          (lambda m: P.buch_3(n, m, breit=0.17, aussen=0.038, falz=0.034),
                           dict(x=-0.17, z=0.24, gier=38, roll=-8)),
                          (lambda m: P.rolle_3(n, m), dict(x=0.27, z=0.14, gier=64)),
                          (lambda m: P.messer_3(n, m), dict(x=-0.02, z=0.33, gier=-14))):
        v = teil(n)
        bauplan(lage(0, top, 0))
        BB.legen(n, v, **lege)
    return n, maler


def schlanke_bretter(netz, felder):
    """Flaechen des Netzes; an den Brettern der Felder (Anfang des Namens) fallen die Teilungen des glatten Endes weg."""
    koerper = {}
    for f in netz.flaechen:
        koerper.setdefault(f["k"], []).append(f)
    aus = []
    for teile in koerper.values():
        name = next((f["feld"][1] for f in teile if f["feld"][0] == "feld"), "")
        if name.startswith(tuple(felder)):
            teile = _brett_verschmelzen(teile)
        aus.extend(teile)
    return aus


def _brett_verschmelzen(teile):
    """Ein Koerper aus BB.brett mit einem glatten Ende: Ober- und Unterseite werden je ein Vieleck, das Ende ein Viereck."""
    spalten = (len(teile) - 2) // 4
    oben, unten = [teile[4 * i] for i in range(spalten)], [teile[4 * i + 1] for i in range(spalten)]
    enden_ = {2: [teile[4 * i + 2] for i in range(spalten)], 3: [teile[4 * i + 3] for i in range(spalten)]}
    glatt = next(e for e, fl in enden_.items() if fl[0]["feld"] != BRUCH_HOLZ)
    zackig = 5 - glatt

    def umlauf(flaechen, a0, a1, b1, b0, schluessel):
        """a/b: Ecknummern der Anfangs- und Endspalte (0 = links, 1 = rechts) in diesen Vierecken."""
        links = [flaechen[0][schluessel][a0]] + [f[schluessel][b0] for f in flaechen]
        rechts = [flaechen[0][schluessel][a1]] + [f[schluessel][b1] for f in flaechen]
        jag, eben = (links, rechts) if glatt == 3 else (rechts, links)
        return [eben[0]] + jag + [eben[-1]]

    o, u = dict(oben[0]), dict(unten[0])
    for schluessel in ("pts", "mal", "uv"):
        if schluessel in o:
            o[schluessel] = umlauf(oben, 0, 1, 2, 3, schluessel)
            u[schluessel] = umlauf(unten, 3, 2, 1, 0, schluessel)[::-1]
    for eins, viele in ((o, oben), (u, unten)):         # die gemalte Teilung bleibt
        if "uv" in eins and eins["uv"]:
            eins["v_teile"] = sorted({round(q[1], 6) for f in viele for q in f["uv"]})
    ende = dict(enden_[glatt][0])
    erste, letzte = enden_[glatt][0], enden_[glatt][-1]
    for schluessel in ("pts", "mal"):
        if schluessel in ende:                          # links (2): a unten, a oben, b oben, b unten; rechts (3): a oben, a unten, ..
            ende[schluessel] = [erste[schluessel][0], erste[schluessel][1], letzte[schluessel][2], letzte[schluessel][3]]
    return [o, u, ende] + enden_[zackig] + teile[-2:]


def stuhl_3():
    """Wie Runde 2, aber der rechte Holm ist auf halber Hoehe abgebrochen und der Giebel haengt schraeg am linken: so
    steht die Lehne nicht mehr als heiler Rahmen da (aus 10 m sah der Stuhl fast ganz aus)."""
    return stuhl_2(schlank=True)


STUECKE = {"fass": fass, "kuerbis": kuerbis, "kistenstapel": kistenstapel, "tisch": tisch, "stuhl": stuhl,
           "eimer": eimer, "urne": urne}
RUNDE_3 = {"fass": fass_3, "kuerbis": kuerbis_3, "kistenstapel": kistenstapel_3, "tisch": tisch_3, "stuhl": stuhl_3,
           "eimer": eimer_3, "urne": urne_3}
RUNDE_2 = {"kuerbis": kuerbis_2, "kistenstapel": kistenstapel_2, "stuhl": stuhl_2, "urne": urne_2}


def stuecke(runde):
    """Name -> Bauplan der Runde. Runde 2 enthaelt alle sieben; was sich nicht aendert, kommt aus Runde 1."""
    return {2: dict(STUECKE, **RUNDE_2), 3: RUNDE_3}.get(runde, STUECKE)


def ordner_von(runde):
    return P.SPIEL if runde == 3 else os.path.join(HIER, "modell" if runde == 1 else "modell_r%d" % runde)


def bauen(name, ordner, schattiert=True, exportieren=True, runde=1):
    """Baut ein zerbrochenes Stueck."""
    netz, maler = stuecke(runde)[name]()
    ueber = BB.ausserhalb(netz)
    if ueber > 0.0005:
        print("WARNUNG %s ragt %.3f m aus der Zone" % (name, ueber))
    return PB.bauen(netz, "prop_%s_broken" % name if runde == 3 else name + "_zerbrochen", P.PALETTE, maler, ordner, schattiert=schattiert,
                    exportieren=exportieren)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    runde = int(argv[argv.index("--runde") + 1]) if "--runde" in argv else 1
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else ordner_von(runde)
    geaendert = list(STUECKE) if runde != 2 else [name for name in STUECKE if name in RUNDE_2]
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else geaendert
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = bauen(name, ordner, schattiert="--flach" not in argv, runde=runde)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            z["name"], z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        liste.append(z)
        for o in z["objekte"]:
            bpy.data.objects.remove(o)
    if "--nur" not in argv and ordner != P.SPIEL:
        PB.kennzahlen_schreiben(liste, os.path.join(ordner, "kennzahlen.json"))


if __name__ == "__main__":
    main()
