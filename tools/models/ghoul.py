"""Ghul (ein Toter, der auf Haenden und Zehen kriecht): Modell und Textur nach assets/models/ (ghoul.glb, ghoul.png).

Aufruf (aus dem Repository-Wurzelverzeichnis; optional -- --ausgabe <Ordner> --ohne-schattierung):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/ghoul.py

Herkunft: alles per Skript, nichts heruntergeladen. Die Bauteile stehen in tools/models/ghul_bau.py.
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ghul_bau  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out = args[args.index("--ausgabe") + 1] if "--ausgabe" in args else os.path.join(ghul_bau.ROOT, "assets", "models")
ghul_bau.baue("ghoul", False, os.path.abspath(out), "--ohne-schattierung" not in args)
