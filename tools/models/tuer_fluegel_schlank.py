"""Schlanke Tuerfluegel (#1574): hoechstens 400 Dreiecke je Datei (Richtwert der Art Bible), sonst wie tuer_fluegel.py.

Als Koerper bleiben: Blatt mit aufgedoppeltem Rahmen und Bogenkopf, Wendesaeule mit Spitze, Baender, Griffplatte, Klappe,
Sperrbalken und Schloss. Gemalt: Nagelkoepfe, Bandaugen, Lilienenden, Ring des Griffs, Rosette, Saeulenfuss.
Blatt und Rahmen sind ein Koerper (tafel); Beschlaege gehen als ein Koerper durch das Blatt (durch) statt als zwei
aufgesetzte, deren Rueckseite niemand sieht.

Geschlossen scheint kein Licht durch (tuer_messen.py --licht): Die Ecke der Saeule zeigt zum Pfosten, ihre Spitze liegt am Bogen
an (spitze), der Kopf folgt dem Bogen auf LUFT genau, eine Schlagleiste deckt die Mittelfuge."""
import math

import numpy as np

import tuer_fluegel as FL
import tuer_rahmen as RA
import tuer_rahmen_schlank as RS
from tuer_fluegel import LX, NISCHE, P_L, P_N, PF_L
from tuer_werkzeug import PB, bogen_hoehe, darunter, flach, kasten, kopfkurve, profil

LUFT, FUGE, BODEN = 0.0015, 0.004, 0.006


