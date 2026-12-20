"""Szene fuer die Tuerproben (Issue #1109): Gang 2 m breit, Tuerzelle bei z = -1..1, Kamera in Spielsicht.

Bausteine fuer bilder.py: glb laden (Material auf die Durchgangs-Passes umgebogen, Licht je Ecke wie im Spiel), Gang bauen,
Bild in Spielaufloesung rendern (854 x 480, 70 Grad, Augen 1,6 m, Nebel und Koernung wie das Spiel), Text und Montage."""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import (V, G, FOG_COLOR, pass_material, setup_render, camera, aim, render_passes, compose,  # noqa: E402
                 save_png, write_light, stone_textures, build_room, to_game, MATS)

MODELS = os.path.join(ROOT, "assets", "models")
ARBEIT = os.path.join(ROOT, ".claude", "arbeit-1109")   # nicht im Temp auf C:; nicht im Repository
os.makedirs(ARBEIT, exist_ok=True)
import psx  # noqa: E402
psx.TMP = ARBEIT
tempfile.tempdir = ARBEIT


def laden(path, tag, nur=None):
    """glb laden, jedes Teil auf ein Pass-Material mit seiner Textur setzen. Rueckgabe: Liste der Objekte."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    cache = {}
    for o in objs:
        img = None
        for n in o.data.materials[0].node_tree.nodes:
            if n.type == "TEX_IMAGE":
                img = n.image
        if img.name not in cache:
            cache[img.name] = pass_material(f"{tag}_{img.name}", img)
        o.data.materials.clear()
        o.data.materials.append(cache[img.name])
        o["smooth"] = False
    return objs


def stellen(objs, pos=(0, 0, 0)):
    for o in objs:
        o.location += G(pos)
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


def tri_count(objs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)


def oeffnen(objs, winkel_a, winkel_b=None):
    """Fluegel aufschwingen: leaf_a / leaf / leaf_b um die Hochachse (Drehpunkt = Knotenursprung). Nur fuer Probebilder."""
    for o in objs:
        w = winkel_a if o.name.startswith(("leaf_a", "leaf")) and not o.name.startswith("leaf_b") else (winkel_b if o.name.startswith("leaf_b") else None)
        if w:
            o.rotation_mode = "XYZ"
            o.rotation_euler[2] += math.radians(w)
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


_state = {}


def gang():
    """Gang (Breite 2 m, Waende bei x = +-1), Kamera. Einmal je Szene."""
    stone = stone_textures(tempfile.mkdtemp(prefix="tue_stein_"))
    room = build_room(stone, half=1.0015, back=-12.0, front=24.0)
    cam = camera()
    _state.update(cam=cam, room=room)
    return room


def foto(sichtbar, loc, ziel, fov=70, size=(854, 480), mode="spiel"):
    setup_render(*size)
    cam = _state["cam"]
    cam.data.angle = math.radians(fov)
    aim(cam, V(*G(loc)) if False else G(loc), G(ziel))
    return compose(render_passes("t", sichtbar), mode)[::-1]


def text(img, s, x, y, size=26, color=(235, 235, 235), bold=False):
    f = blf.load("C:/Windows/Fonts/" + ("arialbd.ttf" if bold else "arial.ttf"))
    blf.size(f, size)
    w, h = blf.dimensions(f, s)
    W, H = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((W, H))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    tmp = os.path.join(tempfile.gettempdir(), "tueren_txt.png")
    ib.filepath = tmp
    imbuf.write(ib)
    im = bpy.data.images.load(tmp)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(H, W, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + H), min(ww, x + W)
    m = (a[:ye - y, :xe - x] > 0.5)[..., None]
    img[y:ye, x:xe] = np.where(m, np.array(color, float), img[y:ye, x:xe])


def blit(sheet, tile, x, y):
    sheet[y:y + tile.shape[0], x:x + tile.shape[1]] = tile


def hochskalieren(a, f):
    return np.repeat(np.repeat(a, f, axis=0), f, axis=1)
