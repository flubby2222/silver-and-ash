"""Zaehlt die Dreiecke eines GLB-Modells je Teil und je Gruppe (Namensanfang).

Aufruf:
  blender --background --python tools/models/dreiecke_zaehlen.py -- <modell.glb> [gruppe ...]
Beispiel:
  blender --background --python tools/models/dreiecke_zaehlen.py -- figur.glb hair hand
Gibt je Teil "TRIS <name> <zahl>", je Gruppe "GRUPPE <anfang> <summe>" und "GESAMT <summe>" aus.
"""
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if not args:
    print("Aufruf: blender --background --python dreiecke_zaehlen.py -- <modell.glb> [gruppe ...]")
    sys.exit(1)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=args[0])
tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"}
for k in sorted(tris):
    print("TRIS", k, tris[k])
for g in args[1:]:
    print("GRUPPE", g, sum(v for k, v in tris.items() if k.startswith(g)))
print("GESAMT", sum(tris.values()))
