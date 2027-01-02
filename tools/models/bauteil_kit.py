"""Bausatz fuer grosse Raumteile (Gewoelbe, Emporen, Treppen, Gelaender; Issue #1401): Koerper aus Vielecken, ein Atlas
mit fester Texeldichte und gebackene Schattierung, alles nur in Stufen der Palette.

Anders als psx.Part malt der Bausatz die Textur nicht als Bild vorab, sondern je Texel aus der Lage auf dem Bauteil:
Jeder Texel kennt Ort und Normale, liest dort das Muster seiner Art (Quader, Kappe, Rippe, Trommel, Brett, Eisen ...) als
Palettenstufe und geht dann um ganze Stufen hinunter (Verdeckung, Schlagschatten, Schmutz am Boden) oder hinauf
(Lichtkante). So laufen Fugen ueber Flaechen weiter und Schatten sitzen da, wo die Teile sich beruehren (Art Bible, Regel 33).

Achsen wie im Spiel: x seitlich, y oben, z vorn, Meter. Ein `Stueck` besteht aus geschlossenen Koerpern (Regel 21).
Flaechen mit demselben `insel`-Schluessel teilen sich ihren Platz im Atlas (Spiegelungen, Wiederholungen); gebacken wird
fuer die erste. Wird importiert (Blender-Python), selbst kein Probestueck.
"""

import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

import psx  # noqa: E402

DICHTE = 64                       # Pixel je Meter, wie die Wandkacheln (Regel 36)
RAND = 1                          # Pixel Rand je Insel (ungefiltert reicht einer)
MAX_PIXEL, MAX_SEITE = 131072, 512
AO_WEITE, AO_STRAHLEN = 0.75, 28


# --- Palette ---------------------------------------------------------------------------------------------------------

def reihen():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        data = json.load(f)
    return {r["name"]: [tuple(c) for c in r["farben"]] for r in data["grund"] + data["akzent"]}


REIHEN = reihen()
# Holz und Eisen der Bauteile haben in der Hauptpalette keine Reihe. Ihre abgenommenen Toene stehen als eigene Reihen im
# Probestueck (PALETTE_BAUTEILE, Issue #1454), wie die Prop-Palette:
#   Bauteil Holz    das Holz der Tuerfluegel (Farbregel 7), zwei bis drei Werte tiefer im Gruen (Runde 3: grosse Holzflaechen
#                   wirkten neben dem rosigen Stein sonst gelblich; weiter ins Rote, (72, 46, 32), war zu viel). Reihe Holz
#                   wird im Laternenlicht rot, Altholz oliv.
#   Bauteil Eisen   sechs Zwischentoene genau zwischen "stein" und "rusteisen" (EISEN "mitte", Empfehlung): neutral bis leicht warm
# Zwei weitere Fassungen fuer Schmiedeeisen bleiben als Schalter (EISEN[0]), verglichen in #1401, Runde 3; das neutrale Gitter
# Eisen (Fallgitter K2) aus Runde 2 wirkte neben dem rosigen Stein gruenlich.
#   stein      dunkle Stufen der Hauptreihe Stein: ganz in der Palette, sieht aber aus wie duenner Stein
#   rusteisen  Reihe Rusteisen der Prop-Palette (#1399): neben dem Stein gelblich
PALETTE_BAUTEILE = os.path.join(ROOT, "design", "proben", "grafik", "gewoelbe-paket3-1401", "palette.json")


def bauteil_reihen():
    with open(PALETTE_BAUTEILE, encoding="utf-8") as f:
        return {r["name"]: [tuple(c) for c in r["farben"]] for r in json.load(f)["akzent"]}


BAUTEIL = bauteil_reihen()
REIHEN["Bauteil Holz"] = BAUTEIL["Bauteil Holz"]
ROST = BAUTEIL["Bauteil Rost"]
_STEIN = [(16, 11, 20), (38, 34, 40), (52, 46, 54), (71, 61, 66), (95, 81, 88), (123, 105, 113)]
_RUSTEISEN = [(20, 19, 22), (34, 32, 35), (50, 47, 49), (69, 64, 63), (92, 85, 80), (119, 111, 102)]
REIHEN["Eisen stein"] = _STEIN + ROST
REIHEN["Eisen rusteisen"] = _RUSTEISEN + ROST
REIHEN["Eisen mitte"] = BAUTEIL["Bauteil Eisen"] + ROST
EISEN = ["mitte"]


def boden_stufen(datei="catacomb_floor.png"):
    """Bodenkachel des Spiels als Stein-Stufen (64 x 64, Zeile 0 = unten)."""
    im = bpy.data.images.load(os.path.join(ROOT, "assets", "textures", datei), check_existing=False)
    w, h = im.size
    a = np.round(np.array(im.pixels[:]).reshape(h, w, 4)[..., :3] * 255).astype(int)
    bpy.data.images.remove(im)
    stein = np.array(REIHEN["Stein"])
    return ((a[:, :, None, :] - stein) ** 2).sum(-1).argmin(-1)


# --- Zufall je Zelle (fest, ohne Zustand) ------------------------------------------------------------------------------

def zufall(*zellen, samen=0):
    h = np.full(np.broadcast(*zellen).shape, 2166136261 ^ (samen * 7919), dtype=np.uint64)
    for z in zellen:
        h = ((h ^ (np.asarray(z).astype(np.int64) & 0xFFFFFFFF).astype(np.uint64)) * np.uint64(16777619)) & np.uint64(0xFFFFFFFF)
        h ^= h >> np.uint64(13)
        h = (h * np.uint64(1274126177)) & np.uint64(0xFFFFFFFF)
        h ^= h >> np.uint64(16)
    return h.astype(float) / 4294967296.0


