"""Tuerfluegel (Issue #1574): Holz (zwei Fluegel), Eisen mit Schloss (ein Fluegel), Bosstor (zwei Fluegel).

Drehachsen, Knotennamen und Oeffnungswinkel wie im Spiel. Jeder Fluegel haengt an einer Wendesaeule genau auf der
Drehachse: Sie dreht sich auf der Stelle, der Spalt zum Pfosten bleibt bei jedem Winkel gleich. Ihre Spitze fuellt die
Ecke unter dem Bogen, die ein flaches Brett beim Schwenken nicht fuellen kann. Der Kopf folgt dem Bogen so eng, wie es
der ganze Schwenk erlaubt (tuer_werkzeug.kopfkurve)."""
import math

import numpy as np

import tuer_rahmen as RA
from tuer_rahmen import flecken, zufall  # noqa: F401
from tuer_werkzeug import PB, TB, Vector, beide, bogen_hoehe, darunter, flach, kasten, kopfkurve, profil

LX = 1 / 64.0                                                # ein Texel der Fluegel (64 px/m wie die Wand)


def saeule(n, px, r, y_kopf, spitze, baender, tag="saeule"):
    """Wendesaeule mit Fuss, Kopfring und Spitze; baender: Hoehen der Bandaugen, die sie umfassen."""
    n.drehkoerper([(0, 0.0), (r * 1.06, 0.0), (r * 1.06, 0.10), (r * 0.9, 0.12), (r, y_kopf)] + spitze, 8,
                  PB.lage(px, 0, 0), tag, "saeule", start=-90 + 22.5, r_ref=0.06)
    for i, (y, h) in enumerate(baender):
        n.drehkoerper([(0, y - h), (r * 1.10, y - h), (r * 1.10, y + h), (0, y + h)], 8, PB.lage(px, 0, 0), "eisen", "auge",
                      start=-90 + 22.5, r_ref=0.05)


def kopf(px, laenge, stufen, dicke, winkel, abstaende):
    d, h = kopfkurve(px, laenge, stufen, dicke, winkel)
    return [(a, float(y)) for a, y in zip(abstaende, darunter(d, h, abstaende))]


def band(px, s, y, lang, h0, h1, art="lilie"):
    """Langes Schmiedeband ab der Saeule, zum Ende schmaler; Ende: Lilie oder Spitze. Koordinaten in Weltlage (x)."""
    x = lambda d: px - s * d                                 # noqa: E731
    o = [(0.04, h0), (lang, h1)]
    if art == "lilie":
        o += [(lang + 0.030, h1 + 0.040), (lang + 0.050, h1), (lang + 0.125, 0.0)]
    else:
        o += [(lang + 0.10, 0.0)]
    P = [(x(d), y + v) for d, v in o] + [(x(d), y - v) for d, v in o[-2::-1]]
    return P


def ringgriff(n, x, y, z, r, tag="griff"):
    """Ring mit Dreiecksquerschnitt, haengt flach vor dem Blatt, auf beiden Seiten."""
    for s in (-1, 1):
        n.ring([(r - 0.012, 0.0), (r + 0.012, 0.0), (r, 0.024)], 6, PB.lage(x, y, s * z, nick=90 * s), tag, "griff",
               start=30, r_ref=0.05)


# ============================================================================================================== Holztuer
S_N, S_L = 0.10, 0.125                                       # halbe Tiefe des Anschlagbogens
P_N, P_L = 0.8125, 0.85                                      # Beginn des Vorderbogens
PF_N, PF_L, NISCHE = 0.895, 0.865, 0.895


