"""Beurteilungsbilder fuer das Kisten-Probestueck #1307.
Aufruf (Repository-Wurzel, TEMP/TMP auf einen freien Ordner setzen):
  blender --background --python design/proben/grafik/kistenmodell-1307/bilder.py -- <Ausgabeordner>
Erzeugt: var_<a|b|c>_distanz.png, uebersicht.png, ansichten_<a|b|c>.png, spiel_854x480.png, vergleich_bestand.png,
vergleich_bestand_spiel.png, schattierung_vorher_nachher.png, textur_<a|b|c>_x4.png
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
from mathutils import Matrix  # noqa: E402
import psx  # noqa: E402
from psx import (V, G, FOG_COLOR, stone_textures, build_room, pass_material, write_light, setup_render, camera, aim,  # noqa: E402
                 render_passes, compose, save_image, MATS)
import psx as _psx
import kiste_neutral as K  # noqa: E402

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.path.join(HERE, "bilder")
os.makedirs(OUT, exist_ok=True)
TMP = os.path.join(tempfile.gettempdir(), "kiste1307_tmp")
os.makedirs(TMP, exist_ok=True)
BG = np.array((46, 40, 52), float)
VAR = ("a", "b", "c")


def save_png(arr, path, oben=True):
    """Felder mit Zeile 0 oben (wie die Bilder hier) speichern; Texturen (Zeile 0 unten) mit oben=False."""
    _psx.save_png(arr[::-1] if oben else arr, path)


def new_scene(half=2.5):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    coll = bpy.data.collections.new("Kiste")
    bpy.context.scene.collection.children.link(coll)
    build_room(stone_textures(TMP), half=half)
    return coll


def add_kiste(coll, name, zustand, x=0.0, z=0.0, lid_open=0.0):
    img = save_image(f"k_{name}_{x}", K.atlas_malen(name), os.path.join(TMP, f"k_{name}_{x}.png"))
    mat = pass_material(f"m_{name}_{x}", img)
    objs = [t.build(coll, mat, smooth=False) for t in K.BUILDERS[name](zustand)]
    K.place(objs, x, z, 0.0, lid_open)
    for o in objs:
        write_light(o)
    return objs


def add_bestand(coll, key, x):
    bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, "..", "..", "..", "..", "assets", "models", f"chest_{key}.glb"))
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.name.startswith(("floor", "ceiling", "wall"))
            and "Kiste" not in o.users_collection[0].name and o.get("image") is None and o.get("smooth") is None]
    for o in objs:
        img = next(n.image for m in o.data.materials for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
        o.data.materials.clear()
        o.data.materials.append(pass_material(f"b_{key}", img))
        o["smooth"] = False
        if o.parent is None:
            o.location.x += x
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


def shot(loc, target, fov, size, mode):
    cam = camera()
    setup_render(*size)
    cam.data.angle = math.radians(fov)
    aim(cam, G(V(*loc)), G(V(*target)))
    p = render_passes("k")
    if mode == "hell":
        base, light = p["base"][..., :3] * 255, p["light"][..., :1]
        cov = p["base"][..., 3:4] > 0.5
        img = np.where(cov, np.clip(base * light * 1.3, 0, 255), BG)
    else:
        img = compose(p, "spiel")
    return np.round(img[::-1])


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


def dist_shot(name, zustand, d):
    coll = new_scene()
    add_kiste(coll, name, zustand)
    return shot((0, 1.6, d), (0, 0.7, 0), 70, (854, 480), "spiel")


def dist_shot_crop(name):
    img = dist_shot(name, "verschlossen", 4.0)
    return img[110:470, 213:640]


def view(name, zustand, az, d=2.3, eye=1.2, lid=0.0, size=(380, 340), fov=40, ty=0.3):
    coll = new_scene(half=6)
    add_kiste(coll, name, zustand, lid_open=lid)
    a = math.radians(az)
    return shot((math.sin(a) * d, eye, math.cos(a) * d), (0, ty, 0), fov, size, "hell")


def main():
    for n in VAR:
        save_png(np.repeat(np.repeat(K.atlas_malen(n)[::-1], 4, axis=0), 4, axis=1), os.path.join(OUT, f"textur_{n}_x4.png"))
        rows = []
        for d in (3.0, 8.0):
            rows.append([labeled(dist_shot(n, z, d), f"{K.NAMEN[n]} - {z} - {d:.0f} m") for z in ("verschlossen", "unverschlossen")])
        save_png(grid(rows), os.path.join(OUT, f"var_{n}_distanz.png"))
        views = [view(n, "verschlossen", az) for az in (0, 90, 180)]
        views.append(view(n, "verschlossen", 35, eye=1.9, d=2.4))
        views.append(view(n, "unverschlossen", 35, eye=1.9, d=2.4, lid=65.0))
        labs = ("vorn", "Seite", "hinten", "schraeg oben", "Deckel 65 Grad (unverschlossen)")
        save_png(grid([[labeled(v, f"{K.NAMEN[n]}: {l}") for v, l in zip(views, labs)]]), os.path.join(OUT, f"ansichten_{n}.png"))
    # Uebersicht: alle Varianten, beide Zustaende, helle Ansicht
    rows = [[labeled(view(n, z, 30, eye=1.5, d=2.4, size=420, fov=40) if False else view(n, z, 30, eye=1.5, d=2.4, size=(420, 360)),
                     f"{K.NAMEN[n]} - {z}") for n in VAR] for z in ("verschlossen", "unverschlossen")]
    save_png(grid(rows), os.path.join(OUT, "uebersicht.png"))
    # Spielaufloesung, drei Varianten im Gang (verschlossen), 4 m
    coll = new_scene()
    for n, x in zip(VAR, (-1.15, 0.0, 1.15)):
        add_kiste(coll, n, "verschlossen", x=x)
    save_png(shot((0, 1.6, 4.0), (0, 0.6, 0), 70, (854, 480), "spiel"), os.path.join(OUT, "spiel_854x480.png"))
    # Vergleich mit dem Bestand im Spiel: guard, king (alt), a, b, c
    for mode, size, fn in (("hell", (1400, 420), "vergleich_bestand.png"), ("spiel", (854, 480), "vergleich_bestand_spiel.png")):
        coll = new_scene(half=6)
        xs = (-2.6, -1.3, 0.0, 1.3, 2.6)
        add_bestand(coll, "guard", xs[0])
        add_bestand(coll, "king", xs[1])
        for n, x in zip(VAR, xs[2:]):
            add_kiste(coll, n, "verschlossen", x=x)
        loc, tgt, fov = ((0, 1.6, 4.6), (0, 0.5, 0), 70) if mode == "spiel" else ((0, 1.5, 4.2), (0, 0.3, 0), 36)
        img = shot(loc, tgt, fov, size, mode)
        if mode == "hell":
            for x, s in zip(xs, ("chest_guard (Bestand)", "chest_king (Bestand)", "A Aschentruhe", "B Reliquienschrein", "C Eisenkassette")):
                text(img, s, int(size[0] / 2 + x / 5.0 * size[0] / 2 * 0.62) - 70, 380, 16)
        save_png(img, os.path.join(OUT, fn))
    # Schattierung vorher / nachher
    rows = []
    for flag in (False, True):
        K.SCHATTIERUNG = flag
        rows.append([labeled(view(n, "verschlossen", 30, eye=1.5, d=2.0, size=(420, 360)),
                             f"{n.upper()} {'mit' if flag else 'ohne'} Schattierung") for n in VAR])
    K.SCHATTIERUNG = True
    save_png(grid(rows), os.path.join(OUT, "schattierung_vorher_nachher.png"))


if __name__ == "__main__":
    main()