def flecken(U, V, dichte, samen):
    """Koernung in Feldern von 2 x 2 Texeln: -1, 0, +1; dazu groessere Wolken von 8 Texeln (Regel 33: nie feiner)."""
    a = zufall(np.floor(U * dichte / 2), np.floor(V * dichte / 2), samen=samen)
    b = zufall(np.floor(U * dichte / 8), np.floor(V * dichte / 6), samen=samen + 1)
    return np.where(a + 0.35 * (b - 0.5) < 0.13, -1, np.where(a + 0.35 * (b - 0.5) > 0.90, 1, 0))


# --- Muster: (U, V in Metern, Ort, Normale, Dichte) -> Stufe ------------------------------------------------------------

def mauer(U, V, dichte, basis, lage=0.25, laenge=0.75, fuge=-5, samen=1, versatz=True, ton=1):
    """Mauerwerk: Lagerfugen alle `lage`, Stossfugen versetzt; Stein oben heller, unten dunkler; Ton je Stein."""
    reihe = np.floor(V / lage + 1e-6)
    ver = (reihe % 2) * 0.5 * laenge + np.round(zufall(reihe, samen=samen) * 3 - 1.5) / 16 if versatz else 0 * reihe
    x = (U + ver) / laenge
    stein = np.floor(x + 1e-6)
    fu, fv = (x - stein) * laenge * dichte, (V / lage - reihe) * lage * dichte
    z = zufall(reihe, stein, samen=samen + 5)
    s = basis + np.where(z < 0.25, -ton, np.where(z > 0.75, ton, 0)) + flecken(U, V, dichte, samen + 9)
    hoehe = lage * dichte
    s = np.where(fv > hoehe - 1.01, s + 2, s)
    s = np.where((fv >= 1) & (fv < 2), s - 1, s)
    s = np.where((fu >= 1) & (fu < 2), s + 1, s)
    offen = zufall(np.floor(U * dichte / 6), reihe, samen=samen + 3)
    return np.where((fv < 1) | (fu < 1), np.where(offen > 0.12, basis + fuge, basis - 2), s)


def welle(x, y, *zellen, samen=0):
    """Weiches Rauschen -1..1 ueber dem Einheitsgitter; zellen = weitere ganze Zahlen (Brett), die den Verlauf trennen."""
    i, j = np.floor(x), np.floor(y)
    a, b = x - i, y - j
    a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    z = lambda k, l: zufall(i + k, j + l, *zellen, samen=samen)                                       # noqa: E731
    return 2 * ((z(0, 0) * (1 - a) + z(1, 0) * a) * (1 - b) + (z(0, 1) * (1 - a) + z(1, 1) * a) * b) - 1


# Zwei Fassungen der Holzmalerei (#1401, Runde 3). maser: Hub der Maserung in Stufen, aeste: Anteil der 0,9-m-Abschnitte mit Ast,
# risse: Anteil der Brettenden mit Riss, ton: Unterschied zwischen den Brettern, kante: Anteil heller, abgenutzter Kanten.
HOLZFASSUNGEN = {
    "massvoll": dict(maser=1.0, aeste=0.22, risse=0.30, ton=0.55, kante=0.35, tief=-1),
    "detailliert": dict(maser=1.75, aeste=0.50, risse=0.70, ton=0.8, kante=0.6, tief=-2),
}
HOLZ = ["detailliert"]


