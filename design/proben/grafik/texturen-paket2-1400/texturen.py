"""Probe #1400: zwoelf weitere Wand-, Boden- und Deckentexturen der Katakomben (Silver & Ash).

Aufruf (nur numpy, z. B. mit Blenders Python; aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -B design/proben/grafik/texturen-paket2-1400/texturen.py [Ausgabeordner]

Schreibt nach design/proben/grafik/texturen-paket2-1400/texturen/ (64 x 64, nahtlos, 1 m je Kachel, nur Reihe Stein):
    Wand   catacomb_wall_e grober Bruchstein, _f feuchte Risswand, _g schmale Steinziegel, _h bemooster Stein,
           _i zugemauerte Nische (Einzelstueck)
    Boden  catacomb_floor_f Grabplatten, _g gebrochene Platten mit Erde, _h Knochen im Moertel, _i Reihenpflaster
    Decke  catacomb_ceiling_g Bruchstein, _h russiger Stein, _i Gewoelbeputz
Mittlere Stufe je Art wie im Bestand (Wand 10,9, Boden 6,66, Decke 2,1). Lagerfugen der Waende auf den Zeilen
16k-1 und 16k, an den Kachelraendern genau auf dem Raster. Zufall nur mit festen Seeds, ohne Zeitstempel: zwei
Laeufe ergeben bitgleiche Dateien.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "textures"))
from stufen import (N, XX, YY, abstand, entflecken, fase, je_stein, linie, mauerlagen, ohne_splitter, rauschen, reihe,  # noqa: E402
                    runde_ecken, speichern, streupunkte, stufenbild, versatz, vieleck, zellen)

WAND, BODEN, DECKE = 10.9, 6.66, 2.1
FUGENZEILEN = np.isin(YY % 16, (0, 15))


def flecken(zellen_, seed, schwelle, weich=0.0):
    """Maske grober Flecken (Rauschen ueber der Schwelle)."""
    return rauschen(zellen_, seed) > schwelle + weich


def facetten(labels, seed, staerke):
    """Jeden Stein entlang einer schraegen Kante in zwei Flaechen brechen: eine etwas heller."""
    rng = np.random.default_rng(seed)
    out = np.zeros((N, N))
    for i in range(labels.max() + 1):
        m = labels == i
        if not m.any():
            continue
        ys, xs = np.nonzero(m)
        cx = np.angle(np.exp(2j * np.pi * xs / N).mean()) / (2 * np.pi) * N      # Mitte auf dem Torus
        cy = np.angle(np.exp(2j * np.pi * ys / N).mean()) / (2 * np.pi) * N
        dx, dy = abstand(cx, cy)
        a = rng.uniform(-math.pi, 0)
        seite = dx * math.cos(a) + dy * math.sin(a) + rng.uniform(-2, 2) > 0
        out[m & seite] += staerke
        out[m & ~seite] -= staerke * 0.5
    return out


def fugen_stufe(labels, oben, unten):
    """Stufe der Fugenpixel: unter einem Stein (in dessen Schatten) dunkler als darueber."""
    schatten = (labels < 0) & (versatz(labels, -1, 0) >= 0)
    return np.where(schatten, unten, oben)


# --- Waende ---------------------------------------------------------------------------------------------------------

def wand_e():
    """Grober Bruchstein: Steine verschiedener Groesse, schwingende Lagerfugen, zwei Steine ueber zwei Lagen."""
    labels, lage = mauerlagen(16, (12, 27), 1401, schraege=3.0, welle=3.0, welle_seed=1402)
    rng = np.random.default_rng(1403)
    labels = runde_ecken(labels, 2)
    # zwei hohe Steine: die Lagerfuge zwischen zwei Lagen in einem Fenster schliessen (nur im Inneren)
    for x0, x1, k in ((10, 27, 1), (37, 54, 3)):
        naht = k * 16
        ziel = labels[(naht - 6) % N, (x0 + x1) // 2]
        if ziel < 0:
            ziel = labels[(naht - 6) % N, (x0 + x1) // 2 + 3]
        for x in range(x0, x1):
            rund = 3 if x in (x0, x1 - 1) else 0
            for y in range(naht - 13 + rund, naht + 13 - rund):
                labels[y % N, x] = ziel
        rahmen = np.zeros((N, N), bool)
        for y in range(naht - 14, naht + 14):
            for x in (x0 - 2, x0 - 1, x1, x1 + 1):
                rahmen[y % N, x % N] = True
        labels[rahmen] = -1
    labels = ohne_splitter(labels, 5)
    anz = labels.max() + 1
    toene = rng.uniform(-1.2, 1.2, anz)
    for x, y in ((18, 16), (45, 48)):                                # die hohen Steine nicht zusaetzlich aufhellen
        if labels[y, x] >= 0:
            toene[labels[y, x]] = -0.6
    F = WAND + je_stein(labels, toene)
    F += facetten(labels, 1404, 0.45)                                # nur leise: deutliche Facetten sehen wie Faltpapier aus
    F += fase(labels, oben=(1.8, 0.9), unten=(-1.8, -0.9), links=(0.8,), rechts=(-0.8,))
    F += np.where(flecken(14, 1405, 0.68), -0.9, 0) + np.where(flecken(11, 1406, 0.72), 0.8, 0)
    F = np.where(labels < 0, fugen_stufe(labels, 7.2, 5.8), F)
    return stufenbild(F, WAND, 5, 14)


def quaderwand(seed, breiten, ton, verschub=None):
    """Ruhiger Quaderverband als Grundlage (Lagen 0,25 m)."""
    labels, _ = mauerlagen(16, breiten, seed, verschub=verschub)
    rng = np.random.default_rng(seed + 1)
    F = WAND + je_stein(labels, rng.uniform(-ton, ton, labels.max() + 1))
    F += fase(labels, oben=(1.2, 0.5), unten=(-1.2, -0.5))
    F += np.where(flecken(9, seed + 2, 0.66), -0.7, 0) + np.where(flecken(13, seed + 3, 0.7), 0.7, 0)
    return labels, np.where(labels < 0, fugen_stufe(labels, 7.8, 6.6), F)


def wand_f():
    """Feuchte Risswand: grosse Quader, senkrechte Laufspuren unter den Fugen, Salzrand, zwei Stufenrisse."""
    labels, F = quaderwand(1501, (20, 31), 0.7)
    zacke = rauschen(16, 1502)
    saum = rauschen(21, 1503)
    for x0, breite, y0, laenge in ((5, 7, 0, 34), (22, 5, 16, 22), (37, 10, 32, 40), (54, 5, 48, 26), (14, 4, 48, 14)):
        dx, _ = abstand(x0, y0)
        ly = (YY - y0) % N
        halb = breite / 2 * (1 - 0.45 * ly / laenge) + (zacke - 0.5) * 3
        nass = (np.abs(dx) < halb) & (ly < laenge + (zacke - 0.5) * 10)
        kern = (np.abs(dx) < halb - 2) & (ly < laenge * 0.6)
        salz = ~nass & (np.abs(dx) < halb + 2.2) & (ly > laenge * 0.35) & (ly < laenge + 3) & (saum > 0.55)
        F = F - 1.5 * nass - 0.9 * kern + 1.4 * salz
    # ein kurzer Setzriss quer durch einen Stein, bewusst leise: deutlich gezeichnet liest er sich beim Kacheln
    # als Zeichenreihe
    r = linie([(43, 18), (45, 22), (44, 25), (47, 30)])
    F = np.where(r, 7.0, F)
    return stufenbild(F, WAND, 5, 14, geschuetzt=r)


def wand_g():
    """Schmale Steinziegel: acht Lagen zu 12,5 cm; die Rasterfugen (alle 25 cm) etwas dunkler als die Zwischenfugen."""
    labels, _ = mauerlagen(8, (11, 21), 1601)
    rng = np.random.default_rng(1602)
    anz = labels.max() + 1
    ton = rng.uniform(-1.5, 1.5, anz)
    ton[rng.choice(anz, 4, replace=False)] = -2.0                    # wenige dunkle Brandsteine
    F = WAND + je_stein(labels, ton)
    F += fase(labels, oben=(1.4,), unten=(-1.4,), links=(0.7,), rechts=(-0.7,))
    F += np.where(flecken(16, 1603, 0.7), -0.8, 0) + np.where(flecken(12, 1604, 0.72), 0.7, 0)
    # abgestossene Kanten: die Fuge frisst stellenweise einen Pixel tief in den Stein
    kante = (labels >= 0) & ((versatz(labels, 1, 0) != labels) | (versatz(labels, 0, 1) != labels)
                             | (versatz(labels, 0, -1) != labels))
    labels = np.where(kante & flecken(16, 1605, 0.66), -1, labels)
    raster = np.isin(YY % 16, (0, 15))
    F = np.where(labels < 0, np.where(raster, fugen_stufe(labels, 7.7, 6.8), 8.2), F)
    return stufenbild(F, WAND, 5, 14)


def wand_h():
    """Bemooster Stein: Quader, aus zwei Lagerfugen wachsen dicke, ausgefranste Polster und haengen in Zungen ueber den
    Stein darunter. Nur Reihe Stein: erkennbar an der Form (bauschig, haengend), dem dunklen Koerper und der groben
    Koernung aus 2 x 2 Pixeln, die der glatte Stein nicht hat."""
    labels, F = quaderwand(1701, (16, 28), 0.8)
    moos = np.zeros((N, N), bool)
    zacke = (rauschen(21, 1704) - 0.5) * 3.2
    # durchlaufende Saeume auf zwei Fugen (kacheln als Bewuchs; einzelne Flecken wuerden eine Fleckenreihe bilden)
    for k, fuge, grund, mitte, weite in ((1, 16, 2.8, 40, 26), (3, 48, 3.8, 12, 17)):
        dick = grund + (rauschen(6, 1710 + k, 1)[0] - 0.5) * 10     # je Spalte, periodisch
        dick = np.where(np.abs((np.arange(N) - mitte + N // 2) % N - N // 2) < weite, dick, -9.0)   # Saum setzt aus
        d = (YY - fuge + N // 2) % N - N // 2
        moos |= (d >= -np.clip(dick * 0.45, 0.5, 3)[None, :] - zacke) & (d <= np.clip(dick, 0.5, 8)[None, :] + zacke)
    # Zungen nach unten (x, Fuge, Laenge) und einzelne kleine Polster
    for x0, fuge, lang in ((10, 16, 13), (13, 16, 9), (39, 48, 11), (58, 48, 7), (47, 16, 6)):
        for j in range(3, lang):
            breit = 4 if j < lang * 0.55 else 2
            moos[(fuge + j) % N, np.arange(x0 + (j > lang * 0.55), x0 + (j > lang * 0.55) + breit) % N] = True
    for x, y, r in ((27, 1, 3.6), (32, 2, 2.6), (55, 33, 3.4), (3, 33, 2.4)):
        dx, dy = abstand(x + 0.5, y + 0.5)
        moos |= np.hypot(dx, dy * 1.3) < r + zacke * 0.7
    g = np.random.default_rng(1705).random((N // 2, N // 2))
    korn = np.repeat(np.repeat(g, 2, 0), 2, 1)                       # Koernung 2 x 2 Pixel
    M = np.select([korn > 0.76, korn > 0.34], [10.0, 7.7], 5.9)
    oben = moos & (~versatz(moos, -1, 0) | ~versatz(moos, -2, 0))
    M = np.where(oben, np.where(korn > 0.45, 12.6, 10.2), M)
    M = np.where(moos & ~versatz(moos, 1, 0), 5.4, M)
    schatten = ~moos & (versatz(moos, -1, 0) | versatz(moos, -2, -1))
    F = np.where(schatten, F - 2.2, F)
    F = np.where(moos, M, F)
    return stufenbild(F, WAND - 0.3, 4, 14, geschuetzt=moos)


def spitzbogen(cx, kaempfer, halb, radius):
    """Maske unter einem gedrueckten Spitzbogen (ueber der Kaempferlinie) samt Gewaende darunter."""
    xx, yy = XX + 0.5, YY + 0.5
    links = np.hypot(xx - (cx - halb + radius), yy - kaempfer) < radius
    rechts = np.hypot(xx - (cx + halb - radius), yy - kaempfer) < radius
    return ((yy <= kaempfer) & links & rechts) | ((yy > kaempfer) & (np.abs(xx - cx) < halb))


def wand_i():
    """Zugemauerte Nische: Quader ringsum, gedrueckter Spitzbogen aus Keilsteinen, darin roh vermauerter Bruchstein."""
    labels, F = quaderwand(1801, (16, 26), 0.7, verschub=[2, 13, 3, 12])
    cx, kaempfer, halb, radius = 32, 32, 18, 26
    innen = spitzbogen(cx, kaempfer, halb, radius)
    aussen = spitzbogen(cx, kaempfer, halb + 8, radius + 8)
    xx, yy = XX + 0.5, YY + 0.5
    # Keilsteine: nach Winkel um den Mittelpunkt der jeweiligen Bogenhaelfte geteilt, ein Schlussstein in der Mitte
    mx = np.where(xx < cx, cx - halb + radius, cx + halb - radius)
    winkel = np.degrees(np.arctan2(kaempfer - yy, np.abs(mx - xx)))
    keil = aussen & ~innen & (yy <= kaempfer)
    teil = np.floor(winkel / 17.0).astype(int)
    seite = (xx >= cx).astype(int)
    keilnr = np.where(np.abs(xx - cx) < 4, 30, teil * 2 + seite + 20)
    stein_i = np.where(keil, keilnr, labels)
    gewaende = aussen & ~innen & (yy > kaempfer)
    stein_i = np.where(gewaende, 40 + ((yy - kaempfer) // 16).astype(int) * 2 + seite, stein_i)
    bogen = aussen & ~innen
    grenze = bogen & ((versatz(stein_i, 0, 1) != stein_i) | (versatz(stein_i, 1, 0) != stein_i))
    aussenrand = aussen & (~versatz(aussen, -1, 0) | ~versatz(aussen, 0, -1) | ~versatz(aussen, 0, 1))
    innenrand = bogen & (versatz(innen, -1, 0) | versatz(innen, 1, 0) | versatz(innen, 0, -1) | versatz(innen, 0, 1))
    rng = np.random.default_rng(1802)
    B = 11.8 + je_stein(stein_i, rng.uniform(-0.5, 0.5, 64))
    B += np.where(~versatz(bogen, -2, 0), 1.2, 0) - np.where(innenrand, 1.4, 0)
    B = np.where(grenze | aussenrand, 6.8, B)
    F = np.where(bogen, B, F)
    # Fuellung: kleine rohe Steine, zurueckliegend (dunkler), oben im Schlagschatten des Bogens
    roh, _ = mauerlagen(8, (11, 19), 1803, schraege=2.0)
    roh = ohne_splitter(roh, 4)
    I = 9.0 + je_stein(roh, rng.uniform(-1.3, 1.3, roh.max() + 1)) + fase(roh, oben=(1.3,), unten=(-1.3,))
    I += np.where(flecken(16, 1804, 0.66), -0.8, 0)
    I = np.where(roh < 0, 7.0, I)
    tief = innen & (~versatz(innen, -3, 0) | ~versatz(innen, 0, -2))
    I = np.where(tief, I - 2.6, I)
    fuge = innen & (~versatz(innen, -1, 0) | ~versatz(innen, 0, -1) | ~versatz(innen, 0, 1))
    I = np.where(fuge, 4.6, I)
    F = np.where(innen, I, F)
    F = np.where(innen & np.isin(YY, (63,)), 5.6, F)
    return stufenbild(F, WAND - 0.4, 3, 14)


# --- Boeden ---------------------------------------------------------------------------------------------------------

def relief(F, form, hub=1.6, tief=1.8):
    """Flache erhabene Form: oben und links eine Lichtkante, unten und rechts ein Schatten auf dem Grund."""
    licht = form & (~versatz(form, -1, 0) | ~versatz(form, 0, -1))
    schatten = ~form & (versatz(form, -1, 0) | versatz(form, 0, -1))
    F = np.where(form, F + hub * 0.7, F)
    F = np.where(licht, F + hub * 0.8, F)
    return np.where(schatten, F - tief, F)


def rechteck(x0, y0, x1, y1):
    return (XX >= x0) & (XX < x1) & (YY >= y0) & (YY < y1)


def boden_f():
    """Zwei Grabplatten 0,5 x 1 m, abgetretenes Relief: links ein Kreuz, rechts ein Schwert; Schriftzeilen verwischt."""
    platte_l, platte_r = rechteck(1, 1, 31, 63), rechteck(33, 1, 63, 63)
    platte = platte_l | platte_r
    F = BODEN + np.where(platte_l, 0.5, -0.3)
    F += np.where(flecken(6, 1901, 0.62), -0.8, 0) + np.where(flecken(12, 1902, 0.68), 0.7, 0)
    labels = np.where(platte_l, 0, np.where(platte_r, 1, -1))
    F += fase(labels, oben=(1.6, 0.6), unten=(-1.4,), links=(0.8,), rechts=(-0.8,))
    for x0 in (1, 33):                                              # eingetiefte Rahmenrille
        rille = rechteck(x0 + 3, 4, x0 + 27, 60) & ~rechteck(x0 + 5, 6, x0 + 25, 58)
        F = np.where(rille, F - 1.2, F)
        F = np.where(~rille & versatz(rille, -1, 0), F + 0.7, F)
    kreuz = rechteck(14, 11, 18, 36) | rechteck(9, 17, 23, 21)
    for x, y in ((13, 10), (17, 10), (8, 16), (8, 20), (22, 16), (22, 20), (13, 35), (17, 35)):   # Tatzen
        kreuz |= rechteck(x, y, x + 2, y + 2)
    schwert = rechteck(46, 9, 50, 13) | rechteck(47, 13, 49, 17) | rechteck(40, 17, 56, 20) \
        | rechteck(40, 20, 42, 22) | rechteck(54, 20, 56, 22) | rechteck(46, 20, 50, 38) | rechteck(47, 38, 49, 43)
    abrieb = rauschen(10, 1903) > 0.62                              # ausgetretene Stellen: Relief fast weg
    glatt = F.copy()
    F = relief(F, kreuz, 1.3, 1.4)
    F = relief(F, schwert, 1.3, 1.4)
    F = np.where(rechteck(47, 22, 49, 36), F - 0.9, F)                # Hohlkehle der Klinge
    F = np.where(abrieb & (YY > 22), (F + glatt) / 2, F)
    rng = np.random.default_rng(1904)                               # verwischte Schrift: kurze Kerben
    for x0 in (8, 40):
        for y in (46, 51):
            x = x0
            while x < x0 + 15:
                w = int(rng.integers(2, 4))
                F = np.where(rechteck(x, y, x + w, y + 2), F - 1.8, F)
                x += w + 2
    riss = linie([(33, 34), (39, 37), (42, 43), (50, 45), (55, 52), (63, 54)])
    F = np.where(riss & platte, 3.6, F)
    F = np.where(~platte, fugen_stufe(labels, 3.4, 2.6), F)
    return stufenbild(F, BODEN, 1, 11, geschuetzt=riss)


def erde(seed):
    """Festgetretene Erde mit kleinen Steinen, nur aus Stein-Stufen."""
    r = rauschen(16, seed)
    E = 3.6 + np.where(r > 0.6, 1.1, 0) - np.where(r < 0.34, 1.2, 0)
    rng = np.random.default_rng(seed + 1)
    for _ in range(38):
        x, y = int(rng.integers(0, N)), int(rng.integers(0, N))
        kopf = rechteck(0, 0, 2, 2)
        kiesel = np.roll(np.roll(kopf, y, 0), x, 1)
        E = np.where(kiesel, float(rng.uniform(6.6, 8.2)), E)
        E = np.where(versatz(kiesel, -1, 0) & ~kiesel, 2.2, E)
    return E


def boden_g():
    """Gebrochene Platten: vier Platten 0,5 m; drei Bruchstuecke fehlen (eckig, an Rissen) - darunter Erde."""
    labels = np.where(np.isin(XX % 32, (0, 31)) | np.isin(YY % 32, (0, 31)), -1, (YY // 32) * 2 + XX // 32)
    rng = np.random.default_rng(2001)
    F = BODEN + 0.7 + je_stein(labels, rng.uniform(-0.6, 0.6, 4))
    F += np.where(flecken(7, 2002, 0.64), -0.8, 0) + np.where(flecken(13, 2003, 0.7), 0.7, 0)
    loecher = ([(22, 31), (30, 26), (39, 33), (35, 39), (28, 38), (25, 41)],
               [(3, 52), (10, 55), (12, 61), (3, 61)])
    loch = np.zeros((N, N), bool)
    for ecken in loecher:
        loch |= vieleck(ecken)
    risse = np.zeros((N, N), bool)
    for pfad, kipp in (([(1, 14), (8, 17), (13, 13), (21, 19), (30, 24)], 1.0),       # in das grosse Loch hinein
                       ([(45, 1), (43, 9), (48, 16), (50, 24), (55, 31)], -1.0),
                       ([(41, 33), (48, 40), (55, 39), (62, 45)], 0.9),
                       ([(16, 63), (22, 55), (29, 54)], -0.8)):
        r = linie(pfad, 1)
        risse |= r
        F = np.where(versatz(r, -1, 0) & ~r, F + kipp, F)
        F = np.where(versatz(r, 1, 0) & ~r, F - kipp, F)
    F = np.where(risse, 3.0, F)
    F += fase(labels, oben=(1.3, 0.5), unten=(-1.3,), links=(0.7,), rechts=(-0.7,))
    F = np.where(labels < 0, fugen_stufe(labels, 4.0, 3.2), F)
    E = erde(2005)
    schatten = loch & (~versatz(loch, -1, 0) | ~versatz(loch, -2, 0) | ~versatz(loch, 0, -1))
    E = np.where(schatten, 1.6, E)                                                    # Plattenkante wirft Schatten
    F = np.where(loch, E, F)
    F = np.where(~loch & (labels >= 0) & (versatz(loch, -1, 0) | versatz(loch, -2, 0)), 9.4, F)  # Bruchflaeche faengt Licht
    F = np.where(~loch & versatz(loch, 1, 0), 4.0, F)
    return stufenbild(F, BODEN - 0.1, 1, 11, geschuetzt=risse)


def knochen(F, x, y, winkel, laenge, ton, wende=1):
    """Ein Roehrenknochen: an einem Ende ein seitlich sitzender Kopf, am anderen zwei Gelenkrollen."""
    c, s = math.cos(winkel), math.sin(winkel)
    dx, dy = abstand(x + 0.5, y + 0.5)
    u, v = (dx * c + dy * s) * wende, -dx * s + dy * c
    halb = laenge / 2
    form = (np.abs(u) < halb - 1.5) & (np.abs(v) < 1.3 + 0.5 * (np.abs(u) / halb) ** 2)
    form |= np.hypot(u + halb - 1.8, v - 1.4) < 2.2                                  # Kopf
    form |= np.hypot(u + halb - 2.4, v + 0.6) < 1.7
    for seite in (-1.4, 1.4):
        form |= np.hypot(u - halb + 1.5, v - seite) < 1.6                            # Rollen
    F = np.where(~form & versatz(form, -1, 0), 3.9, F)
    F = np.where(form, ton, F)
    F = np.where(form & ~versatz(form, -1, 0), ton + 1.0, F)
    return np.where(form & ~versatz(form, 1, 0), ton - 1.1, F)


def gelenkkopf(F, x, y, ton, r=3.2):
    """Knochenende von vorn, rundlich mit dunklem Mark, wie in Knochenpflastern."""
    dx, dy = abstand(x + 0.5, y + 0.5)
    form = np.hypot(dx, dy * 1.1) < r
    F = np.where(~form & versatz(form, -1, 0), 3.9, F)
    F = np.where(form, ton, F)
    F = np.where(form & ~versatz(form, -1, 0), ton + 1.0, F)
    F = np.where(form & ~versatz(form, 1, 0), ton - 1.1, F)
    if r > 2.8:
        F = np.where(((XX - x) % N < 2) & ((YY - y) % N < 2), ton - 2.6, F)
    return F


def boden_h():
    """Knochen im Moertel, in vier Baendern zu 25 cm gelegt: lange Knochen und Gelenkkoepfe."""
    F = 5.3 + np.where(flecken(9, 2101, 0.6), 0.7, 0) - np.where(flecken(13, 2102, 0.66), 0.9, 0)
    rng = np.random.default_rng(2103)
    # je Band eine Folge: L = zwei lange Knochen uebereinander, K = vier Gelenkkoepfe, S = zwei schraege Knochen
    for band, (folge, start) in enumerate((("LKLS", 3), ("KLSL", 17), ("LSKL", 40), ("LLKS", 55))):
        y = band * 16 + 8
        breite = {"L": 20, "K": 13, "S": 11}
        x = start
        rest = N - sum(breite[t] for t in folge)
        for t in folge:
            b = breite[t]
            mx = x + b / 2
            ton = lambda: float(rng.uniform(7.6, 9.2))
            wende = int(rng.choice((-1, 1)))
            if t == "L":
                F = knochen(F, mx + rng.uniform(-1, 1), y - 3, rng.uniform(-0.12, 0.12), b - 2, ton(), wende)
                F = knochen(F, mx + rng.uniform(-4, 4), y + 3, rng.uniform(-0.16, 0.16), b - rng.integers(4, 9), ton(),
                            -wende)
            elif t == "K":
                for ix, iy, r in ((-4, -2 - wende, 3.3), (2, -3, 2.4), (0, 2, 3.2), (5, 3 * (wende < 0), 2.2)):
                    F = gelenkkopf(F, int(mx + ix), int(y + iy), ton(), r)
            else:
                neig = float(rng.uniform(0.3, 0.75)) * (-1 if band % 2 else 1)
                F = knochen(F, mx - 2, y - 1, neig, 13, ton(), wende)
                F = knochen(F, mx + 2, y + 1, -neig * 0.8, 11, ton(), -wende)
            x += b + rest / len(folge)
    F = np.where(FUGENZEILEN, np.where(YY % 16 == 0, 4.6, 4.0), F)
    return stufenbild(F, BODEN, 2, 11)


def boden_i():
    """Reihenpflaster: acht Reihen gewoelbter Steine zu 12,5 cm."""
    labels, _ = mauerlagen(8, (9, 14), 2201, schraege=1.0)
    labels = ohne_splitter(runde_ecken(labels, 1), 4)
    rng = np.random.default_rng(2202)
    anz = labels.max() + 1
    F = BODEN + 0.6 + je_stein(labels, rng.uniform(-1.2, 1.2, anz))
    F += fase(labels, oben=(1.8,), unten=(-1.5,), links=(0.9,), rechts=(-0.9,))
    F += np.where(flecken(5, 2203, 0.62), -0.9, 0) + np.where(flecken(16, 2204, 0.72), 0.8, 0)
    F = np.where(labels < 0, fugen_stufe(labels, 4.0, 3.2), F)
    return stufenbild(F, BODEN, 1, 11)


# --- Decken (Stufen 1 bis 5: nach oben verschwindend) -------------------------------------------------------------

def decke_g():
    """Bruchstein: unregelmaessige Brocken in Moertel."""
    welche, rand = zellen(streupunkte(4, 2301, 0.8), streck=1.25)
    fuge = rand < 1.1
    labels = np.where(fuge, -1, welche)
    rng = np.random.default_rng(2302)
    F = 2.4 + je_stein(labels, rng.uniform(-0.8, 0.9, 16))
    F += facetten(labels, 2303, 0.45)
    F += fase(labels, oben=(0.9,), unten=(-0.9,), links=(), rechts=())
    F += np.where(flecken(16, 2304, 0.7), -0.7, 0)
    F = np.where(fuge, 0.9, F)
    return stufenbild(F, DECKE, 1, 5)


def decke_h():
    """Russiger Stein: Quader, darueber Russfahnen mit ausgefranstem Rand."""
    labels, _ = mauerlagen(16, (20, 33), 2401)
    rng = np.random.default_rng(2402)
    F = 2.7 + je_stein(labels, rng.uniform(-0.6, 0.6, labels.max() + 1))
    F += fase(labels, oben=(0.8,), unten=(-0.6,), links=(), rechts=())
    F = np.where(labels < 0, 1.3, F)
    g = np.random.default_rng(2405).random((N // 2, N // 2))
    korn = np.repeat(np.repeat(g, 2, 0), 2, 1) - 0.5                   # ausgefranster Russrand in 2 x 2 Pixeln
    russ = rauschen(3, 2403) + (rauschen(10, 2404) - 0.5) * 0.35 + korn * 0.16
    F = F - 0.8 * (russ > 0.5) - 0.7 * (russ > 0.64) + 0.5 * (russ < 0.3)
    return stufenbild(F, DECKE, 1, 5)


def decke_i():
    """Gewoelbeputz: glatter Putz, an drei Stellen abgeplatzt - darunter Bruchstein; feine Haarrisse."""
    F = 2.6 + np.where(flecken(8, 2501, 0.62), 0.6, 0) - np.where(flecken(6, 2502, 0.66), 0.6, 0)
    welche, rand = zellen(streupunkte(8, 2503, 0.7), streck=1.2)
    stein = np.where(rand < 0.9, 0.7, 1.7 + je_stein(welche, np.random.default_rng(2504).uniform(-0.6, 0.6, 64)))
    zacke = rauschen(11, 2505)
    ab = np.zeros((N, N), bool)
    for cx, cy, rx, ry in ((14, 19, 11, 8), (46, 47, 13, 9), (52, 11, 5, 4)):
        dx, dy = abstand(cx, cy)
        ab |= np.hypot(dx / rx, dy / ry) + (zacke - 0.5) * 1.1 < 1
    risse = linie([(22, 26), (27, 33), (26, 39), (33, 44)]) | linie([(58, 52), (63, 57), (67, 56), (73, 62)]) \
        | linie([(36, 2), (34, 9), (38, 15)])
    F = np.where(risse, 1.0, F)
    F = np.where(ab, stein, F)
    F = np.where(ab & ~versatz(ab, -2, 0), 0.9, F)                                  # Schatten unter der Putzkante
    F = np.where(~ab & (versatz(ab, -1, 0) | versatz(ab, -2, 0)), 3.9, F)           # Bruchkante des Putzes
    return stufenbild(F, DECKE + 0.1, 1, 5, geschuetzt=risse)


TEXTUREN = (("catacomb_wall_e", wand_e), ("catacomb_wall_f", wand_f), ("catacomb_wall_g", wand_g),
            ("catacomb_wall_h", wand_h), ("catacomb_wall_i", wand_i), ("catacomb_floor_f", boden_f),
            ("catacomb_floor_g", boden_g), ("catacomb_floor_h", boden_h), ("catacomb_floor_i", boden_i),
            ("catacomb_ceiling_g", decke_g), ("catacomb_ceiling_h", decke_h), ("catacomb_ceiling_i", decke_i))


def main(args):
    out = args[0] if args else os.path.join(HERE, "texturen")
    farben = reihe("Stein")
    for name, malen in TEXTUREN:
        s = malen()
        speichern(os.path.join(out, name + ".png"), s, farben)
        print("%-20s Stufe %.2f (%d..%d), %d Farben" % (name, s.mean(), s.min(), s.max(), len(np.unique(s))))


if __name__ == "__main__":
    main(sys.argv[1:])
