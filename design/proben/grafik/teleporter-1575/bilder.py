"""Abgabebilder zum Teleporter (Issue #1575), ohne Spiel: Ansichten, Massstab, Schattierung, Textur; dazu die beschrifteten
Blaetter aus Spielfotos.

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner):
    blender --background -t 2 --python design/proben/grafik/teleporter-1575/bilder.py -- modelle <ziel> <ordner mit den --flach-Modellen>
    blender --background -t 2 --python design/proben/grafik/teleporter-1575/bilder.py -- blatt <ziel.png> <spalten> <fusszeile> "<titel>=<bild.png>" ...
    blender --background -t 2 --python design/proben/grafik/teleporter-1575/bilder.py -- unterschied "<name>=<a.png>=<b.png>" ...
blatt: Bilder gleicher Groesse in Zeilen; unterschied: Bildpunkte, die in einem Kanal um mindestens 20 Stufen abweichen.
Bildhilfen (Laden, freie Ansicht, Beschriftung) kommen aus der Probe brunnen-1410.
"""
import os
import sys

sys.dont_write_bytecode = True
HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(HIER), "brunnen-1410"))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HIER)))), "tools", "models"))
import numpy as np  # noqa: E402
import brunnen_bilder as BB  # noqa: E402
import psx  # noqa: E402
from brunnen_formen import ROOT, neue_szene  # noqa: E402

MODELL = os.path.join(HIER, "modell")
ASSETS = os.path.join(ROOT, "assets", "models")
NAMEN = {"lichtkrone": "A Lichtkrone", "spiegelkreis": "B Spiegelkreis"}
ZUSTAENDE = (("ruhend", "ruhend"), ("aktiv", "aktiv"), ("gebrauch", "im Gebrauch"))
OHNE_RAUM = "Aus Blender, nicht aus dem Spiel: Textur mit einfachem Licht, ohne Nebel und ohne Eigenleuchten"


def laden(pfad, x=0.0):
    return BB.alt_laden(pfad, (x, 0, 0))


def modelle(ziel, flach):
    os.makedirs(ziel, exist_ok=True)
    for name, titel in NAMEN.items():
        zeilen = []
        for zustand, wort in ZUSTAENDE:
            neue_szene()
            objs = laden(os.path.join(MODELL, "%s_%s.glb" % (name, zustand)))
            zeilen.append([BB.text(BB.freies_bild(objs, w, 420, 560, hoehe=h, ziel=z, ortho=4.2), "%s, %s" % (wort, n), 0, 0)
                           for w, h, z, n in ((0, 1.7, 1.7, "vorn"), (90, 1.7, 1.7, "Seite"), (180, 1.7, 1.7, "hinten"),
                                              (30, 6.0, 1.65, "schr\u00e4g oben"))])
        BB.blatt(zeilen, os.path.join(ziel, "ansichten_%s.png" % name), fuss="%s. %s" % (titel, OHNE_RAUM))

        v = []
        for wort, ordner in (("ohne Schattierung", flach), ("mit Schattierung", MODELL)):
            neue_szene()
            objs = laden(os.path.join(ordner, "%s_aktiv.glb" % name))
            v.append(BB.text(BB.freies_bild(objs, 25, 620, 700, hoehe=2.6, ziel=1.6, ortho=3.8), wort, 0, 0))
        BB.blatt([v], os.path.join(ziel, "schattierung_%s.png" % name), fuss="%s. %s" % (titel, OHNE_RAUM))

    neue_szene()
    reihe = []
    for pfad, x in ((os.path.join(ASSETS, "chest.glb"), -6.2), (os.path.join(ASSETS, "teleporter_unlocked.glb"), -4.1),
                    (os.path.join(MODELL, "lichtkrone_aktiv.glb"), -1.4), (os.path.join(MODELL, "spiegelkreis_aktiv.glb"), 1.4),
                    (os.path.join(ASSETS, "well_of_sirius_bereit.glb"), 4.1), (os.path.join(ASSETS, "column_intact.glb"), 6.2)):
        reihe += laden(pfad, x)
    b = BB.freies_bild(reihe, 0, 1700, 760, hoehe=3.2, abstand=14, ziel=2.9, ortho=6.7)
    b = BB.text(b, "Kiste, heutiger Teleporter, A Lichtkrone, B Spiegelkreis, Brunnen, S\u00e4ule: alle im selben Ma\u00dfstab", 0, 0)
    BB.speichern(BB.mit_fuss(b, OHNE_RAUM), os.path.join(ziel, "massstab.png"))


def bild(pfad):
    return np.round(psx.load_png(os.path.abspath(pfad))[::-1][..., :3])


def blatt(ziel, spalten, fuss, paare):
    bilder = [BB.text(bild(p), t, 0, 0) for t, p in (x.rsplit("=", 1) for x in paare)]
    n = int(spalten)
    BB.blatt([bilder[i:i + n] for i in range(0, len(bilder), n)], ziel, fuss=fuss)


def unterschied(paare):
    for x in paare:
        n, a, b = x.rsplit("=", 2)
        print("UNTERSCHIED %s: %d Pixel" % (n, (np.abs(bild(a) - bild(b)).max(-1) >= 20).sum()))


neue_szene()
arg = sys.argv[sys.argv.index("--") + 1:]
if arg[0] == "modelle":
    modelle(os.path.abspath(arg[1]), os.path.abspath(arg[2]))
elif arg[0] == "blatt":
    blatt(os.path.abspath(arg[1]), arg[2], arg[3], arg[4:])
else:
    unterschied(arg[1:])
