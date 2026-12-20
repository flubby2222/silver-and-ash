"""Blaetter fuer Issue #1000: je Beute-Art ein Blatt (Nahaufnahme + Spielansicht aus 5 m) und blatt_alle.png.

Aufruf (Wurzel des Repositorys, TEMP auf einen eigenen Ordner setzen):
    blender --background --python design/proben/grafik/beute-modelle-1000/bilder.py -- <Ausgabeordner>
"""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import (V, G, FOG_COLOR, save_image, pass_material, setup_render, camera, aim, render_passes, compose,  # noqa: E402
                 save_png, write_light, stone_textures, build_room, MATS)
import beute_modelle as bm  # noqa: E402

HOME = {}


def text(img, s, x, y, size=30, color=(235, 235, 235), bold=False):
    f = blf.load("C:/Windows/Fonts/" + ("arialbd.ttf" if bold else "arial.ttf"))
    blf.size(f, size)
    w, h = blf.dimensions(f, s)
    W, H = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((W, H))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    tmp = os.path.join(tempfile.gettempdir(), "beute_txt.png")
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


def render(visible, cam, loc, target, fov, size, mode):
    setup_render(*size)
    cam.data.angle = math.radians(fov)
    aim(cam, loc, target)
    return compose(render_passes("bt", visible), mode)[::-1]


def blit(sheet, tile, x, y):
    sheet[y:y + tile.shape[0], x:x + tile.shape[1]] = tile


def place(objs, pos, yaw=0.0):
    for o in objs:
        o.matrix_world = Matrix.Translation(G(V(*pos))) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ HOME[o.name]
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)


def make(name, tmpdir):
    maker, atlas = bm.alle()[name]
    img = save_image("r_" + name, atlas()[1], os.path.join(tmpdir, name + ".png"))
    mat = pass_material("pm_" + name, img)
    coll = bpy.data.collections.new("r_" + name)
    bpy.context.scene.collection.children.link(coll)
    objs = bm.build(name, mat, coll)
    for o in objs:
        HOME[o.name] = o.matrix_world.copy()
    return objs


