"""Vergleichsbilder zu kuerzen.py (#1479, #1542): abgenommen gegen gekuerzt. Kein Spielbild: Blender-Nachbau (psx) von
Licht, Nebel und 15-Bit-Punktmuster, 854 x 480, 70 Grad senkrecht, Augen 1,6 m. Nach ../props-kuerzen-1544/bilder.py.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-paket2-kuerzen-1479/bilder.py
        -- --alt ORDNER --ziel ORDNER [--neu ORDNER] [--nur blatt,uebersicht,ansicht,bestand,textur] [--stueck altar,...]
--alt: die abgenommenen Modelle; sie liegen auf chore/props-paket2-1465 (runde2/modell, Schaedelgruppe in modell) und
       chore/kohlebecken-effekt-1524 (design/proben/effekte/kohlebecken-1524/runde2/modell).
--neu: sonst modell/ daneben.
"""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.path.insert(0, os.path.join(HIER, "werkzeug"))
sys.path.append(os.path.join(WURZEL, "tools"))
sys.dont_write_bytecode = True
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree
import check_closed  # noqa: E402
import probe_raum as R  # noqa: E402
import psx  # noqa: E402

ARGV = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def wert(name, sonst=None):
    return ARGV[ARGV.index(name) + 1] if name in ARGV else sonst


def ordner(name, sonst=""):
    """Absolut: Blender bezieht relative Bildpfade nicht auf den Arbeitsordner."""
    pfad = wert(name, sonst)
    return os.path.abspath(pfad) if pfad else ""


ALT, NEU, ZIEL = ordner("--alt"), ordner("--neu", os.path.join(HIER, "modell")), ordner("--ziel")
NAMEN = {"sarkophag_offen": "Sarkophag offen", "altar": "Altar", "statue": "Trauernde", "schaedelgruppe": "Sch\u00e4delgruppe",
         "knochenhaufen": "Knochenhaufen", "kohlebecken": "Kohlebecken"}
HOCH, WAND = 3.5, -1.0
# Gier, halbe Tiefe zur Kamera hin, Blickhoehe nah und fern
STELLUNG = {"sarkophag_offen": (18, 0.95, 0.35, 1.0), "altar": (14, 0.66, 1.25, 1.0), "statue": (-14, 0.45, 1.10, 1.0),
            "schaedelgruppe": (-8, 0.25, 0.25, 1.0), "knochenhaufen": (10, 0.50, 0.25, 1.0),
            "kohlebecken": (15, 0.47, 0.90, 1.0)}
BEIDE = ((ALT, "abgenommen"), (NEU, "gek\u00fcrzt"))


def datei(ordner, name):
    return os.path.join(ordner, name + ".glb")


def dreiecke(name, o):
    return sum(r[1] for r in check_closed.check(datei(o, name)))


def stellen(o, name, x=0.0, z=0.0, gier=0.0):
    R.laden(datei(o, name), x, z, gier)


def blick(o, name, abstand):
    """Ein Stueck im Spiel-Look aus `abstand` m vor seiner Vorderkante."""
    R.leer()
    gier, vorn, nah, fern = STELLUNG[name]
    R.raum(3.0, WAND, math.ceil(vorn + abstand + 1.0), HOCH)
    stellen(o, name, gier=gier)
    return R.aufnahme((0.0, 1.6, vorn + abstand), (0.0, nah if abstand < 3 else fern, 0.0), 70, (854, 480))


def betitelt(img, *text):
    return R.titel(img, "  |  ".join(text), 17)


