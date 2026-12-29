"""Entwurf A "Lichtkrone" (Issue #1575): offener Kronenhelm auf vier Pfeilern, im Scheitel haengt eine Lampe wie eine Bluete.

ruhend: die Bluete ist zu. aktiv: sie steht offen, eine kalte Flamme brennt nach unten. im Gebrauch: die Flamme reicht herab,
das Silber in Rippen und Pfeilern fuehrt das Feuer in den Boden, wo es als Kranz um den Reisenden brennt.
"""
import math

import numpy as np
from bau import (PX, alter, Netz, Vector, flach, flammenmaler, flecken, kanten_uv, loft, mit_schein, richtung, steinmaler,
                 vieleck, viereck)

PFEILER_R = .86                                                             # auch um 45 Grad gedreht in der Zelle: Ecke des Raums
RING_R = .54
RIPPE = [(.87, 1.92, .058, .072), (.855, 2.22, .052, .066), (.755, 2.50, .048, .058), (.565, 2.72, .044, .053),
         (.335, 2.88, .040, .048), (.08, 3.03, .036, .045)]                  # Radius, Hoehe, halbe Breite, halbe Hoehe
OBEN = Vector((0, 1, 0))


def _tangente(i):
    a, b = RIPPE[max(0, i - 1)], RIPPE[min(len(RIPPE) - 1, i + 1)]
    l = math.hypot(b[0] - a[0], b[1] - a[1])
    return (b[0] - a[0]) / l, (b[1] - a[1]) / l


def bodenplatte(n):
    """Zwoelfeck: vor jedem Pfeiler eine gerade Kante, dazwischen eine Spitze; Umkreis unter 1 m."""
    def ring(a, b, c, y):
        punkte = []
        for g in (45, 135, 225, 315):
            o, q = richtung(g)
            m, _ = richtung(g + 45)
            punkte += [o * a - q * b, o * a + q * b, m * c]
        return [p + OBEN * y for p in punkte]
    loft(n, [ring(.982, .155, .90, 0), ring(.982, .155, .90, .035), ring(.955, .145, .87, .065)], "stufe", "stufe", oben="platte", oben_tag="platte", je_seite=False)


