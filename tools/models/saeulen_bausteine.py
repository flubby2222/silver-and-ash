"""Formen fuer die Saeulen und Wandstuetzen aus Issue #1522 auf dem Bausatz `bauteil_kit`: gedrungene Saeule, eckiger Pfeiler,
Buendelpfeiler-Stumpf und zwei Konsolen. Anschluesse wie die Saeulen aus #1401 (gewoelbe_bausteine): Kaempfer 3,0 m im
6-m-Raum, 5,0 m im 8-m-Raum; jeder Rippenfuss steht innerhalb eines Kreises von 0,5 m um die Achse.

Ursprung: Saeulen und Pfeiler auf dem Boden in der Achse; Konsolen an der Wand (z = 0) mit der Oberkante auf y = 0
(Kaempferebene, wie das Gewoelbefeld), Zimmer nach +z. Wird importiert, erzeugt selbst nichts.
"""

import math

import numpy as np

import bauteil_kit as kit
import gewoelbe_bausteine as gb
from bauteil_kit import Stueck

S = 1 / 16
EIN = S / 2
R, RK = gb.R, gb.RK


# --- Muster -----------------------------------------------------------------------------------------------------------

def _laengs(P, N):
    """Koordinate quer ueber eine stehende Flaeche: z auf den Seiten, x vorn und hinten."""
    return np.where(np.abs(N[..., 0]) > np.abs(N[..., 2]), P[..., 2], P[..., 0])


def _schild(U, V, P, N, d):
    """Schild des Wuerfelkapitells: halbrunde Scheibe, die von der Deckplatte haengt, mit dunkler Rille und hellem Rand darunter."""
    a = np.abs(_laengs(P, N))
    oben = 2.75
    r = np.hypot(a, (oben - P[..., 1]) * 1.25)
    s = 10 + kit.flecken(U, V, d, 131)
    s = np.where(r < 0.47, 12 + kit.flecken(U, V, d, 132), s)
    s = np.where((r >= 0.47) & (r < 0.47 + 2.2 / d), 4, s)
    s = np.where((r >= 0.47 + 2.2 / d) & (r < 0.47 + 3.4 / d), 13, s)
    return np.where(np.abs(N[..., 1]) > 0.6, 11, s)


def _blende(hoehe):
    """Spitzbogenblende auf den vier geraden Seiten eines Pfeilers: vertiefte Flaeche mit Schattenkante oben, Licht unten."""
    def muster(U, V, P, N, d):
        s = gb_mauer(U, V, d)
        gerade = (np.abs(N[..., 0]) > 0.95) | (np.abs(N[..., 2]) > 0.95)
        a = np.abs(_laengs(P, N))
        y = P[..., 1]
        w, fuss, kaempfer = 0.125, 1.0, hoehe - 1.25
        r = np.hypot(a + w, np.maximum(y - kaempfer, 0))
        drin = (y >= fuss) & (np.where(y <= kaempfer, a < w, r < 2 * w))
        rand = 1.6 / d
        kante = drin & ~((y >= fuss + rand) & np.where(y <= kaempfer, a < w - rand, r < 2 * w - rand))
        flach = 6 + kit.flecken(U, V, d, 142)                       # glatt ausgehauen, ohne Fugen
        s = np.where(gerade & drin, flach, s)
        s = np.where(gerade & kante, 3, s)
        return np.where(gerade & kante & (y < fuss + rand), 13, s)
    return muster


def gb_mauer(U, V, d):
    return kit.mauer(U, V, d, 9, lage=0.5, laenge=0.75, fuge=-6, samen=141)


