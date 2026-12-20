"""Pruefung aller Ticks: Durchstiche (Stab/Arm gegen Rumpf, Kopf, Beine), Boden, Bildrand der Spielersicht.
Aufruf: blender -b --python pruefen.py -- <warden|bat> <ausgabe.txt>
"""
import math, os, sys
import bpy, bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from bpy_extras.object_utils import world_to_camera_view
sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)
import posen as P
tier, outfile = sys.argv[sys.argv.index("--") + 1:][:2]
root = os.path.abspath(os.path.join(here, "../../../.."))
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
Ci = C.inverted()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(root, "assets/models", "crypt_warden_rest.glb" if tier == "warden" else "bat.glb"))
parts = {o.name.split(".")[0]: o for o in bpy.context.scene.objects if o.type == "MESH"}
sc = bpy.context.scene
cam_d = bpy.data.cameras.new("c")
cam_d.sensor_fit = "VERTICAL"
cam_d.angle_y = math.radians(70)
cam = bpy.data.objects.new("c", cam_d)
sc.collection.objects.link(cam)
sc.camera = cam
sc.render.resolution_x, sc.render.resolution_y = 854, 480
cam.rotation_euler = (math.radians(90), 0, 0)
if tier == "warden":
    cam.location = (0, -3.0, 1.6)      # der Warden schlaegt ab 3 m; naeher ist die Figur noch groesser im Bild
    frames_of, n_ticks = P.warden_pose, 145
    pairs = [("pole", "torso"), ("pole", "head"), ("pole", "gear"), ("pole", "leg_l"), ("pole", "leg_r"), ("pole", "arm_l"),
             ("arm_r", "torso"), ("arm_r", "head"), ("arm_l", "torso"), ("arm_l", "head"), ("arm_l", "gear"), ("arm_r", "gear")]
else:
    cam.location = (0, -4.0, -0.9)
    frames_of, n_ticks = P.bat_pose, 67
    pairs = [("wing_in_px", "body"), ("wing_in_nx", "body"), ("wing_out_px", "head"), ("wing_out_nx", "head"), ("jaw", "body")]
DBG = (52,)
lines = []
worst = {}


def verts(o):
    me = o.data
    return [o.matrix_world @ v.co for v in me.vertices]


def tris(o):
    me = o.data
    me.calc_loop_triangles()
    vs = [o.matrix_world @ v.co for v in me.vertices]
    return vs, [t.vertices[:] for t in me.loop_triangles]


for t in range(n_ticks):
    fr = frames_of(t)
    for n, o in parts.items():
        o.matrix_world = C @ fr.get(n, Matrix.Identity(4)) @ Ci
    bpy.context.view_layer.update()
    trees = {}
    for n, o in parts.items():
        vs, tr = tris(o)
        trees[n] = BVHTree.FromPolygons(vs, tr)
    hits = []
    for a, b in pairs:
        cnt = 0
        for v in verts(parts[a]):
            # innerhalb, wenn ein Strahl nach +x eine ungerade Zahl Flaechen trifft
            n_hit, org = 0, v.copy()
            while True:
                loc, nrm, idx, dist = trees[b].ray_cast(org, Vector((1, 0, 0)))
                if loc is None:
                    break
                n_hit += 1
                org = loc + Vector((1e-4, 0, 0))
            if n_hit % 2 == 1:
                cnt += 1
                if t in DBG and a == "pole" and b == "torso": print("DBG", t, [round(x, 2) for x in (Ci @ v)])
        if cnt:
            hits.append("%s in %s: %d Ecken" % (a, b, cnt))
            worst[(a, b)] = max(worst.get((a, b), 0), cnt)
    allv = [v for o in parts.values() for v in verts(o)]
    miny = min(v.z for v in allv)       # Blender z = oben
    # Boden: nur Warden (Fledermaus schwebt)
    floor_hit = tier == "warden" and miny < -0.005
    out_of_pic = 0
    who = set()
    for n, o in parts.items():
        for v in verts(o):
            c = world_to_camera_view(sc, cam, v)
            if c.z > 0.05 and not (0 <= c.x <= 1 and 0 <= c.y <= 1):
                out_of_pic += 1
                who.add("%s(%s)" % (n, "oben" if c.y > 1 else "unten" if c.y < 0 else "links" if c.x < 0 else "rechts"))
    if who:
        hits.append("Bildrand: " + ",".join(sorted(who)))
    lines.append("t=%3d  tiefster Punkt %.3f m%s  ausserhalb Bild: %d Ecken  %s" % (
        t, miny, "  BODEN!" if floor_hit else "", out_of_pic, "; ".join(hits)))
with open(outfile, "w", encoding="utf-8") as f:
    f.write("\n".join(lines) + "\n\nSchlimmster Durchstich je Paar (Ecken): %s\n" % worst)
print("FERTIG", worst)
