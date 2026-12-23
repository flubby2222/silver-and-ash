"""Probe #1400, Runde 3: ruhige Grundkacheln, Motive als einzelne Akzente, gebaute Uebergaenge.

Aufruf (nur numpy, z. B. mit Blenders Python; aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -B design/proben/grafik/texturen-paket2-1400/runde3.py [Ausgabeordner]

Schreibt den ganzen Stand nach texturen/ (64 x 64, 1 m, nur Reihe Stein):
    Grundkacheln  catacomb_wall_e, _f (beide neu beruhigt), _g; catacomb_floor_g, _i; catacomb_ceiling_g, _h, _i
                  (ausser Wand E und F unveraendert aus Runde 2, gleiche Maler aus texturen.py)
    Akzente       catacomb_wall_f_moss_a, _moss_b, _arch; catacomb_floor_i_bones_a, _bones_b, _grave
    Uebergaenge   catacomb_wall_pilaster, catacomb_floor_sill
Ein Akzent ist die fertige Grundkachel mit dem Motiv darauf; ihr Rand (2 Pixel) bleibt Pixel fuer Pixel gleich, bei
Waenden ausser unten (dort steht er auf dem Boden). Das wird beim Lauf geprueft. Zwei Laeufe ergeben bitgleiche Dateien.

Stand nach Runde 4 (Urteil "Texturen uebernehmen"): Grundkacheln und Uebergaenge sind angenommen. Das Moos ist NICHT
angenommen und bleibt nur als Option; die einkachligen Akzente (arch, grave, bones_a, bones_b) sind von den groesseren
aus runde4.py abgeloest. Beide Gruppen werden beim Lauf weiter geschrieben (die Bilder von Runde 3 und 4 brauchen sie),
liegen aber nicht im Repository.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import texturen as t  # noqa: E402  (setzt auch den Pfad zu tools/textures)
from stufen import (N, XX, YY, entflecken, fase, je_stein, linie, mauerlagen, ohne_splitter,  # noqa: E402
                    rauschen, reihe, runde_ecken, speichern, stufenbild, versatz)


def basis(name):
    """Die fertigen Stufen einer Grundkachel: Wand E und F neu beruhigt, der Rest aus Runde 2."""
    neu = {"catacomb_wall_e": (wand_e3, t.weich_wand(3031, kern=0.17, korn=0.6)),
           "catacomb_wall_f": (wand_f3, t.weich_wand(3003, korn=0.6))}
    malen, nachher = neu.get(name) or next((m, n) for k, m, n in t.RUNDE2 if k == name)
    return stufenbild(**nachher(malen()))


def akzent(grund, F, geschuetzt, wand):
    """F (gemalt auf einer Kopie von grund) auf Stufen bringen; unveraenderte Pixel und der Rand bleiben die Grundkachel."""
    gleich = np.abs(F - grund) < 1e-9
    s = entflecken(np.clip(np.floor(F + 0.5), 1, 14).astype(int), gleich | geschuetzt)
    s = np.where(gleich, grund, s)
    rand = (XX < 2) | (XX >= N - 2) | (YY < 2)
    if not wand:
        rand |= YY >= N - 2
    s = np.where(rand, grund, s)
    assert (s[rand] == grund[rand]).all()
    return s


def maske_scheibe(cx, cy, rx, ry, zacke):
    """Scheibe mit ausgefranstem Rand, ohne Umlauf um die Kachel."""
    return np.hypot((XX + 0.5 - cx) / rx, (YY + 0.5 - cy) / ry) + zacke < 1.0


# --- Grundkachel Wand E ---------------------------------------------------------------------------------------------

def wand_e3():
    """Bruchstein, ruhig: aehnlich grosse Steine, sacht schwingende Lagerfugen, kein geteilter und kein heller Stein."""
    labels, _ = mauerlagen(16, (13, 19), 1431, schraege=2.0, welle=1.5, welle_seed=1432)
    labels = ohne_splitter(runde_ecken(labels, 1), 4)
    rng = np.random.default_rng(1433)
    F = t.WAND + je_stein(labels, rng.uniform(-0.3, 0.3, labels.max() + 1))
    F += fase(labels, oben=(1.0, 0.4), unten=(-1.0, -0.5), links=(0.4,), rechts=(-0.4,)) + t.randschatten(labels, 0.6)
    F += np.where(t.flecken(14, 1435, 0.7), -0.5, 0) + np.where(t.flecken(11, 1436, 0.73), 0.4, 0)
    F = np.where(labels < 0, t.fugen_stufe(labels, 8.0, 7.2), F)
    return t.Feld(F, t.WAND, 5, 14)


# --- Grundkachel Wand F ---------------------------------------------------------------------------------------------

def wand_f3():
    """Grosse Quader, ruhig. Die fuenf Laufspuren aus Runde 2 standen in jeder Kachel an derselben Stelle und machten
    den 1-m-Takt sichtbar; Feuchte kommt jetzt aus der zweiten Schicht. Geblieben ist der leise Setzriss."""
    _, F = t.quaderwand(1501, (20, 31), 0.45)
    r = linie([(43, 18), (45, 22), (44, 25), (47, 30)])
    F = np.where(r, 7.6, F)
    return t.Feld(F, t.WAND, 5, 14, geschuetzt=r)


# --- Akzente Moos ---------------------------------------------------------------------------------------------------

def moos(huegel, seed):
    """Flacher Bewuchs vom Boden herauf: huegel = (Mitte, Halbbreite, Hoehe) in Pixeln. Er kriecht in die Fugen, bleibt
    aber eine Haut auf dem Stein - kein Schlagschatten, nur eine schmale helle Kante."""
    grund = basis("catacomb_wall_f")
    F = grund.astype(float)
    x, hoehe_px = XX + 0.5, N - YY - 0.5
    h = np.zeros((N, N))
    for mitte, halb, hoch in huegel:
        h = np.maximum(h, hoch * np.clip(1 - ((x - mitte) / halb) ** 2, 0, None))
    kraus = (rauschen(11, seed) - 0.5) * 11 + (rauschen(23, seed + 1) - 0.5) * 7
    d = h - hoehe_px + np.where(h > 0, kraus, -20.0)                          # > 0: bewachsen
    d = d - np.clip(9 - np.minimum(XX, N - 1 - XX), 0, None) * 2.6                # zum Kachelrand hin auslaufen
    fuge = grund <= 9
    bewuchs = (d > 0) | (fuge & (d > -7) & (rauschen(19, seed + 2) > 0.42))   # Auslaeufer in den Fugen
    saum = ~bewuchs & (d > -5) & (rauschen(27, seed + 3) > 0.6)               # einzelne Sporen davor
    korn = rauschen(27, seed + 4)
    M = np.where(d > 9, 6.0, 7.3) + np.where(korn > 0.66, 2.2, 0) - np.where(korn < 0.3, 1.2, 0)
    M = np.where(bewuchs & ~versatz(bewuchs, -1, 0) & (d > -1), M + 1.6, M)
    F = np.where(bewuchs, M, F)
    F = np.where(saum, F - 2.4, F)
    return akzent(grund, F, bewuchs | saum, wand=True)


MOOS_A = ((22, 24, 18), (42, 17, 11), (15, 10, 23))
MOOS_B = ((40, 23, 13), (25, 20, 7), (48, 11, 21))


# --- Akzent zugemauerter Rundbogen ----------------------------------------------------------------------------------

def bogen():
    grund = basis("catacomb_wall_f")
    F = grund.astype(float)
    cx, kaempfer, ri, ra = 32.0, 31.0, 17.0, 26.0
    xx, yy = XX + 0.5, YY + 0.5

    def form(r):
        return ((yy <= kaempfer) & (np.hypot(xx - cx, yy - kaempfer) < r)) | ((yy > kaempfer) & (np.abs(xx - cx) < r))

    innen, aussen = form(ri), form(ra)
    ring = aussen & ~innen
    winkel = np.degrees(np.arctan2(kaempfer - yy, xx - cx))
    keil = np.floor((winkel + 1e-6) / (180 / 7)).astype(int)                 # sieben Keilsteine
    nr = np.where(yy <= kaempfer, keil, 10 + ((YY + 1) // 16) * 2 + (xx > cx))   # Gewaende auf dem 0,25-m-Raster
    rng = np.random.default_rng(1851)
    B = 12.0 + je_stein(nr, rng.uniform(-0.7, 0.6, 32))
    B += np.where(ring & ~versatz(aussen, -2, 0), 1.0, 0)                     # Licht oben auf dem Bogen
    B -= np.where(ring & (versatz(innen, 2, 0) | versatz(innen, 0, 2) | versatz(innen, 0, -2)), 1.6, 0)
    B += np.where(t.flecken(16, 1852, 0.66), -1.0, 0)                        # verwittert
    grenze = ring & ((versatz(nr, 0, 1) != nr) & versatz(ring, 0, 1) | (versatz(nr, 1, 0) != nr) & versatz(ring, 1, 0))
    rand = aussen & (~versatz(aussen, -1, 0) | ~versatz(aussen, 0, -1) | ~versatz(aussen, 0, 1))
    B = np.where(grenze | rand, 6.6, B)
    abgeschlagen = maske_scheibe(12, 18, 3.5, 3, (rauschen(17, 1853) - 0.5) * 0.9) & ring
    B = np.where(abgeschlagen, 7.6, B)
    F = np.where(ring, B, F)
    F = np.where(~aussen & (versatz(aussen, -1, 0) | versatz(aussen, -1, -2)), F - 1.6, F)   # Schatten des Bogens
    roh, _ = mauerlagen(8, (9, 16), 1854, schraege=3.0, welle=1.6, welle_seed=1855)          # in Eile zugesetzt
    roh = ohne_splitter(runde_ecken(roh, 1), 3)
    I = 8.8 + je_stein(roh, rng.uniform(-1.7, 1.5, roh.max() + 1)) + fase(roh, oben=(1.4,), unten=(-1.4,))
    I = np.where(roh < 0, 6.2, I)
    I = np.where(innen & (~versatz(innen, -3, 0) | ~versatz(innen, 0, -3)), I - 2.8, I)      # liegt tief: Schatten
    I = np.where(innen & (~versatz(innen, -1, 0) | ~versatz(innen, 0, -1) | ~versatz(innen, 0, 1)), 3.6, I)
    loch = np.zeros((N, N), bool)                                            # der fehlende Stein
    loch[33:40, 30:40] = True
    loch[32, 32:38] = True
    loch[40, 31:36] = True
    I = np.where(loch, 1.4, I)
    I = np.where(~loch & versatz(loch, -1, 0), 11.6, I)                      # Unterkante faengt Licht
    I = np.where(~loch & (versatz(loch, 1, 0) | versatz(loch, 0, 1) | versatz(loch, 0, -1)), 6.0, I)
    F = np.where(innen, I, F)
    brocken = (YY >= 57) & (np.abs(xx - cx) < ra)                            # Bankstein am Fuss
    F = np.where(brocken, 10.6 + np.where(t.flecken(14, 1856, 0.62), -1.0, 0), F)
    F = np.where((YY == 57) & brocken, 13.0, F)
    F = np.where((YY == 56) & (np.abs(xx - cx) < ri), 3.6, F)
    F = np.where((YY >= 62) & brocken, F - 2.6, F)                           # Schmutz am Boden
    F = np.where(brocken & np.isin(XX, (25, 26)) & (YY > 57), 6.6, F)
    return akzent(grund, F, ring | loch, wand=True)


# --- Akzente Knochen ------------------------------------------------------------------------------------------------

def senke(F, scheiben, seed):
    """Eingesunkenes Pflaster: Erde mit ausgefranstem Rand, die Steinkante oben wirft Schatten."""
    zacke = (rauschen(11, seed) - 0.5) * 0.6
    loch = np.zeros((N, N), bool)
    for cx, cy, rx, ry in scheiben:
        loch |= maske_scheibe(cx, cy, rx, ry, zacke)
    loch &= (XX >= 4) & (XX < N - 4) & (YY >= 4) & (YY < N - 4)
    E = 3.8 + (rauschen(12, seed + 1) - 0.5) * 1.8 + (rauschen(26, seed + 2) - 0.5) * 1.2
    E = np.where(loch & (~versatz(loch, -1, 0) | ~versatz(loch, -2, 0) | ~versatz(loch, 0, -1)), 2.0, E)
    kante = ~loch & (versatz(loch, 1, 0) | versatz(loch, 0, 1))
    F = np.where(~loch & (versatz(loch, -1, 0) | versatz(loch, -2, 0)), F + 1.4, F)
    F = np.where(kante, F - 1.2, F)
    return np.where(loch, E, F), loch


def brocken(F, stellen):
    """Lose Pflastersteine, die in der Senke liegen."""
    for x, y, w, h, ton in stellen:
        m = np.zeros((N, N), bool)
        m[y:y + h, x:x + w] = True
        m[y, x] = m[y + h - 1, x + w - 1] = False
        F = np.where(~m & (versatz(m, -1, 0) | versatz(m, -1, -1)), F - 1.6, F)
        F = np.where(m, ton, F)
        F = np.where(m & ~versatz(m, -1, 0), ton + 1.4, F)
    return F


def knochen_a():
    """Verstreute Reste in der Senke: Schaedel oben links, die Langknochen liegen kreuz und quer daneben."""
    grund = basis("catacomb_floor_i")
    F, loch = senke(grund.astype(float), ((21, 23, 15, 14), (38, 35, 18, 14), (26, 45, 14, 10)), 2131)
    F = brocken(F, ((43, 19, 6, 5, 7.0), (12, 40, 6, 6, 6.4), (45, 48, 5, 4, 7.2), (27, 30, 4, 4, 6.0)))
    form = np.zeros((N, N), bool)
    for a, b, ton in (((31, 42), (52, 29), 9.2), ((17, 46), (37, 51), 8.6), ((33, 22), (39, 33), 8.4)):
        F, m = t.langknochen(F, a, b, ton)
        form |= m
    F, m = t.stempel(F, t.SCHAEDEL, 13, 17, dict(H=11.4, M=10.0, D=8.0, O=2.4))
    return akzent(grund, F, form | m, wand=False)


def knochen_b():
    """Brustkorb mit Wirbelsaeule und ein gebrochener Knochen."""
    grund = basis("catacomb_floor_i")
    F, loch = senke(grund.astype(float), ((34, 30, 21, 19), (27, 45, 15, 12), (45, 20, 10, 9)), 2141)
    F = brocken(F, ((12, 46, 7, 5, 7.0), (49, 40, 5, 6, 6.6)))
    form = np.zeros((N, N), bool)
    rippen = []                                                              # vier Paare, nach unten kuerzer
    for y, w in ((18, 14), (24, 15), (30, 13), (36, 10)):
        rippen.append([(31, y + 1), (31 - w * 0.45, y - 1), (31 - w * 0.85, y + 1), (31 - w, y + 5)])
        rippen.append([(36, y + 1), (36 + w * 0.45, y - 1), (36 + w * 0.8, y + 1), (36 + w * 0.92, y + 4)])
    del rippen[5]                                                            # eine Rippe fehlt
    rippe = np.zeros((N, N), bool)
    for pfad in rippen:
        rippe |= linie(pfad, 2)
    F = np.where(~rippe & (versatz(rippe, -1, 0) | versatz(rippe, -2, -1)), F - 1.4, F)
    F = np.where(rippe, 9.0, F)
    F = np.where(rippe & ~versatz(rippe, -1, 0), 10.2, F)
    form |= rippe
    for i, y in enumerate((14, 19, 24, 29, 34, 39, 45)):                     # Wirbel
        x = 32 + (i >= 5) + (i >= 6) * 2
        w = np.zeros((N, N), bool)
        w[y:y + 4, x:x + 4] = True
        F = np.where(~w & versatz(w, -1, 0), 2.2, F)
        F = np.where(w, 9.6, F)
        F = np.where(w & ~versatz(w, -1, 0), 11.0, F)
        F = np.where(w & ~versatz(w, 1, 0), 7.6, F)
        form |= w
    for a, b in (((15, 36), (21, 50)), ((39, 49), (50, 52))):
        F, m = t.langknochen(F, a, b, 8.8)
        form |= m
    return akzent(grund, F, form, wand=False)


# --- Akzent Grabplatte ----------------------------------------------------------------------------------------------

def grabplatte():
    grund = basis("catacomb_floor_i")
    F = grund.astype(float)
    x0, y0, x1, y1 = 15, 3, 49, 61
    platte = t.rechteck(x0, y0, x1, y1)
    for x, y in ((x0, y0), (x1 - 1, y0), (x0, y1 - 1), (x1 - 1, y1 - 1), (x0 + 1, y0), (x1 - 1, y1 - 2)):
        platte[y, x] = False
    platte &= ~((XX + YY < x0 + y0 + 5))                                     # abgebrochene Ecke
    fuge = ~platte & t.rechteck(x0 - 1, y0 - 1, x1 + 1, y1 + 1)
    F = np.where(fuge, 3.2, F)
    P = 8.2 + np.where(t.flecken(7, 1911, 0.62), -0.8, 0) + np.where(t.flecken(13, 1912, 0.7), 0.6, 0)
    P = np.where(platte & (~versatz(platte, -1, 0) | ~versatz(platte, 0, -1)), P + 2.0, P)
    P = np.where(platte & (~versatz(platte, 1, 0) | ~versatz(platte, 0, 1)), P - 1.8, P)
    rille = t.rechteck(x0 + 3, y0 + 3, x1 - 3, y1 - 3) & ~t.rechteck(x0 + 5, y0 + 5, x1 - 5, y1 - 5)
    P = np.where(rille, P - 1.6, P)
    P = np.where(~rille & versatz(rille, -1, 0), P + 1.0, P)
    kreuz = t.rechteck(30, 12, 34, 38) | t.rechteck(24, 18, 40, 22)
    for x, y in ((29, 11), (33, 11), (23, 17), (23, 21), (39, 17), (39, 21), (29, 37), (33, 37)):
        kreuz |= t.rechteck(x, y, x + 2, y + 2)
    glatt = P.copy()
    P = t.relief(P, kreuz, 1.6, 1.8)
    P = np.where((rauschen(10, 1913) > 0.64) & (YY > 24), (P + glatt) / 2, P)      # ausgetreten
    rng = np.random.default_rng(1914)
    for y in (44, 50):                                                       # unlesbare Zeilen
        x = 23
        while x < 40:
            w = int(rng.integers(2, 4))
            P = np.where(t.rechteck(x, y, min(x + w, 41), y + 2), P - 2.2, P)
            x += w + 2
    riss = linie([(15, 40), (21, 42), (26, 41), (33, 47), (41, 49), (48, 55)])
    P = np.where(riss, 3.4, P)
    F = np.where(platte, P, F)
    return akzent(grund, F, riss & platte, wand=False)


# --- Uebergaenge ----------------------------------------------------------------------------------------------------

def pilaster():
    """Wandvorlage: ein breiter, vorstehender Schaft aus grossen Quadern, seitlich schmale zurueckliegende Steine mit
    einer Fuge an beiden Kachelraendern. Passt damit zwischen je zwei Wandsorten; Lagerfugen alle 0,25 m."""
    lage = (YY + 1) % N // 16                                                # Fugen auf den Zeilen 16k-1 und 16k
    fugen_y = np.isin(YY % 16, (0, 15))
    schaft = (XX >= 11) & (XX < 53)
    teilung = (lage % 2 == 1) & np.isin(XX, (31, 32))                        # jede zweite Lage zwei Steine
    seite = ((XX >= 2) & (XX < 9)) | ((XX >= 55) & (XX < N - 2))
    labels = np.where(schaft & ~fugen_y & ~teilung, lage * 2 + (XX > 32) * (lage % 2), -1)
    labels = np.where(seite & ~fugen_y, 8 + lage * 2 + (XX > 32), labels)
    rng = np.random.default_rng(2601)
    F = np.where(schaft, 11.9, 9.6) + je_stein(labels, rng.uniform(-0.4, 0.4, 16))
    F += fase(labels, oben=(1.4, 0.5), unten=(-1.4, -0.6))
    F += np.where(t.flecken(14, 2602, 0.68), -0.7, 0) + np.where(t.flecken(11, 2603, 0.73), 0.5, 0)
    F = np.where(labels < 0, np.where(YY % 16 == 0, 7.8, 6.8), F)
    F = np.where((XX >= 9) & (XX < 11), 7.0, F)                              # Hohlkehle links
    F = np.where((XX == 11) | (XX == 12), np.where(fugen_y, 9.0, 13.6), F)   # Lichtkante des Schafts
    F = np.where((XX == 51) | (XX == 52), np.where(fugen_y, 6.0, 8.8), F)    # Schattenkante
    F = np.where((XX >= 53) & (XX < 57), F - np.where(XX < 55, 4.0, 2.4), F)  # Schlagschatten des Schafts
    F = np.where(np.isin(XX, (0, N - 1)), 6.8, F)
    return t.Feld(F, t.WAND, 4, 14)


def schwelle():
    """Trittstein quer durch den Raum: ein durchlaufender Balken (1 m je Stueck), davor und dahinter eine schmale Lage
    kleiner Steine, die an beide Bodensorten anschliesst. Fuer die andere Richtung wird die Kachel gedreht."""
    balken = (YY >= 13) & (YY < 51) & ~np.isin(XX, (0, N - 1))
    labels = np.where(balken, 0, -1)
    for k, (lage, breiten, versatz_x) in enumerate((((0, 11), (17, 12, 19, 16), 5), ((53, 64), (14, 20, 13, 17), 27))):
        x = versatz_x
        for i, w in enumerate(breiten):
            stein = (YY >= lage[0]) & (YY < lage[1]) & ((XX - x) % N < w - 2)
            labels = np.where(stein, 1 + k * 4 + i, labels)
            x += w
    labels = runde_ecken(labels, 1)
    rng = np.random.default_rng(2701)
    F = np.where(balken, 8.6, 6.6) + je_stein(labels, rng.uniform(-0.4, 0.4, 9))
    F += fase(labels, oben=(1.6, 0.6), unten=(-1.6, -0.7), links=(0.6,), rechts=(-0.6,))
    F += np.where(t.flecken(7, 2702, 0.62), -0.7, 0) + np.where(t.flecken(13, 2703, 0.7), 0.5, 0)
    F = np.where(balken & (YY >= 24) & (YY < 38) & t.flecken(9, 2704, 0.45), F + 0.8, F)       # ausgetretene Mitte
    F = np.where(labels < 0, 3.6, F)
    return t.Feld(F, t.BODEN, 1, 12)


def main(args):
    out = args[0] if args else os.path.join(HERE, "texturen")
    farben = reihe("Stein")

    def schreib(name, s):
        speichern(os.path.join(out, name + ".png"), s, farben)
        print("%-28s Stufe %.2f (%d..%d)" % (name, s.mean(), s.min(), s.max()))

    for name in ("catacomb_wall_e", "catacomb_wall_f", "catacomb_wall_g", "catacomb_floor_g", "catacomb_floor_i",
                 "catacomb_ceiling_g", "catacomb_ceiling_h", "catacomb_ceiling_i"):
        schreib(name, basis(name))
    schreib("catacomb_wall_f_moss_a", moos(MOOS_A, 3101))
    schreib("catacomb_wall_f_moss_b", moos(MOOS_B, 3111))
    schreib("catacomb_wall_f_arch", bogen())
    schreib("catacomb_floor_i_bones_a", knochen_a())
    schreib("catacomb_floor_i_bones_b", knochen_b())
    schreib("catacomb_floor_i_grave", grabplatte())
    schreib("catacomb_wall_pilaster", stufenbild(**t.weich_wand(3201, kern=0.1, korn=0.6)(pilaster())))
    schreib("catacomb_floor_sill", stufenbild(**t.weich_boden(3202, kern=0.12, korn=0.6)(schwelle())))


if __name__ == "__main__":
    main(sys.argv[1:])
