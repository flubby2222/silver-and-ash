"""Blender im Hintergrund. Winkel wie in GormPose, Zeit in Schlägen."""
import math
import sys
from pathlib import Path
import bpy
from mathutils import Matrix

sys.dont_write_bytecode = True
out = Path(__file__).resolve().parent / "_arbeit"
root = out.parents[4]
source = root / "tools/models/gorm.py"
sys.path.insert(0, str(source.parent))
import psx as p
from psx import G, V
import gorm_base as g

# Nur die Definitionen laden. Der unbedingte Export am Modulende schreibt in assets.
code, sep, tail = source.read_text(encoding="utf-8").rpartition('\nexport_to(OUT_DIR, "gorm_")')
assert sep and not tail.strip()
model = {"__file__": str(source)}
exec(compile(code, str(source), "exec"), model)
bpy.ops.wm.read_factory_settings(use_empty=True)
p.TMP = str(out)
p.setup_render(720, 480)
cam = p.camera()
cam.data.angle = 2 * math.atan(math.tan(math.radians(35)))

def image(name):
    return bpy.data.images.load(str(root / "assets" / (name + ".png")))

body = p.pass_material("Brust", image("models/gorm_body_phase2"))
limbs = p.pass_material("Glieder", image("models/gorm_limbs"))
coll, parts, link, hook = model["build_model"](body, limbs)
room = p.build_room({k: image("textures/catacomb_" + k) for k in ("wall", "floor", "ceiling")},
                    half=8, height=6, back=-11, front=19)
by = {o.name: o for o in parts}
import numpy as np
from math import sin, cos, pi, radians
import csv

# Zeiten in Bildern zu 1/20 s. Spalten: Rumpf, Drehung, Kopf, Kiefer,
# Kettenarm (heben, öffnen, beugen), Keulenarm ebenso, Beine N/P (Hüfte, Knie),
# seitliche Neigung, Anteil der in Laufrichtung ausgerichteten Beine.
ready = [-42,36,34,-14, 40,16,55, -25,12,95, 30,-20,-20,-48, 0,0]
sight = [-24,46,21,-8, 24,12,59, -35,32,89, 42,-32,4,-42, 0,1]
load = [-49,47,38,-8, 47,10,78, -34,28,110, 67,-62,-6,-64, 0,1]
rest = [-8,0,-6,-22, 8,18,24, 8,18,24, 0,0,0,0, 0,1]
tired = [-39,9,0,-36, 32,21,44, 0,26,74, 46,-46,14,-38, 0,1]
impact = [-25,52,15,-26, 34,8,66, -41,34,98, 54,-46,-22,-55, 0,1]
brake = [-47,16,12,-30, 18,51,65, 2,50,73, 62,-42,-13,-52, 0,1]
skid = [-17,-12,-12,-24, -12,42,37, 24,46,52, 17,-46,56,-31, 0,1]

def ease(x):
    x = max(0, min(1, x))
    return x*x*(3-2*x)

def blend(t, keys):
    for (a, u), (b, v) in zip(keys, keys[1:]):
        if t <= b:
            k = ease((t-a)/(b-a))
            return np.array(u)*(1-k) + np.array(v)*k
    return np.array(keys[-1][1], float)

def run(t, curve=0):
    # Ein Doppelschritt pro Schlag, die Ferse klappt nach dem Abdruck hoch.
    a = 2*pi*t/10
    q = cos(a)
    def leg(side):
        return [19 + side*36*q, -24 - 58*max(0, -side*sin(a))**2]
    return np.array([-37-4*cos(2*a), 34+6*q, 29+3*cos(2*a), -15,
                     32-9*q, 13, 72+6*q+abs(curve), -20+20*q, 21, 90-15*q,
                     *leg(1), *leg(-1), curve, 1])

def motion(t, miss):
    if t < 20:
        return blend(t, [(0,ready),(9,sight),(16,load),(18,load),(20,run(0))])
    if t <= 50:
        return run(t, 13*ease((t-40)/10) if miss else 0)
    if miss:
        return blend(t, [(50,run(0,13)),(55,brake),(60,skid),(65,tired),(78,tired),(90,rest)])
    return blend(t, [(50,run(0)),(53,impact),(56,impact),(61,tired),(69,tired),(80,rest)])

T = Matrix.Translation
def turn(deg):
    return Matrix.Rotation(radians(deg),4,'Z')

def place(values, origin, yaw, flight):
    t,r,h,j,a,b,c,d,e,f,n,k,m,l,bank,u = values
    angles = dict(torso=(t,0,r),head=(h,0,-r+4),jaw=(j,0,0),
                  upper_arm_nx=(a,b,0),forearm_nx=(c,0,0),
                  upper_arm_px=(d,e,0),forearm_px=(f,0,0),
                  thigh_nx=(n,8,0),shin_nx=(k,0,0),
                  thigh_px=(m,10,0),shin_px=(l,0,0))
    frames = {}
    base = T(origin) @ turn(yaw)
    for o in parts:
        name, parent = o.name, o["parent"]
        pivot = G(o["pivot"])
        lift, spread, twist = angles.get(name, (0,0,0))
        side = 1 if name.endswith("px") else -1
        local = turn(twist) @ g.abduct(side, spread) @ p.raise_fwd(lift)
        if not parent:
            mat = base @ T(pivot) @ g.abduct(1,bank) @ local
        else:
            mat = frames[parent] @ T(pivot-G(by[parent]["pivot"]))
            if name.startswith("thigh"):
                # Knie nach vorn trotz verwrungener Brust. Keine zusätzlichen Knochen.
                rot = mat.to_quaternion().slerp(base.to_quaternion(),float(u))
                mat = T(mat.translation) @ rot.to_matrix().to_4x4()
            mat = mat @ local
        frames[name] = mat
    def low(name):
        return min((frames[name] @ v.co).z for v in by[name].data.vertices)
    dz = flight - min(low("shin_nx"),low("shin_px"))
    for name in frames:
        frames[name].translation.z += dz
        by[name].matrix_world = frames[name]
    return frames, dz, low("club")

