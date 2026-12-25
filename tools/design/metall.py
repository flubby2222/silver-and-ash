"""Zeichenflaeche fuer HUD- und Menue-Entwuerfe in harten Pixeln, frei skalierbar (Entwurf #1577).

Anders als tools/design/hud_blatt.py (festes 854er Raster) zeichnet dieses Modul in Flaechen-Einheiten (854 x 480) und rastert erst
auf der Zielgroesse: Faktor 1 fuer 854 x 480, Faktor 2,25 fuer 1920 x 1080. So zeigt ein Entwurf beide Fenster, ohne ein kleines Bild
aufzublasen. Keine Glaettung, kein halbdurchsichtiger Rand; Silber und Gold nur in festen Stufen der Hauptpalette.

  f = Flaeche(hintergrund_854, faktor);  f.metall(punkte, dicke=3);  f.text("Paused", x, y, groesse=3);  f.speichern(pfad)
Punkte: Liste (x, y) in Einheiten. Braucht numpy und tools/design/glb_bild.py (PNG).

Nieten setzt `metall` selbst (Art Bible, "Setzregel fuer Nieten"); im Entwurf stehen keine Einzelkoordinaten mehr:
  - Jede Form kennt ihre Nietstellen (`Form.nahte`): Ecken, Bogenansatz, Spitze. Lange Strecken dazwischen teilt `TEILUNG` gleichmaessig.
  - Die Mitte liegt auf der Mittellinie des Metalls, beide Kanten gleich weit weg. Ist der Rahmen zu schmal, wird er dort nach
    innen zu einem runden Knoten verstaerkt; ueber die Aussenkante ragt nichts.
  - Eine Groesse je Rahmenstaerke (`nietmass`), Farbe wie der Rahmen, links/rechts und oben/unten aus derselben Rechnung gespiegelt.
  - Stossen zwei Rahmen aneinander (`metall_reihe`), teilen sie sich eine Niete auf dem gemeinsamen Pfosten; Gold geht vor Silber.
  - Leisten unter `LEISTE` Staerke tragen keine Nieten.
Jede gesetzte Niete steht in `Flaeche.nieten`; `nieten_pruefen` meldet Ueberstand, Anschnitt und fehlende Spiegelgleichheit.
"""
import json, os
import numpy as np
from glb_bild import png_lesen, png_schreiben

__all__ = ["EISEN", "GOLD", "BLUT", "SILBER", "GRUND", "TINTE", "HELL", "ZWEIT", "LEISE", "STUFE", "STUFE_TEXT", "grau", "bogen", "lanze", "rechteck", "raute", "schild", "Form", "Flaeche"]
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


TEILUNG = 130     # laengste Strecke zwischen zwei Nieten, in Einheiten (gerundet geteilt)
NIETE = 1.1       # Durchmesser der Niete als Vielfaches der Rahmenstaerke
LEISTE = 2        # duenner als das ist es eine Leiste, kein Rahmen


class Form(list):
    """Punktliste, die ihre Nietstellen kennt. nahte: (i, t) = Stelle t (0..1) auf der Kante von Punkt i zu i + 1; t = 0 ist die
    Ecke selbst. Zwischen Nachbarn in dieser Liste wird geteilt, ausser hinter einer Stelle steht `offen` (Kante liegt am Nachbarteil)."""

    def __init__(self, punkte, nahte=None, offen=()):
        super().__init__(punkte)
        self.nahte = [(i, 0) for i in range(len(self))] if nahte is None else list(nahte)
        self.offen = set(offen)

    def stellen(self, teilung=TEILUNG):
        """Alle Nietstellen als (Punkt, Normale nach innen, Weg nach innen je Einheit Randabstand)."""
        p = np.array(self, float)
        n = len(p)
        e = np.roll(p, -1, 0) - p
        l = np.hypot(e[:, 0], e[:, 1])
        fl = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
        senk = np.stack([-e[:, 1], e[:, 0]], 1) / np.maximum(l, 1e-9)[:, None] * (1 if fl > 0 else -1)
        lauf = np.concatenate([[0], np.cumsum(l)])

        def stelle(i, t):
            q = p[i] + e[i] * t
            if t > 1e-6:
                return q, senk[i], 1.0
            v = senk[i - 1] + senk[i]
            v = v / np.hypot(*v)
            return q, v, 1 / max(float(v @ senk[i]), .3)
        aus = []
        for k, (i, t) in enumerate(self.nahte):
            aus.append(stelle(i, t))
            j, u = self.nahte[(k + 1) % len(self.nahte)]
            if k in self.offen or len(self.nahte) < 2:
                continue
            a, b = lauf[i] + t * l[i], lauf[j] + u * l[j]
            if b <= a:
                b += lauf[-1]
            teile = max(1, int((b - a) / teilung + .5))
            for q in range(1, teile):
                s = (a + (b - a) * q / teile) % lauf[-1]
                m = min(int(np.searchsorted(lauf, s, "right")) - 1, n - 1)
                aus.append(stelle(m, max((s - lauf[m]) / l[m], 1e-5)))
        return aus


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
    p = links + [(2 * x + w - i, j) for i, j in links[::-1][1:]] + [(x + w, y + h), (x, y + h)]
    return Form(p, [(0, 0), (n - 1, 0), (2 * n - 2, 0), (2 * n - 1, 0), (2 * n, 0)])


