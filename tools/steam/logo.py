"""Logo-Baukasten fuer Silver & Ash (nur Blender-Python/numpy, keine Schrift, nichts heruntergeladen).

Die Buchstaben sind eigene Gerippe aus geraden Strichen (Tabelle SKELETT, Einheit = Versalhoehe). Ein Stil legt fest,
mit welchem Federkiel die Striche gezogen werden (Kielform = Vieleck, ueberstrichen = konvexe Huelle), wie gross die
Buchstaben sind, wie Metall, Rand, Glut und Asche aussehen. So lassen sich weitere Woerter (Demo, Update) setzen.

Aufruf als Bibliothek:   import logo;  logo.logo_rgba(breite_px, stil="A", text="SILVER & ASH")  -> (h, w, 4) float 0..255
Aufruf als Skript:       blender -b --python tools/steam/logo.py -- <ausgabeordner> [stil ...] [--text "SILVER & ASH"] [--breite 1600]
"""

import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

SS = 3  # Ueberabtastung je Richtung

# ---------------------------------------------------------------------------------------------------------------
# Gerippe: Zeichen -> (Breite, [Linienzuege]); x 0..Breite, y 0 (oben) .. 1 (Grundlinie). Alles gerade Striche.
# ---------------------------------------------------------------------------------------------------------------
SKELETT = {
    "S": (0.62, [[(0.62, 0.10), (0.52, 0.0), (0.10, 0.0), (0.0, 0.12), (0.0, 0.38), (0.10, 0.50), (0.52, 0.50),
                  (0.62, 0.62), (0.62, 0.88), (0.52, 1.0), (0.10, 1.0), (0.0, 0.90)]]),
    "I": (0.0, [[(0.0, 0.0), (0.0, 1.0)]]),
    "L": (0.58, [[(0.0, 0.0), (0.0, 1.0), (0.58, 1.0)]]),
    "V": (0.78, [[(0.0, 0.0), (0.39, 1.0), (0.78, 0.0)]]),
    "E": (0.58, [[(0.58, 0.0), (0.0, 0.0), (0.0, 1.0), (0.58, 1.0)], [(0.0, 0.50), (0.46, 0.50)]]),
    "R": (0.64, [[(0.0, 1.0), (0.0, 0.0), (0.46, 0.0), (0.62, 0.12), (0.62, 0.38), (0.46, 0.50), (0.0, 0.50)],
                 [(0.30, 0.50), (0.68, 1.0)]]),
    "A": (0.80, [[(0.0, 1.0), (0.40, 0.0), (0.80, 1.0)], [(0.16, 0.68), (0.64, 0.68)]]),
    "H": (0.66, [[(0.0, 0.0), (0.0, 1.0)], [(0.66, 0.0), (0.66, 1.0)], [(0.0, 0.50), (0.66, 0.50)]]),
    "&": (0.92, [[(0.88, 1.0), (0.14, 0.28), (0.14, 0.10), (0.28, 0.0), (0.44, 0.0), (0.54, 0.10), (0.54, 0.28),
                  (0.04, 0.72), (0.04, 0.90), (0.18, 1.0), (0.46, 1.0), (0.92, 0.52)]]),
    "D": (0.62, [[(0.0, 0.0), (0.0, 1.0), (0.42, 1.0), (0.62, 0.80), (0.62, 0.20), (0.42, 0.0), (0.0, 0.0)]]),
    "M": (0.80, [[(0.0, 1.0), (0.0, 0.0), (0.40, 0.62), (0.80, 0.0), (0.80, 1.0)]]),
    "O": (0.62, [[(0.14, 0.0), (0.48, 0.0), (0.62, 0.14), (0.62, 0.86), (0.48, 1.0), (0.14, 1.0), (0.0, 0.86),
                  (0.0, 0.14), (0.14, 0.0)]]),
    "U": (0.62, [[(0.0, 0.0), (0.0, 0.86), (0.14, 1.0), (0.48, 1.0), (0.62, 0.86), (0.62, 0.0)]]),
    "P": (0.62, [[(0.0, 1.0), (0.0, 0.0), (0.46, 0.0), (0.62, 0.12), (0.62, 0.38), (0.46, 0.50), (0.0, 0.50)]]),
    "T": (0.70, [[(0.0, 0.0), (0.70, 0.0)], [(0.35, 0.0), (0.35, 1.0)]]),
    "N": (0.64, [[(0.0, 1.0), (0.0, 0.0), (0.64, 1.0), (0.64, 0.0)]]),
    " ": (0.34, []),
}


