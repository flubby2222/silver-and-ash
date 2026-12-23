"""Waffe und Hand zu einer Datei fuer das Rundum-Blatt zusammenstellen (Waffenraum, Stiel aufrecht, Ursprung am Griff).

  blender -b -t 2 --python design/proben/grafik/axthand-keule-peitsche-1379/kombi.py -- <ausgabeordner> [endung]
endung = "_r2" nimmt die Dateien der zweiten Runde.
Schreibt klinge.glb und keule_heute.glb (beide aus dem Spiel), keule_faust.glb und peitsche_faust.glb (Probe). Nur die
Manschette (arm_cuff), nicht der Unterarm, damit der Ausschnitt an der Hand bleibt.
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import nahkampf_haltung as NH       # noqa: E402

C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
AUFRECHT = Matrix.Rotation(-np.pi / 2, 4, "X")


def modell(n):
    return os.path.join(ROOT, "assets", "models", n)


def laden(pfad, nur=None, M=None, massstab=1.0):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    bpy.context.view_layer.update()
    M = np.eye(4) if M is None else M
    for o in list(set(bpy.data.objects) - vor):
        if o.type != "MESH" or (nur and not o.name.startswith(nur)):
            continue
        welt = o.matrix_world.copy()
        o.parent = None
        S = Matrix.Scale(massstab, 4)
        o.matrix_world = AUFRECHT @ C @ Matrix(np.asarray(M).T.tolist()) @ C.inverted() @ S @ welt
        o["behalten"] = 1


def datei(ziel):
    for o in list(bpy.data.objects):
        if not o.get("behalten"):
            bpy.data.objects.remove(o)
    bpy.ops.export_scene.gltf(filepath=ziel, export_format="GLB")
    print("KOMBI", ziel)


def neu():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def main():
    rest = sys.argv[sys.argv.index("--") + 1:]
    aus, endung = rest[0], rest[1] if len(rest) > 1 else ""
    os.makedirs(aus, exist_ok=True)
    neu()
    laden(modell("blade_fist.glb"))
    laden(modell("blade_fist_hand.glb"), nur="arm_cuff")
    datei(os.path.join(aus, "klinge.glb"))
    neu()
    laden(modell("club.glb"))
    laden(modell("club_hand.glb"), nur="arm_cuff", M=np.linalg.inv(NH.biegung()))   # Aermel im Waffenraum
    datei(os.path.join(aus, "keule_heute.glb"))
    for art, wname, name in (("club", "club.glb", "keule_faust.glb"), ("whip", "whip_rest.glb", "peitsche_faust.glb")):
        neu()
        eigen = os.path.join(HIER, "%s%s.glb" % (wname[:-4], endung))     # Probe-Variante der Waffe (knauf.py)
        laden(eigen if os.path.exists(eigen) else modell(wname), massstab=NH.datei_werte(art)[2])
        laden(os.path.join(HIER, "%s_faust%s.glb" % (art, endung)), nur="arm_cuff")
        datei(os.path.join(aus, name))


main()