kit.ARTEN.update({
    "schild": ("Stein", 2, 14, 4.0, 2, _schild),
    "blende_3": ("Stein", 2, 14, 4.0, 2, _blende(3.0)),
    "blende_5": ("Stein", 2, 14, 4.0, 2, _blende(5.0)),
    "bruch": ("Stein", 7, 14, 2.0, 2, lambda U, V, P, N, d: 12 + kit.flecken(U, V, d, 151) - (kit.zufall(np.floor(U * d / 5), np.floor(V * d / 4), samen=152) > 0.72) * 2),
    "hoehle": ("Stein", 1, 3, 1.0, 0, lambda U, V, P, N, d: 0 * U + 2),
    "kopf": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: 10 + kit.flecken(U, V, d, 161)),
    "zahn": ("Stein", 9, 14, 1.0, 1, lambda U, V, P, N, d: 0 * U + 13),
})


# --- Bausteine --------------------------------------------------------------------------------------------------------

def _ring(r, y, n=12, ph=0.0):
    return [(r * math.cos(ph + k * 2 * math.pi / n), y, r * math.sin(ph + k * 2 * math.pi / n)) for k in range(n)]


def _quad(h, y):
    return [(-h, y, -h), (h, y, -h), (h, y, h), (-h, y, h)]


def _mantel(st, ringe, art, deckel, teile, insel, v):
    """Wie Stueck.ringe, aber jede Flaeche eben abgewickelt: u laeuft quer ueber die Flaeche von ihrer Mitte aus. Auf schraegen,
    trapezfoermigen Flaechen (Fasen, Schraegen, Kelch) bleiben Stossfugen so gerade, statt als Zickzack wie ein Riss zu wirken."""
    st.koerper()
    ringe = [[np.array(p, float) for p in r] for r in ringe]
    n = len(ringe[0])
    je = n // teile
    breit = [max(float(np.linalg.norm(r[(j + 1) % n] - r[j])) for r in ringe) for j in range(je)]
    mitte_u = [sum(breit[:j]) + breit[j] / 2 + 0.05 * j for j in range(je)]
    for i in range(len(ringe) - 1):
        a, b = ringe[i], ringe[i + 1]
        for j in range(n):
            k = (j + 1) % n
            quer = (a[k] - a[j]) + (b[k] - b[j])
            quer[1] = 0.0
            quer /= np.linalg.norm(quer)
            c = (a[j] + a[k] + b[j] + b[k]) / 4
            ecken = [a[j], a[k], b[k], b[j]]
            uv = [(mitte_u[j % je] + float((p - c) @ quer), v[i] if m < 2 else v[i + 1]) for m, p in enumerate(ecken)]
            st.f(ecken, art, uv=uv, insel=insel)
    for e, r in ((deckel[0], ringe[0]), (deckel[1], ringe[-1])):
        st.f(r, e)


def _stumpf_quad(st, stufen, art, deckel=("verdeckt", "glatt"), teile=4, insel="mantel"):
    """Quadratischer Koerper aus Stufen (halbe Breite, y)."""
    _mantel(st, [_quad(h, y) for h, y in stufen], art, deckel, teile, insel, [y for _, y in stufen])


