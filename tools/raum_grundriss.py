"""Zeichnet Draufsichten von Raumvorlagen mit Masszahlen aus tools/raum_messen.py, dazu einen Bogen mit allen.

Aufruf (Blender dient nur als Python mit numpy und Schrift, es wird nichts gerendert):
  blender --background --python tools/raum_grundriss.py -- <ausgabeordner> <vorlage.txt> [weitere ...]
          [--balance assets/balance.json] [--zone 3x2] [--fotos <ordner>] [--bogen <datei.png>]

Je Vorlage entsteht <name>-draufsicht.png. Mit --bogen kommen alle Vorlagen im selben Massstab nebeneinander, darunter
das Foto <name>-eingang.png aus --fotos. Titel, Satz und Gewoelbefelder stehen in <name>.plan.json neben der Vorlage.
Das Sichtfeld gehoert zur ersten Tuer in Leserichtung, derselben, aus der das Spiel mit --photo entrance fotografiert.
"""
import math
import os
import sys
import tempfile

import blf
import bpy
import imbuf
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import raum_messen as rm  # noqa: E402

SCHRIFT = "C:/Windows/Fonts/georgia.ttf"
SCHRIFT_FETT = "C:/Windows/Fonts/georgiab.ttf"
GRUND, MAUER, KANTE = (16, 11, 20), (112, 98, 108), (176, 160, 168)
BODEN, BODEN_SICHT, BODEN_FERN = (38, 34, 40), (84, 74, 88), (56, 49, 60)
LINIE, RIPPE = (52, 46, 55), (74, 66, 78)
TEXT, TEXT_LEISE = (232, 226, 230), (172, 162, 170)
ZONE, WEG, FREI = (120, 170, 214), (226, 230, 238), (150, 206, 160)
GEFAHR, BEUTE = (226, 62, 58), (238, 190, 76)


class Blatt:
    def __init__(self, b, h, grund=GRUND):
        self.p = np.empty((h, b, 3), np.float32)
        self.p[:] = grund

    def misch(self, maske, x0, y0, farbe, deckung=1.0):
        h, b = maske.shape
        H, B = self.p.shape[:2]
        ax, ay, ex, ey = max(x0, 0), max(y0, 0), min(x0 + b, B), min(y0 + h, H)
        if ex <= ax or ey <= ay:
            return
        m = maske[ay - y0:ey - y0, ax - x0:ex - x0, None] * deckung
        self.p[ay:ey, ax:ex] = self.p[ay:ey, ax:ex] * (1 - m) + np.array(farbe, np.float32) * m

    def _gitter(self, x0, y0, x1, y1):
        ax, ay = int(math.floor(x0)) - 2, int(math.floor(y0)) - 2
        X, Y = np.meshgrid(np.arange(ax, int(math.ceil(x1)) + 2) + 0.5, np.arange(ay, int(math.ceil(y1)) + 2) + 0.5)
        return ax, ay, X, Y

    def rechteck(self, x0, y0, x1, y1, farbe, deckung=1.0):
        ax, ay, X, Y = self._gitter(x0, y0, x1, y1)
        m = np.clip(np.minimum(X - x0, x1 - X) + 0.5, 0, 1) * np.clip(np.minimum(Y - y0, y1 - Y) + 0.5, 0, 1)
        self.misch(m, ax, ay, farbe, deckung)

    def linie(self, a, b, dicke, farbe, deckung=1.0):
        r = dicke / 2
        ax, ay, X, Y = self._gitter(min(a[0], b[0]) - r, min(a[1], b[1]) - r, max(a[0], b[0]) + r, max(a[1], b[1]) + r)
        dx, dy = b[0] - a[0], b[1] - a[1]
        t = np.clip(((X - a[0]) * dx + (Y - a[1]) * dy) / max(dx * dx + dy * dy, 1e-9), 0, 1)
        self.misch(np.clip(r - np.hypot(X - a[0] - t * dx, Y - a[1] - t * dy) + 0.5, 0, 1), ax, ay, farbe, deckung)

    def strichzug(self, punkte, dicke, farbe, strich=None, luecke=0, deckung=1.0):
        """Linienzug, wahlweise gestrichelt; die Striche laufen ueber die Ecken weiter."""
        lauf = 0.0
        for a, b in zip(punkte, punkte[1:]):
            l = math.dist(a, b)
            if strich is None:
                self.linie(a, b, dicke, farbe, deckung)
                continue
            s = 0.0
            while s < l:
                phase = (lauf + s) % (strich + luecke)
                e = min(l, s + (strich - phase if phase < strich else strich + luecke - phase) + 1e-6)
                if phase < strich:
                    self.linie(*[(a[0] + (b[0] - a[0]) * k / l, a[1] + (b[1] - a[1]) * k / l) for k in (s, e)], dicke, farbe, deckung)
                s = e
            lauf += l

    def rahmen(self, x0, y0, x1, y1, dicke, farbe, strich=None, luecke=0):
        self.strichzug([(x0, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y0)], dicke, farbe, strich, luecke)

    def kreis(self, x, y, r, farbe):
        ax, ay, X, Y = self._gitter(x - r, y - r, x + r, y + r)
        self.misch(np.clip(r - np.hypot(X - x, Y - y) + 0.5, 0, 1), ax, ay, farbe)

    def vieleck(self, ecken, farbe):
        xs, ys = [e[0] for e in ecken], [e[1] for e in ecken]
        summe, ax, ay = 0, 0, 0
        for ox, oy in ((-0.25, -0.25), (0.25, -0.25), (-0.25, 0.25), (0.25, 0.25)):
            ax, ay, X, Y = self._gitter(min(xs), min(ys), max(xs), max(ys))
            summe = summe + innen(ecken, X + ox, Y + oy)
        self.misch(summe.astype(np.float32) / 4, ax, ay, farbe)

    def text(self, x, y, s, groesse, farbe=TEXT, fett=False, mittig=False):
        m, grundlinie, rand, breite = textmaske(s, groesse, fett)
        self.misch(m, int(round(x - rand - (breite / 2 if mittig else 0))), int(round(y - grundlinie)), farbe)
        return breite

    def umbruch(self, x, y, s, groesse, breite, farbe=TEXT, zeile=1.35):
        akt = ""
        for wort in s.split():
            neu = (akt + " " + wort).strip()
            if akt and textmaske(neu, groesse, False)[3] > breite:
                self.text(x, y, akt, groesse, farbe)
                y, akt = y + groesse * zeile, wort
            else:
                akt = neu
        self.text(x, y, akt, groesse, farbe)
        return y + groesse * zeile

    def bild(self, a, x, y):
        self.p[y:y + a.shape[0], x:x + a.shape[1]] = a

    def sichern(self, pfad):
        h, b = self.p.shape[:2]
        a = np.ones((h, b, 4), np.float32)
        a[..., :3] = np.round(np.clip(self.p, 0, 255)) / 255
        im = bpy.data.images.new("blatt", b, h, alpha=False)
        im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(a[::-1].ravel())
        im.filepath_raw, im.file_format = os.path.abspath(pfad), "PNG"
        im.save()
        bpy.data.images.remove(im)
        print("geschrieben:", pfad)


