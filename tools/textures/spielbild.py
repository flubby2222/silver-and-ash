"""Baut das Spielbild der Level-Texturen in Blender nach - ohne das Spiel zu starten. KEIN Spielbild.

Aufruf (aus dem Repository-Wurzelverzeichnis):
    blender -b -t 2 --factory-startup --python tools/textures/spielbild.py -- --out bild.png [--spalten 2]
        --ansicht w=a.png,b.png b=c.png d=e.png [raum=8x12x4] [kamera=0,0.5,0] [feld=2] [titel=TEXT]
        [wandakzent=pfad,wand,u[,z];...] [bodenakzent=pfad,x,tiefe;...] [--ansicht ...]

Je --ansicht ein Raum (Breite x Tiefe x Hoehe in Metern), 854 x 480, Blickwinkel 70 Grad senkrecht, Augenhoehe 1,6 m.
w/b/d nennen die Texturen fuer Wand, Boden, Decke: eine Textur belegt die ganze Flaeche (so teilt das Spiel die
Varianten je Raum zu), mehrere wechseln in Feldern von 'feld' Metern (nur zum Vergleichen). kamera = x, Tiefe,
Drehung in Grad. Mehrere Ansichten kommen als Blatt nebeneinander.

Nachgebildet nach assets/shaders/level.fs und LookSettings: Texel ungefiltert, Helligkeit je Flaechenrichtung,
Laternenlicht, Nebel und 15-Bit-Farbe mit 4x4-Punktmuster. Es fehlen Figuren, Effekte und Anzeigen.
"""
import argparse
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import kachelblatt  # noqa: E402

BREITE, HOEHE, FOV, AUGE = 854, 480, 70.0, 1.6
NEBEL_AB, NEBEL_BIS, LATERNE_MIN = 3.25, 18.2, 0.35
NEBEL = (16 / 255, 11 / 255, 20 / 255)
BODEN_HELL, DECKE_HELL = 0.9, 0.55
WAND_HELL = {"+x": 1.0, "-x": 0.62, "+z": 0.82, "-z": 0.72}      # Normale in Spielkoordinaten
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]).reshape(4, 4)


def material(pfad, hell, speicher):
    """Emission = Texel * Flaechenhelligkeit * Laterne, zum Nebel hin gemischt (wie level.fs)."""
    schluessel = (pfad, hell)
    if schluessel in speicher:
        return speicher[schluessel]
    mat = bpy.data.materials.new("m%d" % len(speicher))
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    def knoten(typ, **werte):
        n = nt.nodes.new(typ)
        for k, v in werte.items():
            setattr(n, k, v)
        return n

    def rechne(op, a, b):
        n = knoten("ShaderNodeMath", operation=op)
        for i, v in enumerate((a, b)):
            if isinstance(v, float):
                n.inputs[i].default_value = v
            else:
                nt.links.new(v, n.inputs[i])
        return n.outputs[0]

    tex = knoten("ShaderNodeTexImage", interpolation="Closest", extension="REPEAT")
    tex.image = bpy.data.images.load(os.path.abspath(pfad), check_existing=True)
    tex.image.colorspace_settings.name = "Non-Color"
    abstand = knoten("ShaderNodeCameraData").outputs["View Distance"]
    anteil = rechne("MINIMUM", rechne("DIVIDE", abstand, NEBEL_BIS), 1.0)
    laterne = rechne("SUBTRACT", 1.0, rechne("MULTIPLY", anteil, 1.0 - LATERNE_MIN))
    nebel = knoten("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", clamp=True)
    nt.links.new(abstand, nebel.inputs["Value"])
    nebel.inputs["From Min"].default_value = NEBEL_AB
    nebel.inputs["From Max"].default_value = NEBEL_BIS
    licht = knoten("ShaderNodeVectorMath", operation="SCALE")
    nt.links.new(tex.outputs["Color"], licht.inputs[0])
    nt.links.new(rechne("MULTIPLY", laterne, hell), licht.inputs["Scale"])
    mix = knoten("ShaderNodeMix", data_type="RGBA")
    nt.links.new(nebel.outputs["Result"], mix.inputs[0])
    nt.links.new(licht.outputs[0], mix.inputs[6])
    mix.inputs[7].default_value = (*NEBEL, 1.0)
    emission = knoten("ShaderNodeEmission")
    nt.links.new(mix.outputs[2], emission.inputs["Color"])
    nt.links.new(emission.outputs[0], knoten("ShaderNodeOutputMaterial").inputs["Surface"])
    speicher[schluessel] = mat
    return mat