def maser(U, V, d, grund, breite=99.0, laenge=0, samen=3, naegel=0.0, runden=1, dichte=1.0):
    """Gemaltes Holz in nahen Stufen: U laeuft mit der Faser. Jedes Brett hat eigene Maserung, die um seine Aeste herumlaeuft,
    Risse von den Enden her, eine helle abgenutzte Kante, eine Schattenkante an der Fuge und auf Wunsch Naegel ueber den Balken.
    laenge: Bretter gestossen (sonst ein Balken von Rand zu Rand der Insel); runden: nach so vielen Brettern wiederholt es sich."""
    q = HOLZFASSUNGEN[HOLZ[0]]
    reihe = np.floor(V / breite + 1e-6)
    if laenge:
        x = (U + np.round(zufall(reihe, samen=samen) * laenge * 8) / 8) / laenge
        stoss = np.floor(x + 1e-6)
        fu, lang = (x - stoss) * laenge * d, laenge * d
        stoss = stoss % runden
        fv, hoch = (V / breite - reihe) * breite * d, breite * d
    else:
        stoss = 0 * U
        reihe = 0 * U + np.floor(V.min() * 100)
        fu, lang = (U - U.min()) * d, (U.max() - U.min()) * d
        fv, hoch = (V - V.min()) * d, (V.max() - V.min()) * d
    fu, fv = np.floor(fu + 1e-4) + 0.5, np.floor(fv + 1e-4) + 0.5
    b = (reihe, stoss)
    # Aeste: je Abschnitt hoechstens einer; die Fasern weichen ihm aus
    ab = 56.0
    zelle = np.floor(fu / ab)
    da = zufall(zelle, *b, samen=samen + 21) < q["aeste"]
    ku = (zelle + 0.35 + 0.3 * zufall(zelle, *b, samen=samen + 22)) * ab
    kv = hoch * (0.25 + 0.5 * zufall(zelle, *b, samen=samen + 23))
    gross = 1.1 + 1.1 * zufall(zelle, *b, samen=samen + 24)
    du, dv = fu - ku, fv - kv
    aus = np.where(da, (gross + 1.2) * np.exp(-(du / (7 + 3 * gross)) ** 2) * np.exp(-np.abs(dv) / 7), 0)
    h = dv - np.sign(dv) * np.minimum(np.abs(dv), aus) + kv + 2.2 * welle(fu / 44, 0 * fu, *b, samen=samen + 25)
    # Fasern: Linien gleicher Hoehe h, in langen Stuecken staerker und schwaecher
    m = 0.62 * welle(h / 1.9, fu / 90, *b, samen=samen + 26) + 0.55 * welle(h / 3.6, fu / 34, *b, samen=samen + 27)
    s = grund + (zufall(*b, samen=samen + 28) * 2 - 1) * q["ton"] + q["maser"] * dichte * m * 1.25
    s = np.clip(np.round(s), max(2, grund + q["tief"]), grund + 2)
    r = np.hypot(du / 1.5, dv)
    s = np.where(da & (r < gross + 1), grund, s)
    s = np.where(da & (r < gross), 2, s)
    s = np.where(da & (r < gross - 1.2), 1, s)
    # Kanten: oben abgenutzt und heller, unten Schatten der Fuge
    if laenge:
        s = np.where((fv > 1) & (fv < 2) & (zufall(np.floor(fu / 9), *b, samen=samen + 29) < q["kante"]), s + 1, s)
        s = np.where(fv > hoch - 1, s - 1, s)
    # Risse von den Enden her
    for ende, e in ((fu, 0), (lang - fu, 1)):
        w = 5 + 20 * zufall(*b, samen=samen + 30 + e) ** 2
        rv = hoch * (0.2 + 0.6 * zufall(*b, samen=samen + 32 + e)) + np.round(0.9 * welle(fu / 16, 0 * fu, *b, samen=samen + 34))
        hier = (zufall(*b, samen=samen + 36 + e) < q["risse"]) & (ende < w)
        s = np.where(hier & (np.abs(fv - rv) < 0.51), np.where(ende < 0.45 * w, 1, 2), s)
        s = np.where(hier & (fv - rv >= 0.51) & (fv - rv < 1.51), s + 1, s)
    if naegel:
        nu = np.floor((U / naegel % 1 - 0.5) * naegel * d + 1e-4)                   # Balken in der Mitte jedes Abschnitts
        for k, ort in enumerate((0.24, 0.76)):
            nv = np.floor(fv) - np.floor(hoch * ort)
            n = nu - np.round(1.4 * zufall(np.floor(U / naegel), *b, samen=samen + 38 + k))     # von Hand gesetzt, nicht auf Schnur
            s = np.where((np.abs(n) < 2) & (np.abs(nv) < 1) | (n == 0) & (nv == 1), np.minimum(s, grund - 1), s)
            s = np.where((n == 0) & (nv == 0), 1, s)
    if laenge:
        s = np.where(fv < 1, 1, s)
        s = np.where(fu < 1, 1, s)
        s = np.where((fu > 1) & (fu < 2) & (fv > 1), np.maximum(s - 1, 2), s)
    return s


def eisen(U, V, N, d, stab=False):
    """Geschmiedetes Eisen: Hammerschlaege als flache Felder, Ober- und Schmalseiten eine Stufe heller. stab: U laeuft am Stab
    entlang; dann liegt auf einer Laengskante ein durchgehendes Licht und auf der anderen Schatten. So steht der Stab auch 9 m
    entfernt vor dunklem wie vor hellem Grund, ohne dass er leuchtet."""
    seite = (N[..., 1] > 0.6) | (np.abs(N[..., 0]) > 0.7)
    s = np.where(seite, 4, 3)
    if not stab:
        return s + (zufall(np.floor(U * d / 6), np.floor(V * d / 4), samen=95) > 0.8) - (zufall(np.floor(U * d / 5), np.floor(V * d / 4), samen=96) > 0.86)
    v = np.floor((V - V.min()) * d + 1e-4) - RAND
    n = np.floor((V.max() - V.min()) * d + 1e-4) + 1 - 2 * RAND
    u = np.floor((U - U.min()) * d + 1e-4)
    schlag = zufall(np.floor((u + 2 * v) / 6), np.floor(v / 3), int(n), samen=97)
    s = s + (schlag > 0.82) - (schlag < 0.14)
    s = np.where(v < 2, np.where(zufall(np.floor(u / 7), int(n), samen=98) < 0.85, 5, 4), s)
    return np.where(v >= n - 1, 2, s)


def stirnholz(U, V, d, grund, samen=5):
    """Balkenkopf: Jahresringe um ein Mark neben der Mitte, ein Trockenriss vom Mark zum Rand."""
    u, v = np.floor((U - U.min()) * d) + 0.5, np.floor((V - V.min()) * d) + 0.5
    b, t = u.max() + 0.5, v.max() + 0.5
    mu, mv = b * 0.4, t * 0.42
    r = np.hypot(u - mu, v - mv) + 0.5 * welle(u / 5, v / 5, samen=samen)
    s = grund + np.where((r / 2.6) % 1 < 0.42, -1, np.where((r / 5.2) % 1 > 0.7, 1, 0))
    w = np.arctan2(v - mv, u - mu)
    s = np.where((np.abs(w - 0.7) * r < 0.6) & (r > 1), 2, s)
    return np.where(r < 1.1, 1, np.maximum(s, 2))


def laufspur(P, d, halb):
    """+1 in der ausgetretenen Mitte (|x| < halb), mit ausgefranstem Rand."""
    x = np.abs(P[..., 0]) + 0.14 * (zufall(np.floor(P[..., 0] * d / 8), np.floor(P[..., 2] * d / 2), samen=63) - 0.5)
    return np.where(x < halb, 1, np.where(x > halb + 0.22, -1, 0))


BODEN = {}


def m_boden(U, V, P, N, d):
    if "a" not in BODEN:
        BODEN["a"] = boden_stufen()
    t = BODEN["a"]
    return t[np.floor(V * 64).astype(int) % 64, np.floor(U * 64).astype(int) % 64]


