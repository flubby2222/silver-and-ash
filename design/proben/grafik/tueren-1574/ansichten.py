"""Ansichten der Tueren (#1574) in einem gleichmaessigen Licht, Texel ungefiltert.

  blender --background --python ansichten.py -- <Modellordner> <Bildordner> vier|schwenk|nachbarn|gegenlicht|einzeln:<art> [<Bestand>]

vier      je Tuer vorn, Seite (nur der Fluegel), hinten, schraeg oben halb offen
schwenk   je Tuer sechs Stellungen von oben ohne Sturzfeld, beide Richtungen
gegenlicht  geschlossen, Tuer abgedunkelt, dahinter eine leuchtende Wand: jede Luecke strahlt; Auge 1,6 m hoch, 2,5 m davor,
          mittig und 0,7 m seitlich
nachbarn  Holztuer und Eisentuer im selben Massstab zwischen Fallgitter und Wandgrab aus dem Bestand"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

A = sys.argv[sys.argv.index("--") + 1:]
MODELLE, BILDER, WAS = os.path.abspath(A[0]), os.path.abspath(A[1]), A[2]   # Blender loest relative Pfade gegen C:\\ auf
BESTAND = os.path.abspath(A[3]) if len(A) > 3 else MODELLE
TUEREN = {"normal": ("door_normal", "door_frame_normal_a"), "locked": ("door_locked", "door_frame_locked_a"),
          "boss": ("door_boss", "door_frame_boss_a")}


def leuchten(mat):
    nt = mat.node_tree
    bild = next(n for n in nt.nodes if n.type == "TEX_IMAGE").image
    nt.nodes.clear()
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = bild, "Closest"
    geo, dot = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector((0.35, -0.72, 0.60)).normalized()
    rng = nt.nodes.new("ShaderNodeMapRange")
    rng.inputs[1].default_value, rng.inputs[2].default_value = -1, 1
    rng.inputs[3].default_value, rng.inputs[4].default_value = 0.55, 1.55
    emi, aus = nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeOutputMaterial")
    k = nt.links.new
    k(geo.outputs["True Normal"], dot.inputs[0])
    k(dot.outputs["Value"], rng.inputs[0])
    k(tex.outputs["Color"], emi.inputs["Color"])
    k(rng.outputs[0], emi.inputs["Strength"])
    k(emi.outputs[0], aus.inputs[0])


def laden(ordner, name, ort=(0, 0, 0), grad=0.0, ohne=()):
    """Ladet ein Modell; grad oeffnet die Fluegel. Spiel (x, y, z) -> Blender (x, -z, y)."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ordner, name + ".glb"))
    neu = [o for o in bpy.data.objects if o not in vorher]
    for o in neu:
        if o.type != "MESH":
            continue
        for m in o.data.materials:
            if not m.get("fertig"):
                leuchten(m)
                m["fertig"] = 1
        o.hide_render = o.name.split(".")[0] in ohne or (o.name.startswith("lock") and grad != 0)
        w = o.matrix_world.copy()
        if grad and o.name.startswith("leaf"):
            s = 1 if w.translation.x >= 0 else -1
            w = w @ Matrix.Rotation(math.radians(s * grad), 4, "Z")
        o.matrix_world = Matrix.Translation(ort) @ w
    return neu


def leeren():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples = "CYCLES", "CPU", 4
    s.cycles.use_denoising, s.cycles.max_bounces = False, 0
    s.world = bpy.data.worlds.new("w")
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.010, 0.009, 0.012, 1)
    s.view_settings.view_transform = "Standard"
    s.render.threads_mode, s.render.threads = "FIXED", 2
    cam = bpy.data.objects.new("K", bpy.data.cameras.new("K"))
    s.collection.objects.link(cam)
    s.camera = cam
    return cam


def bild(cam, name, ort, ziel, breite, w, h):
    s = bpy.context.scene
    cam.data.type, cam.data.ortho_scale = "ORTHO", breite * max(1.0, 1.0)
    cam.data.sensor_fit = "HORIZONTAL"
    cam.location = ort
    cam.rotation_euler = (Vector(ziel) - Vector(ort)).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y = w, h
    s.render.filepath = os.path.join(BILDER, name + ".png")
    bpy.ops.render.render(write_still=True)