def _rot(pts, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return [(x * c - y * s, x * s + y * c) for x, y in pts]


def _rechteck(hx, hy, grad=0.0):
    return _rot([(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)], grad)


def _raute(hx, hy):
    return [(-hx, 0), (0, -hy), (hx, 0), (0, hy)]


# ---------------------------------------------------------------------------------------------------------------
# Stile. Eintraege: kiel (Vieleck), klein (Massstab der Folgebuchstaben je Wort), spur (Abstand), rand (Randbreite),
# metall (Farbstufen von oben nach unten), glut (Farbe des Akzents), akzent (Zeichen mit Glut), asche (Zerfall).
# ---------------------------------------------------------------------------------------------------------------
STILE = {
    # A "Klinge": Breitfeder schraeg gestellt, harte Hell-Dunkel-Kanten, kuehles Chromsilber, Glut im &
    "A": dict(kiel=_rechteck(0.105, 0.022, -24), klein=1.0, spur=0.045, rand=0.030, bevel=0.050, glanz=1.0,
              metall=[(0.0, (246, 250, 255)), (0.42, (176, 190, 214)), (0.52, (58, 68, 92)), (0.60, (120, 134, 162)),
                      (1.0, (214, 224, 242))],
              akzent="&", glut=((255, 214, 120), (232, 96, 28), (120, 22, 10)), asche=0.0, serife=0.0, rim=None),
    # B "Eisen": schwere Rautenfeder (spitze Fuesse), Kapitaelchen, dunkles Eisen mit hellem Randlicht und Restglut unten
    "B": dict(kiel=_raute(0.115, 0.150), klein=0.80, spur=0.060, rand=0.034, bevel=0.060, glanz=0.8,
              metall=[(0.0, (206, 214, 228)), (0.35, (120, 130, 150)), (0.75, (58, 64, 80)), (1.0, (40, 36, 46))],
              akzent="&", glut=((255, 228, 140), (255, 120, 30), (150, 30, 10)), asche=0.0, serife=0.0,
              rim=(236, 242, 252), heiss=0.55),
    # C "Staub": schlanke Antiqua-Striche mit Fusslinien, helles Aschesilber, loest sich nach unten in Asche auf
    "C": dict(kiel=_rechteck(0.040, 0.040), klein=1.0, spur=0.140, rand=0.026, bevel=0.030, glanz=0.5,
              metall=[(0.0, (240, 242, 246)), (0.55, (200, 204, 214)), (1.0, (150, 150, 162))],
              akzent="&", glut=((255, 222, 140), (244, 110, 34), (140, 30, 12)), asche=1.0, serife=0.150, rim=None),
}


def _huelle(pts):
    p = sorted(set((round(x, 6), round(y, 6)) for x, y in pts))
    if len(p) < 3:
        return p

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, up = [], []
    for q in p:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], q) <= 0:
            lo.pop()
        lo.append(q)
    for q in reversed(p):
        while len(up) >= 2 and cross(up[-2], up[-1], q) <= 0:
            up.pop()
        up.append(q)
    return lo[:-1] + up[:-1]


def _fuellen(canvas, poly):
    """Konvexes Vieleck (Pixelkoordinaten) in das Maskenfeld setzen (Mitte der Bildpunkte)."""
    h, w = canvas.shape
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    x0, x1 = max(int(math.floor(min(xs))), 0), min(int(math.ceil(max(xs))) + 1, w)
    y0, y1 = max(int(math.floor(min(ys))), 0), min(int(math.ceil(max(ys))) + 1, h)
    if x1 <= x0 or y1 <= y0 or len(poly) < 3:
        return
    area = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
               for i in range(len(poly)))
    if area < 0:
        poly = poly[::-1]
    Y, X = np.mgrid[y0:y1, x0:x1]
    X = X + 0.5
    Y = Y + 0.5
    inside = np.ones(X.shape, bool)
    n = len(poly)
    for i in range(n):
        ax, ay = poly[i]
        bx, by = poly[(i + 1) % n]
        inside &= ((bx - ax) * (Y - ay) - (by - ay) * (X - ax)) >= -1e-6
    canvas[y0:y1, x0:x1][inside] = 1.0


def _anordnen(text, stil):
    """Liste (zeichen, x, y_oben_der_Grundlinie_unten, massstab) in Einheiten der Versalhoehe; Gesamtbreite."""
    st = STILE[stil] if isinstance(stil, str) else stil
    kx = max(max(abs(x) for x, _ in st["kiel"]), st["serife"])
    out, cur, neu = [], 0.0, True
    for ch in text.upper():
        if ch not in SKELETT:
            raise ValueError("Zeichen fehlt im Baukasten: %r" % ch)
        w, _ = SKELETT[ch]
        if ch == " ":
            cur += w
            neu = True
            continue
        sc = 1.0 if (neu or ch == "&") else st["klein"]
        neu = False
        out.append((ch, cur + kx * sc, sc))
        cur += w * sc + 2 * kx * sc + st["spur"]
    return out, cur - st["spur"]