def lanze(x, y, w, h, links=True, rechts=True, tief=None):
    """Liegender Balken mit spitzen Enden. Ein stumpfes Ende (links/rechts = False) steckt in einem Nachbarteil und traegt keine
    Nieten; ist der Balken niedriger als 16 Einheiten, sitzt statt dreier Nieten eine auf der Achse der Spitze."""
    t = tief if tief is not None else h / 2
    p = [(x, y + h / 2)] if links else [(x, y + h), (x, y)]
    if links:
        p += [(x + t, y)]
    p += [(x + w - t, y), (x + w, y + h / 2), (x + w - t, y + h)] if rechts else [(x + w, y), (x + w, y + h)]
    if links:
        p += [(x + t, y + h)]
    spitzen = ([0] if links else []) + ([3] if rechts else [])
    if h < 16:
        f = Form(p, [(i, 0) for i in spitzen], range(9))
    elif links and rechts:
        f = Form(p)
    else:
        f = Form(p, [(4, 0), (0, 0), (1, 0)] if links else [(2, 0), (3, 0), (4, 0)] if rechts else [], [2])
    f.einseitig = links != rechts
    return f


def rechteck(x, y, w, h, ecke=0):
    e = ecke
    if not e:
        return Form([(x, y), (x + w, y), (x + w, y + h), (x, y + h)])
    return Form([(x + e, y), (x + w - e, y), (x + w, y + e), (x + w, y + h - e), (x + w - e, y + h), (x + e, y + h), (x, y + h - e), (x, y + e)],
                [(1, .5), (3, .5), (5, .5), (7, .5)])       # eine Niete mitten auf jeder gebrochenen Ecke


def raute(x, y, r, ry=None):
    ry = ry or r
    return Form([(x, y - ry), (x + r, y), (x, y + ry), (x - r, y)])


