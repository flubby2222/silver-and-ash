"""Rendert die Haltungen aus posen.py: Spielersicht (854x480, 70 Grad senkrecht, Auge 1,6 m) und Seitenansicht.
Aufruf: blender -b --python render.py -- <warden|bat> <heute|neu> <ausgabeordner> <ticks: a,b,c|a:b:s> [--klein]
"""
import math, os, sys
import bpy
from mathutils import Matrix, Vector
sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)
import posen as P

tier, modus, out, ticks = sys.argv[sys.argv.index("--") + 1:][:4]
klein = "--klein" in sys.argv
root = os.path.abspath(os.path.join(here, "../../../.."))
os.makedirs(out, exist_ok=True)
if ":" in ticks:
    a, b, s = (int(v) for v in ticks.split(":"))
    ticks = list(range(a, b + 1, s))
else:
    ticks = [int(v) for v in ticks.split(",")]

C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # glTF -> Blender
Ci = C.inverted()

bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return {o.name.split(".")[0]: o for o in bpy.context.scene.objects if o not in before and o.type == "MESH"}


if tier == "warden":
    models = "crypt_warden_" + ("announce" if modus == "heute" else "rest")
    parts = load(os.path.join(root, "assets/models", models + ".glb"))
    rest = load(os.path.join(root, "assets/models", "crypt_warden_rest.glb")) if modus == "heute" else None
    if rest:
        for o in rest.values():
            o.hide_render = True
    BASE = Vector((0, 0, 0))
    foc = Vector((0, 1.45, 0.45))
    side_scale = 5.0
    dist = 3.2                      # Abstand Spieler-Figur: Warden beginnt bei 3 m zu schlagen
    eye = 1.6
else:
    parts = load(os.path.join(root, "assets/models/bat.glb"))
    foc = Vector((0, 0, 0))
    side_scale = 1.4
    dist = 4.0                      # kleinster Kreis um den Spieler (circleRadiusMin)
    eye = 1.6

sc = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"
sc.eevee.taa_render_samples = 8
world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.10, 0.13, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0


def light(kind, energy, loc, size=4):
    d = bpy.data.lights.new("l", kind)
    d.energy = energy
    if kind == "AREA":
        d.size = size
    o = bpy.data.objects.new("l", d)
    sc.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


light("AREA", 700, (-2, -4, 3.5))
light("AREA", 350, (3, -3, 1.5), 5)
light("AREA", 400, (0, 3, 3))
# Boden und Rueckwand wie ein dunkler Gang
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0 if tier == "warden" else -2.5))
fl = bpy.context.object
m = bpy.data.materials.new("b")
m.use_nodes = True
m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.16, 0.15, 0.15, 1)
fl.data.materials.append(m)
fl.hide_render = False

cam_d = bpy.data.cameras.new("c")
cam = bpy.data.objects.new("c", cam_d)
sc.collection.objects.link(cam)
sc.camera = cam


def set_cam(view):
    if view == "spieler":
        cam_d.type = "PERSP"
        cam_d.sensor_fit = "VERTICAL"
        cam_d.angle_y = math.radians(70)
        if tier == "warden":
            cam.location = (0, -dist, eye)             # Figur steht bei Blender y=0 und blickt zu -y (+z glTF -> -y)
        else:
            cam.location = (0, -dist, -0.9)
        # Figur blickt in glTF +z = Blender -y: Kamera steht auf -y und blickt nach +y
        cam.rotation_euler = (math.radians(90), 0, 0)
    else:
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = side_scale
        cam.location = (8, -foc.z, foc.y)
        cam.rotation_euler = (math.radians(90), 0, math.radians(90))


def apply(frames, off=Matrix.Identity(4)):
    for n, o in parts.items():
        F = frames.get(n, Matrix.Identity(4))
        o.matrix_world = off @ C @ F @ Ci


_copied = set()


def glow(on, amount):
    eyes = parts.get("eyes")
    if eyes and "e" not in _copied:
        _copied.add("e")
        for slot in eyes.material_slots:
            slot.material = slot.material.copy()
    for o in ([eyes] if eyes and tier == "warden" else []):
        for slot in o.material_slots:
            mat = slot.material
            if mat and mat.use_nodes:
                bsdf = mat.node_tree.nodes.get("Principled BSDF")
                if bsdf:
                    bsdf.inputs["Emission Color"].default_value = (1, 0.1, 0.05, 1)
                    bsdf.inputs["Emission Strength"].default_value = 4.0 * amount


def tint_bat(amount):
    for o in parts.values():
        for slot in o.material_slots:
            mat = slot.material
            if mat and mat.use_nodes:
                bsdf = mat.node_tree.nodes.get("Principled BSDF")
                if bsdf:
                    bsdf.inputs["Emission Color"].default_value = (1, 0.1, 0.05, 1)
                    bsdf.inputs["Emission Strength"].default_value = 3.0 * amount


for t in ticks:
    if tier == "warden":
        if modus == "neu":
            apply(P.warden_pose(t))
            glow(True, P.warden_eye_glow(t))
        else:
            apply({})
            # heute: Ausholen = Modell "announce" fuer t in 1..60, sonst "rest" (so zeichnet es das Spiel)
            for o in parts.values():
                o.hide_render = not (1 <= t <= 60)
            for o in rest.values():
                o.hide_render = (1 <= t <= 60)
    else:
        if modus == "neu":
            apply(P.bat_pose(t), Matrix.Identity(4))
            tint_bat(P.bat_glow(t))
        else:
            # heute: Schweben (Flugschlag-Mitte), Glut waechst von 0.25 auf 0.9 in 24 Ticks, danach nichts
            apply(P.bat_pose_from_angles([15, 0, -12, 8, 4, 0, 0]))
            tint_bat(0.25 + 0.65 * min(t, 24) / 24 if t <= 24 else 0)
    for view in ("spieler", "seite"):
        set_cam(view)
        if klein:
            sc.render.resolution_x, sc.render.resolution_y = (427, 240) if view == "spieler" else (240, 240)
        else:
            sc.render.resolution_x, sc.render.resolution_y = (854, 480) if view == "spieler" else (480, 480)
        sc.render.filepath = os.path.join(out, "%s-%s-%s-%03d.png" % (tier, modus, view, t))
        bpy.ops.render.render(write_still=True)
print("FERTIG")