def viereck(ecken, uv, mat):
    me = bpy.data.meshes.new("v")
    me.from_pydata(ecken, [], [(0, 1, 2, 3)])
    lage = me.uv_layers.new()
    for i, (u, v) in enumerate(uv):
        lage.data[i].uv = (u, v)
    me.materials.append(mat)
    obj = bpy.data.objects.new("v", me)
    bpy.context.collection.objects.link(obj)


def stuecke(von, bis, feld):
    """Zerlegt die Strecke an den Vielfachen von feld: (Anfang, Ende, Feldnummer)."""
    a = von
    while a < bis - 1e-6:
        nr = math.floor(a / feld + 1e-6)
        b = min(bis, (nr + 1) * feld)
        yield a, b, nr
        a = b


def raum(a):
    """Koordinaten in Blender: x = Spiel-x, y = -Spiel-z (Tiefe), z = Hoehe."""
    breite, tiefe, hoch = (float(v) for v in a.get("raum", "8x12x4").split("x"))
    feld = float(a.get("feld", 2))
    wand, boden, decke = (a[k].split(",") for k in ("w", "b", "d"))
    speicher = {}
    x0, x1 = -breite / 2, breite / 2
    # Waende: (Anfang, Richtung nach rechts vom Raum aus, Laenge, Helligkeit, Versatz der Variantenfolge)
    waende = (((x0, 0.0), (0, 1), tiefe, WAND_HELL["+x"], 0), ((x0, tiefe), (1, 0), breite, WAND_HELL["+z"], 1),
              ((x1, tiefe), (0, -1), tiefe, WAND_HELL["-x"], 2), ((x1, 0.0), (-1, 0), breite, WAND_HELL["-z"], 3))
    for (sx, sy), (rx, ry), laenge, hell, erst in waende:
        u0 = sx * rx + sy * ry                                   # Weltkoordinate laengs der Wand: Kachelraster
        for p, q, nr in stuecke(u0, u0 + laenge, feld):
            pfad = wand[(nr + erst) % len(wand)]
            pa = (sx + rx * (p - u0), sy + ry * (p - u0))
            pb = (sx + rx * (q - u0), sy + ry * (q - u0))
            viereck([(*pa, 0), (*pb, 0), (*pb, hoch), (*pa, hoch)], [(p, 0), (q, 0), (q, hoch), (p, hoch)],
                    material(pfad, hell, speicher))
    for xa, xb, i in stuecke(x0, x1, feld):
        for ya, yb, j in stuecke(0.0, tiefe, feld):
            viereck([(xa, ya, 0), (xb, ya, 0), (xb, yb, 0), (xa, yb, 0)], [(xa, ya), (xb, ya), (xb, yb), (xa, yb)],
                    material(boden[(i + 2 * j) % len(boden)], BODEN_HELL, speicher))
            viereck([(xa, ya, hoch), (xa, yb, hoch), (xb, yb, hoch), (xb, ya, hoch)],
                    [(-xa, ya), (-xa, yb), (-xb, yb), (-xb, ya)],
                    material(decke[(i + j) % len(decke)], DECKE_HELL, speicher))
    for eintrag in filter(None, a.get("wandakzent", "").split(";")):
        wandakzent(eintrag, waende, hoch, speicher)
    for eintrag in filter(None, a.get("bodenakzent", "").split(";")):
        bodenakzent(eintrag, speicher)


def wandakzent(eintrag, waende, hoch, speicher):
    """pfad,wand,u[,z]: eine einzelne 1-m-Kachel auf Wand 0..3 (links, hinten, rechts, vorn), u Meter vom Wandanfang,
    z Meter ueber dem Boden; liegt 3 mm vor der Wand, Kachelraster wie die Wand."""
    pfad, wand, u, *z = eintrag.split(",")
    (sx, sy), (rx, ry), _, hell, _ = waende[int(wand)]
    u0 = sx * rx + sy * ry
    p = math.floor(u0 + float(u) + 1e-6)
    z0 = float(z[0]) if z else 0.0
    nx, ny = ry * 0.003, -rx * 0.003                             # Normale in den Raum
    pa = (sx + rx * (p - u0) + nx, sy + ry * (p - u0) + ny)
    pb = (pa[0] + rx, pa[1] + ry)
    viereck([(*pa, z0), (*pb, z0), (*pb, z0 + 1), (*pa, z0 + 1)], [(p, z0), (p + 1, z0), (p + 1, z0 + 1), (p, z0 + 1)],
            material(pfad, hell, speicher))


