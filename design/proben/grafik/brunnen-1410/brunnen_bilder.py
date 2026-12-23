"""Bilder fuer das Probestueck Brunnen (Issue #1410): Spielbild, freie Ansicht, Blaetter, Einlesen fertiger .glb.

Alle Bildfelder haben Zeile 0 oben. Der Raum und die Spielbedingungen kommen aus tools/models/psx.py.
"""

import math
import os

import bpy
import numpy as np
import psx
from psx import G, V
from brunnen_formen import ROOT

ALT = {True: os.path.join(ROOT, "assets", "models", "well_of_sirius_bereit.glb"),
       False: os.path.join(ROOT, "assets", "models", "well_of_sirius_verbraucht.glb")}
BG = np.array((74.0, 66.0, 82.0))


def mit_material(objs, bild):
    mat = psx.pass_material("p_" + objs[0].name, bild)
    bpy.context.view_layer.update()
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
        o["smooth"] = False
        psx.write_light(o)


def alt_laden(pfad, versatz=(0, 0, 0)):
    """Fertiges Modell (.glb) fuer die Render-Durchgaenge laden; jedes Material behaelt seine eigene Textur."""
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in vorher and o.type == "MESH"]
    mats = {}
    for o in neu:
        o.matrix_world.translation += G(V(*versatz))
        for slot in o.material_slots:
            m = slot.material
            if m.name not in mats:
                bild = next(n.image for n in m.node_tree.nodes if n.type == "TEX_IMAGE")
                mats[m.name] = psx.pass_material("p_" + m.name, bild)
            slot.material = mats[m.name]
        o["smooth"] = False
    bpy.context.view_layer.update()
    for o in neu:
        psx.write_light(o)
    return neu


def zahl_dreiecke(objs):
    return sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)


_raum = {}


def _kamera():
    return bpy.context.scene.camera or psx.camera()


def spielbild(abstand, winkel=0.0, hoehe=1.6, ziel=None, groesse=(854, 480)):
    """Blick im Spiel: Auge 1,6 m, 70 Grad, waagerecht (oder auf ziel), im Steingang mit Laterne, Nebel und Koernung."""
    if "floor" not in bpy.data.objects:
        psx.build_room(psx.stone_textures(psx.TMP if os.path.isdir(psx.TMP) else (os.makedirs(psx.TMP) or psx.TMP)))
    for o in bpy.data.objects:
        if o.users_collection and o.users_collection[0].name == "Raum":
            o.hide_render = False
    cam = _kamera()
    cam.data.type = "PERSP"
    cam.data.angle = math.radians(70)
    psx.setup_render(*groesse)
    a = math.radians(winkel)
    ort = V(math.sin(a) * abstand, hoehe, math.cos(a) * abstand)
    blick = V(*ziel) if ziel else ort - V(math.sin(a), 0, math.cos(a)) * 10
    psx.aim(cam, G(ort), G(blick))
    return np.round(psx.compose(psx.render_passes("b1410"), "spiel")[::-1])


def freies_bild(objs, winkel, w, h, hoehe=1.9, abstand=7.0, ziel=1.13, ortho=2.6, hell=1.3):
    """Ansicht ohne Raum: Textur mal Flaechenlicht, ohne Nebel. winkel 0 = von vorn, 90 = von +x."""
    sicht = {o: o.hide_render for o in bpy.data.objects}
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o not in objs
    cam = _kamera()
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    psx.setup_render(w, h)
    a = math.radians(winkel)
    psx.aim(cam, G(V(math.sin(a) * abstand, hoehe, math.cos(a) * abstand)), G(V(0, ziel, 0)))
    p = psx.render_passes("b1410f")
    for o, v in sicht.items():
        o.hide_render = v
    deck = p["base"][..., 3:4] > 0.5
    return np.round(np.where(deck, np.clip(p["base"][..., :3] * 255 * p["light"][..., :1] * hell, 0, 255), BG)[::-1])


def speichern(bild, pfad):
    psx.save_png(bild[::-1], pfad)


HERKUNFT = "Bilder aus Blender, nicht aus dem Spiel"


def blatt(zeilen, pfad, luecke=8, grund=(20, 18, 24), fuss=HERKUNFT):
    """Bilder zeilenweise auf ein Blatt; Zeile 0 oben, darunter eine Fusszeile, woher die Bilder stammen."""
    b = max(sum(im.shape[1] for im in z) + luecke * (len(z) - 1) for z in zeilen)
    h = sum(max(im.shape[0] for im in z) for z in zeilen) + luecke * (len(zeilen) - 1)
    aus = np.full((h, b, 3), grund, float)
    y = 0
    for z in zeilen:
        x = 0
        for im in z:
            aus[y:y + im.shape[0], x:x + im.shape[1]] = im
            x += im.shape[1] + luecke
        y += max(im.shape[0] for im in z) + luecke
    speichern(mit_fuss(aus, fuss), pfad)


def mit_fuss(bild, fuss, grund=(20, 18, 24)):
    """Haengt unten einen Streifen mit der Zeile fuss an; das Bild selbst bleibt unveraendert."""
    streifen = np.full((34, bild.shape[1], 3), grund, float)
    return np.concatenate([bild, text(streifen, fuss, 0, 0)])


_masken = {}


def text(bild, s, x, y, gr=20, farbe=(235, 228, 240)):
    """Beschriftung auf ein Bild (Zeile 0 oben, y = Oberkante) mit dunklem Grund."""
    import blf
    import imbuf
    if (s, gr) not in _masken:
        f = blf.load("C:/Windows/Fonts/arial.ttf")
        blf.size(f, gr)
        b = int(blf.dimensions(f, s)[0]) + 16
        ib = imbuf.new((b, gr + 14))
        with blf.bind_imbuf(f, ib):
            blf.position(f, 8, 9, 0)
            blf.color(f, 1, 1, 1, 1)
            blf.draw_buffer(f, s)
        os.makedirs(psx.TMP, exist_ok=True)
        pfad = os.path.join(psx.TMP, "text_%d.png" % len(_masken))
        ib.filepath = pfad
        imbuf.write(ib)
        bi = bpy.data.images.load(pfad)
        px = np.array(bi.pixels[:]).reshape(bi.size[1], bi.size[0], bi.channels)[::-1]
        bpy.data.images.remove(bi)
        _masken[(s, gr)] = px[..., 3] > 0.5 if px.shape[2] == 4 else px[..., 0] > 0.5
    m = _masken[(s, gr)]
    aus = bild.copy()
    t = aus[y:y + m.shape[0], x:x + m.shape[1]]
    m = m[:t.shape[0], :t.shape[1]]
    t[:] = np.where(m[..., None], np.array(farbe, float), t * 0.25)
    return aus