def saeule_gedrungen():
    """Krypta-Saeule, 3,0 m: quadratische Plinthe mit Eckzehen, Wulst, dicker Schaft, Halsring, Wuerfelkapitell mit Schild,
    Deckplatte. Trefferkoerper: Quadrat 1,25 x 1,25 (Plinthe und Deckplatte), Schaft 1,125 Durchmesser."""
    st = Stueck("saeule_gedrungen_3")
    h, c = 0.625, S
    _stumpf_quad(st, [(h, 0.0), (h, 0.25 - c), (h - c, 0.25)], "platte", teile=4, insel="plinthe")
    prof = [(0.5625, 0.25 - EIN), (h - S / 2, 0.3125), (0.5625, 0.375), (0.5625, 0.4375)]
    st.ringe([_ring(r, y) for r, y in prof], "glatt", deckel=("verdeckt", "verdeckt"), teile=4, v=[y for _, y in prof], insel="wulst")
    for sx in (-1, 1):                                                    # Eckzehen: kleine Keile von der Ecke zur Wulst
        for sz in (-1, 1):
            def p(a, b, y, sx=sx, sz=sz):
                return (sx * a, y, sz * b)
            unten = [p(0.34, 0.46, 0.25 - EIN), p(0.55, 0.55, 0.25 - EIN), p(0.46, 0.34, 0.25 - EIN), p(0.34, 0.34, 0.25 - EIN)]
            oben = [p(0.36, 0.40, 0.40), p(0.41, 0.41, 0.40), p(0.40, 0.36, 0.40), p(0.33, 0.33, 0.40)]
            st.ringe([unten, oben], "glatt", deckel=("verdeckt", "glatt"), teile=1, insel="zehe")
    st.ringe([_ring(0.5625, y) for y in (0.4375 - EIN, 1.25, 2.0 + EIN)], "trommel", teile=2,
             v=[0.4375, 1.25, 2.0625], insel="schaft")
    prof = [(0.53125, 2.0), (0.59375, 2.0625), (0.59375, 2.125), (0.53125, 2.1875)]
    st.ringe([_ring(r, y) for r, y in prof], "glatt", deckel=("glatt", "verdeckt"), teile=4, v=[y for _, y in prof], insel="hals")
    n, halb = 16, 0.625

    def kapitell(y, t):
        out = []
        for k in range(n):
            a = 2 * math.pi * k / n
            c_, s_ = math.cos(a), math.sin(a)
            f = halb / max(abs(c_), abs(s_))
            r = 0.53125
            out.append((c_ * (r + (f - r) * t), y, s_ * (r + (f - r) * t)))
        return out
    stufen = [(2.125, 0.0), (2.25, 0.45), (2.375, 0.82), (2.5, 1.0), (2.75, 1.0)]
    _mantel(st, [kapitell(y, t) for y, t in stufen], "schild", ("verdeckt", "verdeckt"), 4, "kapitell", [y for y, _ in stufen])
    _stumpf_quad(st, [(halb - S, 2.75 - EIN), (halb, 2.8125), (halb, 2.9375), (halb - S, 3.0)], "glatt",
                 deckel=("glatt", "glatt"), insel="platte")
    return st


def pfeiler_eckig(h):
    """Eckiger Pfeiler: Quadratsockel mit Schraege, Schaft 0,75 mit breiten Fasen, die oben und unten spitz auslaufen,
    Spitzbogenblenden auf den vier Seiten, Kaempfergesims mit Platte 1,0 x 1,0. Trefferkoerper: Quadrat 1,0 x 1,0."""
    st = Stueck("pfeiler_eckig_%g" % h)

    def achtkant(c, y, halb=0.375):
        i = halb - c
        return [(halb, y, i), (i, y, halb), (-i, y, halb), (-halb, y, i), (-halb, y, -i), (-i, y, -halb), (i, y, -halb), (halb, y, -i)]

    _stumpf_quad(st, [(0.5, 0.0), (0.5, 0.3125), (0.46875, 0.375), (0.4375, 0.4375), (0.375, 0.5)], "platte", deckel=("verdeckt", "glatt"),
                 insel="sockel")
    stufen = [(S / 4, 0.5 - EIN), (S / 4, 0.625), (0.125, 0.875), (0.125, h - 0.875), (S / 4, h - 0.625), (S / 4, h - 0.4375 + EIN)]
    _mantel(st, [achtkant(c, y) for c, y in stufen], "blende_%g" % h, ("verdeckt", "verdeckt"), 4, "schaft", [y for _, y in stufen])
    _stumpf_quad(st, [(0.375, h - 0.4375), (0.4375, h - 0.375), (0.40625, h - 0.3125), (0.40625, h - 0.25), (0.5, h - 0.1875),
                      (0.5, h - S), (0.5 - S, h)], "glatt", deckel=("glatt", "glatt"), insel="kaempfer")
    return st


# --- Buendelpfeiler-Stumpf --------------------------------------------------------------------------------------------

