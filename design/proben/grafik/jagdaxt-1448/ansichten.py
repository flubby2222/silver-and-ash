"""Ansichten von Nahkampfwaffen, aufrecht gestellt (Stiel +z der Datei nach oben), alle im selben Massstab nebeneinander.

  blender --background --python ansichten.py -- <aus.png> <hoehe px> <blick,blick,...> <modell.glb> [<modell.glb> ...]

blick = Azimut[:Hoehe] in Grad; 0 = Breitseite wie in der Ruhehaltung (Schneide rechts), 90 = auf die Schneide, 180 = andere Seite.
Je Blick eine Zeile, je Modell eine Spalte. Workbench-Studiolicht, Texturen ungefiltert.
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

aus, hoehe, blicke, *modelle = sys.argv[sys.argv.index("--") + 1:]
hoehe = int(hoehe)
SPANNE, BREIT = 0.62, 0.42                        # Bildhoehe/-breite in m
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sh = sc.display.shading
sh.light, sh.color_type, sh.show_cavity = "STUDIO", "TEXTURE", False
sc.display.render_aa = "OFF"
sc.view_settings.view_transform = "Standard"
sc.world = bpy.data.worlds.new("w")
sc.world.color = (0.02, 0.016, 0.02)
sc.render.resolution_x, sc.render.resolution_y = int(hoehe * BREIT / SPANNE), hoehe
sc.render.image_settings.file_format = "PNG"
gruppen = []
for p in modelle:
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(p))
    neu = [o for o in bpy.data.objects if o not in vorher]
    for o in neu:
        if o.parent is None:                      # Datei-z (Blender -y) nach oben, Datei +y (Blender z) zur Kamera (-y)
            o.matrix_world = Matrix(((-1, 0, 0, 0), (0, 0, -1, 0), (0, -1, 0, 0), (0, 0, 0, 1))) @ o.matrix_world
    gruppen.append(neu)
for im in bpy.data.images:
    pass
for m in bpy.data.materials:
    if m.node_tree:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE":
                n.interpolation = "Closest"
cam = bpy.data.objects.new("k", bpy.data.cameras.new("k"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.type, cam.data.ortho_scale = "ORTHO", SPANNE
tmp = tempfile.mkdtemp()
zeilen = []
for b in blicke.split(","):
    az, _, h = b.partition(":")
    az, h = math.radians(float(az)), math.radians(float(h or 0))
    d = Vector((math.sin(az) * math.cos(h), -math.cos(az) * math.cos(h), math.sin(h)))
    ziel = Vector((0, 0, 0.165))
    cam.location = ziel + d * 3
    cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    reihe = []
    for g in gruppen:
        for o in bpy.data.objects:
            if o != cam:
                o.hide_render = o not in g
        sc.render.filepath = os.path.join(tmp, "x.png")
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(sc.render.filepath)
        a = np.array(im.pixels[:]).reshape(im.size[1], im.size[0], 4)
        bpy.data.images.remove(im)
        reihe.append(a)
    zeilen.insert(0, np.concatenate(reihe, 1))
a = np.concatenate(zeilen, 0)
im = bpy.data.images.new("aus", a.shape[1], a.shape[0])
im.pixels = a.ravel()
im.filepath_raw, im.file_format = os.path.abspath(aus), "PNG"
im.save()
