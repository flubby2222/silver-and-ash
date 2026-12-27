"""Erdraum-Texturen, Fassung r2 (Issue #1416): Erde in der Sprache der Katakombenkacheln statt gemalter Baender.

Anlass (Mensch, 2026-12-27): "Die erdtextur könnte noch etwas überarbeitung vertragen. pass nicht richtig zum restlichen
stil." Gemessen war die alte Wand doppelt so kontrastreich wie die Mauer (Helligkeit L* Streuung 11,7 gegen 3,9 bis 6,0), hatte dreimal so
viele harte Kanten und grosse glatte Farbflaechen; die Decke war weit heller als die der Katakombe (42 gegen 17). Deshalb hier:
  - leise Schichten in versetzten Stufen, keine Baender mit dunklem Umriss
  - kantige Erdbrocken mit drei Flaechen (Licht, Mitte, Schatten), Kies in Baendern, verstreute Hackspuren, wenige Wurzeln
  - Sprenkel aus 2 x 2 Texeln um eine Stufe, wie auf der Mauer
  - eigene Farbreihe ERDE_R2: feinere Stufen (rund 3 L* wie die Reihe Stein), matter und kuehler als ERDE

Aufruf ueber erdraum.py -- <Ausgabeordner> --fassung r2 (schreibt erde_wall_a.png usw.; im Spiel und fuer
erdraum_durchbruch.py heissen sie earth_wall.png usw.); Hilfen (Rauschen, Abstand, Linie, Strang) kommen aus erdraum.py.
Eine Kachel = 512 x 512 Texel = 8 x 8 m, nahtlos (alles rechnet mit Umbruch).
"""
import math

import numpy as np

import erdraum as E

N = E.N


def _rgb(L, a, b):
    fy = (L + 16) / 116
    f = np.array([fy + a / 500, fy, fy - b / 200])
    x = np.where(f > 6 / 29, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.9505, 1.0, 1.089])
    lin = np.array([[3.2406, -1.5372, -0.4986], [-0.9689, 1.8758, 0.0415], [0.0557, -0.2040, 1.0570]]) @ x
    lin = np.clip(lin, 0, 1)
    return tuple(int(c) for c in np.round(255 * np.where(lin > 0.0031308, 1.055 * lin ** (1 / 2.4) - 0.055, 12.92 * lin)))


# 15 Stufen: unten das kuehle Dunkel des Steins, oben matter Lehm. Warm genug, dass sie neben dem kuehlen
# Stein als Erde zu lesen ist, aber ohne das Gelb von ERDE.
ERDE_R2 = [_rgb(L, 5.8 - 1.2 * i / 14, -1.5 + 15.0 * min(1.0, i / 8)) for i, L in
           enumerate((6, 13, 17, 20, 23, 26, 29, 32, 35, 38, 41, 44, 48, 53, 59))]


def zellen(rng, zahl, gestreckt=1.5, luft=0.72):
    """Kantige Schollen: periodische Voronoi-Zellen um locker verteilte Mitten, waagerecht gestreckt. Liefert (Nummer je
    Texel, Abstand zur Zellgrenze in Texeln, Mitten)."""
    mitten = []
    abst = luft * math.sqrt(N * N / zahl)
    for _ in range(zahl * 40):                              # Mindestabstand schwankt: grosse und kleine Schollen nebeneinander
        p = rng.uniform(0, N, 2)
        g = abst * rng.choice((0.55, 0.85, 1.25))
        d = [math.hypot(((p[0] - q[0] + N / 2) % N - N / 2) / gestreckt, (p[1] - q[1] + N / 2) % N - N / 2) for q in mitten]
        if not d or min(d) > g:
            mitten.append(p)
        if len(mitten) == zahl:
            break
    d1 = np.full((N, N), np.inf)
    d2 = np.full((N, N), np.inf)
    nr = np.zeros((N, N), int)
    for i, (cx, cy) in enumerate(mitten):
        dx, dy = E.abstand(cx, cy)
        r = np.hypot(dx / gestreckt, dy)
        neu = r < d1
        d2 = np.where(neu, d1, np.minimum(d2, r))
        nr[neu] = i
        d1 = np.minimum(d1, r)
    return nr, (d2 - d1) / 2, np.array(mitten)