def stufen_einzel(art):
    innen = bogen_hoehe(RA.XC, RA.R_IN, 2.0, 0.875)
    if art == "spitz":
        return [(0, S_N, innen), (S_N, P_N, lambda x: np.where(x < NISCHE, RA.STURZ, 0)), (P_N, 1.0, innen)]
    schulter = lambda x: np.where(x <= 0.75, 3.3125, np.where(x <= 0.875, 2.5625, 0))   # noqa: E731
    return [(0, S_L, innen), (S_L, P_L, lambda x: np.where(x < NISCHE, RA.STURZ, 0)), (P_L, 1.0, schulter)]


def holztuer(n):
    px, r = 0.77, 0.104
    kurve = kopf(px, 0.765, stufen_einzel("spitz"), 0.075, 90, (0.07, 0.10, 0.15, 0.22, 0.32, 0.45, 0.60, 0.765))
    for s, name in ((-1, "leaf_b"), (1, "leaf_a")):
        n.gruppe(name, (s * px, 0, 0))
        dat = 1 if s > 0 else 2
        aussen = [(d, h) for d, h in kurve]                   # vom Drehpunkt zur freien Kante
        W = lambda d, y: (px - d, y)                          # noqa: E731
        # Bretter: ein Koerper, die Fugen sind gemalt; daruber der aufgedoppelte Rahmen mit Bogen
        brett = [W(0.04, 0.012), W(0.765, 0.012)] + [W(d, h) for d, h in aussen[::-1]] + [W(0.04, aussen[0][1])]
        profil(n, brett, -0.045, 0.045, "brett", "brett" + name, "kante", sx=s, daten=dat, rund="kante")
        innen = [(d, h - (0.13 if d > 0.6 else 0.115 + 0.09 * (0.6 - d))) for d, h in aussen[1:]]
        innen[-1] = (0.665, innen[-1][1] + 0.052)
        rahm = [W(0.05, 0.012), W(0.765, 0.012)] + [W(d, h) for d, h in aussen[::-1]] + \
               [W(d, h) for d, h in innen] + [W(0.665, 0.19), W(0.05, 0.19)]
        profil(n, rahm, -0.070, 0.070, "rahm", "rahm" + name, "kante", sx=s, daten=dat, rund="kante")
        for i, y in enumerate((0.42, 1.12, 1.80)):
            beide(n, band(px, 1, y, 0.47, 0.055, 0.036), 0.040, 0.082, "eisen", "band", flach("Rusteisen", 1), sx=s, daten=0)
        sp = [(0.088, 2.03), (0.070, 2.16), (0.050, 2.29), (0.026, 2.40), (0, 2.47)]
        saeule(n, s * px, r, 1.97, sp, [(0.42, 0.06), (1.12, 0.06), (1.80, 0.06)])
        # Griff: Rosette und Ring auf dem Schlagrahmen
        beide(n, [(0.080 + 0.050 * math.cos(a), 1.40 + 0.050 * math.sin(a)) for a in np.arange(6) * math.pi / 3], 0.062, 0.086,
              "eisen", "rosette", flach("Rusteisen", 1), sx=s)
        ringgriff(n, s * 0.080, 1.315, 0.074, 0.064)


