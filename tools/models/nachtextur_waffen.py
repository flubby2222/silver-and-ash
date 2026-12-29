"""Nachtexturierung der Waffen nach Vorlage Peitsche, Klinge, Pistole, Keule (Issue #1378, Probestueck ausserhalb des Spiels).

Im Spiel (Issue #1476) ist davon nur die Armbrust: tools/models/stake_crossbow.py nutzt cross_painters(). Gewehr und
Donnerbuechse haben eine spaetere Runde bekommen (tools/models/langwaffen_textur.py) und eine neue Abwicklung: ihre Maler hier
(abgelehnt) passen nur zum Stand vor #1476. Wurfmesser und Axt sind nicht eingebaut.

Neue 128 x 128 Texturen fuer Gewehr, Donnerbuechse, Wurfmesser, Pflockarmbrust (geladen, entspannt) und Jagdaxt.
Die Form bleibt: jede Waffen-GLB wird gelesen, nur das eingebettete PNG wird ersetzt (Ecken, Normalen, UVs und Knoten
Byte fuer Byte unveraendert; das Skript prueft das). Die Felder des Atlas (RECTS) sind die der bestehenden Texturen,
die Maler sind neu. Vorlage fuer die Materialwirkung: Pistole (Holz mit Maserung, Kratzern und Silberdraht, brauniertes
Eisen mit Rost, Silber mit Anlauf), Keule (Holz mit Kerben, Eisen mit Nieten und Rost, Lederwicklung mit Garn), Klinge
(helles Silber, dunkle Hohlkehle, angelaufene Stellen), Peitsche (Leder).

Anders als die Vorlagen sind alle Farben Stufen der Hauptpalette, bei der Armbrust seit #1476 der Waffenpalette (Art Bible A5, W3): jedes Feld ist ein Wert 0..1, der auf
eine Palettenrampe gelegt wird, kein Mischen. Keine Koernung unter 2 x 2 Texeln (Rauschen mit mindestens 2 Texeln je Zelle),
nur Kratzer sind eine Linie breit. Gemalte Schattierung (Regel 33) im Rahmen dessen, was die geteilten Felder erlauben:
dunkle Fugen an den Enden jeder Huelle (Verdeckung dort, wo Teile aneinanderstossen), helle Kanten auf den Flaechenkanten,
Anlauf in den Vertiefungen. Gebackene Verdeckung je Texel geht nicht, weil mehrere Teile ein Feld teilen.

Aufruf (aus dem Wurzelverzeichnis des Repositorys, TEMP/TMP auf einen Zwischenordner setzen):
    blender --background --python tools/models/nachtextur_waffen.py -- <ausgabeordner>
Schreibt je Waffe <ausgabeordner>/<name>.glb und <name>.png (und gemeinsame PNG je Datei). Nach assets/ schreibt es nie.
Herkunft: alles per Skript, nichts heruntergeladen.
"""

import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from psx import vnoise, save_image  # noqa: E402

MODELS = os.path.join(ROOT, "assets", "models")
TEX = 128

_PAL = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
ROWS = {r["name"]: np.array(r["farben"], float) for r in _PAL["akzent"] + _PAL["grund"]}
HOLZ, EIS, MESS, BLUT, KNOCHEN = ROWS["Holz"], ROWS["Eisen"], ROWS["Messing/Gold"], ROWS["Blutrot"], ROWS["Haut/Knochen"]

# Waffenpalette (Art Bible, Farben, Regel 10): im Spiel sind an Waffen nur diese Reihen erlaubt; die Armbrust nimmt nur sie
_WAF = json.load(open(os.path.join(ROOT, "assets", "palette", "waffenpalette.json"), encoding="utf-8"))
WAFFE = {r["name"]: np.array(r["farben"], float) for r in _WAF["reihen"]}
W_HOLZ, W_STAHL, W_SILBER = WAFFE["Waffe Holz"], WAFFE["Waffe Stahl"], WAFFE["Waffe Silber"]
W_MESS, W_STEIN, W_SCHWARZ = WAFFE["Waffe Messing"], WAFFE["Waffe Feuerstein"], WAFFE["Waffe Schwarz"]