def _masken(text, stil, U, pad):
    """Maske des ganzen Wortes und Maske der Akzent-Zeichen im Ueberabtastraster. U = Bildpunkte je Versalhoehe."""
    st = STILE[stil]
    lay, breite = _anordnen(text, stil)
    ky = max(abs(y) for _, y in st["kiel"])
    Wp = int(math.ceil((breite + 2 * pad) * U))
    Hp = int(math.ceil((1 + 2 * ky + 2 * pad + st["asche"] * 0.30) * U))
    haupt = np.zeros((Hp, Wp), np.float32)
    akz = np.zeros((Hp, Wp), np.float32)
    y_gl = pad + ky  # obere Linie der Versalien
    for ch, x, sc in lay:
        _, zuege = SKELETT[ch]
        w = SKELETT[ch][0]
        ziel = akz if ch in st["akzent"] else haupt
        kiel = [(kx_ * sc, ky_ * sc) for kx_, ky_ in st["kiel"]]
        oy = y_gl + (1 - sc)  # kleinere Buchstaben stehen auf der Grundlinie
        for zug in zuege:
            pts = [((pad + x + px * sc) * U, (oy + py * sc) * U) for px, py in zug]
            for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
                _fuellen(ziel, _huelle([(ax + dx * U, ay + dy * U) for dx, dy in kiel] +
                                       [(bx + dx * U, by + dy * U) for dx, dy in kiel]))
            if st["serife"] > 0 and ch not in "S&" and len(pts) > 1:  # Fusslinien an senkrechten Strichenden
                for (ex, ey), (fx, fy) in ((pts[0], pts[1]), (pts[-1], pts[-2])):
                    if abs(ex - fx) < 0.35 * abs(ey - fy):
                        a = st["serife"] * sc * U
                        _fuellen(ziel, _huelle([(ex - a + dx * U, ey + dy * U) for dx, dy in kiel] +
                                               [(ex + a + dx * U, ey + dy * U) for dx, dy in kiel]))
    return haupt, akz, y_gl * U, U


def _rampe(t, stops):
    t = np.clip(t, 0, 1)
    ks = [k for k, _ in stops]
    out = np.zeros(t.shape + (3,), np.float32)
    for c in range(3):
        out[..., c] = np.interp(t, ks, [v[c] for _, v in stops])
    return out


def _rauschen(shape, sigma, seed):
    from bildhilfe import gaussian_blur
    r = np.random.default_rng(seed).standard_normal(shape).astype(np.float32)[..., None]
    r = gaussian_blur(r, sigma)[..., 0]
    return (r - r.min()) / (r.max() - r.min() + 1e-6)


