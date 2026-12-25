"""Entwurf B "Spiegelkreis" (Issue #1575): drei Silberspiegel in Sargform um eine runde Platte, auf jedem eine Feuerschale.

ruhend: Silber blind angelaufen, Asche in den Schalen. aktiv: kalte Flammen brennen, ihr Widerschein laeuft das Glas herab.
im Gebrauch: die Flammen stehen hoch, und in allen drei Spiegeln oeffnet sich derselbe Gang.

Fuer das Spiel (tools/models/teleporter.py): flammen=False laesst die starren Flammenkoerper weg (das Spiel zeichnet bewegte Flammen),
wirft ihr Licht aber weiter auf Stein und Glas; heller hebt alle Stufen an (ruhender Zustand aus der Ferne).
"""
import math

import numpy as np
from bau import (PX, alter, Matrix, Netz, Vector, flach, flammenmaler, flecken, kanten_uv, loft, mit_schein, richtung, steinmaler,
                 vieleck)

OBEN = Vector((0, 1, 0))
ABSTAND, NEIGUNG, DICKE = .80, 3.0, .15
SPIEGEL = ((180, 1.16), (60, 1.0), (300, 1.0))                                            # Winkel, Streckung der Hoehe
AUSSEN = [(-.235, .30), (.235, .30), (.345, 1.72), (.255, 2.10), (.115, 2.36), (-.115, 2.36), (-.255, 2.10), (-.345, 1.72)]
INNEN = [(-.155, .395), (.155, .395), (.252, 1.70), (.180, 2.01), (.060, 2.235), (-.060, 2.235), (-.180, 2.01), (-.252, 1.70)]


def _lage(grad, hoch):
    """Ortsrechnung je Spiegel: lokal x quer, y hoch, z zur Mitte hin; leicht zur Mitte geneigt."""
    o, q = richtung(grad)
    k = math.radians(NEIGUNG)

    def p(x, y, z):
        y = .30 + (y - .30) * hoch if y > .30 else y
        return o * (ABSTAND - math.sin(k) * y - z * math.cos(k)) + q * x + OBEN * (math.cos(k) * y - z * math.sin(k))
    return p


def rahmen(n, p, nr, hoch):
    k = n.neu()
    h = DICKE / 2
    m = len(AUSSEN)

    def y(v):
        return .30 + (v - .30) * hoch
    for i in range(m):
        j = (i + 1) % m
        a, b, c, d = AUSSEN[i], AUSSEN[j], INNEN[j], INNEN[i]
        for z, seite in ((h, "v"), (-h, "h")):
            pts = [p(*a, z), p(*b, z), p(*c, z * .72), p(*d, z * .72)]
            n.flaeche(k, pts, "rahmen", "rahmen%d%s" % (hoch > 1.01, seite), [(e[0], y(e[1])) for e in (a, b, c, d)], nr)
        l = math.hypot(a[0] - b[0], y(a[1]) - y(b[1]))
        n.flaeche(k, [p(*a, h), p(*b, h), p(*b, -h), p(*a, -h)], "seite", "seite%d%d" % (hoch > 1.01, i), [(h, 0), (h, l), (-h, l), (-h, 0)], nr)
        n.flaeche(k, [p(*d, h * .72), p(*c, h * .72), p(*c, -h * .72), p(*d, -h * .72)], "laibung", flach("Stein", 3), None, nr)


def glas(n, p, nr, hoch):
    k = n.neu()
    g = [(x * 1.04, .395 + (v - .395) * 1.008 - .008) for x, v in INNEN]
    uv = [(x, .30 + (v - .30) * hoch) for x, v in g]
    vorn, hinten = [p(x, v, .012) for x, v in g], [p(x, v, -.012) for x, v in g]
    n.flaeche(k, vorn, "glas", "glas%d" % (hoch > 1.01), uv, nr)
    n.flaeche(k, hinten, "glas", "glas%d" % (hoch > 1.01), uv, nr)
    for i in range(len(g)):
        j = (i + 1) % len(g)
        n.flaeche(k, [vorn[i], vorn[j], hinten[j], hinten[i]], "glas", flach("Stoff", 0))


def sockel(n, grad, nr):
    o, q = richtung(grad)

    def r(y, b, t):
        m = o * (ABSTAND - .005) + OBEN * y
        return [m - q * b + o * t, m + q * b + o * t, m + q * b - o * t, m - q * b - o * t]
    loft(n, [r(.04, .315, .135), r(.20, .315, .135), r(.27, .262, .098), r(.33, .262, .098)], "sockel", "sockel", nr, oben=flach("Stein", 9))


