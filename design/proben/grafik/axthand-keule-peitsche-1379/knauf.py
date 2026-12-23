"""Probe #1379 Runde 4: kleinerer Knauf an der Peitsche. Nur der Ring-Querschnitt des Knaufs wird schmaler, Laenge und
Griffstelle bleiben; die Spiel-Dateien unter assets/ werden nicht veraendert. Die Kopien liegen im Ordner der Haltung,
ansicht.py und tools/models/messbild.py nehmen sie dort anstelle der Spiel-Dateien.
  blender -b -t 2 --factory-startup --python knauf.py -- <zielordner> [--faktor 0.62]
"""
import os
import sys

import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), *[".."] * 4))
a = sys.argv[sys.argv.index("--") + 1:]
ZIEL = a[0]
FAKTOR = float(a[a.index("--faktor") + 1]) if "--faktor" in a else 0.62
GRENZE = 0.070                                            # Dateimass: alles hinter -GRENZE entlang des Stiels ist Knauf

for datei in ("whip_rest.glb", "whip_strike.glb"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", datei))
    bpy.context.view_layer.update()
    griff = next(o for o in bpy.data.objects if o.name.split(".")[0] == "handle")
    M, Mi = griff.matrix_world.copy(), griff.matrix_world.inverted()
    welt = [M @ v.co for v in griff.data.vertices]
    # Der Stiel laeuft in Blender entlang -Y (Spiel: +z)
    knauf = [i for i, p in enumerate(welt) if p.y > GRENZE]
    for i in knauf:
        p = welt[i]
        p.x *= FAKTOR
        p.z *= FAKTOR
        griff.data.vertices[i].co = Mi @ p
    print("MESS knauf", datei, "ecken", len(knauf), "faktor", FAKTOR, "stiel_y",
          round(min(p.y for p in welt), 4), round(max(p.y for p in welt), 4),
          "radius_knauf", round(max((welt[i].x ** 2 + welt[i].z ** 2) ** 0.5 for i in knauf), 4))
    bpy.ops.export_scene.gltf(filepath=os.path.join(ZIEL, datei), export_format="GLB", export_animations=False)