def paare(seed):
    """Rauschen 0..1 je Block von 2 x 2 Texeln (kleinstes erlaubtes Korn)."""
    return np.kron(np.random.default_rng(seed).random((N // 2, N // 2)), np.ones((2, 2)))


def sprenkel(v, seed, anteil, hub=1.0):
    """Flecken um eine Stufe, 2 bis 8 Texel gross, kantig wie auf der Mauer."""
    f = 0.62 * np.kron(E.rauschen(64, seed)[1::2, 1::2], np.ones((2, 2))) + 0.38 * paare(seed + 1)
    lo, hi = np.quantile(f, anteil), np.quantile(f, 1 - anteil)
    v[f < lo] -= hub
    v[f > hi] += hub


def schollen(v, rng, nr, rand, ton, fuge, seed, offen=0.3, stein=None):
    """Ton je Scholle, Fuge (je Kante verschieden deutlich), Licht oben, Schatten unten. stein: Maske der Schollen, die Steine sind."""
    v += ton[nr]
    deutlich = np.kron(E.rauschen(14, seed)[1::2, 1::2], np.ones((2, 2))) > offen
    spalt = (nr != np.roll(nr, 1, 0)) | (nr != np.roll(nr, 1, 1))
    breit = spalt | (np.roll(spalt, -1, 0) & (paare(seed + 2) > 0.45))
    oben = np.roll(breit, 2, 0) & ~breit                    # Texel gleich unter einer Fuge = Oberkante der Scholle
    unten = np.roll(breit, -2, 0) & ~breit
    v[oben & deutlich] += 1.0
    v[unten & deutlich] -= 1.0
    v[breit & deutlich] -= fuge
    if stein is not None:
        m = stein[nr]
        v[m & breit] -= 1.0
    return breit


def wurzel(v, rng, start, winkel, laenge, breite, hub, zug=None):
    """Duenne Wurzel, zwei bis drei Texel stark: hoechstens hub Stufen heller als ihr Grund, darunter ein weicher Schatten."""
    pts, br = E.strang(rng, start, winkel, laenge, breite, zug=zug, schritt=9.0)
    m = E.linie(pts, br)
    grund = np.median(v[m]) if m.any() else 0
    sch = E.schieben(m, 1, 2) & ~m
    v[sch] -= 1.5
    v[m] = grund + hub
    v[m & ~E.schieben(m, 0, 1)] += 1.0
    return pts


def kiesel(v, rng, zahl, rmin, rmax, hub, haufen=None, ort=None):
    """Eingetretene Steinchen ohne Umriss: heller Fleck, Oberkante eine Stufe heller, darunter zwei Stufen Schatten.
    haufen: Zahl der Stellen, um die sie sich sammeln (sonst frei verteilt)."""
    orte = rng.uniform(0, N, (haufen, 2)) if haufen else None
    for i in range(zahl):
        cx, cy = rng.uniform(0, N, 2)
        if ort is not None:
            cx, cy = np.array(ort) % N
        elif orte is not None and rng.random() < 0.75:
            cx, cy = (orte[i % haufen] + rng.normal(0, 15, 2)) % N
        r = rng.uniform(rmin, rmax)
        dx, dy = E.abstand(round(cx), round(cy))
        m = np.maximum(np.abs(dx) / r, np.abs(dy) / (r * 0.75)) + 0.45 * (np.abs(dx) / r + np.abs(dy) / (r * 0.75)) < 1.4
        grund = np.median(v[m]) + rng.choice((-0.5, 0, 0.5)) if m.any() else 0
        sch = E.schieben(m, 0, 2) & ~m
        v[sch] -= 1.8
        v[m] = grund + hub
        v[m & ~E.schieben(m, 0, 1)] += 1.0
        v[m & ~E.schieben(m, 0, -1)] -= 1.0


def spatenstiche(v, rng, cx, cy, zahl, reihen=1):
    """Abgestochene Flaeche: Stiche nebeneinander, jeder ein flaches, senkrechtes Feld mit gerundetem Fuss. Die Sohle des
    Stichs steht als Kante vor: dunkle Kehle, darunter die Lichtkante. Daran liest man, dass hier gegraben wurde."""
    for j in reversed(range(reihen)):                       # untere Reihe zuerst, die obere steht vor
        x = round(cx + rng.uniform(-9, 9))
        for i in range(zahl):
            w, h = int(rng.integers(13, 20)), int(rng.integers(26, 38))
            y = cy + j * 30 + int(rng.integers(-4, 5))
            dx, dy = E.abstand(x + w / 2, y)
            fuss = dy - h / 2 + 0.10 * np.abs(dx) ** 1.55
            m = (np.abs(dx) < w / 2) & (dy > -h / 2) & (fuss < 0)
            v[m] = 0.35 * v[m] + 0.65 * np.median(v[m]) + rng.choice((-0.4, 0.4, 1.1))   # glatt abgestochen
            v[m & (dx < -w / 2 + 2)] -= 2.0                  # Kante zum Nachbarstich
            v[m & (dx > w / 2 - 2)] += 0.8
            v[m & (fuss > -3)] -= 2.6                        # Kehle am Fuss
            v[(np.abs(dx) < w / 2 - 1) & (fuss >= 0) & (fuss < 2)] += 1.8
            x += w


def hackspuren(v, rng, cx, cy, zahl, winkel):
    """Spuren einer Hacke: verstreute kurze Kerben mit Lichtkante, jede in eine andere Richtung und verschieden lang. In
    gleichlaufenden Gruppen lasen sie sich im Spiel wie Krallenspuren, also wie eine Faehrte."""
    for i in range(zahl):
        w = winkel + rng.uniform(-0.75, 0.75)
        l, d = rng.uniform(7, 20), rng.uniform(1.6, 3.0)
        x, y = cx + (i - zahl / 2) * rng.uniform(14, 34), cy + rng.uniform(-34, 34)
        dx, dy = E.abstand(x, y)
        laengs, quer = dx * math.cos(w) + dy * math.sin(w), -dx * math.sin(w) + dy * math.cos(w)
        keil = d * (1.0 - 0.75 * np.clip(laengs / l + 0.5, 0, 1))    # oben breit eingeschlagen, laeuft unten aus
        m = (np.abs(laengs) < l / 2) & (np.abs(quer) < keil + 0.4)
        licht = (np.roll(np.roll(m, 1, 0), 1, 1) | np.roll(m, 2, 1)) & ~m
        v[m] -= 2.0
        v[licht] += 1.3


def brocken(v, rng, zahl, rmin, rmax, hub):
    """Erdbrocken, die aus der Wand stehen: kantige Klumpen im Ton der Erde mit drei Flaechen
    (oben Licht, Mitte, unten dunkel) und Schatten darunter, ohne Fuge ringsum."""
    for _ in range(zahl):
        r = rng.uniform(rmin, rmax)
        dx, dy = E.abstand(*rng.uniform(0, N, 2))
        m = np.ones((N, N), bool)                            # Vieleck aus fuenf bis sechs Halbebenen
        ecken = int(rng.integers(5, 7))
        for k in range(ecken):
            w = (k + rng.uniform(-0.3, 0.3)) * 2 * math.pi / ecken
            m &= dx / 1.3 * math.cos(w) + dy * math.sin(w) < r * rng.uniform(0.75, 1.0)
        knick = 0.35 * dx * rng.uniform(-1, 1)               # die Flaechen stossen schraeg aneinander
        v[(E.schieben(m, 1, max(2, round(r * 0.3)))) & ~m] -= 2.0
        h = (dy + knick)[m]
        v[m] += hub * np.where(h < -0.2 * r, 1.0, np.where(h > 0.4 * r, -1.0, 0.2))


def lagen(folge, seed, y_zittern=5.0):
    """Leise Schichten: Ton je Zeile aus (Hoehe in Texeln, Ton), Grenze in 4-Texel-Stufen versetzt, hoechstens eine Stufe je
    Sprung. Folge deckt 256 Zeilen = 4 m Raumhoehe und steht zweimal in der Kachel."""
    zit = np.kron(E.rauschen(16, seed)[::4, ::4], np.ones((4, 4))) - 0.5
    y = (E.Y + y_zittern * 4 * zit) % 256
    v = np.zeros((N, N))
    for hoehe, ton in folge:
        v[y >= hoehe] = ton
    return v


def wand(variante="a", spaten=False):
    """spaten=True ist der erste Versuch dieser Fassung (Stichreihen und deutliche Schollenfugen); er las sich im Spiel wie
    Bruchsteinmauerwerk. Die Vorgabe hat deshalb kaum Fugen, dafuer Hackspuren, Brocken und Kiesbaender."""
    if spaten:
        return _wand_spaten(variante)
    nr_ = "abcd".index(variante)
    rng = np.random.default_rng(2610 + 37 * nr_)
    v = lagen(((0, 6.6), (30, 7.6), (46, 9.6), (100, 8.8), (112, 7.8), (138, 9.0), (150, 10.0), (204, 9.0), (228, 7.8)), 2640 + nr_, 7.0)
    nr, rand, mitte = zellen(rng, 330, gestreckt=1.9)
    schollen(v, rng, nr, rand, rng.choice((-0.8, -0.4, 0.0, 0.4, 0.8), len(mitte)), 1.6, 2650 + nr_, offen=0.80)
    brocken(v, rng, 74, 6.0, 15.0, 1.5)
    brocken(v, rng, 130, 3.0, 5.5, 1.6)
    for i in range(16):
        if i not in (2, 5, 7, 8, 13):
            hackspuren(v, rng, 128 * (i % 4) + 64 * (i // 4 % 2) + rng.uniform(-26, 26), 70 + 128 * (i // 4) + rng.uniform(-34, 34),
                       int(rng.integers(3, 6)), rng.choice((0.8, 1.2, 2.1)))
    sprenkel(v, 2670 + nr_, 0.19)
    # Kies liegt in der Erde in Baendern: an den Schichtgrenzen dicht, sonst einzeln
    kiesel(v, rng, 110, 1.6, 3.6, 2.6, haufen=14)
    for y in (108, 364):
        for _ in range(34):
            kiesel(v, rng, 1, 1.8, 5.0, 2.3, ort=(rng.uniform(0, N), y + rng.normal(0, 6)))
    kiesel(v, rng, 16, 5.0, 9.0, 2.2)
    for x, y, a, l in ((70, 262, 1.2, 130), (330, 258, 1.9, 160), (205, 4, 1.4, 150), (440, 2, 1.8, 120), (150, 258, 1.7, 80), (395, 6, 1.2, 70)):
        q = wurzel(v, rng, (x + rng.uniform(-20, 20), y), a, l, 2.2, 2.4, zug=math.pi / 2)
        for t in rng.uniform(0.2, 0.8, 2):
            wurzel(v, rng, q[int(len(q) * t)], a + rng.choice((-0.9, 0.9)), l * 0.4, 1.4, 1.8, zug=math.pi / 2)
    return v


def _wand_spaten(variante):
    nr_ = "abcd".index(variante)
    rng = np.random.default_rng(2610 + 37 * nr_)
    # Zeile 0 der Haelfte = 4 m Hoehe: oben dunkler Mutterboden, dann Lehm, unten wieder dunkler (Feuchte vom Boden)
    v = lagen(((0, 7.4), (28, 8.2), (40, 9.4), (48, 10.2), (104, 9.4), (112, 8.6), (140, 9.4), (148, 10.0), (208, 9.2), (232, 8.2)), 2640 + nr_)
    nr, rand, mitte = zellen(rng, 520)
    n = len(mitte)
    ton = rng.choice((-1.0, -0.5, 0.0, 0.5, 1.0), n)
    schollen(v, rng, nr, rand, ton, 2.4, 2650 + nr_, offen=0.56)
    for i in range(20):                                     # Gruppen auf einem lockeren Raster, damit sie sich nicht ueberlagern
        if i in (3, 9, 16):                                 # und Luecken, sonst wird ein Muster daraus
            continue
        spatenstiche(v, rng, (102 * (i % 5) + 51 * (i // 5 % 2) + rng.uniform(-12, 12)) % N,
                     (45 + 128 * (i // 5) + rng.uniform(-26, 26)) % N, int(rng.integers(3, 6)), int(rng.integers(1, 3)))
    sprenkel(v, 2670 + nr_, 0.19)
    kiesel(v, rng, 170, 1.6, 3.6, 2.6, haufen=16)
    kiesel(v, rng, 22, 5.0, 10.0, 2.2)
    for x, y, a, l in ((70, 262, 1.2, 120), (330, 258, 1.9, 150), (205, 6, 1.4, 130), (440, 2, 1.8, 110)):
        p = wurzel(v, rng, (x + rng.uniform(-20, 20), y), a, l, 1.9, 2.0, zug=math.pi / 2)
        wurzel(v, rng, p[len(p) // 2], a + rng.choice((-0.9, 0.9)), l * 0.5, 1.3, 1.5, zug=math.pi / 2)
    return v


def boden(variante="a"):
    nr_ = "abcd".index(variante)
    rng = np.random.default_rng(2710 + 37 * nr_)
    nr, rand, mitte = zellen(rng, 300, gestreckt=1.3, luft=0.74)
    n = len(mitte)
    v = np.full((N, N), 6.8)
    schollen(v, rng, nr, rand, rng.choice((-1.0, -0.5, 0.0, 0.0, 0.5), n), 1.5, 2750 + nr_, offen=0.84)
    v += np.where(np.kron(E.rauschen(6, 2760 + nr_)[::4, ::4], np.ones((4, 4))) > 0.6, -0.8, 0.2)       # festgetreten, feucht
    sprenkel(v, 2770 + nr_, 0.21)
    kiesel(v, rng, 260, 1.6, 3.2, 2.4, haufen=16)
    kiesel(v, rng, 18, 4.0, 7.0, 2.0)
    return v


def decke(variante="a"):
    nr_ = "abcd".index(variante)
    rng = np.random.default_rng(2810 + 37 * nr_)
    nr, rand, mitte = zellen(rng, 380, gestreckt=1.15)
    n = len(mitte)
    v = np.full((N, N), 4.6)
    schollen(v, rng, nr, rand, rng.choice((-1.0, 0.0, 0.0, 1.0), n), 1.4, 2850 + nr_, offen=0.80)
    brocken(v, rng, 90, 3.0, 11.0, 1.3)
    sprenkel(v, 2870 + nr_, 0.13)
    kiesel(v, rng, 90, 1.8, 3.8, 2.2, haufen=9)
    kiesel(v, rng, 14, 5.0, 9.0, 1.8)
    for x, y, a, l in ((90, 110, 0.4, 100), (350, 200, 2.4, 120), (180, 390, 5.6, 110)):
        p = wurzel(v, rng, (x, y), a, l, 1.8, 2.5)
        wurzel(v, rng, p[len(p) // 2], a + 0.9, l * 0.5, 1.2, 2.0)
    return v


def farbe(v):
    stufen = np.clip(np.floor(v + 0.5), 0, len(ERDE_R2) - 1).astype(int)
    return np.array(ERDE_R2, float)[E.entflecken(stufen)]


def alle():
    return {f"erde_{n}_a": farbe(fn("a")) for n, fn in (("wall", wand), ("floor", boden), ("ceiling", decke))}
