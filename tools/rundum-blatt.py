"""Rundum-Blatt: rendert ein GLB-Modell aus 8 Richtungen (je 45 Grad) mit gleicher Kamera und gleichem Licht
und fuegt die Ansichten zu einem Blatt (4 x 2) zusammen.

Aufruf:
  blender --background --python tools/rundum-blatt.py -- <modell.glb> <ausgabeordner>
      [--mirror] [--width 700] [--height 1000] [--name rundum_blatt.png] [--keep-single]

  --mirror       Bilder waagerecht spiegeln (das Spiel rechnet linkshaendig; so sieht das Blatt aus wie im Spiel)
  --keep-single  die acht Einzelbilder (ansicht_000.png ...) im Ausgabeordner behalten
Das Modell steht in glTF-Achsen (y oben, z vorn); die Vorderansicht ist das erste Bild links oben.
"""
import argparse
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("out")
ap.add_argument("--mirror", action="store_true")
ap.add_argument("--width", type=int, default=700)
ap.add_argument("--height", type=int, default=1000)
ap.add_argument("--name", default="rundum_blatt.png")
ap.add_argument("--keep-single", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.out = os.path.abspath(args.out)
args.glb = os.path.abspath(args.glb)
os.makedirs(args.out, exist_ok=True)
W, H = args.width, args.height

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=args.glb)
objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
mn = Vector((1e9,) * 3)
mx = Vector((-1e9,) * 3)
for o in objs:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        mn = Vector(map(min, mn, w))
        mx = Vector(map(max, mx, w))
ctr = (mn + mx) / 2
h = mx.z - mn.z

sc = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.film_transparent = False
sc.view_settings.view_transform = "Standard"

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.55, 0.56, 0.6, 1)
bg.inputs[1].default_value = 0.9

bpy.ops.mesh.primitive_plane_add(size=20, location=(ctr.x, ctr.y, mn.z))
fl = bpy.context.object
m = bpy.data.materials.new("boden")
m.use_nodes = True
m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.5, 0.5, 0.52, 1)
fl.data.materials.append(m)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = h * 1.12
cam = bpy.data.objects.new("cam", cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
rig = bpy.data.objects.new("rig", None)
sc.collection.objects.link(rig)
rig.location = ctr


def light(name, kind, energy, loc, size=3):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    if kind == "AREA":
        d.size = size
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = ctr + Vector(loc)
    o.rotation_euler = (ctr - o.location).to_track_quat("-Z", "Y").to_euler()
    o.parent = rig
    o.matrix_parent_inverse = rig.matrix_world.inverted()


# Das Licht dreht mit der Kamera: jede Ansicht gleich ausgeleuchtet
light("key", "AREA", 900, (-3.0, -4.0, 2.5), 4)
light("fill", "AREA", 400, (3.5, -3.0, 0.5), 5)
light("rim", "AREA", 600, (0.5, 4.0, 2.5), 3)
light("top", "AREA", 250, (0, 0, 5), 4)

cam.parent = rig
tmp = args.out if args.keep_single else tempfile.mkdtemp()
tiles = []
for i in range(8):
    rig.rotation_euler = (0, 0, math.radians(i * 45))
    cam.location = Vector((0, -8, 0))
    cam.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.view_layer.update()
    p = os.path.join(tmp, "ansicht_%03d.png" % (i * 45))
    sc.render.filepath = p
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(p)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
    if args.mirror:
        a = a[:, ::-1]
    tiles.append(a)
row1 = np.concatenate(tiles[0:4], axis=1)
row2 = np.concatenate(tiles[4:8], axis=1)
sheet = np.concatenate([row2, row1], axis=0)  # Blender-Bilder stehen auf dem Kopf (unten zuerst)
im = bpy.data.images.new("blatt", W * 4, H * 2)
im.pixels = sheet.ravel()
im.filepath_raw = os.path.join(args.out, args.name)
im.file_format = "PNG"
im.save()
print("BLATT", im.filepath_raw)
