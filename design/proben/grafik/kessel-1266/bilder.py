"""Beurteilungsbilder und Messung fuer das Kessel-Probestueck #1266.
Aufruf (Repository-Wurzel, TEMP/TMP auf einen freien Ordner setzen):
  blender --background --python design/proben/grafik/kessel-1266/bilder.py -- <Ausgabeordner> --kiste <kiste_h2_platte_futter.glb>
Erzeugt je Variante (haengend|stehend): raum_4m_<v>.png (Spielbild, Eye 1,6 m, 4 m, Truhe daneben), nah_2m_<v>.png (2 m, mit Truhe),
ansichten_<v>.png (vorn, Seite, hinten, schraeg oben), sud_sichtbarkeit_<v>.png (Spielbild + Maske des Suds), textur_<v>_x4.png,
sud_<v>_x8.png; dazu vergleich_bestand.png, vergleich_bestand_spiel.png, schattierung_vorher_nachher.png und die Messwerte
(Zeilen "MESSUNG ..." in der Ausgabe, auch in messung.txt).
Die Truhe ist nur Groessenvergleich (Modell des Probestuecks #1307, nur gelesen).
"""
import math
import os
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, HERE)
import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
import psx  # noqa: E402
from psx import (V, G, stone_textures, build_room, pass_material, write_light, setup_render, camera, aim,  # noqa: E402
                 render_passes, compose, save_image, MATS)
import kessel as K  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(ARGS[0]) if ARGS else os.path.join(HERE, "bilder")
KISTE = os.path.abspath(ARGS[ARGS.index("--kiste") + 1]) if "--kiste" in ARGS else None
os.makedirs(OUT, exist_ok=True)
TMP = os.path.join(tempfile.gettempdir(), "kessel1266_tmp")
os.makedirs(TMP, exist_ok=True)
BG = np.array((46, 40, 52), float)
VAR = ("haengend", "stehend")
KISTE_X = {"haengend": 2.0, "stehend": 1.35}        # Truhe daneben (Haengekessel: Dreibein braucht Platz)
MESSUNG = []


def msg(s):
    print(s)
    MESSUNG.append(s)


def save_png(arr, path, oben=True):
    psx.save_png(arr[::-1] if oben else arr, path)


def new_scene(half=3.5):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    coll = bpy.data.collections.new("Kessel")
    bpy.context.scene.collection.children.link(coll)
    build_room(stone_textures(TMP), half=half)
    return coll


def flat_image(name, value):
    return save_image(name, np.full((4, 4, 3), 255.0 * value), os.path.join(TMP, name + ".png"))


def add_kessel(coll, variante, x=0.0, z=0.0, maske=False):
    """Kessel in die Szene. maske=True: Sud weiss, alles andere schwarz (fuer die Messung)."""
    base, brew, atlas, sudrgb, _, _ = K.build(variante, coll)
    if maske:
        mb, ms = pass_material("m_base", flat_image("schwarz", 0.0)), pass_material("m_brew", flat_image("weiss", 1.0))
    else:
        img = save_image(f"k_{variante}_{x}", atlas, os.path.join(TMP, f"k_{variante}_{x}.png"))
        bimg = save_image(f"kb_{variante}_{x}", sudrgb, os.path.join(TMP, f"kb_{variante}_{x}.png"))
        mb, ms = pass_material(f"m_{variante}_{x}", img), pass_material(f"mb_{variante}_{x}", bimg)
    objs = [base.build(coll, mb, smooth=False), brew.build(coll, ms, smooth=False)]
    for o in objs:
        o.location.x += x
        o.location.y += -z
    bpy.context.view_layer.update()
    for o in objs:
        write_light(o)
    return objs