def bodenakzent(eintrag, speicher):
    """pfad,x,tiefe: eine einzelne 1-m-Kachel auf dem Boden (linke vordere Ecke)."""
    pfad, x, y = eintrag.split(",")
    x, y = math.floor(float(x)), math.floor(float(y))
    viereck([(x, y, 0.003), (x + 1, y, 0.003), (x + 1, y + 1, 0.003), (x, y + 1, 0.003)],
            [(x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1)], material(pfad, BODEN_HELL, speicher))


def rendern(a, zwischen):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    raum(a)
    szene = bpy.context.scene
    cam = bpy.data.cameras.new("c")
    cam.sensor_fit = "VERTICAL"
    cam.angle = math.radians(FOV)
    obj = bpy.data.objects.new("c", cam)
    kx, ky, dreh = (float(v) for v in a.get("kamera", "0,0.5,0").split(","))
    obj.location = (kx, ky, AUGE)
    obj.rotation_euler = (math.radians(90), 0, math.radians(dreh))
    szene.collection.objects.link(obj)
    szene.camera = obj
    szene.render.engine = "CYCLES"
    szene.cycles.device = "CPU"
    szene.cycles.samples = 1
    szene.cycles.use_denoising = False
    szene.cycles.pixel_filter_type = "BOX"
    szene.cycles.filter_width = 0.01
    szene.render.threads_mode = "FIXED"
    szene.render.threads = 2
    szene.render.resolution_x, szene.render.resolution_y = BREITE, HOEHE
    szene.render.dither_intensity = 0.0
    szene.view_settings.view_transform = "Raw"
    szene.render.image_settings.file_format = "OPEN_EXR"
    szene.render.image_settings.color_depth = "32"
    szene.render.filepath = zwischen
    bpy.ops.render.render(write_still=True)
    bild = bpy.data.images.load(zwischen)
    bild.colorspace_settings.name = "Non-Color"
    px = np.zeros(BREITE * HOEHE * 4, np.float32)
    bild.pixels.foreach_get(px)
    px = px.reshape(HOEHE, BREITE, 4)[:, :, :3]                  # Zeile 0 = unten, wie gl_FragCoord
    schwelle = (np.tile(BAYER, (HOEHE // 4, BREITE // 4 + 1))[:, :BREITE] + 0.5) / 16.0
    stufe = np.clip(np.floor(np.clip(px, 0, 1) * 31.0 + schwelle[:, :, None]), 0, 31)
    fertig = np.floor(stufe / 31.0 * 255 + 0.5).astype(np.uint8)[::-1].copy()
    os.remove(zwischen)
    titel = "KEIN SPIELBILD - NACHBAU IN BLENDER"
    if a.get("titel"):
        titel += " - " + a["titel"].replace("_", " ").upper()
    kachelblatt.schreibe_text(fertig, 8, HOEHE - 18, titel, sc=1)
    return fertig


def main(argv):
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--spalten", type=int, default=2)
    ap.add_argument("--ansicht", action="append", nargs="+", required=True)
    args = ap.parse_args(argv)
    zwischen = os.path.abspath(args.out) + ".tmp.exr"
    bilder = [rendern(dict(t.split("=", 1) for t in teile), zwischen) for teile in args.ansicht]
    spalten = min(args.spalten, len(bilder))
    zeilen = (len(bilder) + spalten - 1) // spalten
    blatt = np.zeros((zeilen * (HOEHE + 4) - 4, spalten * (BREITE + 4) - 4, 3), np.uint8)
    for i, b in enumerate(bilder):
        y, x = (i // spalten) * (HOEHE + 4), (i % spalten) * (BREITE + 4)
        blatt[y:y + HOEHE, x:x + BREITE] = b
    kachelblatt.schreiben(args.out, blatt)
    print("Bild:", args.out)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1:])
