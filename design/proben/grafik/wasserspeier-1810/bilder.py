"""Probebilder #1810: je Fassung vier Ansichten (vorn, Seite, hinten ohne Wandfeld, schraeg oben), die Atlanten und
ein Bild neben zwei Wandkacheln aus dem Spiel im selben Massstab. Ohne Licht: Man sieht genau die gebackene Textur.

Aufruf (aus dem Repository-Wurzelverzeichnis, nach speier_kacheln.py):
  blender --background --python design/proben/grafik/wasserspeier-1810/bilder.py -- <ausgabeordner>

Liest die Modelle aus modell/<a|b|c>/ neben dieser Datei.
"""
import itertools
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True

import blf  # noqa: E402
import bpy  # noqa: E402
import imbuf  # noqa: E402
from mathutils import Vector  # noqa: E402

import speier_kacheln as SK  # noqa: E402

HG = (0.055, 0.043, 0.063)
NAMEN = {"a": "a  Quellspeier", "b": "b  Betende im Kapuzengewand", "c": "c  Grabplatte mit Flügelschädel"}


def szene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = False
    sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = tuple(SK_lin(c) for c in HG) + (1.0,)
    sc.render.filter_size = 0.01
    return sc


def SK_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def flach(objs):
    """Jedes Material zeigt nur seine Textur, ungefiltert."""
    for ob in objs:
        for slot in ob.material_slots:
            m = slot.material
            nt = m.node_tree
            tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
            tex.interpolation = "Closest"
            em = nt.nodes.new("ShaderNodeEmission")
            out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
            nt.links.new(tex.outputs["Color"], em.inputs["Color"])
            nt.links.new(em.outputs["Emission"], out.inputs["Surface"])


def laden(pfad, dx=0.0):
    vorher = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    neu = [o for o in bpy.data.objects if o not in vorher]
    for o in neu:
        if o.parent is None:
            o.location.x += dx
    meshes = [o for o in neu if o.type == "MESH"]
    flach(meshes)
    return meshes


def kamera(sc, ziel, azimut, hoehe, breite_m, w, h, out):
    """Orthografisch. azimut 0 = von vorn (aus dem Raum auf die Wand), 90 = von rechts, 180 = von hinten."""
    cam = bpy.data.cameras.new("c")
    cam.type = "ORTHO"
    cam.ortho_scale = breite_m
    ob = bpy.data.objects.new("c", cam)
    sc.collection.objects.link(ob)
    a, e = math.radians(azimut), math.radians(hoehe)
    # Spiel (x, y oben, z vor) -> Blender (x, -z, y)
    richtung = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    mitte = Vector((ziel[0], -ziel[2], ziel[1]))
    ob.location = mitte + richtung * 12.0
    ob.rotation_euler = (-richtung).to_track_quat("-Z", "Y").to_euler()
    sc.camera = ob
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(ob)


def figur_allein(fassung, ordner):
    """Dieselbe Fassung ohne das Wandfeld (Wand, Nischenlaibung, Nischengrund), fuer Seiten- und Rueckansicht."""
    pal = SK.palette()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    SK.PF._nummer = itertools.count()
    wand = SK.KB.wandkachel(os.path.join(SK.WT.TEXTURES, SK.WT.WALL_FILES["a"]), pal["Stein"])
    k, maler = SK.FASSUNGEN[fassung](wand)
    k.flaechen = [f for f in k.flaechen if f["tag"] not in ("wand", "laib", "grund", "verdeckt")]
    os.makedirs(ordner, exist_ok=True)
    SK.KB.bauen(k, "figur_" + fassung, pal, maler, ordner)
    return os.path.join(ordner, "figur_%s.glb" % fassung)


def lade_png(p):
    im = bpy.data.images.load(p)
    w, h = im.size
    r = np.array(im.pixels[:], np.float32).reshape(h, w, 4)[::-1].copy()
    bpy.data.images.remove(im)
    return r