def stern(P, dichte):
    """Schlussstein von unten: achtstrahliger Stern, erhaben (hell) auf vertieftem Grund, mit Rand (Regel: Stern der Welt)."""
    x, z = P[..., 0], P[..., 2]
    r, a = np.hypot(x, z), np.arctan2(z, x)
    gross = np.abs((a / (math.pi / 2) + 0.5) % 1 - 0.5) * math.pi / 2          # Winkel zum naechsten Hauptstrahl
    klein = np.abs((a / (math.pi / 2)) % 1 - 0.5) * math.pi / 2                # zum naechsten Nebenstrahl
    rand = np.max(r) * 0.80
    strahl = (r * np.sin(gross) < 0.075 * (1 - r / (rand * 0.98))) | (r * np.sin(klein) < 0.055 * (1 - r / (rand * 0.66)))
    s = np.where(strahl | (r < 0.06), 13, 7)
    return np.where(r > rand, 11, s)


def tritt(U, V, P, d):
    """Stufenplatte, in der Laufspur (Mitte, |x| < 0,45) blank getreten, am Rand stumpf."""
    s = mauer(U, V, d, 10, lage=9, laenge=1.0, fuge=-6, samen=61, versatz=False)
    x = np.abs(P[..., 0]) + 0.12 * (zufall(np.floor(P[..., 0] * d / 6), np.floor(P[..., 2] * d / 5), samen=63) - 0.5)
    return s + np.where(x < 0.3, 2, np.where(x < 0.48, 1, -1))


ARTEN = {
    # Art: (Reihe, kleinste Stufe, groesste Stufe, Staerke der Verdeckung in Stufen, Lichtkante in Stufen, Muster)
    "quader": ("Stein", 1, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U, V, d, 8)),
    "stirn": ("Stein", 1, 13, 4.0, 2, lambda U, V, P, N, d: mauer(U, V, d, 7)),
    "kappe": ("Stein", 1, 12, 5.0, 0, lambda U, V, P, N, d: mauer(U, V, d, 7, laenge=0.5, fuge=-3, samen=21)),
    "rippe": ("Stein", 2, 14, 4.0, 3, lambda U, V, P, N, d: mauer(U + 40, V, d, 11, lage=0.5, laenge=99, fuge=-7,
                                                                  samen=31, versatz=False)),
    "trommel": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U + 40, V, d, 10, lage=0.5, laenge=99, fuge=-8,
                                                                    samen=41, versatz=False)),
    "glatt": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: 11 + flecken(U, V, d, 51)),
    "platte": ("Stein", 2, 14, 5.0, 3, lambda U, V, P, N, d: mauer(U, V, d, 10, lage=9, laenge=1.0, fuge=-6, samen=61,
                                                                   versatz=False)),
    "tritt": ("Stein", 2, 14, 4.0, 2, lambda U, V, P, N, d: tritt(U, V, P, d)),
    "boden": ("Stein", 1, 14, 4.0, 2, m_boden),
    # Holz. Letzter Wert: so tief dunkelt der Schatten hoechstens; nur gemalte Fugen, Risse und Naegel sind dunkler. Sonst
    # verschwinden Balkenunterseiten und Wangen im Raumlicht (Urteil zu Runde 2).
    "holz": ("Bauteil Holz", 0, 6, 1.4, 1, lambda U, V, P, N, d: maser(U, V, d, 4, samen=71), 2),
    "wange": ("Bauteil Holz", 0, 6, 1.6, 1, lambda U, V, P, N, d: maser(U, V, d, 4, samen=171, dichte=1.1), 2),
    "stufe": ("Bauteil Holz", 0, 6, 1.6, 1, lambda U, V, P, N, d: maser(U, V, d, 4, samen=271, dichte=0.8) + laufspur(P, d, 0.32) * (N[..., 1] > 0.6), 2),
    # Belag ohne Lichtkante: sie wuerde an jeder Modulfuge eine helle Linie quer durch den Boden ziehen
    "diele": ("Bauteil Holz", 0, 6, 1.3, 0, lambda U, V, P, N, d: maser(U, V, d, 4, breite=0.25, laenge=2.0, samen=81, naegel=0.5, runden=2), 2),
    "diele_u": ("Bauteil Holz", 0, 6, 1.6, 0, lambda U, V, P, N, d: maser(U, V, d, 4, breite=0.25, laenge=2.0, samen=91, dichte=0.8), 2),
    "fuge": ("Bauteil Holz", 0, 2, 0.6, 0, lambda U, V, P, N, d: 0 * U + 1),
    "hirn": ("Bauteil Holz", 0, 6, 1.3, 1, lambda U, V, P, N, d: stirnholz(U, V, d, 3), 2),
    "eisen": ("Eisen", 1, 5, 1.4, 1, lambda U, V, P, N, d: eisen(U, V, N, d)),
    "eisenstab": ("Eisen", 1, 5, 1.4, 0, lambda U, V, P, N, d: eisen(U, V, N, d, True)),
    "eisenfuss": ("Eisen", 2, 5, 1.0, 1, lambda U, V, P, N, d: eisen(U, V, N, d)),   # grosse Flaeche nah am Auge: weder schwarz noch Rostflecken
    "stern": ("Stein", 2, 14, 3.0, 2, lambda U, V, P, N, d: stern(P, d)),
    "verdeckt": ("Stein", 2, 2, 0.0, 0, lambda U, V, P, N, d: 0 * U + 2),
}


# --- Stueck --------------------------------------------------------------------------------------------------------------

def v3(p):
    return np.array(p, float)


