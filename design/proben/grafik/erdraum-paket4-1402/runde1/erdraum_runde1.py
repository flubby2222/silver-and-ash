"""Runde 1, Urteil "Waende nachbessern"; ersetzt durch tools/textures/erdraum.py, hier nur zum Nachvollziehen.

Erdraum-Texturen (Issue #1402): Erdwand, festgetretener Erdboden, Decke mit Wurzeln, je 64 x 64 (64 px/m, 1 m je Kachel).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    blender -b -t 2 --python design/proben/grafik/erdraum-paket4-1402/runde1/erdraum_runde1.py -- <Ausgabeordner>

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


# a ist die ruhige Grundkachel (nur flaches Grundrauschen, traegt die Flaeche), b bis d sind Akzentkacheln: dieselbe Grundlage
# plus EIN Ereignis (Wurzel, Steingruppe, Ausbruch), das innerhalb der Kachel bleibt. So passt jede an jede, und kein Zeichen
# wiederholt sich im 1-m-Raster. Wer die Kacheln legt, nimmt a und streut die Akzente einzeln oder in kleinen Gruppen.
def spatenstiche(v, rng, zahl, rand):
    """Kurze schraege Kerben vom Spaten."""
    for _ in range(zahl):
        cx, cy = mitte_in(rng, rand)
        kern, _ = linie([(cx - 2, cy - 3), (cx + 3, cy + 4)], [1.1, 0.7])
        hell, _ = linie([(cx, cy - 3), (cx + 5, cy + 4)], [0.9, 0.6])
        v[kern] -= 0.9
        v[hell & ~kern] += 0.7


def grund(seed, mitte=5.0, je=4, tupfer=0.7):
    """Ruhige Grundflaeche: eine Stufe, darauf kleine, gleichmaessig verteilte Tupfer eine Stufe dunkler (verwackeltes Raster).
    Grosses Rauschen ergab erkennbare Flecken, die sich im 1-m-Raster wiederholten."""
    rng = np.random.default_rng(seed)
    v = np.full((N, N), mitte)
    wx = (rauschen(16, seed + 1, False) - 0.5) * 4.0
    wy = (rauschen(16, seed + 2, False) - 0.5) * 4.0
    feld = N / je
    for i in range(je):
        for j in range(je):
            cx, cy = (i + 0.5 + rng.uniform(-0.35, 0.35)) * feld, (j + 0.5 + rng.uniform(-0.35, 0.35)) * feld
            rx = rng.uniform(2.0, 4.2)
            if rng.random() > tupfer:
                continue
            dx, dy = abstand(cx, cy)
            v[((dx + wx) / rx) ** 2 + ((dy + wy) / (rx * 0.65)) ** 2 < 1] = mitte - 1
    return v


def wand(variante):
    rng = np.random.default_rng(1502 + 7 * "abcd".index(variante))
    v = grund(1511)
    if variante == "b":
        wurzeln_setzen(v, rng, [((28, 14), math.pi / 2 + 0.2)], 1.0, 24, 5.3)
    elif variante == "c":
        kiesel(v, rng, 1, 4.0, 4.6, 1.1, 1.4, rand=18)
        kiesel(v, rng, 2, 1.8, 2.6, 1.1, 1.2, rand=16)
    elif variante == "d":
        nest(v, rng, 1, 4.0, 5.0, rand=18)
        spatenstiche(v, rng, 2, 16)
    return v


def boden(variante):
    rng = np.random.default_rng(1503 + 9 * "abcd".index(variante))
    v = grund(1551, tupfer=0.6)
    if variante == "b":                                        # zwei Trittmulden: dunkler Grund, unten ein heller Rand
        for cx, cy, a in ((24, 22, 0.35), (41, 42, -0.2)):
            dx, dy = abstand(cx, cy)
            u, w = dx * math.cos(a) + dy * math.sin(a), -dx * math.sin(a) + dy * math.cos(a)
            d = (u / 4.0) ** 2 + (w / 6.5) ** 2
            v[d < 1] = 4.0
            v[(d < 1.5) & (d >= 1) & (w > 0)] += 0.6
    elif variante == "c":
        kiesel(v, rng, 4, 1.4, 2.8, 1.1, 1.1, 0.8, rand=16)
    elif variante == "d":                                      # Trockenriss
        x, y = mitte_in(rng, 24)
        pts = [(x, y)]
        a = rng.uniform(0, 6.28)
        for _ in range(3):
            a += rng.uniform(-0.8, 0.8)
            x, y = x + math.cos(a) * 5, y + math.sin(a) * 5
            pts.append((x, y))
        kern, _ = linie(pts, [1.0, 0.9, 0.7, 0.5])
        v[kern] -= 1.2
        kiesel(v, rng, 1, 1.6, 2.2, 1.0, 1.0, 0.8, rand=14)
    return v


def decke(variante):
    rng = np.random.default_rng(1504 + 13 * "abcd".index(variante))
    v = grund(1571, tupfer=0.75)
    if variante == "b":
        wurzeln_setzen(v, rng, [((16, 20), 0.45)], 1.0, 20, 5.7)
    elif variante == "c":
        wurzeln_setzen(v, rng, [((46, 40), 2.5)], 0.9, 20, 5.6)
    elif variante == "d":
        nest(v, rng, 1, 3.0, 4.5, rand=16)
        kiesel(v, rng, 2, 1.6, 2.8, 1.1, 1.3, rand=14)
    return v


def farbe(v):
    stufen = np.clip(np.round(v), 0, len(ERDE) - 1).astype(int)
    return np.array(ERDE, float)[stufen]


def alle():
    """{Dateiname ohne Endung: Bild (64 x 64 x 3, Zeile 0 oben)}; je Flaeche die Grundkachel a und die Akzente b bis d."""
    flaechen = (("wall", wand), ("floor", boden), ("ceiling", decke))
    return {f"erde_{n}_{v}": farbe(fn(v)) for n, fn in flaechen for v in "abcd"}


def main():
    sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5, "tools", "models"))
    from psx import save_image
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not args:
        print("Aufruf: blender -b -t 2 --python design/proben/grafik/erdraum-paket4-1402/runde1/erdraum_runde1.py -- <Ausgabeordner>")
        sys.exit(1)
    ziel = os.path.abspath(args[0])
    os.makedirs(ziel, exist_ok=True)
    for name, bild in alle().items():
        save_image(name, bild[::-1], os.path.join(ziel, name + ".png"))
        print("Textur:", name, "Farben:", len(np.unique(bild.reshape(-1, 3), axis=0)),
              "Mittel:", np.round(bild.reshape(-1, 3).mean(0), 1))


if __name__ == "__main__":
    main()
