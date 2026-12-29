"""Maler fuer Props (ueber prop_bausteine.Texel): Stein, Holz, Eisen, Knochen und Zeichen (ab Paket 2, #1465;
Holz und Eisen aus Paket 1, #1399). NumPy aus Blender.

Palettenreihen nach Namen: "Stein", "Altholz", "Rusteisen", "Rost", "Wachsleinen", "Tiefe" (+ "Kuerbis", "Messing").
Keine Koernung unter 2 x 2 Texeln (Art Bible, Regel 33): Rauschfrequenzen bleiben bei hoechstens ~25/m.
"""
import numpy as np

import prop_bausteine as PB

PX = 1 / 64.0


def zufall(x):
    return np.mod(np.sin(np.asarray(x, float) * 12.9898 + 4.137) * 43758.5453, 1.0)


def an_linie(t, zug, achsen=("x", "y"), breite=0.55 * PX):
    """Maske der Texel an einem Linienzug [(a, b)] in den zwei Raumachsen (1 Texel breit)."""
    A, B = getattr(t, achsen[0]), getattr(t, achsen[1])
    m = np.zeros(t.n, bool)
    for (x0, y0), (x1, y1) in zip(zug, zug[1:]):
        dx, dy = x1 - x0, y1 - y0
        k = np.clip(((A - x0) * dx + (B - y0) * dy) / (dx * dx + dy * dy), 0, 1)
        m |= np.hypot(A - x0 - k * dx, B - y0 - k * dy) < breite
    return m


def spitzbogen(x, y, cx, y0, w, ys, plus=0.0):
    """Maske eines gleichseitigen Spitzbogens: Mitte cx, Sohle y0, Breite w, Kaempfer ys; plus = Rand aussen."""
    unten = (y <= ys) & (np.abs(x - cx) <= w / 2 + plus)
    oben = (y > ys) & (np.hypot(x - (cx - w / 2), y - ys) <= w + plus) & (np.hypot(x - (cx + w / 2), y - ys) <= w + plus)
    return (y >= y0 - plus) & (unten | oben)


def nische(t, maske_innen, maske_aussen, basis, achse_y):
    """Blendnische: dunkle Flaeche (oben am dunkelsten), heller Rand. achse_y = Hoehe je Texel."""
    rand = maske_aussen & ~maske_innen
    t.setzen(rand, "Stein", basis + 2.6)
    s = basis - 3.6 + 1.6 * PB.TB.verlauf(-achse_y, -achse_y[maske_innen].max() if maske_innen.any() else 0.0,
                                          -achse_y[maske_innen].max() + 0.2 if maske_innen.any() else 1.0)
    t.setzen(maske_innen, "Stein", s)


def stein(basis=9.0, lage_h=0.0, lage_b=0.0, kante=True, bruch=0.62, streifen=False):
    """Behauener Kalkstein: ruhige Flecken, wenige Ausbrueche, helle Oberkante. lage_h/lage_b: Quaderfugen."""
    def maler(t):
        s = np.full(t.n, float(basis))
        a = t.rauschen(5.0, 31, streck=(1.0, 4.0, 1.0) if streifen else (1.0, 1.0, 1.0))
        s += 0.9 * (a > 0.22) - 0.9 * (a < -0.25)
        b = t.rauschen(13.0, 32, streck=(1.0, 5.0, 1.0) if streifen else (1.0, 1.0, 1.0))
        s += 0.7 * (b > 0.36) - 0.7 * (b < -0.36)
        s -= 2.4 * (t.rauschen(17.0, 33) > bruch)
        if lage_h:
            z = np.floor(t.y / lage_h)
            waag = np.mod(t.y, lage_h) < PX
            u = t.u + np.mod(z, 2) * lage_b * 0.5 + zufall(z) * 0.07
            senk = (np.mod(u, lage_b) < PX) if lage_b else np.zeros(t.n, bool)
            s += (zufall(np.floor(u / max(lage_b, 0.1)) + z * 7) - 0.5) * 1.6
            s[waag | senk] -= 3.2
            s[(np.mod(t.y, lage_h) >= lage_h - PX) & ~senk] += 0.9
        if kante:
            seitlich = np.abs(t.ny) < 0.6
            s[seitlich & (t.v1 - t.v < PX)] += 1.8
            s[seitlich & (t.v - t.v0 < PX)] -= 1.2
        t.setzen(None, "Stein", s)
    return maler


def holz(basis, brett=1.2, strich=1.0, achse="u", kante=None, fuge=1.5, bretter=0.0):
    """Altholz: je Brett ein eigener Ton, breite Maserstreifen entlang der Achse, Aeste, Fugen."""
    def maler(t):
        s = np.full(t.n, float(basis))
        d = t.daten.copy()
        quer = t.v if achse == "u" else t.u
        if bretter:
            d = d + np.floor(quer / bretter + 0.001) * 7.0
        s += (zufall(d) - 0.5) * brett
        laengs = t.u if achse == "u" else t.v
        P = np.stack([laengs * 2.2, quer * 24.0, d * 3.7], 1) + 11.1
        n = PB.TB.rauschen3(P, 1.0, 3)
        s += strich * (n > 0.30) - strich * (n < -0.28)
        s -= 1.3 * (t.rauschen(11.0, 21) > 0.66)
        if bretter:
            pos = np.mod(quer, bretter)
            s[pos < PX] -= fuge
            s[(pos >= PX) & (pos < 2 * PX)] += 0.6
        if kante:
            if "u" in kante:
                s[t.u - t.u0 < PX] -= fuge
            if "v" in kante:
                s[t.v - t.v0 < PX] -= fuge * 0.7
                s[t.v1 - t.v < PX] += 0.8
        t.setzen(None, "Altholz", s)
    return maler


