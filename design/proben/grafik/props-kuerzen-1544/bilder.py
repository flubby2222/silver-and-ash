"""Vergleichsbilder zu kuerzen.py (#1544): abgenommen gegen gekuerzt. Kein Spielbild: Blender-Nachbau (psx) von Licht,
Nebel und 15-Bit-Punktmuster, 854 x 480, 70 Grad senkrecht, Augen 1,6 m.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1544/bilder.py
        -- --alt ORDNER --ziel ORDNER [--neu ORDNER] [--nur blatt,zustand,uebersicht,ansicht,bestand,textur] [--stueck laterne,...]
--alt: die abgenommenen Modelle; sie liegen nicht auf main und entstehen mit ../props-paket5-1521/props.py (Fassstapel,
       Statue, Laterne, Kerzenstaender) und ../props-paket5-1521/runde2/props2.py (Spinnweben, Fassstapel zerbrochen).
--neu: sonst modell/ daneben.
"""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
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
NAMEN = {"fassstapel": "Fassstapel", "fassstapel_zerbrochen": "Fassstapel zerbrochen", "statue_kopflos": "Kopflose Statue",
         "laterne": "Laterne", "spinnweben": "Spinnweben A", "kerzenstaender_gross": "Gro\u00dfer Kerzenst\u00e4nder"}
HAENGEND = ("laterne", "spinnweben")
HOCH, WAND = 3.5, -1.0
# Gier, halbe Tiefe zur Kamera hin, Blickhoehe nah und fern
STELLUNG = {"fassstapel": (22, 0.60, 0.65, 1.0), "fassstapel_zerbrochen": (22, 0.60, 0.35, 1.0),
            "statue_kopflos": (-12, 0.48, 1.05, 1.0), "laterne": (25, 0.16, 2.35, 1.6),
            "kerzenstaender_gross": (10, 0.40, 1.15, 1.0)}
BEIDE = ((ALT, "abgenommen"), (NEU, "gek\u00fcrzt"))


def datei(ordner, name):
    return os.path.join(ordner, name + ".glb")


def dreiecke(name, o):
    return sum(r[1] for r in check_closed.check(datei(o, name)))


def stellen(o, name, x=0.0, z=0.0, gier=0.0):
    R.laden(datei(o, name), x, z, gier, HOCH if name in HAENGEND else 0.0)


def blick(o, name, abstand):
    """Ein Stueck im Spiel-Look aus `abstand` m vor seiner Vorderkante (Spinnweben: vor ihrer Mitte)."""
    R.leer()
    if name == "spinnweben":
        halb = 2.0
        R.raum(halb, WAND, abstand + 1.0, HOCH)
        stellen(o, name, -halb, WAND)
        ort = (-halb + 0.4 + 0.5 * abstand, 1.6, WAND + 0.4 + 0.86 * abstand)
        return R.aufnahme(ort, (-halb + 0.45, 2.9 if abstand < 3 else 2.3, WAND + 0.45), 70, (854, 480))
    gier, vorn, nah, fern = STELLUNG[name]
    R.raum(3.0, WAND, math.ceil(vorn + abstand + 1.0), HOCH)
    stellen(o, name, gier=gier)
    return R.aufnahme((0.0, 1.6, vorn + abstand), (0.0, nah if abstand < 3 else fern, 0.0), 70, (854, 480))


def betitelt(img, *text):
    return R.titel(img, "  |  ".join(text), 17)


def blatt(name):
    R.speichern(R.raster([[betitelt(blick(o, name, m), "%s %s" % (NAMEN[name], was), "%d Dreiecke" % dreiecke(name, o),
                                    "%d m" % m) for o, was in BEIDE] for m in (2, 5)]), ZIEL, name)


def zustand():
    """Heiler und zerbrochener Fassstapel an derselben Stelle: abgenommen und gekuerzt."""
    paar = ("fassstapel", "fassstapel_zerbrochen")
    R.speichern(R.raster([[betitelt(blick(o, n, 2), "%s %s" % (NAMEN[n], was), "%d Dreiecke" % dreiecke(n, o), "2 m")
                           for n in paar] for o, was in BEIDE]), ZIEL, "zustand_fassstapel")


RAUM = (("spinnweben", -3.5, -4.0, 0), ("fassstapel", -2.35, -3.25, 14), ("statue_kopflos", -0.45, -3.35, 0),
        ("fassstapel_zerbrochen", 2.50, -3.0, 10), ("kerzenstaender_gross", 0.95, -3.10, 0), ("laterne", 1.75, -2.3, 20))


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
    """Rundum ohne Nebel: vorn, Seite, hinten, schraeg oben (Haengendes von unten)."""
    js, blob = check_closed.read_glb(datei(ALT, name))
    ecken = [[e + t for e, t in zip(p, n.get("translation", (0, 0, 0)))] for n in js["nodes"] if "mesh" in n
             for q in js["meshes"][n["mesh"]]["primitives"] for p in check_closed.accessor(js, blob, q["attributes"]["POSITION"])]
    lo, hi = np.min(ecken, 0), np.max(ecken, 0)
    mitte, d = (lo + hi) / 2, np.linalg.norm(hi - lo) / 2 / math.sin(math.radians(15)) * 0.98
    sicht = [("vorn", 0, 8), ("Seite", 90, 8), ("hinten", 180, 12), ("schr\u00e4g oben", 35, 33)]
    if name == "spinnweben":
        sicht = [("vorn (Raumecke)", 45, -12), ("links davon", 15, -12), ("rechts davon", 75, -12), ("von unten", 45, -40)]
    elif name == "laterne":
        sicht = [("vorn", 0, -12), ("Seite", 90, -12), ("schr\u00e4g unten", 35, -28), ("schr\u00e4g oben", 35, 33)]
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
    A = R.ASSETS
    zeilen = []
    for titel, teile in (("Fass und Kistenstapel aus dem Spiel neben Fassstapel heil und zerbrochen (gek\u00fcrzt)",
                          (("prop_fass.glb", -2.5, 0.2, 0), ("fassstapel", -0.9, 0.0, 15),
                           ("fassstapel_zerbrochen", 0.95, 0.1, 15), ("prop_kistenstapel.glb", 2.6, 0.0, -15))),
                         ("Betbank und Kerzenst\u00e4nder aus dem Spiel neben Statue, gro\u00dfem Kerzenst\u00e4nder und Laterne "
                          "(gek\u00fcrzt)",
                          (("prop_betbank.glb", -2.6, 0.0, 30), ("statue_kopflos", -1.0, 0.0, 0),
                           ("kerzenstaender_gross", 0.6, 0.0, 10), ("prop_kerzenstaender.glb", 1.75, 0.0, 0),
                           ("laterne", 2.7, 0.3, 20)))):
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
    R.einrichten(os.path.join(WURZEL, "tmp", "t", "bilder1544"))
    nur = wert("--nur", "blatt,zustand,uebersicht,ansicht,bestand,textur").split(",")
    for n in wert("--stueck", ",".join(NAMEN)).split(","):
        if "blatt" in nur:
            blatt(n)
        if "ansicht" in nur:
            ansicht(n)
    for key, fn in (("zustand", zustand), ("uebersicht", uebersicht), ("bestand", bestand), ("textur", textur)):
        if key in nur:
            fn()


if __name__ == "__main__":
    main()
