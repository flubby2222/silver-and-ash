"""Erdraum-Texturen (Issue #1402): Erdwand mit Schichten, festgetretener Erdboden, rohe Erddecke.
Je Kachel 512 x 512 Texel = 8 x 8 m (64 px/m wie alle Flaechen; Boden und Decke brauchen im Spiel TileSize 8). Mit 4 m kam
jede Wurzel dreimal auf derselben Wand vor. Die Waende liegen im Probestueck vorlaeufig quer auf 6,4 m mit Versatz je Wand
(WAND_S in ansichten.py; das kann das Spiel noch nicht). Dabei wiederholt sich auf der 10 m breiten Rueckwand ein 3,6 m
breiter Streifen samt Wurzel (mit 8 m: 2 m); entschieden wird am Spielbild in #1416.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    blender -b -t 2 --python tools/textures/erdraum.py -- <Ausgabeordner> [--fassung r1|r2]

--fassung: r2 (Vorgabe, erdraum_r2.py) liegt im Spiel ("43 passt", 2026-12-27); sie malt Schollen in der Sprache der Mauer und
schreibt nur Variante a. r1 ist die erste, gemalte Fassung; der Mensch fand sie nicht passend zum uebrigen Stil. Ihre Bilder
liegen in design/archiv/modelle/erdraum-vor-r2-1416.

Schreibt erde_wall_a..d.png, erde_floor_a..d.png, erde_ceiling_a..d.png. Alles per Skript mit festem Seed, nichts
heruntergeladen. Jede Variante ist eine ganze Kachel fuer sich (das Spiel nimmt je Raum und Flaeche eine).

Farbreihe ERDE (in hauptpalette.json unter "raeume" als Erdraum, Issue #1416): matte Braun-Grau-Stufen, wenig Saettigung, unten kuehl wie der
Nebel, oben lehmig-grau; 10 und 11 sind die fahlen Toene fuer Wurzeln und helle Steine. Kein Rot, keine Beutestufen-Farbe.
Gemalt wird ein Stufenwert (0..11) im Raum der Kachel (periodisch, damit sie nahtlos aneinanderliegt), dann hart auf die
Stufe gerundet - kein Dithering in der Textur, keine Einzeltexel (Regel 33).
"""
import math
import os
import sys

import numpy as np

# Stufe 0 (dunkel) .. 11 (fahl)
ERDE = [(22, 15, 20), (34, 26, 25), (47, 36, 33), (60, 48, 40), (73, 59, 47), (87, 72, 56),
        (102, 86, 67), (118, 101, 78), (135, 117, 92), (154, 137, 109), (176, 159, 126), (199, 184, 151)]
N = 512                                                    # Texel je Kachel
METER = 8.0                                                # Kachelweite (TileSize)
K = N // 256                                               # Zellen je Kante der Rauschfelder wachsen mit der Kachel
Y, X = np.mgrid[0:N, 0:N].astype(float)


