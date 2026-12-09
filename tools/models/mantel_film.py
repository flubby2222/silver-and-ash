"""Mantel-Film: rendert die Bewegung des flexiblen Mantelsaums (mantel_lib.py) als Bildfolge aus dem Spiel-Modell.

Aufruf (aus dem Repository-Wurzelverzeichnis):
  blender --background --python tools/models/mantel_film.py -- <hunter.glb> <ausgabeordner>
      [--szenario wind_vorn,lauf] [--ansicht hinten,seite] [--param k=v,...] [--ohne-grenzen]
      [--fps 30] [--breite 480] [--hoehe 640] [--cache ordner] [--stand 0,30,60]

Je Szenario und Ansicht entsteht <ausgabeordner>/<szenario>_<ansicht>/f000.png ... (30 Bilder je Sekunde, die Rechnung laeuft
mit 60 Ticks je Sekunde und wird jeden zweiten Tick abgetastet). Anschliessend mit tools/models/mantel_kodieren.py zu MP4,
GIF und Bildstreifen verpacken (ffmpeg).

Kamera und Licht: die Kamera folgt dem Spieler im Koerperrahmen (Blickrichtung des Spielers = Bildrichtung), der Boden mit
Schachbrett wandert entgegen der Bewegung durchs Bild, so sieht man Lauf und Drehung. Ansichten: hinten (wie das Key-Art) und
seite (von der linken Seite der Figur, sie blickt nach links). Das Studiolicht dreht mit der Ansicht mit.

Nur der Mantel (coat_l, coat_r) und die Beine (leg_hose, boot_l, boot_r) werden je Bild neu gesetzt; alle anderen Teile bleiben
in Ruhe (Arme hängen am Koerper). Wie bei den anderen Werkzeugen steht das Modell hinter einem gespiegelten Elternobjekt,
damit links und rechts stimmen (das Spiel rechnet linkshaendig, Blender rechtshaendig).
"""
import argparse
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mantel_lib as ml  # noqa: E402

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("aus")
ap.add_argument("--szenario", default="ruhe,wind_vorn,wind_hinten,wind_links,wind_rechts,boeig,lauf,drehung")
ap.add_argument("--ansicht", default="hinten,seite", help="vorn, hinten, links (Kamera links vom Jaeger), rechts, seite = links")
ap.add_argument("--symmetrie", default="rechts", choices=("alt", "rechts", "links"))
ap.add_argument("--nah", action="store_true", help="Nahansicht auf Stiefel und Saum (Bildhoehe 0,9 m)")
ap.add_argument("--mitte", type=float, default=None, help="Hoehe des Blickpunkts (m), z. B. 0,82 fuer die Hueft-Nahaufnahme (Runde 5)")
ap.add_argument("--bildhoehe", type=float, default=None, help="sichtbare Hoehe im Bild (m), z. B. 0,55 fuer die Hueft-Nahaufnahme")
ap.add_argument("--marke", default="", help="Zusatz im Ordnernamen (z. B. alt)")
ap.add_argument("--param", default="")
ap.add_argument("--ohne-grenzen", action="store_true")
ap.add_argument("--ohne-durchdringungs-check", action="store_true",
                help="NUR fuer Gegenproben: den harten Check (durchdringung_check.py) vor dem Rendern auslassen; im Bericht nennen")
ap.add_argument("--check-jeden", type=int, default=1, help="harter Check nur jedes n-te Bild (Standard: jedes; der Pruefer rechnet ohnehin jedes)")
ap.add_argument("--check-bilder", default="", help="Ordner fuer die Trefferbilder des Checks (leer: keine)")
ap.add_argument("--fps", type=int, default=30)
ap.add_argument("--breite", type=int, default=480)
ap.add_argument("--hoehe", type=int, default=640)
ap.add_argument("--cache", default="", help="Ordner fuer die gerechneten Mantelfolgen (gemeinsam mit mantel_pruefen.py)")
ap.add_argument("--stand", default="", help="nur diese Bildnummern rendern (zum Pruefen von Licht und Ausschnitt)")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
param = ml.param_lesen(a.param)
os.makedirs(a.aus, exist_ok=True)