# ============================================================================================================== Eisentuer
def eisentuer(n):
    px, rand = 0.73, -0.835
    lang = px - rand
    kurve = kopf(px, lang, stufen_einzel("schulter"), 0.10, 80,
                 (0.08, 0.13, 0.20, 0.30, 0.43, 0.58, 0.73, 0.88, 1.03, 1.18, 1.32, 1.44, 1.53, lang))
    kurve = [(d, min(h, 2.05) if d > 1.55 else h) for d, h in kurve]
    n.gruppe("leaf", (px, 0, 0))
    W = lambda d, y: (px - d, y)                              # noqa: E731
    blatt = [W(0.04, 0.012), W(lang, 0.012)] + [W(d, h) for d, h in kurve[::-1]] + [W(0.04, kurve[0][1])]
    profil(n, blatt, -0.050, 0.050, "platte", "platte", "ekante", rund="ekante")
    # Randeisen rundum, auf der Angelseite bis zum Sockelblech herunter (dort die einzige Fuge)
    def ein(d, h, w=0.124):
        q = np.array((d, h))
        v = np.array((0.71, 1.7)) - q
        q = q + v / np.linalg.norm(v) * w
        return float(q[0]), float(q[1])
    oben = [(0.05, 2.25)] + [p for p in kurve if p[0] > 0.06]
    innen = [(0.225, 2.70)] + [ein(d, h) for d, h in kurve if 0.25 < d < 1.55] + [(lang - 0.105, 2.0), (lang - 0.105, 0.30)]
    rand_ = [W(0.05, 0.012), W(lang, 0.012)] + [W(d, h) for d, h in oben[::-1]] + [W(0.05, 0.312), W(0.225, 0.312)] + \
            [W(d, h) for d, h in innen] + [W(0.05, 0.30)]
    profil(n, rand_, -0.075, 0.075, "rand", "rand", "ekante", rund="ekante")
    # drei Baender ueber die volle Breite
    for y in (0.58, 1.30, 1.98):
        beide(n, [W(0.04, y - 0.055), W(lang - 0.05, y - 0.045), W(lang - 0.05, y + 0.045), W(0.04, y + 0.055)], 0.045, 0.092,
              "eisen", "band", flach("Rusteisen", 1))
    # Guckklappe auf Augenhoehe, zu (Schieber in zwei Schienen)
    beide(n, kasten(-0.27, 0.17, 1.545, 1.765), 0.045, 0.078, "klappe", "klappe", flach("Rusteisen", 1))
    beide(n, kasten(-0.19, 0.09, 1.585, 1.725), 0.070, 0.098, "schieber", "schieber", flach("Rusteisen", 1))
    ringgriff(n, -0.70, 1.02, 0.074, 0.062)
    saeule(n, px, 0.118, 2.02, [(0.112, 2.10), (0.092, 2.28), (0.066, 2.42), (0.034, 2.53), (0, 2.585)],
           [(0.58, 0.07), (1.30, 0.07), (1.98, 0.045)], tag="esaeule")
    schloss(n)


def schloss(n):
    """Knoten lock: Sperrbalken vor beiden Seiten, daran das Vorhaengeschloss. Steht nur, solange die Tuer verschlossen ist."""
    n.gruppe("lock", (-0.05, 1.0, 0))
    beide(n, kasten(-0.80, 0.58, 0.985, 1.115), 0.092, 0.128, "balken", "balken", flach("Rusteisen", 1))
    for x in (-0.60, 0.40):                                   # Kloben, die den Balken halten
        beide(n, kasten(x - 0.045, x + 0.045, 0.93, 1.17), 0.092, 0.150, "eisen", "kloben", flach("Rusteisen", 1))
    cx, cy, b, h = -0.09, 0.80, 0.17, 0.15
    k = [(cx - b, cy + h), (cx - b, cy - h * 0.55), (cx - b * 0.62, cy - h), (cx + b * 0.62, cy - h), (cx + b, cy - h * 0.55),
         (cx + b, cy + h)]
    beide(n, k, 0.088, 0.190, "schloss", "schloss", flach("Messing", 1))
    a = 0.115                                                 # Buegel ueber den Balken
    bue = [(cx - a, cy + h), (cx - a, 1.13), (cx - a * 0.6, 1.21), (cx + a * 0.6, 1.21), (cx + a, 1.13), (cx + a, cy + h),
           (cx + a - 0.05, cy + h), (cx + a - 0.05, 1.12), (cx + a * 0.45, 1.16), (cx - a * 0.45, 1.16), (cx - a + 0.05, 1.12),
           (cx - a + 0.05, cy + h)]
    beide(n, bue, 0.130, 0.170, "buegel", "buegel", flach("Rusteisen", 2))