def _raster(zx, zy, seed):
    """Periodisches Wertrauschen 0..1 mit zx x zy Gitterzellen auf der ganzen Kachel."""
    zx, zy = zx * K, zy * K
    g = np.random.default_rng(seed).random((zy, zx))

    def an(x, y):
        u, v = x * zx / N, y * zy / N
        i, j = np.floor(u).astype(int), np.floor(v).astype(int)
        fu, fv = u - i, v - j
        fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
        a, b = g[j % zy, i % zx], g[j % zy, (i + 1) % zx]
        c, d = g[(j + 1) % zy, i % zx], g[(j + 1) % zy, (i + 1) % zx]
        return (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv
    return an


def rauschen(zx, seed, zy=None, x=X, y=Y):
    return _raster(zx, zy or zx, seed)(x, y)


def verzerrung(seed, weit, zellen=12):
    """Zwei Felder -weit..weit, um die eine Form verschoben wird, damit sie nicht wie mit dem Zirkel gezogen aussieht."""
    return ((rauschen(zellen, seed) - 0.5) * 2 * weit, (rauschen(zellen, seed + 1) - 0.5) * 2 * weit)


def abstand(cx, cy):
    """Kuerzester Abstand (dx, dy) jedes Texels zu (cx, cy) ueber die Kachelnaht hinweg."""
    return (X + 0.5 - cx + N / 2) % N - N / 2, (Y + 0.5 - cy + N / 2) % N - N / 2


def ellipse(cx, cy, rx, ry, winkel=0.0, stoer=None):
    """Normierter Abstand (< 1 innen) zu einer gedrehten Ellipse; stoer: (dx, dy)-Verzerrung in Texeln."""
    weit = int(max(rx, ry) + 12)                            # nur das Fenster um die Ellipse rechnen
    spalten = np.arange(int(cx) - weit, int(cx) + weit + 1)
    zeilen = np.arange(int(cy) - weit, int(cy) + weit + 1)
    feld = np.ix_(zeilen % N, spalten % N)
    dx, dy = np.meshgrid(spalten + 0.5 - cx, zeilen + 0.5 - cy)
    if stoer is not None:
        dx, dy = dx + stoer[0][feld], dy + stoer[1][feld]
    c, s = math.cos(winkel), math.sin(winkel)
    u, w = dx * c + dy * s, -dx * s + dy * c
    out = np.full((N, N), 99.0)
    out[feld] = np.sqrt((u / rx) ** 2 + (w / ry) ** 2)
    return out


def schieben(m, dx, dy):
    """Maske um (dx, dy) Texel verschoben (mit Umbruch an der Naht)."""
    return np.roll(np.roll(m, dy, 0), dx, 1)


def krumen(v, rng, zahl, rmin, rmax, deltas, flach=0.7, wo=None, stoer=None):
    """Kleine Flecken um eine Stufe heller oder dunkler: die Erde kruemelt, statt glatt zu sein."""
    stoer = stoer or verzerrung(int(rng.integers(1 << 30)), 2.5, 32)
    for _ in range(zahl):
        cx, cy = rng.uniform(0, N, 2)
        r = rng.uniform(rmin, rmax)
        m = ellipse(cx, cy, r, r * flach, rng.uniform(-0.4, 0.4), stoer) < 1
        if wo is not None:
            m &= wo
        v[m] += deltas[int(rng.integers(len(deltas)))]


def stein(v, rng, cx, cy, r, ton, stoer, flach=0.72, licht=(0, -1)):
    """Ein eingeschlossener Stein: unregelmaessiger Umriss, Licht von oben, Schlagschatten darunter."""
    winkel = rng.uniform(-0.5, 0.5)
    k = min(1.0, r / 9.0)                                   # kleine Steine weniger verzerren, sonst zerfallen sie
    s = (stoer[0] * k, stoer[1] * k)
    kern = ellipse(cx, cy, r, r * flach, winkel, s) < 1
    tief = max(2, int(round(r * 0.35)))
    schatten = (schieben(kern, 1, tief) | schieben(kern, 0, max(1, tief - 1))) & ~kern
    v[schatten] = np.minimum(v[schatten] - 2.0, 3.0)
    v[kern] = ton
    innen = ellipse(cx + licht[0] * r * 0.25, cy + licht[1] * r * 0.4, r * 0.95, r * flach * 0.7, winkel, s) < 1
    v[kern & ~innen] = ton - 2.0                            # Unterseite
    kante = kern & ~schieben(kern, 0, 2)
    v[kante] = ton + 1.0                                    # Oberkante faengt das Licht
    if r >= 9:                                              # grosse Steine: eine Bruchflaeche
        teil = kern & (ellipse(cx + r * 0.45, cy + r * 0.1, r * 0.7, r * 0.55, winkel + 0.6, s) < 1)
        v[teil] -= 1.0


def linie(punkte, breiten):
    """Maske einer Polylinie mit Breite (Halbmesser) je Punkt, ueber die Naht hinweg."""
    q = np.zeros((N, N), bool)
    for (x0, y0), (x1, y1), w0, w1 in zip(punkte[:-1], punkte[1:], breiten[:-1], breiten[1:]):
        dx, dy = abstand(x0, y0)
        ex, ey = x1 - x0, y1 - y0
        t = np.clip((dx * ex + dy * ey) / max(ex * ex + ey * ey, 1e-9), 0, 1)
        q |= np.hypot(dx - t * ex, dy - t * ey) <= w0 + (w1 - w0) * t
    return q


def strang(rng, start, winkel, laenge, breite, zug=None, schritt=7.0):
    """Punkte und Breiten einer knickenden Wurzel; zug: Winkel, zu dem sie zurueckdraengt (unten im Bild = pi/2)."""
    pts, a = [start], winkel
    x, y = start
    n = max(2, int(laenge / schritt))
    for _ in range(n):
        a += rng.uniform(-0.6, 0.6)
        if zug is not None:
            a += (zug - a) * 0.3
        x, y = x + math.cos(a) * schritt, y + math.sin(a) * schritt
        pts.append((x, y))
    return pts, [breite - (breite - 0.7) * i / n for i in range(n + 1)]


def wurzelwerk(v, rng, start, winkel, laenge, breite, zug=None, ton=10.0):
    """Helle Wurzel mit Seitentrieben: Schatten unten rechts, helle Oberseite."""
    haupt = strang(rng, start, winkel, laenge, breite, zug)
    teile = [(haupt, ton)]
    pts, ws = haupt
    for i in range(1, len(pts) - 1):
        if rng.random() < 0.55:
            a = math.atan2(pts[i + 1][1] - pts[i][1], pts[i + 1][0] - pts[i][0])
            seite = 1 if rng.random() < 0.5 else -1
            teile.append((strang(rng, pts[i], a + seite * rng.uniform(0.7, 1.3), laenge * rng.uniform(0.2, 0.45),
                                 max(1.0, ws[i] * 0.6), zug, 6.0), ton - 1.0))
    masken = [(linie(p, w), ton) for (p, w), ton in teile]
    alles = np.zeros((N, N), bool)
    for m, _ in masken:
        alles |= m
    schatten = (schieben(alles, 2, 3) | schieben(alles, 1, 2)) & ~alles
    v[schatten] = np.minimum(v[schatten] - 2.0, 2.5)
    for m, ton in masken:
        v[m] = ton
        v[m & ~schieben(m, 0, 1)] = ton + 1.0               # Oberseite
        v[m & ~schieben(m, 0, -2)] = ton - 1.6              # Unterseite


def spatenbahn(v, rng, cx, cy, winkel, zahl, laenge):
    """Eine Gruppe paralleler Spatenstiche: dunkle Kerbe, daneben die helle, glatt abgestochene Flanke."""
    qx, qy = -math.sin(winkel), math.cos(winkel)
    for i in range(zahl):
        o = (i - (zahl - 1) / 2) * 11 + rng.uniform(-3, 3)
        vor = rng.uniform(-7, 7)
        x, y = cx + qx * o + math.cos(winkel) * vor, cy + qy * o + math.sin(winkel) * vor
        h = laenge * rng.uniform(0.7, 1.15) / 2
        bogen = rng.uniform(2.0, 4.5)
        pts = [(x - math.cos(winkel) * h, y - math.sin(winkel) * h), (x + qx * bogen, y + qy * bogen),
               (x + math.cos(winkel) * h, y + math.sin(winkel) * h)]
        kerbe = linie(pts, [0.8, 1.6, 0.8])
        flanke = schieben(kerbe, 3, 0) & ~kerbe
        v[kerbe] -= 2.0
        v[flanke] += 1.3


def entflecken(s):
    """Einzelne Texel (kein Nachbar gleicher Stufe) an die Umgebung angleichen: keine Koernung unter 2 x 2 (Regel 33)."""
    for _ in range(2):
        nach = np.stack([np.roll(s, 1, 0), np.roll(s, -1, 0), np.roll(s, 1, 1), np.roll(s, -1, 1)])
        allein = ~(nach == s[None]).any(0)
        s[allein] = np.median(nach[:, allein], 0).round().astype(int)
    return s


# ---------------------------------------------------------------------------------------------------------------------
# Wand: Schichten, Kiesband, abgesackte Stelle, Spatenstiche, Wurzeln
# ---------------------------------------------------------------------------------------------------------------------
# (Art, Dicke in Texeln von oben nach unten, Stufe); zusammen 256
SCHICHTEN = (("humus", 20, 3.0), ("lehm", 38, 6.0), ("sand", 14, 8.0), ("kies", 34, 5.0), ("lehm", 46, 7.0),
             ("feucht", 18, 4.0), ("lehm", 46, 6.0), ("mergel", 14, 9.0), ("lehm", 26, 5.0))


def wand(variante):
    nr = "abcd".index(variante)
    rng = np.random.default_rng(1610 + 31 * nr)
    # Zwei verschiedene Folgen uebereinander: auch nach oben wiederholt sich nichts (Raum 6 m, Kachel 8 m)
    erste, zweite = (0, 1, 2, 3, 4, 5, 6, 7, 8), (4, 7, 3, 1, 5, 6, 2, 8, 0)
    if nr % 2:
        erste, zweite = zweite, erste
    reihe = [SCHICHTEN[i] for i in erste + zweite]
    dicken = np.array([d for _, d, _ in reihe], float) * rng.uniform(0.65, 1.35, len(reihe))
    oben = np.cumsum(np.concatenate([[0.0], dicken[:-1] * (N / dicken.sum())])) + rng.uniform(0, N)

    # Zwei abgesackte Stellen: rechts einer schraegen Bruchfuge haengen die Schichten tiefer
    rauh = rauschen(24, 1700 + nr)
    stellen = []
    sack = np.zeros((N, N))
    for k in range(2):
        fx, fy = 60 + 256 * k + rng.uniform(0, 160), rng.uniform(0, N)
        dy = (Y - fy + N / 2) % N - N / 2
        rechts = (X - (fx + (0.45 if k == 0 else -0.35) * dy + (rauh - 0.5) * 9) + N / 2) % N - N / 2
        hoehe = np.clip((75 - np.abs(dy)) / 30, 0, 1)
        sack += np.where(rechts >= 0, np.clip(1 - rechts / 90, 0, 1), 0) * hoehe * 24
        stellen.append((fx, fy, 0.45 if k == 0 else -0.35, rechts, hoehe))

    # Schichtgrenzen: jede fuer sich wellig (periodisch in x), so keilen duenne Schichten auch einmal aus
    wx, wy = verzerrung(1620 + nr, 3.0, 24)
    yy = (Y + wy - sack - oben[0]) % N
    grenzen = []
    for k in range(len(reihe)):
        welle = ((rauschen(3, 1630 + nr * 30 + k, 1, X + wx, Y * 0) - 0.5) * 24
                 + (rauschen(9, 1830 + nr * 30 + k, 1, X + wx, Y * 0) - 0.5) * 9)
        grenzen.append(oben[k] - oben[0] + welle)
    grenzen = np.maximum.accumulate(np.stack(grenzen), 0)
    lage = ((yy[None] >= grenzen).sum(0) - 1) % len(reihe)
    v = np.array([t for _, _, t in reihe])[lage]
    art = np.array([a for a, _, _ in reihe])[lage]

    # Kruemel in allen Schichten, grobe Brocken im Lehm
    stoer = verzerrung(1640 + nr, 3.0, 32)
    krumen(v, rng, 1040, 3.0, 7.0, (-1.0, -1.0, 1.0), 0.55, stoer=stoer)
    krumen(v, rng, 104, 9.0, 17.0, (-1.0, 1.0), 0.4, art == "lehm", stoer)

    # Kanten der Schichten: unter einem helleren Band liegt sein Schatten, die Oberkante faengt das Licht
    ober = np.array([t for _, _, t in reihe])
    grund = ober[lage]
    steigt = grund - np.roll(grund, 3, 0)                    # > 0: hier beginnt eine hellere Schicht
    v[(steigt > 0.5)] += 1.0
    v[(steigt < -0.5)] -= 1.8

    # Eingeschlossene Steine: viele im Kiesband (in Nestern), wenige verstreut, ein Findling
    stoer = verzerrung(1650 + nr, 3.0, 20)
    frei = []

    def setze(r, ton, wo=None):
        for _ in range(60):
            cx, cy = rng.uniform(0, N, 2)
            if wo is not None and not wo[int(cy), int(cx)]:
                continue
            if all(math.hypot((cx - a + N / 2) % N - N / 2, (cy - b + N / 2) % N - N / 2) > r + c + 3 for a, b, c in frei):
                frei.append((cx, cy, r))
                stein(v, rng, cx, cy, r, ton, stoer)
                return

    for _ in range(6):                                      # Findlinge: 40 bis 90 cm
        setze(rng.uniform(17, 29), float(rng.choice([8.0, 9.0])))
    for _ in range(9):
        setze(rng.uniform(9, 13), float(rng.choice([7.0, 8.0, 9.0])), art == "kies")
    for _ in range(14):                                     # Nester: ein Stein, darum ein paar kleine
        setze(rng.uniform(5.5, 9), float(rng.choice([8.0, 9.0])), art == "kies")
        if frei:
            ax, ay, ar = frei[-1]
            for _ in range(int(rng.integers(2, 5))):
                a, d = rng.uniform(0, 6.28), ar + rng.uniform(5, 12)
                stein(v, rng, (ax + math.cos(a) * d) % N, (ay + 0.6 * math.sin(a) * d) % N, rng.uniform(2.5, 4.0),
                      float(rng.choice([7.0, 9.0, 10.0])), stoer)
    for _ in range(46):
        setze(rng.uniform(3.0, 7.0), float(rng.choice([8.0, 9.0])))

    # Bruchfugen der abgesackten Stellen und was an ihnen herausgerieselt ist
    for fx, fy, neigung, rechts, hoehe in stellen:
        v[(np.abs(rechts) < 2.2 * hoehe) & (hoehe > 0.05)] = 1.5
        v[(rechts >= 2.2) & (rechts < 5.5) & (hoehe > 0.3)] += 1.3
        for i in range(18):
            t = rng.uniform(34, 76)
            cy = fy + t + rng.uniform(-9, 9)
            cx = fx + neigung * t + rng.uniform(-24, 34)
            stein(v, rng, cx % N, cy % N, rng.uniform(2.5, 5.0), float(rng.choice([6.0, 7.0, 8.0])), stoer)

    # Gegraben: sieben Gruppen Spatenstiche, steil von oben nach unten
    for k in range(7):
        cx, cy = (73 * k + rng.uniform(-30, 30)) % N, (219 * k + rng.uniform(-40, 40)) % N
        spatenbahn(v, rng, cx, cy, 1.15 + 0.6 * (k % 2) + rng.uniform(-0.2, 0.2), int(rng.integers(4, 8)),
                   rng.uniform(22, 36))

    # Wurzeln: treten aus einem flachen Spalt unter einem Erdueberhang aus und ziehen schraeg nach unten. Ein rundes
    # dunkles Loch sah aus 10 m mit der Wurzel darunter wie eine Gestalt mit Kopf aus.
    def spalt(cx, cy, rx):
        kante = ellipse(cx, cy - 1, rx, 3.0, rng.uniform(-0.2, 0.2), stoer) < 1
        v[kante] = 2.5
        v[schieben(kante, 0, -3) & ~kante] += 0.6

    for k in range(2):                                      # zwei grosse Wurzeln vom Kirchhof herab, bis 3 m lang
        cx = (130 + 256 * k + rng.uniform(-50, 50)) % N
        cy = rng.uniform(0, N)
        schraeg = math.pi / 2 + (1 if k == 0 else -1) * rng.uniform(0.85, 1.05)   # klar schraeg, nie wie eine Gestalt
        spalt(cx, cy, 16.0)
        wurzelwerk(v, rng, (cx, cy), schraeg + rng.uniform(-0.2, 0.2), rng.uniform(150, 200), rng.uniform(3.4, 4.2),
                   schraeg, 9.0)
    for k in range(8):
        cx = (40 + 64 * k + rng.uniform(-24, 24)) % N
        cy = (37 + 197 * k + rng.uniform(-40, 40)) % N
        schraeg = math.pi / 2 + rng.uniform(-0.6, 0.6)
        spalt(cx, cy, 10.0)
        wurzelwerk(v, rng, (cx, cy), schraeg + rng.uniform(-0.6, 0.6), rng.uniform(34, 120), rng.uniform(2.0, 3.4), schraeg)
    return v


# ---------------------------------------------------------------------------------------------------------------------
# Boden: festgetreten, Aushub-Kruemel, Kiesel, eine Fussspur, Spatenschuerfe
# ---------------------------------------------------------------------------------------------------------------------
def boden(variante):
    nr = "abcd".index(variante)
    rng = np.random.default_rng(1810 + 37 * nr)
    wx, wy = verzerrung(1820 + nr, 14.0, 10)
    v = np.full((N, N), 5.0)
    grob = rauschen(5, 1830 + nr, x=X + wx, y=Y + wy)
    v[grob > 0.62] = 6.0
    v[grob < 0.36] = 4.0
    stoer = verzerrung(1840 + nr, 3.0, 32)
    krumen(v, rng, 820, 2.5, 6.0, (-1.0, -1.0, 1.0), 0.75, stoer=stoer)

    stoer = verzerrung(1850 + nr, 2.5, 20)
    for _ in range(18):                                     # lockerer Aushub: Haeufchen aus Broeckchen
        hx, hy = rng.uniform(0, N, 2)
        for _ in range(int(rng.integers(9, 18))):
            cx, cy = hx + rng.normal(0, 14), hy + rng.normal(0, 11)
            stein(v, rng, cx % N, cy % N, rng.uniform(2.2, 4.2), float(rng.choice([6.0, 7.0])), stoer, 0.8)
    for _ in range(120):                                    # Kiesel, einzeln
        cx, cy = rng.uniform(0, N, 2)
        stein(v, rng, cx, cy, rng.uniform(2.2, 5.0), float(rng.choice([7.0, 8.0, 9.0])), stoer, 0.8)

    # Drei Fussspuren: Sohle und Absatz abwechselnd links und rechts
    for _ in range(3):
        x, y, a = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 6.28)
        for i in range(7):
            a += rng.uniform(-0.25, 0.25)
            x, y = x + math.cos(a) * 30, y + math.sin(a) * 30
            seite = 8 if i % 2 else -8
            px, py = x - math.sin(a) * seite, y + math.cos(a) * seite
            sohle = ellipse(px % N, py % N, 10.0, 6.0, a, stoer) < 1
            absatz = ellipse((px - math.cos(a) * 11) % N, (py - math.sin(a) * 11) % N, 4.0, 5.5, a, stoer) < 1
            tritt = sohle | absatz
            v[tritt] = 3.0
            v[tritt & ~schieben(tritt, 0, 3)] = 2.0          # Kante im Schatten
            v[schieben(tritt, 0, 2) & ~tritt] += 1.6         # aufgeworfener Rand im Licht

    for _ in range(8):
        cx, cy = rng.uniform(0, N, 2)
        spatenbahn(v, rng, cx, cy, rng.uniform(0, 3.14), 4, 24)
    return v