def tafel(n, aussen, innen, tief, hoch, tag, feld, rand, sx=1, daten=0):
    """Blatt mit aufgedoppeltem Rahmen als ein Koerper. aussen, innen: Umrisse [(x, y)] mit gleichem Umlauf und gleichem
    Anfang; dazwischen liegt der Rahmen auf +-hoch, innen die Fuellung auf +-tief. tag: (Rahmen, Fuellung, Kante)."""
    k = n.neu()
    N, M = len(aussen), len(innen)
    um = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(aussen, aussen[1:] + aussen[:1]))
    kreuz = lambda a, b, c: ((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) * um      # noqa: E731
    ring, i, j = [], 0, 0
    while i < N or j < M:
        a, b, c, d = aussen[i % N], aussen[(i + 1) % N], innen[j % M], innen[(j + 1) % M]
        geht_a, geht_i = i < N and kreuz(a, b, c) > 1e-9, j < M and kreuz(a, d, c) > 1e-9
        assert geht_a or geht_i, (i, j)
        if geht_a and (not geht_i or math.dist(b, c) <= math.dist(a, d)):
            ring.append((a, b, c))
            i += 1
        else:
            ring.append((a, d, c))
            j += 1
    w = lambda P, z: [(sx * x, y, z) for x, y in P]           # noqa: E731
    for v in (-1, 1):                                        # hinten zuerst: gemalt wird mit dem Licht der Vorderseite
        for tri in ring:
            n.flaeche(k, w(tri, v * hoch), tag[0], feld, tri, daten)
        n.flaeche(k, w(innen, v * tief), tag[1], feld, innen, daten)
        for a, b in zip(innen, innen[1:] + innen[:1]):
            n.flaeche(k, w([a, b], v * hoch) + w([b, a], v * tief), tag[2], flach(*rand), None, daten)
    for a, b in zip(aussen, aussen[1:] + aussen[:1]):
        ax = 1 if abs(b[1] - a[1]) > abs(b[0] - a[0]) else 0
        n.flaeche(k, w([a, b], -hoch) + w([b, a], hoch), tag[2], "kante",
                  [(a[ax], 0), (b[ax], 0), (b[ax], 2 * hoch), (a[ax], 2 * hoch)], daten)


def durch(n, umriss, z, tag, feld, seite, sx=1, daten=0):
    """Beschlag als ein Koerper durch das Blatt, auf beiden Seiten z weit vorn."""
    profil(n, umriss, -z, z, tag, feld, flach(*seite), sx=sx, daten=daten)


def stufen_einzel(art):
    innen, S = bogen_hoehe(RA.XC, RA.R_IN, 2.0, 0.875), RS.TIEF
    if art == "spitz":
        return [(0, S, innen), (S, P_N, lambda x: np.where(x < NISCHE, RA.STURZ, 0)), (P_N, 1.0, innen)]
    schulter = lambda x: np.where(x <= 0.75, 3.3125, np.where(x <= 0.875, 2.5625, 0))   # noqa: E731
    return [(0, S, innen), (S, P_L, lambda x: np.where(x < NISCHE, RA.STURZ, 0)), (P_L, 1.0, schulter)]


def kopf(px, laenge, stufen, dicke, winkel, stellen):
    d, h = kopfkurve(px, laenge, stufen, dicke, winkel, LUFT, 0.002)
    return [(a, float(y)) for a, y in zip(stellen, darunter(d, h, stellen))]


def auf(kurve, d):
    return float(np.interp(d, [p[0] for p in kurve], [p[1] for p in kurve]))


def saeule(n, px, r, bogen, tag, sx=1):
    """Wendesaeule (Sechseck, eine Ecke zeigt zum Pfosten); die Spitze liegt mit LUFT an den geraden Stuecken des Bogens [(x, y)] an."""
    P = [(x - px - LUFT, y) for x, y in bogen]
    spitze = []
    for (a, ya), (b, yb) in zip(P, P[1:]):
        for ziel in (r, 0.0):
            if a > ziel >= b:
                spitze.append((ziel, ya + (yb - ya) * (a - ziel) / (a - b)))
        if 0 < b < r:
            spitze.append((b, yb))
    vorher = len(n.flaechen)
    n.drehkoerper([(0, 0.0), (r, 0.0)] + sorted(spitze, key=lambda q: q[1]), 6, PB.lage(px, 0, 0), tag, "saeule", start=0, r_ref=0.06)
    if sx < 0:                                               # gespiegelt an die andere Achse
        for f in n.flaechen[vorher:]:
            for p in f["pts"]:
                p.x = -p.x


def schlagleiste(n, hoch, oben, tag, kante):
    """Deckt auf beiden Seiten die Mittelfuge; sitzt an leaf_a, ueber leaf_b mit Abstand, damit beide frei schwenken."""
    for v in (-1, 1):
        k = n.neu()
        Q = [(0.028, hoch - 0.012), (0.028, hoch + 0.018), (-0.012, hoch + 0.018), (-0.012, hoch + 0.010)]
        P = [[(x, y, v * z) for x, z in Q] for y in (0.012, oben)]
        for i in range(4):
            j = (i + 1) % 4
            u = [(Q[i][0], 0.012), (Q[j][0], 0.012), (Q[j][0], oben), (Q[i][0], oben)]
            n.flaeche(k, [P[0][i], P[0][j], P[1][j], P[1][i]], tag, "leiste" if i == 1 else flach(*kante), u if i == 1 else None, 1)
        for R in P:
            n.flaeche(k, R, tag, flach(*kante), None, 1)


def zwickel(n, px, umriss, tag, kante, sx=1):
    """Duennes Blech in der Kerbe zwischen Saeulenspitze und Blatt: Es kommt beim Schwenk hoeher als das dicke Blatt."""
    profil(n, [(px - d, y) for d, y in umriss], -0.010, 0.010, tag, flach(*kante), flach(*kante), sx=sx)


def griffplatte(x, y):
    """Umriss der Griffplatte (Rosette oben, Ring darunter); der Ring ist gemalt, siehe maler_griff."""
    return [(x + a, y + b) for a, b in ((-0.042, 0.075), (-0.080, 0.0), (-0.042, -0.095), (0.042, -0.095), (0.080, 0.0), (0.042, 0.075))]


def zungenband(px, y, lang, h0, h1):
    return [(px - d, y + v) for d, v in ((0.04, h0), (lang, h1), (lang + 0.10, 0.0), (lang, -h1), (0.04, -h0))]


# ============================================================================================================== Holztuer
H_LANG, B_LANG = 0.47, 0.56


def holztuer(n):
    px, r = 0.77, 0.103
    frei = px - FUGE
    kurve = kopf(px, frei, stufen_einzel("spitz"), 0.070, 90, (0.078, 0.134, 0.311, 0.525, frei))
    W = lambda d, y: (px - d, y)                              # noqa: E731
    aussen = [W(0.078, BODEN), W(frei, BODEN)] + [W(*p) for p in kurve[::-1]]
    innen = [W(0.09, 0.19), W(0.665, 0.19), W(0.665, auf(kurve, 0.665) - 0.10)] + \
            [W(d, auf(kurve, d) - (0.115 + 0.09 * max(0.6 - d, 0))) for d in (0.525, 0.311, 0.09)]
    for s, name in ((-1, "leaf_b"), (1, "leaf_a")):
        n.gruppe(name, (s * px, 0, 0))
        dat = 1 if s > 0 else 2
        tafel(n, aussen, innen, 0.045, 0.070, ("rahm", "brett", "kante"), "blatt" + name, ("Altholz", 1), s, dat)
        for y in FL.BANDHOEHEN:
            durch(n, zungenband(px, y, H_LANG, 0.055, 0.036), 0.082, "eisen", "band", ("Rusteisen", 1), s)
        saeule(n, px, r, RA.bogen(RA.R_IN), "saeule", s)
        zwickel(n, px, [(0, 2.500), (0.086, 2.25), (0.086, 2.500)], "kante", ("Altholz", 2), s)
        durch(n, griffplatte(0.112, 1.36), 0.090, "griff", "griff", ("Rusteisen", 1), s)
        if s > 0:
            schlagleiste(n, 0.070, auf(kurve, px - 0.028) - 0.012, "leiste", ("Altholz", 1))


# ============================================================================================================== Eisentuer
def eisentuer(n):
    px, rand, r = 0.73, -0.862, 0.118
    lang = px - rand
    kurve = kopf(px, lang, stufen_einzel("schulter"), 0.075, 80,
                 (0.078, 0.110, 0.271, 0.485, 0.73, 0.975, 1.189, 1.366, 1.497, 1.578, lang))
    n.gruppe("leaf", (px, 0, 0))
    W = lambda d, y: (px - d, y)                              # noqa: E731

    def ein(d, h, w=0.124):
        q = np.array((d, h))
        v = np.array((0.71, 1.7)) - q
        q = q + v / np.linalg.norm(v) * w
        return float(q[0]), float(q[1])
    aussen = [W(0.078, BODEN), W(lang, BODEN)] + [W(*p) for p in kurve[::-1]]
    innen = [W(0.225, 0.312), W(lang - 0.125, 0.312), W(lang - 0.125, 2.0)] + \
            [W(*ein(d, h)) for d, h in kurve[::-1] if 0.25 < d < 1.5] + [W(0.225, 2.66)]
    tafel(n, aussen, innen, 0.050, 0.075, ("rand", "platte", "ekante"), "blatt", ("Rusteisen", 1))
    for y in (0.58, 1.30, 1.98):
        durch(n, [W(0.04, y - 0.055), W(lang - 0.05, y - 0.045), W(lang - 0.05, y + 0.045), W(0.04, y + 0.055)], 0.092, "eisen",
              "band", ("Rusteisen", 1))
    durch(n, kasten(-0.27, 0.17, 1.545, 1.765), 0.078, "klappe", "klappe", ("Rusteisen", 1))
    durch(n, kasten(-0.19, 0.09, 1.585, 1.725), 0.098, "schieber", "schieber", ("Rusteisen", 1))
    durch(n, griffplatte(-0.70, 1.03), 0.092, "griff", "griff", ("Rusteisen", 1))
    # Dichtleiste an der Saeule: deckt den Spalt zum Pfosten und bleibt beim Schwenk im Kreis bis zu ihm
    profil(n, kasten(px + 0.09, PF_L - LUFT, 0.012, 1.99), -0.015, 0.015, "esaeule", flach("Rusteisen", 2), flach("Rusteisen", 1))
    saeule(n, px, r, RA.bogen(RA.R_IN), "esaeule")
    zwickel(n, px, [(0, 2.594), (0.086, 2.35), (0.086, 2.594)], "ekante", ("Rusteisen", 2))
    schloss(n)


def schloss(n):
    n.gruppe("lock", (-0.05, 1.0, 0))
    durch(n, kasten(-0.80, 0.58, 0.985, 1.115), 0.128, "balken", "balken", ("Rusteisen", 1))
    for x in (-0.60, 0.40):
        durch(n, kasten(x - 0.045, x + 0.045, 0.93, 1.17), 0.150, "eisen", "kloben", ("Rusteisen", 1))
    cx, cy, b, h, a = -0.09, 0.80, 0.17, 0.15, 0.115
    durch(n, [(cx - b, cy + h), (cx - b, cy - h * 0.55), (cx - b * 0.62, cy - h), (cx + b * 0.62, cy - h), (cx + b, cy - h * 0.55),
              (cx + b, cy + h)], 0.190, "schloss", "schloss", ("Messing", 1))
    durch(n, [(cx - a, cy + h), (cx - a, 1.13), (cx - a * 0.6, 1.21), (cx + a * 0.6, 1.21), (cx + a, 1.13), (cx + a, cy + h),
              (cx + a - 0.05, cy + h), (cx + a - 0.05, 1.12), (cx + a * 0.45, 1.16), (cx - a * 0.45, 1.16), (cx - a + 0.05, 1.12),
              (cx - a + 0.05, cy + h)], 0.170, "buegel", "buegel", ("Rusteisen", 2))


# ============================================================================================================== Bosstor
B_BAENDER = (1.18, 1.98, 2.78)


def stufen_boss():
    """Die Schraege des Portals in Scheiben von 1 cm, je mit dem engeren Umriss."""
    A, I = np.array(RA.bogen(RS.B_AUSSEN, RS.N_BOSS, RA.B_XC, RA.B_ANSATZ)), np.array(RS.innenbogen())

    def hoehe(P):
        X, Y = P[::-1, 0], P[::-1, 1]
        return lambda x: np.where(np.abs(x) <= X[-1], np.interp(np.abs(x), X, Y), 0.0)
    n = int(round(RS.B_RUECK / 0.01))
    return [(i * 0.01, (i + 1) * 0.01, hoehe(I + (A - I) * i / n)) for i in range(n)] + [(RS.B_RUECK, 1.0, hoehe(A))]


def bosstor(n):
    px, r = 0.90, 0.084
    frei = px - FUGE
    kurve = kopf(px, frei, stufen_boss(), 0.068, 90, (0.070, 0.167, 0.369, 0.621, frei))
    W = lambda d, y: (px - d, y)                              # noqa: E731
    aussen = [W(0.070, BODEN), W(frei, BODEN)] + [W(*p) for p in kurve[::-1]]
    oben = lambda d: auf(kurve, d) - (0.12 + 0.10 * (frei - d))      # noqa: E731
    innen = [W(0.08, 0.95), W(frei - 0.10, 0.95), W(frei - 0.10, oben(frei - 0.10))] + [W(d, oben(d)) for d in (0.621, 0.369, 0.08)]
    for s, name in ((-1, "leaf_b"), (1, "leaf_a")):
        n.gruppe(name, (s * px, 0, 0))
        dat = 1 if s > 0 else 2
        tafel(n, aussen, innen, 0.045, 0.068, ("randeisen", "brett", "ekante"), "blatt" + name, ("Rusteisen", 1), s, dat)
        for y in B_BAENDER:
            durch(n, zungenband(px, y, B_LANG, 0.060, 0.036), 0.082, "eisen", "band", ("Rusteisen", 1), s)
        saeule(n, px, r, RS.innenbogen(), "esaeule", s)
        zwickel(n, px, [(0.01, 3.836), (0.078, 3.60), (0.078, 4.100), (0.03, 3.976)], "ekante", ("Rusteisen", 2), s)
        durch(n, griffplatte(0.110, 1.46), 0.090, "griff", "griff", ("Rusteisen", 1), s)
        if s > 0:
            schlagleiste(n, 0.068, auf(kurve, px - 0.028) - 0.035, "leiste", ("Rusteisen", 1))


# ================================================================================================================= Maler
def lilien(maler, px, hoehen, lang, h1):
    """Gemalte Lilienblaetter am Ende der Baender, auf der Fuellung."""
    def fn(t):
        maler(t)
        d = px - np.abs(t.x)
        for y in hoehen:
            v = np.abs(t.y - y)
            blatt = (np.abs(d - lang - 0.030) + 0.55 * np.abs(v - h1 - 0.012) < 0.036) & (v < h1 + 0.052)
            t.setzen(blatt & (t.y > y), "Rusteisen", 4.2)
            t.setzen(blatt & (t.y <= y), "Rusteisen", 2.2)
    return fn


def naegel(maler, px):
    """Gemalte spitze Nagelkoepfe des Bosstors: Raute, oben hell, unten dunkel, darunter ein Schatten."""
    def fn(t):
        maler(t)
        for y in (1.58, 2.38, 3.18):
            for d in (0.25, 0.45, 0.65):
                a, b = px - np.abs(t.x) - d, t.y - y
                t.setzen(np.abs(a) + np.abs(b + 0.022) < 0.040, "Altholz", 0.0)
                raute = np.abs(a) + np.abs(b) < 0.038
                t.setzen(raute, "Rusteisen", 2.0)
                t.setzen(raute & (b > 0), "Rusteisen", 4.8)
                t.setzen(raute & (b > 0.012) & (a > -0.012) & (a < 0.012), "Rusteisen", 6.0)
    return fn


def saeule_mit_augen(maler, hoehen, h, metall=False):
    """Bandaugen und Fuss auf die Wendesaeule gemalt."""
    def fn(t):
        maler(t)
        for y in hoehen:
            v = t.y - y
            t.setzen(np.abs(v) < h + LX, "Rusteisen", 0.4)
            auge = np.abs(v) < h
            t.setzen(auge, "Rusteisen", 3.4)
            t.setzen(auge & (v > h - 1.3 * LX), "Rusteisen", 5.0)
            t.setzen(auge & (v < -h + 1.3 * LX), "Rusteisen", 1.6)
        reihe = "Rusteisen" if metall else "Altholz"
        t.setzen((t.y > 0.10) & (t.y < 0.10 + 1.4 * LX), reihe, 0.4)
    return fn


def maler_griff(x0, y0):
    """Griffplatte: dunkles Blech, oben die Rosette, darunter der haengende Ring."""
    def fn(t):
        x, y = np.abs(t.x) - x0 if x0 > 0 else t.x - x0, t.y - y0
        t.setzen(None, "Rusteisen", 1.6 + 0.6 * (t.rauschen(13.0, 2) > 0.3))
        r = np.hypot(x, y + 0.022)
        t.setzen(np.abs(r - 0.048) < 0.022, "Rusteisen", 0.2)
        t.setzen(np.abs(r - 0.050) < 0.013, "Rusteisen", np.where(y > -0.022, 5.6, 4.4))
        q = np.hypot(x, y - 0.040)
        t.setzen(q < 0.030, "Rusteisen", 0.4)
        t.setzen(q < 0.023, "Rusteisen", 4.2)
        t.setzen(np.hypot(x + 0.006, y - 0.047) < 0.010, "Rusteisen", 6.0)
    return fn


def rand_und_blech(t):
    """Rahmen des Bosstors: oben Randeisen, unten das Sockelblech."""
    FL.randmaler_boss(t)
    reihe, stufe = t.reihe.copy(), t.stufe.copy()
    FL.blechmaler(t)
    oben = t.y > 0.95
    t.reihe[oben], t.stufe[oben] = reihe[oben], stufe[oben]
    t.setzen(np.abs(t.y - 0.95) < 0.8 * LX, "Rusteisen", 0.2)


def leiste(reihe, stufe):
    def fn(t):
        s = np.full(t.n, float(stufe)) + 0.7 * (t.rauschen(9.0, 5) > 0.3)
        s[(t.u > 0.028 - 1.3 * LX)] += 1.0
        t.setzen(None, reihe, s)
    return fn


def maler_holztuer():
    m = FL.maler_holztuer()
    m["brett"] = lilien(m["brett"], 0.77, FL.BANDHOEHEN, H_LANG, 0.036)
    m["saeule"] = saeule_mit_augen(m["saeule"], FL.BANDHOEHEN, 0.060)
    m.update(griff=maler_griff(0.112, 1.36), leiste=leiste("Altholz", 3.4))
    return m


def maler_eisentuer():
    m = FL.maler_eisentuer()
    m["esaeule"] = saeule_mit_augen(m["esaeule"], (0.58, 1.30, 1.95), 0.060, True)
    m["griff"] = maler_griff(-0.70, 1.03)
    return m


def maler_bosstor():
    m = FL.maler_bosstor()
    m["brett"] = lilien(naegel(m["brett"], 0.90), 0.90, B_BAENDER, B_LANG, 0.036)
    m["esaeule"] = saeule_mit_augen(m["esaeule"], B_BAENDER, 0.070, True)
    m.update(randeisen=rand_und_blech, griff=maler_griff(0.110, 1.46), leiste=leiste("Rusteisen", 3.0))
    return m