fig = ml.Figur(os.path.abspath(a.glb), a.symmetrie)             # leert die Szene und laedt das Modell
rig, ausn = ml.rig_bauen(fig, param)
sc = bpy.context.scene
objs = fig.objs
mirror = bpy.data.objects.new("spiegel", None)
sc.collection.objects.link(mirror)
for o in bpy.data.objects:
    if o.parent is None and o is not mirror and o.type in ("MESH", "EMPTY", "ARMATURE"):
        o.parent = mirror
mirror.scale = (-1, 1, 1)
bpy.context.view_layer.update()
BEWEGT = ("coat_l", "coat_r", "leg_hose", "boot_l", "boot_r")
ORT = {n: np.array(objs[n].location) for n in BEWEGT}


def setze(obj_name, verts_spiel):
    o = objs[obj_name]
    v = ml.nach_blender(verts_spiel) - ORT[obj_name]
    o.data.vertices.foreach_set("co", v.astype(np.float32).ravel())
    o.data.update()


# --- Boden: heller Grund und dunkle Schachbrettfelder, deren Ecken je Bild im Koerperrahmen neu gesetzt werden --------------
FELD = 0.5
GX = range(-10, 10)
GZ = range(-8, 40)
dunkel = [(x, z) for x in GX for z in GZ if (x + z) % 2 == 0]
ecken_w = np.array([[(x + dx) * FELD, 0.0, (z + dz) * FELD] for (x, z) in dunkel for dx, dz in ((0, 0), (1, 0), (1, 1), (0, 1))])
boden_me = bpy.data.meshes.new("boden")
boden_me.from_pydata([tuple(p) for p in ml.nach_blender(ecken_w).tolist()], [],
                     [tuple(range(4 * k, 4 * k + 4)) for k in range(len(dunkel))])
boden = bpy.data.objects.new("boden", boden_me)
sc.collection.objects.link(boden)
boden.parent = mirror


def material(name, farbe, rau=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*farbe, 1)
    p.inputs["Roughness"].default_value = rau
    return m


boden_me.materials.append(material("feld", (0.16, 0.15, 0.18)))
bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, -0.002))
grund = bpy.context.object
grund.data.materials.append(material("grund", (0.34, 0.33, 0.36)))

# --- Render-Grundlagen ----------------------------------------------------------------------------------------------
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = a.breite, a.hoehe, 100
sc.render.image_settings.file_format = "PNG"
sc.view_settings.view_transform = "Standard"
sc.world = bpy.data.worlds.new("w")
sc.world.use_nodes = True
bg = sc.world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.55, 0.56, 0.6, 1)
bg.inputs[1].default_value = 0.9

cd = bpy.data.cameras.new("cam")
cd.sensor_fit = "VERTICAL"
cd.sensor_height = 24
cd.lens = 50
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
MITTE = Vector((0.0, 0.0, 0.55 if a.nah else 0.93))                   # Blickpunkt (Blender), Hoehe des Mantelsaums im Bild mittig
BILDHOEHE = 0.9 if a.nah else 2.2
if a.mitte is not None:
    MITTE = Vector((0.0, 0.0, a.mitte))
if a.bildhoehe is not None:
    BILDHOEHE = a.bildhoehe
ABST = (BILDHOEHE / 2) / math.tan(math.atan(12 / 50))

LICHTER = {}
for name, art, staerke, ort, gr in (("key", "AREA", 900, (-3.0, -4.0, 2.5), 4), ("fill", "AREA", 400, (3.5, -3.0, 0.5), 5),
                                    ("rim", "AREA", 600, (0.5, 4.0, 2.5), 3), ("top", "AREA", 250, (0, 0, 5), 4)):
    d = bpy.data.lights.new(name, art)
    d.energy, d.size = staerke, gr
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    LICHTER[name] = (o, Vector(ort))


