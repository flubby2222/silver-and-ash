"""Bilder zur Runde 2 der Probe #1467 (tiefere Grube). In Blender nachgestellt, KEINE Spielbilder: Helligkeit je Flaeche,
Laterne, Nebel, 15 Bit und 4x4-Punktmuster wie im Spiel (tools/models/psx.py), ohne Fackeln, Effekte, HUD. `vergleich`
und `schnitt` sind parallel gezeichnete Schnitte mit eingezeichneten Massen. Werkzeugfunktionen aus #1401.

Aufruf: blender -b --python-exit-code 1 --python bilder.py -- <Zielordner> [<Bild> ...]   (ohne Bild: alle)
`schnitt` liest bahn_mitte.csv und bahn_sprung.csv aus diesem Ordner (mit der Spielphysik gerechnet, siehe notizen.md).
"""

import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", ".."))
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), os.path.join(HIER, "..", "..", "gewoelbe-paket3-1401")]

import bilder as werk  # noqa: E402  (Werkzeuge aus #1401)
import column_base as cb  # noqa: E402
import psx  # noqa: E402
sys.path.insert(0, HIER)
import grube_szenen as szene  # noqa: E402

MODELLE = os.path.join(HIER, "modelle")
ALT = os.path.join(HIER, "..", "modelle")
BESTAND = os.path.join(ROOT, "assets", "models")
TIEF = szene.TIEF
Y = -TIEF                           # Grubensohle im Raum; Levelboden bei 0
BILDER = {}
EISEN_HELL = (255, 220, 120)


def bild(f):
    BILDER[f.__name__] = f
    return f


def boden_ohne(x0, x1, z0, z1, weit=13.0, hoch=3.5, breit=8.0):
    """Katakombenraum (2*breit x 2*weit, Decke 3,5 m wie im Spiel) mit einer Grube x0..x1, z0..z1 im Boden."""
    B = "catacomb_floor.png"
    for a, b, c, d in ((-breit, breit, z1, weit), (-breit, breit, -weit, z0), (-breit, x0, z0, z1), (x1, breit, z0, z1)):
        if b - a < 1e-6 or d - c < 1e-6:
            continue
        werk.flaeche(B, (a, 0, d), (b, 0, d), (b, 0, c), (a, 0, c), [(a, -d), (b, -d), (b, -c), (a, -c)])
    D = "catacomb_ceiling.png"
    werk.flaeche(D, (-breit, hoch, -weit), (breit, hoch, -weit), (breit, hoch, weit), (-breit, hoch, weit),
                 [(-breit, -weit), (breit, -weit), (breit, weit), (-breit, weit)])
    W = "catacomb_wall_b.png"
    for s in range(4):
        c, n = [(1, 0), (0, 1), (-1, 0), (0, -1)][s]
        halb, tief = (breit, weit) if c else (weit, breit)
        p = lambda u, y: (u * c + tief * n, y, u * n - tief * c)                       # noqa: E731
        werk.flaeche(W, p(-halb, 0), p(halb, 0), p(halb, hoch), p(-halb, hoch),
                     [(-halb, 0), (halb, 0), (halb, hoch), (-halb, hoch)])


def aufstellen(liste, ordner=MODELLE):
    werk.leer()
    boden_ohne(-6.0, 6.0, -2.0, 2.0)
    werk.szene(liste, ordner)


def _halle(ort, ziel, groesse=(854, 480), winkel=70, hell=1.0, art="spiel"):
    aufstellen(szene.halle(Y))
    return werk.foto(ort, ziel, groesse, art=art, winkel=winkel, hell=hell)


def _tafel(felder, spalten=1):
    return werk.tafel([werk.leiste(f, t) for t, f in felder], spalten)


AUGE_GRUBE = Y + 1.6