def eisen(basis=2.4, rost=0.34, glanz=False):
    def maler(t):
        s = np.full(t.n, float(basis))
        n = t.rauschen(17.0, 2)
        s += 0.9 * (n > 0.32) - 0.8 * (n < -0.32)
        if glanz:
            s[(np.abs(t.ny) < 0.6) & (t.v1 - t.v < PX)] += 1.6
        t.setzen(None, "Rusteisen", s)
        r = t.rauschen(9.0, 9)
        t.setzen(r > rost, "Rost", 1.0 + (t.rauschen(23.0, 4) > 0.1))
    return maler


def knochenstoff(t, basis=3.3):
    """Grundfarbe alter Knochen: warmes Elfenbein, braune Flecken, ein paar Risse."""
    s = np.full(t.n, float(basis))
    a = t.rauschen(14.0, 41)
    s += 0.8 * (a > 0.25) - 0.9 * (a < -0.3)
    s -= 1.6 * (t.rauschen(23.0, 42) > 0.6)
    t.setzen(None, "Wachsleinen", s)
    t.setzen((t.rauschen(9.0, 43) > 0.55), "Altholz", 6.3)
    return s


def knochen(basis=3.3):
    def maler(t):
        knochenstoff(t, basis)
    return maler


def schaedel(basis=3.5):
    """Bemalung im Raum des Schaedels (prop_formen.schaedel): Nase, Zahnreihen, Schlaefe, Naht."""
    def maler(t):
        s = knochenstoff(t, basis)
        vorn = (t.z > 0.03)
        # Nase: Keil, Spitze oben
        nase = vorn & (t.y > 0.050) & (t.y < 0.082) & (np.abs(t.x) < (0.084 - t.y) * 0.50)
        t.setzen(nase, "Altholz", 0.4)
        # Zahnreihen: Ober- und Unterkiefer, dazwischen dunkel
        spalt = vorn & (t.y > 0.028) & (t.y < 0.034) & (np.abs(t.x) < 0.032)
        t.setzen(spalt, "Altholz", 1.0)
        zaehne = vorn & (((t.y >= 0.034) & (t.y < 0.050)) | ((t.y > 0.012) & (t.y <= 0.027))) & (np.abs(t.x) < 0.036)
        t.setzen(zaehne, "Wachsleinen", 4.6)
        t.setzen(zaehne & (t.y >= 0.034) & (np.mod(t.x + 0.5 * PX, 3 * PX) < PX * 0.9), "Altholz", 3.0)
        # Schlaefe und Wangengrube: Schatten an den Seiten
        seite = (np.abs(t.x) > 0.058) & (t.y > 0.066) & (t.y < 0.108) & (t.z > -0.03) & (t.z < 0.040)
        t.setzen(seite, "Wachsleinen", s - 1.6)
        naht = an_linie(t, [(-0.05, -0.02), (-0.02, -0.006), (0.0, -0.026), (0.028, -0.01), (0.055, -0.03)],
                        achsen=("x", "z")) & (t.y > 0.16)
        t.setzen(naht, "Wachsleinen", 1.0)
    return maler


def hoehle(t):
    """Augenhoehle: sehr dunkles Braun (nicht Schwarz, sonst wirkt sie wie ein Loch durch den Kopf)."""
    t.setzen(None, "Altholz", 1.0)


def kleinschaedel(basis=2.9):
    """Gesicht fuer prop_formen.kleinschaedel: dunkle Augenhoehlen, Nasenkeil, Zahnreihe."""
    def maler(t):
        s = knochenstoff(t, basis)
        vorn = t.z > 0.028
        augen = vorn & (((np.abs(t.x) - 0.036) / 0.021) ** 2 + ((t.y - 0.108) / 0.022) ** 2 < 1.0)
        t.setzen(augen, "Altholz", 0.5)
        nase = vorn & (t.y > 0.056) & (t.y < 0.086) & (np.abs(t.x) < (0.090 - t.y) * 0.45)
        t.setzen(nase, "Altholz", 0.8)
        zaehne = vorn & (t.y > 0.010) & (t.y < 0.044) & (np.abs(t.x) < 0.040)
        t.setzen(zaehne, "Wachsleinen", 4.0)
        t.setzen(zaehne & ((np.abs(t.y - 0.027) < 0.6 * PX) | (np.mod(t.x, 3 * PX) < 0.9 * PX)), "Altholz", 1.5)
        t.setzen((np.abs(t.x) > 0.062) & (t.y > 0.06) & (t.y < 0.11) & (t.z > -0.03) & (t.z < 0.04), "Wachsleinen", s - 1.4)
    return maler
