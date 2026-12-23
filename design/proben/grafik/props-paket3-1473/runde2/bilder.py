"""Bilder Props Paket 3 (#1473), Runde 2. Kein Spielbild: Blender-Nachbau wie in Runde 1.

Aufruf: blender -b --python bilder.py [-- --nur abnahme,gitter,neun,groessen,kneif,vergleich,abdeckung]     Ziel: ./
Laedt ../bilder.py (Raum, Blickwinkel, Aufstellung unveraendert) und nimmt die Modelle aus modell/, sonst aus
../modell. TEMP/TMP auf einen freien Ordner setzen. vergleich braucht die Bilder aus Runde 1 im Ordner darueber.
"""
import importlib.util
import os
import shutil
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
RUNDE1 = os.path.abspath(os.path.join(HIER, ".."))
sys.dont_write_bytecode = True


def _laden(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


R = _laden("bilder_r1", os.path.join(RUNDE1, "bilder.py"))
P2 = _laden("props_r2", os.path.join(HIER, "props.py"))
MODELL2 = os.path.join(HIER, "modell")
NUR_R1 = [False]                  # fuer die linke Seite des Vergleichs


def stueck(name, x=0.0, z=0.0, gier=0.0, y=0.0, ordner=None):
    if name == "haengekette" and y == 0.0:
        y = R.DECKE
    neu = os.path.join(MODELL2, name + ".glb")
    pfad = neu if os.path.exists(neu) and not NUR_R1[0] else os.path.join(RUNDE1, "modell", name + ".glb")
    return R.laden(pfad, x, z, gier, y, weich=False)


def zahlen():
    with open(os.path.join(MODELL2 if not NUR_R1[0] else R.MODELL, "kennzahlen.json"), encoding="utf-8") as f:
        return {z["name"]: z for z in R.json.load(f)}


R.stueck, R.zahlen = stueck, zahlen
R.HIER = HIER                      # Hauptbilder (speichern(..., haupt=True)) landen in runde2/
R.BLATT = os.path.join(HIER, "blaetter")


def bild(pfad):
    return R.psx.load_png(pfad)[::-1]


def vergleich():
    """Runde 1 | Runde 2: Zelle, Gitter, neun Meter und jedes geaenderte Stueck im selben Blickwinkel."""
    zeilen = []
    for datei, s in (("abnahme", "Zelle"), ("blick_durchs_gitter", "Blick durchs Gitter"), ("neun_meter", "Neun Meter")):
        zeilen.append([R.titel(bild(os.path.join(RUNDE1, datei + ".png")), s + " - Runde 1", 17),
                       R.titel(bild(os.path.join(HIER, datei + ".png")), s + " - Runde 2", 17)])
    namen = list(P2.GEAENDERT)
    paare = []
    for name in namen:
        paar = []
        for nur_r1, runde in ((True, "Runde 1"), (False, "Runde 2")):
            NUR_R1[0] = nur_r1
            paar.append(R.titel(R.nah(name, (424, 312)), "%s - %s" % (R.NAMEN[name], runde), 15))
        NUR_R1[0] = False
        paare.append(R.raster([paar]))
    for i in range(0, len(paare), 2):
        zeilen.append(paare[i:i + 2])
    R.speichern(R.raster(zeilen), "vergleich_r1_r2", haupt=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else ["abnahme", "gitter", "neun", "groessen",
                                                                            "kneif", "vergleich", "abdeckung"]
    os.makedirs(R.BLATT, exist_ok=True)
    os.makedirs(R.TMP, exist_ok=True)
    R.psx.TMP = os.path.join(R.TMP, "passes")
    R.B.TMP = R.TMP
    for key, fn in (("abnahme", R.abnahme), ("gitter", lambda: R.speichern(R.gitterbild(), "blick_durchs_gitter",
                                                                             haupt=True)),
                    ("neun", lambda: R.speichern(R.neunbild(), "neun_meter", haupt=True)), ("groessen", R.groessen),
                    ("kneif", R.kneif), ("vergleich", vergleich), ("abdeckung", R.abdeckung)):
        if key in nur:
            fn()
    shutil.rmtree(R.TMP, ignore_errors=True)


if __name__ == "__main__":
    main()
