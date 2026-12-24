"""Atlas des Gruftwaechters O1 (Issue #1445): Stoffe je Insel, dann Verdeckung und Licht als Palettenstufen.

atlas(L, ao, namen, inseln, schatten) -> (Ruhebild, Ansagebild), je 128 x 128 x 3 (0..255), Zeile 0 unten. Das Ansagebild
unterscheidet sich nur in den Texeln der Augenscheibe.
"""
import json
import math
import os

import numpy as np

import textur_bausteine as tb

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
HK = [(16, 25, 20), (40, 58, 43), (72, 89, 67), (109, 118, 96), (140, 148, 115), (170, 172, 139), (195, 192, 164)]
EI = [(20, 18, 28), (38, 36, 56), (55, 57, 84), (73, 83, 112), (92, 112, 140), (126, 144, 165)]
HO = [(30, 19, 26), (52, 27, 34), (80, 41, 37), (110, 76, 46), (138, 99, 58)]
ME = [(38, 21, 13), (74, 44, 23), (111, 70, 31), (149, 100, 39), (188, 135, 45), (214, 170, 64), (227, 202, 111)]
ST = [(18, 17, 34), (23, 24, 48), (30, 34, 62), (36, 45, 76), (60, 75, 116)]
ROT = [(150, 20, 30), (200, 30, 40), (225, 58, 48)]
REIHEN = {"HK": HK, "EI": EI, "HO": HO, "ME": ME, "ST": ST}


