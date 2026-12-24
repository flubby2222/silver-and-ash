"""Nachbau-Raum fuer Beurteilungsbilder von Probestuecken (kein Spielbild): Katakomben-Raum, .glb laden, Aufnahme mit
Licht, Nebel und 15-Bit-Punktmuster (psx), Beschriftung und Bildraster. Wird aus den bilder.py der Probestuecke
importiert, damit der Nachbau nicht je Paket neu kopiert wird (Blender noetig).

    import probe_raum as R
    R.einrichten(tmp_ordner, textur_ordner=None)         textur_ordner: sonst assets/textures
    R.leer(); R.raum(4.6, -4.5, 3.0, 4.2); R.laden(pfad, x, z, gier, y)
    img = R.aufnahme(augen, ziel, fov, (854, 480))       Zeile 0 oben, Werte 0..255
"""
import math
import os

import blf
import bpy
import imbuf
import numpy as np
from bpy_extras.object_utils import world_to_camera_view

import psx
from psx import G, V, MATS

WURZEL = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ASSETS = os.path.join(WURZEL, "assets", "models")
_CFG = {"tmp": None, "textur": os.path.join(WURZEL, "assets", "textures"), "boden": "catacomb_floor",
        "wand": "catacomb_wall", "decke": "catacomb_ceiling"}


def einrichten(tmp, textur_ordner=None, boden=None, wand=None, decke=None):
    os.makedirs(tmp, exist_ok=True)
    _CFG["tmp"] = tmp
    psx.TMP = os.path.join(tmp, "passes")
    for k, v in (("textur", textur_ordner), ("boden", boden), ("wand", wand), ("decke", decke)):
        if v:
            _CFG[k] = v


def stein(name):
    return bpy.data.images.load(os.path.join(os.path.abspath(_CFG["textur"]), name + ".png"), check_existing=True)


def leer():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()


