"""Probestueck Saeulen und Wandstuetzen (Issue #1522): baut die neuen Modelle (.glb) und ihre Atlanten nach modelle/.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -t 2 --python-exit-code 1 --python design/proben/grafik/saeulen-1522/modelle_bauen.py -- [Namen ...]
Ohne Namen alle. Formen: tools/models/saeulen_bausteine.py, Atlas und Schattierung: tools/models/bauteil_kit.py.
Die Stuecke aus #1401 (Rundsaeule, Buendelpfeiler, Halbsaeule) werden nicht neu gebaut, die Bilder lesen sie aus jenem Ordner.
"""

import os
import sys

import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))

import bauteil_kit as kit  # noqa: E402
import psx  # noqa: E402
import saeulen_bausteine as sb  # noqa: E402

# Wand hinter den Konsolen: nur fuers Backen der Verdeckung
WAND = np.array([[(-2, -3, 0), (2, -3, 0), (2, 1, 0)], [(-2, -3, 0), (2, 1, 0), (-2, 1, 0)]], float)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.join(HIER, "modelle")
    os.makedirs(ordner, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = sb.alle()
    for name in argv or liste:
        bau, steht = liste[name]
        st = bau()
        bild, uv, netze, bericht = kit.backen(st, [WAND] if not steht else [], boden=steht)
        im = psx.save_image(name, bild, os.path.join(ordner, name + ".png"))
        me = kit.netz(st, uv, netze, name)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(psx.export_material(name, im))
        psx.export_glb([o], os.path.join(ordner, name + ".glb"))
        g = np.array([tuple(psx.to_game(v.co)) for v in me.vertices])
        lo, hi = g.min(0), g.max(0)
        print("Modell: %-22s %4d Dreiecke, Atlas %3d x %3d, %2d Farben, x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f"
              % (name, len(me.polygons), *bericht["atlas"], bericht["farben"], lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]), flush=True)


if __name__ == "__main__":
    main()