def palette_pruefen():
    d = json.load(open(os.path.join(WURZEL, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
    alle = {tuple(f) for k in ("grund", "akzent") for r in d[k] for f in r["farben"]}
    fremd = [f for r in list(REIHEN.values()) + [ROT] for f in r if f not in alle]
    if fremd:
        raise SystemExit("nicht in der Hauptpalette: %s" % fremd)


class Bild:
    def __init__(self, res):
        self.reihe = np.full((res, res), "HK", dtype="<U2")
        self.wert = np.full((res, res), 2.0)
        self.kraft = np.ones((res, res))            # wie stark Licht und Verdeckung wirken

    def setzen(self, maske, reihe, wert, kraft=None):
        self.reihe[maske] = reihe
        self.wert[maske] = wert[maske] if isinstance(wert, np.ndarray) else wert
        if kraft is not None:
            self.kraft[maske] = kraft


def binden(s, breite, quer, seed=0, schatten=.030):
    """Binden: s = Meter quer zur Wicklung, quer = Lauf entlang der Binde. Ruhige helle Lagen mit eigenem Ton, darunter ein
    schmaler Schatten; nur jede fuenfte Lage klafft und zeigt das dunkle Futter - sonst liest es sich als Tarnmuster."""
    n = np.floor(s / breite)
    f = s / breite - n
    q = (n.astype(int) * 3 + seed) % 5
    w = 4.6 + np.array([0.0, .4, -.45, .2, -.2])[q]
    w = np.where(s - n * breite < schatten, np.where(q == 2, 2.2, 3.3), w)
    return w, n


def steppung(u_texel, bahn=5):
    """Steppwams: senkrechte Bahnen, Naht dunkel, daneben Lichtkante."""
    k = np.mod(u_texel, bahn)
    return np.where(k == 0, .4, np.where(k == 1, 1.9, 1.5))


def ketten(i, j):
    """Kettengewebe: Ringreihen aus drei Texeln; die Fuge wechselt alle zwei Texel leicht, je Reihe versetzt. Lange dunkle
    Fugen mit seltenen Luecken lesen sich als Ziegelmauer."""
    n, f = j // 3, np.mod(j, 3)
    return np.where(f == 0, np.where(np.mod(i // 2 + n, 2) == 0, 1.3, 2.0), 2.3)


def atlas(L, ao, namen, inseln, schatten=True):
    palette_pruefen()
    res = L["res"]
    voll = L["obj"] >= 0
    x, y, z = L["P"][..., 0], L["P"][..., 2], -L["P"][..., 1]
    nx, ny, nz = L["N"][..., 0], L["N"][..., 2], -L["N"][..., 1]
    J, I = np.mgrid[0:res, 0:res]
    B = Bild(res)
    r = np.random.default_rng(5)

    def insel(name):
        x0, y0, b, h = inseln[name]
        m = (I >= x0) & (I < x0 + b) & (J >= y0) & (J < y0 + h)
        return m, I - x0, J - y0, b, h

    def riss(n, laenge, seed):
        """je Lage n ein anderes Ende: unregelmaessig gerissener Rand statt gerader Naht."""
        t = np.random.default_rng(seed).uniform(-1, 1, 64)
        return laenge * t[(n.astype(int)) % 64]

    # --- Rumpf: Steppwams, darueber Binden von der linken Huefte ueber Brust und rechte Schulter
    m, i, j, b, h = insel("torso")
    B.setzen(m, "HK", steppung(i + 2))
    s = y - .20 * x * np.sign(z + .001)
    w, n = binden(s, .150, x, 0, .036)
    rand = np.where(z > 0, -.24, .16) + riss(n, .07, 1)
    B.setzen(m & (x > rand) & (y > 1.14), "HK", w)
    naht = m & (np.abs(x - rand) < .022) & (y > 1.14)
    B.setzen(naht, "HK", 1.0)
    # --- Arme: rechts Binden bis zur Manschette, links Steppaermel; Manschetten aus Leder mit Eisenrand
    for seite, sx in (("r", 1), ("l", -1)):
        m, i, j, b, h = insel(f"upper_{seite}")
        if sx > 0:
            B.setzen(m, "HK", binden(y - .16 * (x - .6), .115, x, 1, .030)[0])
        else:
            B.setzen(m, "HK", steppung(i, 4))
        m, i, j, b, h = insel(f"fore_{seite}")
        if sx > 0:
            B.setzen(m, "HK", binden((h - j) * .024, .096, x, 0, .024)[0])
        else:
            B.setzen(m, "HK", steppung(i, 4))
        leder = m & (j < h * .46)
        k = np.mod(i, 7)
        B.setzen(leder, "HO", np.where(k == 0, .9, np.where(k == 1, 2.6, 2.0)))
        B.setzen(m & (np.abs(j - h * .46) <= 1.2), "EI", np.where(j > h * .46, 3.6, 2.3))
        B.setzen(m & (j < 2), "EI", 2.6)
        B.setzen(m & (j == int(h * .24)), "HO", .6)
    # --- Beine: links Binden, rechts Steppbeinling; Stulpen
    for seite, sx in (("r", 1), ("l", -1)):
        m, i, j, b, h = insel(f"thigh_{seite}")
        m2, i2, j2, b2, h2 = insel(f"shin_{seite}")
        if sx < 0:
            B.setzen(m, "HK", binden(y + .10 * (x + .25), .130, x, 3, .036)[0])
            B.setzen(m2, "HK", binden(y - .10 * (x + .25), .125, x, 4, .036)[0])
        else:
            B.setzen(m, "HK", steppung(i, 4))
            B.setzen(m2, "HK", steppung(i2, 4))
        stulpe = m2 & (y < .352)
        B.setzen(stulpe, "HO", np.where(np.mod(i2, 8) == 0, .8, 2.0))
        B.setzen(m2 & (y < .352) & (y > .318), "HO", 3.0)
        B.setzen(m2 & (y < .225) & (y > .185), "HO", .8)
        B.setzen(m2 & (y < .225) & (y > .185) & (nz > .75), "ME", 3.6)
    # --- Stiefel
    m, i, j, b, h = insel("foot")
    B.setzen(m, "HO", 2.0)
    B.setzen(m & (z > .20), "HO", 2.5)
    B.setzen(m & (np.abs(z - .10) < .018), "HO", .9)
    B.setzen(m & (np.abs(z + .02) < .02) & (y > .05), "HO", .8)
    B.setzen(m & (y < .042), "HO", .2)
    # --- Haende: verwelkte Haut, Sehnen, dunkle Naegel
    for name in ("palm_r", "palm_l"):
        m, i, j, b, h = insel(name)
        B.setzen(m, "HK", np.where(np.mod(i, 4) == 0, 2.0, 3.0))
        B.setzen(m & (j < 2), "HK", 2.0)
    m, i, j, b, h = insel("finger")
    B.setzen(m, "HK", 3.0)
    for a in (6, 10):                               # Knoechel hell, Falte dunkel davor
        B.setzen(m & (j == a), "HK", 2.45)
        B.setzen(m & (j == a - 1), "HK", 3.5)
    B.setzen(m & ((i == 0) | (i >= 6)), "HK", 2.2)
    B.setzen(m & (j >= 14), "HK", .8)
    m, i, j, b, h = insel("thumb")
    B.setzen(m, "HK", 3.0)
    B.setzen(m & ((j == 8) | (j == 7)), "HK", 3.9)
    B.setzen(m & ((i == 0) | (i >= 6)), "HK", 1.7)
    B.setzen(m & (j >= 14), "HK", .8)
    # --- Kettenhaube und Kragen
    for name in ("hood", "mantle"):
        m, i, j, b, h = insel(name)
        B.setzen(m, "EI", ketten(i, j))
    m, i, j, b, h = insel("hood")
    B.setzen(m & (y > 2.146) & (y < 2.190) & (z > .26) & (np.abs(x) < .112), "EI", 3.7)     # Rand ueber der Stirn
    m, i, j, b, h = insel("mantle")
    # Am Kragen sind die Texel gross: einzelne Ringe im Wechsel statt breiter Fugen, sonst liest er sich als Lochblech
    B.setzen(m, "EI", np.where(np.mod(j, 2) == 0, np.where(np.mod(i + j // 2, 2) == 0, 1.55, 2.45), 2.3))
    B.setzen(m & (j < 1), "EI", 3.4)
    # --- Gesicht: eingefallene Haut; Brauen, Augenhoehlen, Nasenloch und Wangen als grosse Formen
    m, i, j, b, h = insel("face")
    fx, fy = i + .5 - b / 2, j + .5
    a = np.abs(fx)
    hk = np.full((res, res), 4.3)
    hk = np.where(a > 13.5, 2.6, hk)
    hk = np.where((fy < 12) & (a > 6.5 - .25 * (fy - 5)), 2.2, hk)      # hohle Wange, nach oben breiter
    hk = np.where((fy < 15) & (fy >= 12) & (a > 4), 5.3, hk)            # Jochbein
    hk = np.where(fy > 24, 4.6, hk)                                     # Stirn unter der Haube
    hk = np.where((a < 2) & (fy > 13), 5.2, hk)                         # Nasenruecken
    schraeg = fy - 19.2 - .16 * (a - 8)                                 # Hoehlen und Brauen fallen zur Nase ab: streng
    e = ((a - 8) / 6.0) ** 2 + (schraeg / 4.7) ** 2
    hk = np.where((np.abs(schraeg - 5.0) < 1.1) & (a > 2) & (a < 13), 5.4, hk)
    hk = np.where(e < 1.0, 1.2, hk)
    hk = np.where(e < .68, -1.0, hk)
    hk = np.where((a < 2.6) & (a > .4) & (fy > 9.5) & (fy < 13), .3, hk)  # Nasenloch
    hk = np.where((a < 7) & (fy > 7) & (fy < 9), 3.4, hk)               # Oberlippe, eingetrocknet
    hk = np.where((a < 6) & (j == 6), .2, hk)                           # Mund: ein gerader Strich, kein Grinsen
    hk = np.where((a < 5) & (fy < 5) & (fy > 2), 4.6, hk)               # Kinn
    hk = np.where(fy < 2, 1.6, hk)
    hk = np.where((fx > 4) & (fx < 12) & (np.abs(fy - 11 + .7 * (fx - 8)) < 1), 1.8, hk)   # Narbe auf der rechten Wange
    B.setzen(m, "HK", hk, .55)
    # --- Augenscheibe
    m, i, j, b, h = insel("eye")
    ex, ey = i + .5 - b / 2, j + .5 - h / 2
    d = np.maximum(np.abs(ex) / (b / 2), np.abs(ey) / (h / 2))
    B.setzen(m, "EI", np.where(d > .8, 1.0, np.where(d > .45, 3.0, 5.0)), 0)
    auge, augentiefe = m, d
    # --- Schoss, Streifen, Marken
    m, i, j, b, h = insel("skirt")
    k = np.mod(i, 6)
    B.setzen(m, "HK", np.where(k == 0, .8, np.where(k == 1, 2.3, 1.9)))
    B.setzen(m & (j < 2 + (np.mod(i, 5) < 2)), "HK", .9)
    for name in ("strip_a", "strip_b"):
        m, i, j, b, h = insel(name)
        B.setzen(m, "ST", 2.8)
        B.setzen(m & ((i == 0) | (i == 7)), "ST", 4.0)
        B.setzen(m & (np.abs(i - 3.5) <= 1), "ME", np.where(np.mod(j, 7) < 1, 1.0, 3.2))
        B.setzen(m & (j < 4), "ST", 1.0)
        B.setzen(m & (j < 4) & (np.abs(i - 3.5) <= 1), "ME", 1.2)
    m, i, j, b, h = insel("tag")
    B.setzen(m, "ME", 3.2)
    B.setzen(m & ((i == 0) | (j == h - 1)), "ME", 4.6)
    B.setzen(m & ((i == b - 1) | (j == 0)), "ME", 1.4)
    B.setzen(m & (i >= 2) & (i <= 5) & ((j == 7) | (j == 4)), "ME", .8)
    # --- Guertel, Messing, Eisen, Kette
    m, i, j, b, h = insel("belt")
    B.setzen(m, "HO", np.where(j >= h - 1, 3.0, np.where(j < 1, .6, 2.0)))
    B.setzen(m & (np.mod(i, 8) < 2) & (j >= 2) & (j <= 3), "ME", 3.4)
    m, i, j, b, h = insel("brass")
    d = np.maximum(np.abs(i + .5 - b / 2), np.abs(j + .5 - h / 2))
    B.setzen(m, "ME", np.where(d > 4.6, 1.6, np.where(d > 3.4, 4.6, 3.4)))
    B.setzen(m & (((i >= 5) & (i <= 6) & (j >= 3) & (j <= 8)) | ((j >= 6) & (j <= 7) & (i >= 4) & (i <= 7))), "ME", 1.0)
    m, i, j, b, h = insel("iron")
    B.setzen(m, "EI", 2.6)
    m, i, j, b, h = insel("pauldron")
    B.setzen(m, "EI", 2.7)
    kante = np.array([0, 0, 0, 1, 2, 0, 1, 2, 0, 0, 1, 2, 0, 0, 0, 0])
    B.setzen(m & (np.take(kante, np.clip(j, 0, 15)) == 9), "EI", 1)
    for yk in (1.735, 1.655, 1.575):
        B.setzen(m & (np.abs(y - yk - .012) < .016), "EI", 4.3)
        B.setzen(m & (np.abs(y - yk + .012) < .009), "EI", .6)
    fleck = tb.rauschen3(np.stack([x, y, z], -1).reshape(-1, 3), 9.0, 4).reshape(res, res)
    B.setzen(m & (fleck > .42), "HO", 2.6)
    m, i, j, b, h = insel("knee")
    B.setzen(m, "EI", 3.0)
    B.setzen(m & (np.abs(i - b / 2 + .5) < 1.2), "EI", 4.6)
    B.setzen(m & (j < 2), "EI", 1.6)
    m, i, j, b, h = insel("chain")
    glied = np.mod(j, 8)
    hell = np.where((i >= 2) & (i <= 5), 3.7, 2.4)
    B.setzen(m, "EI", np.where(glied < 2, .9, np.where(glied == 7, hell + .8, hell)))
    B.setzen(m & (glied >= 4) & (glied <= 5) & (i >= 3) & (i <= 4), "EI", .9)
    B.setzen(m & ((i == 0) | (i == 7)), "EI", .9)
    # --- Stab und Laterne
    m, i, j, b, h = insel("pole")
    B.setzen(m, "HO", np.where(np.mod(i, 3) == 0, 1.1, np.where(np.mod(i, 3) == 1, 2.5, 2.0)))
    B.setzen(m & (y < .137), "EI", 2.6)
    B.setzen(m & (y > 1.72), "EI", 2.4)
    B.setzen(m & (np.abs(y - 1.70) < .03), "ME", 3.4)
    m, i, j, b, h = insel("lantern")
    yl = y - 1.90
    B.setzen(m, "EI", 2.4)
    winkel = np.mod(np.arctan2(x - .70, z - .66) / (math.pi / 3) + .5, 1.0)
    mitte = np.abs(winkel - .5)
    glas = m & (yl > .078) & (yl < .338) & (mitte < .37)
    licht = 6.0 - 2.4 * np.maximum(np.abs(yl - .20) / .14, mitte / .37) ** 2
    B.setzen(glas, "ME", licht, 0)
    B.setzen(m & (yl > .19) & (yl < .215), "EI", 1.6)
    B.setzen(m & (yl >= .345) & (yl < .47), "ME", np.where(mitte > .40, 4.2, 2.6))
    B.setzen(m & (yl >= .345) & (yl < .37), "ME", 1.4)

    # --- Licht, Verdeckung, Schmutz am Saum -> Palettenstufen
    v = B.wert.copy()
    if schatten:
        t = .75 * np.maximum(ny, 0) - .95 * np.maximum(-ny, 0) + .25 * nz
        # Unter dem Schoss: beim Ausschwung kommen Schenkelansatz und Becken hervor, fast schwarz waeren sie ein Loch
        unter = insel("thigh_l")[0] | insel("thigh_r")[0] | (insel("torso")[0] & (y < 1.05))
        ao = np.where(unter & (y > .74), np.minimum(ao, .34), ao)
        v += B.kraft * (t - 3.0 * np.maximum(ao - .10, 0) - 1.1 * np.clip((.30 - y) / .30, 0, 1))
    rgb = np.zeros((res, res, 3))
    for name, reihe in REIHEN.items():
        q = B.reihe == name
        st = np.clip(np.rint(v), 0, len(reihe) - 1).astype(int)
        if name == "HK":
            unten = 0
            st = np.maximum(st, unten)
        rgb[q] = np.array(reihe, float)[st][q]
    rgb = tb.ausbluten(rgb * voll[..., None], voll, 3)
    leer = rgb.sum(-1) == 0
    rgb[leer] = EI[0]
    rot = rgb.copy()
    stufe = np.where(augentiefe > .8, 0, np.where(augentiefe > .45, 1, 2))
    rot[auge] = np.array(ROT, float)[stufe][auge]
    return rgb, rot