def _bruchsaeule(st, umriss, unten, hoehen, spitze, art, insel):
    """Stehender Koerper mit schraegem, gezacktem Bruch oben: umriss = (x, z) je Ecke, hoehen je Ecke, spitze = y der Mitte."""
    st.koerper()
    n = len(umriss)
    a = [(x, unten, z) for x, z in umriss]
    b = [(x, y, z) for (x, z), y in zip(umriss, hoehen)]
    mx, mz = sum(x for x, _ in umriss) / n, sum(z for _, z in umriss) / n
    m = (mx, spitze, mz)
    weg = 0.0
    for i in range(n):
        j = (i + 1) % n
        lang = math.dist(umriss[i], umriss[j])
        st.f([a[i], a[j], b[j], b[i]], art, uv=[(weg, unten), (weg + lang, unten), (weg + lang, b[j][1]), (weg, b[i][1])], insel=insel)
        weg += lang
        st.f([b[i], b[j], m], "bruch")
    st.f(a, "verdeckt")


def stumpf_buendel():
    """Rest eines Buendelpfeilers: derselbe Sockel wie die Saeule aus #1401, acht Dienste in verschiedener Hoehe abgebrochen,
    Schutt am Fuss. Traegt nichts: nur im Inneren eines Feldes stellen, nie an eine Feldecke. Hoehe 1,9 m."""
    st = Stueck("stumpf_buendel")
    st.ringe([gb.achteck(RK, 0, True), gb.achteck(RK, 0.3125, True), gb.achteck(RK - S, 0.375, True), gb.achteck(RK - S, 0.5, True)],
             "glatt", deckel=("verdeckt", "glatt"), teile=4, insel="sockel")

    def dreh(w, a, b):
        return (a * math.cos(w) - b * math.sin(w), a * math.sin(w) + b * math.cos(w))

    kern = [dreh(math.pi / 8 + k * math.pi / 4, 0.25, 0.0) for k in range(8)]
    _bruchsaeule(st, kern, 0.5 - EIN, [1.0, 0.875, 0.9375, 1.125, 1.25, 1.0625, 0.8125, 0.9375], 1.1875, "trommel", "kern")
    stark = {0: [1.875, 1.8125, 1.625, 1.6875], 1: [1.25, 1.4375, 1.375, 1.1875], 2: [0.875, 0.8125, 1.0, 1.0625], 3: [1.5625, 1.625, 1.3125, 1.25]}
    schmal = {0: [1.0625, 1.1875, 0.9375], 1: [1.5, 1.625, 1.4375], 2: [0.8125, 0.875, 0.75], 3: [1.0, 1.125, 1.0625]}
    for q in range(4):
        w = q * math.pi / 2
        u = [dreh(w, a, b) for a, b in ((0.2, -0.14), (0.4175, -0.075), (0.4175, 0.075), (0.2, 0.14))]
        h = stark[q]
        _bruchsaeule(st, u, 0.5 - EIN, h, sum(h) / 4 + 0.09, "trommel", "stark%d" % q)
        w2 = w + math.pi / 4
        u = [dreh(w2, a, b) for a, b in ((0.2, -0.075), (0.42, 0.0), (0.2, 0.075))]
        h = schmal[q]
        _bruchsaeule(st, u, 0.5 - EIN, h, sum(h) / 3 + 0.0625, "trommel", "schmal%d" % q)
    _trumm(st, (0.62, 0.0, 0.22), 30, 0.34, 0.16, 0.13)
    _trumm(st, (0.20, 0.0, 0.66), 115, 0.22, 0.20, 0.17)
    _trumm(st, (-0.60, 0.0, -0.34), 70, 0.30, 0.13, 0.11)
    _trumm(st, (-0.40, 0.5, 0.20), 10, 0.20, 0.14, 0.12)                    # liegt auf dem Sockel
    _trumm(st, (0.05, 0.0, -0.66), 8, 0.74, 0.17, 0.15)                      # umgestuerzter Dienst
    return st