@bild
def abnahme():
    """Die vier geforderten Blicke, je in Spielaufloesung 854 x 480."""
    return _tafel([
        ("Spielersicht am Rand (Augen 1,6 m ueber dem Boden, 1,3 m vor der Kante)",
         _halle((0.0, 1.6, 3.3), (0.0, -1.7, 0.0))),
        ("In der Grube stehend, Blick nach oben: Augen 0,65 m unter dem Rand",
         _halle((-0.3, AUGE_GRUBE, 1.3), (0.4, AUGE_GRUBE + 0.55, -2.0))),
        ("Aus 9 m", _halle((-1.0, 1.6, 11.0), (-1.0, -0.4, 0.0))),
        ("Unter der Steinbruecke stehen Stacheln, die Bruecke schwebt (Blick aus der Grube)",
         _halle((-0.3, AUGE_GRUBE, 0.9), (-3.2, Y + 0.7, -0.4))),
    ], 2)


@bild
def raum():
    """Vom Eingang aus, 4 m vor der Kante, und entlang der Wand (Wiederholung der Mauer)."""
    oben = _halle((0.0, 1.6, 6.0), (0.0, -0.8, 0.0), groesse=(1500, 620))
    werk.leer()                                  # nur die hintere Mauer samt Ecken, parallel gezeichnet
    werk.szene([t for t in szene.halle(Y) if t[0].startswith(("grube_rand", "grube_wand", "grube_ecke")) and t[1][2] == -2.0],
               MODELLE)
    wand = werk.foto((0.0, Y / 2, 20.0), (0.0, Y / 2, 0.0), (1500, 320), art="hell", ortho=2.6, hell=1.35)
    return np.concatenate([werk.leiste(oben, "Vom Eingang, 4 m vor der Kante"),
                           werk.leiste(wand, "Die 12 m lange Wand von vorn, hell: Folge a, wand_d, e, b, wand_e, c "
                                             "(unter den Bruecken ohne Randstein)")], axis=0)


@bild
def bruecken():
    """Bruecken mit Stacheln darunter."""
    a = dict(art="hell", hell=1.35)
    return _tafel([("Stein, aus der Grube, Spielbedingungen", _halle((-0.3, AUGE_GRUBE, 1.1), (-3.3, Y + 0.6, -0.3))),
                   ("Holz, aus der Grube, Spielbedingungen", _halle((0.3, AUGE_GRUBE, -1.1), (3.3, Y + 0.6, 0.3))),
                   ("Stein, hell", _halle((0.0, Y + 1.0, 0.0), (-3.0, Y + 0.9, -0.6), **a)),
                   ("Holz, hell", _halle((0.0, Y + 1.0, 0.0), (3.0, Y + 0.9, 0.6), **a))], 2)


NEU = ("grube_rand_a", "grube_rand_b", "grube_rand_c", "grube_rand_d", "grube_rand_e", "grube_wand_d", "grube_wand_e",
       "grube_ecke", "bruecke_stein_4", "bruecke_holz_4")


@bild
def ansichten():
    """Vorn, Seite, hinten, schraeg oben je neuem Teil."""
    reihen = []
    for n in NEU:
        z = np.concatenate(werk.ansichten(n, 270, MODELLE, ((0, 0.15, 1), (1, 0.15, 0), (0, 0.15, -1), (0.75, 0.7, 0.75))),
                           axis=1)
        reihen.append(werk.leiste(z, "%s, %d Dreiecke      vorn / Seite / hinten / schraeg oben" % (n, werk.dreiecke(n, MODELLE))))
    return np.concatenate(reihen, axis=0)


@bild
def bestand():
    """Neben Modellen aus dem Spiel, gleicher Massstab, gleiches Licht."""
    teile = [("portcullis", BESTAND, 0), ("column_intact", BESTAND, 0), ("hunter", BESTAND, 0), ("grube_rand_d", MODELLE, 0),
             ("grube_rand_a", MODELLE, 0), ("grube_rand_b", MODELLE, 0), ("grube_rand_c", MODELLE, 0)]
    werk.leer()
    werk.boden(12)
    lage, x = [], 0.0
    for name, ordner, grad in teile:
        P = np.array([psx.to_game(v.co) for me in werk.vorlage(name, ordner) for v in me.vertices])
        lage.append((name, ordner, grad, x - P[:, 0].min(), -P[:, 1].min(), -(P[:, 2].min() + P[:, 2].max()) / 2))
        x += P[:, 0].max() - P[:, 0].min() + 0.5
    for name, ordner, grad, dx, dy, dz in lage:
        werk.stelle(name, (dx - (x - 0.5) / 2, dy, dz), grad, ordner)
    r = np.array((0.28, 0.42, 1.0)) / np.linalg.norm((0.28, 0.42, 1.0))
    ziel = np.array((0.0, 1.4, 0.0))
    f = werk.foto(ziel + r * 20, ziel, (1960, 620), art="hell", ortho=4.6, hell=1.35)
    return werk.leiste(f, "Spiel: Fallgitter, Saeule, Jaeger (1,8 m)  |  neu: Grubenwand 2,25 m, Fassungen d, a, b, c")


