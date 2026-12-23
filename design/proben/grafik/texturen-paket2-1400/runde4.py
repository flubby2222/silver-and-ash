"""Probe #1400, Runde 4: Akzente ueber mehrere Kacheln, damit man sie aus 10 m erkennt.

Aufruf (nur numpy, z. B. mit Blenders Python; aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -B design/proben/grafik/texturen-paket2-1400/runde4.py [Ausgabeordner]

Schreibt nach texturen/ (64 px/m, nur Reihe Stein); Grundkacheln, Pilaster und Schwelle bleiben die aus Runde 3:
    catacomb_wall_f_arch_2x2     128 x 128  zugemauerter Durchgang
    catacomb_wall_f_sinter_1x2    64 x 128  Kalkfahne unter einer undichten Fuge (ersetzt das Moos)
    catacomb_wall_f_salt_2x1     128 x 64   Salzausbluehung am Wandfuss (ersetzt das Moos)
    catacomb_floor_i_bones_2x2   128 x 128  verstreute Gebeine in eingebrochenem Pflaster
    catacomb_floor_i_grave_1x2    64 x 128  Grabplatte, zur Seite geschoben
Ein Akzent ist die gekachelte Grundkachel mit dem Motiv darauf. Sein Rand (2 Pixel) bleibt Pixel fuer Pixel die
Grundkachel, bei Waenden ausser unten; das wird beim Lauf geprueft. Zwei Laeufe ergeben bitgleiche Dateien.

Urteil des Menschen (22.12.2026, "Texturen uebernehmen"): Durchgang, Grabplatte und Gebeine sind angenommen, die
Gebeine nur dort, wo man nah vorbeilaeuft. Kalkfahne (sinter) und Salzausbluehung (salz) sind NICHT angenommen; sie
bleiben hier als Option, ihre Kacheln liegen nicht im Repository.
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import runde3  # noqa: E402  (setzt auch die Pfade zu tools/textures)
import texturen as t  # noqa: E402
from stufen import entflecken, reihe, speichern, versatz  # noqa: E402


class Blatt:
    """Ein Akzent in Arbeit: F sind die Stufen (Zeile 0 oben), grund die gekachelte Grundkachel darunter."""

    def __init__(self, grundname, nx, ny, wand):
        self.grund = np.tile(runde3.basis(grundname), (ny, nx))
        self.F = self.grund.astype(float)
        self.H, self.W = self.grund.shape
        self.Y, self.X = np.mgrid[0:self.H, 0:self.W]
        self.x, self.y = self.X + 0.5, self.Y + 0.5
        self.wand = wand
        self.fest = np.zeros((self.H, self.W), bool)                 # duenne Formen, die entflecken() nicht anruehrt

    def leer(self):
        return np.zeros((self.H, self.W), bool)

    def rauschen(self, zelle, seed):
        """Wertrauschen 0..1 mit Zellen von 'zelle' Pixeln (ohne Umlauf, der Akzent kachelt nicht)."""
        g = np.random.default_rng(seed).random((self.H // zelle + 2, self.W // zelle + 2))
        ty, tx = self.y / zelle, self.x / zelle
        y0, x0 = ty.astype(int), tx.astype(int)
        fy, fx = ty - y0, tx - x0
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        return ((g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx) * (1 - fy)
                + (g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx) * fy)

    def scheibe(self, cx, cy, rx, ry, zacke=0.0):
        return np.hypot((self.x - cx) / rx, (self.y - cy) / ry) + zacke < 1.0

    def strich(self, punkte, r):
        """Alle Pixel, die hoechstens r vom Streckenzug entfernt sind."""
        m = self.leer()
        for (xa, ya), (xb, yb) in zip(punkte[:-1], punkte[1:]):
            dx, dy = xb - xa, yb - ya
            s = np.clip(((self.x - xa) * dx + (self.y - ya) * dy) / max(dx * dx + dy * dy, 1e-9), 0, 1)
            m |= np.hypot(self.x - xa - s * dx, self.y - ya - s * dy) <= r
        return m

    def steine(self, weit, hoch, seed, spiel=0.8):
        """Unregelmaessiges Mauerwerk: (Nummer je Pixel, Maske der Fugen)."""
        rng = np.random.default_rng(seed)
        punkte = [((i + 0.5 * (j % 2) + rng.uniform(-spiel, spiel) / 2) * weit,
                   (j + 0.5 + rng.uniform(-spiel, spiel) / 3) * hoch)
                  for j in range(-1, self.H // hoch + 2) for i in range(-1, self.W // weit + 2)]
        d = np.array([np.hypot((self.x - px) * hoch / weit, self.y - py) for px, py in punkte])
        s = np.sort(d, axis=0)
        return d.argmin(0), (s[1] - s[0]) < 2.0

    def hebe(self, m, ton, licht=1.4, schatten=2.0, wurf=(2, 1)):
        """Eine Form, die auf der Flaeche liegt: helle Oberkante, dunkle Unterkante, Schlagschatten."""
        ziel = self.leer()
        for k in range(1, wurf[0] + 1):
            ziel |= versatz(m, -k, -min(k, wurf[1]))
        self.F = np.where(ziel & ~m, self.F - schatten, self.F)
        self.F = np.where(m, ton, self.F)
        self.F = np.where(m & ~versatz(m, -1, 0), np.asarray(ton) + licht, self.F)
        self.F = np.where(m & ~versatz(m, 1, 0), np.asarray(ton) - licht * 1.4, self.F)
        self.fest |= m

    def fertig(self):
        gleich = np.abs(self.F - self.grund) < 1e-9
        s = entflecken(np.clip(np.floor(self.F + 0.5), 1, 14).astype(int), gleich | self.fest)
        s = np.where(gleich, self.grund, s)
        rand = (self.X < 2) | (self.X >= self.W - 2) | (self.Y < 2)
        if not self.wand:
            rand |= self.Y >= self.H - 2
        s = np.where(rand, self.grund, s)
        assert (s[rand] == self.grund[rand]).all()
        return s


# --- Zugemauerter Durchgang -----------------------------------------------------------------------------------------

def durchgang():
    """Rundbogen mit neun Keilsteinen, Kaempfern, Gewaenden im Verband und Schwelle; die Oeffnung liegt tief im
    Schatten und ist mit kleinem, krummem Bruchstein zugesetzt."""
    b = Blatt("catacomb_wall_f", 2, 2, wand=True)
    cx, kaempfer, ri, ra = 64.0, 56.0, 38.0, 52.0
    x, y = b.x, b.y
    rund = np.hypot(x - cx, y - kaempfer)

    def form(r):
        return ((y <= kaempfer) & (rund < r)) | ((y > kaempfer) & (np.abs(x - cx) < r))

    innen = form(ri)
    winkel = np.degrees(np.arctan2(kaempfer - y, x - cx))
    keil = np.clip(((winkel + 1e-6) // 20).astype(int), 0, 8)
    lage = ((b.Y + 1) % b.H) // 16                                           # Gewaende auf dem 0,25-m-Raster
    breit = ra + np.where(lage % 2 == 0, 5.0, 0.0)                           # jeder zweite Stein bindet ein
    bogen = (y <= kaempfer) & (rund < ra + np.where(keil == 4, 2.0, 0.0))    # Schlussstein steht vor
    gewaende = (y > kaempfer) & (np.abs(x - cx) < breit)
    rahmen = (bogen | gewaende) & ~innen
    aussen = rahmen | innen
    nr = np.where(y <= kaempfer, keil, 10 + lage * 2 + (x > cx))
    rng = np.random.default_rng(4101)
    ton = 12.4 + np.where(keil == 4, 0.6, 0) * (y <= kaempfer) + rng.uniform(-0.6, 0.6, 40)[nr]
    ton = np.where(b.rauschen(5, 4102) > 0.7, ton - 0.9, ton)                # verwittert
    ton = np.where(rahmen & ~versatz(aussen, -2, 0), ton + 1.2, ton)
    ton = np.where(rahmen & (versatz(innen, 2, 0) | versatz(innen, 0, 2) | versatz(innen, 0, -2)), ton - 2.2, ton)
    fuge = rahmen & ((versatz(nr, 0, 1) != nr) & versatz(rahmen, 0, 1) | (versatz(nr, 1, 0) != nr) & versatz(rahmen, 1, 0))
    umriss = rahmen & (~versatz(aussen, -1, 0) | ~versatz(aussen, 0, -1) | ~versatz(aussen, 0, 1))
    ton = np.where(fuge | umriss, 5.5, ton)
    b.F = np.where(~aussen & (versatz(aussen, -2, 0) | versatz(aussen, -3, -2)), b.F - 2.2, b.F)
    b.F = np.where(rahmen, ton, b.F)
    b.fest |= fuge | umriss

    # Fuellung: kleiner Bruchstein, dunkler als die Mauer, mit breiten Fugen
    welche, mortel = b.steine(17, 11, 4103)
    fuellung = 8.0 + rng.uniform(-1.3, 1.4, welche.max() + 1)[welche]
    fuellung = np.where(~mortel & versatz(mortel, -1, 0), fuellung + 1.8, fuellung)
    fuellung = np.where(~mortel & versatz(mortel, 1, 0), fuellung - 1.4, fuellung)
    fuellung = np.where(mortel, 5.0, fuellung)
    # tiefe Laibung: Schatten links und oben, schmal rechts
    for schritt, stufe in ((8, 4.6), (6, 2.6)):
        fuellung = np.where(innen & (~versatz(innen, 0, -schritt) | ~versatz(innen, -schritt - 1, 0)), stufe, fuellung)
    fuellung = np.where(innen & ~versatz(innen, 0, 3), 4.5, fuellung)
    b.F = np.where(innen, fuellung, b.F)

    loch = (b.scheibe(74, 66, 10, 7, (b.rauschen(4, 4104) - 0.5) * 0.7) | b.scheibe(68, 70, 6, 5)) & innen
    b.F = np.where(~loch & innen & versatz(loch, -1, 0), 12.0, b.F)
    b.F = np.where(~loch & innen & versatz(loch, -2, 0), 10.5, b.F)
    b.F = np.where(~loch & innen & (versatz(loch, 1, 0) | versatz(loch, 2, 0)), 4.0, b.F)
    b.F = np.where(loch, 1.2, b.F)
    b.fest |= loch

    # Kaempfersteine und Schwelle stehen vor
    for x0, x1 in ((cx - ra - 3, cx - ri + 3), (cx + ri - 3, cx + ra + 3)):
        stein = (x >= x0) & (x < x1) & (y >= kaempfer - 3) & (y < kaempfer + 5)
        b.hebe(stein, 12.8, licht=1.2, schatten=2.6, wurf=(3, 1))
    schwelle = (np.abs(x - cx) < ri + 3) & (b.Y >= 119)
    b.hebe(schwelle, 11.2, licht=2.0, schatten=0.0)
    b.F = np.where(schwelle & (b.Y >= 125), b.F - 2.6, b.F)
    b.F = np.where(schwelle & np.isin(b.X, (49, 50, 81, 82)) & (b.Y > 120), 6.0, b.F)
    for cxs, cys, rx, ry in ((40, 117, 8, 5), (51, 119, 4, 3), (94, 121, 6, 4)):   # herausgefallene Steine
        stein = b.scheibe(cxs, cys, rx, ry, (b.rauschen(4, 4105) - 0.5) * 0.5)
        b.hebe(stein, 9.6, licht=2.4, schatten=3.0, wurf=(3, 2))
    return b.fertig()


# --- Kalkfahne ------------------------------------------------------------------------------------------------------

def sinter():
    """Wo die Decke leckt, hat das Wasser Kalk ueber die Mauer gezogen: eine flache, helle Fahne, durch die die
    Fugen noch scheinen, darin wenige dicke Rinnen, unten eine Kruste. Flach - also ohne Schlagschatten und mit
    Punktmuster am Rand."""
    b = Blatt("catacomb_wall_f", 1, 2, wand=True)
    x, y = b.x, b.y
    wackel = (b.rauschen(13, 4201) - 0.5) * 5
    faser = (b.rauschen(5, 4202) - 0.5) * 6                                  # senkrecht ausgefranster Rand
    faser = faser[(b.Y // 12) * 3 % b.H, b.X] + (b.rauschen(3, 4203) - 0.5) * 3
    tiefe = np.full((b.H, b.W), -99.0)                                       # > 0: in einer der drei Zungen
    for xo, xu, ende, oben, mittel in ((24, 17, 86, 12.0, 9.0), (34, 34, 140, 13.0, 9.5), (43, 49, 58, 11.0, 7.0)):
        mitte = np.interp(y, (9, 34, ende), (xo + (32 - xo) * 0.6, xo, xu)) + wackel
        halb = np.interp(y, (9, 24, ende - 12, ende), (oben * 0.6, oben, mittel, 1.0))
        tiefe = np.maximum(tiefe, np.where(y <= ende, halb + faser - np.abs(x - mitte), -99.0))
    punkte = (b.X + b.Y) % 2 == 0
    fahne = (y >= 9) & (tiefe > 0)
    saum = (y >= 9) & (tiefe > -3) & ~fahne & punkte
    kern = fahne & (tiefe > 6)
    nass = (y >= 9) & (tiefe > -9 + (b.rauschen(6, 4210) - 0.5) * 8) & ~fahne                  # nasser Stein ringsum
    b.F = np.where(nass & (tiefe > -5) | nass & punkte, b.F - 2.6, b.F)
    b.F = np.where(fahne | saum, b.F + 2.0, b.F)
    b.F = np.where(kern & (b.rauschen(9, 4211) > 0.55), b.F + 1.0, b.F)
    lippe = (y >= 9) & (y < 16 + (b.rauschen(6, 4204) - 0.5) * 9) & (np.abs(x - 32 - wackel) < 19)
    b.F = np.where(lippe, 13.0, b.F)
    b.F = np.where(lippe & ~versatz(lippe, -1, 0), 14.0, b.F)
    for xm, oben, ende, dick in ((20, 14, 74, 2.4), (33, 12, 112, 3.4), (45, 13, 46, 2.2), (27, 30, 58, 1.8),
                                 (36, 88, 122, 2.2)):
        achse = x - xm - wackel
        lauf = (y >= oben) & (y <= ende) & (np.abs(achse) < dick)
        nase = b.scheibe(xm + wackel[ende, xm], ende, dick + 1.0, dick + 2.0)
        lauf |= nase
        b.F = np.where(versatz(lauf, 0, 2) & ~lauf, b.F - 2.0, b.F)         # schmaler Schatten rechts
        b.F = np.where(lauf, 13.4, b.F)
        b.F = np.where(lauf & (achse < -dick + 1.6), 14.0, b.F)
        b.F = np.where(nase & ~versatz(nase, -2, 0), 10.6, b.F)
    fuss = b.scheibe(34, 131, 25, 13, (b.rauschen(6, 4207) - 0.5) * 0.45) & (b.Y >= 112)
    b.F = np.where(fuss, 12.4 + np.where(b.rauschen(4, 4208) > 0.6, 1.6, 0), b.F)
    b.F = np.where(fuss & ~versatz(fuss, -1, 0), 14.0, b.F)
    b.F = np.where(fuss & (np.abs(y - 121 - (b.rauschen(8, 4209) - 0.5) * 5) < 1.0), 9.6, b.F)
    b.F = np.where((b.Y >= 126) & (np.abs(x - 34) < 22), 8.0, b.F)
    riss = b.strich([(17, 8), (27, 10), (36, 8), (47, 10)], 0.9)
    b.F = np.where(riss, 5.4, b.F)
    b.fest |= riss | saum | (nass & (tiefe <= -6))
    return b.fertig()


# --- Salzausbluehung ------------------------------------------------------------------------------------------------

def salz():
    """Aufsteigende Feuchte: ein dunkler Sockel, darueber eine waagerechte, ausgefranste Salzlinie und Salz in den
    Fugen darunter. Die Linie behaelt ihre Hoehe und loest sich zu den Seiten im Punktmuster auf."""
    b = Blatt("catacomb_wall_f", 2, 1, wand=True)
    x = b.x
    linie = 30 + (b.rauschen(27, 4301) - 0.5) * 11 + (b.rauschen(7, 4302) - 0.5) * 10
    linie = linie - np.clip((14 - np.minimum(x, b.W - x)) * 0.5, 0, 7)
    bayer = (np.array(((0, 8, 2, 10), (12, 4, 14, 6), (3, 11, 1, 9), (15, 7, 13, 5))) + 0.5) / 16
    da = np.clip((np.minimum(x, b.W - x) - 3) / 24.0, 0, 1) > bayer[b.Y % 4, b.X % 4]
    ueber = linie - (b.H - b.y)                                              # > 0: unter der Salzlinie
    punkte = (b.X + b.Y) % 2 == 0
    feucht = (ueber > 0) & da
    b.F = np.where(feucht | ((ueber > -2) & (ueber <= 0) & punkte & da), b.F - 1.6, b.F)
    breit = 3.0 + b.rauschen(6, 4305) * 6
    saum = (ueber > 0) & (ueber < breit) & da
    hauch = ((ueber > -6) & (ueber <= 0) | (ueber >= breit) & (ueber < breit + 4)) & da & punkte
    hauch &= b.rauschen(5, 4306) > 0.38
    fugen = feucht & (b.grund <= np.percentile(b.grund, 16))
    ader = fugen & (b.rauschen(7, 4308) > 0.36)
    krumen = feucht & (ueber < 16) & (b.rauschen(4, 4309) > 0.74)
    salzig = saum | hauch | ader | krumen
    ton = np.where(b.rauschen(4, 4310) > 0.62, 12.4, 14.0)
    b.F = np.where(salzig, ton, b.F)
    boden = (b.Y >= 61 - (b.rauschen(6, 4311) > 0.55) * 3) & da                             # Kruste am Boden
    b.F = np.where(boden, np.where(b.rauschen(4, 4312) > 0.5, 13.0, 11.4), b.F)
    b.fest |= (feucht | salzig | ((ueber > -2) & (ueber <= 0) & punkte)) & (np.minimum(x, b.W - x) < 40) | ader | hauch
    return b.fertig()


# --- Gebeine --------------------------------------------------------------------------------------------------------

def schaedel(b, x0, y0, gedreht=0, ton=1.0):
    """Der Schaedel der Runde 2, wahlweise um gedreht x 90 Grad gekippt."""
    muster = np.rot90(np.array([list(z) for z in t.SCHAEDEL]), gedreht)
    werte = dict(H=12.2, M=10.8, D=8.4, O=1.8)
    form = b.leer()
    feld = np.zeros((b.H, b.W))
    for j, zeile in enumerate(muster):
        for i, z in enumerate(zeile):
            if z != ".":
                form[y0 + j, x0 + i] = True
                feld[y0 + j, x0 + i] = werte[z] * ton
    b.F = np.where(~form & (versatz(form, -1, 0) | versatz(form, -3, -2) | versatz(form, -2, -1)), b.F - 2.0, b.F)
    b.F = np.where(form, feld, b.F)
    b.fest |= form


def knochen(b, a, e, ton, r=1.9, gelenke=(True, True)):
    """Langknochen von a nach e; an den Enden je zwei Gelenkrollen, ein Ende darf abgebrochen sein."""
    (xa, ya), (xe, ye) = a, e
    laenge = float(np.hypot(xe - xa, ye - ya))
    c, s = (xe - xa) / laenge, (ye - ya) / laenge
    form = b.strich([a, e], r)
    for (px, py), da in zip((a, e), gelenke):
        if da:
            for seite in (-1.8, 1.8):
                form |= np.hypot(b.x - px + s * seite, b.y - py - c * seite) < 2.5
    b.hebe(form, ton)


def gebeine():
    """Eingebrochenes Pflaster, darunter ein altes Grab: Knochen kreuz und quer, halb in der Erde, Steine darauf."""
    b = Blatt("catacomb_floor_i", 2, 2, wand=False)
    zacke = (b.rauschen(14, 4401) - 0.5) * 1.0 + (b.rauschen(5, 4402) - 0.5) * 0.35
    loch = b.scheibe(52, 54, 40, 30, zacke) | b.scheibe(84, 80, 32, 23, zacke) | b.scheibe(38, 90, 22, 19, zacke)
    loch &= (b.X >= 7) & (b.X < b.W - 7) & (b.Y >= 7) & (b.Y < b.H - 7)
    erde = 3.3 + (b.rauschen(13, 4403) - 0.5) * 2.0 + (b.rauschen(5, 4404) - 0.5) * 1.2
    erde = np.where(~versatz(loch, -3, 0) | ~versatz(loch, 0, -3), 1.6, erde)
    b.F = np.where(~loch & (versatz(loch, -2, 0) | versatz(loch, 0, -2)), b.F + 2.0, b.F)
    b.F = np.where(~loch & (versatz(loch, 2, 0) | versatz(loch, 0, 2)), b.F - 1.6, b.F)
    b.F = np.where(loch, erde, b.F)

    for a, e, ton, gelenke in (((27, 52), (49, 36), 10.4, (True, True)), ((59, 93), (86, 82), 11.2, (True, True)),
                               ((86, 50), (93, 75), 9.6, (True, False)), ((31, 99), (45, 79), 10.0, (True, True)),
                               ((68, 39), (90, 44), 9.0, (False, True)), ((20, 68), (33, 74), 10.6, (True, False)),
                               ((53, 63), (71, 71), 8.6, (False, False))):
        knochen(b, a, e, ton + 1.6, gelenke=gelenke)
    for cx, cy, r, von, bis, ton in ((60, 56, 14, 195, 300, 10.6), (74, 66, 10, 20, 135, 9.6), (45, 70, 13, 280, 370, 9.0),
                                     (83, 62, 9, 130, 235, 8.8), (50, 84, 11, 330, 420, 10.0)):   # lose Rippen
        bogen = [(cx + r * np.cos(np.radians(w)), cy - r * np.sin(np.radians(w))) for w in np.linspace(von, bis, 9)]
        b.hebe(b.strich(bogen, 1.2), ton + 1.4, licht=1.0, schatten=1.8, wurf=(1, 1))
    for wx, wy in ((64, 78), (68, 80), (73, 80), (56, 47), (39, 62)):        # einzelne Wirbel
        b.hebe(b.scheibe(wx, wy, 2.4, 2.0), 10.2, licht=1.6, schatten=1.8)
    for a, e, ton in (((97, 30), (112, 40), 10.2), ((11, 106), (21, 118), 9.4), ((103, 108), (118, 103), 9.8),
                      ((12, 22), (17, 34), 9.0)):                            # aufs Pflaster verschleppt
        knochen(b, a, e, ton, r=1.4, gelenke=(True, False))
    schaedel(b, 36, 56, ton=1.14)
    schaedel(b, 77, 83)                                             # halb verschuettet, s. Stein unten

    # nachgerutschte Erde verdeckt Teile, darauf und am Rand liegen Pflastersteine
    zu = loch & (b.rauschen(10, 4405) > 0.69) & ~b.scheibe(43, 62, 11, 10)
    b.F = np.where(zu, erde + 0.6, b.F)
    b.fest &= ~zu
    for cx, cy, rx, ry, ton in ((47, 42, 7, 5, 7.4), (84, 84, 6, 6, 7.0), (29, 79, 7, 5, 6.6), (66, 62, 5, 4, 6.8),
                                (99, 66, 6, 5, 7.6), (58, 104, 5, 4, 6.4), (24, 40, 5, 5, 7.0), (92, 36, 4, 3, 6.2),
                                (76, 27, 6, 4, 6.8), (88, 93, 8, 6, 6.6)):
        stein = b.scheibe(cx, cy, rx, ry, (b.rauschen(5, 4406) - 0.5) * 0.45)
        b.hebe(stein, ton, licht=2.0, schatten=2.2, wurf=(3, 2))
    return b.fertig()


# --- Grabplatte -----------------------------------------------------------------------------------------------------

def grab():
    """Grab in Koerpergroesse: eingefasste Grube, die Platte mit Kreuz zur Seite geschoben - links klafft es."""
    b = Blatt("catacomb_floor_i", 1, 2, wand=False)
    x, y = b.x, b.y

    def gedreht(mx, my, grad):
        c, s = np.cos(np.radians(grad)), np.sin(np.radians(grad))
        return (x - mx) * c + (y - my) * s, -(x - mx) * s + (y - my) * c

    grube = (x >= 9) & (x < 51) & (y >= 9) & (y < 119)
    fassung = (x >= 5) & (x < 55) & (y >= 5) & (y < 123) & ~grube
    kante = 9.4 + np.where(b.rauschen(9, 4501) > 0.66, -1.2, 0)
    b.F = np.where(fassung, kante, b.F)
    b.F = np.where(fassung & ~versatz(fassung, -1, 0), 11.6, b.F)
    b.F = np.where(fassung & (np.isin(b.Y, (33, 34, 66, 67, 99, 100)) | ~versatz(fassung | grube, -1, 0)
                              | ~versatz(fassung | grube, 0, 1) | ~versatz(fassung | grube, 1, 0)), 4.0, b.F)
    tief = np.where(~versatz(grube, -5, 0), 4.6, 1.3)                        # die ferne Grubenwand faengt Licht
    tief = np.where(~versatz(grube, -1, 0), 8.0, tief)
    b.F = np.where(grube, tief, b.F)
    b.fest |= grube

    u, v = gedreht(36.0, 65.0, 4.0)
    platte = (np.abs(u) < 20.5) & (np.abs(v) < 53) & ~((u - v < -68) | (-u + v > 70))   # Ecken abgeschlagen
    schatten = ~platte & (versatz(platte, -3, -2) | versatz(platte, -1, -1) | versatz(platte, 0, -5))
    b.F = np.where(schatten, np.minimum(b.F - 2.6, np.where(grube, 1.3, b.F)), b.F)
    P = 10.6 + np.where(b.rauschen(10, 4502) > 0.66, -1.0, 0) + np.where(b.rauschen(5, 4503) > 0.74, 0.8, 0)
    P = np.where(platte & (~versatz(platte, -2, 0) | ~versatz(platte, 0, -2)), P + 2.6, P)
    P = np.where(platte & (~versatz(platte, 2, 0) | ~versatz(platte, 0, 2)), P - 3.0, P)
    rahmen = platte & (np.abs(u) < 16) & (np.abs(v) < 48) & ~((np.abs(u) < 14) & (np.abs(v) < 46))
    kreuz = ((np.abs(u) < 3.2) & (v > -40) & (v < 14)) | ((np.abs(u) < 12) & (np.abs(v + 26) < 3.2))
    kreuz |= ((np.abs(np.abs(u) - 12) < 2.2) & (np.abs(v + 26) < 5)) | ((np.abs(u) < 5) & (np.abs(v + 40) < 2.2))
    for rille in (rahmen, kreuz):
        P = np.where(rille, 6.0 if rille is rahmen else 4.6, P)
        P = np.where(~rille & platte & versatz(rille, -1, 0), 13.6, P)
        P = np.where(~rille & platte & versatz(rille, 0, -1), 12.8, P)
    rng = np.random.default_rng(4504)
    for zeile in (23, 31, 39):                                               # verwitterte, unlesbare Schrift
        links = -12
        while links < 11:
            if rng.random() > 0.2:
                hoch = int(rng.integers(2, 4))
                P = np.where((np.abs(u - links) < 0.8) & (v > zeile - hoch) & (v < zeile + 3), 6.6, P)
                quer = zeile + (-hoch + 1, 0, 2)[int(rng.integers(0, 3))]
                P = np.where((u > links) & (u < links + 2.5) & (np.abs(v - quer) < 0.8), 7.4, P)
            links += int(rng.integers(3, 6))
    P = np.where(b.scheibe(46, 108, 9, 6, (b.rauschen(4, 4505) - 0.5) * 0.8), P - 2.4, P)   # Schrift weggebrochen
    b.F = np.where(platte, P, b.F)
    riss = b.strich([(15, 82), (25, 86), (32, 84), (41, 91), (57, 93)], 0.9) & platte
    b.F = np.where(riss, 3.6, b.F)
    b.fest |= riss | (rahmen & platte)
    return b.fertig()


STUECKE = (("catacomb_wall_f_arch_2x2", durchgang), ("catacomb_wall_f_sinter_1x2", sinter),
           ("catacomb_wall_f_salt_2x1", salz), ("catacomb_floor_i_bones_2x2", gebeine),
           ("catacomb_floor_i_grave_1x2", grab))


def main(args):
    out = args[0] if args else os.path.join(HERE, "texturen")
    farben = reihe("Stein")
    for name, malen in STUECKE:
        s = malen()
        speichern(os.path.join(out, name + ".png"), s, farben)
        print("%-28s %3d x %3d  Stufe %.2f (%d..%d)" % (name, s.shape[1], s.shape[0], s.mean(), s.min(), s.max()))


if __name__ == "__main__":
    main(sys.argv[1:])
