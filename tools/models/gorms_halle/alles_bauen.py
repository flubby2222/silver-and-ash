"""Baut alle Modelle von Gorms Halle (Issue #1585) neu, nach tmp/gorms_halle/, und vergleicht sie mit assets/models/.

Aufruf aus der Wurzel des Repositorys (normales Python 3):
    python tools/models/gorms_halle/alles_bauen.py [--uebernehmen] [--blender <blender.exe>]

Ohne Schalter ändert sich nichts unter assets/. Mit --uebernehmen kommen die neuen .glb nach assets/models/; danach
python tools/models/checksums.py laufen lassen. Die .png neben den Modellen braucht das Spiel nicht: Jede .glb trägt ihr
Bild in sich.

Nicht dabei ist feuerschale.glb: Sie entsteht aus dem Kohlebecken der Probe #1524 (kohlen.py und glut.py, dann
feuerschale.py). Die acht fertigen Stücke aus anderen Paketen holt bestand_holen.py aus deren Commits; auf einem Klon ohne
diese Commits (Zweige chore/props-paket5-1521, chore/zerbrochen-1533, feat/props-paket1-1443) bleiben sie, wie sie sind.
"""
import argparse
import glob
import os
import shutil
import subprocess
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.normpath(os.path.join(HIER, "..", "..", ".."))
NEU = os.path.join(WURZEL, "tmp", "gorms_halle")
MODELLE = os.path.join(WURZEL, "assets", "models")
BLENDER = "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
SKRIPTE = ("modelle_bauen.py", "kettenwand_bauen.py", "stuecke_bauen.py", "boden_bauen.py")


def bytes_von(pfad):
    if not os.path.exists(pfad):
        return None
    with open(pfad, "rb") as datei:
        return datei.read()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--uebernehmen", action="store_true")
    parser.add_argument("--blender", default=BLENDER)
    args = parser.parse_args()
    os.makedirs(NEU, exist_ok=True)
    for skript in SKRIPTE:
        subprocess.run([args.blender, "-b", "-t", "2", "--python-exit-code", "1", "--python", os.path.join(HIER, skript)],
                       check=True, stdout=subprocess.DEVNULL)
    if subprocess.run([sys.executable, os.path.join(HIER, "bestand_holen.py")]).returncode:
        print("Die fertigen Stücke fehlen in diesem Klon; ihre Modelle bleiben, wie sie sind.")
    anders = 0
    for neu in sorted(glob.glob(os.path.join(NEU, "*.glb"))):
        name = os.path.basename(neu)
        alt = os.path.join(MODELLE, name)
        if not os.path.exists(alt):
            print("nicht im Spiel:", name)
        elif bytes_von(alt) != bytes_von(neu):
            anders += 1
            print("anders:", name)
            if args.uebernehmen:
                shutil.copyfile(neu, alt)
    print("%d Modelle weichen ab." % anders)


if __name__ == "__main__":
    main()