def _trumm(st, ort, grad, lang, breit, hoch):
    """Liegendes Bruchstueck: unregelmaessiger Keil mit flacher Unterseite auf y = ort[1]."""
    w = math.radians(grad)
    c, s = math.cos(w), math.sin(w)

    def p(a, b, y):
        return (ort[0] + a * c - b * s, ort[1] + y - (EIN if y == 0 and ort[1] > 0 else 0), ort[2] + a * s + b * c)

    a, b = lang / 2, breit / 2
    unten = [p(-a, -b, 0), p(a * 0.8, -b * 0.9, 0), p(a, b * 0.7, 0), p(-a * 0.7, b, 0)]
    oben = [p(-a * 0.8, -b * 0.6, hoch * 0.8), p(a * 0.55, -b * 0.55, hoch), p(a * 0.7, b * 0.45, hoch * 0.6), p(-a * 0.5, b * 0.7, hoch)]
    st.ringe([unten, oben], "bruch", deckel=("verdeckt", "bruch"), teile=1, umfang=0, insel=("trumm", round(lang, 2)))


# --- Konsolen ---------------------------------------------------------------------------------------------------------

def _halb(r, y, hinten=-0.125):
    """Sieben Punkte des Halbkreises vor der Wand, zwei hinten im Mauerwerk."""
    return [(r * math.cos(k * math.pi / 6), y, r * math.sin(k * math.pi / 6)) for k in range(7)] + [(-r, y, hinten), (r, y, hinten)]


def _halbkoerper(st, stufen, art, insel, deckel=("verdeckt", "verdeckt")):
    """stufen: (r, y) von unten nach oben; r = Halbmesser des Halbkreises um die Wandlinie."""
    st.ringe([_halb(r, y) for r, y in stufen], art, deckel=deckel, v=[y for _, y in stufen], umfang=len(stufen) - 1,
             insel=insel, innen=(6, 7, 8))


def konsole_kelch():
    """Kelchkonsole: obere Haelfte = Kapitell der angenommenen Saeule (Radius 0,4375 / 0,5), darunter laeuft der Kelch zu
    einem Knauf zusammen, drei Knospen wie am Buendelpfeiler. Traegt einen Rippenfuss an der Wand."""
    st = Stueck("konsole_kelch")
    kap = [(0.5, -0.5), (0.5, -0.4375), (0.4375, -0.375), (0.5, -0.3125), (0.4375, -0.25), (0.5, -0.1875), (0.5, -0.0625), (0.4375, 0.0)]
    # Abstufung wie profil(): Platte, Kehle, Wulst, Platte
    _halbkoerper(st, [(RK, -0.375 - EIN), (RK, -0.3125), (R, -0.25), (R, -0.1875), (RK, -0.125), (RK, 0.0)],
                 "glatt", "platte", deckel=("glatt", "glatt"))
    _halbkoerper(st, [(0.0625, -1.125), (0.125, -1.0625), (0.09375, -1.0), (0.15625, -0.9375), (0.25, -0.75), (0.34375, -0.5625),
                      (0.4375, -0.375)], "glatt", "kelch", deckel=("glatt", "verdeckt"))
    for grad in (30, 90, 150):
        w = math.radians(grad)
        c, s = math.cos(w), math.sin(w)

        def p(a, b, y, c=c, s=s):
            return (a * c - b * s, y, a * s + b * c)
        st.ringe([[p(0.26, -0.03, -0.75), p(0.32, -0.03, -0.75), p(0.32, 0.03, -0.75), p(0.26, 0.03, -0.75)],
                  [p(0.30, -0.075, -0.5625), p(0.45, -0.075, -0.5625), p(0.45, 0.075, -0.5625), p(0.30, 0.075, -0.5625)],
                  [p(0.33, -0.05, -0.4375), p(0.40, -0.05, -0.4375), p(0.40, 0.05, -0.4375), p(0.33, 0.05, -0.4375)]],
                 "glatt", insel="knospe", teile=1, umfang=1, deckel=("glatt", "glatt"))
    return st


