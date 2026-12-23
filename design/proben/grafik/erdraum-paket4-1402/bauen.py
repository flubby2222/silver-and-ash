"""Probestueck Erdraum (Issue #1402): Holzverbau-Teile als .glb mit eigenem Atlas nach modelle/.

Aufruf (aus dem Repository-Wurzelverzeichnis), nach tools/textures/erdraum.py:
    blender -b -t 2 --python design/proben/grafik/erdraum-paket4-1402/bauen.py

Bausteine: tools/models/holzverbau.py. Ausgabe: modelle/erd_<teil>.glb + .png. Alles per Skript mit festem Seed.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bpy  # noqa: E402

import holzverbau as HV  # noqa: E402
from psx import export_glb, export_material, save_image  # noqa: E402

ZIEL = os.path.join(HERE, "modelle")
S = 6.0                                                        # Raumtiefe des Geheimraums "nook" (3 Zellen)


def vier(x0, x1, y0, y1, z0, z1):
    """Ebenes Viereck aus zwei Grenzwerten je Achse (eine Achse hat gleiche Werte)."""
    import numpy as np
    if x0 == x1:
        p = [(x0, y0, z0), (x0, y1, z0), (x0, y1, z1), (x0, y0, z1)]
    elif y0 == y1:
        p = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]
    else:
        p = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)]
    return [np.array(q, float) for q in p]


def verdecker_joch(h, s=S):
    return [vier(-1, 1, 0, h, 0, 0), vier(-1, 1, 0, h, s, s), vier(-1, 1, 0, 0, 0, s), vier(-1, 1, h, h, 0, s)]


def teile():
    """Name -> (Bau, Texeldichte, Verdecker, Strahlweite)."""
    out = {}
    for h, tag in ((3.5, "h35"), (4.0, "h40"), (4.5, "h45")):
        out["joch_" + tag] = (HV.joch(S, h, seed=1), 64.0, verdecker_joch(h), 0.3)
    out["tuerstock"] = (HV.tuerstock(), 64.0,
                        [vier(-1, -1, 0, 3.0, -0.6, 0.6), vier(1, 1, 0, 3.0, -0.6, 0.6), vier(-1, 1, 0, 0, -0.6, 0.6)], 0.3)
    caps = [vier(-0.14, 0.14, 3.93, 3.93, 0, S), vier(1.86, 2.14, 3.93, 3.93, 0, S), vier(-1, 3, 4.0, 4.0, 0, S)]
    out["deckenverzug_2m"] = (HV.deckenverzug(2.0, 4.0, S, seed=5), 48.0, caps, 0.2)
    out["wandverzug_2m"] = (HV.wandverzug(2.0, ((0.55, 0.26), (1.65, 0.22), (2.9, 0.24))), 48.0,
                            [vier(-1, 3, 0, 4, 0, 0), vier(-1, 3, 0, 0, 0, 1)], 0.2)
    out["erdhaufen"] = (HV.erdhaufen(), 48.0, [vier(-1, 1, 0, 1, 0, 0), vier(-1, 1, 0, 0, 0, 1)], 0.2)
    out["wurzeln"] = (HV.wurzeln(), 48.0, [vier(-1, 1, 0, 0, -1, 1)], 0.15)
    out["bruchkante"] = (HV.bruchkante(), 64.0, [vier(-1, 1, 0, 0, -1, 1)], 0.25)
    return out


def bauen(name, bau, dichte, verdecker, weite, ziel, schattierung=True):
    bild, infos = HV.malen(bau, dichte, verdecker, schattierung=schattierung, bvh_weite=weite)
    voll = "erd_" + name
    img = save_image(voll, bild, os.path.join(ziel, voll + ".png"))
    coll = bpy.data.collections.new(voll)
    bpy.context.scene.collection.children.link(coll)
    ob = HV.objekte(bau, infos, export_material(voll, img), coll, voll)
    return ob


def main():
    os.makedirs(ZIEL, exist_ok=True)
    for name, (bau, dichte, verdecker, weite) in teile().items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        ob = bauen(name, bau, dichte, verdecker, weite, ZIEL)
        export_glb([ob], os.path.join(ZIEL, "erd_" + name + ".glb"))
        print("TRIS", name, len(ob.data.polygons))


if __name__ == "__main__":
    main()