def schale(n, p, nr, zustand, flammen=True):
    fuss = p(0, 2.36, 0)

    def ring(r, y):
        return [fuss + v for v in vieleck(r, y, 6, 30)]
    n.gruppe("body")
    loft(n, [ring(.050, -.03), ring(.045, .03), ring(.135, .105), ring(.135, .125), ring(.105, .125), ring(.02, .075)], "eisen", "schale", nr,
         je_seite=False, unten=flach("Eisen", 1), oben=flach("Eisen", 0))
    loft(n, [ring(.095, .085), ring(.050, .122 if zustand != "ruhend" else .150), ring(.0, .135 if zustand != "ruhend" else .165)], "asche", "asche", nr,
         je_seite=False, unten=flach("Stein", 2))
    if zustand == "ruhend":
        return None
    n.gruppe("crystal")
    s, l = (1.0, .36) if zustand == "aktiv" else (1.25, .56)
    y0 = .105
    ort = fuss + OBEN * (y0 + l * .4)
    if not flammen:
        return ort

    def f(r, t, dreh, dx=0.0):
        return [fuss + v for v in vieleck(r * s, y0 + l * t, 6, dreh, (dx, 0))]
    loft(n, [f(.050, 0, 30), f(.088, .16, 36), f(.096, .32, 44), f(.052, .62, 60, .020), f(.024, .82, 60, .004), f(.0, 1.0, 60, -.024)], "licht", "flamme", nr, je_seite=False,
         unten=flach("Stoff", 7))
    return ort


# ================================================================================================================= Maler
def _platte(zustand):
    def maler(t):
        r, w = np.hypot(t.u, t.v), np.degrees(np.arctan2(t.u, t.v)) % 360
        ring = np.digitize(r, (.27, .60))
        teil = np.where(ring == 2, np.floor(w / 30), np.floor((w + 30) / 60))
        s = 7.2 + 0.9 * np.sin(teil * 2.3 + ring * 1.9) + 1.3 * flecken(t, 4.0, 2)
        grenze = np.where(ring == 2, np.minimum(w % 30, 30 - w % 30), np.minimum((w + 30) % 60, 60 - (w + 30) % 60))
        s[(ring > 0) & (np.radians(grenze) * r < PX * .75)] -= 2.6
        s[(np.abs(r - .27) < PX) | (np.abs(r - .60) < PX)] -= 2.6
        s[ring == 0] += 1.6 - 1.4 * np.clip(flecken(t, 5.0, 6)[ring == 0], 0, 1)            # heller Mittelstein, blank getreten
        t.setzen(None, "Stein", s)
    return maler


def _rand(t):
    s = 8.8 + 1.1 * flecken(t, 3.5, 1)
    s[t.v > t.v1.max() - 2 * PX] += 1.4
    t.setzen(None, "Stein", s)


