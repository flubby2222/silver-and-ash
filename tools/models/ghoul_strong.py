"""Starker Ghul (dieselbe Anatomie, dazu Buckel mit Knochenkamm, Fassung C aus #333): Modell und Textur nach
assets/models/ (ghoul_strong.glb, ghoul_strong.png). Es entsteht in der Groesse des normalen Ghuls; das Spiel zeichnet es
mit variants.ghoul.sizeFactor aus assets/balance.json.

Aufruf (aus dem Repository-Wurzelverzeichnis; optional -- --ausgabe <Ordner> --ohne-schattierung):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/ghoul_strong.py

Herkunft: alles per Skript, nichts heruntergeladen. Die Bauteile stehen in tools/models/ghul_bau.py.
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ghul_bau  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out = args[args.index("--ausgabe") + 1] if "--ausgabe" in args else os.path.join(ghul_bau.ROOT, "assets", "models")
ghul_bau.baue("ghoul_strong", True, os.path.abspath(out), "--ohne-schattierung" not in args)