# ============================================================================================================== Bosstor
def stufen_boss():
    fn = [bogen_hoehe(RA.B_XC, r, RA.B_ANSATZ, r + RA.B_XC, 8) for r in RA.B_R]
    z = RA.B_BOGEN
    return [(z[k + 1], z[k], fn[k]) for k in range(4)]


def bosstor(n):
    px, r = 0.90, 0.084
    kurve = kopf(px, 0.895, stufen_boss(), 0.09, 90, (0.06, 0.10, 0.16, 0.25, 0.37, 0.52, 0.70, 0.895))
    for s, name in ((-1, "leaf_b"), (1, "leaf_a")):
        n.gruppe(name, (s * px, 0, 0))
        dat = 1 if s > 0 else 2
        W = lambda d, y: (px - d, y)                          # noqa: E731
        lang = 0.895
        blatt = [W(0.04, 0.012), W(lang, 0.012)] + [W(d, h) for d, h in kurve[::-1]] + [W(0.04, kurve[0][1])]
        profil(n, blatt, -0.045, 0.045, "brett", "brett" + name, "kante", sx=s, daten=dat, rund="kante")
        innen = [(d, h - (0.12 + 0.10 * (lang - d))) for d, h in kurve[1:]]
        innen[-1] = (lang - 0.10, innen[-1][1] + 0.03)
        rahm = [W(lang, 0.95), W(lang, kurve[-1][1])] + [W(d, h) for d, h in kurve[-2::-1]] + [W(d, h) for d, h in innen] + \
               [W(lang - 0.10, 0.95)]
        profil(n, rahm, -0.066, 0.066, "randeisen", "randeisen" + name, "ekante", sx=s, daten=dat, rund="ekante")
        # Sockelblech 0,87 m hoch (Urteil zu #549, Runde 3), drei gleiche Baender im gleichen Abstand
        beide(n, kasten(px - lang + 0.0, px - 0.05, 0.08, 0.95), 0.040, 0.072, "blech", "blech", flach("Rusteisen", 1), sx=s)
        for y in (1.18, 1.98, 2.78):
            beide(n, band(px, 1, y, 0.56, 0.060, 0.036), 0.040, 0.082, "eisen", "band", flach("Rusteisen", 1), sx=s)
        for y in (1.58, 2.38, 3.18):                          # Reihen spitzer Nagelkoepfe zwischen den Baendern
            for d in (0.25, 0.45, 0.65):
                for v in (-1, 1):
                    nagel(n, s * (px - d), y, v, 0.044, 0.030, 0.042)
        saeule(n, s * px, r, 3.14, [(0.082, 3.22), (0.070, 3.42), (0.046, 3.62), (0.022, 3.74), (0, 3.80)],
               [(1.18, 0.075), (1.98, 0.075), (2.78, 0.075)], tag="esaeule")
        beide(n, [(0.10 + 0.062 * math.cos(a), 1.50 + 0.062 * math.sin(a)) for a in np.arange(8) * math.pi / 4], 0.050, 0.088,
              "eisen", "rosette", flach("Rusteisen", 1), sx=s)
        ringgriff(n, s * 0.115, 1.385, 0.074, 0.080)


def nagel(n, x, y, v, z, halb, hoch):
    k = n.neu()
    q = [(x - halb, y), (x, y - halb), (x + halb, y), (x, y + halb)]
    P = [(a, b, v * z) for a, b in q]
    t = (x, y, v * (z + hoch))
    for i in range(4):
        hell = (P[i][1] + P[(i + 1) % 4][1]) / 2 > y
        n.flaeche(k, [P[i], P[(i + 1) % 4], t], "eisen", flach("Rusteisen", 5 if hell else 2), None)
    n.flaeche(k, P, "eisen", flach("Rusteisen", 1), None)


