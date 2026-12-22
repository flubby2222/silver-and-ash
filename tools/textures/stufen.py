"""Bausteine, um Level-Texturen direkt in den Stufen einer Palettenreihe zu malen (64 x 64, nahtlos, nur numpy).

Gemalt wird ein Feld F aus Stufen (Kommazahlen), Zeile 0 oben. Alle Masken und Nachbarschaften laufen um die Kachel
herum (Torus), damit nichts an der Naht endet. farbbild() rundet auf ganze Stufen, raeumt einzelne Pixel weg (Regel 33:
keine Koernung unter 2 x 2), stellt die mittlere Stufe ein und setzt die Farben der Reihe ein.

Verwendet von design/proben/grafik/texturen-paket2-1400/texturen.py (#1400); gedacht fuer weitere Ebenen, die nur die
Reihe wechseln.
"""
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import png_schlank  # noqa: E402

N = 64
YY, XX = np.mgrid[0:N, 0:N]


def reihe(name="Stein"):
    pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
    return np.array(next(r for r in pal["grund"] if r["name"] == name)["farben"], np.uint8)


def rauschen(zellen, seed, zellen_y=None):
    """Periodisches Wertrauschen 0..1 (zellen waagerecht, zellen_y senkrecht)."""
    cx, cy = zellen, zellen_y or zellen
    g = np.random.default_rng(seed).random((cy, cx))
    ty, tx = np.arange(N) / N * cy, np.arange(N) / N * cx
    y0, x0 = ty.astype(int) % cy, tx.astype(int) % cx
    y1, x1 = (y0 + 1) % cy, (x0 + 1) % cx
    fy, fx = ty - np.floor(ty), tx - np.floor(tx)
    fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
    a, b, c, d = g[y0][:, x0], g[y0][:, x1], g[y1][:, x0], g[y1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def versatz(a, dy, dx):
    """a(y+dy, x+dx) auf dem Torus: versatz(m, -1, 0) liefert je Pixel den Wert darueber."""
    return np.roll(np.roll(a, -dy, axis=0), -dx, axis=1)


def abstand(px, py):
    """Vorzeichenbehafteter Abstand aller Pixel zum Punkt (px, py) auf dem Torus: (dx, dy)."""
    return (XX - px + N / 2) % N - N / 2, (YY - py + N / 2) % N - N / 2


def fase(labels, oben=(1.4, 0.7), unten=(-1.4, -0.7), links=(0.6,), rechts=(-0.6,)):
    """Licht von oben auf jedem Stein (labels >= 0; Fuge = -1): Oberkante hell, Unterkante dunkel, je Pixelreihe ein
    Wert aus dem Tupel; links und rechts schwaecher. Rueckgabe: Aufschlag in Stufen."""
    out = np.zeros((N, N))
    stein = labels >= 0
    for werte, dy, dx in ((oben, -1, 0), (unten, 1, 0), (links, 0, -1), (rechts, 0, 1)):
        belegt = np.zeros((N, N), bool)
        for i, w in enumerate(werte):
            rand = stein & (versatz(labels, dy * (i + 1), dx * (i + 1)) != labels) & ~belegt
            out[rand] += w
            belegt |= rand
    return out


def je_stein(labels, werte):
    """Wert je Stein-Nummer als Feld (Fuge: 0)."""
    w = np.asarray(werte, float)
    return np.where(labels >= 0, w[np.maximum(labels, 0) % len(w)], 0.0)


def mauerlagen(hoehe, breiten, seed, verschub=None, schraege=0.0, welle=0.0, welle_seed=0):
    """Lagen gleicher Hoehe mit Steinen zufaelliger Breite. Lagerfugen liegen auf den Zeilen k*hoehe-1 und k*hoehe
    (2 Pixel), Stossfugen 2 Pixel breit. schraege: Stossfugen kippen um bis zu so viele Pixel; welle: die Lagerfugen
    schwingen um bis zu so viele Pixel, an den Raendern links und rechts genau auf dem Raster.
    Rueckgabe: labels (-1 = Fuge), lage (Nummer je Pixel)."""
    rng = np.random.default_rng(seed)
    anz = N // hoehe
    rand = np.clip((np.minimum(XX, N - 1 - XX) - 3) / 8.0, 0, 1)         # 0 am Kachelrand, 1 im Inneren
    hub = []
    for k in range(anz):
        r = (rauschen(5, welle_seed + 17 * k)[0] - 0.5) * 2 * welle
        hub.append(np.rint(r[None, :] * rand[:1]).astype(int)[0])
    labels = np.full((N, N), -1)
    lage = np.zeros((N, N), int)
    nummer = 0
    for k in range(anz):
        cuts, x = [], 0
        while x < N:
            w = int(rng.integers(breiten[0], breiten[1] + 1))
            if N - (x + w) < breiten[0]:
                w = N - x
            cuts.append(x)
            x += w
        s = int(rng.integers(0, N)) if verschub is None else verschub[k]
        cuts = sorted((c + s) % N for c in cuts)
        kipp = rng.uniform(-schraege, schraege, len(cuts))
        for x in range(N):
            oben = k * hoehe + hub[k][x]
            unten = (k + 1) * hoehe + hub[(k + 1) % anz][x]
            for y in range(oben + 1, unten - 1):
                u = (y - oben) / max(1, unten - oben) - 0.5
                pos = [(c + int(round(kp * 2 * u))) % N for c, kp in zip(cuts, kipp)]
                lage[y % N, x] = k
                if any((x - p) % N < 2 for p in pos):
                    continue
                i = max(range(len(cuts)), key=lambda j: -((x - pos[j]) % N))   # naechste Fuge links
                labels[y % N, x] = nummer + i
        nummer += len(cuts)
    return labels, lage


def runde_ecken(labels, r=1):
    """Ecken der Steine abrunden: wo waagerecht und senkrecht zugleich die Fuge nah ist, wird Fuge."""
    out = labels.copy()
    for dy in (-1, 1):
        for dx in (-1, 1):
            ecke = (labels >= 0) & (versatz(labels, dy * r, 0) != labels) & (versatz(labels, 0, dx * r) != labels)
            out[ecke] = -1
    return out


def ohne_splitter(labels, breite=4):
    """Steinreste, die waagerecht oder senkrecht schmaler als breite sind, werden Fuge."""
    out = labels.copy()
    for achse in ((0, 1), (1, 0)):
        lauf = np.ones((N, N), int)
        for richtung in (1, -1):
            weiter = out >= 0
            for i in range(1, breite):
                weiter &= versatz(out, achse[0] * richtung * i, achse[1] * richtung * i) == out
                lauf += weiter
        out = np.where((out >= 0) & (lauf < breite), -1, out)
    return out


def zellen(punkte, streck=1.0):
    """Voronoi auf dem Torus um die Punkte (x, y); streck > 1 macht die Zellen breiter als hoch.
    Rueckgabe: Nummer je Pixel, Abstand zur Zellgrenze in Pixeln."""
    d = []
    for px, py in punkte:
        dx, dy = abstand(px, py)
        d.append(np.hypot(dx / streck, dy))
    d = np.array(d)
    welche = d.argmin(0)
    s = np.sort(d, axis=0)
    return welche, (s[1] - s[0]) / 2


def streupunkte(k, seed, spiel=0.55):
    """k x k Punkte auf einem Raster, je um bis zu spiel/2 Zellweiten verschoben."""
    rng = np.random.default_rng(seed)
    w = N / k
    return [((i + 0.5 + rng.uniform(-spiel, spiel) / 2) * w, (j + 0.5 + rng.uniform(-spiel, spiel) / 2) * w)
            for i in range(k) for j in range(k)]


def vieleck(punkte):
    """Maske eines Vielecks (x, y), periodisch ueber die Kachel."""
    innen = np.zeros((N, N), bool)
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            x, y = XX + 0.5 + ox, YY + 0.5 + oy
            m = np.zeros((N, N), bool)
            for (xa, ya), (xb, yb) in zip(punkte, punkte[1:] + punkte[:1]):
                if ya != yb:
                    m ^= ((ya <= y) != (yb <= y)) & (x < xa + (y - ya) * (xb - xa) / (yb - ya))
            innen |= m
    return innen


def linie(punkte, breite=1):
    """Maske einer Linie durch die Punkte (x, y), periodisch; breite in Pixeln."""
    m = np.zeros((N, N), bool)
    for (x0, y0), (x1, y1) in zip(punkte[:-1], punkte[1:]):
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(n + 1):
            x = int(round(x0 + (x1 - x0) * i / n))
            y = int(round(y0 + (y1 - y0) * i / n))
            for a in range(breite):
                for b in range(breite):
                    m[(y + a) % N, (x + b) % N] = True
    return m


def entflecken(s, geschuetzt=None, runden=2):
    """Einzelne Pixel ohne gleichen Nachbarn (oben, unten, links, rechts) auf den haeufigsten Nachbarwert setzen."""
    for _ in range(runden):
        nb = np.stack([versatz(s, -1, 0), versatz(s, 1, 0), versatz(s, 0, -1), versatz(s, 0, 1)])
        allein = (nb != s[None]).all(0)
        if geschuetzt is not None:
            allein &= ~geschuetzt
        med = np.sort(nb, axis=0)[1]
        s = np.where(allein, med, s)
    return s


def weichzeichnen(F, mittel, dunkel=0.75, hell=0.65, kern=0.2):
    """Kontrast um mittel stauchen (Dunkles und Helles getrennt) und mit [kern, 1-2*kern, kern] je Richtung periodisch
    verwischen: weiche Fugen und Kanten wie bei den aus vierfacher Groesse heruntergerechneten Texturen des Bestands."""
    d = F - mittel
    G = mittel + np.where(d < 0, d * dunkel, d * hell)
    for achse in (0, 1):
        G = (1 - 2 * kern) * G + kern * (np.roll(G, 1, achse) + np.roll(G, -1, achse))
    return G


def fugenabstand(labels, bis=8):
    """Je Pixel der Abstand (in Schritten waagerecht/senkrecht) zur naechsten Fuge (labels < 0), hoechstens bis."""
    nah = labels < 0
    out = np.where(nah, 0, bis)
    for i in range(1, bis):
        nah = nah | versatz(nah, -1, 0) | versatz(nah, 1, 0) | versatz(nah, 0, -1) | versatz(nah, 0, 1)
        out = np.where(nah & (out == bis), i, out)
    return out


def stufenbild(F, mittel, unten=1, oben=14, geschuetzt=None):
    """F auf ganze Stufen runden, so verschoben, dass der Mittelwert mittel ist, Einzelpixel entfernt."""
    off = mittel - F.mean()
    best = None
    for d in np.linspace(-1.0, 1.0, 81):                    # Verschiebung, deren Mittelwert am naechsten liegt
        s = entflecken(np.clip(np.floor(F + off + d + 0.5), unten, oben).astype(int), geschuetzt)
        if best is None or abs(s.mean() - mittel) < abs(best.mean() - mittel):
            best = s
    return best


def speichern(pfad, stufen, farben):
    """Stufenfeld als schlankes PNG (Palette)."""
    rgb = farben[stufen]
    px = [tuple(int(v) for v in p) + (255,) for p in rgb.reshape(-1, 3)]
    os.makedirs(os.path.dirname(os.path.abspath(pfad)), exist_ok=True)
    with open(pfad, "wb") as f:
        f.write(png_schlank.kodieren(stufen.shape[1], stufen.shape[0], px))
