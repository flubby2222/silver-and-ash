"""Nahbilder der fertigen Klingenhand mit Textur (Issue #1583).
Aufruf: blender --background --python ansichten.py -- <Modellordner> <Ausgabeordner> [Groesse]   -> <blick>.png"""
import math, os, sys
sys.dont_write_bytecode = True
import bpy
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
glb, aus, gross = os.path.abspath(a[0]), os.path.abspath(a[1]), int(a[2]) if len(a) > 2 else 560
os.makedirs(aus, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
for n in ("klinge_faust.glb", "klinge_aermel.glb"): bpy.ops.import_scene.gltf(filepath=os.path.join(glb, n))
B = lambda p: Vector((p[0], -p[2], p[1]))
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "FLAT"; sh.color_type = "TEXTURE"; sc.display.render_aa = "OFF"
for o in sc.objects:
    if o.type == "MESH":
        for m in o.data.materials:
            for k in m.node_tree.nodes:
                if k.type == "TEX_IMAGE": k.interpolation = "Closest"
w = bpy.data.worlds.new("w"); sc.world = w; sh.background_type = "VIEWPORT"; sh.background_color = (.045, .045, .06)
sc.view_settings.view_transform = "Standard"
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start = .001; cam.data.angle = math.radians(28)
sc.render.resolution_x = sc.render.resolution_y = gross
mitte = Vector(B((-0.012, 0.008, -0.045)))
for blick, v in (("daumen", (-.35, -.30, .25)), ("finger", (.38, -.33, .08)), ("ruecken", (.12, .52, .02)), ("vorn", (.12, -.25, .45)), ("unten", (.1, -.5, -.25)), ("innen", (-.1, -.55, .05))):
    cam.location = mitte + B(v); cam.rotation_euler = (mitte - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(aus, blick + ".png"); bpy.ops.render.render(write_still=True)
