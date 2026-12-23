"""Rendert die fertige Wurfhand mit Textur und Messern (Issue #1452): oben Ruhe, unten offene Hand, je vorn, Seite, hinten, schraeg oben.
Aufruf: blender --background --python ansichten.py -- <Ordner aus bauen.py> <a|b> <Ausgabeordner>   (Dateien <fassung>-<0|2>-<blick>.png)"""
import math, os, re, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Matrix, Vector
import wurfhand as WH, haltungen as HL

glb, fassung, aus = sys.argv[sys.argv.index("--") + 1:][:3]
os.makedirs(aus, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
B = lambda p: Vector((p[0], -p[2], p[1]))
UM = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # Datei -> Blender


def lade(pfad):
    alt = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=pfad)
    return {o.name.split(".")[0]: o for o in bpy.data.objects if o not in alt and o.type == "MESH"}


teile = lade(os.path.join(glb, "knife_throw_hand_%s.glb" % fassung))
messer = []
for zeile in open(os.path.join(glb, "messer_%s.txt" % fassung)):
    z = [float(x) for x in re.findall(r"-?\d+\.\d+", zeile)]
    lage = Matrix([z[i:i + 4] for i in range(0, 16, 4)]).transposed()        # Zeilen- in Spaltenschreibweise
    lage = Matrix.Translation(HL.GELENK) @ lage
    o = lade(os.path.join(WH.WURZEL, "assets", "models", "throwing_knife.glb"))["knife"]
    o.matrix_world = UM @ lage @ UM.inverted() @ o.matrix_world
    messer.append(o)
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "FLAT"; sh.color_type = "TEXTURE"
sc.display.render_aa = "OFF"
for i in bpy.data.images: i.colorspace_settings.name = "sRGB"
w = bpy.data.worlds.new("w"); sc.world = w; sh.background_type = "VIEWPORT"; sh.background_color = (.045, .045, .06)
sc.view_settings.view_transform = "Standard"
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start = .001; cam.data.angle = math.radians(30)
sc.render.resolution_x = sc.render.resolution_y = 560
mitte = np.asarray(HL.GELENK) + (0.045, 0.045, 0.0)
for nr in (0, 2):
    for name, o in teile.items(): o.hide_render = name.startswith("hand") and name != "hand%d" % nr
    messer[0].hide_render = nr == 2
    for blick, v in (("vorn", (0, .05, .5)), ("seite", (.5, .05, 0)), ("hinten", (0, .05, -.5)), ("oben", (.22, .4, -.2))):
        cam.location = B(mitte + np.array(v)); cam.rotation_euler = (B(mitte) - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(aus, "%s-%d-%s.png" % (fassung, nr, blick)); bpy.ops.render.render(write_still=True)