class Stueck:
    def __init__(self, name):
        self.name = name
        self.flaechen = []           # dict: p, uv, insel, art, k (Koerper), dichte
        self.k = -1
        self.naht = []               # (Achse, Wert): hier stoesst das naechste gleiche Teil an, also keine Lichtkante
        self.anschlag = []           # (Koerper, ((Achse, Wert), ...)): Kante, an der ein anderer Koerper buendig anschliesst, ebenso

    def koerper(self):
        """Ab hier gehoeren die Flaechen zu einem neuen, fuer sich geschlossenen Koerper."""
        self.k += 1
        return self.k

    def f(self, p, art, uv=None, insel=None, dichte=1.0):
        """Flaeche (Reihenfolge der Ecken egal, Normalen richtet `fertig`). Ohne uv: eben abgewickelt, u waagerecht."""
        p = [v3(q) for q in p]
        off = (0.0, 0.0)
        if uv is None:
            n = np.zeros(3)
            for i in range(len(p)):
                a, b = p[i], p[(i + 1) % len(p)]
                n += np.cross(a, b)
            n /= max(np.linalg.norm(n), 1e-12)
            if abs(n[1]) > 0.95:
                tu, tv = v3((1, 0, 0)), v3((0, 0, 1))
            else:
                tu = np.cross((0, 1, 0), n)
                tu /= max(np.linalg.norm(tu), 1e-12)
                if tu[np.argmax(np.abs(tu))] < 0:
                    tu = -tu
                tv = np.cross(n, tu)
                tv = tv if tv[1] > 0 else -tv
            uv = [(float(q @ tu), float(q @ tv)) for q in p]
            if insel is not None:
                off = (min(u for u, _ in uv), min(v for _, v in uv))
                uv = [(u - off[0], v - off[1]) for u, v in uv]
        if art == "verdeckt":
            insel, uv, off = "verdeckt", [(0.02, 0.02)] * len(p), (0, 0)
        self.flaechen.append(dict(p=p, uv=[tuple(map(float, q)) for q in uv], insel=insel if insel is not None else len(self.flaechen),
                                  art=art, k=self.k, off=off, dichte=dichte))

    # -- Grundkoerper --
    def prisma(self, vieleck, weg, art, deckel=None, insel=None, dichte=1.0, seiten=None, faser=None):
        """Vieleck entlang `weg` ausgezogen, ein eigener Koerper. deckel: Art der beiden Enden; seiten: Art je Seite;
        faser: Richtung der Holzfaser (dann laeuft u dort entlang)."""
        self.koerper()
        a = [v3(p) for p in vieleck]
        b = [p + v3(weg) for p in a]
        n = len(a)
        for i in range(n):
            j = (i + 1) % n
            self._holz([a[i], a[j], b[j], b[i]], seiten[i] if seiten else art, None if insel is None else (insel, "s", i), dichte, faser)
        for m, e in ((0, a), (1, b)):
            self._holz(e, deckel or art, None if insel is None else (insel, "d"), dichte, faser if (deckel or art) == art else None)

    def _holz(self, p, art, insel, dichte, faser):
        if faser is None or art == "verdeckt":
            return self.f(p, art, insel=insel, dichte=dichte)
        t = v3(faser) / np.linalg.norm(faser)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        q = np.cross(n, t)
        if np.linalg.norm(q) < 1e-6 * max(1, np.linalg.norm(n)):
            return self.f(p, art, insel=insel, dichte=dichte)
        q /= np.linalg.norm(q)
        uv = [(float(x @ t), float(x @ q)) for x in p]
        mu, mv = min(u for u, _ in uv), min(v for _, v in uv)
        self.f(p, art, uv=[(u - mu, v - mv) for u, v in uv], insel=insel, dichte=dichte)
        self.flaechen[-1]["off"] = (mu, mv + 0.07 * len(self.flaechen))

    def quader(self, lo, hi, art, deckel=None, insel=None, dichte=1.0, faser=None, oben=None, unten=None, zu=()):
        """zu: nur mit faser, Seiten ohne Platz im Atlas. Faser in z: 0 unten, 1 +x, 2 oben, 3 -x; in x: 0 hinten, 1 oben, 2 vorn, 3 unten;
        in y: 0 hinten, 1 +x, 2 vorn, 3 -x."""
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        if faser is not None:
            ax = int(np.argmax(np.abs(v3(faser))))
            lo, hi = v3(lo), v3(hi)
            e = [i for i in range(3) if i != ax]
            ecke = []
            for s, t in ((0, 0), (1, 0), (1, 1), (0, 1)):
                q = lo.copy()
                q[e[0]] = (lo, hi)[s][e[0]]
                q[e[1]] = (lo, hi)[t][e[1]]
                ecke.append(q)
            w = np.zeros(3)
            w[ax] = hi[ax] - lo[ax]
            return self.prisma(ecke, w, art, deckel or "hirn", insel, dichte, faser=faser,
                               seiten=["verdeckt" if i in zu else art for i in range(4)] if zu else None)
        self.koerper()
        e = lambda *i: None if insel is None else (insel,) + i                                       # noqa: E731
        for n, z in enumerate((z0, z1)):
            self.f([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], art, insel=e("z"), dichte=dichte)
        for n, x in enumerate((x0, x1)):
            self.f([(x, y0, z0), (x, y0, z1), (x, y1, z1), (x, y1, z0)], art, insel=e("x"), dichte=dichte)
        self.f([(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], oben or deckel or art, insel=e("o"), dichte=dichte)
        self.f([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], unten or deckel or art, insel=e("u"), dichte=dichte)

    def ringe(self, ringe, art, deckel=("verdeckt", "verdeckt"), umfang=None, teile=1, v=None, insel="mantel", innen=()):
        """Ringe gleicher Eckenzahl als Mantel. art: je Abschnitt oder eine. u laeuft den Umfang des groessten Rings
        entlang (in Metern), `teile` Wiederholungen teilen die Insel, v = Hoehe oder Weglaenge. Kappen als Vieleck; Seiten in `innen` stecken im
        Mauerwerk und bekommen keinen Platz im Atlas."""
        self.koerper()
        ringe = [[v3(p) for p in r] for r in ringe]
        n = len(ringe[0])
        gross = ringe[umfang] if umfang is not None else ringe[0]
        weg = [0.0]
        for i in range(n):
            weg.append(weg[-1] + float(np.linalg.norm(gross[(i + 1) % n] - gross[i])))
        je = n // teile
        if v is None:
            v = [0.0]
            for a, b in zip(ringe, ringe[1:]):
                v.append(v[-1] + float(np.mean([np.linalg.norm(q - p) for p, q in zip(a, b)])))
        for i in range(len(ringe) - 1):
            a, b = ringe[i], ringe[i + 1]
            for j in range(n):
                k = (j + 1) % n
                if j in innen:
                    self.f([a[j], a[k], b[k], b[j]], "verdeckt")
                    continue
                u0 = weg[j % je]
                u1 = u0 + weg[j + 1] - weg[j]
                self.f([a[j], a[k], b[k], b[j]], art if isinstance(art, str) else art[i],
                       uv=[(u0, v[i]), (u1, v[i]), (u1, v[i + 1]), (u0, v[i + 1])], insel=insel)
        for e, r in ((deckel[0], ringe[0]), (deckel[1], ringe[-1])):
            self.f(r, e)

    def dazu(self, anderes, versatz=(0, 0, 0)):
        """Koerper eines anderen Stuecks uebernehmen (Inseln bleiben getrennt)."""
        k0 = self.k + 1
        for f in anderes.flaechen:
            g = dict(f)
            g["p"] = [q + v3(versatz) for q in f["p"]]
            g["k"] = f["k"] + k0
            g["insel"] = "verdeckt" if f["insel"] == "verdeckt" else (anderes.name, f["insel"])
            self.flaechen.append(g)
        self.k = k0 + anderes.k
        return self

    # -- Netz --
    def netze(self):
        """Je Koerper ein bmesh mit nach aussen gerichteten Flaechen; Liste (bm, [Flaechennummer je Face])."""
        out = []
        for k in range(self.k + 1):
            bm = bmesh.new()
            ecken, nummer = {}, []
            for i, f in enumerate(self.flaechen):
                if f["k"] != k:
                    continue
                vs = []
                for q in f["p"]:
                    s = tuple(np.round(q, 5))
                    if s not in ecken:
                        ecken[s] = bm.verts.new(s)
                    vs.append(ecken[s])
                nummer.append((bm.faces.new(vs), i))
            if not nummer:
                continue
            bm.faces.index_update()
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if bm.calc_volume(signed=True) < 0:
                bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.normal_update()
            out.append((bm, nummer))
        return out

    def dreiecke(self, versatz=(0, 0, 0)):
        """Alle Dreiecke (n x 3 x 3), fuer Strahlen und Pruefungen."""
        out = []
        for bm, _ in self.netze():
            for t in bm.calc_loop_triangles():
                out.append([np.array(l.vert.co) + v3(versatz) for l in t])
            bm.free()
        return np.array(out)


def _ecken_uv(face, punkte, uv):
    """Ecke des bmesh -> UV des naechsten Punkts der Flaeche (bmesh rechnet einfach genau, Vergleich auf Gleichheit scheitert)."""
    P = np.array(punkte)
    return {v: uv[int(((P - np.array(v.co)) ** 2).sum(1).argmin())] for v in face.verts}


def baum(dreiecke):
    d = np.concatenate([x for x in dreiecke if len(x)])
    return BVHTree.FromPolygons([Vector(p) for p in d.reshape(-1, 3)], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(d))])