# ================================================================================================================= Maler
def holz(basis, breit, px, art="senkrecht"):
    """Bretter mit eigener Tonstufe, breite Maserung, Fugen zwei Texel (dunkel, daneben helle Kante), Aeste, Ausbleichen
    unten durch Naesse. Maser laeuft senkrecht (Bretter, Schlagleiste) oder waagerecht (Querstuecke)."""
    def maler(t):
        x, y = np.abs(t.x), t.y
        s = np.full(t.n, float(basis))
        b = np.floor(x / breit)
        s += (zufall(b * 3 + t.daten * 11) - 0.5) * 1.5
        P = np.stack([x * 26.0, y * 1.5, b * 5.1 + t.daten * 3.3], 1) + 11.1
        m = TB.rauschen3(P, 1.0, 3)
        s += 1.0 * (m > 0.26) - 1.0 * (m < -0.24)
        P = np.stack([x * 9.0, y * 2.2, b * 2.7 + t.daten], 1) + 4.0
        s -= 1.0 * (TB.rauschen3(P, 1.0, 8) > 0.45)
        f = np.mod(x, breit)
        s[f < 1.6 * LX] = 0.0
        s[(f >= 1.6 * LX) & (f < 2.8 * LX)] += 0.9
        # Stoss: je Brett eine Querfuge
        q = 0.55 + 2.0 * zufall(b * 7 + t.daten * 5)
        s[np.abs(y - q) < 0.8 * LX] = 0.4
        # Ast
        ay, ax = 0.3 + 2.4 * zufall(b * 13 + t.daten), (b + 0.35 + 0.35 * zufall(b + 3)) * breit
        r = np.hypot((x - ax) * 1.7, y - ay)
        s[r < 0.026] = 1.0
        s[(r >= 0.026) & (r < 0.040)] += 0.8
        s -= 1.0 * TB.verlauf(y + 0.05 * t.rauschen(9.0, 4), 0.34, 0.10)
        t.setzen(None, "Altholz", s)
        # Rostfahnen unter den Baendern
        for yb in BANDHOEHEN:
            fahne = (y < yb - 0.045) & (y > yb - 0.045 - 0.10 - 0.16 * zufall(np.floor(x * 24))) & (zufall(np.floor(x * 24) + yb * 9) > 0.72)
            t.setzen(fahne, "Altholz", s - 1.2)
    return maler


BANDHOEHEN = (0.42, 1.12, 1.80)


def rahmholz(basis):
    def maler(t):
        x, y = np.abs(t.x), t.y
        quer = y < 0.19
        a = np.where(quer, x, y)
        b = np.where(quer, y, x)
        P = np.stack([b * 24.0, a * 1.8, t.daten * 3.3 + quer], 1) + 21.1
        m = TB.rauschen3(P, 1.0, 3)
        s = np.full(t.n, float(basis)) + 0.9 * (m > 0.25) - 0.9 * (m < -0.25)
        s[np.abs(y - 0.19) < 0.8 * LX] = 0.6
        s[(y < 0.19) & (y > 0.19 - 2.6 * LX)] += 1.0
        for yy in (0.10, 0.62, 1.55, 2.05, 2.55):             # Nagelkoepfe des Rahmens
            for xx in (0.055, 0.40, 0.62):
                if yy > 0.2 and xx > 0.1:
                    continue
                r = np.maximum(np.abs(x - xx), np.abs(y - yy))
                t.setzen(np.zeros(t.n, bool), "Rusteisen", 0)
                s[(r < 2.2 * LX)] = 0.3
        t.setzen(None, "Altholz", s)
        for yy in (0.10, 0.62, 1.55, 2.05, 2.55):
            for xx in (0.055, 0.40, 0.62):
                if yy > 0.2 and xx > 0.1:
                    continue
                r = np.maximum(np.abs(x - xx + 0.4 * LX), np.abs(y - yy - 0.4 * LX))
                t.setzen(r < 1.2 * LX, "Rusteisen", 4.6)
    return maler