def pfeiler(n, grad):
    o, q = richtung(grad)

    def r(y, b, dr=0.0):
        m = o * (PFEILER_R + dr) + OBEN * y
        return [m + q * -b + o * b, m + q * b + o * b, m + q * b - o * b, m - q * b - o * b]
    loft(n, [r(.05, .108), r(.24, .108), r(.32, .086)], "sockel", "sockel", grad // 90)
    loft(n, [r(.30, .082), r(1.62, .070)], "schaft", "schaft", grad // 90)
    loft(n, [r(1.60, .070), r(1.66, .092), r(1.72, .086), r(1.84, .112), r(1.94, .112)], "kopf", "kopf", grad // 90, oben=flach("Stein", 9))
    f = r(1.93, .050, .055)                                                                # Fiale aussen auf dem Kapitell
    loft(n, [f, r(2.20, .046, .055), r(2.24, .060, .055), r(2.60, .0, .055)], "fiale", "fiale", grad // 90)
    ringe = []
    for i, (rr, y, b, h) in enumerate(RIPPE):
        tr, ty = _tangente(i)
        ringe.append(viereck(o * rr + OBEN * y, q, o * ty - OBEN * tr, b, h))             # hoch = Aussenseite der Rippe
    loft(n, ringe, "rippe", "rippe", grad // 90)
    for i, gr in ((2, .085), (3, .075)):                                                    # Krabben auf dem Ruecken der Rippe
        rr, y, b, h = RIPPE[i]
        tr, ty = _tangente(i)
        a = o * ty - OBEN * tr
        l = o * tr + OBEN * ty
        m = o * rr + OBEN * y + a * (h - .012)
        fuss = [m - q * .03 - l * .05, m + q * .03 - l * .05, m + q * .03 + l * .04, m - q * .03 + l * .04]
        spitze = m + a * gr + l * .05
        loft(n, [fuss, [spitze] * 4], "krabbe", "krabbe", grad // 90)


def scheitel(n):
    loft(n, [vieleck(.0, 2.80, 6), vieleck(.085, 2.86, 6), vieleck(.105, 2.98, 6), vieleck(.055, 3.06, 6), vieleck(.075, 3.11, 6),
             vieleck(.0, 3.38, 6)], "fiale", "knauf", 4)


def lampe(n, zustand):
    n.gruppe("body")
    n.rohr([(0, 2.84, 0), (0, 2.60, 0)], .016, 4, "eisen", "kette")
    loft(n, [vieleck(.0, 2.70, 6, 30), vieleck(.06, 2.67, 6, 30), vieleck(.205, 2.555, 6, 30), vieleck(.185, 2.525, 6, 30)], "eisen",
         "haube", unten=flach("Eisen", 1))
    n.gruppe("crystal")
    if zustand == "ruhend":
        loft(n, [vieleck(.170, 2.53, 6, 30), vieleck(.210, 2.40, 6, 30), vieleck(.145, 2.17, 6, 30), vieleck(.0, 1.93, 6, 30)],
             "blatt_zu", "knospe", je_seite=True, unten=flach("Eisen", 1))
        return
    auf = zustand == "gebrauch"
    bahn = [(.175, 2.53, .070), (.300, 2.43, .086), (.365, 2.26, .070), (.475, 2.10, .0)] if not auf else \
           [(.175, 2.535, .088), (.33, 2.56, .165), (.47, 2.53, .140), (.60, 2.42, .0)]
    for i in range(6):
        o, q = richtung(i * 60 + 30)

        def quer(r, y, b, d):
            m = o * r + OBEN * y
            return [m - q * b, m + q * b, m + q * b * .9 + OBEN * d, m - q * b * .9 + OBEN * d]
        ringe = [quer(r, y, max(b, .004), .014) for r, y, b in bahn]
        loft(n, ringe, "blatt", "blatt", i % 2, unten=flach("Eisen", 5), oben=flach("Eisen", 6))
    s, l = (1.0, 1.99) if not auf else (1.3, 1.82)
    h = 2.52 - l
    loft(n, [vieleck(.08, 2.53, 6), vieleck(.155 * s, 2.53 - h * .20, 6, 8), vieleck(.170 * s, 2.53 - h * .42, 6, 18),
             vieleck(.085 * s, 2.53 - h * .72, 6, 30, (.012, 0)), vieleck(0, l, 6, 30, (-.012, .01))], "licht", "flamme", je_seite=False, unten=flach("Stoff", 7))


def flammenkranz(n):
    """Im Gebrauch schlaegt das Feuer aus dem Silberring im Boden: zwoelf niedrige kalte Flammen um den Reisenden."""
    n.gruppe("crystal")
    for i in range(12):
        o, q = richtung(i * 30 + 15)
        l = (.30, .19, .25)[i % 3]
        r = .035 + .02 * (i % 2)
        m = o * RING_R + OBEN * .05
        zug = q * (.03 if i % 2 else -.03)

        def ring(b, y, schub=0.0):
            c = m + OBEN * y + zug * schub
            return [c + q * b * 1.5, c + o * b, c - q * b * 1.5, c - o * b]
        loft(n, [ring(r * .7, 0), ring(r, l * .30, .3), ring(r * .5, l * .66, 1.0), ring(0, l, .4)], "licht", "zunge", je_seite=False,
             unten=flach("Stoff", 5))


# ================================================================================================================= Maler
def _platte(zustand):
    def maler(t):
        r, w = np.hypot(t.u, t.v), np.arctan2(t.u, t.v)
        feld = np.floor((np.degrees(w) + 382.5) / 45) % 8
        aussen = r > RING_R
        s = 7.0 + 0.9 * np.sin(feld * 2.1 + aussen * 1.7) + 1.3 * flecken(t, 4.0, 2)
        fuge = (np.abs(np.mod(np.degrees(w) + 382.5, 45) * np.pi / 180 * r) < PX) & (r > .32)
        s[fuge | (np.abs(r - .32) < PX * .8) | (np.abs(np.abs(r - RING_R) - 2.3 * PX) < PX * .6)] -= 2.8
        s -= 1.5 * np.clip(1 - r / .30, 0, 1)                                              # Mitte ausgetreten und dunkel
        t.setzen(None, "Stein", s)
        dia = np.minimum(np.abs(t.u - t.v), np.abs(t.u + t.v)) / math.sqrt(2)             # Silber im Boden: vier Bahnen und Ring
        silber = ((dia < PX * 1.1) & (r > RING_R)) | (np.abs(r - RING_R) < PX * 1.6)
        t.setzen(silber, "Eisen", {"ruhend": 2.0, "aktiv": 3.6, "gebrauch": 6.0}[zustand] + 0.8 * flecken(t, 6.0, 8))
    return maler


def _mit_ader(grund, zustand):
    """Silberader auf der Innenseite (Seite 2) von Pfeiler und Rippe: angelaufen dunkel, wach heller."""
    def maler(t):
        grund(t)
        o = np.stack([t.x, t.z], 1)
        innen = (o * np.stack([t.nx, t.nz], 1)).sum(1) < -0.25 * np.hypot(t.x, t.z)
        m = innen & (np.abs(t.u) < PX * 1.05)
        t.setzen(m, "Eisen", {"ruhend": 1.6, "aktiv": 3.6, "gebrauch": 6.0}[zustand] + 0.7 * flecken(t, 5.0, 8))
    return maler


def _kopf(t):
    s = 12.0 + 1.0 * flecken(t, 6.0, 5) + 0.6 * alter(t, 5)
    s[kanten_uv(t)] += 1.0
    s[(t.v > .055) & (t.v < .075)] -= 3.0
    s[(t.v > .15) & (t.v < .15 + PX)] += 1.6
    blatt = (np.mod(np.abs(t.u) + .02, .075) < .035) & (t.v > .11) & (t.v < .21)          # stehendes Blattwerk am Kelch
    s[blatt] += 1.6
    s[(~blatt) & (t.v > .11) & (t.v < .19)] -= 1.8
    t.setzen(None, "Stein", s)


def _eisen(t):
    s = 2.4 + 1.0 * flecken(t, 7.0, 1)
    s[kanten_uv(t)] += 1.6
    t.setzen(None, "Eisen", s)


def _blatt_zu(t):
    s = 2.0 + 0.8 * flecken(t, 6.0, 1) - 0.5 * (t.v > .3)
    s[kanten_uv(t)] = 0.4                                                                  # Naht zwischen den Blaettern
    s[np.abs(t.u) < PX] += 1.5                                                             # Mittelrippe
    s[t.v < PX * 1.5] += 1.6
    t.setzen(None, "Eisen", s)


def _blatt(zustand):
    def maler(t):
        """Innenseite vom Licht getroffen: zur Flamme hin fast weiss, zur Spitze dunkler; Oberseite dunkles Eisen."""
        q = t.v / max(1e-6, t.v1.max())
        unten = t.ny < 0.05
        s = np.where(unten, (6.6 if zustand == "aktiv" else 7.2) - 2.2 * q + 0.5 * flecken(t, 7.0, 3), 2.0 + 0.6 * flecken(t, 6.0, 2))
        s[unten & (np.abs(t.u) < PX * .8)] -= 1.0
        t.setzen(None, "Eisen", s)
    return maler


def bauen(zustand):
    """Liefert (Netz, Maler, leuchtende Tags)."""
    n = Netz()
    n.gruppe("body")
    bodenplatte(n)
    for g in (45, 135, 225, 315):
        pfeiler(n, g)
    scheitel(n)
    lampe(n, zustand)
    if zustand == "gebrauch":
        flammenkranz(n)
    maler = {"stufe": steinmaler(8.5, seed=1), "platte": _platte(zustand), "sockel": steinmaler(11.2, seed=2, kante=1.6),
             "schaft": _mit_ader(steinmaler(12.2, .44, seed=3, kante=1.4, kehle=.046), zustand), "kopf": _kopf,
             "fiale": steinmaler(12.4, seed=4, alt=.6), "rippe": _mit_ader(steinmaler(12.2, .40, seed=5, kante=1.4, kehle=.034, alt=.7), zustand),
             "krabbe": steinmaler(12.6, seed=6, kante=.6, alt=.4), "eisen": _eisen, "blatt_zu": _blatt_zu, "blatt": _blatt(zustand),
             "licht": flammenmaler()}
    maler["stufe"] = _stufe
    # "blatt" steht im leuchtenden Knoten, wenn die Lampe brennt: keine Schattierung noetig, die Flamme ist ihre Lichtquelle
    quellen = {"ruhend": [], "aktiv": [(Vector((0, 2.2, 0)), 9.0)], "gebrauch": [(Vector((0, 2.05, 0)), 11.0), (Vector((0, .22, 0)), 9.0)]}[zustand]
    ohne = ("licht",) + (("blatt",) if zustand != "ruhend" else ())
    return n, mit_schein({k: v for k, v in maler.items()}, n, quellen, .75), ohne


def _stufe(t):
    s = 8.6 + 1.1 * flecken(t, 3.5, 1)
    s[t.v > t.v1.max() - 2 * PX] += 1.4
    s[np.abs(np.mod(t.u + .02, .5) - .25) < PX * .6] -= 2.0
    t.setzen(None, "Stein", s)