# --- Atlas und Backen ------------------------------------------------------------------------------------------------------

def _packen(inseln):
    """Kleinster Atlas ueber mehrere Breiten: jede Insel (hoch vor breit) an die tiefste Stelle der bisherigen Silhouette."""
    best = None
    ordnung = sorted(inseln, key=lambda k: (-inseln[k][1], -inseln[k][0], str(k)))
    for w in range(16, MAX_SEITE + 1, 8):
        if max(b for b, _ in inseln.values()) > w:
            continue
        hoch, platz = np.zeros(w, int), {}
        for k in ordnung:
            b, t = inseln[k]
            x = min(range(w - b + 1), key=lambda i: (hoch[i:i + b].max(), i))
            y = int(hoch[x:x + b].max())
            platz[k] = (x, y)
            hoch[x:x + b] = y + t
        h = (int(hoch.max()) + 7) // 8 * 8
        if h <= MAX_SEITE and (best is None or w * h < best[0] * best[1]):
            best = (w, h, platz)
    if best is None:
        raise SystemExit("Atlas passt nicht in %d x %d: %s" % (MAX_SEITE, MAX_SEITE, inseln))
    return best


def _kugel(n):
    """Kosinusverteilte feste Richtungen um +z."""
    out = []
    for i in range(n):
        r, a = math.sqrt((i + 0.5) / n), i * 2.399963
        out.append((r * math.cos(a), r * math.sin(a), math.sqrt(1 - r * r)))
    return np.array(out)


def _texel(f, tri, uvt, PU, PV, best, P, N, normal):
    """Traegt ein Dreieck in die Insel ein: jeder Texel bekommt das Dreieck, das ihn am besten deckt (Rand: naechstes)."""
    (ax, ay), (bx, by), (cx, cy) = uvt
    det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
    if abs(det) < 1e-12:
        return
    l1 = ((PU - ax) * (cy - ay) - (cx - ax) * (PV - ay)) / det
    l2 = ((bx - ax) * (PV - ay) - (PU - ax) * (by - ay)) / det
    l0 = 1 - l1 - l2
    m = np.minimum(np.minimum(l0, l1), l2) * math.sqrt(abs(det))
    m = np.minimum(m, 0)
    besser = m > best
    c = np.clip(np.stack([l0, l1, l2]), 0, None)
    c = c / c.sum(0)
    q = c[0][..., None] * tri[0] + c[1][..., None] * tri[1] + c[2][..., None] * tri[2]
    P[besser] = q[besser]
    N[besser] = normal
    best[besser] = m[besser]


