"""Drehfilm: ein GLB-Modell dreht sich einmal auf einer Drehscheibe, Licht und Kamera stehen fest.

Aufruf:
  blender --background --python tools/models/drehfilm.py -- <modell.glb> <ausgabe ohne Endung>
      [--licht studio|blutmond|himmelrot|fackel|dunkel] [--sekunden 6] [--fps 30] [--format mp4|gif]
      [--breite 720] [--hoehe 1080] [--farben 48] [--standbild 1,46] [--ziel x,y,z --ausschnitt 0.5]

  --licht     studio:   neutrales Licht wie auf den Rundum-Blaettern (rundum-blatt.py), hellgrauer Hintergrund
              blutmond: Key-Art-Licht; starkes blutrotes Gegenlicht vom Mond hinten oben (Lichtkante an Hut, Schultern,
                        Mantel), schwaches kuehles Fuelllicht von vorn, dunkler Nachthimmel, leichter Nebel
              dunkel:   einheitlich dunkler Hintergrund, kein Boden, gedaempftes Licht (Waffen-Proben)
              himmelrot: Gegenlicht-Probe (Runde 26): heller roter Abendhimmel hinter der Figur (Verlauf von Blutrot 6 am
                        Horizont nach Blutrot 2 oben), Mondlicht hinten, nur ein Hauch kuehles Fuelllicht von vorn; zeigt, ob
                        die Silhouette vor hellem Himmel lesbar bleibt. Dazu --standbild und --winkel
              fackel:   Spiel-Licht; warmes Punktlicht tief an der Seite (Fackel/Laterne), flackert leicht in der
                        Staerke (fester Seed, jeder Lauf gleich), sonst dunkel, Nebel in der Nebelfarbe der Art Bible
  --format    mp4: H.264 ueber Blenders eingebautes FFmpeg (kein externes Programm)
              gif: Einzelbilder rendern, dann mit diesem Skript selbst zu einem GIF kodieren (nur numpy aus Blender und
                   die Python-Standardbibliothek): gemeinsame Palette per Median-Schnitt (--farben, hoechstens 256),
                   LZW-Kodierung, Endlosschleife. GIF zaehlt in Hundertstelsekunden: --fps wird auf 100/n gerundet
                   (Standard fuer GIF 20 statt 30), Breite Standard 360.
  --standbild nur diese Bilder als PNG (<ausgabe>_bildNNN.png), um Licht und Ausschnitt schnell zu pruefen
  --ziel      Nahaufnahme statt ganzer Figur: Bildmitte in glTF-Achsen (wie --ziel der Rundum-Blaetter), mit
              --ausschnitt als sichtbarer Bildhoehe in Metern (Kopf: --ziel -0.01,1.68,0.0 --ausschnitt 0.45)
  --sekunden  Dauer einer vollen Drehung; das letzte Bild ist nicht gleich dem ersten, der Film laeuft nahtlos im Kreis.

Die Kamera steht auf Brusthoehe (1.3 m) vor der Figur und zeigt die ganze Figur im Hochformat. Das Modell wird wie auf
den Rundum-Blaettern gespiegelt (das Spiel rechnet linkshaendig), das erste Bild zeigt die Vorderseite.

Beispiel (Issue #938, Runde 23):
  blender --background --python tools/models/drehfilm.py -- jaeger.glb filme/drehung_blutmond --licht blutmond
  blender --background --python tools/models/drehfilm.py -- jaeger.glb filme/drehung_blutmond --licht blutmond --format gif
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import json
import math
import os
import random
import shutil
import struct
import sys

import bpy
import numpy as np
from mathutils import Vector

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("aus")
ap.add_argument("--licht", default="studio", choices=("studio", "blutmond", "fackel", "himmelrot", "dunkel"))
ap.add_argument("--sekunden", type=float, default=6.0)
ap.add_argument("--fps", type=int, default=0)
ap.add_argument("--format", default="mp4", choices=("mp4", "gif"))
ap.add_argument("--breite", type=int, default=0)
ap.add_argument("--hoehe", type=int, default=0)
ap.add_argument("--farben", type=int, default=48)
ap.add_argument("--mittig", action="store_true", help="Modell waagerecht auf die Drehachse setzen (Waffen: sonst schwenkt der Lauf aus dem Bild)")
ap.add_argument("--seed", type=int, default=938)
ap.add_argument("--ziel", default="", help="Nahaufnahme: Bildmitte x,y,z in glTF-Achsen (y oben), z. B. -0.01,1.68,0.0")
ap.add_argument("--ausschnitt", type=float, default=0.0, help="Nahaufnahme: sichtbare Bildhoehe in Metern")
ap.add_argument("--winkel", default="", help="Standbilder nach Drehwinkel in Grad (0 = vorn, 180 = hinten) statt nach Bildnummer, z. B. 180,135,90,0")
ap.add_argument("--standbild", default="", help="nur Einzelbilder als PNG rendern (Bildnummern mit Komma), zum Pruefen")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
GIF = args.format == "gif"
fps = args.fps or (20 if GIF else 30)
if GIF:
    fps = round(100 / max(2, round(100 / fps)))
W = args.breite or (360 if GIF else 720)
H = args.hoehe or int(round(W * 1.5 / 2)) * 2
N = max(2, int(round(args.sekunden * fps)))
aus = os.path.abspath(args.aus)
os.makedirs(os.path.dirname(aus), exist_ok=True)
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

# --- Modell auf die Drehscheibe ---------------------------------------------------------------------------------------
vorher = set(sc.objects)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(args.glb))
neu = [o for o in sc.objects if o not in vorher]
scheibe = bpy.data.objects.new("drehscheibe", None)
sc.collection.objects.link(scheibe)
for o in neu:
    if o.parent is None:
        o.parent = scheibe
scheibe.scale = (-1, 1, 1)                          # wie --mirror der Rundum-Blaetter
bpy.context.view_layer.update()
mn, mx = Vector((1e9,) * 3), Vector((-1e9,) * 3)
for o in neu:
    if o.type != "MESH":
        continue
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        mn, mx = Vector(map(min, mn, w)), Vector(map(max, mx, w))
if args.mittig:                                     # Mitte der Huellbox auf die Drehachse, Bildmitte der Nahaufnahme folgt
    traeger = bpy.data.objects.new("traeger", None)
    sc.collection.objects.link(traeger)
    traeger.parent = scheibe
    for o in neu:
        if o.parent is scheibe:
            o.parent = traeger
    traeger.location = ((mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, 0)     # Elternraum der Scheibe ist in x gespiegelt
    bpy.context.view_layer.update()
    mn, mx = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in neu:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn, mx = Vector(map(min, mn, w)), Vector(map(max, mx, w))
boden = mn.z
mitte = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, (mn.z + mx.z) / 2))
radius = max(math.hypot(x, y) for x in (mn.x, mx.x) for y in (mn.y, mx.y))
for i in range(N + 1):                              # linear, Bild N = 360 Grad (wird nicht gerendert)
    scheibe.rotation_euler = (0, 0, 2 * math.pi * i / N)
    scheibe.keyframe_insert("rotation_euler", index=2, frame=1 + i)
if scheibe.animation_data and scheibe.animation_data.action:
    try:
        for fc in scheibe.animation_data.action.fcurves:
            for k in fc.keyframe_points:
                k.interpolation = "LINEAR"
    except AttributeError:                          # Blender 5: Kanaele in Slots; Schluessel je Bild sind ohnehin dicht
        pass

# --- Kamera: Brusthoehe, ganze Figur im Hochformat ---------------------------------------------------------------------
cd = bpy.data.cameras.new("cam")
cd.lens = 50
cd.sensor_fit = "VERTICAL"
cd.sensor_height = 24
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
auge = 1.30
halb_v = math.atan(12 / 50)
oben, unten = mx.z + 0.10 - auge, auge - (boden - 0.08)
abst = max(oben, unten) / math.tan(halb_v) + radius
cam.location = Vector((mitte.x, mitte.y - abst, auge))
# Bildmitte so neigen, dass Kopf und Fuesse gleich viel Rand haben
neig = math.atan2((mx.z + 0.10 + boden - 0.08) / 2 - auge, abst)
cam.rotation_euler = (math.radians(90) + neig, 0, 0)
cd.lens = 12 / math.tan(max(math.atan2(mx.z + 0.10 - auge, abst) - neig, math.atan2(auge - boden + 0.08, abst) + neig))

if args.ziel:                                       # Nahaufnahme: Kamera auf Hoehe des Ziels, Ausschnitt fest
    gx, gy, gz = (float(t) for t in args.ziel.split(","))
    ziel = Vector((-gx, -gz, gy))                   # glTF -> Blender, gespiegelt wie die Drehscheibe
    hoehe_bild = args.ausschnitt or 0.5
    abst = max(1.2, 2.2 * hoehe_bild) + radius
    cam.location = Vector((ziel.x, ziel.y - abst, ziel.z - 0.05 * abst))     # leicht von unten (unter die Krempe)
    cam.rotation_euler = (ziel - cam.location).to_track_quat("-Z", "Y").to_euler()
    cd.lens = 12 / ((hoehe_bild / 2) / (cam.location - ziel).length)

# --- Render-Einstellungen -------------------------------------------------------------------------------------------
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100
sc.render.fps = fps
sc.frame_start, sc.frame_end = 1, N
sc.view_settings.view_transform = "Standard"
sc.render.film_transparent = False

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
wn = world.node_tree
bg = wn.nodes["Background"]


def nebel(farbe, dichte, aniso=0.0):
    vs = wn.nodes.new("ShaderNodeVolumeScatter")
    vs.inputs["Color"].default_value = (*farbe, 1)
    vs.inputs["Density"].default_value = dichte
    vs.inputs["Anisotropy"].default_value = aniso
    wn.links.new(vs.outputs[0], wn.nodes["World Output"].inputs["Volume"])
    try:
        sc.eevee.volumetric_end = abst + 4
        sc.eevee.volumetric_tile_size = "4"
    except AttributeError:
        pass


def material(name, farbe, rau=0.9):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*farbe, 1)
    p.inputs["Roughness"].default_value = rau
    return m


def bodenplatte(farbe, groesse=20):
    bpy.ops.mesh.primitive_plane_add(size=groesse, location=(mitte.x, mitte.y, boden))
    bpy.context.object.data.materials.append(material("boden", farbe))


def licht(name, art, staerke, ort, farbe=(1, 1, 1), groesse=1.0, ziel_=None):
    d = bpy.data.lights.new(name, art)
    d.energy = staerke
    d.color = farbe
    if art == "AREA":
        d.size = groesse
    elif art in ("POINT", "SPOT"):
        d.shadow_soft_size = groesse
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = mitte + Vector(ort)
    o.rotation_euler = ((ziel_ or mitte) - o.location).to_track_quat("-Z", "Y").to_euler()
    return o


def lin(rgb255):
    """sRGB 0-255 -> linear (Blender rechnet linear)."""
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


if args.licht == "studio":
    # wie tools/rundum-blatt.py, nur steht das Licht hier fest und die Figur dreht sich
    bg.inputs[0].default_value = (0.55, 0.56, 0.6, 1)
    bg.inputs[1].default_value = 0.9
    bodenplatte((0.5, 0.5, 0.52))
    licht("key", "AREA", 900, (-3.0, -4.0, 2.5), groesse=4)
    licht("fill", "AREA", 400, (3.5, -3.0, 0.5), groesse=5)
    licht("rim", "AREA", 600, (0.5, 4.0, 2.5), groesse=3)
    licht("top", "AREA", 250, (0, 0, 5), groesse=4)
elif args.licht == "dunkel":
    # Waffen-Probe: einheitlich dunkler Hintergrund ohne Boden, gedaempftes Licht, damit Metall Kanten behaelt
    bg.inputs[0].default_value = (*lin((22, 18, 30)), 1)
    bg.inputs[1].default_value = 1.0
    licht("key", "AREA", 70, (-1.5, -2.0, 1.4), groesse=2)
    licht("fill", "AREA", 18, (2.0, -1.5, 0.3), groesse=3, farbe=lin((126, 144, 165)))
    licht("rim", "AREA", 45, (0.3, 2.0, 1.2), groesse=2)
elif args.licht == "himmelrot":
    # Himmel als Verlauf ueber die Blickrichtung (Kamera blickt waagerecht): unten helles Blutrot, oben dunkler
    tc = wn.nodes.new("ShaderNodeTexCoord")
    sp = wn.nodes.new("ShaderNodeSeparateXYZ")
    mr = wn.nodes.new("ShaderNodeMapRange")
    cr = wn.nodes.new("ShaderNodeValToRGB")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -0.15, 0.45
    cr.color_ramp.elements[0].color = (*lin((225, 58, 48)), 1)        # Blutrot 6 am Horizont
    cr.color_ramp.elements[1].color = (*lin((120, 24, 36)), 1)        # dunkleres Blutrot oben
    wn.links.new(tc.outputs["Generated"], sp.inputs[0])
    wn.links.new(sp.outputs["Z"], mr.inputs["Value"])
    wn.links.new(mr.outputs[0], cr.inputs[0])
    wn.links.new(cr.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 1.4
    bodenplatte(lin((38, 20, 28)))
    mond = lin((225, 58, 48))
    licht("mond", "SPOT", 3200, (0.5, 3.0, 3.2), mond, groesse=0.3,
          ziel_=mitte + Vector((0, 0, 0.45))).data.spot_size = math.radians(28)
    licht("mond_kante", "SPOT", 1800, (-1.6, 2.2, 2.6), mond, groesse=0.3,
          ziel_=mitte + Vector((0, 0, 0.3))).data.spot_size = math.radians(30)
    licht("fuell", "AREA", 90, (0.8, -4.0, 1.2), lin((126, 144, 165)), groesse=5)
elif args.licht == "blutmond":
    himmel = lin((18, 17, 34))                      # Stoff 0: Nachthimmel
    bg.inputs[0].default_value = (*himmel, 1)
    bg.inputs[1].default_value = 1.0
    bodenplatte(lin((38, 34, 40)))
    nebel((0.6, 0.6, 0.65), 0.0015, 0.3)            # leichter Nebel: schwacher Hof um das Gegenlicht
    mond = lin((225, 58, 48))                       # Blutrot 6
    licht("mond", "SPOT", 3200, (0.5, 3.0, 3.2), mond, groesse=0.3,
          ziel_=mitte + Vector((0, 0, 0.45))).data.spot_size = math.radians(28)
    licht("mond_kante", "SPOT", 1800, (-1.6, 2.2, 2.6), mond, groesse=0.3,
          ziel_=mitte + Vector((0, 0, 0.3))).data.spot_size = math.radians(30)
    licht("fuell", "AREA", 160, (0.8, -4.0, 1.2), lin((126, 144, 165)), groesse=5)  # Eisen 5, kuehl und schwach
    # sichtbare Mondscheibe hinter der Figur (nur im Hintergrund, wirft kein Licht)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1.2, location=(mitte.x + 3.2, mitte.y + 30, boden + 7.0))
    mm = bpy.data.materials.new("mond")
    mm.use_nodes = True
    nt = mm.node_tree
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*mond, 1)
    em.inputs["Strength"].default_value = 2.0
    nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    bpy.context.object.data.materials.append(mm)
    try:
        bpy.context.object.visible_shadow = False
    except AttributeError:
        pass
else:  # fackel
    pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
    nf = lin(pal["nebelfarbe"])
    bg.inputs[0].default_value = (*nf, 1)
    bg.inputs[1].default_value = 1.0
    bodenplatte(lin((45, 40, 47)))
    nebel(tuple(max(c, 0.02) for c in nf), 0.05, 0.2)
    warm = lin((214, 170, 64))                      # Messing 5: Flammenlicht
    fackel = licht("fackel", "POINT", 260, (-1.15, -0.65, -0.35), warm, groesse=0.08)
    licht("rest", "AREA", 6, (1.5, -3.0, 2.0), lin((73, 83, 112)), groesse=4)   # Eisen 3: kaum Umgebung
    rng = random.Random(args.seed)
    wert = 1.0
    for i in range(N + 1):                          # leichtes Flackern: glatter Zufallsweg um 1.0, +-15 %
        wert = 0.75 * wert + 0.25 * (1.0 + rng.uniform(-0.3, 0.3))
        fackel.data.energy = 260 * wert
        fackel.data.keyframe_insert("energy", frame=1 + i)

# --- Rendern --------------------------------------------------------------------------------------------------------
if args.standbild or args.winkel:
    sc.render.image_settings.file_format = "PNG"
    liste = [(int(t), "bild%03d" % int(t)) for t in args.standbild.split(",") if t]
    liste += [(1 + int(round(N * (float(w) % 360) / 360)) % N, "w%03d" % int(float(w))) for w in args.winkel.split(",") if w]
    for nr, tag in liste:
        sc.frame_set(nr)
        sc.render.filepath = "%s_%s.png" % (aus, tag)
        bpy.ops.render.render(write_still=True)
        print("DREHFILM", sc.render.filepath)
    sys.exit(0)
if not GIF:
    ims = sc.render.image_settings
    if hasattr(ims, "media_type"):
        ims.media_type = "VIDEO"
    ims.file_format = "FFMPEG"
    ff = sc.render.ffmpeg
    ff.format = "MPEG4"
    ff.codec = "H264"
    ff.constant_rate_factor = "MEDIUM"
    ff.ffmpeg_preset = "GOOD"
    ff.gopsize = fps
    ff.audio_codec = "NONE"
    sc.render.use_file_extension = False
    sc.render.filepath = aus + ".mp4"
    bpy.ops.render.render(animation=True)
    print("DREHFILM", sc.render.filepath, "%d Bilder, %d fps, %d x %d, %.1f MB" % (
        N, fps, W, H, os.path.getsize(sc.render.filepath) / 1e6))
    sys.exit(0)

tmp = arbeitsordner.neu("drehfilm_")
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGB"
sc.render.filepath = os.path.join(tmp, "bild_")
bpy.ops.render.render(animation=True)
bilder = []
for i in range(1, N + 1):
    p = os.path.join(tmp, "bild_%04d.png" % i)
    img = bpy.data.images.load(p)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, img.channels)[::-1, :, :3]
    bilder.append(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8))
    bpy.data.images.remove(img)
shutil.rmtree(tmp, ignore_errors=True)


# --- GIF selbst kodieren: Median-Schnitt-Palette, LZW ---------------------------------------------------------------
def median_schnitt(px, n):
    kisten = [px]
    while len(kisten) < n:
        i = max(range(len(kisten)), key=lambda k: (np.ptp(kisten[k], axis=0).max() if len(kisten[k]) > 1 else -1))
        k = kisten[i]
        if len(k) < 2:
            break
        ach = int(np.argmax(np.ptp(k, axis=0)))
        k = k[np.argsort(k[:, ach], kind="stable")]
        h = len(k) // 2
        kisten[i:i + 1] = [k[:h], k[h:]]
    return np.array([k.mean(axis=0) for k in kisten]).round().astype(np.uint8)


def zuordnen(bild, pal):
    f = bild.reshape(-1, 3).astype(np.int32)
    p = pal.astype(np.int32)
    out = np.empty(len(f), np.uint8)
    for s in range(0, len(f), 65536):
        d = ((f[s:s + 65536, None, :] - p[None, :, :]) ** 2).sum(axis=2)
        out[s:s + 65536] = d.argmin(axis=1)
    return out


def lzw(indizes, min_bits):
    clear, ende = 1 << min_bits, (1 << min_bits) + 1
    tabelle = {bytes([i]): i for i in range(clear)}
    naechster, bits = ende + 1, min_bits + 1
    puffer, nbits, out = 0, 0, bytearray()

    def schreib(code):
        nonlocal puffer, nbits
        puffer |= code << nbits
        nbits += bits
        while nbits >= 8:
            out.append(puffer & 0xFF)
            puffer >>= 8
            nbits -= 8

    schreib(clear)
    w = b""
    for b in indizes:
        wb = w + bytes([b])
        if wb in tabelle:
            w = wb
            continue
        schreib(tabelle[w])
        if naechster < 4096:
            tabelle[wb] = naechster
            naechster += 1
            if naechster > (1 << bits) and bits < 12:
                bits += 1
        else:
            schreib(clear)
            tabelle = {bytes([i]): i for i in range(clear)}
            naechster, bits = ende + 1, min_bits + 1
        w = bytes([b])
    if w:
        schreib(tabelle[w])
    schreib(ende)
    if nbits:
        out.append(puffer & 0xFF)
    return bytes(out)


n_farben = max(2, min(256, args.farben))
probe = np.concatenate([b[::3, ::3].reshape(-1, 3) for b in bilder[::max(1, N // 24)]])
pal = median_schnitt(probe, n_farben)
bits = max(2, int(math.ceil(math.log2(len(pal)))))
pal_voll = np.zeros((1 << bits, 3), np.uint8)
pal_voll[:len(pal)] = pal
verz = int(round(100 / fps))
with open(aus + ".gif", "wb") as fh:
    fh.write(b"GIF89a" + struct.pack("<HHBBB", W, H, 0x80 | 0x70 | (bits - 1), 0, 0))
    fh.write(pal_voll.tobytes())
    fh.write(b"\x21\xFF\x0BNETSCAPE2.0\x03\x01\x00\x00\x00")          # Endlosschleife
    for b in bilder:
        fh.write(struct.pack("<BBBBHBB", 0x21, 0xF9, 4, 0x04, verz, 0, 0))
        fh.write(b"\x2C" + struct.pack("<HHHHB", 0, 0, W, H, 0))
        daten = lzw(zuordnen(b, pal).tobytes(), bits)
        fh.write(bytes([bits]))
        for s in range(0, len(daten), 255):
            blk = daten[s:s + 255]
            fh.write(bytes([len(blk)]) + blk)
        fh.write(b"\x00")
    fh.write(b"\x3B")
print("DREHFILM", aus + ".gif", "%d Bilder, %d fps, %d x %d, %d Farben, %.1f MB" % (
    N, fps, W, H, len(pal), os.path.getsize(aus + ".gif") / 1e6))
