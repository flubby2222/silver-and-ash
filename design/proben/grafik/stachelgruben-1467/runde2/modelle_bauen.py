"""Runde 2 der Probe #1467: baut die Modelle (.glb) und ihre Atlanten nach ./modelle (oder `--aus <Ordner>`).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -t 4 --python design/proben/grafik/stachelgruben-1467/runde2/modelle_bauen.py -- [Namen ...]
Ohne Namen alle. `--ohne <Ordner>` backt ohne Schattierung (nur fuer Vergleiche). Tiefe: Umgebungsvariable GRUBE_TIEF.
"""

import os
import sys
import time

import bpy

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", ".."))
sys.path[:0] = [os.path.join(ROOT, "tools", "models"), HIER]

import bauteil_kit as kit  # noqa: E402
import grube_tief as gt  # noqa: E402
import psx  # noqa: E402


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner, schatten = os.path.join(HIER, "modelle"), True
    for schalter in ("--ohne", "--aus"):
        if schalter in argv:
            i = argv.index(schalter)
            ordner, schatten = os.path.abspath(argv[i + 1]), schalter == "--aus"
            del argv[i:i + 2]
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = gt.alle()
    for name in argv or liste:
        t = time.time()
        st = liste[name]()
        bild, uv, netze, bericht = kit.backen(st, gt.umfeld(name), boden=True, schattierung=schatten)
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