def kantenholz(basis):
    def maler(t):
        m = TB.rauschen3(np.stack([t.v * 30, t.u * 2.0, t.u * 0], 1) + 3.0, 1.0, 3)
        t.setzen(None, "Altholz", basis + 0.8 * (m > 0.2) - 0.8 * (m < -0.2))
    return maler


def saeulenholz(basis):
    """Wendesaeule: Maser laeuft senkrecht, je Seite des Achtecks ein Ton."""
    def maler(t):
        P = np.stack([t.u * 26.0, t.v * 1.4, t.u * 0], 1) + 7.0
        m = TB.rauschen3(P, 1.0, 3)
        s = basis + 0.9 * (m > 0.24) - 1.0 * (m < -0.24)
        s[t.y < 0.12] -= 0.8
        t.setzen(None, "Altholz", s)
    return maler


def eisen(basis=2.6, rost=0.40, kante=True, nieten=()):
    """Geschmiedetes Eisen: Hammerschlag in grossen Flecken, helle Oberkante, dunkle Unterkante, wenig Rost."""
    def maler(t):
        s = np.full(t.n, float(basis))
        a = t.rauschen(13.0, 2)
        s += 0.7 * (a > 0.36) - 0.6 * (a < -0.42)
        if kante:
            vorn = np.abs(t.nz) > 0.5
            oben = np.zeros(t.n, bool)
            s[vorn & (t.v1 - t.v < 1.3 * LX)] += 1.6
            s[vorn & (t.v - t.v0 < 1.3 * LX)] -= 1.4
            s[oben] += 0
        t.setzen(None, "Rusteisen", s)
        t.setzen(t.rauschen(8.0, 9) > rost, "Rost", 0.8 + 1.0 * (t.rauschen(19.0, 4) > 0.1))
        for d in nieten:
            r = np.hypot(np.abs(t.u) - d, t.v - (t.v0 + t.v1) / 2)
            t.setzen(r < 2.4 * LX, "Rusteisen", 1.0)
            t.setzen(np.hypot(np.abs(t.u) - d, t.v - (t.v0 + t.v1) / 2 - 0.5 * LX) < 1.5 * LX, "Rusteisen", 5.0)
    return maler


def niet(t, s, x, y, r=0.017):
    """Niete: heller Kopf links oben, dunkler Rand rechts unten (3 x 3 Texel)."""
    d = np.hypot(t.x - x, t.y - y)
    s[np.hypot(t.x - x - 0.4 * LX, t.y - y + 0.8 * LX) < r + 0.8 * LX] = 0.4
    s[d < r] = 3.6
    s[np.hypot(t.x - x + 0.3 * LX, t.y - y - 0.5 * LX) < r * 0.55] = 5.0


def plattenmaler(t):
    """Blatt der Eisentuer: vier Blechbahnen, jede deckt die untere um eine Naht mit Nietreihe."""
    s = np.full(t.n, 2.4)
    a = t.rauschen(5.0, 12)
    b = t.rauschen(14.0, 13)
    s += 0.7 * (a > 0.34) - 0.5 * (a < -0.42) + 0.0 * b
    naehte = (0.94, 1.66, 2.36, 2.86)
    bahn = np.searchsorted(np.array(naehte), t.y)
    s += (zufall(bahn * 5 + 1) - 0.5) * 1.0
    for yn in naehte:
        s[np.abs(t.y - yn) < 0.8 * LX] = 0.0
        s[(t.y - yn > 0.8 * LX) & (t.y - yn < 2.0 * LX)] += 1.6
        s[(yn - t.y > 0.8 * LX) & (yn - t.y < 3.6 * LX)] -= 0.9
    for yn in naehte:
        for x in np.arange(-0.66, 0.67, 0.165):
            niet(t, s, x, yn + 0.045)
    lauf = zufall(np.floor(t.x * 30)) * 0.22
    t.setzen(None, "Rusteisen", s)
    for yn in naehte:
        f = (t.y < yn) & (t.y > yn - lauf) & (zufall(np.floor(t.x * 30) + yn * 5) > 0.80)
        t.setzen(f, "Rost", 0.6 + 0.8 * (t.y > yn - lauf * 0.5))
    t.setzen((t.rauschen(6.0, 22) > 0.62) & (t.y < 1.4), "Rost", 0.7)


