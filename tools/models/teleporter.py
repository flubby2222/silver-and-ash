"""Teleporter fuer das Spiel (Issue #1575, abgenommen: Entwurf B "Spiegelkreis"): drei Zustaende.

Geometrie, Texturen und gebackenes Licht kommen aus dem Entwurf unter design/proben/grafik/teleporter-1575/ (spiegelkreis.py,
bau.py). Fuer das Spiel fehlen die starren Flammenkoerper - es zeichnet bewegte Flammen ueber den Schalen
(TeleporterFlames in Core) -, und der ruhende Zustand ist um HELLER_RUHEND Stufen aufgehellt. Nichts heruntergeladen.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/teleporter.py
    python tools/models/checksums.py
Mit "-- --ordner ZIEL" schreibt das Skript woandershin (zum Vergleichen).

Ausgabe: assets/models/teleporter_locked, teleporter_unlocked und teleporter_in_use, je .glb und .png. Jede .glb hat die
Teile "body" (Platte, Sockel, Rahmen, Schalen) und "crystal" (die drei Spiegelglaeser; freigeschaltet ohne Laterne gezeichnet).
Koordinaten: Spiel-Achsen (x seitlich, y oben, z zur Schauseite), Meter, Ursprung Mitte der Platte am Boden.
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "grafik", "teleporter-1575"))
import bau  # noqa: E402
import spiegelkreis  # noqa: E402

# Dateiname im Spiel -> (Zustand des Entwurfs, Stufen heller).
HELLER_RUHEND = 1.5
ZUSTAENDE = {
    "teleporter_locked": ("ruhend", HELLER_RUHEND),
    "teleporter_unlocked": ("aktiv", 0.0),
    "teleporter_in_use": ("gebrauch", 0.0),
}


def main():
    arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(arg[arg.index("--ordner") + 1]) if "--ordner" in arg else os.path.join(ROOT, "assets", "models")
    for datei, (zustand, heller) in ZUSTAENDE.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        netz, maler, ohne = spiegelkreis.bauen(zustand, flammen=False, heller=heller)
        zahlen = bau.PB.bauen(netz, datei, bau.PALETTE, maler, ordner, ohne=ohne, schmutz=.16)
        print("STUECK", datei, {k: v for k, v in zahlen.items() if k != "objekte"})


main()
