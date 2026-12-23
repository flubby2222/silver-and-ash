"""Bilder zum Probestueck #1467 (Stachelgrube und Bruecke). In Blender nachgestellt, KEINE Spielbilder: Helligkeit je
Flaeche, Laterne, Nebel, 15 Bit und 4x4-Punktmuster wie im Spiel (tools/models/psx.py), ohne Fackeln, Effekte, HUD.
Die Werkzeugfunktionen (Raum, Aufstellen, Foto, Tafel) kommen aus dem Probestueck #1401.

Aufruf: blender -b --python-exit-code 1 --python bilder.py -- <Zielordner> [<Bild> ...]   (ohne Bild: alle)
Fuer das Bild `schattierung`: Umgebungsvariable OHNE = Ordner aus `modelle_bauen.py -- --ohne <Ordner>`.
Fuer die Vergleiche sollte TEMP auf ein Laufwerk mit Platz zeigen (psx legt dort die Renderdurchgaenge ab).
"""

import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), os.path.join(HIER, "..", "gewoelbe-paket3-1401")]

import bilder as werk  # noqa: E402  (Werkzeuge aus #1401)
import column_base as cb  # noqa: E402
import psx  # noqa: E402
sys.path.insert(0, HIER)
import grube_szenen as szene  # noqa: E402

MODELLE = os.path.join(HIER, "modelle")
BESTAND = os.path.join(ROOT, "assets", "models")
Y = -1.0                            # Grubensohle im Raum; Levelboden bei 0
BILDER = {}


def bild(f):
    BILDER[f.__name__] = f
    return f


def boden_ohne(x0, x1, z0, z1, weit=13.0, hoch=4.0, breit=8.0):
    """Katakombenraum (2*breit x 2*weit) mit einer Grube x0..x1, z0..z1 im Boden."""
    B = "catacomb_floor.png"
    for a, b, c, d in ((-breit, breit, z1, weit), (-breit, breit, -weit, z0), (-breit, x0, z0, z1), (x1, breit, z0, z1)):
        if b - a < 1e-6 or d - c < 1e-6:
            continue
        werk.flaeche(B, (a, 0, d), (b, 0, d), (b, 0, c), (a, 0, c), [(a, -d), (b, -d), (b, -c), (a, -c)])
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


def _halle(ort, ziel, groesse=(854, 480), winkel=70, hell=1.0, art="spiel", liste=None):
    aufstellen(liste or szene.halle(Y))
    return werk.foto(ort, ziel, groesse, art=art, winkel=winkel, hell=hell)


def _tafel(felder, spalten=1):
    return werk.tafel([werk.leiste(f, t) for t, f in felder], spalten)


@bild
def abnahme():
    """Aus Spielersicht, Augenhoehe 1,6 m, 2,6 m vor der Kante: beide Stachelarten, beide Bruecken."""
    return _halle((0.0, 1.6, 4.6), (0.0, -0.9, 0.0))


@bild
def raum():
    """Derselbe Raum vom Eingang aus, 4 m vor der Kante."""
    return _halle((0.0, 1.6, 6.0), (0.0, -0.4, 0.0))


@bild
def neunmeter():
    """9 m vor der Kante, unten die Bildmitte dreifach vergroessert (dieselben Pixel)."""
    voll = _halle((-1.0, 1.6, 11.0), (-1.0, -0.3, 0.0))
    zoom = voll[195:280, 285:570].repeat(3, 0).repeat(3, 1)
    return np.concatenate([voll, np.full((4, voll.shape[1], 3), 255.0), zoom[:, :854]], axis=0)


@bild
def rand():
    """Am Rand: von oben, von der Kante entlang und die Ecke."""
    return _tafel([("Kante aus 2 m", _halle((-1.0, 1.6, 3.6), (-1.0, -0.8, 1.2))),
                   ("Auf der Kante, Blick entlang", _halle((-5.6, 1.6, 2.7), (-1.0, -1.0, 1.0))),
                   ("Ecke links hinten, Eisen", _halle((-4.0, 1.6, -0.2), (-6.0, -0.6, -2.0))),
                   ("Ecke rechts hinten, Pfaehle mit Knochen", _halle((4.2, 1.6, 0.2), (5.4, -1.0, -1.6)))], 2)


@bild
def bruecken_oben():
    """Schraeg von oben, hell und ohne Nebel: Aufbau und Anschluss."""
    a = dict(art="hell", hell=1.35, winkel=55)
    return _tafel([("Stein und Holz, schraeg von oben", _halle((0.0, 6.5, 6.0), (0.0, -0.5, 0.0), **a)),
                   ("Senkrecht von oben: Raster 2 x 2 m, Bruecke 2 m breit, Graben 4 m",
                    _halle((0.0, 9.0, 0.01), (0.0, -1.0, 0.0), **a))])