def add_gltf(glb, x, z=0.0):
    """Modell aus dem Bestand (nur Groessenvergleich): Materialien auf die Durchgangs-Materialien umbiegen."""
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=glb)
    new = [o for o in bpy.context.scene.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location.x += x
            o.location.y += -z
    bpy.context.view_layer.update()
    meshes = [o for o in new if o.type == "MESH"]
    for o in meshes:
        for i, slot in enumerate(list(o.material_slots)):
            img = next(n.image for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE")
            o.data.materials[i] = pass_material(f"b_{os.path.basename(glb)}_{i}_{x}", img)
        o["smooth"] = False
    for o in meshes:
        write_light(o)
    return meshes


def shot(loc, target, fov, size, mode, visible=None):
    cam = camera()
    setup_render(*size)
    cam.data.angle = math.radians(fov)
    aim(cam, G(V(*loc)), G(V(*target)))
    p = render_passes("k", visible)
    if mode == "hell":
        base, light = p["base"][..., :3] * 255, p["light"][..., :1]
        cov = p["base"][..., 3:4] > 0.5
        img = np.where(cov, np.clip(base * light * 1.3, 0, 255), BG)
    elif mode == "pass":
        return p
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


def with_kiste(coll, variante):
    if KISTE:
        add_gltf(KISTE, KISTE_X[variante], 0.0)


def spiel(variante, d, ziel_y=0.75, kiste=True):
    coll = new_scene()
    add_kessel(coll, variante)
    if kiste:
        with_kiste(coll, variante)
    return shot((0, 1.6, d), (0, ziel_y, 0), 70, (854, 480), "spiel")


def view(variante, az, d=None, eye=None, size=(380, 340), fov=40, ty=None, ohne_schatt=False):
    d = d or {"haengend": 4.8, "stehend": 2.9}[variante]
    eye = eye or {"haengend": 1.5, "stehend": 1.2}[variante]
    ty = ty if ty is not None else {"haengend": 0.95, "stehend": 0.55}[variante]
    K.SCHATTIERUNG = not ohne_schatt
    coll = new_scene(half=6)
    add_kessel(coll, variante)
    K.SCHATTIERUNG = True
    a = math.radians(az)
    return shot((math.sin(a) * d, eye, math.cos(a) * d), (0, ty, 0), fov, size, "hell")


def messen(variante, ziel_y, beschr):
    """Sud-Pixel aus Spielhoehe (Augen 1,6 m, 2 m Abstand zur Kesselmitte, 854 x 480, 70 Grad): gezaehlt wird eine Maske
    (Sud weiss, Rest schwarz) und die Deckung des ganzen Dings. Rand vorn kann den Sud verdecken: darum auch der Sud allein."""
    coll = new_scene()
    objs = add_kessel(coll, variante, maske=True)
    brew = objs[1]
    cam_args = ((0, 1.6, 2.0), (0, ziel_y, 0), 70, (854, 480), "pass")
    allp = shot(*cam_args, visible=objs)
    sicht = (allp["base"][..., 0] > 0.5) & (allp["base"][..., 3] > 0.5)
    deck = allp["base"][..., 3] > 0.5
    # Sud allein (ohne Kessel davor): Obergrenze, wenn nichts verdeckt
    allein = shot(*cam_args, visible=[brew])
    # nur die nach oben zeigenden Flaechen des Suds (Licht der Oberseite = 0,9): so ist es die Flaeche, auf die das Brodeln kommt
    voll = (allein["base"][..., 0] > 0.5) & (allein["base"][..., 3] > 0.5) & (np.abs(allein["light"][..., 0] - psx.FLOOR_B) < 0.01)
    sicht = sicht & (np.abs(allp["light"][..., 0] - psx.FLOOR_B) < 0.01)
    ges = 854 * 480
    msg(f"MESSUNG {variante} {beschr}: Sud sichtbar {int(sicht.sum())} px = {100 * sicht.sum() / ges:.2f} % des Bildes, "
        f"{100 * sicht.sum() / max(deck.sum(), 1):.1f} % der Silhouette ({int(deck.sum())} px), "
        f"Oberseite ohne Kessel davor {int(voll.sum())} px (davon {100 * sicht.sum() / max(voll.sum(), 1):.0f} % sichtbar)")
    return sicht


def maske_bild(variante, ziel_y):
    sp = spiel(variante, 2.0, ziel_y, kiste=False)
    m = messen(variante, ziel_y, f"Blick auf y={ziel_y}")
    maske = np.where(m[::-1, :, None], np.array((255, 255, 255.0)), np.array((0, 0, 0.0)))
    ueber = np.where(m[::-1, :, None], np.array((255, 60, 200.0)), sp)
    return grid([[labeled(sp, f"{K.NAMEN[variante]} - 2 m, Augen 1,6 m"), labeled(ueber, "Sud magenta markiert")]]), maske


def main():
    for v in VAR:
        save_png(np.repeat(np.repeat(K.atlas_malen(v), 4, axis=0), 4, axis=1), os.path.join(OUT, f"textur_{v}_x4.png"), oben=False)
        save_png(np.repeat(np.repeat(K.rgb(K.sud_bild(), K.KNOCHEN), 8, axis=0), 8, axis=1), os.path.join(OUT, f"sud_{v}_x8.png"), oben=False)
        save_png(spiel(v, 4.0, 0.6), os.path.join(OUT, f"raum_4m_{v}.png"))
        save_png(spiel(v, 2.2, 0.7), os.path.join(OUT, f"nah_2m_{v}.png"))
        views = [view(v, az, size=(420, 400)) for az in (0, 90, 180)] + [view(v, 35, eye=3.3 if v == "haengend" else 2.3, d=5.2 if v == "haengend" else 3.0, ty=0.8 if v == "haengend" else 0.5, size=(420, 400))]
        labs = ("vorn", "Seite", "hinten", "schraeg oben")
        save_png(grid([[labeled(i, f"{K.NAMEN[v]}: {l}") for i, l in zip(views, labs)]]), os.path.join(OUT, f"ansichten_{v}.png"))
        for ziel in (0.7, 1.6):
            bild, _ = maske_bild(v, ziel)
            save_png(bild, os.path.join(OUT, f"sud_sichtbarkeit_{v}_{'blick_auf_kessel' if ziel < 1 else 'blick_geradeaus'}.png"))
    # Vergleich mit dem Bestand: Wachen-Truhe, Brunnen, Truhe H2, beide Kessel
    for mode, size, fn in (("hell", (1500, 440), "vergleich_bestand.png"), ("spiel", (854, 480), "vergleich_bestand_spiel.png")):
        coll = new_scene(half=6)
        xs = (-3.4, -1.9, -0.5, 1.0, 3.2)
        add_gltf(os.path.join(ROOT, "assets", "models", "chest_guard.glb"), xs[0])
        add_gltf(os.path.join(ROOT, "assets", "models", "well_of_sirius_bereit.glb"), xs[1])
        if KISTE:
            add_gltf(KISTE, xs[2])
        add_kessel(coll, "stehend", x=xs[3])
        add_kessel(coll, "haengend", x=xs[4])
        loc, tgt, fov = ((0, 1.6, 6.4), (0, 0.7, 0), 70) if mode == "spiel" else ((0, 1.5, 7.2), (0, 0.65, 0), 36)
        img = shot(loc, tgt, fov, size, mode)
        if mode == "hell":
            for x, s in zip(xs, ("chest_guard", "Brunnen (Bestand)", "Truhe H2 (#1307)", "Kessel stehend", "Kessel haengend")):
                text(img, s, int(size[0] / 2 + x / 7.2 * size[0] / 2 * 1.12) - 70, 400, 16)
        save_png(img, os.path.join(OUT, fn))
    # Schattierung vorher / nachher
    rows = [[labeled(view(v, 30, d=3.4 if v == "haengend" else 2.5, eye=1.6, ty=0.7 if v == "haengend" else 0.55, ohne_schatt=(not flag), size=(520, 420)), f"{v} {'mit' if flag else 'ohne'} Schattierung")
             for v in VAR] for flag in (False, True)]
    save_png(grid(rows), os.path.join(OUT, "schattierung_vorher_nachher.png"))
    with open(os.path.join(OUT, "messung.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(MESSUNG) + "\n")


if __name__ == "__main__":
    main()