# --- Schnitte -----------------------------------------------------------------------------------------------------------

class Blatt:
    """Parallel gezeichneter Schnitt entlang x (Bild rechts = +z): Aufbau rendern, dann Masse in das Bild zeichnen."""

    def __init__(self, liste, ordner, y_sohle, mitte_y, hoehe, groesse, breit=4.0, mitte_z=0.0):
        werk.leer()
        werk.szene(liste, ordner)
        self.W, self.H = groesse
        self.k = self.H / hoehe
        self.cy, self.cz = mitte_y, mitte_z
        self.img = np.array(werk.foto((-30.0, mitte_y, mitte_z), (0.0, mitte_y, mitte_z), groesse, art="hell", ortho=hoehe,
                                      hell=1.35), float)
        self.y_sohle = y_sohle
        self.halb = breit / 2
        # Erdreich links und rechts der Grube (Schnitt durch den Levelboden)
        rows, cols = np.mgrid[0:self.H, 0:self.W]
        z = (cols + 0.5 - self.W / 2) / self.k + mitte_z
        y = (self.H / 2 - rows - 0.5) / self.k + mitte_y
        leer = np.all(np.abs(self.img - cb.BG) < 1.5, axis=-1)
        erde = leer & (y < 0) & (np.abs(z) > self.halb + 0.31)
        schraffur = ((cols + rows) % 14) < 2
        self.img[erde] = (58, 50, 58)
        self.img[erde & schraffur] = (86, 74, 82)
        self.img[leer & (y < y_sohle) & ~erde] = (58, 50, 58)

    def p(self, z, y):
        return (self.W / 2 + (z - self.cz) * self.k, self.H / 2 - (y - self.cy) * self.k)

    def linie(self, a, b, farbe, dicke=2, strich=0):
        (x0, y0), (x1, y1) = self.p(*a), self.p(*b)
        n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(n + 1):
            if strich and (i // strich) % 2:
                continue
            t = i / n
            x, y = int(x0 + (x1 - x0) * t), int(y0 + (y1 - y0) * t)
            self._feld(x - dicke // 2, y - dicke // 2, dicke, dicke, farbe)

    def _feld(self, x, y, w, h, farbe):
        """Rechteck im Bild, an den Raendern abgeschnitten."""
        self.img[max(y, 0):max(y + h, 0), max(x, 0):max(x + w, 0)] = farbe

    def bahn(self, punkte, farbe, dicke=2, strich=0):
        for a, b in zip(punkte, punkte[1:]):
            self.linie(a, b, farbe, dicke, strich)

    def punkt(self, z, y, farbe, r=4):
        x, yy = (int(v) for v in self.p(z, y))
        self._feld(x - r, yy - r, 2 * r, 2 * r, farbe)

    def spieler(self, z, fuss, farbe):
        """Kollisionsmass des Spielers: 0,7 m breit, 1,8 m hoch, Augen 1,6 m."""
        r = 0.35
        for a, b in (((z - r, fuss), (z + r, fuss)), ((z - r, fuss + 1.8), (z + r, fuss + 1.8)),
                     ((z - r, fuss), (z - r, fuss + 1.8)), ((z + r, fuss), (z + r, fuss + 1.8))):
            self.linie(a, b, farbe, 2)
        self.linie((z - r, fuss + 1.6), (z + r, fuss + 1.6), farbe, 1, 4)

    def text(self, s, z, y, groesse=15, farbe=(235, 230, 240)):
        x, yy = (int(v) for v in self.p(z, y))
        cb.text(self.img, s, max(x, 2), max(yy, 2), groesse, farbe)


def _querschnitt(y_sohle, modelle_ordner, wand_namen):
    """Eine Zellenreihe laengs z: Sohle, hintere Wand (bei +x), Seitenwaende; die vordere Wand fehlt."""
    liste = [("grube_boden_eisen", (0, y_sohle, -1), 0), ("grube_boden_eisen", (0, y_sohle, 1), 0),
             (wand_namen[0], (1, y_sohle, -1), -90), (wand_namen[1], (1, y_sohle, 1), -90),
             (wand_namen[2], (0, y_sohle, -2), 0), (wand_namen[0], (0, y_sohle, 2), 180)]
    return liste


@bild
def vergleich():
    """Alt (1,0 m) neben neu (2,25 m), gleicher Massstab, mit Sprunghoehe 1,3 m und Spieler 1,8 m."""
    felder = []
    weiss, gelb, rot = (235, 230, 240), (255, 214, 110), (240, 120, 100)
    for tief, ordner, waende, titel in ((1.0, ALT, ("grube_rand", "grube_rand", "grube_rand"),
                                        "Runde 1: 1,0 m tief - ein Sprung reicht"),
                                       (TIEF, MODELLE, ("grube_rand_a", "grube_rand_c", "grube_rand_a"),
                                        "Runde 2: 2,25 m tief - nur Sprung und Dash")):
        s = -tief
        b = Blatt(_querschnitt(s, ordner, waende), ordner, s, -0.45, 5.6, (640, 560), breit=4.0)
        b.linie((-3.2, 0.0), (3.2, 0.0), weiss, 2)
        b.text("Boden / Rand", -3.1, 0.3, 14)
        legende = -2.68
        scheitel = s + 1.3
        b.linie((-1.9, scheitel), (1.9, scheitel), gelb, 2, 9)
        b.linie((-1.9, -0.4), (1.9, -0.4), rot, 1, 4)
        b.linie((-3.0, legende - 0.07), (-2.5, legende - 0.07), gelb, 3, 9)
        b.text("bester Sprung: Fuesse bei %+.2f m" % scheitel, -2.4, legende + 0.02, 15, gelb)
        b.linie((-3.0, legende - 0.33), (-2.5, legende - 0.33), rot, 3, 4)
        b.text("ab -0,40 m hebt die Stufe (0,4 m) auf den Rand", -2.4, legende - 0.24, 15, rot)
        b.spieler(-0.85, s, weiss)
        b.text("Spieler 1,8 m", -0.85 - 0.35, s - 0.1, 14)
        b.spieler(0.85, scheitel, gelb)
        b.linie((-2.6, s), (-2.6, 0.0), weiss, 2)
        b.linie((-2.72, s), (-2.48, s), weiss, 2)
        b.text("%.2f m" % tief, -3.15, s / 2 + 0.1, 17)
        felder.append(werk.leiste(b.img, titel))
    return werk.tafel(felder, 2, luecke=10)


def _bahn(datei):
    with open(os.path.join(HIER, datei), encoding="utf-8") as f:
        zeilen = [z.strip() for z in f if z.strip()]
    kopf = dict(t.split("=") for t in zeilen[0][1:].split())
    pts = [(float(z) - 2.0, float(y)) for _, z, y in (q.split(",") for q in zeilen[1:])]
    return pts, kopf


@bild
def schnitt():
    """Schnitt durch die 4 x 4 m Grube aus der Mitte: die mit der Spielphysik gerechnete Sprung-Dash-Bahn."""
    weiss, gelb, blau, grau, rot = (235, 230, 240), (255, 214, 110), (130, 190, 255), (170, 165, 180), (240, 120, 100)
    voll, kopf = _bahn("bahn_mitte.csv")
    nur, _ = _bahn("bahn_sprung.csv")
    dash = int(kopf["dash_tick"])
    ende = int(kopf["raus_tick"]) + 6
    b = Blatt(_querschnitt(Y, MODELLE, ("grube_rand_a", "grube_rand_c", "grube_rand_a")), MODELLE, Y, 0.6, 6.4, (1400, 800),
              breit=4.0, mitte_z=2.1)
    b.linie((-6.0, 0.0), (9.0, 0.0), weiss, 2)
    b.linie((-6.0, 3.5), (9.0, 3.5), grau, 2, 12)
    b.text("Decke 3,5 m: Fuesse hoechstens 1,7 m ueber dem Boden", -3.2, 3.42, 17, grau)
    b.linie((-2.0, -0.4), (2.0, -0.4), rot, 1, 4)
    b.bahn(nur[:49], grau, 2, 6)
    b.bahn(voll[:dash + 1], gelb, 3)
    b.bahn(voll[dash:dash + 10], blau, 4)
    b.bahn(voll[dash + 9:ende], gelb, 3)
    for i in range(0, ende, 6):
        b.punkt(*voll[i], blau if dash <= i < dash + 9 else gelb, 3)
    b.spieler(*voll[0], weiss)
    b.spieler(*voll[dash], blau)
    b.spieler(*voll[ende - 1], gelb)
    b.text("Start: Mitte, Blick 35 Grad hoch, W gehalten", voll[0][0] - 0.55, Y - 0.12, 15)
    b.text("gelb: Sprung + Dash, Fuesse", -3.2, 2.55, 17, gelb)
    b.text("blau: Dash nach %d Ticks (%.2f s), 4 m in 0,15 s" % (dash, dash / 60), -3.2, 2.2, 17, blau)
    b.text("grau gestrichelt: nur Sprung, endet bei -0,95 m", -3.2, 1.85, 17, grau)
    b.text("rot: ab Fuss -0,40 m hebt die Stufe (0,4 m) auf den Rand", -3.2, 1.5, 17, rot)
    b.text("auf dem Boden nach %.2f s" % ((int(kopf["raus_tick"]) + 1) / 60), 5.3, -0.25, 17, gelb)
    b.linie((-2.6, Y), (-2.6, 0.0), weiss, 2)
    b.linie((-2.72, Y), (-2.48, Y), weiss, 2)
    b.text("2,25 m", -3.35, Y / 2 + 0.1, 19)
    return werk.leiste(b.img, "Schnitt durch die 4 x 4 m Grube: Bahn aus SilverAndAsh.Core gerechnet (Balance.Default, 60 Ticks/s)")


@bild
def texturen():
    """Atlanten der neuen Teile in doppelter Groesse."""
    felder = []
    for n in NEU:
        im = werk.bpy.data.images.load(os.path.join(MODELLE, n + ".png"))
        im.colorspace_settings.name = "Non-Color"
        b, h = im.size
        a = np.array(im.pixels[:]).reshape(h, b, 4)[::-1, :, :3] * 255
        felder.append((n, b, h, np.repeat(np.repeat(a, 2, 0), 2, 1)))
    breite = 1500
    zeilen, x = [[]], 0
    for f in felder:
        w = max(f[3].shape[1], 260)
        if x + w > breite and zeilen[-1]:
            zeilen.append([])
            x = 0
        zeilen[-1].append((x, f))
        x += w + 12
    out = []
    for z in zeilen:
        h = max(f[3].shape[0] for _, f in z) + 28
        feld = np.empty((h, breite, 3))
        feld[:] = cb.BG
        for x, (n, b, hh, a) in z:
            cb.text(feld, "%s %d x %d" % (n, b, hh), x + 2, 4, 14)
            feld[28:28 + a.shape[0], x:x + a.shape[1]] = a
        out.append(feld)
    return np.concatenate(out, axis=0)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    ziel = os.path.abspath(argv[0])
    os.makedirs(ziel, exist_ok=True)
    for name in argv[1:] or BILDER:
        if ":" in name:                                  # <art>:x,y,z:x,y,z[:winkel]  Probeblick in die Halle
            teile = name.split(":")
            aufstellen(szene.halle(Y))
            a, b = [[float(q) for q in t.split(",")] for t in teile[1:3]]
            cb.png(werk.foto(a, b, (854, 480), art=teile[0], winkel=float(teile[3]) if len(teile) > 3 else 70,
                             hell=1.4), os.path.join(ziel, "probe.png"))
            continue
        cb.png(BILDER[name](), os.path.join(ziel, name + ".png"))


if __name__ == "__main__":
    main()
