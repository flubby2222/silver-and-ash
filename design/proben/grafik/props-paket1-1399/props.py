"""Props Paket 1 (Issue #1399): Fass, Kuerbis, Kistenstapel, Tisch mit Kram, Stuhl, Eimer, Urne, kleiner Kerzenstaender.

Aufruf: blender --background --python props.py [-- --ordner ZIEL --flach --nur fass,urne]
Schreibt je Stueck <name>.glb und <name>.png nach modell/ und kennzahlen.json. Koordinaten wie im Spiel (x, y oben, z vorn).
"""
import math
import os
import sys

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", "tools", "models")))
sys.dont_write_bytecode = True
import prop_bausteine as PB  # noqa: E402
from prop_bausteine import Netz, flach, lage  # noqa: E402

PALETTE = PB.palette_laden(os.path.join(HIER, "palette.json"))
PX = 1 / 64.0


# ================================================================================================================= Maler
def zufall(x):
    return np.mod(np.sin(np.asarray(x, float) * 12.9898 + 4.137) * 43758.5453, 1.0)


def bitmap(t, cu, cv, zeilen):
    """Maske eines Zeichens aus Zeilen ('X' = Farbe), Mitte bei (cu, cv) in Feld-Metern, 1 Zeichen = 1 Texel."""
    h, w = len(zeilen), len(zeilen[0])
    sp = np.floor((t.u - cu) / PX + w / 2).astype(int)
    ze = np.floor((cv - t.v) / PX + h / 2).astype(int)
    m = np.zeros(t.n, bool)
    for i in np.nonzero((sp >= 0) & (sp < w) & (ze >= 0) & (ze < h))[0]:
        m[i] = zeilen[ze[i]][sp[i]] == "X"
    return m


# Brandzeichen des Lagers: Spitzbogen mit Kreuz
BRAND = ["....XX....",
         "..XX..XX..",
         ".X......X.",
         "XX..XX..XX",
         "X...XX...X",
         "X.XXXXXX.X",
         "X.XXXXXX.X",
         "X...XX...X",
         "X...XX...X",
         "X...XX...X",
         "XXXXXXXXXX"]


def holz(basis, brett=1.2, strich=1.0, achse="u", kante=None, fuge=1.5, naegel=False, marke=None, bretter=0.0):
    """Altholz: je Brett ein eigener Ton, breite Maserstreifen entlang der Achse, Aeste, Fugen an den Raendern."""
    def maler(t):
        s = np.full(t.n, float(basis))
        d = t.daten.copy()
        quer = t.v if achse == "u" else t.u
        if bretter:
            d = d + np.floor((t.u if achse == "v" else t.v) / bretter + 0.001) * 7.0
        s += (zufall(d) - 0.5) * brett
        laengs = t.u if achse == "u" else t.v
        P = np.stack([laengs * 2.2, quer * 24.0, d * 3.7], 1) + 11.1
        n = PB.TB.rauschen3(P, 1.0, 3)
        s += strich * (n > 0.30) - strich * (n < -0.28)
        s -= 1.3 * (t.rauschen(11.0, 21) > 0.66)
        if bretter:
            pos = np.mod(t.u if achse == "v" else t.v, bretter)
            s[pos < PX] -= fuge
            s[(pos >= PX) & (pos < 2 * PX)] += 0.6
        if kante:
            rand_u = np.minimum(t.u - t.u0, t.u1 - t.u)
            rand_v = np.minimum(t.v - t.v0, t.v1 - t.v)
            if "u" in kante:
                s[t.u - t.u0 < PX] -= fuge
            if "v" in kante:
                s[t.v - t.v0 < PX] -= fuge * 0.7
                s[t.v1 - t.v < PX] += 0.8
        t.setzen(None, "Altholz", s)
        if naegel:
            rand = np.minimum(t.u - t.u0, t.u1 - t.u)
            m = (rand > PX) & (rand < 3 * PX) & (np.abs(t.v - (t.v0 + t.v1) / 2) < PX)
            t.setzen(m, "Rusteisen", 1.0)
            m2 = (rand > PX) & (rand < 3 * PX) & (np.abs(t.v - (t.v0 + t.v1) / 2 - 1.5 * PX) < PX * 0.6)
            t.setzen(m2, "Rusteisen", 4.0)
        if marke:
            t.setzen(bitmap(t, marke[0], marke[1], BRAND), "Altholz", 0.6)
    return maler


