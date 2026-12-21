"""Gemeinsame Bausteine der Probestuecke #977 (Ich-Sicht): Teile laden, in der Haltung des Spiels zeichnen, Bilder rendern.

Dateiraum der Waffe: x links der Waffe, y oben, z vorn (glTF). Blender: (x, -z, y). Kameraraum des Spiels: x rechts, y oben, z vorn.
Haltungen sind Zeilenvektor-Matrizen (wie WeaponPose.cs); Punkt_Kamera = Punkt_Datei @ M[:3,:3] + M[3,:3].
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", ".."))
MODELLE = os.path.join(WURZEL, "assets", "models")
W, H = 854, 480
FOV = 70.0
FOKUS = (H / 2) / math.tan(math.radians(FOV / 2))
SCHULTER = np.array((-0.40, -0.65, -0.20))
GRIFF = np.array((-0.11, -0.095, 0.19))


def zu_blender(p):
    p = np.asarray(p, float)
    return np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)


def aus_blender(p):
    p = np.asarray(p, float)
    return np.stack([p[..., 0], p[..., 2], -p[..., 1]], -1)


def laden(dateien=("blade_hand.glb", "blade_whole.glb")):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for d in dateien:
        bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, d))
    teile = {}
    for o in bpy.data.objects:
        if o.type == "MESH":
            M = np.array(o.matrix_world)
            P = np.array([tuple(v.co) for v in o.data.vertices])
            P = P @ M[:3, :3].T + M[:3, 3]
            teile[o.name] = (o, aus_blender(P))
            o.parent = None
            o.matrix_world = Matrix.Identity(4)
            o.data.vertices.foreach_set("co", zu_blender(teile[o.name][1]).astype("f").ravel())
            o.data.update()
    return teile


def dreh_zeile(von, nach):
    """Kuerzeste Drehung R (Zeilenvektoren, von @ R = nach), wie ShortestTurn."""
    a = np.asarray(von, float); a = a / np.linalg.norm(a)
    b = np.asarray(nach, float); b = b / np.linalg.norm(b)
    c = float(a @ b)
    if c < -0.9999:
        q = np.cross(a, (1, 0, 0) if abs(a[0]) < 0.9 else (0, 1, 0)); q = q / np.linalg.norm(q)
        return 2 * np.outer(q, q) - np.eye(3)
    v = np.cross(a, b)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    Rs = np.eye(3) + K + K @ K / (1 + c)          # Spaltenvektor-Rodrigues: R @ a = b
    return Rs.T


def pose_matrix(R, t):
    m = np.eye(4); m[:3, :3] = R; m[3, :3] = t
    return m


def anwenden(P, m):
    return np.asarray(P) @ m[:3, :3] + m[3, :3]


def spiegel_x():
    return np.diag([-1.0, 1, 1])


def projizieren(p):
    p = np.asarray(p, float)
    return np.stack([W / 2 + FOKUS * p[..., 0] / p[..., 2], H / 2 - FOKUS * p[..., 1] / p[..., 2]], -1)


def einrichten(material_nearest=True):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "FLAT"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.film_transparent = False
    sc.display.render_aa = "OFF"
    sc.view_settings.view_transform = "Standard"
    sc.world = bpy.data.worlds.new("Grau")
    sc.world.color = (.125, .12, .15)
    cam = bpy.data.cameras.new("Kamera")
    ob = bpy.data.objects.new("Kamera", cam)
    sc.collection.objects.link(ob)
    sc.camera = ob
    cam.clip_start = .005
    cam.sensor_fit = "VERTICAL"
    cam.angle_y = math.radians(FOV)
    sc.render.resolution_percentage = 100
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.image_settings.file_format = "PNG"
    if material_nearest:
        for m in bpy.data.materials:
            if m.node_tree:
                for n in m.node_tree.nodes:
                    if n.type == "TEX_IMAGE":
                        n.interpolation = "Closest"
    return sc, ob


def setzen(obj, P_kamera):
    P = np.asarray(P_kamera, float)
    obj.data.vertices.foreach_set("co", P[:, [0, 2, 1]].astype("f").ravel())
    obj.data.update()


def fadenkreuz(pfad, extra=()):
    img = bpy.data.images.load(pfad)
    a = np.array(img.pixels[:], dtype="f").reshape(H, W, 4)
    for s in (-1, 1):
        for j in range(4, 10):
            a[240 + s * j, 426:428] = a[239:241, 427 + s * j] = (1, .83, .3, 1)
    for (x, y, farbe) in extra:
        a[int(H - 1 - y) - 1:int(H - 1 - y) + 2, int(x) - 1:int(x) + 2] = farbe
    img.pixels.foreach_set(a.ravel())
    img.save()
    bpy.data.images.remove(img)
