"""Vorschau aus dem Auge des Spielers (Workbench, 854x480, ohne Spiel): nur zum Suchen der Haltungen, nicht zur Abgabe.
Aufruf: blender --background --python vorschau.py -- <Modellordner> <haltungen.json> <fassung> <Ausgabe.png> <Bild> [Bild ...]
Bild: r = Ruhe, l0.5 = halb ausgeholt, s8 = schneller Stoss Tick 8, g8 = aufgeladener Stoss Tick 8"""
import math, os, subprocess, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Matrix, Vector
import haltung as HT

a = sys.argv[sys.argv.index("--") + 1:]
glb, aus, bilder = os.path.abspath(a[0]), os.path.abspath(a[3]), a[4:]
ALLE = HT.lies(a[1]); NAMEN = a[2].split(",")
W = os.path.abspath(os.path.join(HERE, *[".."] * 5))
bpy.ops.wm.read_factory_settings(use_empty=True)
UM = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
CM = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # Kameraraum -> Blender (Blick +y)
sc = bpy.context.scene


def lade(p):
    alt = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=p)
    return [(o, o.matrix_world.copy()) for o in bpy.data.objects if o not in alt and o.type == "MESH"]


teile = lade(os.path.join(glb, "klinge_faust.glb")) + lade(os.path.join(glb, "klinge_aermel.glb"))
def tafel(name, pts, farbe):
    m = bpy.data.meshes.new(name); m.from_pydata(pts, [], [tuple(range(len(pts)))]); o = bpy.data.objects.new(name, m); sc.collection.objects.link(o)
    t = bpy.data.materials.new(name); t.diffuse_color = (*farbe, 1); t.use_nodes = True; bi = bpy.data.images.new(name, 4, 4); bi.pixels[:] = [*farbe, 1] * 16
    k = t.node_tree.nodes.new("ShaderNodeTexImage"); k.image = bi; t.node_tree.nodes.active = k; m.uv_layers.new(); m.materials.append(t)
def scheibe(px, py, rx, ry, z): return [((px + rx * math.cos(w) - 427) / 342.75 * z, z, -(py + ry * math.sin(w) - 240) / 342.75 * z) for w in [i * math.pi / 10 for i in range(20)]]
z = 6.0
for i, (p, f) in enumerate([((427, 262, 11, 14), (.25, .28, .17)), ((427, 292, 22, 20), (.2, .23, .14)), ((404, 320, 4, 26), (.2, .23, .14)), ((450, 320, 4, 26), (.2, .23, .14))]): tafel("g%d" % i, scheibe(*p, z), f)
for i, p in enumerate([(427, 240, 2, 2)]): tafel("f%d" % i, scheibe(*p, .03), (.9, .9, .9))
tafel("hud", [((x - 427) / 342.75 * .03, .03, -(y - 240) / 342.75 * .03) for x, y in ((200, 446), (654, 446), (654, 449), (200, 449))], (.6, .55, .4))
sc.render.engine = "BLENDER_WORKBENCH"; sh = sc.display.shading; sh.light = "FLAT"; sh.color_type = "TEXTURE"; sc.display.render_aa = "OFF"
for m in bpy.data.materials:
    for k in m.node_tree.nodes if m.node_tree else []:
        if k.type == "TEX_IMAGE": k.interpolation = "Closest"
w = bpy.data.worlds.new("w"); sc.world = w; sh.background_type = "VIEWPORT"; sh.background_color = (.012, .009, .012); sc.view_settings.view_transform = "Standard"
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.clip_start = .005; cam.data.sensor_fit = "VERTICAL"; cam.data.angle = math.radians(70); cam.rotation_euler = (math.pi / 2, 0, 0)
sc.render.resolution_x, sc.render.resolution_y = 854, 480; sc.render.resolution_percentage = int(os.environ.get("GROSS", 50))
tmp = []
for i, (v, b) in enumerate([(ALLE[k], b) for k in NAMEN for b in bilder]):
    t = float(b[1:] or 0)
    h = v["ruhe"] if b[0] == "r" else HT.lade(v, t) if b[0] == "l" else HT.schwung(v, t, v["ruhe"] if b[0] == "s" else v["geladen"], 0.0 if b[0] == "s" else 1.0)
    M = h.m(); M = M @ np.diag([HT.SCHRUMPF] * 3 + [1.0])
    q = (np.array([[0, 0, 0, 1], [0, 0, .3042, 1]]) @ M)[:, :3]
    print("BILD", b, "parier", HT.px(q[0]).round().tolist(), "spitze", HT.px(q[1]).round().tolist(), "reich %.3f" % np.linalg.norm(q[1]))
    K = Matrix(M.T.tolist())
    for o, alt in teile: o.matrix_world = CM @ K @ UM.inverted() @ alt
    p = aus + ".%02d.png" % i; sc.render.filepath = p; bpy.ops.render.render(write_still=True); tmp.append(p)
sp = min(int(os.environ.get("SPALTEN", 4)), len(tmp)); 
while len(tmp) % sp: tmp.append(tmp[-1])
subprocess.run(["ffmpeg", "-v", "error", "-y", *sum((["-i", p] for p in tmp), []), "-filter_complex", "".join("[%d]pad=iw+4:ih+4:2:2:gray[p%d];" % (i, i) for i in range(len(tmp))) + "".join("[p%d]" % i for i in range(len(tmp))) +
                ("xstack=inputs=%d:layout=" % len(tmp) + "|".join("%s_%s" % ("+".join(["w0"] * (i % sp)) or "0", "+".join(["h0"] * (i // sp)) or "0") for i in range(len(tmp))) if len(tmp) > 1 else "null"), aus], check=True)
for p in set(tmp): os.remove(p)
