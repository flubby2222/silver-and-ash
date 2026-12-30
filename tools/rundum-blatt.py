"""Rundum-Blatt: rendert ein GLB-Modell aus 8 Richtungen (je 45 Grad) mit gleicher Kamera und gleichem Licht
und fuegt die Ansichten zu einem Blatt (4 x 2) zusammen.

Aufruf:
  blender --background --python tools/rundum-blatt.py -- <modell.glb> <ausgabeordner>
      [--mirror] [--width 700] [--height 1000] [--name rundum_blatt.png] [--keep-single]

      [--ansichten 0,90,180,45:30] [--ziel x,y,z --ausschnitt 0.4] [--vergleich alt.glb] [--spalten 4]

  --mirror       Bilder waagerecht spiegeln (das Spiel rechnet linkshaendig; so sieht das Blatt aus wie im Spiel)
  --keep-single  die Einzelbilder (ansicht_000.png ...) im Ausgabeordner behalten
  --ansichten    eigene Blickrichtungen statt der acht Standardansichten: Azimut in Grad (0 = vorn, 90 = rechte Seite
                 der Figur), optional ":Hoehenwinkel" (z. B. 45:30 = schraeg von vorn oben)
  --ziel         Nahansicht: Mittelpunkt in glTF-Achsen (y oben, z vorn) statt der Modellmitte, z. B. die Hand
  --ausschnitt   Nahansicht: Bildhoehe in Metern (orthografisch); ohne Angabe die ganze Figur
  --vergleich    zweites Modell (z. B. die alte Fassung): wird mit denselben Ansichten als obere Zeile(n) gerendert,
                 das Hauptmodell darunter. Gleiche Kamera, gleiches Licht, gleicher Massstab. Mehrere Modelle mit Komma
                 getrennt (Varianten): je Modell eine Zeile in dieser Reihenfolge, das Hauptmodell zuletzt.
  --spalten      Ansichten je Zeile (Standard 4)
  --tiefe        Nahansicht: nur zeigen, was hoechstens so viele Meter vor oder hinter dem Ziel liegt (Kamera-Clipping),
                 damit z. B. der Rumpf die Hand in der Seitenansicht nicht verdeckt
  --kein-boden   ohne Bodenplatte, fuer Ansichten von unten (negativer Hoehenwinkel)
  --wie-spiel    Rueckseiten weglassen wie das Spiel: So sieht man, wo man in ein Modell hineinschaut (#1783)
  --licht        Faktor auf alles Licht (Vorgabe 1): Nahansichten heller Haut laufen sonst weiss zu, dort etwa 0.45
  --ohne         Teile ausblenden, deren Name mit einem der Praefixe beginnt (z. B. --ohne skirt,coat,belt)
Das Modell steht in glTF-Achsen (y oben, z vorn); die Vorderansicht ist das erste Bild links oben.

Beispiele:
  Rundum:          ... -- figur.glb out --mirror --name rundum_blatt.png
  Hand nah:        ... -- figur.glb out --ansichten 0,180,270,90 --ziel 0.43,1.37,0.07 --ausschnitt 0.35 --width 450 --height 500
  Taille alt/neu:  ... -- neu.glb out --ansichten 0,90,180,315:20 --ziel 0,0.98,0 --ausschnitt 0.9 --vergleich alt.glb
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.dirname(_os.path.abspath(__file__)))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("out")
ap.add_argument("--mirror", action="store_true")
ap.add_argument("--width", type=int, default=700)
ap.add_argument("--height", type=int, default=1000)
ap.add_argument("--name", default="rundum_blatt.png")
ap.add_argument("--keep-single", action="store_true")
ap.add_argument("--ansichten", default="")
ap.add_argument("--ziel", default="")
ap.add_argument("--ausschnitt", type=float, default=0.0)
ap.add_argument("--vergleich", default="")
ap.add_argument("--spalten", type=int, default=4)
ap.add_argument("--tiefe", type=float, default=0.0)
ap.add_argument("--ohne", default="")
ap.add_argument("--kein-boden", action="store_true")
ap.add_argument("--wie-spiel", action="store_true")
ap.add_argument("--licht", type=float, default=1.0)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.out = os.path.abspath(args.out)
args.glb = os.path.abspath(args.glb)
os.makedirs(args.out, exist_ok=True)
W, H = args.width, args.height

bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.context.scene.objects if o not in before]


groups = []
for vg in (t for t in args.vergleich.split(",") if t):
    groups.append(load(os.path.abspath(vg)))
groups.append(load(args.glb))
if args.ohne:
    weg = tuple(t for t in args.ohne.split(",") if t)
    for g in groups:
        for o in list(g):
            if o.type == "MESH" and o.name.startswith(weg):
                g.remove(o)
                bpy.data.objects.remove(o, do_unlink=True)
objs = [o for g in groups for o in g if o.type == "MESH"]
if args.wie_spiel:
    for o in objs:
        for slot in o.material_slots:
            slot.material.use_backface_culling = True
mn = Vector((1e9,) * 3)
mx = Vector((-1e9,) * 3)
for o in objs:
    for c in o.bound_box:
        w = o.matrix_world @ Vector(c)
        mn = Vector(map(min, mn, w))
        mx = Vector(map(max, mx, w))
ctr = (mn + mx) / 2
h = mx.z - mn.z
floor_z = mn.z
if args.ziel:
    gx, gy, gz = (float(v) for v in args.ziel.split(","))
    ctr = Vector((gx, -gz, gy))                     # glTF (y oben, z vorn) -> Blender (z oben, -y vorn)
if args.ausschnitt > 0:
    h = args.ausschnitt / 1.12

sc = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.film_transparent = False
sc.view_settings.view_transform = "Standard"

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.55, 0.56, 0.6, 1)
bg.inputs[1].default_value = 0.9 * args.licht

if not args.kein_boden:
    bpy.ops.mesh.primitive_plane_add(size=20, location=(ctr.x, ctr.y, floor_z))
    fl = bpy.context.object
    m = bpy.data.materials.new("boden")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.5, 0.5, 0.52, 1)
    fl.data.materials.append(m)

cam_data = bpy.data.cameras.new("cam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = h * 1.12
if args.tiefe > 0:
    cam_data.clip_start, cam_data.clip_end = 8 - args.tiefe, 8 + args.tiefe
cam = bpy.data.objects.new("cam", cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
rig = bpy.data.objects.new("rig", None)
sc.collection.objects.link(rig)
rig.location = ctr


def light(name, kind, energy, loc, size=3):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy * args.licht
    if kind == "AREA":
        d.size = size
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = ctr + Vector(loc)
    o.rotation_euler = (ctr - o.location).to_track_quat("-Z", "Y").to_euler()
    o.parent = rig
    o.matrix_parent_inverse = rig.matrix_world.inverted()


# Das Licht dreht mit der Kamera: jede Ansicht gleich ausgeleuchtet
light("key", "AREA", 900, (-3.0, -4.0, 2.5), 4)
light("fill", "AREA", 400, (3.5, -3.0, 0.5), 5)
light("rim", "AREA", 600, (0.5, 4.0, 2.5), 3)
light("top", "AREA", 250, (0, 0, 5), 4)

cam.parent = rig
tmp = args.out if args.keep_single else arbeitsordner.neu("rundum_")
if args.ansichten:
    views = []
    for t in args.ansichten.split(","):
        az, _, el = t.partition(":")
        views.append((float(az), float(el or 0)))
else:
    views = [(i * 45.0, 0.0) for i in range(8)]
cols = max(1, min(args.spalten, len(views)))
rows_img = []
for gi, grp in enumerate(groups):
    for g2 in groups:
        for o in g2:
            o.hide_render = g2 is not grp
    tiles = []
    for az, el in views:
        rig.rotation_euler = (0, 0, math.radians(az))
        e = math.radians(el)
        cam.location = Vector((0, -8 * math.cos(e), 8 * math.sin(e)))
        cam.rotation_euler = (math.radians(90) - e, 0, 0)
        bpy.context.view_layer.update()
        p = os.path.join(tmp, "ansicht_%s%03d_%02d.png" % ("v" if gi < len(groups) - 1 else "", int(az), int(el)))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(p)
        a = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
        if args.mirror:
            a = a[:, ::-1]
        tiles.append(a)
    while len(tiles) % cols:
        tiles.append(np.ones_like(tiles[0]))
    for r in range(0, len(tiles), cols):
        rows_img.append(np.concatenate(tiles[r:r + cols], axis=1))
sheet = np.concatenate(rows_img[::-1], axis=0)  # Blender-Bilder stehen auf dem Kopf (unten zuerst)
im = bpy.data.images.new("blatt", W * cols, H * len(rows_img))
im.pixels = sheet.ravel()
im.filepath_raw = os.path.join(args.out, args.name)
im.file_format = "PNG"
im.save()
print("BLATT", im.filepath_raw)