def randmaler(px=0.73):
    """Randeisen: glatter Streifen, helle Innenkante, Nieten im gleichen Abstand entlang des Umrisses."""
    def maler(t):
        s = np.full(t.n, 2.9)
        a = t.rauschen(9.0, 31)
        s += 0.8 * (a > 0.3) - 0.8 * (a < -0.3)
        s[np.abs(t.y - 0.30) < 1.6 * LX] += 1.4
        for x in (-0.785,):
            for y in np.arange(0.42, 2.0, 0.22):
                niet(t, s, x, y)
        for y in np.arange(0.42, 2.6, 0.22):
            niet(t, s, 0.565, y)
        for x in np.arange(-0.70, 0.55, 0.20):
            niet(t, s, x, 0.10)
            niet(t, s, x, 0.235)
        # Bogen: Nieten auf dem Kreis 6 cm innerhalb der Leibung
        for si in (-1, 1):
            for w in np.arange(0.10, 1.16, 0.135):
                x = si * (RA.XC + (RA.R_IN - 0.075) * math.cos(w))
                y = 2.0 + (RA.R_IN - 0.075) * math.sin(w)
                if x * si > 0.03 and not (si > 0 and x > 0.60):
                    niet(t, s, x, y)
        t.setzen(None, "Rusteisen", s)
        t.setzen(t.rauschen(6.5, 33) > 0.63, "Rost", 0.7 + 0.8 * (t.rauschen(17.0, 4) > 0.1))
    return maler


def randmaler_boss(t):
    s = np.full(t.n, 3.0)
    a = t.rauschen(9.0, 31)
    s += 0.8 * (a > 0.3) - 0.8 * (a < -0.3)
    x = np.abs(t.x)
    for y in np.arange(1.10, 4.9, 0.24):
        for q in (1,):
            d = np.hypot(x - 0.052, t.y - y)
            s[np.hypot(x - 0.052, t.y - y + 0.9 * LX) < 0.026] = 0.4
            s[d < 0.018] = 4.0
            s[np.hypot(x - 0.052, t.y - y - 0.5 * LX) < 0.010] = 5.4
    s[np.abs(x - 0.10) < 1.4 * LX] += 1.0
    t.setzen(None, "Rusteisen", s)
    t.setzen(t.rauschen(6.0, 33) > 0.64, "Rost", 0.6 + 0.8 * (t.rauschen(17.0, 4) > 0.1))


def blechmaler(t):
    """Sockelblech des Bosstors: getriebener Rand, Nieten, in der Mitte ein flacher Spitzbogen wie im Mauerwerk."""
    x, y = np.abs(t.x), t.y
    u0, u1, v0, v1 = 0.005, 0.85, 0.08, 0.95
    s = np.full(t.n, 2.3)
    a = t.rauschen(6.0, 41)
    s += 0.8 * (a > 0.25) - 0.7 * (a < -0.3)
    e = np.minimum(np.minimum(x - u0, u1 - x), np.minimum(y - v0, v1 - y))
    s[e < 0.075] += 0.9
    s[(e > 0.075) & (e < 0.075 + 1.3 * LX)] = 0.4
    s[v1 - y < 1.3 * LX] += 1.6
    cx, ys, b = 0.4275, 0.42, 0.20
    def drin(plus):
        return (y > 0.21 - plus) & (np.abs(x - cx) < b + plus) & (
            (y <= ys) | ((np.hypot(x - cx + b, y - ys) < 2 * b + plus) & (np.hypot(x - cx - b, y - ys) < 2 * b + plus)))
    s[drin(2.4 * LX)] = 4.0
    s[drin(0.0)] = 1.4
    s[drin(0.0) & ~drin(-2.0 * LX) & (y > ys)] = 0.4
    t.setzen(None, "Rusteisen", s)
    q = s.copy()
    for xx in np.arange(0.045, 0.86, 0.127):
        for yy in (0.118, 0.912):
            d = np.hypot(x - xx, y - yy)
            q[np.hypot(x - xx, y - yy + 0.9 * LX) < 0.022] = 0.4
            q[d < 0.016] = 4.4
    t.setzen(None, "Rusteisen", q)
    t.setzen((t.rauschen(5.0, 44) > 0.50) & (y < 0.5) & ~drin(2.4 * LX), "Rost", 0.7 + 0.8 * (t.rauschen(17.0, 4) > 0.1))