def wandflaeche(x0, x1, y0, y1, z, textur=None, schritt=0.25):
    """Stirnwand (Blickrichtung +z) als Raster, damit das Licht je Flaeche wie im Spiel faellt."""
    textur = textur or _CFG["wand"]
    n = max(1, int(math.ceil((x1 - x0) / schritt)))
    m = max(1, int(math.ceil((y1 - y0) / schritt)))
    verts, uvs, faces = [], [], []
    for i in range(n):
        for j in range(m):
            o = len(verts)
            for a, b in ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)):
                x, y = x0 + (x1 - x0) * a / n, y0 + (y1 - y0) * b / m
                verts.append(G(V(x, y, z)))
                uvs.append((x, y))
            faces.append((o, o + 1, o + 2, o + 3))
    me = bpy.data.meshes.new("wandstueck")
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="UVMap")
    for li, q in enumerate(uvs):
        uv.data[li].uv = q
    ob = bpy.data.objects.new("wandstueck", me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.append(psx.pass_material("wandstueck_%d" % len(MATS), stein(textur)))
    ob["smooth"] = False
    bpy.context.view_layer.update()
    psx.write_light(ob)


def raum(half, back, front, hoehe):
    """Raum mit Katakomben-Texturen in Spiel-Achsen: Stirnwand bei z = back (negativ), offen bis z = front.
    half, back, front, hoehe: Vielfache von 0,25 (sonst bleiben Spalte)."""
    # psx.build_room zaehlt seine Laenge in Blender-Achsen (y = -z): darum vertauscht und mit umgekehrtem Vorzeichen
    psx.build_room({"floor": stein(_CFG["boden"]), "wall": stein(_CFG["wand"]), "ceiling": stein(_CFG["decke"])},
                   half=half, height=hoehe, back=-front, front=-back)
    wandflaeche(-half, half, 0.0, hoehe, back)


def laden(pfad, x=0.0, z=0.0, gier=0.0, y=0.0, weich=False):
    """glb in die Szene stellen, Materialien auf die Durchgangs-Materialien umstellen. Liefert die Netze."""
    vorher = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.context.scene.objects if o not in vorher]
    halter = bpy.data.objects.new("halter", None)
    bpy.context.scene.collection.objects.link(halter)
    for o in neu:
        if o.parent is None:
            o.parent = halter
    halter.location = G(V(x, y, z))
    halter.rotation_euler = (0, 0, math.radians(gier))
    bpy.context.view_layer.update()
    netze = [o for o in neu if o.type == "MESH"]
    for o in netze:
        for i, slot in enumerate(list(o.material_slots)):
            bild = next((n.image for n in slot.material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
            if bild is None:
                c = slot.material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
                bild = bpy.data.images.new("farbe", 2, 2)
                bild.pixels = [v ** (1 / 2.2) if k % 4 != 3 else 1.0 for _ in range(4) for k, v in enumerate(c)]
            o.data.materials[i] = psx.pass_material("m_%s_%d_%d" % (o.name, i, len(MATS)), bild)
        o["smooth"] = weich
        psx.write_light(o)
    return netze


def aufnahme(ort, ziel, fov, groesse, modus="spiel", grund=None, heller=1.3):
    """fov senkrecht in Grad. modus "spiel": Nebel und Punktmuster; "hell": Grundfarbe mit Licht, Hintergrund grund."""
    cam = psx.camera()
    psx.setup_render(*groesse)
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    psx.aim(cam, G(V(*ort)), G(V(*ziel)))
    p = psx.render_passes("p")
    if modus == "hell":
        base, light = p["base"][..., :3] * 255, p["light"][..., :1]
        deck = p["base"][..., 3:4] > 0.5
        img = np.where(deck, np.clip(base * light * heller, 0, 255),
                       psx.FOG_COLOR if grund is None else np.asarray(grund, float))
    else:
        img = psx.compose(p, "spiel")
    bpy.data.objects.remove(cam)
    return np.round(img[::-1])


def abdeckung(netze_je_name, ort, ziel, fov, groesse=(854, 480)):
    """Bildschirm-Kasten je Stueck und Ueberschneidungen. netze_je_name: {name: [Netze]} in der aktuellen Szene."""
    cam = psx.camera()
    psx.setup_render(*groesse)
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(fov)
    psx.aim(cam, G(V(*ort)), G(V(*ziel)))
    bpy.context.view_layer.update()
    b, h = groesse
    kaesten = {}
    for name, netze in netze_je_name.items():
        p = [world_to_camera_view(bpy.context.scene, cam, o.matrix_world @ v.co) for o in netze for v in o.data.vertices]
        kaesten[name] = (min(a.x for a in p) * b, (1 - max(a.y for a in p)) * h, max(a.x for a in p) * b,
                         (1 - min(a.y for a in p)) * h)
    bpy.data.objects.remove(cam)
    meldungen = []
    namen = list(kaesten)
    for i, a in enumerate(namen):
        x0, y0, x1, y1 = kaesten[a]
        if x0 < 0 or y0 < 0 or x1 > b or y1 > h:
            meldungen.append(a + " ragt aus dem Bild")
        for c in namen[i + 1:]:
            u0, v0, u1, v1 = kaesten[c]
            w, t = min(x1, u1) - max(x0, u0), min(y1, v1) - max(y0, v0)
            if w > 0 and t > 0:
                meldungen.append("%s / %s: %.0f x %.0f px" % (a, c, w, t))
    return kaesten, meldungen


# ================================================================================================================ Blaetter
def speichern(img, ordner, name):
    os.makedirs(ordner, exist_ok=True)
    psx.save_png(img[::-1], os.path.join(ordner, name + ".png"))


def text(img, s, x, y, size=16, farbe=(235, 230, 240)):
    f = blf.load("C:/Windows/Fonts/arial.ttf")
    blf.size(f, size)
    w, _ = blf.dimensions(f, s)
    bw, bh = int(w) + 8, int(size * 1.6)
    ib = imbuf.new((bw, bh))
    blf.color(f, 1, 1, 1, 1)
    blf.position(f, 4, int(size * 0.4), 0)
    with blf.bind_imbuf(f, ib):
        blf.draw_buffer(f, s)
    pfad = os.path.join(_CFG["tmp"], "txt.png")
    ib.filepath = pfad
    imbuf.write(ib)
    im = bpy.data.images.load(pfad)
    im.colorspace_settings.name = "Non-Color"
    a = np.array(im.pixels[:], np.float32).reshape(bh, bw, 4)[::-1, :, 3]
    bpy.data.images.remove(im)
    hh, ww = img.shape[:2]
    ye, xe = min(hh, y + bh), min(ww, x + bw)
    if ye <= y or xe <= x:
        return
    m = a[:ye - y, :xe - x][..., None]
    img[y:ye, x:xe] = img[y:ye, x:xe] * (1 - m) + np.array(farbe, float) * m


def titel(img, s, groesse=15):
    img = img.copy()
    img[0:int(groesse * 1.6), :] *= 0.4
    text(img, s, 3, 0, groesse)
    return img


def raster(zeilen, abstand=5, farbe=(70, 62, 78)):
    reihen = []
    for r in zeilen:
        h = max(a.shape[0] for a in r)
        teile = []
        for a in r:
            if a.shape[0] < h:
                a = np.concatenate([a, np.full((h - a.shape[0], a.shape[1], 3), farbe, float)], 0)
            teile += [a, np.full((h, abstand, 3), farbe, float)]
        reihen.append(np.concatenate(teile[:-1], 1))
    w = max(r.shape[1] for r in reihen)
    aus = []
    for r in reihen:
        r = np.concatenate([r, np.full((r.shape[0], w - r.shape[1], 3), farbe, float)], 1)
        aus += [r, np.full((abstand, w, 3), farbe, float)]
    return np.concatenate(aus[:-1], 0)


def verkleinert(img, faktor=8):
    """Kneif-Test: auf 1/faktor verkleinert (Mittelwert) und wieder hochgezogen."""
    h, w = img.shape[0] // faktor * faktor, img.shape[1] // faktor * faktor
    a = img[:h, :w].reshape(h // faktor, faktor, w // faktor, faktor, 3).mean((1, 3))
    return np.round(np.repeat(np.repeat(a, faktor, 0), faktor, 1))