def schild(x, y, w, h):
    """Wappenschild; genietet an den Oberecken, am Ansatz der Rundung und an der Spitze."""
    return Form([(x, y + 4), (x + w * .5, y), (x + w, y + 4), (x + w, y + h * .55), (x + w * .86, y + h * .78), (x + w * .5, y + h),
                 (x + w * .14, y + h * .78), (x, y + h * .55)], [(0, 0), (2, 0), (3, 0), (5, 0), (7, 0)])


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
        self.nieten = []                  # jede gesetzte Niete: x, y, Durchmesser, Rahmen (fuer nieten_pruefen)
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
    def metall(self, punkte, dicke=3, reihe=SILBER, grund=GRUND, deck=.8, kante=True, nieten=True, dazu=()):
        """Rahmen als Relief: aussen dunkle Linie, dann Metall in festen Stufen (Licht oben links), innen Schattenlinie, darauf die
        Nieten nach der Setzregel. dazu: weitere Nietstellen einer Form, (Kante, Anteil), etwa unter den Strichen des Lebensbalkens.
        Gibt die Innenmaske (m, x0, y0) ohne die Knoten zurueck."""
        return self.metall_reihe([punkte], dicke, [reihe], grund, deck, kante, nieten, dazu)[0]

    def metall_reihe(self, formen, dicke=3, reihen=None, grund=GRUND, deck=.8, kante=True, nieten=True, dazu=()):
        """Mehrere Rahmen, die sich Pfosten teilen: erst alle Silberrahmen, dann die goldenen, dann eine Niete je Stoss."""
        reihen = reihen or [SILBER] * len(formen)
        innen = [None] * len(formen)
        nieten = nieten and dicke >= LEISTE
        d, c = self.nietmass(dicke)
        for i in sorted(range(len(formen)), key=lambda i: reihen[i] is GOLD):
            innen[i] = self._ring(formen[i], dicke, reihen[i], grund, deck, kante, 2 * c if nieten else 0)
        if not nieten:
            return innen
        ganz = [self.maske(f, 3) for f in formen]
        orte = []
        for i, (f, r) in enumerate(zip(formen, reihen)):
            f = f if isinstance(f, Form) else Form(f)
            alle = f.stellen() + (Form(f, dazu, range(len(dazu))).stellen() if dazu else [])
            for q, v, weg in alle:
                for mehr in (0, .5, 1, 1.5, 2):               # an schraegen Kanten weiter nach innen, bis nichts uebersteht
                    o = self._raster(f, np.array(q) * self.s + v * (c + mehr) * weg, d)
                    if self._frei(o, d, ganz[i:i + 1]):
                        break
                orte.append((o, r, i))
        stoss = []
        for o, r, i in orte:                                  # was sich beruehren wuerde, ist ein gemeinsamer Stoss
            for s in stoss:
                if s[3] != i and np.hypot(*(s[0] / s[1] - o)) < 2 * c:
                    s[0], s[1], s[2] = s[0] + o, s[1] + 1, GOLD if r is GOLD else s[2]
                    break
            else:
                stoss.append([o, 1, r, i])
        p = np.concatenate([np.array(f, float) for f in formen]) * self.s
        feld = np.concatenate([np.rint(p.min(0)), np.rint(p.max(0))])
        self.gruppe = getattr(self, "gruppe", 0) + 1
        for o, n, r, _ in stoss:
            o = o / n if n == 1 else self._raster(p / self.s, o / n, d)
            self._knoten(o, d, c, r, ganz, innen)
            self.nieten.append({"x": float(o[0]), "y": float(o[1]), "d": d, "gruppe": self.gruppe, "feld": feld,
                                "einseitig": any(getattr(f, "einseitig", False) for f in formen), "frei": self._frei(o, d, ganz)})
        return innen

    def _raster(self, form, o, d):
        """Nietmitte auf das Pixelraster; gerundet wird der Abstand zur Achse der Form, damit beide Seiten gleich weit weg sind."""
        p = np.array(form, float) * self.s
        achse = (np.rint(p.min(0)) + np.rint(p.max(0))) / 2
        rest = (d / 2 - achse) % 1                            # 0 oder .5
        w = o - achse
        a = np.sign(w) * (np.floor(np.abs(w) - rest + .35) + rest)
        return achse + np.where(np.abs(w) < .6, -rest, a)

    def nietmass(self, dicke):
        """(Durchmesser der Niete, Abstand der Mitte von der Aussenkante) in Fensterpunkten: eine Groesse je Rahmenstaerke."""
        d = max(3, int(round(NIETE * dicke * self.s)))
        saum = 2 if self.s > 1.5 else 1                       # dunkler Ring und (gross) ein Streifen Metall ringsum
        return d, max(d / 2 + saum, self.px(dicke) / 2)

    @staticmethod
    def _scheibe(o, r, m, x0, y0):
        gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
        dx, dy = gx + x0 + .5 - o[0], gy + y0 + .5 - o[1]
        return dx, dy, dx * dx + dy * dy <= r * r + .3

    def _frei(self, o, d, ganz):
        """Liegt die Niete samt dunklem Ring vollstaendig im Metall der Rahmen, zu denen sie gehoert?"""
        k = int(d) + 4
        X, Y = int(np.floor(o[0])) - k, int(np.floor(o[1])) - k
        drin = np.zeros((2 * k, 2 * k), bool)
        for m, x0, y0 in ganz:
            for j in range(2 * k):
                a, b = Y + j - y0, X - x0
                if 0 <= a < m.shape[0]:
                    i0, i1 = max(b, 0), min(b + 2 * k, m.shape[1])
                    if i1 > i0:
                        drin[j, i0 - b:i1 - b] |= m[a, i0:i1]
        s = self._scheibe(o, d / 2 + .5, drin, X, Y)[2]
        return bool(drin[s].all())

    def _knoten(self, o, d, c, reihe, ganz, innen):
        n = len(reihe) - 1
        for i, (m, x0, y0) in enumerate(ganz):                # Metall rund um die Niete, nur innerhalb der Aussenkante
            dx, dy, knoten = self._scheibe(o, c, m, x0, y0)
            _, _, saum = self._scheibe(o, c + 1, m, x0, y0)
            if not (saum & m).any():
                continue
            im = innen[i][0]
            self.setzen(saum & im & ~knoten, x0, y0, TINTE)
            licht = (-dx * .5 - dy * .87) / (np.hypot(dx, dy) + 1e-9)
            farbe = np.array(reihe)[np.clip(np.rint((.55 + .4 * licht) * n), 0, n).astype(int)]
            self.setzen(knoten & m, x0, y0, farbe)
            innen[i] = (im & ~saum, x0, y0)
        self._kuppe(o, d, reihe)

    def _kuppe(self, o, d, reihe):
        """Halbkugel mit dunklem Ring; Licht oben links."""
        r = d / 2
        k = int(d) + 3
        X, Y = int(np.floor(o[0])) - k, int(np.floor(o[1])) - k
        m = np.zeros((2 * k, 2 * k), bool)
        dx, dy, kern = self._scheibe(o, r - (.15 if d > 3 else .1), m, X, Y)
        p = np.pad(kern, 1)
        ring = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~kern
        nz = np.sqrt(np.clip(1 - (dx * dx + dy * dy) / (r * r), 0, 1))
        l = np.clip((-dx * .5 - dy * .6) / r + nz * .62 + .08, 0, 1)
        n = len(reihe) - 1
        self.setzen(ring, X, Y, [int(v * .45) for v in reihe[0]])
        self.setzen(kern, X, Y, np.array(reihe)[np.clip(np.rint(l * n), 1, n).astype(int)])

    def nieten_pruefen(self):
        """Gegenprobe der Setzregel: nichts ueber der Aussenkante, nichts am Bildrand angeschnitten, zu jeder Niete ein Gegenstueck
        links/rechts. Gibt die Liste der Verstoesse zurueck (leer = gut)."""
        fehler = []
        for n in self.nieten:
            wo = f"{n['x'] / self.s:.1f}, {n['y'] / self.s:.1f}"
            r = n["d"] / 2 + 1
            if not n["frei"]:
                fehler.append("Ueberstand bei " + wo)
            if min(n["x"], n["y"]) < r or n["x"] > self.W - r or n["y"] > self.H - r:
                fehler.append("am Bildrand angeschnitten bei " + wo)
            if not n.get("einseitig") and not any(q["gruppe"] == n["gruppe"] and abs(q["y"] - n["y"]) < .1 and
                                                  abs(q["x"] + n["x"] - n["feld"][0] - n["feld"][2]) <= 1.01 for q in self.nieten):
                fehler.append("ohne Gegenstueck bei " + wo)
        return fehler

    def _ring(self, punkte, dicke, reihe, grund, deck, kante, blech):
        """blech > 0: gebrochene Ecken (Nietstelle mitten auf der Kante) werden zu Eckblechen dieser Breite."""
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
        idx = np.clip(np.rint((.5 + .5 * woelb) * stufen + .12), 0, stufen).astype(int)
        if d <= 2:
            idx = np.clip(np.rint((.55 + .45 * licht) * stufen), 0, stufen).astype(int)
        if blech and isinstance(punkte, Form):
            gy, gx = np.mgrid[0:m.shape[0], 0:m.shape[1]]
            for i, a in punkte.nahte:
                if a == 0:
                    continue
                (ax, ay), (bx, by) = np.array(punkte[i]) * self.s, np.array(punkte[(i + 1) % len(punkte)]) * self.s
                nx, ny = ay - by, bx - ax                  # nach innen, die Punkte laufen im Uhrzeigersinn
                nx, ny = nx / np.hypot(nx, ny), ny / np.hypot(nx, ny)
                weit = (gx + x0 + .5 - ax) * nx + (gy + y0 + .5 - ay) * ny
                platte = innen & (weit <= blech)
                h = nx * .5 + ny * .87
                rand = platte & (weit > blech - max(1.5, d * .3))
                idx[platte] = round((.5 + .1 * h) * stufen)
                idx[rand] = int(np.clip(round((.5 - .4 * h) * stufen), 0, stufen))
                innen = innen & ~platte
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
            self.metall(p, dicke / 2, reihe, grund=reihe[2], deck=1, nieten=False)

    def edelstein(self, x, y, r, farbe, fassung=GOLD):
        self.metall(raute(x, y, r), max(1, r * .28), fassung, grund=farbe, deck=1, nieten=False)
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
