"""Zeichenflaeche fuer HUD- und Menue-Entwuerfe in harten Pixeln, frei skalierbar (Entwurf #1577).

Anders als tools/design/hud_blatt.py (festes 854er Raster) zeichnet dieses Modul in Flaechen-Einheiten (854 x 480) und rastert erst
auf der Zielgroesse: Faktor 1 fuer 854 x 480, Faktor 2,25 fuer 1920 x 1080. So zeigt ein Entwurf beide Fenster, ohne ein kleines Bild
aufzublasen. Keine Glaettung, kein halbdurchsichtiger Rand; Silber und Gold nur in festen Stufen der Hauptpalette.

  f = Flaeche(hintergrund_854, faktor);  f.metall(punkte, dicke=3);  f.niete(x, y);  f.text("Paused", x, y, groesse=3);  f.speichern(pfad)
Punkte: Liste (x, y) in Einheiten. Braucht numpy und tools/design/glb_bild.py (PNG).
"""
import json, os
import numpy as np
from glb_bild import png_lesen, png_schreiben

__all__ = ["EISEN", "GOLD", "BLUT", "SILBER", "GRUND", "TINTE", "HELL", "ZWEIT", "LEISE", "STUFE", "STUFE_TEXT", "grau", "bogen", "lanze", "rechteck", "raute", "Flaeche"]
HIER = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HIER, "..", ".."))

EISEN = [(20, 18, 28), (38, 36, 56), (55, 57, 84), (73, 83, 112), (92, 112, 140), (126, 144, 165), (163, 175, 187), (198, 205, 210)]
GOLD = [(38, 21, 13), (74, 44, 23), (111, 70, 31), (149, 100, 39), (188, 135, 45), (214, 170, 64), (227, 202, 111), (238, 228, 160)]
BLUT = [(27, 9, 15), (64, 17, 28), (105, 20, 34), (150, 20, 30), (175, 25, 35), (200, 30, 40), (225, 58, 48), (231, 110, 85)]


def grau(c, f=.2):
    g = sum(c) / 3
    return tuple(int(round(g + (v - g) * f)) for v in c)


SILBER = [grau(EISEN[i]) for i in range(2, 7)] + [grau((226, 228, 230))]
GRUND = (20, 14, 24)
TINTE = (10, 8, 12)
HELL, ZWEIT, LEISE = (216, 210, 192), (195, 192, 164), (140, 138, 126)
STUFE = {"Common": (84, 140, 72), "Rare": (64, 112, 190), "Epic": (128, 72, 176), "Legendary": (214, 120, 40), "Vampiric": (200, 30, 40)}
STUFE_TEXT = {"Common": (110, 176, 94), "Rare": (104, 154, 232), "Epic": (178, 120, 226), "Legendary": (234, 150, 60), "Vampiric": (232, 62, 60)}


def bogen(x, y, w, h, spitze=None, n=12):
    """Lanzette (gotischer Spitzbogen): Rechteck x, y, w, h mit Spitze oben; `spitze` = Hoehe des Bogens. Ab der halben Breite sind
    es zwei echte Kreisboegen, darunter ein flacher, leicht gewoelbter Giebel."""
    s = spitze if spitze is not None else w * .8
    a = w / 2
    t = np.linspace(0, 1, n)
    if s > a:
        r = (a * a + s * s) / (2 * a)
        u = a * (1 - np.cos(t * np.pi / 2))
        hoch = np.sqrt(np.maximum(r * r - (r - u) ** 2, 0))
    else:
        u, hoch = a * t, s * (.8 * t + .2 * np.sin(t * np.pi / 2))
    links = [(x + i, y + s - j) for i, j in zip(u, hoch)]
    return links + [(2 * x + w - i, j) for i, j in links[::-1][1:]] + [(x + w, y + h), (x, y + h)]


def lanze(x, y, w, h, links=True, rechts=True, tief=None):
    """Liegender Balken mit spitzen Enden."""
    t = tief if tief is not None else h / 2
    p = [(x, y + h / 2)] if links else [(x, y + h), (x, y)]
    if links:
        p += [(x + t, y)]
    p += [(x + w - t, y), (x + w, y + h / 2), (x + w - t, y + h)] if rechts else [(x + w, y), (x + w, y + h)]
    if links:
        p += [(x + t, y + h)]
    return p