def klappenmaler(t):
    eisen(2.2, 0.9)(t)
    s = t.stufe
    for x in (-0.245, 0.145):
        for y in (1.572, 1.738):
            niet(t, s, x, y, 0.013)


def schiebermaler(t):
    eisen(3.6, 0.9)(t)
    griff = (np.abs(t.x + 0.05) < 0.035) & (np.abs(t.y - 1.655) < 0.02)
    t.setzen(griff, "Rusteisen", 0.6)
    t.setzen((np.abs(t.x + 0.05) < 0.035) & (np.abs(t.y - 1.655 - 0.016) < 0.7 * LX), "Rusteisen", 5.4)


def schlossmaler(t):
    """Messingkasten: heller Rand oben links, Schluesselloch gross genug, um es aus 6 m zu lesen."""
    x, y = t.x + 0.09, t.y - 0.80
    s = np.full(t.n, 3.2)
    a = t.rauschen(12.0, 51)
    s += 0.8 * (a > 0.25) - 0.8 * (a < -0.25)
    s[(0.15 - y < 2 * LX) | (x + 0.17 < 1.5 * LX)] = 5.0
    s[(y + 0.15 < 2 * LX) | (0.17 - x < 1.5 * LX)] = 1.4
    s[(np.abs(x) < 0.062) & (np.abs(y + 0.005) < 0.095)] = 2.0
    s[(np.hypot(x, y - 0.030) < 0.034) | ((np.abs(x) < 0.012 + 0.10 * np.clip(0.03 - y, 0, 0.1) * 1.2) & (y < 0.03) & (y > -0.075))] = 0.0
    for sx in (-1, 1):
        r = np.hypot(x - sx * 0.125, y - 0.105)
        s[r < 0.018] = 5.0
    t.setzen(None, "Messing", s)


def maler_holztuer():
    return {"brett": holz(3.7, 0.235, 0.77), "rahm": rahmholz(3.0), "kante": kantenholz(2.2), "eisen": eisen(3.4, 0.46),
            "saeule": saeulenholz(3.3), "griff": eisen(4.8, 0.9, kante=False)}


def maler_eisentuer():
    return {"platte": plattenmaler, "rand": randmaler(), "ekante": eisen(2.0, 0.60, kante=False), "eisen": eisen(3.2, 0.60),
            "klappe": klappenmaler, "schieber": schiebermaler, "griff": eisen(4.0, 0.9, kante=False),
            "esaeule": eisen(2.3, 0.62, kante=False), "balken": eisen(4.2, 0.60), "schloss": schlossmaler,
            "buegel": eisen(4.4, 0.9, kante=False)}


def maler_bosstor():
    return {"brett": holz(1.5, 0.215, 0.90), "randeisen": randmaler_boss, "kante": kantenholz(1.4),
            "ekante": eisen(2.2, 0.62, kante=False), "eisen": eisen(3.6, 0.6), "blech": blechmaler,
            "esaeule": eisen(2.2, 0.62, kante=False), "griff": eisen(4.8, 0.9, kante=False)}
