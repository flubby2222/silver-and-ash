"""Tauscht Modelldateien im Build-Ordner des Spiels gegen Probe-Dateien aus, damit `--photo` sie ohne neuen Build zeigt.

Aufruf (normales Python 3, aus dem Repository-Wurzelverzeichnis):
    python tools/models/modell_im_bin_tauschen.py <bin-ordner> <ziel-name>=<quelldatei> [<ziel-name>=<quelldatei> ...]
    python tools/models/modell_im_bin_tauschen.py --zurueck <bin-ordner>

<bin-ordner> ist der Ordner mit SilverAndAsh.Game.exe (etwa src/SilverAndAsh.Game/bin/Debug/net10.0). Die Dateien landen in
<bin-ordner>/assets/models/, und models.sha256 dort wird neu geschrieben (das Spiel prueft jede Datei gegen die Liste).
Die Originale werden einmal als <name>.orig gesichert; --zurueck stellt alle wieder her. Nur der Build-Ordner aendert sich,
nie assets/ im Repository. Entstanden fuer Issue #1064 (Probestuecke, die im Spiel fotografiert werden).
"""
import hashlib
import os
import shutil
import sys


def liste_schreiben(ordner):
    zeilen = []
    for name in sorted(os.listdir(ordner)):
        if name.endswith((".glb", ".png")):
            with open(os.path.join(ordner, name), "rb") as f:
                daten = f.read()
            zeilen.append("%s %d %s" % (hashlib.sha256(daten).hexdigest(), len(daten), name))
    with open(os.path.join(ordner, "models.sha256"), "w", newline="\n") as f:
        f.write("\n".join(zeilen) + "\n")


def main(argv):
    if len(argv) >= 2 and argv[0] == "--zurueck":
        ordner = os.path.join(argv[1], "assets", "models")
        for name in os.listdir(ordner):
            if name.endswith(".orig"):
                shutil.copyfile(os.path.join(ordner, name), os.path.join(ordner, name[:-5]))
                os.remove(os.path.join(ordner, name))
        liste_schreiben(ordner)
        return 0
    if len(argv) < 2:
        print(__doc__)
        return 2
    ordner = os.path.join(argv[0], "assets", "models")
    for paar in argv[1:]:
        ziel, quelle = paar.split("=", 1)
        pfad = os.path.join(ordner, ziel)
        if os.path.exists(pfad) and not os.path.exists(pfad + ".orig"):
            shutil.copyfile(pfad, pfad + ".orig")
        shutil.copyfile(quelle, pfad)
    liste_schreiben(ordner)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
