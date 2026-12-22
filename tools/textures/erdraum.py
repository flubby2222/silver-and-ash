"""Erdraum-Texturen (Issue #1402): Erdwand, festgetretener Erdboden, Decke mit Wurzeln, je 64 x 64 (64 px/m, 1 m je Kachel).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    blender -b -t 2 --python tools/textures/erdraum.py -- <Ausgabeordner>

Schreibt erde_wall_a/b.png, erde_floor_a/b.png, erde_ceiling_a/b.png. Alles per Skript mit festem Seed, nichts heruntergeladen.

Farbreihe ERDE (Vorschlag, noch nicht in hauptpalette.json): matte Braun-Grau-Stufen, wenig Saettigung, unten kuehl wie der
Nebel, oben lehmig-grau. Kein Rot, keine Beutestufen-Farbe, klar abgesetzt vom roetlichen Holz und vom violettgrauen Stein.
Gemalt wird ein Stufenwert (0..9) im Raum der Kachel (periodisch, damit sie nahtlos aneinanderliegt), dann hart auf die
Stufe gerundet - kein Dithering in der Textur.
"""
import math
import os
import sys

import numpy as np

# Stufe 0 (dunkel) .. 9 (hell)
ERDE = [(18, 12, 17), (28, 21, 22), (38, 29, 27), (48, 38, 32), (58, 47, 38),
        (69, 57, 45), (81, 68, 53), (93, 80, 62), (107, 93, 73), (123, 109, 87)]
N = 64
Y, X = np.mgrid[0:N, 0:N].astype(float)