# Die unveränderten Säulen seitlich der Bahn geben der Kamerafahrt Maßstab.
bpy.ops.import_scene.gltf(filepath=str(root/"assets/models/column_intact.glb"))
stone = p.pass_material("Säule", image("models/column_intact"))
columns = []
for obj in list(bpy.context.selected_objects):
    if obj.type != "MESH":
        continue
    local = obj.matrix_world.copy()
    obj.data.materials.clear()
    obj.data.materials.append(stone)
    for x in (-5.7,5.7):
        for y in (-4,3,10,16):
            col = obj.copy()
            col.parent = None
            coll.objects.link(col)
            col.matrix_world = T(V(x,y,0)) @ local
            columns.append(col)
    p.write_light(columns[0])
room += columns

def scene(t, miss):
    # 6 m/s; 9 m Anlauf. Beim Ausweichen knickt der Kurs um höchstens 13° ab.
    s = max(0, min(30,t-20))
    end = max(0,t-50)
    track = ease((t-40)/15) if miss else 0
    distance = 11.45 - .3*s
    if miss:
        travel = min(10,end)
        distance -= .3*travel*(1-travel/20)
        camera = V(-4.3*ease((t-39)/10),0,1.6)
        x = -.45 - .72*track
    else:
        distance -= .42*ease(end/4)
        camera = V(0,-3.6*(1-(1-min(end/10,1))**3),1.6)
        x = -.45
    origin = V(x,distance,0)
    target = V(x*ease((t-39)/10) if miss else 0,distance,1.6)
    return origin, -13*track, camera, target

def render(tag, t, miss=False, view=None, special=None):
    origin, yaw, camera, target = scene(t, miss)
    values = motion(t,miss)
    if view:
        origin, target, yaw = V(0,0,0), V(0,0,1.6), 0
        camera = V(-7.8,0,1.6) if view == "s" else V(0,-int(view),1.6)
    if special == "curve":
        yaw, values = -13, run(2,14)
    if special == "wall":
        values = run(0)
        values[2:7] = [16,-8,25,9,78]
    flight = .09*max(0,-cos(2*pi*t/5)) if 20<=t<=50 else 0
    frames,dz,club = place(values,origin,yaw,flight)
    fist = frames["forearm_nx"] @ G(V(0,-.88,.06))
    drag = ease((t-18)/6)*(1-ease((t-50)/12))
    trail = turn(yaw) @ V(-.28,.08+.64*drag,0)
    foot = V(fist.x,fist.y,.11) + trail*drag
    chain = model["chain_poly"](link,hook,[fist,foot,foot+trail],coll)
    objects = parts + chain
    for o in objects:
        p.write_light(o)
    print("CHECK",tag,round(dz,3),round(club,3),round(fist.z,3),flush=True)
    w,h = (464,304) if view else (640,360)
    p.setup_render(w,h)
    cam.data.angle = 2*math.atan(math.tan(radians(35))* (h/480 if view else 1))
    cam.data.shift_y = -.065 if view else 0
    p.aim(cam,camera,target)
    side = view == "s"
    passes = p.render_passes(tag, objects if side else objects+room)
    p.save_png(p.compose(passes,"ansicht" if side else "spiel"),str(out/(tag+".png")))
    for mode in ("light","base","dist"):
        (out/(tag+"_"+mode+".exr")).unlink()
    for obj in chain:
        mesh = obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)

with (out.parent/"haltungen.csv").open(encoding="utf-8") as file:
    keys = [(int(row["frame"]), i>=12, {7:"curve",8:"wall"}.get(i))
            for i,row in enumerate(csv.DictReader(file))]
args = sys.argv[sys.argv.index("--")+1:]
def check():
    for miss, length in ((False,80),(True,90)):
        for t in range(length+1):
            values = motion(t,miss)
            frames,dz,club = place(values,V(0,0,0),0,0)
            hand = min((frames["forearm_nx"] @ v.co).z for v in by["forearm_nx"].data.vertices)
            if hand < 0 or club < 0:
                raise ValueError(("Bodenkontakt",miss,t,hand,club))

check()
if "check" in args:
    pass
elif "seite" in args:
    for i,(t,miss,special) in enumerate(keys):
        render(f"k{i:02}_s",t,miss,"s",special)
else:
    for i,(t,miss,special) in enumerate(keys):
        for view in ("6","12","s"):
            render(f"k{i:02}_{view}",t,miss,view,special)
    for miss, length in ((False,80),(True,90)):
        for t in range(length):
            if miss and t<40:
                continue
            render(("l" if miss else "t")+f"{t:03}",t,miss)