def hunter(tmpdir):
    """Jaeger aus dem Spiel (1,8 m) als Massstab; Materialien auf Durchgangs-Materialien umgestellt."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "hunter.glb"))
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    cache = {}
    for o in objs:
        for slot in o.material_slots:
            m = slot.material
            tex = next((n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE"), None)
            if tex is not None:
                cache.setdefault(tex.name, pass_material("pm_h_" + tex.name, tex))
                slot.material = cache[tex.name]
        o.parent = None
        HOME[o.name] = o.matrix_world.copy()
    return objs


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    tmpdir = tempfile.mkdtemp(prefix="beute_")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    names = list(bm.MODELLE) + list(bm.REFERENZ)
    sets = {n: make(n, tmpdir) for n in names}
    figure = hunter(tmpdir)
    cam = camera()
    room = build_room(stone_textures(tempfile.mkdtemp(prefix="beute_stein_")))
    lift = lambda n: bm.LIFT[n.split("_")[0]]
    vis = lambda *ns: [o for n in ns for o in sets[n]]

    def hide_all():
        place(figure, (50, 0, 50))
        for n in names:
            place(sets[n], (50 + names.index(n), 0, 50))

    def closeup(n, view):
        hide_all()
        o = sets[n]
        place(o, (0, 0, 0), 0)
        lo, hi = bm.extent(o)
        c = V(0, (hi[1] + lo[1]) / 2, 0)
        d = {"vorn": V(0, .1, 1), "Seite": V(1, .1, 0), "hinten": V(0, .1, -1), "schräg oben": V(.6, .9, .7)}[view]
        return render(o, cam, G(c + d.normalized() * max(hi[1] - lo[1], hi[0] - lo[0], hi[2] - lo[2]) * 2.4), G(c), 30, (300, 300), "ansicht")

    def ingame(ns, dist, xs, yaw=35, size=(854, 480), eye_y=1.6, tgt_y=0.9):
        hide_all()
        for n, x in zip(ns, xs):
            place(sets[n], (x, lift(n), 0), yaw)
        return render(vis(*ns) + room, cam, G(V(0, eye_y, dist)), G(V(0, tgt_y, 0)), 70, size, "spiel")

    views = ("vorn", "Seite", "hinten", "schräg oben")
    tile = 300
    arts = {"munition": "Geweihte Munition", "schluessel": "Schlüssel", "silber": "Silber"}
    for art, label in arts.items():
        a, b = art + "_a", art + "_b"
        sheet = np.zeros((60 + 2 * (tile + 40) + 40 + 2 * 240 + 480, 4 * tile + 20, 3)) + FOG_COLOR
        text(sheet, f"SILVER & ASH - {label}, Probestück Issue 1000 (a oben, b unten)", 10, 8, 30, bold=True)
        for r, n in enumerate((a, b)):
            y0 = 60 + r * (tile + 40)
            text(sheet, f"{n}: vorn, Seite, hinten, schräg oben (ohne Nebel)", 10, y0, 22, bold=True)
            for k, v in enumerate(views):
                blit(sheet, closeup(n, v), 10 + k * tile, y0 + 38)
        y0 = 60 + 2 * (tile + 40)
        text(sheet, f"Im Spiel, Augen 1,6 m, 70 Grad, Nebel: a | Blutphiole | b aus 5 m und 3 m; unten 5 m vergrößert", 10, y0, 22, bold=True)
        s5 = ingame((a, "blutphiole", b), 5.0, (-0.45, 0.0, 0.45))
        s3 = ingame((a, "blutphiole", b), 3.0, (-0.45, 0.0, 0.45))
        save_png(s5[::-1], os.path.join(out, f"spiel_{art}_5m.png"))
        save_png(s3[::-1], os.path.join(out, f"spiel_{art}_3m.png"))
        blit(sheet, s5[::2, ::2], 10, y0 + 38)
        blit(sheet, s3[::2, ::2], 20 + 427, y0 + 38)
        crop = s5[150:330, 227:627]                      # Mitte des 5-m-Bildes
        big = np.repeat(np.repeat(crop, 3, axis=0), 3, axis=1)
        blit(sheet, big[:480, :1200 // 1][:, :4 * tile], 10, y0 + 38 + 250)
        save_png(sheet[:y0 + 38 + 250 + 480 - 0 + 10][::-1], os.path.join(out, f"blatt_{art}.png"))

    # Gesamtblatt
    allv = [n for n in names]
    W = 1740
    sheet = np.zeros((60 + 420 + 40 + 480 + 40 + 480 + 30, W, 3)) + FOG_COLOR
    text(sheet, "SILVER & ASH - Beute-Modelle Issue 1000: Munition, Schlüssel, Silber (je a/b) und Blutphiole zum Vergleich", 10, 8, 30, bold=True)
    # Massstab: Jaeger 1,8 m neben den Stuecken, gleiche Kamera (Brennweite klein, 4 m Abstand)
    hide_all()
    xs = [0.55 + i * 0.36 for i in range(len(allv))]
    place(figure, (-0.2, 0, 0), 0)
    for n, x in zip(allv, xs):
        place(sets[n], (x, 0, 0), 0)
    vis_all = list(figure) + [o for n in allv for o in sets[n]]
    h = 420
    img = render(vis_all, cam, G(V(1.0, 0.95, 5.2)), G(V(1.0, 0.95, 0)), 2 * math.degrees(math.atan(1.0 / 5.2)) * 0 + 22, (W // 2, h), "ansicht")
    text(sheet, "Maßstab: Jäger 1,8 m und die Stücke ohne Schwebehöhe (a, b: Munition, Schlüssel, Silber; Phiole)", 10, 52, 22, bold=True)
    blit(sheet, img, 10, 90)
    # Nahaufnahme
    hide_all()
    for n, x in zip(allv, [(i - 3) * 0.34 for i in range(len(allv))]):
        place(sets[n], (x, 0, 0), 25)
    img2 = render(vis_all, cam, G(V(0, 0.22, 3.2)), G(V(0, 0.17, 0)), 20, (W // 2 - 20, h), "ansicht")
    blit(sheet, img2, W // 2 + 10, 90)
    y1 = 90 + h + 10
    text(sheet, "Im Spiel aus 5 m: Munition a, b | Schlüssel a, b | Silber a, b | Blutphiole", 10, y1, 22, bold=True)
    s = ingame(allv, 5.0, [-2.7 + i * 0.9 for i in range(len(allv))], size=(854, 480))
    save_png(s[::-1], os.path.join(out, "spiel_alle_5m.png"))
    s5_all = s
    blit(sheet, s, 10, y1 + 40)
    s = ingame(allv, 8.0, [-2.7 + i * 0.9 for i in range(len(allv))], size=(854, 480))
    save_png(s[::-1], os.path.join(out, "spiel_alle_8m.png"))
    blit(sheet, s, 874, y1 + 40)
    text(sheet, "links 5 m, rechts 8 m (Augen 1,6 m)", 874, y1, 22)
    s5 = np.array(s5_all)
    zoom = np.repeat(np.repeat(s5[240:320, 280:600], 5, axis=0), 5, axis=1)
    y2 = y1 + 40 + 480 + 10
    text(sheet, "5 m, Ausschnitt fünffach vergrößert (Pixel unverändert): Munition a, b | Schlüssel a, b | Silber a, b | Phiole", 10, y2, 22, bold=True)
    blit(sheet, zoom, 10, y2 + 40)
    save_png(sheet[:y2 + 40 + 400 + 10][::-1], os.path.join(out, "blatt_alle.png"))


if __name__ == "__main__":
    main()
