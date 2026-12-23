"""Beurteilungsbilder Props Paket 2 (#1465). Kein Spielbild: Blender-Nachbau von Licht, Nebel und 15-Bit-Punktmuster.

Aufruf: blender --background --python bilder.py [-- --nur abnahme,groessen,...]     Ziel: blaetter/
Braucht die fertigen Modelle in modell/ (props.py). TEMP/TMP auf einen freien Ordner setzen.
Raum: Katakomben-Texturen aus design/proben/grafik/texturen-paket2-1400/texturen (abgenommen).
Blaetter: abnahme (alle acht + Jaeger, 854 x 480), kneiftest, nahblatt, ansicht_<stueck> (vorn, Seite, hinten,
schraeg oben, ohne/mit Schattierung), spiel_<stueck> (2/4/10 m), groessen, bestand, umriss_10m, texturen.
Gemeinsame Werkzeuge (Text, Raster, Aufnahme) kommen aus props-paket1-1399/bilder.py.
"""
import importlib.util
import json
import math
import os
import sys
import tempfile

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, HIER)
sys.dont_write_bytecode = True
import psx  # noqa: E402
import props as P  # noqa: E402
from psx import G, V, MATS  # noqa: E402

_spec = importlib.util.spec_from_file_location("bilder1399", os.path.join(HIER, "..", "props-paket1-1399", "bilder.py"))
B = importlib.util.module_from_spec(_spec)          # sein "import props" findet die oben geladenen Stuecke (Paket 2)
_spec.loader.exec_module(B)

ZIEL = os.path.join(HIER, "blaetter")
MODELL = os.path.join(HIER, "modell")
TMP = os.path.join(tempfile.gettempdir(), "props1465")
FLACH = os.path.join(TMP, "flach")
ASSETS = os.path.join(WURZEL, "assets", "models")
TEXTUR = os.path.join(HIER, "..", "texturen-paket2-1400", "texturen")
NAMEN = {"sarkophag_zu": "Sarkophag zu", "sarkophag_offen": "Sarkophag offen", "altar": "Altar",
         "sargstapel": "Sargstapel", "kohlebecken": "Kohlebecken", "statue": "Trauernde", "knochenhaufen": "Knochenhaufen",
         "schaedelgruppe": "Schaedelgruppe"}
B.ZIEL, B.MODELL, B.TMP, B.FLACH, B.NAMEN = ZIEL, MODELL, TMP, FLACH, NAMEN
speichern, text, titel, raster, aufnahme, laden = B.speichern, B.text, B.titel, B.raster, B.aufnahme, B.laden


def stein(name):
    return bpy.data.images.load(os.path.join(os.path.abspath(TEXTUR), name + ".png"), check_existing=True)


def stueck(name, x=0.0, z=0.0, gier=0.0, ordner=MODELL):
    return laden(os.path.join(ordner, name + ".glb"), x, z, gier)