def innen(ecken, X, Y):
    m = np.zeros(X.shape, bool)
    for (x0, y0), (x1, y1) in zip(ecken, ecken[1:] + ecken[:1]):
        if y0 != y1:
            m ^= ((y0 > Y) != (y1 > Y)) & (X < (x1 - x0) * (Y - y0) / (y1 - y0) + x0)
    return m


_schriften, _masken = {}, {}


def textmaske(s, groesse, fett):
    k = (s, groesse, fett)
    if k not in _masken:
        pfad = SCHRIFT_FETT if fett else SCHRIFT
        f = _schriften.setdefault(pfad, None) if pfad in _schriften else _schriften.setdefault(pfad, blf.load(pfad))
        blf.size(f, groesse)
        w = blf.dimensions(f, s)[0]
        rand, tief = int(groesse * 0.35) + 2, int(groesse * 0.4)
        B, H = int(math.ceil(w)) + 2 * rand, int(math.ceil(groesse * 1.5)) + 2 * rand
        ib = imbuf.new((B, H))
        blf.color(f, 1, 1, 1, 1)
        blf.position(f, rand, rand + tief, 0)
        with blf.bind_imbuf(f, ib):
            blf.draw_buffer(f, s)
        tmp = os.path.join(tempfile.gettempdir(), "raum_grundriss_text.png")
        ib.filepath = tmp
        imbuf.write(ib)
        _masken[k] = (lade(tmp)[..., 3] / 255, H - (rand + tief), rand, w)
    return _masken[k]