def speichern(a, pfad):
    h, w = a.shape[:2]
    img = bpy.data.images.new("s", w, h, alpha=True)
    img.pixels = a[::-1].ravel()
    img.filepath_raw = pfad
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def titel(breite, texte, hoehe=26):
    """Ein Streifen mit Spaltenueberschriften; texte: [(x, text)]."""
    ib = imbuf.new((breite, hoehe))
    with blf.bind_imbuf(0, ib):
        blf.size(0, 15)
        blf.color(0, 0.86, 0.82, 0.86, 1.0)
        for x, t in texte:
            blf.position(0, x, 8, 0)
            blf.draw_buffer(0, t)
    tmp = os.path.join(bpy.app.tempdir, "titel.png")
    imbuf.write(ib, filepath=tmp)
    a = lade_png(tmp)
    grund = np.array(HG + (1.0,), np.float32)
    al = a[..., 3:4]
    r = a * al + grund * (1 - al)
    r[..., 3] = 1
    return r


def main():
    out = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    teil = os.path.join(out, "teile")
    os.makedirs(teil, exist_ok=True)
    mitte = (0.0, 4.25, 0.0)
    for f in SK.FASSUNGEN:
        figur = figur_allein(f, teil)
        kachel = os.path.join(HERE, "modell", f, SK.NAME + ".glb")
        ansichten = []
        for name, datei, az, ho in (("vorn", kachel, 0, 0), ("Seite (ohne Wandfeld)", figur, -90, 0),
                                    ("hinten (ohne Wandfeld)", figur, 180, 0), ("schräg oben", kachel, -35, 25)):
            sc = szene()
            laden(datei)
            p = os.path.join(teil, "%s_%d_%d.png" % (f, az + 180, ho))
            kamera(sc, mitte, az, ho, 2.9, 420, 540, p)
            ansichten.append((name, lade_png(p)))
        kopf = titel(1680, [(8 + 420 * i, ("%s: " % NAMEN[f] if i == 0 else "") + n) for i, (n, _) in enumerate(ansichten)])
        speichern(np.concatenate([kopf, np.concatenate([b for _, b in ansichten], 1)], 0),
                  os.path.join(out, "ansichten_%s.png" % f))

    # neben zwei Wandkacheln aus dem Spiel: gleiche Kamera, gleicher Massstab, Boden auf gleicher Hoehe
    modelle = os.path.join(SK.ROOT, "assets", "models")
    reihe = [("im Spiel: Blendfenster", os.path.join(modelle, "wall_tile_blind_window.glb")),
             ("im Spiel: Schädelfries", os.path.join(modelle, "wall_tile_skull_frieze.glb")),
             ("heute: Wasserspeier", os.path.join(modelle, SK.NAME + ".glb"))]
    reihe += [(NAMEN[f], os.path.join(HERE, "modell", f, SK.NAME + ".glb")) for f in SK.FASSUNGEN]
    bilder = []
    for i, (name, datei) in enumerate(reihe):
        sc = szene()
        laden(datei)
        p = os.path.join(teil, "reihe%d.png" % i)
        kamera(sc, (0.0, 3.0, 0.0), -20, 0, 6.4, 320, 640, p)
        bilder.append(lade_png(p))
    kopf = titel(320 * len(bilder), [(6 + 320 * i, n) for i, (n, _) in enumerate(reihe)])
    speichern(np.concatenate([kopf, np.concatenate(bilder, 1)], 0), os.path.join(out, "vergleich_bestand.png"))

    # die Atlanten, zweifach vergroessert
    atl = []
    for f in SK.FASSUNGEN:
        a = lade_png(os.path.join(HERE, "modell", f, SK.NAME + ".png"))
        a = np.repeat(np.repeat(a, 2, 0), 2, 1)
        a = np.pad(a, ((0, 1024 - a.shape[0]), (6, 6), (0, 0)))
        a[..., 3] = 1
        atl.append(a)
    kopf = titel(atl[0].shape[1] * 3, [(8 + atl[0].shape[1] * i, "%s: Atlas %s" % (NAMEN[f], "256 × 512, zweifach"))
                                       for i, f in enumerate(SK.FASSUNGEN)])
    speichern(np.concatenate([kopf, np.concatenate(atl, 1)], 0), os.path.join(out, "atlanten.png"))


if __name__ == "__main__":
    main()
