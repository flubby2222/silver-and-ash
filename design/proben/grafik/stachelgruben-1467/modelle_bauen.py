"""Probestueck Stachelgrube und Bruecke (Issue #1467): baut die Modelle (.glb) und ihre Atlanten.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -t 2 --python design/proben/grafik/stachelgruben-1467/modelle_bauen.py -- [Namen ...]
Ohne Namen alle. `--ohne <Ordner>` backt ohne Schattierung (nur fuer das Vergleichsblatt).
Formen: grube_bausteine.py, Atlas und Schattierung: tools/models/bauteil_kit.py. Nichts davon ist im Spiel.
"""

import os
import sys
import time

import bpy

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), HIER]

import bauteil_kit as kit  # noqa: E402
import grube_bausteine as gb  # noqa: E402
import psx  # noqa: E402


def umfeld(name):
    """Nachbarteile, die beim Backen Schatten werfen."""
    if name == "grube_rand":
        return [gb.grube_rand().dreiecke((x, 0, 0)) for x in (-2, 2)]
    return []


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner, schatten = os.path.join(HIER, "modelle"), True
    if "--ohne" in argv:
        i = argv.index("--ohne")
        ordner, schatten = os.path.abspath(argv[i + 1]), False
        del argv[i:i + 2]
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = gb.alle()
    for name in argv or liste:
        t = time.time()
        st = liste[name]()
        bild, uv, netze, bericht = kit.backen(st, umfeld(name), boden=True, schattierung=schatten)
        im = psx.save_image(name, bild, os.path.join(ordner, name + ".png"))
        me = kit.netz(st, uv, netze, name)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(psx.export_material(name, im))
        psx.export_glb([o], os.path.join(ordner, name + ".glb"))
        o.select_set(False)
        bpy.data.objects.remove(o)
        print("Modell: %-26s %4d Dreiecke, Atlas %3d x %3d, %2d Farben, %.0f s"
              % (name, len(me.polygons), *bericht["atlas"], bericht["farben"], time.time() - t), flush=True)


if __name__ == "__main__":
    main()