@bild
def bruecken_grube():
    """Vom Grubenboden: Augenhoehe 1,6 m ueber der Sohle, also 0,6 m ueber dem Levelboden."""
    return _tafel([("Steinbruecke aus der Grube, Spielbedingungen", _halle((-0.2, 0.6, 0.9), (-3.2, -0.1, -0.2))),
                   ("Holzbruecke aus der Grube, Spielbedingungen", _halle((0.2, 0.6, -0.9), (3.2, -0.1, 0.2))),
                   ("Steinbruecke, hell", _halle((0.4, 0.2, 0.6), (-3.0, -0.4, -0.3), art="hell", hell=1.35)),
                   ("Holzbruecke, hell", _halle((-0.4, 0.2, -0.6), (3.0, -0.4, 0.3), art="hell", hell=1.35))], 2)


NEU = ("grube_rand", "grube_ecke", "grube_boden_eisen", "grube_boden_pfaehle", "grube_boden_pfaehle_ohne",
       "grube_boden_leer", "bruecke_stein_4", "bruecke_holz_4")


def _ansicht(n, richtung, ordner=MODELLE, zelle=270):
    return werk.ansichten(n, zelle, ordner, [richtung])[0]


@bild
def ansichten():
    """Vorn, Seite, hinten, schraeg oben je Teil."""
    reihen = []
    for n in NEU:
        z = np.concatenate(werk.ansichten(n, 270, MODELLE, ((0, 0.15, 1), (1, 0.15, 0), (0, 0.15, -1), (0.75, 0.7, 0.75))), axis=1)
        reihen.append(werk.leiste(z, "%s, %d Dreiecke      vorn / Seite / hinten / schraeg oben" % (n, werk.dreiecke(n, MODELLE))))
    return np.concatenate(reihen, axis=0)


def _reihe(teile, zeile, breite=13.0, hoehe=6.8, luecke=0.7):
    """Teile (Name, Ordner, Drehung) nebeneinander auf den Boden, parallel gezeichnet: ueberall derselbe Massstab."""
    werk.leer()
    werk.boden(12)
    lage, x = [], 0.0
    for name, ordner, grad in teile:
        P = np.array([psx.to_game(v.co) for me in werk.vorlage(name, ordner) for v in me.vertices])
        t = np.radians(grad)
        px, pz = P[:, 0] * np.cos(t) + P[:, 2] * np.sin(t), -P[:, 0] * np.sin(t) + P[:, 2] * np.cos(t)
        lage.append((name, ordner, grad, x - px.min(), -P[:, 1].min(), -(pz.min() + pz.max()) / 2))
        x += px.max() - px.min() + luecke
    for name, ordner, grad, dx, dy, dz in lage:
        werk.stelle(name, (dx - (x - luecke) / 2, dy, dz), grad, ordner)
    r = np.array((0.28, 0.42, 1.0)) / np.linalg.norm((0.28, 0.42, 1.0))
    ziel = np.array((0.0, hoehe * 0.36, 0.0))
    f = werk.foto(ziel + r * 20, ziel, (1400, int(1400 * hoehe / breite)), art="hell", ortho=hoehe, hell=1.35)
    return werk.leiste(f, zeile)


@bild
def vergleich():
    """Neben Modellen aus dem Spiel, gleicher Massstab, gleiches Licht."""
    B, M = BESTAND, MODELLE
    return np.concatenate([
        _reihe([("portcullis", B, 0), ("hunter", B, 0), ("column_intact", B, 0), ("grube_boden_eisen", M, 0),
                ("grube_boden_pfaehle", M, 0), ("grube_rand", M, 0)],
               "Spiel: Fallgitter, Jaeger, Saeule  |  neu: Eisenboden, Pfahlboden, Rand", breite=14.5),
        _reihe([("wall_pillar_room_a", B, 0), ("stairs_spiral_a", B, 0), ("hunter", B, 0), ("bruecke_stein_4", M, 90),
                ("bruecke_holz_4", M, 90)],
               "Spiel: Wandpfeiler, Wendeltreppe, Jaeger  |  neu: Steinbruecke, Holzbruecke", breite=17.5, hoehe=7.2)], axis=0)


@bild
def schattierung():
    """Ohne (links) und mit (rechts) gebackene Schattierung, Regel 33."""
    f = []
    for n, r in (("grube_rand", (0.6, 0.35, 0.8)), ("grube_boden_eisen", (0.7, 0.8, 0.7)), ("grube_boden_pfaehle", (0.7, 0.8, 0.7)),
                 ("bruecke_stein_4", (1.0, 0.1, 0.45)), ("bruecke_holz_4", (1.0, 0.1, 0.45))):
        for o, t in ((os.environ["OHNE"], "ohne"), (MODELLE, "mit")):
            f.append(("%s, %s" % (n, t), _ansicht(n, r, o, 360)))
    return _tafel(f, 2)


@bild
def texturen():
    """Atlanten in doppelter Groesse."""
    felder = []
    for n in NEU:
        im = werk.bpy.data.images.load(os.path.join(MODELLE, n + ".png"))
        im.colorspace_settings.name = "Non-Color"
        b, h = im.size
        a = np.array(im.pixels[:]).reshape(h, b, 4)[::-1, :, :3] * 255
        felder.append((n, b, h, np.repeat(np.repeat(a, 2, 0), 2, 1)))
    breite, hoch = 1500, max(f[3].shape[0] for f in felder) + 28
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
