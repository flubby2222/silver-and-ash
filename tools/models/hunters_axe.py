"""Jagdaxt des Jaegers (Hunter's Axe, Stufe Royal), Fassung "A mit Haken" aus dem Probestueck zu Issue #1448

Erzeuger fuer das Spiel (Issue #1541): ein Knoten "axe" mit Drehpunkt am Griff, Stiel entlang +z, Schneide nach -x,
Massstab 1,8 eingebacken, Textur 128 x 128 ohne Filterung. Ohne Hand: Die Faust ist ein eigenes Modell (melee_fist.py),
der Aermel ebenso (fist_sleeve.py); dieselbe Axtdatei liegt als Beute am Boden und steht auf der Karte.

Das Skript kopiert die Formen nicht, es laedt sie aus dem abgenommenen Probestueck
design/proben/grafik/jagdaxt-1448/jagdaxt.py. Bevor es etwas schreibt, baut es die Fassung einmal genau so wie die Probe
und vergleicht das Ergebnis Byte fuer Byte mit der abgenommenen Datei jagdaxt_a.glb; weicht es ab, bricht es ab. Die
Spieldatei unterscheidet sich davon nur im Namen des Bildes und des Materials ("hunters_axe" statt "jagdaxt_a").

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/hunters_axe.py

Schreibt assets/models/hunters_axe.glb und assets/models/hunters_axe.png. Danach: python tools/models/checksums.py.
Herkunft: alles per Skript, nichts heruntergeladen. Die Vorgaengerin (C3 "Schartig", #201/#776) liegt weiter unter
design/proben/grafik/hunters-axe-201/.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PROBE = os.path.join(ROOT, "design", "proben", "grafik", "jagdaxt-1448")
OUT_DIR = os.path.join(ROOT, "assets", "models")
NAME = "hunters_axe"

sys.path[:0] = [HERE, PROBE]
import jagdaxt  # noqa: E402


def inhalt(pfad):
    with open(pfad, "rb") as f:
        return f.read()


def main():
    with tempfile.TemporaryDirectory(dir=ROOT) as ordner:
        jagdaxt.ausgeben("a", ordner)
        if inhalt(os.path.join(ordner, "jagdaxt_a.glb")) != inhalt(os.path.join(PROBE, "jagdaxt_a.glb")):
            raise SystemExit("FEHLER: weicht von der abgenommenen Probe jagdaxt-1448/jagdaxt_a.glb ab")
        print("Byte-gleich zur abgenommenen Probe jagdaxt_a.glb")
    jagdaxt.ausgeben("a", OUT_DIR, name=NAME)


if __name__ == "__main__":
    main()