def szene(raum=None, ende=None):
    """Leere Szene, wahlweise Katakomben-Raum (halbe Breite, Hoehe, back, front) mit Stirnwand bei z = ende."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    if raum:
        half, hoehe, back, front = raum
        psx.build_room({"floor": stein("catacomb_floor_i"), "wall": stein("catacomb_wall_e"),
                        "ceiling": stein("catacomb_ceiling_g")}, half=half, height=hoehe, back=back, front=front)
        if ende is not None:
            B.stein = lambda name: stein(name)
            B.stirnwand(half, hoehe, ende, "catacomb_wall_f")


def spielfigur(x, z, gier):
    return laden(os.path.join(ASSETS, "hunter.glb"), x, z, gier)


# ================================================================================================================ Blaetter
STELLUNG = (("altar", 0.0, -3.9, 0), ("statue", -1.95, -3.6, 14), ("kohlebecken", 2.65, -3.45, 0),
            ("sargstapel", -3.6, -3.6, 34), ("sarkophag_zu", 3.55, -2.0, -62), ("sarkophag_offen", -1.9, -0.95, 16),
            ("knochenhaufen", 2.15, -0.25, -20), ("schaedelgruppe", 0.55, -0.35, -8))


def abnahmeraum(augen=(0.0, 1.85, 3.0), ziel=(0.0, 0.75, -2.2), fov=64):
    szene((5.0, 4.5, -9.0, 4.75), ende=-4.75)
    for name, x, z, gier in STELLUNG:
        stueck(name, x, z, gier)
    spielfigur(1.0, -1.8, -20)
    return aufnahme(augen, ziel, fov, (854, 480), "spiel")


def kneif(img):
    """Auf 1/8 mitteln und wieder gross ziehen."""
    h, w = img.shape[0] // 8 * 8, img.shape[1] // 8 * 8
    a = img[:h, :w].reshape(h // 8, 8, w // 8, 8, 3).mean((1, 3))
    return np.round(np.repeat(np.repeat(a, 8, 0), 8, 1))


def abnahme():
    img = abnahmeraum()
    speichern(img, "abnahme_spielaufloesung")
    speichern(titel(img, "Abnahmebild #1465: acht Stuecke + Jaeger (1,8 m) - Blender-Nachbau, kein Spielbild", 14),
              "abnahme")
    speichern(raster([[titel(kneif(img), "Kneif-Test 1/8")]]), "kneiftest")


def nahblatt():
    zellen = []
    for name in P.STUECKE:
        h = B.kennzahlen()[name]["masse"][1]
        b = B.kennzahlen()[name]["masse"][0]
        szene((3.0, 4.0, -8.0, 2.0), ende=-2.0)
        stueck(name, 0.0, 0.0, 24.0 if name != "altar" else 12.0)
        tief = B.kennzahlen()[name]["masse"][2]
        d = max(1.55, max(b, h * 1.45) * 1.08) + max(0.0, tief - 1.5) * 0.9
        auge = max(1.0, min(1.9, h * 0.6 + 0.85))
        img = aufnahme((0.0, auge, d), (0.0, h * 0.44, 0.0), 58, (600, 440), "spiel")
        zellen.append(titel(img, NAMEN[name], 17))
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]]), "nahblatt")


def groessen(zahlen):
    """Alle acht im selben Massstab, je Reihe mit Jaeger."""
    reihen = [["sarkophag_zu", "sarkophag_offen", "altar", "sargstapel"],
              ["statue", "kohlebecken", "knochenhaufen", "schaedelgruppe"]]
    W, H = 1500, 430
    gesamt = 13.2
    sicht_h = gesamt / (W / H)
    fov = 14.0
    d = sicht_h / 2 / math.tan(math.radians(fov / 2))
    mitte_y = sicht_h / 2 - 0.3
    bilder = []
    for reihe in reihen:
        szene()
        x = -gesamt / 2 + 0.3
        spielfigur(x + 0.4, 0.0, 0.0)
        stellen = [("Jaeger 1,80", x + 0.4)]
        x += 1.1
        for n in reihe:
            breite = zahlen[n]["masse"][0]
            stueck(n, x + breite / 2, 0.0, 0.0)
            stellen.append(("%s %.2f" % (NAMEN[n], zahlen[n]["masse"][1]), x + breite / 2))
            x += breite + 0.35
        img = aufnahme((0.0, mitte_y + 1.6, d), (0.0, mitte_y, 0.0), fov, (W, H), "hell", grund=(1, 2, 3), heller=1.35)
        leer = np.all(np.abs(img - (1, 2, 3)) < 2, axis=2)
        hg = np.tile(np.array((58, 52, 66), float), (H, W, 1))
        img = np.where(leer[..., None], hg, img)
        for s, mx in stellen:
            px = int(W / 2 + mx / gesamt * W)
            text(img, s, max(0, px - len(s) * 4), H - 24, 14)
        bilder.append([titel(img, "Selber Massstab (Hoehe in m), Jaeger aus assets/models/hunter.glb")])
    speichern(raster(bilder), "groessen")


def bestand():
    """Neue Stuecke neben Modellen aus dem Spiel: gleiche Kamera, gleiches Licht."""
    def stellen():
        laden(os.path.join(ASSETS, "chest.glb"), -3.6, 0.0, 0.0, weich=False)
        stueck("sarkophag_zu", -1.8, 0.0, 14.0)
        stueck("statue", -0.05, 0.0, -10.0)
        stueck("kohlebecken", 0.95, 0.15, 0.0)
        stueck("altar", 2.75, -0.2, -6.0)
        laden(os.path.join(ASSETS, "well_of_sirius_bereit.glb"), 5.0, -0.2, 0.0, weich=False)

    szene()
    stellen()
    hell = aufnahme((0.55, 2.2, 9.6), (0.55, 0.85, 0.0), 30, (1600, 600), "hell", grund=(46, 40, 52))
    hell = titel(hell, "Bestand: Truhe (links) und Brunnen (rechts) - dazwischen Sarkophag, Statue, Kohlebecken, Altar", 17)
    szene((5.5, 4.5, -8.0, 2.0), ende=-2.0)
    stellen()
    spiel = aufnahme((0.55, 1.6, 4.4), (0.55, 0.8, 0.0), 70, (854, 480), "spiel")
    speichern(raster([[hell], [titel(spiel, "dasselbe unter Spielbedingungen - kein Spielbild")]]), "bestand")


def texturen():
    zellen = []
    for name in P.STUECKE:
        a = psx.load_png(os.path.join(MODELL, name + ".png"))[::-1]
        h, w = a.shape[:2]
        a = np.repeat(np.repeat(a, 2, 0), 2, 1)
        a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
        text(a, "%s %dx%d (x2)" % (NAMEN[name], w, h), 2, 0, 14)
        zellen.append(a)
    speichern(raster([zellen[0:3], zellen[3:6], zellen[6:8]], 10, (24, 24, 24)), "texturen")


def umriss():
    szene((8.0, 4.5, -13.0, 2.5), ende=-2.5)
    zahlen = B.kennzahlen()
    x = -(sum(zahlen[n]["masse"][0] + 0.22 for n in P.STUECKE) - 0.22) / 2
    for name in P.STUECKE:
        breite = zahlen[name]["masse"][0]
        stueck(name, x + breite / 2, 0.0, 20.0)
        x += breite + 0.22
    echt = aufnahme((0.0, 1.6, 9.0), (0.0, 0.8, 0.0), 70, (854, 480), "spiel")
    lupe = np.repeat(np.repeat(echt[170:340, 110:744], 3, 0), 3, 1)
    speichern(raster([[titel(echt, "Alle acht aus 9 m, 854 x 480 - kein Spielbild")], [titel(lupe, "Ausschnitt x3")]]),
              "umriss_10m")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else None
    os.makedirs(ZIEL, exist_ok=True)
    os.makedirs(TMP, exist_ok=True)
    psx.TMP = os.path.join(TMP, "passes")

    def dran(n):
        return nur is None or n in nur

    zahlen = B.kennzahlen()
    ans = [n for n in P.STUECKE if dran("ansichten") or (nur and "ansicht_" + n in nur)]
    for name in ans:                                              # Vergleichsstand ohne gebackene Schattierung
        szene()
        P.bauen(name, FLACH, schattiert=False)
    for name in ans:
        B.szene = lambda raum=None, ende=None: szene(raum, ende)
        B.stueck = stueck
        B.ansichten(name, zahlen[name])
    for name in P.STUECKE:
        if dran("spiel") or (nur and "spiel_" + name in nur):
            B.szene = lambda raum=None, ende=None: szene(raum, ende)
            B.stueck = stueck
            B.spielbilder(name, zahlen[name])
    for key, fn in (("abnahme", abnahme), ("nahblatt", nahblatt), ("bestand", bestand), ("texturen", texturen),
                    ("umriss", umriss)):
        if dran(key):
            fn()
    if dran("groessen"):
        groessen(zahlen)


if __name__ == "__main__":
    main()