def ansicht_setzen(ansicht):
    """Kamera und Licht fuer hinten (Kamera bei +y, Figur blickt von der Kamera weg) oder seite (Kamera bei +x)."""
    az = {"hinten": math.pi, "seite": math.pi / 2, "links": math.pi / 2, "rechts": -math.pi / 2, "vorn": 0.0}[ansicht]       # Drehung der Vorn-Ansicht um z
    rot = lambda v: Vector((v.x * math.cos(az) - v.y * math.sin(az), v.x * math.sin(az) + v.y * math.cos(az), v.z))
    cam.location = MITTE + rot(Vector((0.0, -ABST, 0.0)))
    cam.rotation_euler = (MITTE - cam.location).to_track_quat("-Z", "Y").to_euler()
    for o, ort in LICHTER.values():
        o.location = MITTE + rot(ort)
        o.rotation_euler = (MITTE - o.location).to_track_quat("-Z", "Y").to_euler()


def boden_setzen(x, z, yaw):
    """Schachbrett in den Koerperrahmen: Bodenpunkte der Welt relativ zum Spieler (x, z, Blickrichtung yaw)."""
    eb = ml.zum_koerper(ecken_w, x, z, yaw)
    v = ml.nach_blender(eb).astype(np.float32)
    boden_me.vertices.foreach_set("co", v.ravel())
    boden_me.update()


# Harter Check VOR jedem Rendern: bei einem Treffer kein einziges Bild (Entscheidung nach Runde 3, siehe LIESMICH)
if a.ohne_durchdringungs_check:
    print("DURCHDRINGUNG UEBERSPRUNGEN (--ohne-durchdringungs-check)", flush=True)
else:
    rot = False
    for name in a.szenario.split(","):
        res = ml.simuliere(rig, ml.szenario(name), grenzen=not a.ohne_grenzen)
        folge = ml.folge_cache(fig, rig, res, ausn, a.cache, ml.cache_name(name, param, a.ohne_grenzen, a.symmetrie))
        rot |= ml.durchdringung_pruefen(fig, res, folge, name, a.check_bilder, jeden=a.check_jeden)
    if rot:
        print("DURCHDRINGUNG ROT: keine Bilder gerendert", flush=True)
        sys.exit(1)

SCHRITT = max(1, round(60 / a.fps))
for name in a.szenario.split(","):
    res = ml.simuliere(rig, ml.szenario(name), grenzen=not a.ohne_grenzen)
    folge = ml.folge_cache(fig, rig, res, ausn, a.cache, ml.cache_name(name, param, a.ohne_grenzen, a.symmetrie))
    ticks = list(range(0, res["n"], SCHRITT))
    if a.stand:
        ticks = [ticks[int(k)] for k in a.stand.split(",")]
    for ans in a.ansicht.split(","):
        ansicht_setzen(ans)
        ordner = os.path.join(a.aus, "%s%s%s_%s" % (name, "_ohne" if a.ohne_grenzen else "", a.marke, ans))
        os.makedirs(ordner, exist_ok=True)
        for k, i in enumerate(ticks):
            bt = fig.beinteile(res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i])
            for n in ("leg_hose", "boot_l", "boot_r"):
                setze(n, bt[n])
            setze("coat_l", folge[i][:fig.n_l])
            setze("coat_r", folge[i][fig.n_l:])
            boden_setzen(res["x"][i], res["z"][i], res["yaw"][i])
            bpy.context.view_layer.update()
            nr = int(a.stand.split(",")[k]) if a.stand else k
            sc.render.filepath = os.path.join(ordner, "f%03d.png" % nr)
            bpy.ops.render.render(write_still=True)
        print("MANTELFILM", ordner, len(ticks), "Bilder", flush=True)