def konsole_neidkopf():
    """Neidkopf-Konsole: Deckplatte wie oben, darunter ein fauchender Daemonenkopf mit spitzen Ohren (Unheilabwehr, eigener
    Entwurf). Traegt wie die Kelchkonsole."""
    st = Stueck("konsole_neidkopf")
    _halbkoerper(st, [(RK - S, -0.3125), (RK, -0.25), (R, -0.1875), (RK, -0.125), (RK, 0.0)], "glatt", "platte",
                 deckel=("glatt", "glatt"))

    def schnitt(b, t, y):
        return [(-b, y, -0.125), (-b, y, t * 0.55), (-b * 0.55, y, t), (b * 0.55, y, t), (b, y, t * 0.55), (b, y, -0.125)]

    stufen = [(0.11, 0.22, -0.875), (0.17, 0.30, -0.75), (0.25, 0.34, -0.625), (0.27, 0.30, -0.4375), (0.21, 0.28, -0.3125 + EIN)]
    st.ringe([schnitt(b, t, y) for b, t, y in stufen], "kopf", deckel=("kopf", "verdeckt"), v=[y for _, _, y in stufen],
             umfang=3, insel="schaedel", innen=(5,))
    for s in (-1, 1):
        # Brauenwulst, zur Mitte gesenkt (zornig)
        st.prisma([(s * 0.03, -0.53, 0.36), (s * 0.20, -0.47, 0.34), (s * 0.20, -0.425, 0.34), (s * 0.03, -0.485, 0.36)],
                  (0, 0, -0.08), "kopf", insel="braue")
        # Augenhoehle und Auge
        st.quader((min(s * 0.055, s * 0.175), -0.585, 0.26), (max(s * 0.055, s * 0.175), -0.515, 0.348), "hoehle", insel="auge")
        st.quader((min(s * 0.095, s * 0.12), -0.562, 0.30), (max(s * 0.095, s * 0.12), -0.537, 0.355), "zahn", insel="pupille")
        # Ohr: spitze Pyramide nach oben aussen
        fuss = [(s * 0.22, -0.56, 0.18), (s * 0.28, -0.50, 0.07), (s * 0.22, -0.42, 0.14), (s * 0.20, -0.48, 0.24)]
        spitze = (s * 0.46, -0.30, 0.12)
        st.koerper()
        for i in range(4):
            st.f([fuss[i], fuss[(i + 1) % 4], spitze], "kopf", insel=("ohr", i))
        st.f(fuss, "verdeckt")
        # Fangzahn
        fz = [(s * 0.045, -0.715, 0.31), (s * 0.095, -0.715, 0.31), (s * 0.095, -0.715, 0.355), (s * 0.045, -0.715, 0.355)]
        tief = (s * 0.075, -0.805, 0.34)
        st.koerper()
        for i in range(4):
            st.f([fz[i], fz[(i + 1) % 4], tief], "zahn", insel=("fang", i))
        st.f(fz, "verdeckt")
    # Nase
    st.prisma([(0.0, -0.50, 0.29), (-0.05, -0.655, 0.29), (0.05, -0.655, 0.29)], (0, 0, 0.125), "kopf", insel="nase")
    # Maul: dunkle Oeffnung, oben Lefze, unten Kinn
    st.quader((-0.14, -0.75, 0.22), (0.14, -0.69, 0.338), "hoehle", insel="maul")
    st.quader((-0.15, -0.715, 0.25), (0.15, -0.67, 0.36), "kopf", insel="lefze")
    st.quader((-0.11, -0.825, 0.10), (0.11, -0.75, 0.31), "kopf", insel="kinn")
    return st


# --- Liste ------------------------------------------------------------------------------------------------------------

def alle():
    """Name -> (Bauer, steht auf dem Boden)."""
    return {
        "saeule_gedrungen_3": (saeule_gedrungen, True),
        "pfeiler_eckig_3": (lambda: pfeiler_eckig(3.0), True),
        "pfeiler_eckig_5": (lambda: pfeiler_eckig(5.0), True),
        "stumpf_buendel": (stumpf_buendel, True),
        "konsole_kelch": (konsole_kelch, False),
        "konsole_neidkopf": (konsole_neidkopf, False),
    }
