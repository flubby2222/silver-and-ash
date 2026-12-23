"""Farbabstand und Farbsehschwaeche-Pruefung fuer benannte Farben (reines Python, ohne Pakete).

Aufruf:
  python tools/palette/farbabstand.py Common=96,150,78 Rare=64,120,200 Epic=150,92,190 [--nachbarn] [--nebel 0.43]

Ohne --nachbarn werden alle Paare gemessen, mit --nachbarn nur die in der Reihenfolge der Argumente benachbarten.
Ausgabe je Paar: Delta E 2000 (CIEDE2000, sRGB D65) normal und unter Protanopie, Deuteranopie, Tritanopie
(Simulation nach Machado, Oliveira, Fernandes 2009, Schweregrad 1,0, im linearen RGB). Das schlechteste der drei steht in "min".
Richtwerte (Pixel-Spiel, flache Flaechen): >= 20 sicher, 10 bis 20 brauchbar, < 10 knapp, < 5 verwechselbar.
Als Modul: farbabstand.de2000(rgb1, rgb2), farbabstand.simuliere(rgb, "deutan"), farbabstand.nebel(rgb, anteil).
"""
import math
import sys

NEBEL = (16, 11, 20)

# Machado et al. 2009, Schweregrad 1.0 (lineares RGB)
CVD = {
    "protan": ((0.152286, 1.052583, -0.204868), (0.114503, 0.786281, 0.099216), (-0.003882, -0.048116, 1.051998)),
    "deutan": ((0.367322, 0.860646, -0.227968), (0.280085, 0.672501, 0.047413), (-0.011820, 0.042940, 0.968881)),
    "tritan": ((1.255528, -0.076749, -0.178779), (-0.078411, 0.930809, 0.147602), (0.004733, 0.691367, 0.303900)),
}


def _lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def _gam(v):
    v = min(1.0, max(0.0, v))
    v = 12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055
    return v * 255.0


def simuliere(rgb, art):
    """sRGB (0..255) unter Farbsehschwaeche art ('protan', 'deutan', 'tritan'); None = unveraendert."""
    if art is None:
        return tuple(float(x) for x in rgb)
    l = [_lin(x) for x in rgb]
    m = CVD[art]
    return tuple(_gam(sum(m[i][j] * l[j] for j in range(3))) for i in range(3))


def nebel(rgb, anteil, hell=1.0):
    """Wie im Spiel: mischen(farbe * helligkeit, nebelfarbe, anteil)."""
    return tuple(c * hell * (1 - anteil) + n * anteil for c, n in zip(rgb, NEBEL))


def lab(rgb):
    r, g, b = (_lin(x) for x in rgb)
    x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047
    y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b
    z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883

    def f(t):
        return t ** (1 / 3) if t > 216 / 24389 else (24389 / 27 * t + 16) / 116
    fx, fy, fz = f(x), f(y), f(z)
    return 116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz)


def de2000(c1, c2):
    L1, a1, b1 = lab(c1)
    L2, a2, b2 = lab(c2)
    C1, C2 = math.hypot(a1, b1), math.hypot(a2, b2)
    Cm = (C1 + C2) / 2
    G = 0.5 * (1 - math.sqrt(Cm ** 7 / (Cm ** 7 + 25 ** 7)))
    a1p, a2p = (1 + G) * a1, (1 + G) * a2
    C1p, C2p = math.hypot(a1p, b1), math.hypot(a2p, b2)
    h1 = math.degrees(math.atan2(b1, a1p)) % 360 if C1p else 0
    h2 = math.degrees(math.atan2(b2, a2p)) % 360 if C2p else 0
    dL, dC = L2 - L1, C2p - C1p
    if C1p * C2p == 0:
        dh = 0
    else:
        dh = h2 - h1
        dh = dh - 360 if dh > 180 else dh + 360 if dh < -180 else dh
    dH = 2 * math.sqrt(C1p * C2p) * math.sin(math.radians(dh / 2))
    Lm, Cpm = (L1 + L2) / 2, (C1p + C2p) / 2
    if C1p * C2p == 0:
        hm = h1 + h2
    elif abs(h1 - h2) <= 180:
        hm = (h1 + h2) / 2
    else:
        hm = (h1 + h2 + 360) / 2 if h1 + h2 < 360 else (h1 + h2 - 360) / 2
    T = (1 - 0.17 * math.cos(math.radians(hm - 30)) + 0.24 * math.cos(math.radians(2 * hm))
         + 0.32 * math.cos(math.radians(3 * hm + 6)) - 0.20 * math.cos(math.radians(4 * hm - 63)))
    dth = 30 * math.exp(-(((hm - 275) / 25) ** 2))
    Rc = 2 * math.sqrt(Cpm ** 7 / (Cpm ** 7 + 25 ** 7))
    Sl = 1 + 0.015 * (Lm - 50) ** 2 / math.sqrt(20 + (Lm - 50) ** 2)
    Sc, Sh = 1 + 0.045 * Cpm, 1 + 0.015 * Cpm * T
    Rt = -math.sin(math.radians(2 * dth)) * Rc
    return math.sqrt((dL / Sl) ** 2 + (dC / Sc) ** 2 + (dH / Sh) ** 2 + Rt * (dC / Sc) * (dH / Sh))


def de2000_cvd(c1, c2, art):
    return de2000(simuliere(c1, art), simuliere(c2, art))


def paar(c1, c2):
    """Dict: normal, protan, deutan, tritan, min (schlechtester der drei Sehschwaechen)."""
    d = {"normal": de2000(c1, c2)}
    for art in CVD:
        d[art] = de2000_cvd(c1, c2, art)
    d["min"] = min(d["protan"], d["deutan"], d["tritan"])
    return d


def luminanz(rgb):
    r, g, b = (_lin(x) for x in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def main(argv):
    nachbarn = "--nachbarn" in argv
    anteil = None
    if "--nebel" in argv:
        anteil = float(argv[argv.index("--nebel") + 1])
    namen, farben = [], []
    skip = False
    for i, a in enumerate(argv):
        if skip:
            skip = False
            continue
        if a == "--nebel":
            skip = True
            continue
        if a.startswith("--") or "=" not in a:
            continue
        n, v = a.split("=", 1)
        namen.append(n)
        farben.append(tuple(int(x) for x in v.split(",")))
    if len(farben) < 2:
        print(__doc__)
        return 1
    if anteil is not None:
        farben = [nebel(c, anteil) for c in farben]
    paare = [(i, i + 1) for i in range(len(farben) - 1)] if nachbarn else \
            [(i, j) for i in range(len(farben)) for j in range(i + 1, len(farben))]
    print("%-22s %7s %7s %7s %7s %7s" % ("Paar", "normal", "protan", "deutan", "tritan", "min"))
    for i, j in paare:
        d = paar(farben[i], farben[j])
        print("%-22s %7.1f %7.1f %7.1f %7.1f %7.1f" % (namen[i] + " - " + namen[j], d["normal"], d["protan"], d["deutan"], d["tritan"], d["min"]))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