def backen(st, umfeld=(), boden=False, schattierung=True, dichte=DICHTE, schmutz=None):
    """Atlas des Stuecks. umfeld: Dreiecksfelder der Nachbarn (Saeule unter dem Gewoelbe ...). boden: das Stueck steht auf
    dem Boden (Verdeckung und Schmutz dort). Liefert (Bild h x w x 3, Zeile 0 unten; uv je Flaeche; Netze; Bericht)."""
    netze = st.netze()
    masse = {}
    for f in st.flaechen:
        u = np.array(f["uv"])
        lo, hi, d = masse.get(f["insel"], (u.min(0), u.max(0), f["dichte"]))
        masse[f["insel"]] = (np.minimum(lo, u.min(0)), np.maximum(hi, u.max(0)), d)
    groesse, ecke, dd = {}, {}, {}
    for k, (lo, hi, dk) in masse.items():
        d = dichte * dk
        dd[k] = d
        a = np.floor(lo * d + 1e-4)
        b = np.maximum(np.ceil(hi * d - 1e-4), a + 1)
        ecke[k] = a
        groesse[k] = (int(b[0] - a[0]) + 2 * RAND, int(b[1] - a[1]) + 2 * RAND)
    w, h, platz = _packen(groesse)
    if w * h > MAX_PIXEL:
        raise SystemExit("%s: Atlas %d x %d ueber %d Pixel" % (st.name, w, h, MAX_PIXEL))
    felder = {}
    for bm, nummer in netze:
        for face, i in nummer:
            f = st.flaechen[i]
            k = f["insel"]
            if k not in felder:
                b, t = groesse[k]
                PU, PV = np.meshgrid(np.arange(b) + 0.5 - RAND, np.arange(t) + 0.5 - RAND)
                felder[k] = dict(PU=PU, PV=PV, best=np.full((t, b), -1e9), P=np.zeros((t, b, 3)), N=np.zeros((t, b, 3)),
                                 art=np.zeros((t, b), object), off=f["off"], belegt=[], kanten=[])
                felder[k]["art"][:] = f["art"]
            F = felder[k]
            schluessel = tuple(sorted(tuple(np.round(q, 3)) for q in f["uv"]))
            if schluessel in F["belegt"]:
                continue
            F["belegt"].append(schluessel)
            zu_uv = {v: np.array(u) * dd[k] - ecke[k] for v, u in _ecken_uv(face, f["p"], f["uv"]).items()}
            vorher = F["best"].copy()
            if len(face.verts) == 3:
                tris = [[l.vert for l in face.loops]]
            else:
                tmp = bmesh.new()
                vs = [tmp.verts.new(v.co) for v in face.verts]
                tf = tmp.faces.new(vs)
                tmp.normal_update()
                tris = []
                tmp.verts.index_update()
                res = bmesh.ops.triangulate(tmp, faces=[tf], ngon_method="EAR_CLIP")
                orig = list(face.verts)
                tris = [[orig[v.index] for v in t.verts] for t in res["faces"]] or [orig]
                tmp.free()
            for t in tris:
                pts = [np.array(v.co) for v in t]
                _texel(f, pts, [zu_uv[v] for v in t], F["PU"], F["PV"], F["best"], F["P"], F["N"], np.array(face.normal))
            F["art"][F["best"] > vorher] = f["art"]
            for e in face.edges:
                if len(e.link_faces) == 2 and e.is_convex and e.calc_face_angle(0) > math.radians(40) and not any(
                        abs(w.co[i] - x) < 1e-3 and abs(q.co[i] - x) < 1e-3 for i, x in st.naht for w, q in [e.verts]) and not any(
                        all(abs(v.co[i] - x) < 1e-3 for v in e.verts for i, x in kante) for k_, kante in st.anschlag if k_ == f["k"]):
                    andere = [g for g in e.link_faces if g is not face][0]
                    ne = np.array(face.normal) + np.array(andere.normal)
                    F["kanten"].append((np.array(e.verts[0].co), np.array(e.verts[1].co), ne[1] / max(np.linalg.norm(ne), 1e-6)))
    szene = [st.dreiecke()] + list(umfeld)
    if boden:
        g = 6.0
        szene.append(np.array([[(-g, 0, -g), (g, 0, -g), (g, 0, g)], [(-g, 0, -g), (g, 0, g), (-g, 0, g)]], float))
    bvh = baum(szene)
    kugel = _kugel(AO_STRAHLEN)
    farben = {n: np.array(c, float) for n, c in REIHEN.items()}
    bild = np.zeros((h, w, 3)) + farben["Stein"][0]                          # auch ungenutzte Texel aus der Palette
    for k in sorted(felder, key=str):
        F, d = felder[k], dd[k]
        U = (F["PU"] + ecke[k][0]) / d + F["off"][0]
        V = (F["PV"] + ecke[k][1]) / d + F["off"][1]
        t, b = U.shape
        ao = np.zeros((t, b))
        if schattierung and k != "verdeckt":
            ao = _verdeckung(F["P"], F["N"], bvh, kugel)
        for art in sorted(set(F["art"].ravel())):
            reihe, lo, hi, amp, kante, muster = ARTEN[art][:6]
            hier = F["art"] == art
            s = np.asarray(muster(U, V, F["P"], F["N"], d), float)
            roh, holz = s, len(ARTEN[art]) > 6
            if schattierung and amp:
                wolke = zufall(np.floor(U * d / 2), np.floor(V * d / 2), samen=7) - 0.5
                if holz:                                       # Schatten laufen mit der Faser aus, statt in Bloecken zu springen
                    ao = _laengs_weich(ao, 6)
                    wolke = zufall(np.floor(U * d / 11 + V * d * 0.37), np.floor(V * d), samen=7) - 0.5
                s = s - np.round(ao * amp + 0.35 * wolke * (ao > 0.12))
                if boden:
                    y = F["P"][..., 1]
                    dreck = np.clip(1 - y / 0.4, 0, 1) * np.where(np.abs(F["N"][..., 1]) < 0.7, 1, 0)
                    s = s - np.round(dreck * (1.0 + 1.6 * zufall(np.floor(U * d / 4), np.floor(V * d / 3), samen=13)))
                if kante:
                    for p, q, oben in F["kanten"]:
                        pq = q - p
                        r = np.clip(((F["P"] - p) @ pq) / max(pq @ pq, 1e-9), 0, 1)
                        ab = np.linalg.norm(F["P"] - (p + r[..., None] * pq), axis=-1)
                        nah = ab < 1.3 / d
                        plus = kante if oben > -0.3 else kante - 1
                        luecke = zufall(np.floor(U * d / 5), np.floor(V * d / 5), samen=17) > 0.10
                        if holz:                               # abgenutzte Kante: eine Stufe ueber der Maserung, in langen Stuecken
                            luecke = zufall(np.floor(U * d / 14), np.floor(V * d / 14), samen=17) < 0.7
                            s = np.where(nah & (ao < 0.4) & luecke, np.maximum(s, np.round(roh) + plus), s)
                            continue
                        s = np.where(nah & (ao < 0.55) & luecke, np.maximum(s, np.round(np.median(s[hier]) + plus - 2 * ao)), s)
            if holz:
                s = np.maximum(s, np.minimum(roh, ARTEN[art][6]))
            s = np.clip(np.round(s), lo, hi).astype(int)
            if reihe == "Eisen":                               # Rost nur in den Verbindungen, wo Wasser stehen bleibt
                reihe += " " + EISEN[0]
                rost = zufall(np.floor(U * d / 4), np.floor(V * d / 3), samen=19)
                s = np.where((art != "eisenfuss") & (ao > 0.42) & (rost < 0.26), np.where((rost < 0.05) & (ao < 0.6), 7, 6), s)
            x, y = platz[k]
            bild[y:y + t, x:x + b][hier] = farben[reihe][s][hier]
    uv = []
    for f in st.flaechen:
        k = f["insel"]
        x, y = platz[k]
        uv.append([((u * dd[k] - ecke[k][0] + RAND + x) / w, (v * dd[k] - ecke[k][1] + RAND + y) / h) for u, v in f["uv"]])
    bericht = dict(atlas=(w, h), farben=len({tuple(c) for c in bild.reshape(-1, 3).astype(int)}))
    return bild, uv, netze, bericht