def lade(pfad):
    im = bpy.data.images.load(os.path.abspath(pfad))
    im.colorspace_settings.name = "Non-Color"
    b, h = im.size
    a = np.empty(b * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    return a.reshape(h, b, 4)[::-1].copy() * 255


def verkleinert(a, b, h):
    """Flaechenmittel ueber ganzzahlige Stuetzstellen, reicht fuer Fotos auf dem Bogen."""
    n = 4
    iy = ((np.arange(h * n) + 0.5) * a.shape[0] / (h * n)).astype(int)
    ix = ((np.arange(b * n) + 0.5) * a.shape[1] / (b * n)).astype(int)
    return a[iy][:, ix].reshape(h, n, b, n, 3).mean((1, 3))


def geist(s, x, y, m):
    """Zeichen fuer Fledermaus: Dreieck auf der Spitze."""
    s.vieleck([(x - m, y - m * 0.75), (x + m, y - m * 0.75), (x, y + m)], GEFAHR)


def grundriss(s, raum, m, ox, oy, px, klein=False):
    """px = Pixel je Meter; ox, oy = linke obere Ecke des Rasters."""
    P = lambda p: (ox + p[0] * px, oy + p[1] * px)
    Z = rm.ZELLE
    fein = max(1.0, px / 26)
    s.rechteck(*P((0, 0)), *P((raum.b * Z, raum.t * Z)), MAUER)
    for x, z in raum.frei:
        s.rechteck(*P((x * Z, z * Z)), *P(((x + 1) * Z, (z + 1) * Z)), BODEN)
    # Sichtfeld der ersten Tuer: hell bis zum Ende des Nebels, dahinter schwaecher
    auge, viel = raum.sicht_ab(raum.tueren[0])
    for reich, farbe in ((999, BODEN_FERN), (rm.NEBEL_ENDE, BODEN_SICHT)):
        ecken = [auge]
        for q in viel:
            d = math.dist(auge, q)
            k = min(1, reich / d)
            ecken.append((auge[0] + (q[0] - auge[0]) * k, auge[1] + (q[1] - auge[1]) * k))
        s.vieleck([P(q) for q in ecken], farbe)
    # Mauern wieder darueber: der Strahl endet bis zu 5 cm in der Wand
    for z in range(raum.t):
        for x in range(raum.b):
            if (x, z) not in raum.frei:
                s.rechteck(*P((x * Z, z * Z)), *P(((x + 1) * Z, (z + 1) * Z)), MAUER)
    for x, z in raum.frei:
        if (x + 1, z) in raum.frei:
            s.linie(P(((x + 1) * Z, z * Z)), P(((x + 1) * Z, (z + 1) * Z)), 1, LINIE, 0.8)
        if (x, z + 1) in raum.frei:
            s.linie(P((x * Z, (z + 1) * Z)), P(((x + 1) * Z, (z + 1) * Z)), 1, LINIE, 0.8)
    if raum.felder and not klein:
        for x, z, b, t in raum.felder:
            for a, c in (((x, z), (x + b, z + t)), ((x + b, z), (x, z + t))):
                s.strichzug([P((a[0] * Z, a[1] * Z)), P((c[0] * Z, c[1] * Z))], 1.4, RIPPE, 2, 7)
    for x, z in raum.frei:
        for dx, dz, a, b in ((-1, 0, (0, 0), (0, 1)), (1, 0, (1, 0), (1, 1)), (0, -1, (0, 0), (1, 0)), (0, 1, (0, 1), (1, 1))):
            if (x + dx, z + dz) not in raum.frei:
                s.linie(P(((x + a[0]) * Z, (z + a[1]) * Z)), P(((x + b[0]) * Z, (z + b[1]) * Z)), 2 * fein, KANTE)
    # Eingangszonen und Tueren
    for i, t in enumerate(raum.tueren):
        x0, z0, x1, z1 = raum.zonen_rechteck(t)
        a, c = P((x0, z0)), P((x1, z1))
        weite, lauf = 9 * fein, a[0] - (c[1] - a[1])
        while lauf < c[0]:
            u0, u1 = max(lauf, a[0]), min(lauf + c[1] - a[1], c[0])
            s.linie((u0, a[1] + u0 - lauf), (u1, a[1] + u1 - lauf), 1, ZONE, 0.45)
            lauf += weite
        s.rahmen(a[0], a[1], c[0], c[1], 2 * fein, ZONE)
        (x, z), _ = t
        s.rechteck(*P((x * Z, z * Z)), *P(((x + 1) * Z, (z + 1) * Z)), ZONE)
        mx, my = P(rm.mitte((x, z)))
        g = max(15, int(px * 0.95))
        s.text(mx, my + g * 0.36, f"T{i + 1}", g, GRUND, True, True)
    if m["frei6x6"]:
        x, z = m["frei6x6"]
        s.rahmen(*P((x * Z + 0.12, z * Z + 0.12)), *P(((x + 3) * Z - 0.12, (z + 3) * Z - 0.12)), 2.5 * fein, FREI, 9 * fein, 6 * fein)
    # Rundwege: 0,9 m vor der Mauer gezeichnet, gerechnet einen Koerperradius davor
    for r in m["rundwege"]:
        if r["laenge"]:
            h = r["huelle"]
            zug = []
            for i, e in enumerate(h):
                v, n = h[i - 1], h[(i + 1) % len(h)]
                w0 = math.atan2(-(e[0] - v[0]), e[1] - v[1])
                w1 = math.atan2(-(n[0] - e[0]), n[1] - e[1])
                while w1 < w0:
                    w1 += 2 * math.pi
                for k in range(7):
                    w = w0 + (w1 - w0) * k / 6
                    zug.append(P((e[0] + math.cos(w) * 0.9, e[1] + math.sin(w) * 0.9)))
            zug.append(zug[0])
            s.strichzug(zug, 3 * fein, WEG, 14 * fein, 8 * fein)
    r = 0.36 * px
    for art, c in [("G", c) for c in raum.punkte["G"]] + [("B", c) for c in raum.punkte["B"]]:
        x, y = P(rm.mitte(c))
        if art == "G":
            s.kreis(x, y, r + 1.5 * fein, GRUND)
            s.kreis(x, y, r, GEFAHR)
        else:
            geist(s, x, y, r * 1.35)
    for c in raum.punkte["C"]:
        x, y = P(rm.mitte(c))
        s.rechteck(x - r * 1.5, y - r * 1.2, x + r * 1.5, y + r * 1.2, GRUND)
        s.rechteck(x - r * 1.3, y - r, x + r * 1.3, y + r, BEUTE)


def massstab(s, x, y, px):
    for i in range(5):
        s.rechteck(x + i * 2 * px, y, x + (i + 1) * 2 * px, y + 8, TEXT if i % 2 == 0 else MAUER)
    for i in (0, 5):
        s.text(x + i * 2 * px, y + 30, f"{i * 2} m", 18, TEXT_LEISE, mittig=True)


def legende(s, x, y):
    zeilen = [("tuer", "Türplatz (T1 = Fotostandpunkt)"), ("zone", "Eingangszone 6 × 4 m, ohne Gegner"), ("sicht", "von T1 aus zu sehen (Nebel bis 18 m)"),
              ("fern", "Sichtlinie frei, aber im Nebel"), ("weg", "Rundweg"), ("frei", "freie Fläche 6 × 6 m"),
              ("g", "Gegnerpunkt am Boden"), ("b", "Gegnerpunkt Fledermaus"), ("c", "Kistenplatz"), ("rippe", "Gewölbefeld, Ecken auf Mauerwerk")]
    for art, t in zeilen:
        m = y - 6
        if art == "tuer":
            s.rechteck(x, m - 10, x + 34, m + 10, ZONE)
        elif art == "zone":
            for k in range(4):
                s.linie((x + k * 9, m - 9), (x + k * 9 + 8, m + 9), 1, ZONE, 0.6)
            s.rahmen(x, m - 10, x + 34, m + 10, 2, ZONE)
        elif art in ("sicht", "fern"):
            s.rechteck(x, m - 10, x + 34, m + 10, BODEN_SICHT if art == "sicht" else BODEN_FERN)
        elif art == "weg":
            s.strichzug([(x, m), (x + 34, m)], 3, WEG, 12, 8)
        elif art == "frei":
            s.rahmen(x + 1, m - 10, x + 33, m + 10, 2.5, FREI, 8, 5)
        elif art == "g":
            s.kreis(x + 17, m, 9, GEFAHR)
        elif art == "b":
            geist(s, x + 17, m, 12)
        elif art == "c":
            s.rechteck(x + 5, m - 8, x + 29, m + 8, BEUTE)
        else:
            s.strichzug([(x, m - 10), (x + 34, m + 10)], 1.6, KANTE, 2, 5)
            s.strichzug([(x + 34, m - 10), (x, m + 10)], 1.6, KANTE, 2, 5)
        s.text(x + 48, y, t, 18, TEXT)
        y += 31
    return y


def komma(v, n=1):
    return f"{v:.{n}f}".replace(".", ",")


def fakten(m):
    rund = [r for r in m["rundwege"] if r["laenge"]]
    gut = [t["gut_G"] + t["gut_B"] for t in m["tueren"]]
    return [("Bodenfläche", f"{m['flaeche']} m²"),
            ("Engste Stelle", f"{komma(m['engste'], 0)} m"),
            ("Rundweg", " / ".join(komma(r["laenge"], 0) for r in rund) + " m"),
            ("Spieler / Ghul", " · ".join(f"{komma(r['spieler'])} / {komma(r['ghul'])} s" for r in rund)),
            ("Längste Sichtlinie", f"{komma(m['sicht'][0], 0)} m"),
            ("Gültige Gegnerpunkte je Tür", f"{min(gut)} bis {max(gut)}" if min(gut) < max(gut) else f"{gut[0]}")]


def blatt(raum, m, pfad):
    px, rand = 30, 56
    B, H = rand * 2 + 36 * px + 470, max(130 + raum.t * 2 * px + 90, 980)
    s = Blatt(B, H)
    s.text(rand, 58, raum.plan.get("titel", raum.name), 34, TEXT, True)
    s.text(rand, 98, raum.plan.get("satz", ""), 21, TEXT_LEISE)
    grundriss(s, raum, m, rand, 130, px)
    massstab(s, rand + 4, 130 + raum.t * 2 * px + 28, px)
    x = rand + 36 * px + 40
    y = legende(s, x, 160)
    y += 26
    for name, wert in fakten(m):
        s.text(x, y, name, 17, TEXT_LEISE)
        s.text(x, y + 27, wert, 23, TEXT)
        y += 66
    s.sichern(pfad)


def bogen(raeume, werte, fotos, pfad):
    px, spalte, rand = 15, 560, 40
    B = rand * 2 + len(raeume) * spalte + (len(raeume) - 1) * 30
    s = Blatt(B, 1330)
    for i, (raum, m) in enumerate(zip(raeume, werte)):
        x = rand + i * (spalte + 30)
        s.text(x, 56, raum.plan.get("titel", raum.name), 25, TEXT, True)
        s.umbruch(x, 90, raum.plan.get("satz", ""), 18, spalte, TEXT_LEISE)
        grundriss(s, raum, m, x + (spalte - raum.b * 2 * px) // 2, 140 + (480 - raum.t * 2 * px) // 2, px, True)
        foto = os.path.join(fotos or "", raum.name + "-eingang.png")
        if fotos and os.path.exists(foto):
            s.bild(verkleinert(lade(foto)[..., :3], spalte, spalte * 480 // 854), x, 650)
        y = 1004
        for name, wert in fakten(m):
            s.text(x, y, name, 18, TEXT_LEISE)
            s.text(x + 250, y, wert, 18, TEXT)
            y += 29
    x, y = rand, 1240
    massstab(s, x + 4, y, px)
    x += 230
    for art, t in (("t", "Türplatz und Eingangszone"), ("w", "Rundweg"), ("f", "6 × 6 m frei"), ("g", "Gegner am Boden"), ("b", "Fledermaus"), ("c", "Kiste"), ("s", "Sicht ab T1, hell bis zum Nebel")):
        if art == "t":
            s.rechteck(x, y - 4, x + 30, y + 14, ZONE)
        elif art == "w":
            s.strichzug([(x, y + 5), (x + 30, y + 5)], 3, WEG, 11, 8)
        elif art == "f":
            s.rahmen(x + 1, y - 4, x + 29, y + 14, 2, FREI, 7, 4)
        elif art == "g":
            s.kreis(x + 18, y + 5, 8, GEFAHR)
        elif art == "b":
            geist(s, x + 18, y + 5, 10)
        elif art == "c":
            s.rechteck(x + 8, y - 2, x + 30, y + 12, BEUTE)
        else:
            s.rechteck(x, y - 4, x + 30, y + 14, BODEN_SICHT)
        x += 40 + s.text(x + 40, y + 11, t, 18, TEXT) + 34
    s.sichern(pfad)


def main(argv):
    aus, pfade, balance, zone, fotos, bogenpfad = None, [], "assets/balance.json", (3, 2), None, None
    it = iter(argv)
    for a in it:
        if a == "--balance":
            balance = next(it)
        elif a == "--zone":
            zone = tuple(int(v) for v in next(it).split("x"))
        elif a == "--fotos":
            fotos = next(it)
        elif a == "--bogen":
            bogenpfad = next(it)
        elif aus is None:
            aus = a
        else:
            pfade.append(a)
    if aus is None or not pfade:
        raise SystemExit(__doc__)
    os.makedirs(aus, exist_ok=True)
    b = rm.lade_balance(balance)
    raeume = [rm.Raum(p, zone) for p in pfade]
    werte = [rm.messen(r, b) for r in raeume]
    for r, m in zip(raeume, werte):
        blatt(r, m, os.path.join(aus, r.name + "-draufsicht.png"))
    if bogenpfad:
        bogen(raeume, werte, fotos, bogenpfad)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
