"""Ansichten-Blatt fuer Waffenmodelle: gleiche Kamera, gleicher Massstab, Helligkeit wie im Spiel (Textur x Helligkeit je
Richtung der Normalen, wie SmoothShading; ohne Laterne und Nebel), Texel ungefiltert.

Anders als tools/rundum-blatt.py (Lichter fuer menschengrosse Figuren, ueberstrahlt kleine Modelle) ohne Lampen. Issue #1378.

Aufruf:
  blender --background --python-exit-code 1 --python tools/models/waffen_ansichten.py -- <blatt.png> <a.glb> [<b.glb> ...]
      [--ansichten 90,270,0,180,130:35] [--breite 560] [--hoehe 280] [--meter 0.62]
Je Modell eine Zeile. Ansicht = Azimut[:Hoehenwinkel] in Grad: 0 = auf die Muendung, 90 = Seite +x, 180 = von hinten.
--meter = Bildbreite in Metern, fuer alle Bilder gleich. Die Bilder sind gespiegelt wie im Spiel (linkshaendig).
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("aus")
ap.add_argument("glb", nargs="+")
ap.add_argument("--ansichten", default="90,270,0,180,130:35")
ap.add_argument("--breite", type=int, default=560)
ap.add_argument("--hoehe", type=int, default=280)
ap.add_argument("--meter", type=float, default=0.62)
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
a.aus = os.path.abspath(a.aus)                       # Blender loest relative Ausgabepfade sonst anders auf
HELL = {"x": (0.80, 0.80), "auf": 1.0, "ab": 0.55, "z": (0.90, 0.90)}           # Naeherung an die Werte je Richtung im Spiel

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 4
sc.cycles.device = "CPU"
sc.render.threads_mode, sc.render.threads = "FIXED", 4
sc.render.resolution_x, sc.render.resolution_y = a.breite, a.hoehe
sc.view_settings.view_transform = "Raw"
sc.world = bpy.data.worlds.new("w")
sc.world.use_nodes = True
sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.15, 0.17, 1)
kam = bpy.data.objects.new("k", bpy.data.cameras.new("k"))
kam.data.type, kam.data.ortho_scale = "ORTHO", a.meter
sc.collection.objects.link(kam)
sc.camera = kam


def material(m):
    """Bild ungefiltert x Eckenfarbe als reines Leuchten."""
    t = m.node_tree
    bild = next(n.image for n in t.nodes if n.type == "TEX_IMAGE")
    bild.colorspace_settings.name = "Non-Color"
    t.nodes.clear()
    tex, ecke, mal = t.nodes.new("ShaderNodeTexImage"), t.nodes.new("ShaderNodeVertexColor"), t.nodes.new("ShaderNodeVectorMath")
    tex.image, tex.interpolation, ecke.layer_name, mal.operation = bild, "Closest", "hell", "MULTIPLY"
    aus, em = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeEmission")
    t.links.new(tex.outputs[0], mal.inputs[0])
    t.links.new(ecke.outputs[0], mal.inputs[1])
    t.links.new(mal.outputs[0], em.inputs[0])
    t.links.new(em.outputs[0], aus.inputs[0])


zeilen = []
for pfad in a.glb:
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in vorher]
    netze = [o for o in neu if o.type == "MESH"]
    for m in {s.material for o in netze for s in o.material_slots}:
        material(m)
    ecken = []
    bpy.context.view_layer.update()
    for o in netze:
        f = o.data.color_attributes.new("hell", "FLOAT_COLOR", "CORNER")
        for i, n in enumerate(o.data.corner_normals):
            n = (o.matrix_world.to_3x3() @ n.vector).normalized()                # Blender: z oben, -y vorn
            h = n.x ** 2 * HELL["x"][0] + n.z ** 2 * HELL["auf" if n.z > 0 else "ab"] + n.y ** 2 * HELL["z"][0]
            f.data[i].color = (h, h, h, 1)
        ecken += [o.matrix_world @ v.co for v in o.data.vertices]
    e = np.array(ecken)
    mitte = Vector((e.min(0) + e.max(0)) / 2)
    reihe = []
    for an in a.ansichten.split(","):
        az, _, ho = an.partition(":")
        az, ho = math.radians(float(az)), math.radians(float(ho or 0))
        r = Vector((math.sin(az) * math.cos(ho), -math.cos(az) * math.cos(ho), math.sin(ho)))
        kam.matrix_world = Matrix.Translation(mitte + r * 2) @ r.to_track_quat("Z", "Y").to_matrix().to_4x4()
        sc.render.filepath = a.aus + ".teil.png"
        bpy.ops.render.render(write_still=True)
        b = bpy.data.images.load(sc.render.filepath, check_existing=False)
        b.colorspace_settings.name = "Non-Color"
        p = np.array(b.pixels[:]).reshape(a.hoehe, a.breite, -1)[:, ::-1, :4]     # gespiegelt wie im Spiel
        bpy.data.images.remove(b)
        reihe.append(p)
    zeilen.insert(0, np.concatenate(reihe, 1))
    for o in neu:
        bpy.data.objects.remove(o)
blatt = np.concatenate(zeilen, 0)
blatt[..., 3] = 1
b = bpy.data.images.new("blatt", blatt.shape[1], blatt.shape[0])
b.colorspace_settings.name = "Non-Color"
b.pixels = blatt.ravel()
b.filepath_raw, b.file_format = a.aus, "PNG"
b.save()
os.remove(a.aus + ".teil.png")
print("BLATT", a.aus, blatt.shape)