def _laengs_weich(a, n):
    """Gleitendes Mittel ueber 2n + 1 Texel in Faserrichtung (u), am Rand fortgesetzt."""
    q = np.cumsum(np.pad(a, ((0, 0), (n + 1, n)), mode="edge"), axis=1)
    return (q[:, 2 * n + 1:] - q[:, :-2 * n - 1]) / (2 * n + 1)


def _verdeckung(P, N, bvh, kugel):
    """Verdeckung 0..1 je Texel, gerechnet je 2 x 2 Texel; dazu Schlagschatten von Ueberhaengen auf stehende Flaechen."""
    t, b = P.shape[:2]
    aus = np.zeros(((t + 1) // 2, (b + 1) // 2))
    for j in range(aus.shape[0]):
        for i in range(aus.shape[1]):
            y, x = min(2 * j + 1, t - 1), min(2 * i + 1, b - 1)
            n = N[y, x]
            if not n.any():
                continue
            o = Vector(P[y, x] + n * 0.012)
            a = np.array((0, 1, 0)) if abs(n[1]) < 0.9 else np.array((1, 0, 0))
            s = np.cross(a, n)
            s /= np.linalg.norm(s)
            q = np.cross(n, s)
            summe = 0.0
            for c in kugel:
                hit = bvh.ray_cast(o, Vector(c[0] * s + c[1] * q + c[2] * n), AO_WEITE)
                if hit[0] is not None:
                    summe += 1 - (hit[3] / AO_WEITE) ** 0.7
            wert = summe / len(kugel)
            if abs(n[1]) < 0.6:
                hit = bvh.ray_cast(o, Vector(n * 0.55 + np.array((0, 1, 0))), 0.5)
                if hit[0] is not None:
                    wert += 0.22 * (1 - hit[3] / 0.5)
            aus[j, i] = min(wert, 1)
    return np.repeat(np.repeat(aus, 2, 0), 2, 1)[:t, :b]


# --- Ausgabe --------------------------------------------------------------------------------------------------------------

def netz(st, uv, netze, name=None):
    """Blender-Netz in Weltachsen (ein Netz, flach schattiert), ohne Material."""
    bm = bmesh.new()
    lage = bm.loops.layers.uv.verify()
    for quelle, nummer in netze:
        ecken = {}
        for face, i in nummer:
            zu = _ecken_uv(face, st.flaechen[i]["p"], uv[i])
            vs = []
            for v in face.verts:
                if v not in ecken:
                    ecken[v] = bm.verts.new(psx.G(v.co))
                vs.append(ecken[v])
            g = bm.faces.new(vs)
            for l, v in zip(g.loops, face.verts):
                l[lage].uv = zu[v]
    bm.normal_update()
    bmesh.ops.triangulate(bm, faces=list(bm.faces), ngon_method="EAR_CLIP")
    me = bpy.data.meshes.new(name or st.name)
    bm.to_mesh(me)
    bm.free()
    me.shade_flat()
    return me


def farbzahl_je_reihe(bild):
    return len({tuple(c) for c in bild.reshape(-1, 3).astype(int)})