def _linie(P, ecken):
    d = np.full(len(P), 9.0)
    for a, b in zip(ecken, ecken[1:] + ecken[:1]):
        a, b = np.array(a, float), np.array(b, float)
        q = np.clip(((P - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
        d = np.minimum(d, np.linalg.norm(P - a - q[:, None] * (b - a), axis=1))
    return d


def _rahmen(t):
    hoch = np.where(t.v1.max() > 2.5, 1.16, 1.0).max()
    aus = [(x, .30 + (v - .30) * hoch) for x, v in AUSSEN]
    inn = [(x, .30 + (v - .30) * hoch) for x, v in INNEN]
    P = np.stack([t.u, t.v], 1)
    da, di = _linie(P, aus), _linie(P, inn)
    s = 10.9 + 1.1 * flecken(t, 5.0, 3) + 0.6 * flecken(t, 2.0, 6) + 0.8 * alter(t, 3)
    s[da < PX] += 1.8
    s[np.abs(da - di) < PX * 1.2] -= 3.0                                                   # Kehle in der Mitte des Rahmens
    s[di < PX * 1.2] += 1.2
    for y in (.95, 1.62, 2.12):                                                            # Stossfugen der Werkstuecke
        y = .30 + (y - .30) * hoch
        s[np.abs(t.v - y) < PX * .55] -= 3.0
    s[(t.v < .30 + .10) & (np.abs(t.u) < .15) & (di > PX * 2)] -= 0.8
    t.setzen(None, "Stein", s)


def _glas(zustand):
    def maler(t):
        hoch = 1.16 if t.v1.max() > 2.5 else 1.0
        inn = [(x, .30 + (v - .30) * hoch) for x, v in INNEN]
        P = np.stack([t.u, t.v], 1)
        rand = _linie(P, inn)
        oben = .30 + 1.935 * hoch
        if zustand == "ruhend":                                                            # blind: matt, fleckig, ohne Spiegelbild
            s = 1.0 + 1.5 * flecken(t, 4.0, 3) + 0.6 * flecken(t, 9.0, 5)
            s = np.clip(s, 0, 2.6)
        elif zustand == "aktiv":                                                           # Widerschein der Flamme laeuft herab
            my = oben - .34                                                                # Mitte des Spiegelbilds der Flamme
            h = (t.v - (my - .15)) / .36                                                   # 0 am Docht, 1 an der Spitze
            weit = .082 * np.sqrt(np.clip(h * 3.2, 0, 1)) * np.clip((1 - h) / .62, 0, 1) ** .8
            d = np.hypot(t.u / .85, np.where(t.v > my, t.v - my, (my - t.v) * .42))           # Hof, nach unten lang gezogen
            s = 4.9 - 3.1 * np.clip((d - .10) / .30, 0, 1) + 0.35 * flecken(t, 5.0, 3)
            for y, l, m in ((.62, .10, .03), (.72, .16, -.05), (.93, .07, .06), (1.10, .13, -.02), (1.38, .09, .04)):
                s[(np.abs(t.v - (my - y)) < PX * .6) & (np.abs(t.u - m) < l)] += 0.9           # einzelne Glanzstriche, kein Muster
            flamme = (h > 0) & (h < 1) & (np.abs(t.u + .012 * np.sin(h * 5.0)) < weit)
            s = np.where(flamme, np.where(h > .72, 6.0, 7.0), s)
        else:                                                                              # derselbe Gang in jedem Spiegel
            vy = 1.10 * hoch
            s = np.full(t.n, 1.0)
            for i, g in enumerate((.84, .60, .42, .29)):
                b, u, o = .285 * g, vy - .80 * hoch * g, vy + .60 * hoch * g
                spitz = o + .34 * g * np.sqrt(np.clip(1 - np.abs(t.u) / b, 0, 1))              # Spitzbogen
                innen = (np.abs(t.u) < b) & (t.v > u) & (t.v < spitz)
                dicke = PX * (2.4 - .4 * i)
                bogen = innen & ((b - np.abs(t.u) < dicke) | (spitz - t.v < dicke * 1.3))
                s[innen] = 1.7 + i * 1.15                                                   # Gewoelbe dahinter im Schatten
                s[bogen] = 3.7 + i * 1.0                                                    # Bogenkante faengt das Licht
            tiefe = (vy - t.v) / (.80 * hoch)
            boden = (tiefe > .23) & (tiefe < .84) & (np.abs(t.u) < .285 * tiefe - PX)
            s[boden] = (2.2 + 3.6 * np.clip(1 - (tiefe - .23) / .6, 0, 1))[boden]              # Licht liegt auf dem Boden des Gangs
            for f in (.30, .40, .54, .72):
                s[boden & (np.abs(tiefe - f) < PX * .6)] -= 1.1
            b, o = .285 * .22, vy + .60 * hoch * .22
            tor = (np.abs(t.u) < b) & (t.v > vy - .80 * hoch * .23) & (t.v < o + .10 * np.sqrt(np.clip(1 - np.abs(t.u) / b, 0, 1)))
            s[tor] = 7.0
        s[rand < PX * 1.3] = np.minimum(s[rand < PX * 1.3], 1.0)
        t.setzen(None, "Eisen", np.clip(s, 0, 7))
    return maler


def _eisen(t):
    s = 2.6 + 1.0 * flecken(t, 7.0, 1)
    s[(t.v > .19) & (t.v < .24)] += 1.8
    t.setzen(None, "Eisen", s)


def angehoben(maler, stufen):
    def f(t):
        maler(t)
        t.stufe = t.stufe + stufen
    return f


def bauen(zustand, flammen=True, heller=0.0):
    n = Netz()
    n.gruppe("body")
    loft(n, [vieleck(.985, 0, 12, 15), vieleck(.985, .035, 12, 15), vieleck(.945, .065, 12, 15)], "rand", "rand", oben="platte", oben_tag="platte", je_seite=False)
    quellen = []
    for nr, (grad, hoch) in enumerate(SPIEGEL):
        p = _lage(grad, hoch)
        n.gruppe("body")
        sockel(n, grad, nr)
        rahmen(n, p, nr, hoch)
        n.gruppe("crystal")
        glas(n, p, nr, hoch)
        ort = schale(n, p, nr, zustand, flammen)
        if ort is not None:
            quellen.append((ort, 6.0 if zustand == "aktiv" else 9.0))
            innen = -richtung(grad)[0]                                                      # der Spiegel wirft das Licht nach innen
            quellen.append((p(0, 1.75 if zustand == "aktiv" else 1.15, .02) + innen * .06, 4.0 if zustand == "aktiv" else 8.0))
    maler = {"platte": _platte(zustand), "rand": _rand, "sockel": steinmaler(10.8, seed=2, kante=1.6), "rahmen": _rahmen,
             "seite": steinmaler(11.4, .5, seed=3, kante=1.4, alt=.8), "laibung": steinmaler(3), "glas": _glas(zustand), "eisen": _eisen,
             "asche": lambda t: t.setzen(None, "Stein", 6.0 + 2.0 * flecken(t, 9.0, 2)), "licht": flammenmaler()}
    if heller:
        maler = {name: angehoben(m, heller) for name, m in maler.items()}
    return n, mit_schein(maler, n, quellen, .6), ("licht", "glas")
