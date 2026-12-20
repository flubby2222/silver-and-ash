"""Bildbausteine fuer das Gruftwaechter-Probestueck #1325: Modell (.glb) laden, mit Teilen posieren, im Spielstil rendern.

Wird von bilder.py importiert (laeuft in Blender). Spiel-Achsen: x seitlich, y oben, z vorn; Figuren blicken nach +z.
Posen: dict Teilname -> (rx, ry, rz) in Grad um den Drehpunkt des Teils (Reihenfolge Z, Y, X in Spielachsen,
positives rx = "heben" wie Rig.Lift, also Drehung um -x), dazu Eltern-Tabelle PARENTS; wie Rig im Spiel:
Rahmen = Drehung um den eigenen Drehpunkt, dann Rahmen der Eltern.
"""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "..", "tools", "models"))
import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402
import psx  # noqa: E402
from psx import (V, G, FOG_COLOR, stone_textures, build_room, pass_material, write_light, setup_render, camera, aim,  # noqa: E402
                 render_passes, compose, MATS)

TMP = os.environ.get("W1325_TMP") or os.path.join(HERE, "_tmp")
os.makedirs(TMP, exist_ok=True)
psx.TMP = os.path.join(TMP, "passes")
BG = np.array((46, 40, 52), float)

# game -> blender: (x, y, z) -> (x, -z, y)
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
Ci = C.inverted()


def new_scene(raum=True, half=2.5):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    if raum:
        build_room(stone_textures(TMP), half=half)


def load_glb(path, tag, dx=0.0, dz=0.0):
    """Importiert ein Modell, Material auf Durchgangs-Material umgestellt. Rueckgabe: {name: objekt}, {name: pivot (game)}."""
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.context.scene.objects if o not in before and o.type == "MESH"]
    out, piv = {}, {}
    cache = {}
    for o in new:
        img = next(n.image for m in o.data.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
        if img.name not in cache:
            cache[img.name] = pass_material(f"m_{tag}_{img.name}", img)
        o.data.materials.clear()
        o.data.materials.append(cache[img.name])
        o["smooth"] = True
        name = o.name.split(".")[0]
        out[name] = o
        piv[name] = Vector((o.location.x, o.location.z, -o.location.y))
    for o in bpy.context.scene.objects:           # Leerobjekte (Wurzel des Imports) loesen
        if o.type == "EMPTY":
            for ch in o.children:
                ch.parent = None
    return out, piv


def rot_game(rx, ry, rz):
    return (Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y")
            @ Matrix.Rotation(math.radians(-rx), 4, "X"))


def pose(objs, piv, parents, angles=None, shift=(0, 0, 0)):
    """Rahmen je Teil wie Rig: eigene Drehung um den Drehpunkt, danach die der Eltern. Blender-Weltmatrix = C F Ci."""
    angles = angles or {}
    done = {}

    def frame(n):
        if n in done:
            return done[n]
        a = angles.get(n, (0, 0, 0))
        r = rot_game(*a) if not isinstance(a, Matrix) else a
        p = Matrix.Translation(piv[n]) @ r @ Matrix.Translation(-piv[n])
        par = parents.get(n)
        f = (frame(par) if par else Matrix.Translation(Vector(shift))) @ p
        done[n] = f
        return f

    for n, o in objs.items():
        o.matrix_world = C @ frame(n) @ Matrix.Translation(piv[n]) @ Ci
    bpy.context.view_layer.update()
    for o in objs.values():
        write_light(o)


def shot(loc, target, fov, size, mode, ortho=None, hide=None):
    cam = camera()
    setup_render(*size)
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    else:
        cam.data.angle = math.radians(fov)
    aim(cam, G(V(*loc)), G(V(*target)))
    p = render_passes("w")
    if mode == "hell":
        base, light = p["base"][..., :3] * 255, p["light"][..., :1]
        cov = p["base"][..., 3:4] > 0.5
        img = np.where(cov, np.clip(base * light * 1.3, 0, 255), BG)
    else:
        img = compose(p, mode)
    bpy.data.objects.remove(cam)
    return np.round(img[::-1])


def save_png(arr, path):
    psx.save_png(arr[::-1], path)


def text(img, s, x, y, size=18, color=(235, 230, 240)):
    f = blf.load("C:/Windows/Fonts/arial.ttf")
    blf.size(f, size)
    w, h = blf.dimensions(f, s)
    Wd, Hd = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((Wd, Hd))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    tmp = os.path.join(TMP, "txt.png")
    ib.filepath = tmp
    imbuf.write(ib)
    im = bpy.data.images.load(tmp)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(Hd, Wd, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + Hd), min(ww, x + Wd)
    if ye <= y or xe <= x:
        return
    mk = (a[:ye - y, :xe - x] > 0.5)[..., None]
    img[y:ye, x:xe] = np.where(mk, np.array(color, float), img[y:ye, x:xe])


def labeled(img, s):
    img = img.copy()
    img[0:26, :] *= 0.45
    text(img, s, 4, 2, 17)
    return img


def grid(rows, gap=6):
    rs = []
    for r in rows:
        rs.append(np.concatenate(sum(([a, np.zeros((a.shape[0], gap, 3))] for a in r), [])[:-1], axis=1))
    w = max(r.shape[1] for r in rs)
    rs = [np.concatenate([r, np.zeros((r.shape[0], w - r.shape[1], 3))], axis=1) for r in rs]
    out = []
    for r in rs:
        out += [r, np.zeros((gap, w, 3))]
    return np.concatenate(out[:-1], axis=0)


def ansicht(glb, parents=None, angles=None, az=0.0, d=4.0, eye=1.2, ty=1.05, fov=35, size=(360, 480), mode="hell",
            raum=False, tag="m", ortho=None, shift=(0, 0, 0)):
    """Ein Bild eines Modells von der Seite az (Grad, 0 = von vorn, 90 = von der Figurenrechten... +x)."""
    new_scene(raum=raum, half=6 if raum else 2.5)
    objs, piv = load_glb(glb, tag)
    pose(objs, piv, parents or {}, angles, shift=shift)
    a = math.radians(az)
    return shot((math.sin(a) * d, eye, math.cos(a) * d), (0, ty, 0), fov, size, mode, ortho=ortho)
