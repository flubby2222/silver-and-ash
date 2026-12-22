"""Vergleichsblatt zur Nachtexturierung (Issue #1378): je Zeile eine Waffe, Spalten: Vorher | Nachher | Vorlage A | Vorlage B.
Gleiche Kamera, gleiches Licht, gleicher Massstab (orthografisch, feste Bildhoehe), jedes Modell auf seine Mitte gesetzt.

Aufruf (TEMP/TMP auf einen Zwischenordner setzen):
    blender --background --python tools/models/nachtextur_blatt.py -- <ordner mit den neuen glb> <ausgabe.png> [--az 120 --el 22]
Zeilen siehe ZEILEN. Spaltenbeschriftung steht nicht im Bild (Reihenfolge links nach rechts: Vorher, Nachher, Vorlagen).
Zusatz: --textur <ausgabe.png> schreibt alt und neu der Texturen untereinander (vierfach vergroessert, ohne Filterung).
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
MODELS = os.path.join(ROOT, "assets", "models")
argv = sys.argv[sys.argv.index("--") + 1:]
NEU, OUT = os.path.abspath(argv[0]), os.path.abspath(argv[1])
AZ = float(argv[argv.index("--az") + 1]) if "--az" in argv else 120.0
EL = float(argv[argv.index("--el") + 1]) if "--el" in argv else 22.0
TEXOUT = os.path.abspath(argv[argv.index("--textur") + 1]) if "--textur" in argv else ""

ZEILEN = [
    ("rifle", ["pistol", "club"]),
    ("blunderbuss", ["pistol", "club"]),
    ("throwing_knife", ["blade_whole", "pistol"]),
    ("stake_crossbow_loaded", ["pistol", "whip_rest"]),
    ("stake_crossbow_relaxed", ["pistol", "whip_rest"]),
    ("hunters_axe", ["club", "pistol"]),
]
W, H = 330, 270
SCALE_VIEW = 0.62                      # sichtbare Bildhoehe in Metern

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.10, 0.09, 0.12, 1)
bg.inputs[1].default_value = 1.0

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = SCALE_VIEW
cam = bpy.data.objects.new("cam", cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
rig = bpy.data.objects.new("rig", None)
sc.collection.objects.link(rig)


def light(name, energy, loc, size):
    d = bpy.data.lights.new(name, "AREA")
    d.energy, d.size = energy, size
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = Vector(loc)
    o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    o.parent = rig


light("key", 500, (-3.0, -4.0, 2.5), 4)
light("fill", 220, (3.5, -3.0, 0.5), 5)
light("rim", 320, (0.5, 4.0, 2.5), 3)
light("top", 140, (0, 0, 5), 4)
e = math.radians(EL)
cam.location = Vector((0, -8 * math.cos(e), 8 * math.sin(e)))
cam.rotation_euler = (math.radians(90) - e, 0, 0)
cam.parent = rig
rig.rotation_euler = (0, 0, math.radians(AZ))
tmp = tempfile.mkdtemp()


def pfad(name, neu):
    p = os.path.join(NEU, name + ".glb") if neu else os.path.join(MODELS, name + ".glb")
    return p


def render(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.context.scene.objects if o not in before]
    meshes = [o for o in objs if o.type == "MESH"]
    mn, mx = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in meshes:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn, mx = Vector(map(min, mn, w)), Vector(map(max, mx, w))
    ctr = (mn + mx) / 2
    rig.location = Vector((0, 0, 0))
    for o in objs:
        if o.parent is None:
            o.location -= ctr
    bpy.context.view_layer.update()
    p = os.path.join(tmp, "x.png")
    sc.render.filepath = p
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(p)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4).copy()
    bpy.data.images.remove(img)
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    return a


rows = []
for name, vorlagen in ZEILEN:
    tiles = [render(pfad(name, False)), render(pfad(name, True))] + [render(pfad(v, False)) for v in vorlagen]
    rows.append(np.concatenate(tiles, axis=1))
sheet = np.concatenate(rows[::-1], axis=0)
im = bpy.data.images.new("blatt", sheet.shape[1], sheet.shape[0])
im.pixels = sheet.ravel()
im.filepath_raw = OUT
im.file_format = "PNG"
im.save()
print("BLATT", OUT)

if TEXOUT:
    pairs = [("long_weapons", "long_weapons"), ("stake_crossbow", "stake_crossbow"), ("throwing_knife", "throwing_knife"),
             ("hunters_axe", "hunters_axe")]
    cols = []
    for n, _ in pairs:
        a = bpy.data.images.load(os.path.join(MODELS, n + ".png"))
        b = bpy.data.images.load(os.path.join(NEU, n + ".png"))
        pa = np.array(a.pixels[:], dtype=np.float32).reshape(128, 128, 4)
        pb = np.array(b.pixels[:], dtype=np.float32).reshape(128, 128, 4)
        cols.append(np.concatenate([pb, pa], axis=0))          # Blender: Zeile 0 unten -> neu unten, alt oben
    big = np.concatenate(cols, axis=1)
    big = np.repeat(np.repeat(big, 3, axis=0), 3, axis=1)
    t = bpy.data.images.new("tex", big.shape[1], big.shape[0])
    t.pixels = big.ravel()
    t.filepath_raw = TEXOUT
    t.file_format = "PNG"
    t.save()
    print("TEXTURBLATT", TEXOUT)
