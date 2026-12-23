"""Schnelle Vorschau (Workbench): Hand, Messer und Aermel aus dem Auge des Spielers und aus der Naehe.
Aufruf: blender --background --python vorschau.py -- <Ausgabeordner> <fassung> <haltung-nr>"""
import math, os, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Matrix, Vector
import wurfhand as WH, haltungen as HL, aermel

aus, fassung, nr = sys.argv[sys.argv.index("--") + 1:][:3]
os.makedirs(aus, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
FARBE = {"Hand": (.36, .32, .32), "Zeige": (.45, .38, .36), "Mittel": (.38, .34, .36), "Ring": (.42, .36, .34), "Klein": (.38, .34, .36), "Daumen": (.50, .42, .38),
         "Klinge": (.55, .60, .68), "arm_cuff": (.6, .6, .6), "arm_forearm": (.15, .18, .3)}
B = lambda p: (p[0], -p[2], p[1])


def objekt(name, V, F, farben):
    m = bpy.data.meshes.new(name); m.from_pydata([B(p) for p in V], [], F)
    a = m.color_attributes.new("c", "FLOAT_COLOR", "CORNER")
    for p, c in zip(m.polygons, farben):
        for l in p.loop_indices: a.data[l].color = (*[x ** 2.2 for x in c], 1)
    o = bpy.data.objects.new(name, m); bpy.context.scene.collection.objects.link(o); return o


h, lagen = HL.fertig(HL.HALTUNGEN[fassung][int(nr)])
netz, fs, t = WH.bauen(h)
R = HL.rahmen()
welt = lambda P: (np.asarray(P) @ R.T) * HL.K * 0.001 + HL.GELENK
objekt("Hand", welt(netz["v"]), netz["f"], [FARBE[x] for x in netz["teil"]])
for name, V, F, uv in aermel.teile(HL.GELENK, HL.ARM):
    objekt(name, V, F, [FARBE[name]] * len(F))
bpy.ops.import_scene.gltf(filepath=os.path.join(WH.WURZEL, "assets", "models", "throwing_knife.glb"))
messer = [o for o in bpy.context.scene.objects if o.name.startswith("knife")][0]
V = np.array([(lambda v: (v.x, v.z, -v.y))(messer.matrix_world @ v.co) for v in messer.data.vertices]) / 1.8 * 1000
F = [tuple(p.vertices) for p in messer.data.polygons]
bpy.data.objects.remove(messer)
M, ort = lagen[0]
for M_, ort_ in lagen:
    P = (V - (0, 0, WH.GRIFFPUNKT)) * HL.MESSER / HL.K @ M_.T + ort_
    objekt("Klinge", welt(P), F, [FARBE["Klinge"] if V[list(f)].mean(0)[2] > -3 else (.45, .15, .12) if V[list(f)].mean(0)[2] < -80 else (.3, .25, .2) for f in F])
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "STUDIO"; sh.color_type = "VERTEX"; sh.show_cavity = True; sh.cavity_type = "BOTH"
w = bpy.data.worlds.new("w"); sc.world = w; sh.background_type = "VIEWPORT"; sh.background_color = (.05, .05, .07)
sc.view_settings.view_transform = "Standard"
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start = .001
def bild(name, von, nach, fov, w, h_):
    cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(fov)
    cam.location = B(von); d = Vector(B(nach)) - Vector(B(von)); cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x, sc.render.resolution_y = w, h_; sc.render.resolution_percentage = 100
    sc.render.filepath = os.path.join(aus, name); bpy.ops.render.render(write_still=True)
bild("auge.png", (0, 0, 0), (0, 0, 1), 70, 1280, 720)
c = welt([ort])[0]
bild("nah.png", c * 0.25, c, 28, 640, 640)
for n, v in (("links", (.3, 0, 0)), ("oben", (0, .3, -.001)), ("rechts", (-.3, 0, .0)), ("vorn", (.05, .05, .3))):
    bild(n + ".png", c + np.array(v), c, 32, 480, 480)