# ---------------------------------------------------------------------------------------------------------------------
# Decke: roh abgestochen, Brocken mit Fugen, heraushaengende Steine, feine Wurzeln
# ---------------------------------------------------------------------------------------------------------------------
def schollen(seed, zahl):
    """Periodische Voronoi-Zellen (verzerrt): (Zellnummer je Texel)."""
    rng = np.random.default_rng(seed)
    wx, wy = verzerrung(seed + 5, 7.0, 20)
    d = np.full((N, N), np.inf)
    nummer = np.zeros((N, N), int)
    for i, (cx, cy) in enumerate(rng.uniform(0, N, (zahl, 2))):
        dx, dy = abstand(cx, cy)
        r = np.hypot(dx + wx, (dy + wy) * 1.2)
        nummer[r < d] = i
        d = np.minimum(d, r)
    return nummer


def decke(variante):
    nr = "abcd".index(variante)
    rng = np.random.default_rng(1910 + 41 * nr)
    zahl = 176
    z = schollen(1920 + nr, zahl)
    v = rng.choice([6.0, 7.0, 7.0, 8.0], zahl)[z]
    stoer = verzerrung(1930 + nr, 3.0, 32)
    krumen(v, rng, 960, 2.5, 7.0, (-1.0, -1.0, 1.0), 0.7, stoer=stoer)
    # Risse entlang eines Teils der Schollenraender: dunkle Fuge, darunter die helle Bruchkante
    offen = rauschen(9, 1940 + nr) > 0.62                  # nur wenige: viele Risse lasen sich wie trockener Schlamm
    riss = ((z != np.roll(z, 2, 0)) | (z != np.roll(z, 2, 1))) & offen
    v[schieben(riss, 2, 2) & ~riss] += 1.2
    v[riss] = 4.0

    stoer = verzerrung(1950 + nr, 3.0, 20)
    for _ in range(150):                                    # haengende Erdbrocken: Relief ohne eigene Farbe
        cx, cy = rng.uniform(0, N, 2)
        stein(v, rng, cx, cy, rng.uniform(4.0, 10.0), float(rng.choice([7.0, 8.0])), stoer, 0.75)
    for i in range(56):
        cx, cy = rng.uniform(0, N, 2)
        stein(v, rng, cx, cy, rng.uniform(9.0, 13.0) if i < 8 else rng.uniform(3.0, 7.0),
              float(rng.choice([9.0, 9.0, 10.0])), stoer, 0.8)

    for k in range(14):                                     # Wurzelbueschel: mehrere duenne Faeden aus einer Stelle
        cx = (40 + 128 * (k % 4) + rng.uniform(-55, 55)) % N
        cy = (60 + 140 * (k // 4) + rng.uniform(-55, 55)) % N
        a = rng.uniform(0, 6.28)
        for j in range(int(rng.integers(2, 4))):
            wurzelwerk(v, rng, (cx, cy), a + j * 2.2 + rng.uniform(-0.4, 0.4), rng.uniform(34, 70), rng.uniform(2.4, 3.4))
    return v


def farbe(v):
    stufen = np.clip(np.round(v), 0, len(ERDE) - 1).astype(int)
    return np.array(ERDE, float)[entflecken(stufen)]


def alle():
    """{Dateiname ohne Endung: Bild (N x N x 3, Zeile 0 oben)}; je Flaeche vier Varianten a bis d."""
    flaechen = (("wall", wand), ("floor", boden), ("ceiling", decke))
    return {f"erde_{n}_{v}": farbe(fn(v)) for n, fn in flaechen for v in "abcd"}


def main():
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models"))
    from psx import save_image
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not args:
        print("Aufruf: blender -b -t 2 --python tools/textures/erdraum.py -- <Ausgabeordner> [--fassung r1|r2]")
        sys.exit(1)
    fassung = args[args.index("--fassung") + 1] if "--fassung" in args else "r2"
    if fassung not in ("r1", "r2"):
        sys.exit("Unbekannte Fassung: " + fassung)
    if fassung == "r2":
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        import erdraum_r2 as quelle
        bilder = quelle.alle()
    else:
        bilder = alle()
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    for name, bild in bilder.items():
        save_image(name, bild[::-1], os.path.join(ziel, name + ".png"))
        print("Textur:", name, "Farben:", len(np.unique(bild.reshape(-1, 3), axis=0)),
              "Mittel:", np.round(bild.reshape(-1, 3).mean(0), 1))


if __name__ == "__main__":
    main()