def main():
    os.makedirs(BILDER, exist_ok=True)
    if WAS == "vier":
        for art, (t, r) in TUEREN.items():
            gross = art == "boss"
            m, b = (3.0, 6.6) if gross else (1.75, 3.9)
            cam = leeren()
            laden(MODELLE, t)
            laden(MODELLE, r)
            bild(cam, art + "_1vorn", (0, -20, m), (0, 0, m), b, 420, 420)
            bild(cam, art + "_3hinten", (0, 20, m), (0, 0, m), b, 420, 420)
            cam = leeren()
            laden(MODELLE, t)
            bild(cam, art + "_2seite", (14, -14, m), (0, 0, m), b, 420, 420)
            cam = leeren()
            laden(MODELLE, t, grad=45)
            laden(MODELLE, r)
            bild(cam, art + "_4oben", (6, -15, m + 9), (0, 0, m), b * 1.15, 420, 420)
    elif WAS == "schwenk":
        for art, (t, r) in TUEREN.items():
            for i, g in enumerate((0, 30, 60, 80 if art == "locked" else 90, -45, -80 if art == "locked" else -90)):
                cam = leeren()
                laden(MODELLE, t, grad=g + 1e-6)
                laden(MODELLE, r)
                m = 3.0 if art == "boss" else 1.75
                bild(cam, "%s_s%d" % (art, i), (0, -9, m - 3.4), (0, 0, m + 0.2), 4.4 if art == "boss" else 2.4, 300, 420)
    elif WAS == "gegenlicht":
        for art, (t, r) in TUEREN.items():
            cam = leeren()
            for o in laden(MODELLE, t, ohne=("lock",)) + laden(MODELLE, r):
                for m in o.data.materials if o.type == "MESH" else ():
                    rng = next(n for n in m.node_tree.nodes if n.type == "MAP_RANGE")
                    rng.inputs[3].default_value, rng.inputs[4].default_value = 0.05, 0.16
            s = bpy.context.scene
            s.world.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
            halb = 2.0 if art == "boss" else 1.0
            for name, staerke, groesse, ort in (("hell", 1.0, 30, (0, 2.5, 15)), ("l", 0.0, 20, (-10 - halb, 0, 10)), ("r", 0.0, 20, (10 + halb, 0, 10)),
                                                ("o", 0.0, 20, (0, 0, 10 + (6.0 if art == "boss" else 3.5)))):
                bpy.ops.mesh.primitive_plane_add(size=groesse, location=ort, rotation=(math.pi / 2, 0, 0))
                mat = bpy.data.materials.new(name)
                mat.use_nodes = True
                p = mat.node_tree.nodes["Principled BSDF"].inputs
                p["Base Color"].default_value, p["Specular IOR Level"].default_value = (0, 0, 0, 1), 0
                p["Emission Color"].default_value, p["Emission Strength"].default_value = (1, 0.92, 0.7, 1), staerke
                bpy.context.object.data.materials.append(mat)
            s.cycles.samples = 16
            for i, x in enumerate((0, 0.7)):
                cam.data.type, cam.data.sensor_fit, cam.data.angle = "PERSP", "HORIZONTAL", math.radians(50)
                ziel = Vector((0, 0, 3.4 if art == "boss" else 2.0))
                cam.location = (x, -2.5, 1.6)
                cam.rotation_euler = (ziel - cam.location).to_track_quat("-Z", "Y").to_euler()
                s.render.resolution_x, s.render.resolution_y = 420, 560
                s.render.filepath = os.path.join(BILDER, "%s_licht%d.png" % (art, i))
                bpy.ops.render.render(write_still=True)
    elif WAS == "nachbarn":
        cam = leeren()
        laden(BESTAND, "portcullis", (-4.4, 0, 0))
        laden(BESTAND, "portcullis_guide_a", (-4.4, 0, 0))
        laden(MODELLE, "door_normal", (-1.5, 0, 0))
        laden(MODELLE, "door_frame_normal_a", (-1.5, 0, 0))
        laden(MODELLE, "door_locked", (1.4, 0, 0))
        laden(MODELLE, "door_frame_locked_a", (1.4, 0, 0))
        laden(BESTAND, A[4] if len(A) > 4 else "wall_niche_room_a", (4.3, 0, 0))
        bild(cam, "nachbarn", (0, -20, 1.75), (0, 0, 1.75), 11.4, 1710, 620)
    elif WAS.startswith("einzeln:"):
        art = WAS.split(":")[1]
        t, r = TUEREN[art]
        cam = leeren()
        laden(MODELLE, t)
        laden(MODELLE, r)
        m, b = (3.0, 6.6) if art == "boss" else (1.75, 3.9)
        bild(cam, art + "_einzeln", (0, -20, m), (0, 0, m), b, 640, 640)


main()
