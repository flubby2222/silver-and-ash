"""Vergleichsbilder zu kuerzen.py (#1863): abgenommen gegen gekuerzt. Kein Spielbild: Blender-Nachbau (psx) von Licht,
Nebel und 15-Bit-Punktmuster, 854 x 480, 70 Grad senkrecht, Augen 1,6 m.

Aufruf: python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1863/bilder.py
        -- --alt ORDNER --ziel ORDNER [--neu ORDNER] [--nur blatt,zustand,uebersicht,ansicht,bestand,textur] [--stueck kamin,...]
--alt: die abgenommenen Modelle; sie liegen nicht auf main und entstehen mit
       ../props-paket4-1516/props.py -- --ordner ORDNER --nur kamin,karren,kronleuchter,regal,buecherstapel
       (die alten Bruchzustaende liegen auf chore/zerbrochen-1533; fehlen sie, bleibt ihre Spalte weg).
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
NAMEN = {"kamin": "Kamin", "karren": "Karren", "kronleuchter": "Kronleuchter", "regal": "Regal",
         "buecherstapel": "B\u00fccherstapel"}
HOCH, WAND = 4.25, -1.5
# Gier, vordere Kante des Stuecks (z), Blickhoehe nah und fern
STELLUNG = {"kamin": (0, WAND + 0.78, 1.45, 1.5), "karren": (-52, 0.95, 0.75, 1.1), "kronleuchter": (0, 0.75, 2.75, 1.9),
            "regal": (14, WAND + 0.72, 1.2, 1.3), "buecherstapel": (-25, 0.30, 0.45, 1.1)}


def datei(ordner, name):
    return os.path.join(ordner, name + ".glb")


def dreiecke(pfad):
    return sum(r[1] for r in check_closed.check(pfad))


def hinstellen(ordner, name, x=0.0, z=None, gier=None):
    art = name.split("_")[0]
    g = STELLUNG[art][0] if gier is None else gier
    if z is None:
        z = {"kamin": WAND, "regal": WAND + 0.43}.get(art, 0.0)
    R.laden(datei(ordner, name), x, z, g, HOCH if art == "kronleuchter" else 0.0)


def blick(ordner, name, abstand, seite=0.0):
    """Ein Stueck im Spiel-Look aus `abstand` m vor seiner Vorderkante. seite: Grad, um die die Kamera herumgeht."""
    art = name.split("_")[0]
    _, vorn, nah, fern = STELLUNG[art]
    R.leer()
    R.raum(3.5, WAND, math.ceil(vorn + abstand + 1.0), HOCH)
    hinstellen(ordner, name)
    d = vorn + abstand
    a = math.radians(seite)
    return R.aufnahme((math.sin(a) * abstand, 1.6, vorn + math.cos(a) * abstand) if seite else (0.0, 1.6, d),
                      (0.0, nah if abstand < 3 else fern, 0.0), 70, (854, 480))


def betitelt(img, *text):
    return R.titel(img, "  |  ".join(text), 17)


def blatt(name):
    zeilen = []
    for m in (2, 5):
        zeilen.append([betitelt(blick(o, name, m), "%s %s" % (NAMEN[name], was), "%d Dreiecke" % dreiecke(datei(o, name)),
                                "%d m" % m) for o, was in ((ALT, "abgenommen"), (NEU, "gek\u00fcrzt"))])
    R.speichern(R.raster(zeilen), ZIEL, name)


def zustand(name):
    for z in ("angeschlagen", "zerbrochen"):
        voll = "%s_%s" % (name, z)
        if not os.path.exists(datei(NEU, voll)):
            continue
        quellen = [(ALT, "abgenommen")] if os.path.exists(datei(ALT, voll)) else []
        quellen.append((NEU, "gek\u00fcrzt" if quellen else "neu"))
        zeilen = []
        for m in (2, 5):
            zeilen.append([betitelt(blick(o, voll, m), "%s %s, %s" % (NAMEN[name], z, was),
                                    "%d Dreiecke" % dreiecke(datei(o, voll)), "%d m" % m) for o, was in quellen])
            if len(quellen) == 1:                                     # ohne Vorlage: daneben das heile Stueck
                zeilen[-1].insert(0, betitelt(blick(NEU, name, m), "%s heil, gek\u00fcrzt" % NAMEN[name],
                                              "%d Dreiecke" % dreiecke(datei(NEU, name)), "%d m" % m))
        R.speichern(R.raster(zeilen), ZIEL, voll)


def uebersicht():
    bilder = []
    for o, was in ((ALT, "abgenommen"), (NEU, "gek\u00fcrzt")):
        R.leer()
        R.raum(4.5, -3.0, 4.0, HOCH)
        for name, x, z, g in (("kamin", 0.0, -3.0, 0), ("regal", -2.55, -2.62, 8), ("buecherstapel", -1.35, -1.35, -25),
                              ("karren", 2.45, -1.35, -48), ("kronleuchter", 0.95, -0.9, 0)):
            hinstellen(o, name, x, z, g)
        img = R.aufnahme((0.0, 1.6, 2.4), (0.0, 1.55, -3.0), 70, (854, 480))
        zahlen = [dreiecke(datei(o, n)) for n in NAMEN]
        text = ", ".join("%s %d" % (NAMEN[n], z) for n, z in zip(NAMEN, zahlen))
        bilder.append([R.titel(img, "%s: %s (zusammen %d)" % (was, text, sum(zahlen)), 14)])
    R.speichern(R.raster(bilder), ZIEL, "uebersicht")


def ansicht(voll, groesse=(420, 400)):
    """Rundum ohne Nebel: vorn, Seite, hinten, schraeg oben."""
    zeilen = []
    for o, was in ((ALT, "abgenommen"), (NEU, "gek\u00fcrzt")):
        if not os.path.exists(datei(o, voll)):
            continue
        js, blob = check_closed.read_glb(datei(NEU, voll))
        ecken = [[e + t for e, t in zip(p, n.get("translation", (0, 0, 0)))] for n in js["nodes"] if "mesh" in n
                 for q in js["meshes"][n["mesh"]]["primitives"] for p in check_closed.accessor(js, blob, q["attributes"]["POSITION"])]
        lo, hi = np.min(ecken, 0), np.max(ecken, 0)
        mitte, r = (lo + hi) / 2, np.linalg.norm(hi - lo) / 2
        d = r / math.sin(math.radians(15)) * 0.98
        reihe = []
        for titel, az, hoch in (("vorn", 0, 8), ("Seite", 90, 8), ("hinten", 180, 12), ("schr\u00e4g oben", 35, 33)):
            if voll == "kronleuchter" and titel != "schr\u00e4g oben":
                hoch = -16
            R.leer()
            R.laden(datei(o, voll))
            a, e = math.radians(az), math.radians(hoch)
            ort = (mitte[0] + math.sin(a) * math.cos(e) * d, mitte[1] + math.sin(e) * d, mitte[2] + math.cos(a) * math.cos(e) * d)
            reihe.append(betitelt(R.aufnahme(ort, tuple(mitte), 30, groesse, "hell", grund=(46, 40, 52)), was, titel))
        zeilen.append(reihe)
    R.speichern(R.raster(zeilen), ZIEL, "ansicht_" + voll)


def bestand():
    """Gekuerzt neben Modellen aus dem Spiel, gleicher Massstab, Spiel-Look."""
    A = R.ASSETS
    zeilen = []
    for titel, teile in (("Betbank und Fass aus dem Spiel neben Regal und B\u00fccherstapel (gek\u00fcrzt)",
                          ((os.path.join(A, "prop_betbank.glb"), -2.3, 0.0, 30), ("regal", -0.55, WAND + 0.38, 8),
                           ("buecherstapel", 0.85, -0.3, -25), (os.path.join(A, "prop_fass.glb"), 2.1, 0.0, 0))),
                         ("Tisch und Kistenstapel aus dem Spiel neben Karren und Kamin (gek\u00fcrzt)",
                          ((os.path.join(A, "prop_tisch.glb"), -2.6, 0.2, 20), ("kamin", -0.7, WAND, 0),
                           ("karren", 1.3, 0.2, -52), (os.path.join(A, "prop_kistenstapel.glb"), 3.0, -0.7, -15)))):
        R.leer()
        R.raum(4.5, WAND, 6.0, HOCH)
        for was, x, z, g in teile:
            R.laden(was if was.endswith(".glb") else datei(NEU, was), x, z, g)
        zeilen.append([R.titel(R.aufnahme((0.0, 1.6, 4.0), (0.0, 1.15, 0.0), 70, (854, 480)), titel, 15)])
    R.speichern(R.raster(zeilen), ZIEL, "bestand")


def textur():
    zellen = []
    for f in sorted(os.listdir(NEU)):
        if f.endswith(".png"):
            a = psx.load_png(os.path.join(NEU, f))[::-1]
            a = np.repeat(np.repeat(a, 2, 0), 2, 1)
            a = np.concatenate([np.full((24, a.shape[1], 3), 24.0), a], 0)
            R.text(a, "%s %dx%d (x2)" % (f[:-4], a.shape[1] // 2, (a.shape[0] - 24) // 2), 2, 0, 14)
            zellen.append(a)
    R.speichern(R.raster([zellen[i:i + 3] for i in range(0, len(zellen), 3)], 10, (24, 24, 24)), ZIEL, "texturen")


def main():
    if not ZIEL:
        sys.exit(__doc__)
    R.einrichten(os.path.join(WURZEL, "tmp", "t", "bilder1863"))
    nur = wert("--nur", "blatt,zustand,uebersicht,ansicht,bestand,textur").split(",")
    stuecke = wert("--stueck", ",".join(NAMEN)).split(",")
    for n in stuecke:
        if "blatt" in nur:
            blatt(n)
        if "zustand" in nur:
            zustand(n)
        if "ansicht" in nur:
            for voll in (n, n + "_angeschlagen", n + "_zerbrochen"):
                if os.path.exists(datei(NEU, voll)):
                    ansicht(voll)
    for key, fn in (("uebersicht", uebersicht), ("bestand", bestand), ("textur", textur)):
        if key in nur:
            fn()


if __name__ == "__main__":
    main()