def rauschen(zellen, seed, verzerrt=True):
    """Periodisches Wertrauschen 0..1 auf N x N mit zellen x zellen Gitterzellen. verzerrt: die Stelle wird mit einem
    zweiten Rauschen um ein paar Texel verschoben, sonst bleiben bei wenigen Zellen eckige Flecken stehen."""
    rng = np.random.default_rng(seed)
    g = rng.random((zellen, zellen))
    ox = oy = 0.0
    if verzerrt:
        ox = (rauschen(8, seed + 901, False) - 0.5) * 9.0
        oy = (rauschen(8, seed + 902, False) - 0.5) * 9.0
    u, v = (X + ox) * zellen / N, (Y + oy) * zellen / N
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = u - i, v - j
    fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    a = g[j % zellen, i % zellen]
    b = g[j % zellen, (i + 1) % zellen]
    c = g[(j + 1) % zellen, i % zellen]
    d = g[(j + 1) % zellen, (i + 1) % zellen]
    return (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv


def abstand(cx, cy):
    """Kuerzester Abstand (dx, dy) jedes Texels zu (cx, cy) ueber die Kachelnaht hinweg."""
    dx = (X - cx + N / 2) % N - N / 2
    dy = (Y - cy + N / 2) % N - N / 2
    return dx, dy


def mitte_in(rng, rand):
    """Zufaellige Stelle mit Abstand 'rand' zu den Kachelraendern (0: ueberall, auch ueber die Naht hinweg)."""
    return rng.uniform(rand, N - rand, 2)


def kiesel(v, rng, zahl, rmin, rmax, heben, schatten, flach=0.75, rand=0.0):
    """Eingebettete Steine: Ellipsen mit heller Oberkante und dunklem Schatten darunter (Licht von oben, Zeile 0 = oben)."""
    for _ in range(zahl):
        cx, cy = mitte_in(rng, rand)
        r = rng.uniform(rmin, rmax)
        dx, dy = abstand(cx, cy)
        d = np.sqrt(dx ** 2 + (dy / flach) ** 2)
        unter = np.sqrt(dx ** 2 + ((dy - 1.6) / flach) ** 2)
        v[(unter < r) & (d >= r)] -= schatten
        kern = d < r
        v[kern] += heben
        v[kern & (dy < -r * flach * 0.35)] += 0.9
        v[kern & (dy > r * flach * 0.45)] -= 0.9


def nest(v, rng, zahl, rmin, rmax, rand=0.0):
    """Ausbrueche: dunkle Mulde, unterer Rand faengt das Licht."""
    for _ in range(zahl):
        cx, cy = mitte_in(rng, rand)
        r = rng.uniform(rmin, rmax)
        dx, dy = abstand(cx, cy)
        stoer = (rauschen(16, int(rng.integers(1e6))) - 0.5) * 2.0
        d = np.sqrt(dx ** 2 + (dy / 0.7) ** 2) + stoer
        innen = d < r
        v[innen] -= 1.1
        v[innen & (dy < -r * 0.25)] -= 0.5
        saum = (d >= r) & (d < r + 1.6) & (dy > r * 0.3)
        v[saum] += 1.2


def linie(punkte, breiten):
    """Masken einer Polylinie mit Breite je Punkt, ueber die Naht hinweg. Liefert (Kern, Abstand/Breite)."""
    q = np.full((N, N), np.inf)
    for (x0, y0), (x1, y1), w0, w1 in zip(punkte[:-1], punkte[1:], breiten[:-1], breiten[1:]):
        for kx in (-N, 0, N):
            for ky in (-N, 0, N):
                px, py = X + 0.5 - x0 - kx, Y + 0.5 - y0 - ky
                ex, ey = x1 - x0, y1 - y0
                t = np.clip((px * ex + py * ey) / max(ex * ex + ey * ey, 1e-9), 0, 1)
                d = np.hypot(px - t * ex, py - t * ey)
                w = w0 + (w1 - w0) * t
                q = np.minimum(q, d / np.maximum(w, 0.3))
    return q <= 1.0, q


def wurzel(v, rng, start, winkel, laenge, breite, hell, tiefe=0, masken=None):
    """Eine Wurzel als knickende, sich verzweigende Polylinie; Schatten unten rechts, Lichtkante oben."""
    pts = [start]
    a = winkel
    x, y = start
    schritt = 6.0
    for _ in range(int(laenge / schritt)):
        a += rng.uniform(-0.55, 0.55)
        x += math.cos(a) * schritt
        y += math.sin(a) * schritt
        pts.append((x, y))
    n = len(pts)
    ws = [breite * (1 - 0.65 * i / max(n - 1, 1)) for i in range(n)]
    kern, q = linie(pts, ws)
    schatten, _ = linie([(px + 1.5, py + 2.0) for px, py in pts], ws)
    masken.append((kern, q, schatten, hell))
    if tiefe < 2:
        for i in range(1, n - 1):
            if rng.random() < 0.45:
                seite = 1 if rng.random() < 0.5 else -1
                wurzel(v, rng, pts[i], a + seite * rng.uniform(0.7, 1.4), laenge * 0.45, ws[i] * 0.65, hell - 0.6,
                       tiefe + 1, masken)


def wurzeln_setzen(v, rng, starts, breite, laenge, hell):
    masken = []
    for start, winkel in starts:
        wurzel(v, rng, start, winkel, laenge, breite, hell, 0, masken)
    for kern, q, schatten, h in masken:
        v[schatten & ~kern] = np.minimum(v[schatten & ~kern], 2.4)
    for kern, q, schatten, h in masken:
        v[kern] = h
        v[kern & (q > 0.55)] = h - 1.2


# Die vier Varianten einer Flaeche teilen am Kachelrand Grundrauschen und Schichten; alles Eigene bleibt innen. So passt jede
# Variante nahtlos an jede andere (im Spiel wird je Kachel gewaehlt), und das 1-m-Raster faellt weniger auf.
def innen():
    """Fenster 0 am Kachelrand, 1 in der Mitte: damit darf jede Variante ihr eigenes Rauschen tragen."""
    abstand_rand = np.minimum(np.minimum(X, N - X), np.minimum(Y, N - Y))
    return np.clip((abstand_rand - 1) / 14.0, 0, 1)


def spatenstiche(v, rng, zahl, rand):
    """Kurze schraege Kerben vom Spaten."""
    for _ in range(zahl):
        cx, cy = mitte_in(rng, rand)
        kern, _ = linie([(cx - 2, cy - 3), (cx + 3, cy + 4)], [1.1, 0.7])
        hell, _ = linie([(cx, cy - 3), (cx + 5, cy + 4)], [0.9, 0.6])
        v[kern] -= 0.9
        v[hell & ~kern] += 0.7


def wand(variante):
    k = "abcd".index(variante)
    rng = np.random.default_rng(1502 + 7 * k)
    v = 4.7 + (rauschen(4, 11) - 0.5) * 1.1 + (rauschen(8, 12) - 0.5) * 0.8 + (rauschen(16, 13) - 0.5) * 0.6
    v += innen() * ((rauschen(4, 20 + k) - 0.5) * 1.1 + (rauschen(8, 30 + k) - 0.5) * 0.7)
    # Schichten: flache, wellige Baender, damit die Wand gewachsen wirkt
    welle = (rauschen(4, 14) - 0.5) * 9.0
    for mitte, dicke, hub in ((15, 4.0, -0.45), (43, 7.0, 0.3)):
        dy = (Y + welle - mitte + N / 2) % N - N / 2
        v[np.abs(dy) < dicke / 2] += hub
        v[(dy >= dicke / 2) & (dy < dicke / 2 + 2)] -= hub * 0.5
    if variante == "a":
        nest(v, rng, 1, 3.0, 4.5, rand=14)
        kiesel(v, rng, 3, 2.0, 3.2, 1.1, 1.3, rand=9)
        spatenstiche(v, rng, 1, 14)
    elif variante == "b":
        kiesel(v, rng, 1, 3.6, 4.4, 1.0, 1.3, rand=16)
        kiesel(v, rng, 2, 1.5, 2.4, 1.0, 1.1, rand=8)
        wurzeln_setzen(v, rng, [((28, 18), math.pi / 2 + 0.2)], 0.9, 18, 5.2)
    elif variante == "c":
        kiesel(v, rng, 5, 1.4, 2.8, 1.0, 1.2, rand=7)
    else:
        nest(v, rng, 1, 2.5, 3.5, rand=16)
        spatenstiche(v, rng, 2, 14)
    return v


def boden(variante):
    k = "abcd".index(variante)
    rng = np.random.default_rng(1503 + 9 * k)
    v = 4.6 + (rauschen(4, 51) - 0.5) * 1.1 + (rauschen(8, 52) - 0.5) * 0.6 + (rauschen(16, 53) - 0.5) * 0.5
    v += innen() * ((rauschen(4, 60 + k) - 0.5) * 1.0 + (rauschen(8, 66 + k) - 0.5) * 0.5)
    # glattgetretene Flecken (heller) und Trittmulden (dunkler Grund, unten ein heller Rand)
    v[rauschen(4, 54) > 0.62] += 0.5
    for _ in range((1, 2, 0, 1)[k]):
        cx, cy = mitte_in(rng, 14)
        dx, dy = abstand(cx, cy)
        a = rng.uniform(-0.6, 0.6)
        u, w = dx * math.cos(a) + dy * math.sin(a), -dx * math.sin(a) + dy * math.cos(a)
        d = (u / 4.0) ** 2 + (w / 6.5) ** 2
        v[d < 1] -= 0.7
        v[(d < 1.5) & (d >= 1) & (w > 0)] += 0.6
    kiesel(v, rng, (3, 2, 5, 1)[k], 1.3, 2.8, 1.1, 1.0, 0.8, rand=7)
    if variante == "a":                                        # Trockenriss, sparsam: nur eine Variante
        x, y = mitte_in(rng, 20)
        pts = [(x, y)]
        a = rng.uniform(0, 6.28)
        for _ in range(3):
            a += rng.uniform(-0.8, 0.8)
            x, y = x + math.cos(a) * 5, y + math.sin(a) * 5
            pts.append((x, y))
        kern, _ = linie(pts, [1.0, 0.9, 0.7, 0.5])
        v[kern] -= 1.2
    return v


def decke(variante):
    k = "abcd".index(variante)
    rng = np.random.default_rng(1504 + 13 * k)
    v = 4.7 + (rauschen(4, 71) - 0.5) * 1.4 + (rauschen(8, 72) - 0.5) * 1.1 + (rauschen(16, 73) - 0.5) * 0.7
    v += innen() * ((rauschen(4, 80 + k) - 0.5) * 1.1 + (rauschen(8, 86 + k) - 0.5) * 0.8)
    nest(v, rng, (2, 1, 3, 1)[k], 2.5, 4.5, rand=11)
    kiesel(v, rng, (2, 2, 4, 3)[k], 1.5, 3.0, 1.1, 1.4, rand=9)
    if variante == "a":
        wurzeln_setzen(v, rng, [((14, 16), 0.45), ((48, 40), 2.5)], 1.0, 18, 5.7)
    elif variante == "b":
        wurzeln_setzen(v, rng, [((18, 42), -0.6)], 0.9, 20, 5.6)
    elif variante == "d":
        wurzeln_setzen(v, rng, [((44, 18), 2.1)], 0.8, 16, 5.6)
    return v


def farbe(v):
    stufen = np.clip(np.round(v), 0, len(ERDE) - 1).astype(int)
    return np.array(ERDE, float)[stufen]


def alle():
    """{Dateiname ohne Endung: Bild (64 x 64 x 3, Zeile 0 oben)}; je Flaeche vier Varianten wie bei catacomb_wall."""
    flaechen = (("wall", wand), ("floor", boden), ("ceiling", decke))
    return {f"erde_{n}_{v}": farbe(fn(v)) for n, fn in flaechen for v in "abcd"}


def main():
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models"))
    from psx import save_image
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not args:
        print("Aufruf: blender -b -t 2 --python tools/textures/erdraum.py -- <Ausgabeordner>")
        sys.exit(1)
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    for name, bild in alle().items():
        save_image(name, bild[::-1], os.path.join(ziel, name + ".png"))
        print("Textur:", name, "Farben:", len(np.unique(bild.reshape(-1, 3), axis=0)),
              "Mittel:", np.round(bild.reshape(-1, 3).mean(0), 1))


if __name__ == "__main__":
    main()