def eisen(basis=2.4, niet=0.0, rost=0.34):
    def maler(t):
        s = np.full(t.n, float(basis))
        n = t.rauschen(17.0, 2)
        s += 0.9 * (n > 0.32) - 0.8 * (n < -0.32)
        t.setzen(None, "Rusteisen", s)
        r = t.rauschen(9.0, 9)
        t.setzen(r > rost, "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
        if niet:
            m = (np.mod(t.u + 0.03, niet) < 2 * PX) & (np.abs(t.y - t.daten / 1000.0) < 0.012)
            t.setzen(m, "Rusteisen", 4.4)
    return maler


def seil(basis=0.8):
    def maler(t):
        rille = np.mod(np.floor((t.u + t.v) / (1.6 * PX)), 3) == 0               # schraege Drehung des Seils
        s = basis + 1.6 - 1.4 * rille
        t.setzen(None, "Wachsleinen", s)
    return maler


def wachs(t):
    s = np.full(t.n, 3.4)
    n = t.rauschen(34.0, 4, streck=(1.0, 3.5, 1.0))
    s += 1.0 * (n > 0.3) - 1.0 * (n < -0.35)
    t.setzen(None, "Wachsleinen", s)


def docht(t):
    t.setzen(None, "Tiefe", 0.0)


def an_linie(t, zug, versatz=0.0, breite=0.55 * PX):
    """Maske der Texel an einem Linienzug [(x, y)] im Raum (1 Texel breit)."""
    m = np.zeros(t.n, bool)
    for (x0, y0), (x1, y1) in zip(zug, zug[1:]):
        dx, dy = x1 - x0, y1 - y0
        k = np.clip(((t.x - x0 - versatz) * dx + (t.y - y0) * dy) / (dx * dx + dy * dy), 0, 1)
        m |= np.hypot(t.x - x0 - versatz - k * dx, t.y - y0 - k * dy) < breite
    return m


def ton(basis, fries=None, motiv=True, riss=False):
    def maler(t):
        s = np.full(t.n, float(basis))
        n = t.rauschen(13.0, 6)
        s += 0.9 * (n > 0.3) - 0.9 * (n < -0.3)
        s -= 1.0 * (t.rauschen(27.0, 8) > 0.55)
        t.setzen(None, "Ton", s)
        if fries:
            y0, y1 = fries
            band = (t.y >= y0) & (t.y <= y1)
            t.setzen(band, "Altholz", 1.4)
            t.setzen((np.abs(t.y - y0) < PX * 0.8) | (np.abs(t.y - y1) < PX * 0.8), "Wachsleinen", 2.0)
            if motiv:
                sp = np.mod(np.floor(t.u / PX).astype(int), 8)               # Wolfszahn, kein Spitzbogen (P5)
                ze = np.floor((y1 - 1.2 * PX - t.y) / PX).astype(int)
                m = band & (ze == np.abs(sp - 4))
                t.setzen(m, "Wachsleinen", 1.4)
        if riss:
            zug = [(0.082, 0.47), (0.055, 0.442), (0.072, 0.418), (0.042, 0.392), (0.05, 0.366)]
            for versatz, stufe in ((PX, 5.0), (0.0, 0.0)):
                t.setzen(an_linie(t, zug, versatz) & (t.z > 0), "Ton", stufe)
    return maler


def papier(basis=4.2, zeilen=True):
    def maler(t):
        s = np.full(t.n, float(basis))
        s -= 1.0 * (t.rauschen(16.0, 12) < -0.4)
        t.setzen(None, "Wachsleinen", s)
        if zeilen:
            rand = np.minimum(t.u - t.u0, t.u1 - t.u)
            rv = np.minimum(t.v - t.v0, t.v1 - t.v)
            m = (np.mod(np.floor(t.v / PX), 3) == 1) & (rand > 2 * PX) & (rv > 2 * PX) & (t.rauschen(40.0, 14) > -0.45)
            t.setzen(m, "Wachsleinen", 0.6)
    return maler


def kuerbis_haut(t):
    seg = 2 * math.pi / 10
    ph = np.mod((np.arctan2(t.z, t.x) - math.radians(-90)) / seg, 1.0)
    d = np.minimum(ph, 1 - ph)
    s = 1.6 + 2.7 * PB.TB.verlauf(d, 0.03, 0.42)
    n = t.rauschen(15.0, 7, streck=(1.0, 2.5, 1.0))
    s += 0.8 * (n > 0.32) - 0.8 * (n < -0.32)
    s -= 1.0 * (t.y > 0.345)
    t.setzen(None, "Kuerbis", s)
    narbe = (t.rauschen(24.0, 17) > 0.6) & (d > 0.2) & (t.y < 0.3)
    t.setzen(narbe, "Kuerbis", 0.6)
    hof = (t.y > 0.34) & (np.hypot(t.x, t.z) < 0.085)
    t.setzen(hof, "Rost", 1.0 + (t.rauschen(30.0, 1) > 0.2))


def stiel(t):
    n = t.rauschen(45.0, 3, streck=(1.0, 3.0, 1.0))
    t.setzen(None, "Ranke", 2.4 + 1.3 * (n > 0.2) - 1.2 * (n < -0.25))


def blatt(t):
    s = np.full(t.n, 2.3)
    s += 0.9 * (t.rauschen(20.0, 5) > 0.3) - 0.9 * (t.rauschen(17.0, 9) > 0.35)
    mitte = np.abs(t.v - 0.0) < PX * 1.1
    s[mitte] = 3.8
    t.setzen(None, "Ranke", s)


# ================================================================================================================= Stuecke
def r_bei(ringe, y):
    for (y0, r0), (y1, r1) in zip(ringe, ringe[1:]):
        if y <= y1:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return ringe[-1][1]


def reif(n, ringe, yc, seg, start, hoehe=0.05, ueber=0.016, r_ref=None):
    ri = min(r_bei(ringe, yc - hoehe / 2), r_bei(ringe, yc + hoehe / 2)) - 0.008
    ro = r_bei(ringe, yc) + ueber
    n.ring([(ri, yc - hoehe / 2), (ro, yc), (ri, yc + hoehe / 2)], seg, lage(), "eisen", "reif", start=start,
           r_ref=r_ref, daten=int(round(yc * 1000)))


def fass():
    n = Netz()
    ringe = [(0.0, 0.278), (0.29, 0.345), (0.67, 0.345), (0.96, 0.278)]
    start, seg, rref = -108.0, 10, 0.345
    n.gruppe("staves")
    for i in range(seg):
        n.daube(start + i * 36, start + (i + 1) * 36, ringe, 0.036, lage(), "daube", "aussen", flach("Altholz", 1),
                flach("Altholz", 5 if i % 3 else 4), rref, daten=i)
    n.gruppe("lid")
    n.scheibe(0.264, 0.895, 0.918, seg, lage(), "deckel", "deckel", start=start, unten=("Altholz", 1),
              rand=("Altholz", 1))
    n.gruppe("hoops")
    for yc in (0.075, 0.285, 0.675, 0.885):
        reif(n, ringe, yc, seg, start, r_ref=rref)
    n.gruppe("staves")
    r = r_bei(ringe, 0.45) * math.cos(math.radians(18))
    n.rohr([(0, 0.45, r - 0.012), (0, 0.45, r + 0.014)], 0.027, 6, "spund", "spund")
    maler = {"daube": holz(3.6, brett=1.5, strich=0.9, achse="v", kante="u", fuge=1.8,
                           marke=(math.pi * rref, 0.60)),
             "deckel": holz(3.4, brett=1.0, strich=0.9, achse="u", bretter=0.13),
             "eisen": eisen(2.6, niet=0.19),
             "spund": holz(2.0, brett=0.0, strich=0.6)}
    return n, maler


def kuerbis():
    n = Netz()
    n.gruppe("body")
    profil = [(0.0, 0.03), (0.15, 0.0), (0.258, 0.07), (0.288, 0.19), (0.248, 0.31), (0.135, 0.385), (0.05, 0.376),
              (0.0, 0.362)]
    n.drehkoerper(profil, 20, lage(), "haut", "haut", rmod=lambda i, s: 0.855 if i % 2 == 0 else 1.0, start=-90.0,
                  r_ref=0.27, glatt=True)
    n.gruppe("stem", (0.0, 0.37, 0.0))
    n.rohr([(0, 0.35, 0), (0.008, 0.425, 0.004), (0.04, 0.47, 0.01), (0.095, 0.483, 0.016)],
           [0.05, 0.03, 0.022, 0.025], 6, "stiel", "stiel")
    umriss = [(-0.01, 0.0), (0.05, -0.062), (0.13, -0.045), (0.175, 0.0), (0.11, 0.064), (0.03, 0.05)]
    n.prisma(umriss, 0.01, lage(-0.015, 0.392, 0.02, gier=215) @ lage(roll=-15) @ lage(nick=-90), "blatt", "blatt",
             seiten=("Ranke", 1), rueck=("Ranke", 1))
    return n, {"haut": kuerbis_haut, "stiel": stiel, "blatt": blatt}


def kiste(n, s, m, name, ton_, daten, ohne_strebe=None):
    """Lattenkiste: fuenf Waende zurueckgesetzt, zwoelf Kantenlatten, je Seite eine Strebe. s = Kantenlaenge."""
    h = s / 2
    b = 0.07
    wand, latte = "wand" + name, "latte" + name
    tag_w, tag_l = "wand" + ton_, "latte" + ton_
    # Waende (Dicke 2 cm, Aussenseite 1,8 cm hinter der Kante)
    for sz in (-1, 1):
        n.quader((s - 0.08, s - 0.08, 0.02), m @ lage(0, h, sz * (h - 0.028)), tag_w, wand + "fb", maser="x",
                 daten=daten, verdeckt={"+x", "-x", "+y", "-y", "-z" if sz > 0 else "+z"}, teilfeld=False)
    for sx in (-1, 1):
        n.quader((0.02, s - 0.086, s - 0.09), m @ lage(sx * (h - 0.0285), h, 0), tag_w, wand + "lr", maser="z",
                 daten=daten + 3, verdeckt={"-x" if sx > 0 else "+x", "+y", "-y", "+z", "-z"}, teilfeld=False)
    n.quader((s - 0.1, 0.02, s - 0.1), m @ lage(0, s - 0.029, 0), tag_w + "d", wand + "d", maser="x", daten=daten + 5,
             verdeckt={"+x", "-x", "-y", "+z", "-z"}, teilfeld=False)
    # Pfosten
    for sx in (-1, 1):
        for sz in (-1, 1):
            n.quader((b, s, b), m @ lage(sx * (h - b / 2), h, sz * (h - b / 2)), tag_l, latte + "v", maser="y",
                     daten=daten + 1, verdeckt={"-x" if sx > 0 else "+x", "-z" if sz > 0 else "+z", "+y", "-y"},
                     ersatz=("Altholz", 4 if sx > 0 else 3), teilfeld=False)
    # Riegel unten und oben
    lang = s - 2 * b + 0.004
    for y0, y1 in ((0.001, b), (s - b, s - 0.001)):
        yc, dy = (y0 + y1) / 2, y1 - y0
        oben = y0 > h
        for sz in (-1, 1):
            n.quader((lang, dy, b - 0.001), m @ lage(0, yc, sz * (h - b / 2 - 0.0005)), tag_l,
                     latte + ("o" if oben else "u"), maser="x", daten=daten + 2 + oben,
                     verdeckt={"-z" if sz > 0 else "+z", "+x", "-x", "-y", "+y"}, ersatz=("Altholz", 4), teilfeld=False)
        for sx in (-1, 1):
            n.quader((b - 0.0015, dy - 0.001, lang), m @ lage(sx * (h - b / 2 - 0.00075), yc, 0), tag_l,
                     latte + ("o" if oben else "u"), maser="z", daten=daten + 2 + oben,
                     verdeckt={"-x" if sx > 0 else "+x", "+z", "-z", "-y", "+y"}, ersatz=("Altholz", 4), teilfeld=False)
        if oben:                                        # Deckflaeche der oberen Riegel: heller Rahmen von oben
            for sz in (-1, 1):
                n.quader((s - 0.004, 0.008, b - 0.006), m @ lage(0, s - 0.004, sz * (h - b / 2 - 0.001)), tag_l,
                         latte + "d", maser="x", daten=daten + 6,
                         verdeckt={"+x", "-x", "-y", "+z", "-z"}, ersatz=("Altholz", 3), teilfeld=False)
            for sx in (-1, 1):
                n.quader((b - 0.008, 0.007, lang - 0.004), m @ lage(sx * (h - b / 2 - 0.001), s - 0.0045, 0), tag_l,
                         latte + "d", maser="z", daten=daten + 7,
                         verdeckt={"+x", "-x", "-y", "+z", "-z"}, ersatz=("Altholz", 3), teilfeld=False)
    # Streben
    laenge = (s - 2 * b) * math.sqrt(2) - 0.015
    # je Gegenseite gespiegelte Neigung: so liegen die Streben in der Welt deckungsgleich, und das geteilte Feld
    # zeigt keine gebackene Verdeckung an der falschen Stelle
    for gier, roll in ((0, 45), (90, -45), (180, -45), (270, 45)):
        if gier == ohne_strebe:
            continue
        dreh = m @ lage(0, h, 0, gier=gier) @ lage(0, 0, h - 0.015, roll=roll)
        n.quader((laenge, 0.062, 0.012), dreh, tag_l, latte + "s", maser="x", daten=daten + 4,
                 verdeckt={"+x", "-x", "+y", "-y", "-z"}, ersatz=("Altholz", 3), teilfeld=False)


def kistenstapel():
    n = Netz()
    A, B, C = 0.70, 0.56, 0.46
    n.gruppe("crate_1", (-0.36, 0.0, 0.0))
    kiste(n, A, lage(-0.36, 0, 0), "a", "A", 10, ohne_strebe=90)
    n.gruppe("crate_2", (0.34, 0.0, 0.03))
    kiste(n, B, lage(0.34, 0, 0.03, gier=-7), "b", "B", 40, ohne_strebe=270)
    seg = 8
    n.ring([(0.092, B - 0.019), (0.122, B + 0.022), (0.152, B - 0.019)], seg, lage(0.34, 0, 0.03), "seil", "seil")
    n.ring([(0.074, B + 0.008), (0.102, B + 0.046), (0.130, B + 0.008)], seg, lage(0.352, 0, 0.022, gier=9), "seil",
           "seil")
    n.rohr([(0.44, B + 0.004, 0.08), (0.56, B + 0.006, 0.20), (0.585, B - 0.012, 0.32), (0.59, B - 0.17, 0.335)],
           0.016, 4, "seil", "seil2")
    n.gruppe("crate_3", (-0.38, A, -0.03))
    kiste(n, C, lage(-0.38, A - 0.001, -0.03, gier=19), "c", "C", 70)
    maler = {}
    for name, basis, s in (("A", 3.2, A), ("B", 4.0, B), ("C", 3.6, C)):
        maler["wand" + name] = holz(basis - 0.5, brett=1.2, strich=0.9, achse="v", bretter=(s - 0.08) / 4,
                                    marke=((s - 0.08) / 2, (s - 0.08) / 2) if name == "A" else None)
        maler["wand" + name + "d"] = holz(basis - 0.2, brett=1.2, strich=0.9, achse="u", bretter=(s - 0.1) / 4)
        maler["latte" + name] = holz(basis + 0.9, brett=0.6, strich=0.8, achse="u", kante="v", fuge=1.6, naegel=True)
    maler["seil"] = seil(0.4)
    return n, maler


def tisch():
    n = Netz()
    n.gruppe("top", (0, 0.75, 0))
    for i, z in enumerate((-0.2925, -0.0975, 0.0975, 0.2925)):
        n.quader((1.50 - 0.012 * (i % 2), 0.048, 0.19), lage(0.004 * (i % 2), 0.756, z), "platte", "platte%d" % i,
                 daten=i, verdeckt={"-y"}, ersatz=("Altholz", 1))
    n.gruppe("frame")
    for sx in (-1, 1):
        x = sx * 0.55
        seite = "l" if sx < 0 else "r"
        n.quader((0.09, 0.07, 0.70), lage(x, 0.7, 0), "balken", "kopf" + seite, maser="z", daten=3, verdeckt={"+y"})
        for sz in (-1, 1):
            n.quader((0.085, 0.606, 0.085), lage(x, 0.367, sz * 0.262), "balken", "bein" + seite, maser="y",
                     daten=4 + sz, verdeckt={"+y", "-y"}, teilfeld=True)
        n.quader((0.11, 0.07, 0.74), lage(x, 0.035, 0), "balken", "fuss" + seite, maser="z", daten=8, verdeckt={"-y"})
        n.quader((0.05, 0.084, 0.46), lage(x, 0.24, 0), "balken", "quer" + seite, maser="z", daten=9,
                 verdeckt={"+z", "-z"})
        n.quader((0.026, 0.13, 0.026), lage(sx * 0.618, 0.245, 0, roll=sx * -6), "keil", "keil", maser="y",
                 teilfeld=False, daten=2)
    n.quader((1.29, 0.07, 0.044), lage(0, 0.24, 0), "balken", "steg", daten=11)

    # Kram, geordnet an einem Ende (Art Bible Regel 25)
    top = 0.779
    n.gruppe("clutter", (0.4, 0.78, 0.0))
    krug = [(0.0, 0.0), (0.058, 0.0), (0.088, 0.065), (0.076, 0.135), (0.036, 0.19), (0.048, 0.238), (0.036, 0.238),
            (0.026, 0.19), (0.0, 0.185)]
    m = lage(0.50, top, -0.17, gier=20)
    n.drehkoerper(krug, 8, m, "krug", "krug", start=-90, r_ref=0.088, innen_ab=5, innen_feld=flach("Ton", 0))
    n.rohr([(0.03, 0.222, 0), (0.096, 0.21, 0), (0.108, 0.14, 0), (0.07, 0.09, 0)], 0.015, 5, "krug", "griff", m=m)
    schale = [(0.0, 0.0), (0.05, 0.0), (0.098, 0.058), (0.083, 0.062), (0.052, 0.022), (0.0, 0.018)]
    n.drehkoerper(schale, 8, lage(0.29, top, -0.2), "schale", "schale", start=-90, r_ref=0.098)
    n.scheibe(0.075, top, top + 0.014, 8, lage(0.60, 0, 0.19), "teller", "teller", unten=("Rusteisen", 1),
              rand=("Rusteisen", 3))
    n.drehkoerper([(0.0, top + 0.01), (0.03, top + 0.012), (0.022, top + 0.028), (0.021, top + 0.095),
                   (0.013, top + 0.103), (0.0, top + 0.098)], 6, lage(0.60, 0, 0.19), "wachs", "kerze", r_ref=0.024)
    n.rohr([(0.60, top + 0.096, 0.19), (0.603, top + 0.122, 0.19)], 0.005, 3, "docht", "docht")
    buch = lage(0.24, top, 0.11, gier=13)
    n.quader((0.33, 0.014, 0.235), buch @ lage(0, 0.007, 0), "einband", "einband", verdeckt={"-y"})
    for sx in (-1, 1):
        n.quader((0.15, 0.022, 0.21), buch @ lage(sx * 0.077, 0.027, 0, roll=sx * 7), "seite",
                 "seite" + ("l" if sx < 0 else "r"), maser="x", verdeckt={"-y"}, ersatz=("Wachsleinen", 3))
    n.rohr([(-0.09, top + 0.023, 0.27), (0.13, top + 0.023, 0.335)], 0.025, 6, "rolle", "rolle")
    n.rohr([(0.008, top + 0.023, 0.299), (0.031, top + 0.023, 0.3058)], 0.029, 6, "band", "band")
    messer = lage(-0.07, top + 0.012, -0.09, gier=-28)
    n.prisma([(0.0, -0.022), (0.125, -0.022), (0.19, 0.0), (0.125, 0.016), (0.0, 0.016)], 0.012,
             messer @ lage(nick=-90), "klinge", "klinge", seiten=("Rusteisen", 3), rueck=("Rusteisen", 2))
    n.quader((0.1, 0.028, 0.038), messer @ lage(-0.049, 0.002, 0.002), "keil", "heft", verdeckt={"-y"})

    maler = {"platte": holz(3.7, brett=1.4, strich=1.0, kante="v", fuge=1.6),
             "balken": holz(2.9, brett=0.8, strich=0.9, kante="v", fuge=1.0),
             "keil": holz(4.6, brett=0.4, strich=0.6),
             "krug": ton(3.4, fries=(top + 0.06, top + 0.085), motiv=False),
             "schale": ton(4.3),
             "teller": eisen(3.6, rost=0.45),
             "wachs": wachs, "docht": docht,
             "einband": lambda t: t.setzen(None, "Rost", 0.6 + 1.0 * (t.rauschen(18.0, 2) > 0.2)),
             "seite": papier(4.3, True),
             "rolle": papier(3.3, False),
             "band": lambda t: t.setzen(None, "Rost", 1.6),
             "klinge": lambda t: t.setzen(None, "Rusteisen", 4.6 + 1.0 * (t.v > 0.003) - 2.0 * (t.u < 2 * PX))}
    return n, maler


def stuhl():
    n = Netz()
    n.gruppe("seat", (0, 0.45, 0))
    for i, z in enumerate((-0.152, 0.0, 0.152)):
        n.quader((0.48, 0.045, 0.149), lage(0, 0.4475, z + 0.012), "sitz", "sitz%d" % i, daten=i, verdeckt={"-y"},
                 ersatz=("Altholz", 1))
    n.gruppe("legs")
    for sx in (-1, 1):
        n.quader((0.056, 0.43, 0.056), lage(sx * 0.2, 0.215, 0.19), "rahmen", "bv", maser="y", daten=3,
                 verdeckt={"+y", "-y"}, teilfeld=False)
        n.quader((0.056, 0.45, 0.056), lage(sx * 0.2, 0.225, -0.18), "rahmen", "bh", maser="y", daten=5,
                 verdeckt={"+y", "-y"}, teilfeld=False)
        n.quader((0.026, 0.06, 0.318), lage(sx * 0.2, 0.397, 0.005), "rahmen", "zs", maser="z", daten=6,
                 verdeckt={"+y", "+z", "-z"}, teilfeld=False)
        n.quader((0.03, 0.032, 0.318), lage(sx * 0.2, 0.135, 0.005), "rahmen", "ss", maser="z", daten=7,
                 verdeckt={"+z", "-z"}, teilfeld=False)
    n.quader((0.348, 0.058, 0.025), lage(0, 0.396, 0.19), "rahmen", "zv", daten=8, verdeckt={"+y", "+x", "-x"})
    n.quader((0.348, 0.058, 0.025), lage(0, 0.396, -0.18), "rahmen", "zh", daten=9, verdeckt={"+y", "+x", "-x"})
    n.quader((0.374, 0.03, 0.03), lage(0, 0.136, 0.0), "rahmen", "sm", daten=10, verdeckt={"+x", "-x"})
    n.gruppe("back", (0, 0.45, -0.18))
    rueck = lage(0, 0.45, -0.18, nick=-7)
    for sx in (-1, 1):
        n.quader((0.055, 0.645, 0.054), rueck @ lage(sx * 0.2, 0.3225, 0), "rahmen", "rp", maser="y", daten=12,
                 verdeckt={"-y"}, teilfeld=False)
        n.drehkoerper([(0.0, 0.64), (0.02, 0.645), (0.038, 0.675), (0.0, 0.735)], 4, rueck @ lage(sx * 0.2, 0, 0),
                      "knauf", "knauf", start=45.0, r_ref=0.04)
    n.prisma([(-0.175, 0.505), (0.175, 0.505), (0.175, 0.575), (0.0, 0.675), (-0.175, 0.575)], 0.036, rueck,
             "giebel", "giebel", seiten=("Altholz", 5), rueck=None)
    n.quader((0.346, 0.055, 0.03), rueck @ lage(0, 0.17, 0), "rahmen", "rr", daten=13, verdeckt={"+x", "-x"})
    n.quader((0.096, 0.318, 0.022), rueck @ lage(0, 0.35, 0), "brettv", "latz", maser="y", daten=14,
             verdeckt={"+y", "-y"})
    kreuz = ["..XX..", "..XX..", "XXXXXX", "XXXXXX", "..XX..", "..XX..", "..XX..", "..XX.."]

    def giebel(t):
        holz(3.5, brett=0.0, strich=0.9, kante=None)(t)
        t.setzen(bitmap(t, 0.0, 0.572, kreuz), "Altholz", 0.5)

    maler = {"sitz": holz(3.9, brett=1.0, strich=1.0, kante="v", fuge=1.4, naegel=True),
             "rahmen": holz(3.1, brett=0.8, strich=0.9, kante="v", fuge=0.8),
             "brettv": holz(3.6, brett=0.0, strich=0.9, kante="v"),
             "giebel": giebel,
             "knauf": holz(3.8, brett=0.0, strich=0.6)}
    return n, maler


def eimer():
    n = Netz()
    seg, start, rref = 10, -18.0, 0.18
    ringe = [(0.0, 0.150), (0.36, 0.180)]
    ohr = [(0.0, 0.150), (0.36, 0.180), (0.445, 0.187)]
    n.gruppe("staves")
    for i in range(seg):
        n.daube(start + i * 36, start + (i + 1) * 36, ohr if i in (0, 5) else ringe, 0.026, lage(), "daube",
                "aussen", "innen", flach("Altholz", 5), rref, daten=i, seite=("Altholz", 2))
    n.scheibe(0.145, 0.035, 0.055, seg, lage(), "boden", "boden", start=start, unten=("Altholz", 1),
              rand=("Altholz", 1))
    n.gruppe("hoops")
    reif(n, ringe, 0.065, seg, start, hoehe=0.038, ueber=0.012, r_ref=rref)
    reif(n, ringe, 0.285, seg, start, hoehe=0.038, ueber=0.012, r_ref=rref)
    n.gruppe("handle", (0, 0.41, 0))
    haelfte = [(0.198, 0.405, 0.0), (0.172, 0.362, 0.092), (0.088, 0.314, 0.176)]  # liegt vorn an der Wand an
    strang = haelfte + [(0.0, 0.300, 0.196)] + [(-x, y, z) for x, y, z in haelfte[::-1]]
    n.rohr(strang, 0.013, 5, "seil", "seil")
    for sx in (-1, 1):                                                       # Knoten aussen am Ohr
        n.drehkoerper([(0.0, 0.384), (0.022, 0.405), (0.0, 0.428)], 5, lage(sx * 0.196, 0, 0), "seil", "knoten")

    def aussen(t):
        holz(3.8, brett=1.5, strich=0.9, achse="v", kante="u", fuge=1.8)(t)
        ohrstab = (t.daten == 0) | (t.daten == 5)
        mitte = (t.u0 + t.u1) / 2
        t.setzen(ohrstab & (np.abs(t.u - mitte) < 2 * PX) & (np.abs(t.y - 0.405) < 2 * PX), "Tiefe", 0.0)

    maler = {"daube": aussen, "boden": holz(2.6, brett=0.8, strich=0.9, bretter=0.09),
             "eisen": eisen(2.7, rost=0.28), "seil": seil(0.0)}
    return n, maler


def urne():
    n = Netz()
    n.gruppe("body")
    bauch = [(0.0, 0.0), (0.108, 0.0), (0.10, 0.035), (0.072, 0.062), (0.142, 0.14), (0.19, 0.29), (0.178, 0.39),
             (0.126, 0.462), (0.085, 0.497), (0.082, 0.535), (0.11, 0.555), (0.0, 0.555)]
    n.drehkoerper(bauch, 10, lage(), "bauch", "bauch", start=-108.0, r_ref=0.19, glatt=False)
    for sx in (-1, 1):
        n.rohr([(sx * 0.11, 0.445, 0), (sx * 0.188, 0.462, 0), (sx * 0.19, 0.522, 0), (sx * 0.068, 0.535, 0)], 0.017,
               5, "henkel", "henkel")
    n.gruppe("lid", (0, 0.555, 0))
    deckel = [(0.0, 0.552), (0.102, 0.553), (0.092, 0.575), (0.035, 0.602), (0.02, 0.612), (0.034, 0.632),
              (0.0, 0.652)]
    n.drehkoerper(deckel, 10, lage(), "deckel", "deckel", start=-108.0, r_ref=0.10)
    maler = {"bauch": ton(3.0, fries=(0.255, 0.36), riss=True), "henkel": ton(2.4), "deckel": ton(3.2)}
    return n, maler


def kerzenstaender():
    n = Netz()
    n.gruppe("stand")
    n.rohr([(0, 0.15, 0), (0, 0.868, 0)], 0.026, 6, "eisen", "schaft")
    for k in range(3):
        m = lage(gier=-90 + 120 * k)
        n.rohr([(0.0, 0.195, 0), (0.115, 0.13, 0), (0.205, 0.031, 0), (0.262, 0.031, 0)], [0.027, 0.024, 0.022, 0.031],
               4, "eisen", "bein", m=m)
    for y, r, hh in ((0.195, 0.056, 0.062), (0.50, 0.046, 0.044), (0.742, 0.052, 0.05)):
        n.drehkoerper([(0.0, y - hh), (r, y), (0.0, y + hh)], 6, lage(), "knauf", "knauf", r_ref=0.056)
    for sx in (-1, 1):
        n.rohr([(0, 0.742, 0), (sx * 0.15, 0.735, 0), (sx * 0.176, 0.838, 0)], [0.024, 0.023, 0.022], 4, "eisen",
               "arm")
    spitzen = ((-0.176, 0.838, 0.085), (0.0, 0.866, 0.15), (0.176, 0.838, 0.118))
    for x, y, _ in spitzen:
        n.drehkoerper([(0.0, y - 0.014), (0.068, y + 0.012), (0.055, y + 0.019), (0.0, y + 0.012)], 6, lage(x, 0, 0),
                      "pfanne", "pfanne", r_ref=0.068)
    n.gruppe("candles", (0, 0.87, 0))
    for i, (x, y, hoehe) in enumerate(spitzen):
        y0 = y + 0.009
        n.drehkoerper([(0.0, y0), (0.04, y0 + 0.006), (0.031, y0 + hoehe), (0.016, y0 + hoehe + 0.009),
                       (0.0, y0 + hoehe + 0.003)], 5, lage(x, 0, 0, gier=40 * i),
                      "wachs", "kerze", r_ref=0.032)
        n.rohr([(x, y0 + hoehe, 0), (x + 0.004, y0 + hoehe + 0.03, 0)], 0.005, 3, "docht", "docht")
    maler = {"eisen": eisen(2.9, rost=0.42), "knauf": eisen(3.4, rost=0.5), "pfanne": eisen(3.3, rost=0.4),
             "wachs": wachs, "docht": docht}
    return n, maler


STUECKE = {"fass": fass, "kuerbis": kuerbis, "kistenstapel": kistenstapel, "tisch": tisch, "stuhl": stuhl,
           "eimer": eimer, "urne": urne, "kerzenstaender": kerzenstaender}


def bauen(name, ordner, schattiert=True, exportieren=True):
    netz, maler = STUECKE[name]()
    return PB.bauen(netz, name, PALETTE, maler, ordner, schattiert=schattiert, exportieren=exportieren)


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
