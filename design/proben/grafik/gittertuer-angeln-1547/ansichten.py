"""Ansichten der Gittertür im Spiellicht (psx.py), jeweils vorher (Runde 1) links und nachher rechts (#1547).

Aufruf: blender --background --python-exit-code 1 --python ansichten.py [-- --ordner ZIEL]
Schreibt ansicht_vorn/hinten/seite/schraeg.png und angel_zu.png / angel_offen.png (Nahansichten des oberen Bands).
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
import psx  # noqa: E402

VORHER = os.path.join(HIER, "..", "props-paket3-1473", "modell", "gittertuer.glb")
NACHHER = os.path.join(HIER, "modell", "gittertuer.glb")
RAHMEN = os.path.join(WURZEL, "assets", "models", "door_frame_locked_a.glb")
ALT_ACHSE, NEU_ACHSE = (0.846, -0.065), (0.835, -0.07)     # glTF (x, z); Blender: y = -z
BEWEGT = ("leaf", "lock", "lockcase", "bolt", "bail", "padlock")


def laden(pfad):
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    netze = []
    for o in [o for o in bpy.data.objects if o not in vorher]:
        if o.type != "MESH":
            continue
        welt = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = welt
        for i, m in enumerate(o.data.materials):
            bild = next(n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image)
            o.data.materials[i] = psx.pass_material(m.name, bild)
        netze.append(o)
    return netze


def drehen(netze, achse, grad):
    """Der Fluegel samt Schloss um die Achse, vom Spieler weg."""
    mitte = Matrix.Translation((achse[0], -achse[1], 0))
    for o in netze:
        if o.name.split(".")[0] in BEWEGT:
            o["ruhe"] = o.get("ruhe") or [w for zeile in o.matrix_world for w in zeile]
            ruhe = Matrix([o["ruhe"][4 * i:4 * i + 4] for i in range(4)])
            o.matrix_world = mitte @ Matrix.Rotation(math.radians(-grad), 4, "Z") @ mitte.inverted() @ ruhe
    bpy.context.view_layer.update()
    for o in netze:
        psx.write_light(o)


def main():
    ordner = HIER
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        if "--ordner" in args:
            ordner = os.path.abspath(args[args.index("--ordner") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    psx.setup_render(560, 640)
    kamera = psx.camera()
    modelle = [(laden(VORHER), ALT_ACHSE), (laden(NACHHER), NEU_ACHSE)]
    rahmen = laden(RAHMEN)
    bpy.context.view_layer.update()
    for o in rahmen:
        psx.write_light(o)

    def bild(name, ort, ziel, grad=0.0, winkel=60, ortho=None, mit_rahmen=True, nah=0.02):
        kacheln = []
        for netze, achse in modelle:
            drehen(netze, achse, grad)
            if ortho:
                kamera.data.type, kamera.data.ortho_scale = "ORTHO", ortho
            else:
                kamera.data.type, kamera.data.angle_y = "PERSP", math.radians(winkel)
            kamera.data.clip_start = nah
            psx.aim(kamera, Vector(ort), Vector(ziel))
            sichtbar = set(netze) | (set(rahmen) if mit_rahmen else set())
            pic = psx.compose(psx.render_passes("%s_%d" % (name, os.getpid()), sichtbar), "spiel")
            kacheln.append(pic)
        psx.save_png(psx.side_by_side(kacheln, gap=10), os.path.join(ordner, name + ".png"))

    bild("ansicht_vorn", (0, -3.6, 1.6), (0, 0, 1.62))
    bild("ansicht_hinten", (0, 3.6, 1.6), (0, 0, 1.62))
    bild("ansicht_seite", (4.0, 0, 1.6), (0, 0, 1.6), mit_rahmen=False)
    bild("ansicht_schraeg", (-1.6, 2.6, 3.9), (0.1, 0, 1.35))
    bild("angel_zu", (0.36, 0.62, 1.92), (0.84, 0.06, 1.64), winkel=45)
    bild("angel_offen", (0.50, -0.42, 2.16), (0.82, 0.10, 1.63), grad=85, winkel=45)
    bild("angel_oben_zu", (0.72, 0.09, 2.9), (0.72, 0.09, 1.0), ortho=0.6, nah=1.1)
    bild("angel_oben_offen", (0.72, 0.09, 2.9), (0.72, 0.09, 1.0), grad=85, ortho=0.6, nah=1.1)


if __name__ == "__main__":
    main()