def logo_rgba(width_px, stil="A", text="SILVER & ASH", seed=7):
    """Logo als (h, w, 4)-Feld (0..255, gerade Deckkraft), Breite genau width_px."""
    from bildhilfe import gaussian_blur, resize
    st = STILE[stil]
    lay, breite = _anordnen(text, stil)
    pad = st["rand"] * 3.0 + 0.10 + st["asche"] * 0.06
    U = (width_px * SS) / (breite + 2 * pad)
    haupt, akz, y0, U = _masken(text, stil, U, pad)
    alle = np.maximum(haupt, akz)
    Hp, Wp = alle.shape
    # Hoehenfeld und Beleuchtung (Licht von links oben)
    h = gaussian_blur(alle[..., None], st["bevel"] * U)[..., 0]
    gy, gx = np.gradient(h)
    k = 9.0 * st["bevel"] * U
    nz = 1.0 / np.sqrt((gx * k) ** 2 + (gy * k) ** 2 + 1.0)
    nx, ny = -gx * k * nz, -gy * k * nz
    L = np.array([-0.55, -0.62, 0.56])
    L /= np.linalg.norm(L)
    diff = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1)
    Hh = np.array([L[0], L[1], L[2] + 1.0])
    Hh /= np.linalg.norm(Hh)
    spec = np.clip(nx * Hh[0] + ny * Hh[1] + nz * Hh[2], 0, 1) ** 28
    # Metall: senkrechte Rampe ueber die Versalhoehe, Kanten dunkler/heller durch die Beleuchtung
    yy = (np.arange(Hp, dtype=np.float32)[:, None] - y0 + 0.0) / U
    t = np.broadcast_to(yy, (Hp, Wp))
    col = _rampe(t, st["metall"])
    licht = (0.55 + 0.75 * diff)[..., None]
    col = col * (0.45 + 0.55 * licht) + 255 * st["glanz"] * spec[..., None] * 0.55
    if st.get("rim"):  # Randlicht: schmaler heller Saum an der Aussenkante
        inn = gaussian_blur(haupt[..., None], 0.030 * U)[..., 0]
        rim = np.clip((0.62 - inn) * 3.0, 0, 1) * (haupt > 0.5)
        col = col * (1 - rim[..., None] * 0.85) + np.array(st["rim"], np.float32) * rim[..., None] * 0.85
    if st.get("heiss"):  # Restglut an den unteren Kanten
        down = np.clip(gy * k * 1.2, 0, 1)
        g = _rampe(1 - down, [(0, st["glut"][1]), (1, st["glut"][2])])
        a = np.clip(down * st["heiss"] * 1.2, 0, 1)[..., None] * np.clip((t - 0.72) / 0.28, 0, 1)[..., None]
        col = col * (1 - a) + g * a
    # Glut-Akzent
    if akz.any():
        n1 = _rauschen((Hp, Wp), 0.020 * U, seed)
        n2 = _rauschen((Hp, Wp), 0.006 * U, seed + 1)
        heat = np.clip(0.25 + 0.75 * t + 0.35 * (n1 - 0.5) + 0.25 * (n2 - 0.5), 0, 1)
        gl = _rampe(1 - heat, [(0, st["glut"][0]), (0.45, st["glut"][1]), (1, st["glut"][2])])
        gl = gl * (0.55 + 0.6 * diff[..., None]) + 120 * spec[..., None]
        m = np.clip(akz * 2, 0, 1)[..., None]
        col = col * (1 - m) + gl * m
    mask = np.clip(alle, 0, 1)
    # Asche (Stil C): unten zerfaellt der Buchstabe in Staub
    flecken = np.zeros_like(mask)
    if st["asche"] > 0:
        n = _rauschen((Hp, Wp), 0.012 * U, seed + 2)
        lauf = np.clip((t - 0.74) / 0.50, 0, 1)
        weg = (n < lauf ** 1.3 * 0.85).astype(np.float32)
        weg = np.where(mask > 0, weg, 0.0)
        mask = mask * (1 - weg)
        # Flecken: wo etwas verschwunden ist, treiben Staubkoerner nach unten
        wmask = np.roll(weg, int(0.10 * U), axis=0)
        wmask = gaussian_blur(wmask[..., None], 0.035 * U)[..., 0]
        zuf = np.random.default_rng(seed + 3).random(mask.shape).astype(np.float32)
        koerner = (zuf < wmask * 0.06).astype(np.float32)
        koerner = gaussian_blur(koerner[..., None], 0.006 * U)[..., 0]
        flecken = np.clip(koerner * 9, 0, 1) * (1 - mask)
        flecken *= (t < 1.30)
        col = col * (mask[..., None] > 0) + np.array([168, 164, 172], np.float32) * (mask[..., None] == 0)
    # dunkler Rand
    so = st["rand"] * U * 0.5
    aussen = np.clip(gaussian_blur(np.maximum(mask, flecken)[..., None], so)[..., 0] * 3.2, 0, 1)
    rand_f = np.array([10, 8, 16], np.float32)
    a_main = np.clip(mask * 1.0, 0, 1)
    fl_col = np.array([176, 172, 180], np.float32)
    rgb = rand_f * (1 - a_main[..., None]) + col * a_main[..., None]
    if st["asche"] > 0:
        fa = flecken[..., None]
        rgb = rgb * (1 - fa) + fl_col * fa
    alpha = np.maximum(aussen, np.maximum(a_main, flecken))
    prem = np.concatenate([rgb * alpha[..., None], alpha[..., None]], axis=2)
    ho = int(round(Hp / SS))
    kl = resize(prem, width_px, ho)
    a = kl[..., 3:4]
    out = np.zeros_like(kl)
    out[..., :3] = np.where(a > 1e-4, kl[..., :3] / np.maximum(a, 1e-4), 0)
    out[..., 3:4] = a * 255.0
    return np.clip(out, 0, 255)


def _hauptprogramm(argv):
    import bildhilfe as bh
    ordner = os.path.abspath(argv[0])
    stile = [a for a in argv[1:] if a in STILE] or sorted(STILE)
    text, breite = "SILVER & ASH", 1600
    if "--text" in argv:
        text = argv[argv.index("--text") + 1]
    if "--breite" in argv:
        breite = int(argv[argv.index("--breite") + 1])
    for s in stile:
        lg = logo_rgba(breite, s, text)
        bh.save_png(lg, os.path.join(ordner, "logo-%s.png" % s.lower()))
        for name, bg in (("dunkel", (14, 12, 20)), ("rot", (150, 36, 30))):
            g = np.zeros((lg.shape[0] + 80, lg.shape[1] + 80, 3), np.float32) + np.array(bg, np.float32)
            bh.save_png(bh.paste(g, lg, 40, 40), os.path.join(ordner, "logo-%s-%s.png" % (s.lower(), name)))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    _hauptprogramm(a)