def rechteck(x, y, w, h, ecke=0):
    e = ecke
    return [(x + e, y), (x + w - e, y), (x + w, y + e), (x + w, y + h - e), (x + w - e, y + h), (x + e, y + h), (x, y + h - e), (x, y + e)] if e \
        else [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]


def raute(x, y, r, ry=None):
    ry = ry or r
    return [(x, y - ry), (x + r, y), (x, y + ry), (x - r, y)]


class Flaeche:
    schrift = None

    def __init__(self, bild, faktor):
        self.s = faktor
        h, w = bild.shape[:2]
        self.H, self.W = int(round(480 * faktor)), {1: 854}.get(faktor, int(round(480 * faktor * 16 / 9)))
        ys = np.minimum(((np.arange(self.H) + .5) * h / self.H).astype(int), h - 1)
        xs = np.minimum(((np.arange(self.W) + .5) * w / self.W).astype(int), w - 1)
        self.a = bild[ys][:, xs, :3].copy()
        self.vorher = self.a.copy()
        self.b = self.W / faktor          # Breite in Einheiten
        if Flaeche.schrift is None:
            p = os.path.join(REPO, "assets", "fonts", "kapitell")
            d = json.load(open(p + ".json", encoding="utf-8"))
            Flaeche.schrift = ({g["char"]: g for g in d["glyphs"]}, png_lesen(p + ".png"), d["lineHeight"], d["space"], d["gap"])

    # ------------------------------------------------ Masken
    def maske(self, punkte, luft=2):
        p = np.array(punkte, float) * self.s
        x0, y0 = int(np.floor(p[:, 0].min())) - luft, int(np.floor(p[:, 1].min())) - luft
        x1, y1 = int(np.ceil(p[:, 0].max())) + luft, int(np.ceil(p[:, 1].max())) + luft
        gx, gy = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        m = np.zeros(gx.shape, bool)
        q = np.roll(p, -1, 0)
        for (ax, ay), (bx, by) in zip(p, q):
            if ay == by:
                continue
            m ^= ((ay > gy) != (by > gy)) & (gx < (bx - ax) * (gy - ay) / (by - ay) + ax)
        return m, x0, y0

    @staticmethod
    def schrumpfen(m, n=1):
        for i in range(n):
            p = np.pad(m, 1)
            m = m & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]
            if i % 2:
                m = m & p[:-2, :-2] & p[:-2, 2:] & p[2:, :-2] & p[2:, 2:]
        return m

    def setzen(self, m, x0, y0, farbe, deck=1.0):
        """farbe: Tupel oder Feld (h, w, 3)."""
        X0, Y0 = max(x0, 0), max(y0, 0)
        X1, Y1 = min(x0 + m.shape[1], self.W), min(y0 + m.shape[0], self.H)
        if X0 >= X1 or Y0 >= Y1:
            return
        t = m[Y0 - y0:Y1 - y0, X0 - x0:X1 - x0]
        z = self.a[Y0:Y1, X0:X1]
        f = np.array(farbe, float)
        if f.ndim == 3:
            f = f[Y0 - y0:Y1 - y0, X0 - x0:X1 - x0][t]
        z[t] = np.rint(z[t] * (1 - deck) + f * deck).astype(np.uint8)

    def fuellen(self, punkte, farbe, deck=1.0):
        self.setzen(*self.maske(punkte), farbe, deck)

    def px(self, u):
        return max(1, int(round(u * self.s)))

    # ------------------------------------------------ Metall
    def metall(self, punkte, dicke=3, reihe=SILBER, grund=GRUND, deck=.8, kante=True):
        """Rahmen als Relief: aussen dunkle Linie, dann Metall in festen Stufen (Licht oben links), innen Schattenlinie. Gibt die
        Innenmaske (m, x0, y0) zurueck."""
        m, x0, y0 = self.maske(punkte, 3)
        d = self.px(dicke)
        tiefe = np.zeros(m.shape, np.int32)
        k = m
        for i in range(d + 1):
            tiefe += k
            k = self.schrumpfen(k)
        innen = tiefe > d
        # Richtung nach aussen: Gefaelle einer weich gerechneten Maske
        f = np.pad(m.astype(float), 4)
        for _ in range(3 + d // 2):
            f = (np.roll(f, 1, 0) + np.roll(f, -1, 0) + np.roll(f, 1, 1) + np.roll(f, -1, 1) + f) / 5
        gy, gx = np.gradient(f)
        gx, gy = gx[4:-4, 4:-4], gy[4:-4, 4:-4]
        n = np.hypot(gx, gy) + 1e-9
        licht = (gx * .5 + gy * .87) / n            # Gefaelle zeigt nach innen; oben links ist hell
        t = (tiefe - 1.5) / max(d - 1, 1)           # 0 aussen .. 1 innen
        woelb = np.where(t < .55, licht, -licht * .8)
        stufen = len(reihe) - 1
        idx = np.clip(np.rint((.5 + .5 * woelb) * stufen), 0, stufen).astype(int)
        if d <= 2:
            idx = np.clip(np.rint((.55 + .45 * licht) * stufen), 0, stufen).astype(int)
        farbe = np.array(reihe)[idx]
        if grund is not None:
            self.setzen(innen, x0, y0, grund, deck)
        ring = (tiefe >= 1) & ~innen
        self.setzen(ring, x0, y0, farbe)
        if kante:
            p = np.pad(m, 1)
            aussen = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~m
            self.setzen(aussen, x0, y0, TINTE)
            self.setzen(innen & ~self.schrumpfen(innen, max(1, self.px(.6))), x0, y0, TINTE)
        return innen, x0, y0

    def linie(self, punkte, dicke, reihe=SILBER):
        """Offene Leiste entlang der Punkte (Relief)."""
        for (ax, ay), (bx, by) in zip(punkte, punkte[1:]):
            n = np.hypot(bx - ax, by - ay)
            ux, uy = (bx - ax) / n * dicke / 2, (by - ay) / n * dicke / 2
            p = [(ax - uy, ay + ux), (bx - uy, by + ux), (bx + uy, by - ux), (ax + uy, ay - ux)]
            self.metall(p, dicke / 2, reihe, grund=reihe[2], deck=1)

    def niete(self, x, y, r=2.2, reihe=SILBER):
        r *= self.s
        R = int(np.ceil(r)) + 2
        cx, cy = round(x * self.s), round(y * self.s)
        g = np.arange(-R, R + 1)
        gx, gy = np.meshgrid(g, g)
        q = (gx ** 2 + gy ** 2) / (r * r)
        m = q <= 1
        nz = np.sqrt(np.clip(1 - q, 0, 1))
        l = np.clip((-gx * .5 - gy * .6) / r + nz * .62, 0, 1)
        n = len(reihe) - 1
        farbe = np.array(reihe)[np.clip(np.rint(l * n), 0, n).astype(int)]
        p = np.pad(m, 1)
        rand = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~m
        self.setzen(rand, cx - R, cy - R, TINTE)
        self.setzen(m, cx - R, cy - R, farbe)

    def edelstein(self, x, y, r, farbe, fassung=GOLD):
        self.metall(raute(x, y, r), max(1, r * .28), fassung, grund=farbe, deck=1)
        k = r * .42
        self.fuellen([(x - k, y), (x, y - k), (x, y)], [min(255, int(c + (255 - c) * .45)) for c in farbe])
        self.fuellen([(x + k, y), (x, y + k), (x, y)], [int(c * .55) for c in farbe])

    # ------------------------------------------------ Glas
    def glas(self, innen, anteil, richtung="x", ab=None, bis=None, reihe=BLUT, blei=None, saat=3, leer=((16, 11, 20), (38, 34, 40)), fuge=1):
        """Blutglas in der Maske `innen`: Rautenscheiben in drei Toenen, oben heller; `anteil` 0..1 gefuellt. blei: Rautenweite,
        fuge: Stufe der Bleilinien."""
        m, x0, y0 = innen
        ys, xs = np.nonzero(m)
        if len(ys) == 0:
            return
        gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
        X, Y = (gx + x0) / self.s, (gy + y0) / self.s
        lo, hi = (xs.min(), xs.max() + 1) if richtung == "x" else (ys.min(), ys.max() + 1)
        if richtung == "x":
            a = ab * self.s - x0 if ab is not None else lo
            b = bis * self.s - x0 if bis is not None else hi
            voll = gx < a + (b - a) * anteil
        else:
            voll = gy >= hi - (hi - lo) * anteil
        rel = (gy - ys.min()) / max(ys.max() - ys.min(), 1)
        ton = np.where(rel < .2, 6, np.where(rel < .62, 5, np.where(rel < .85, 4, 3)))
        fug = np.zeros(m.shape, bool)
        if blei:
            u, v = np.floor((X + Y * .62) / blei), np.floor((X - Y * .62) / blei)
            q = np.sin(u * 12.9898 + v * 78.233 + saat * 3.7) * 43758.5453
            h = ((q - np.floor(q)) * 5).astype(int)
            ton = np.clip(ton + np.array([0, -1, 0, 1, -1])[h], 2, 6)
            w = 1.0 / self.s
            fug = (((X + Y * .62) % blei) < w) | (((X - Y * .62) % blei) < w)
        farbe = np.array(reihe)[ton]
        farbe = np.where(fug[..., None], np.array(reihe[fuge]), farbe)
        dunkel = np.where((rel < .2)[..., None], np.array(leer[0]), np.array(leer[1]))
        dunkel = np.where(fug[..., None], np.array(leer[0]), dunkel)
        self.setzen(m & voll, x0, y0, farbe)
        self.setzen(m & ~voll, x0, y0, dunkel)

    # ------------------------------------------------ Schrift und Bilder
    def k(self, groesse):
        return max(1, int(groesse * self.s + .001))

    def breite(self, t, groesse=1):
        g, _, _, leer, luft = self.schrift
        return (sum((leer if c == " " else g[c]["w"]) + luft for c in t) - luft) * self.k(groesse) / self.s

    def text(self, t, x, y, farbe=HELL, groesse=1, lage="l", schatten=True, rand=False):
        """y = Oberkante der Versalien. lage l/m/r. rand: dunkler Umriss ringsum (Schrift ohne Kasten auf der Welt)."""
        g, atlas, zh, leer, luft = self.schrift
        k = self.k(groesse)
        w = int(round(self.breite(t, groesse) * self.s))
        X = int(round(x * self.s)) - {"l": 0, "m": w // 2, "r": w}[lage]
        Y = int(round(y * self.s))
        m = np.zeros((zh * k + 2 * k, w + 2 * k), bool)
        cx = k
        for c in t:
            if c == " ":
                cx += (leer + luft) * k
                continue
            q = g[c]
            z = atlas[q["y"]:q["y"] + zh, q["x"]:q["x"] + q["w"]]
            z = (z[..., 3] > 128) & (z[..., 0] > 128)
            m[k:k + zh * k, cx:cx + q["w"] * k] |= np.repeat(np.repeat(z, k, 0), k, 1)
            cx += (q["w"] + luft) * k
        if rand:
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    self.setzen(m, X - k + dx * max(1, k // 2), Y - k + dy * max(1, k // 2), TINTE)
        if schatten:
            self.setzen(m, X - k + max(1, k // 2 if k > 1 else 1), Y - k + max(1, k // 2 if k > 1 else 1), TINTE)
        self.setzen(m, X - k, Y - k, farbe)
        return w / self.s

    def umbruch(self, t, breite, groesse=1):
        zeilen, z = [], ""
        for w in t.split():
            n = (z + " " + w).strip()
            if self.breite(n, groesse) <= breite:
                z = n
            else:
                zeilen.append(z)
                z = w
        return zeilen + [z]

    def bild(self, b, x, y, korn=1):
        """RGBA-Bild mit seiner Mitte bei x, y; korn = Kantenlaenge eines Bildpixels in Fensterpixeln."""
        if korn > 1:
            b = np.repeat(np.repeat(b, korn, 0), korn, 1)
        self.setzen(b[..., 3] > 127, int(round(x * self.s)) - b.shape[1] // 2, int(round(y * self.s)) - b.shape[0] // 2, b[..., :3])

    def verdeckung(self):
        """Anteil der Pixel, die der Entwurf gegenueber dem Hintergrund veraendert hat."""
        return float((self.a != self.vorher).any(2).mean())

    def speichern(self, pfad):
        png_schreiben(pfad, self.a)