def lupe(img, b=180, h=110, faktor=2):
    """Ausschnitt um das Stueck, doppelt vergroessert, unten rechts eingesetzt."""
    img, mitte = img.copy(), (245, 427)
    a = img[mitte[0] - h // 2:mitte[0] + h // 2, mitte[1] - b // 2:mitte[1] + b // 2]
    a = np.repeat(np.repeat(a, faktor, 0), faktor, 1)
    H, W = a.shape[:2]
    img[-H - 3:, -W - 3:] = (150, 140, 160)
    img[-H:, -W:] = a
    return img


def blatt(name):
    def bild(o, m):
        img = blick(o, name, m)
        return img if m < 5 else lupe(img)
    R.speichern(R.raster([[betitelt(bild(o, m), "%s %s" % (NAMEN[name], was), "%d Dreiecke" % dreiecke(name, o),
                                    "%d m" % m + ("" if m < 5 else ", Ausschnitt doppelt")) for o, was in BEIDE] for m in (2, 9)]), ZIEL, name)


RAUM = (("sarkophag_offen", -2.2, -2.5, 20), ("altar", 0.35, -3.3, 0), ("statue", 2.25, -3.2, -10),
        ("kohlebecken", -2.9, -3.45, 0), ("schaedelgruppe", 0.35, -1.55, -8), ("knochenhaufen", 2.2, -1.9, 0))


def uebersicht():
    """Alle sechs in einem Raum; die Zahlen stehen in der Reihenfolge von NAMEN."""
    bilder = []
    for o, was in BEIDE:
        R.leer()
        R.raum(3.5, -4.0, 3.0, HOCH)
        for name, x, z, g in RAUM:
            stellen(o, name, x, z, g)
        img = R.aufnahme((0.0, 1.9, 1.9), (0.0, 1.35, -3.0), 64, (854, 480))
        zahlen = [dreiecke(n, o) for n in NAMEN]
        bilder.append([R.titel(img, "%s: %s = %d" % (was, " + ".join(map(str, zahlen)), sum(zahlen)), 16)])
    R.speichern(R.raster(bilder), ZIEL, "uebersicht")


def ansicht(name, groesse=(420, 400)):
    """Rundum ohne Nebel: vorn, Seite, hinten, schraeg oben."""
    js, blob = check_closed.read_glb(datei(ALT, name))
    ecken = [[e + t for e, t in zip(p, n.get("translation", (0, 0, 0)))] for n in js["nodes"] if "mesh" in n
             for q in js["meshes"][n["mesh"]]["primitives"] for p in check_closed.accessor(js, blob, q["attributes"]["POSITION"])]
    lo, hi = np.min(ecken, 0), np.max(ecken, 0)
    mitte, d = (lo + hi) / 2, np.linalg.norm(hi - lo) / 2 / math.sin(math.radians(15)) * 0.98
    sicht = [("vorn", 0, 8), ("Seite", 90, 8), ("hinten", 180, 12), ("schr\u00e4g oben", 35, 33)]
    zeilen = []
    for o, was in BEIDE:
        reihe = []
        for titel, az, hoch in sicht:
            R.leer()
            R.laden(datei(o, name))
            a, e = math.radians(az), math.radians(hoch)
            ort = (mitte[0] + math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d, mitte[2] + math.cos(a) * math.cos(e) * d)
            reihe.append(betitelt(R.aufnahme(ort, tuple(mitte), 30, groesse, "hell", grund=(46, 40, 52)), was, titel))
        zeilen.append(reihe)
    R.speichern(R.raster(zeilen), ZIEL, "ansicht_" + name)


def bestand():
    """Gekuerzt neben Modellen aus dem Spiel, gleicher Massstab, Spiel-Look."""
    A = os.path.join(WURZEL, "assets", "models")
    zeilen = []
    for titel, teile in (("Betbank und Tisch aus dem Spiel neben Altar, Trauernder und Sch\u00e4delgruppe (gek\u00fcrzt)",
                          (("prop_betbank.glb", -2.9, 0.2, 30), ("altar", -1.0, -0.2, 0), ("schaedelgruppe", -1.0, 1.2, 0),
                           ("statue", 0.9, 0.0, -10), ("prop_tisch.glb", 2.6, 0.2, -10))),
                         ("Fass und Kerzenst\u00e4nder aus dem Spiel neben Kohlebecken, Sarkophag und Knochenhaufen (gek\u00fcrzt)",
                          (("prop_fass.glb", -2.9, 0.0, 0), ("kohlebecken", -1.85, 0.3, 10), ("sarkophag_offen", 0.0, -0.1, 12),
                           ("knochenhaufen", 1.95, 0.5, 0), ("prop_kerzenstaender.glb", 2.9, 0.1, 0)))):
        R.leer()
        R.raum(4.0, WAND, 6.0, HOCH)
        for was, x, z, g in teile:
            if was.endswith(".glb"):
                R.laden(os.path.join(A, was), x, z, g)
            else:
                stellen(NEU, was, x, z, g)
        zeilen.append([R.titel(R.aufnahme((0.0, 1.6, 4.0), (0.0, 1.25, 0.0), 70, (854, 480)), titel, 14)])
    R.speichern(R.raster(zeilen), ZIEL, "bestand")


def textur():
    reihen = []
    for o, was in BEIDE:
        zellen = []
        for f in NAMEN:
            a = psx.load_png(os.path.join(o, f + ".png"))[::-1]
            a = np.repeat(np.repeat(a, 2, 0), 2, 1)
            a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
            R.text(a, "%s %s" % (f[:12], was[:4]), 2, 0, 13)
            zellen.append(a)
        reihen.append(zellen)
    R.speichern(R.raster(reihen, 10, (24, 24, 24)), ZIEL, "texturen")


def main():
    if not ZIEL or not ALT:
        sys.exit(__doc__)
    R.einrichten(os.path.join(WURZEL, "tmp", "t", "bilder1479"), os.path.join(WURZEL, "assets", "textures"))
    nur = wert("--nur", "blatt,uebersicht,ansicht,bestand,textur").split(",")
    for n in wert("--stueck", ",".join(NAMEN)).split(","):
        if "blatt" in nur:
            blatt(n)
        if "ansicht" in nur:
            ansicht(n)
    for key, fn in (("uebersicht", uebersicht), ("bestand", bestand), ("textur", textur)):
        if key in nur:
            fn()


if __name__ == "__main__":
    main()