# --- Bausteine ------------------------------------------------------------------------------------------------------

def step(ramp, f):
    """Feld 0..1 in harten Stufen auf die Rampe legen: nur Palettenfarben."""
    i = np.clip((np.asarray(f) * len(ramp)).astype(int), 0, len(ramp) - 1)
    return ramp[i]


def N(h, w, nu, nv, seed):
    """Wertrauschen mit mindestens 2 Texeln je Zelle (keine Koernung unter 2 x 2)."""
    return vnoise(h, w, max(1, min(nu, w // 2)), max(1, min(nv, h // 2)), seed)


def lines(h, w, segs, width=1.3):
    """Masken duenner Striche; segs = [(u0, v0, u1, v1)] in 0..1, Breite in Texeln."""
    X, Y = np.meshgrid(np.arange(w) + 0.5, np.arange(h) + 0.5)
    m = np.zeros((h, w), bool)
    for u0, v0, u1, v1 in segs:
        a = np.array((u0 * w, v0 * h))
        b = np.array((u1 * w, v1 * h))
        ab = b - a
        t = np.clip(((X - a[0]) * ab[0] + (Y - a[1]) * ab[1]) / max(float(ab @ ab), 1e-9), 0, 1)
        m |= np.hypot(X - (a[0] + t * ab[0]), Y - (a[1] + t * ab[1])) < width / 2 + 0.25
    return m


def scratches(h, w, seed, count, along=True, length=(0.10, 0.28)):
    rng = np.random.default_rng(seed)
    segs = []
    for _ in range(count):
        u, v = rng.random(), rng.random()
        ln = rng.uniform(*length)
        ang = rng.normal(0, 0.25) + (math.pi / 2 if along else 0)
        segs.append((u, v, u + 0.5 * ln * math.cos(ang) * (h / w), v + ln * math.sin(ang)))
    return lines(h, w, segs, 1.2)


def blobs(h, w, seed, count, r):
    rng = np.random.default_rng(seed)
    X, Y = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    m = np.zeros((h, w))
    for _ in range(count):
        cu, cv = rng.random(), rng.uniform(0.15, 0.85)
        m = np.maximum(m, 1 - np.hypot((X - cu) * w / max(w, h), (Y - cv) * h / max(w, h)) / r)
    return m


def fugen(V_, breit=0.05):
    """Verdeckung an den Enden der Huelle (v = 0 und v = 1): dort stossen andere Teile an."""
    return np.clip(1 - np.minimum(V_, 1 - V_) / breit, 0, 1)


def kanten(U, n=4, breit=0.05):
    """Helle Kantenlinie bei u = k / n (Flaechenkanten der Huelle)."""
    d = np.abs(U * n - np.round(U * n)) / n
    return d < breit / n


# --- Maler ----------------------------------------------------------------------------------------------------------

def wood(ramp, seed, knots=2, inlay=False, worn=0.80):
    """Holz: Maserung entlang v, dunkle Fasern, abgegriffene Stellen, Astloecher, Kratzer, Fugenschatten an den Enden.
    inlay: Silberdraht-Ranke wie bei der Pistole."""
    def paint(U, V_):
        h, w = U.shape
        f = 0.30 + 0.42 * N(h, w, 3, 24, seed) + 0.18 * (N(h, w, 8, 10, seed + 1) - 0.5)
        f = np.where(N(h, w, 9, 24, seed + 2) < 0.16, 0.0, f)
        f = np.where(N(h, w, 4, 6, seed + 3) > worn, 0.98, f)
        kn = blobs(h, w, seed + 4, knots, 0.11)
        f = np.where(kn > 0.45, 0.0, np.where(kn > 0.12, f * 0.55, f))
        f = np.where(scratches(h, w, seed + 5, 6), 0.97, f)
        f = np.clip(f - 0.30 * fugen(V_), 0, 0.99)
        col = step(ramp, f)
        if inlay:
            for cu in (0.25, 0.75):
                curve = cu + 0.05 * np.sin(V_ * 18)
                m = (np.abs(U - curve) * w < 0.95) & (V_ > 0.2) & (V_ < 0.8)
                col = np.where(m[..., None], EIS[5], col)
        return col
    return paint


def iron(seed, ramp=None, rust=True, bands=True, dashed=True):
    """Braeuniertes Eisen: wolkig, Pocken, Rostflecken (warmes Holzbraun), helle Kanten, Silberband am Ende
    (dashed=False: statt des gestrichelten Bands eine schlichte helle Kante)."""
    ramp = EIS[1:6] if ramp is None else ramp

    def paint(U, V_):
        h, w = U.shape
        f = 0.34 + 0.30 * N(h, w, 3, 4, seed) + 0.10 * (N(h, w, 6, 8, seed + 1) - 0.5)
        f = np.where(N(h, w, 7, 7, seed + 2) < 0.09, 0.0, f)
        f = np.where(kanten(U, 4, 0.10), f + 0.22, f)
        f = np.where(scratches(h, w, seed + 3, 4), 0.95, f)
        f = np.clip(f - 0.32 * fugen(V_, 0.06), 0, 0.99)
        col = step(ramp, f)
        if rust:
            r = N(h, w, 5, 4, seed + 4)
            col = np.where(((r > 0.74) & (V_ > 0.1) & (V_ < 0.9))[..., None], np.where((r > 0.84)[..., None], HOLZ[3], HOLZ[2]), col)
        if bands:
            # #1378: Diese gestrichelten Endbaender sind der Zebrastreifen am Schloss des Gewehrs (hinteres Laufende,
            # 4-Pixel-Takt rund um den Lauf), ebenso die Streifen an den Wippenspitzen der Armbrust und den Ringen der
            # Donnerbuechse. Geprueft: mit bands=False sind sie weg (design/proben/grafik/waffenstellen-1378/
            # gewehr-zebra-ursache.png). Die Armbrust nutzt deshalb dashed=False; Gewehr und Donnerbuechse
            # bleiben, wie sie sind (werden neu gemacht).
            band = (V_ < 0.055) | (V_ > 0.945)
            if dashed:
                col = np.where((band & (((U * 16) % 1.0) < 0.5))[..., None], EIS[6], col)
            else:
                col = np.where(band[..., None], EIS[5], col)
        return col
    return paint


def dark(seed):
    def paint(U, V_):
        h, w = U.shape
        f = 0.20 + 0.60 * N(h, w, 5, 5, seed)
        f = np.where(scratches(h, w, seed + 1, 3), 0.95, f)
        return step(EIS[0:4], f)
    return paint


def silver(seed, ramp=None):
    """Silber: hell, kuehl, mit Anlauf in Flecken, Glanzstreifen und heller Mittellinie (Vorlage Pistole und Klinge)."""
    ramp = EIS[2:8] if ramp is None else ramp

    def paint(U, V_):
        h, w = U.shape
        f = 0.55 + 0.30 * N(h, w, 4, 16, seed) + 0.12 * np.sin(U * 9 * math.pi + V_ * 3)
        tar = N(h, w, 4, 4, seed + 1)
        f = np.where(tar > 0.70, 0.18 + 0.2 * N(h, w, 3, 3, seed + 2), f)
        f = np.where(np.abs(V_ - 0.5) < 0.09, 0.99, f)
        f = np.where(scratches(h, w, seed + 3, 4), 0.99, f)
        f = np.clip(f - 0.22 * fugen(V_, 0.05), 0, 0.99)
        return step(ramp, f)
    return paint


def brass(seed):
    """Messing: warm, angelaufen in Flecken, helle Kante."""
    def paint(U, V_):
        h, w = U.shape
        f = 0.45 + 0.40 * N(h, w, 4, 10, seed)
        f = np.where(N(h, w, 4, 4, seed + 1) > 0.72, 0.10, f)
        f = np.where(np.abs(V_ - 0.5) < 0.08, 0.97, f)
        f = np.where(scratches(h, w, seed + 2, 3), 0.97, f)
        f = np.clip(f - 0.28 * fugen(V_, 0.06), 0, 0.99)
        return step(MESS[1:7], f)
    return paint


def bone(seed, ramp=None):
    ramp = KNOCHEN[2:8] if ramp is None else ramp

    def paint(U, V_):
        h, w = U.shape
        f = 0.35 + 0.50 * N(h, w, 3, 6, seed)
        f = np.where(N(h, w, 8, 14, seed + 1) < 0.10, 0.0, f)
        f = np.where(scratches(h, w, seed + 2, 4, along=False), 0.0, f)
        f = np.clip(f - 0.25 * fugen(V_, 0.08), 0, 0.99)
        return step(ramp, f)
    return paint


def leather(seed, ramp=None, thread=True, garn=None):
    """Lederwicklung wie bei Keule und Klinge: schraege Lagen, Garn dazwischen, abgegriffene Stellen."""
    ramp = HOLZ[0:5] if ramp is None else ramp
    garn = HOLZ[6] if garn is None else garn

    def paint(U, V_):
        h, w = U.shape
        wrap = (U * 2.0 + V_ * 6) % 1.0
        f = 0.25 + 0.35 * N(h, w, 3, 8, seed) + 0.12 * np.sin(wrap * math.pi)
        f = np.where(N(h, w, 4, 5, seed + 1) > 0.82, 0.92, f)
        f = np.where(wrap < 0.16, 0.0, f)
        col = step(ramp, np.clip(f, 0, 0.99))
        if thread:
            col = np.where(((wrap >= 0.16) & (wrap < 0.24))[..., None], garn, col)
        return col
    return paint


def cord(ramp=None):
    """Sehne der Armbrust: nur quer zur Sehne schattiert, entlang gleichmaessig. Die Sehne ist im Spiel 2 bis 4 Pixel dick;
    jeder Wechsel entlang (die Windungen der ersten Fassung) liest sich dort als gestrichelte Linie (#1378).
    Stab mit 4 Seiten (rod): u < 0,5 sind die oberen Flaechen (Licht von oben), u >= 0,5 die unteren; an beiden Enden
    eine Stufe dunkler (Verdeckung an Wippenspitze und Nocke).
    ramp: vier Stufen (unten am Ende, unten, oben am Ende, oben)."""
    ramp = HOLZ[3:7] if ramp is None else ramp

    def paint(U, V_):
        i = np.where(U < 0.5, 3, 1)
        i = i - ((V_ < 0.07) | (V_ > 0.93)).astype(int)
        return ramp[i]
    return paint


def stake(seed, ramp=None):
    """Pflock aus hellem Holz, Fasern, vorn angekohlt."""
    ramp = HOLZ[3:8] if ramp is None else ramp

    def paint(U, V_):
        h, w = U.shape
        f = 0.35 + 0.55 * N(h, w, 2, 12, seed)
        f = np.where(N(h, w, 7, 20, seed + 1) < 0.14, 0.0, f)
        f = np.where(scratches(h, w, seed + 2, 4), 0.99, f)
        f = np.clip(f - 0.35 * fugen(V_, 0.06), 0, 0.99)
        return step(ramp, f)
    return paint


def bell(metal, seed):
    """Glocke: Metall bis v = 0,85, dahinter das russige Innere (wie bisher)."""
    def paint(U, V_):
        h, w = U.shape
        soot = step(EIS[0:3], 0.15 + 0.6 * N(h, w, 4, 4, seed))
        return np.where((V_ < 0.85)[..., None], metal(U, V_), soot)
    return paint


def lens(U, V_):
    h, w = U.shape
    d = np.hypot((U - 0.36) * 1.0, (V_ - 0.64) * 1.0)
    inner = (np.abs(U - 0.36) < 0.1) & (np.abs(V_ - 0.64) < 0.1)
    ring = (np.abs(U - 0.36) < 0.14) & (np.abs(V_ - 0.64) < 0.14) & ~inner
    col = np.where(inner[..., None], EIS[6], EIS[0])
    col = np.where((inner & (d < 0.05))[..., None], EIS[7], col)
    return np.where(ring[..., None], EIS[3], col)


def flat(color):
    return lambda U, V_: np.broadcast_to(color, U.shape + (3,)).copy()


# --- Armbrust: Metalle in der Waffenpalette (#1476) -----------------------------------------------------------------------

def cross_steel(seed):
    """Stahl fuer Bogen, Schienen, Baender und Kurbelarm. Alle teilen dieses Feld, und die Oberseite liegt bei allen auf demselben
    Streifen: unterscheiden kann sie nur v (laengs). Deshalb in der Mitte dunkel, zu den Enden hell: Wo das vordere Schienenende
    (v um 0,9) auf die Bogenmitte (v um 0,5) trifft, stossen hell und dunkel aneinander. Blanke Enden (v < 0,055 und > 0,945) mit
    einer Fuge davor schliessen die Schienen ab. Beides nur zwei Stufen auseinander: Auf den schmalen Baendern am Schaft liegt
    dasselbe Muster auf wenigen Pixeln und wuerde sonst gestrichelt aussehen (#1378)."""
    def paint(U, V_):
        h, w = U.shape
        f = 0.33 + 0.42 * np.abs(2 * V_ - 1) + 0.10 * (N(h, w, 3, 5, seed) - 0.5)
        f = np.where((U > 0.5) & (U < 0.75), f + 0.10, f - 0.08)                                 # Oberseite heller als die Flanken
        f = np.where(kanten(U, 4, 0.10), f + 0.22, f)
        ende = np.minimum(V_, 1 - V_)
        f = np.where(ende < 0.10, f - 0.20, f)
        col = step(W_STAHL[1:6], np.clip(f, 0, 0.99))
        r = N(h, w, 5, 4, seed + 4)
        col = np.where(((r > 0.84) & (V_ > 0.12) & (V_ < 0.88))[..., None], W_HOLZ[1], col)      # Rost
        return np.where((ende < 0.055)[..., None], W_STAHL[5], col)
    return paint


def cross_dark(seed):
    """Bruenierter Stahl fuer Walze (acht Seiten) und Bogenlager (vier Seiten): fast schwarz, damit er sich von Bogen, Holz und
    Messing abhebt; je Seite ein eigener Ton und eine Lichtkante, zu den Raedern hin dunkel."""
    ramp = np.concatenate([W_SCHWARZ, W_STAHL[0:4]])

    def paint(U, V_):
        h, w = U.shape
        seite = np.floor(U * 8).astype(int) % 2
        f = 0.30 + 0.12 * seite + 0.20 * (N(h, w, 2, 5, seed) - 0.5)
        f = np.where((U * 8) % 1.0 < 0.14, 0.75, f)
        f = np.clip(f - 0.35 * fugen(V_, 0.12), 0, 0.99)
        return step(ramp, f)
    return paint


def cross_brass(seed):
    """Messingraeder der Winde. Die Stirnseite nimmt den Kreis um die Feldmitte (Halbmesser 0,4), der Rand den Streifen u ueber
    die acht Seiten und v ueber die Dicke: blanker Rand, dunkle Nut, Scheibe mit Licht von oben, Nabe."""
    def paint(U, V_):
        h, w = U.shape
        rad = np.hypot((U - 0.5) / 0.4, (V_ - 0.5) / 0.4)
        f = 0.46 + 0.20 * (V_ - 0.5) / 0.4 + 0.22 * (N(h, w, 5, 5, seed) - 0.5)
        f = np.where(rad > 0.70, 0.12, f)                                   # Nut
        f = np.where(rad > 0.82, 0.80, f)                                   # Rand
        f = np.where(rad < 0.36, 0.12, f)                                   # Fuge um die Nabe
        f = np.where(rad < 0.24, 0.95, f)
        f = np.where(np.minimum(V_, 1 - V_) < 0.09, 0.90, f)                # Kante des Rads (liegt nur am Rand)
        return step(W_MESS[1:7], np.clip(f, 0, 0.99))
    return paint


# --- Messerklinge: gleiche Felder wie throwing_knives.py ---------------------------------------------------------------

def knife_blade(U, V_):
    """u = 0,25 Ruecken, u = 0,75 Schneide. Schmiedehaut am Ruecken, geschliffene Flanke mit Anlauf, blanke Schneide mit Scharten."""
    h, w = U.shape
    a = np.abs(U - 0.25)
    t = np.minimum(a, 1 - a) * 2
    line = 0.40 + 0.08 * (N(h, w, 2, 7, 701) - 0.5) + 0.05 * (V_ - 0.5)
    skin = step(EIS[1:4], 0.10 + 0.75 * N(h, w, 5, 9, 702))
    skin = np.where((N(h, w, 9, 14, 703) > 0.84)[..., None], EIS[4], skin)
    grind = 0.30 + 0.55 * (t - line) / (1 - line) + 0.30 * (N(h, w, 1, 30, 704) - 0.5)
    ground = step(EIS[3:8], np.clip(grind, 0, 0.99))
    ground = np.where(((N(h, w, 4, 5, 705) > 0.76) & (t > line + 0.1) & (t < 0.8))[..., None], EIS[3], ground)   # Anlauf
    ground = np.where((scratches(h, w, 706, 5) & (t > line))[..., None], EIS[7], ground)
    col = np.where((t < line)[..., None], skin, ground)
    col = np.where((np.abs(t - line) < 0.04)[..., None], EIS[2], col)
    edge = (t > 0.90) & (N(h, w, 16, 16, 707) > 0.18)
    col = np.where(edge[..., None], EIS[7], col)
    return col


def knife_scale(U, V_):
    h, w = U.shape
    f = 0.10 + 0.65 * N(h, w, 4, 6, 711)
    f = np.where(N(h, w, 8, 8, 712) > 0.86, 0.99, f)
    f = np.where(scratches(h, w, 713, 3), 0.99, f)
    return step(EIS[1:6], f)


def knife_band(U, V_):
    """Blutrotes Band mit Naht: Falten, helle Mitte, dunkle Kanten (Verdeckung)."""
    h, w = U.shape
    f = 0.45 + 0.45 * (N(h, w, 3, 5, 731) - 0.5)
    col = step(BLUT[1:5], np.clip(f, 0, 0.99))
    mid = (np.abs((U * 2) % 1.0 - 0.5) < 0.10) & (N(h, w, 2, 9, 732) > 0.40)
    col = np.where(mid[..., None], BLUT[5], col)
    col = np.where((np.abs((U * 2) % 1.0 - 0.5) > 0.46)[..., None], BLUT[1], col)
    return col


# --- Jagdaxt: Platte mit Schneidenabstand aus der Probe -------------------------------------------------------------------

def axe_plate(freevars):
    """Wie C3 "Schartig" (abgenommen), Maler neu: Patina in Wolken, Hammerdellen, Kratzer, gewetzte Fase, Ritzlinie."""
    e0, e1, z0, z1 = freevars["e0"], freevars["e1"], freevars["z0"], freevars["z1"]
    pts, idx, poly_dist = freevars["pts"], freevars["edge_idx"], freevars["poly_dist"]

    def paint(U, V_):
        h, w = U.shape
        E, Z = e0 + U * (e1 - e0), z0 + V_ * (z1 - z0)
        de = poly_dist(E, Z, pts, idx)
        f = 0.30 + 0.45 * N(h, w, 4, 5, 801)
        f = np.where(N(h, w, 5, 5, 802) < 0.34, f * 0.55, f)                       # tiefe Patina
        f = np.where(N(h, w, 14, 14, 803) < 0.14, 0.05, f)                         # Hammerdellen
        f = np.where(scratches(h, w, 804, 9, length=(0.08, 0.22)), 0.98, f)
        f = np.where(((de > 0.0165) & (de < 0.0195)), 0.04, f)                     # Ritzlinie parallel zur Schneide
        f = np.where(((de >= 0.0195) & (de < 0.0215)), 0.92, f)                    # ihr Licht
        col = step(EIS[1:7], np.clip(f, 0, 0.99))
        fase = (de < 0.0125) & (de >= 0.0065)
        col = np.where(fase[..., None], step(EIS[4:7], np.clip(0.4 + 0.5 * N(h, w, 6, 6, 805), 0, 0.99)), col)
        worn = (de < 0.0065) & (N(h, w, 10, 10, 806) > 0.28)
        col = np.where(worn[..., None], EIS[7], col)                               # blank gewetzte Schneide
        return col
    return paint


# --- Waffen ---------------------------------------------------------------------------------------------------------

LONG_RECTS = {
    "iron": (0, 0, 64, 32), "dark": (64, 0, 128, 32), "silver": (0, 32, 64, 56), "gold": (64, 32, 128, 56),
    "wood": (0, 56, 64, 96), "ebony": (64, 56, 128, 96), "bone": (0, 96, 32, 128), "bellg": (32, 96, 64, 128),
    "belli": (64, 96, 96, 128), "bore": (96, 96, 128, 112), "lens": (96, 112, 128, 128),
}
CROSS_RECTS = {
    "iron": (0, 0, 64, 32), "dark": (64, 0, 128, 32), "silver": (0, 32, 64, 56), "gold": (64, 32, 128, 56),
    "wood": (0, 56, 64, 96), "grip": (64, 56, 128, 96), "bone": (0, 96, 64, 128), "stake": (64, 96, 112, 128),
    "cord": (112, 96, 128, 128),
}
KNIFE_RECTS = {"blade": (0, 0, 64, 72), "scale": (64, 0, 128, 40), "cord": (64, 40, 128, 88), "band": (0, 72, 64, 128),
               "rest": (64, 88, 128, 128)}
AXE_RECTS = {"iron": (0, 0, 80, 80), "dark": (80, 0, 128, 24), "silver": (80, 24, 128, 56), "gold": (80, 56, 128, 80),
             "grip": (0, 80, 64, 104), "wood": (0, 104, 128, 128)}


def long_painters():
    br = brass(409)
    ir = iron(11)
    return {"iron": ir, "dark": dark(13), "silver": silver(17), "gold": br,
            "wood": wood(HOLZ[1:7], 201, knots=2), "ebony": wood(HOLZ[0:4], 203, knots=1, inlay=True, worn=0.86),
            "bone": bone(19), "bellg": bell(br, 411), "belli": bell(ir, 412), "bore": flat(EIS[0]), "lens": lens}


def cross_painters():
    """Nur Farben der Waffenpalette (#1476). Holz wie beim Gewehr; der Pflock ist frisches Holz: die hellsten Holzstufen und
    zwei Messingstufen darueber, sonst verschwindet er vor dem Schaft; die Sehne ist heller Hanf (Reihe Feuerstein)."""
    return {"iron": cross_steel(21), "dark": cross_dark(23), "silver": silver(27, W_SILBER[1:7]), "gold": cross_brass(29),
            "wood": wood(W_HOLZ, 211, knots=2), "grip": leather(31, W_HOLZ[0:5], garn=W_MESS[4]), "bone": bone(33, W_STEIN),
            "stake": stake(35, np.concatenate([W_HOLZ[5:7], W_MESS[4:6]])),
            "cord": cord(np.array([W_MESS[3], W_MESS[4], W_STEIN[0], W_STEIN[2]]))}


def knife_painters():
    return {"blade": knife_blade, "scale": knife_scale, "cord": leather(41, HOLZ[0:5]), "band": knife_band, "rest": knife_scale}


def axe_painters(freevars):
    return {"iron": axe_plate(freevars), "dark": dark(51), "silver": silver(53), "gold": brass(55),
            "grip": leather(57), "wood": wood(HOLZ[1:7], 221, knots=1)}


def make_atlas(rects, painters, fill):
    atlas = np.zeros((TEX, TEX, 3)) + fill
    for name, (x0, y0, x1, y1) in rects.items():
        pw, ph = x1 - x0, y1 - y0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        atlas[y0:y1, x0:x1] = painters[name](U, V_)
    return atlas


# --- GLB: nur das Bild tauschen ---------------------------------------------------------------------------------------------

def glb_zerlegen(path):
    d = open(path, "rb").read()
    jl = struct.unpack_from("<I", d, 12)[0]
    j = json.loads(d[20:20 + jl])
    off = 20 + jl
    bl = struct.unpack_from("<I", d, off)[0]
    return j, d[off + 8:off + 8 + bl]


def glb_bild_tauschen(src, png_bytes, dst):
    """Schreibt src nach dst mit neuem eingebettetem PNG; alles andere Byte fuer Byte gleich (Pruefung folgt im Aufrufer)."""
    j, binary = glb_zerlegen(src)
    bv = j["bufferViews"][j["images"][0]["bufferView"]]
    start, ln = bv.get("byteOffset", 0), bv["byteLength"]
    # Bild ans Ende der Binaerdaten legen, damit kein anderer Offset sich verschiebt
    pad = (-len(binary)) % 4
    new_off = len(binary) + pad
    binary = binary + b"\0" * pad + png_bytes
    bv["byteOffset"], bv["byteLength"] = new_off, len(png_bytes)
    j["buffers"][0]["byteLength"] = len(binary) + ((-len(binary)) % 4)
    binary += b"\0" * ((-len(binary)) % 4)
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * ((-len(js)) % 4)
    total = 12 + 8 + len(js) + 8 + len(binary)
    with open(dst, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(js), b"JSON") + js)
        f.write(struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def geometrie_gleich(a, b):
    """Alle Zugriffsdaten (nicht das Bild) und die Knoten beider Dateien gleich?"""
    ja, ba = glb_zerlegen(a)
    jb, bb = glb_zerlegen(b)
    img_a = ja["bufferViews"][ja["images"][0]["bufferView"]]
    for k in ("accessors", "meshes", "nodes", "scenes"):
        if ja.get(k) != jb.get(k):
            return False
    ia = ja["images"][0]["bufferView"]
    for i, v in enumerate(ja["bufferViews"]):
        if i == ia:
            continue
        o, n = v.get("byteOffset", 0), v["byteLength"]
        w = jb["bufferViews"][i]
        if ba[o:o + n] != bb[w.get("byteOffset", 0):w.get("byteOffset", 0) + w["byteLength"]]:
            return False
    return True


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Axt: Schneidenabstand der abgenommenen Probe (axt2.py) holen
    probe = os.path.join(ROOT, "design", "proben", "grafik", "hunters-axe-201", "runde-2", "axt2.py")
    src = open(probe, encoding="utf-8").read().rpartition('if __name__ == "__main__":')[0]
    space = {"__file__": probe, "__name__": "hunters_axe_probe"}
    exec(compile(src, probe, "exec"), space)
    part, painters = space["build_variant"]("c3", True)
    cl = painters["iron"]
    freevars = dict(zip(cl.__code__.co_freevars, (c.cell_contents for c in cl.__closure__)))
    freevars["poly_dist"] = space["poly_dist"]
    bpy.ops.wm.read_factory_settings(use_empty=True)

    jobs = [
        ("long_weapons", LONG_RECTS, long_painters(), EIS[0], ["rifle", "blunderbuss"]),
        ("stake_crossbow", CROSS_RECTS, cross_painters(), W_SCHWARZ[0], ["stake_crossbow_loaded", "stake_crossbow_relaxed"]),
        ("throwing_knife", KNIFE_RECTS, knife_painters(), EIS[0], ["throwing_knife"]),
        ("hunters_axe", AXE_RECTS, axe_painters(freevars), EIS[0], ["hunters_axe"]),
    ]
    for name, rects, painters, fill, glbs in jobs:
        tex = make_atlas(rects, painters, fill)
        png = os.path.join(out, name + ".png")
        save_image(name + "_neu", tex, png)
        colors = len({tuple(int(v) for v in c) for c in tex.reshape(-1, 3)})
        print(f"TEXTUR {name}: {colors} Farben")
        assert colors <= 32, (name, colors)
        data = open(png, "rb").read()
        for g in glbs:
            dst = os.path.join(out, g + ".glb")
            glb_bild_tauschen(os.path.join(MODELS, g + ".glb"), data, dst)
            ok = geometrie_gleich(os.path.join(MODELS, g + ".glb"), dst)
            print(f"MODELL {g}: Geometrie unveraendert = {ok}")
            assert ok, g


if __name__ == "__main__":
    main()
