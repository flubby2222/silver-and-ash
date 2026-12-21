import os
"""Blender 5.3 -b -t 6 --python probe.py [-- film]"""
import math
from bpy_extras.object_utils import world_to_camera_view
import subprocess
import sys
from pathlib import Path
from types import SimpleNamespace

sys.dont_write_bytecode = True
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parent
BASE = OUT.parent
ASSETS = BASE.parents[3] / 'assets/models'
sys.path[:0] = [str(ASSETS.parents[1] / 'tools/models'), str(BASE / 'vorlage')]
import hand_bausteine as hb
import haltung_klinge as hk

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'blade_whole.glb'))
sword, hilt = [bpy.data.objects[n] for n in ('sword', 'hilt')]
mat = sword.active_material.copy()
atlas = bpy.data.images.load(str(BASE/'astra/leder.png'))
next(n for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE').image = atlas
for img in bpy.data.images:
    if img.size[0]:
        print('Farben', img.name, len(set(map(tuple, np.array(img.pixels[:]).reshape(-1,4)))))
for m in bpy.data.materials:
    if m.node_tree:
        for node in m.node_tree.nodes:
            if node.type == 'TEX_IMAGE':
                node.interpolation = 'Closest'


def tube(name, rings):
    net = SimpleNamespace(v=[], f=[])
    hb._schlauch(net, rings, deckel=True)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([(x*.0018,-z*.0018,y*.0018) for x,y,z in net.v], [], net.f)
    mesh.flip_normals()
    mesh.update()
    ob = bpy.data.objects.new(name, mesh)
    sc.collection.objects.link(ob)
    mesh.materials.append(mat)
    uv = mesh.uv_layers.new()
    for p in mesh.polygons:
        light = p.normal.dot(Vector((-.38,.46,.8)))
        k = np.clip(round(5.0+2.4*light+(name=='Daumen')-.3*(name=='Ruecken'))-int(len(p.vertices)==3),1,7)
        coords = [(4+8*k,32)]*4
        for li,xy in zip(p.loop_indices,coords):
            uv.data[li].uv = np.array(xy)/128
    return ob


def oval(x,y,z,w,h,n=10):
    return hb._ring(np.array([x,y,z]), np.array([0.,0.,1.]), np.array([0.,-1.,0.]),
                    1,n,quer=w,tief=h)


# Millimeter vor dem Faktor 1,8. +x erscheint links. Handballen neben dem Knauf.
tube('Ruecken', [oval(*r) for r in [
    (0,-4,-82,22,22),(1,-5,-67,22,21),(4,-6,-60,20,19),(10,-6,-56,15,17),(21,-2,-55.1,5,15),(21,-1,-49,5,14),
    (19,0,-42,6,15),(17,0,-29,6,16),(17,0,-16,6,15),(16,0,-8,4,10)]])
tube('Daumen', [oval(*r,8) for r in [
    (19,6,-44,5,7),(15,12,-36,8,7),(7,16,-26,7,6),
    (5,16,-24,6,5),(1,16,-13,6,5.6),(0,15,-8,5,4),(0,15,-6,3,2)]])
for i,z in enumerate([-10,-19.5,-29,-38]):
    rings = []
    for deg in [22,0,-34,-65,-92,-124,-153,-180,-202+i*4]:
        a = math.radians(deg)
        radial = np.array([math.cos(a),math.sin(a),0])
        t = np.array([math.sin(a),-math.cos(a),0])
        r = 15.9 + (1.1 if i==3 else 0)
        rings.append(hb._ring(radial*r+[0,0,z],t,-radial,4.7-i*.16,8,
                              hoecker=.8 if deg in (-34,-124) else 0,
                              tief=.7 if deg < -180 else 1))
    tube('Finger'+str(i),rings)

for ob in sc.objects:
    if ob not in (sword,hilt):
        ob.data.transform(Matrix.Rotation(math.radians(-58),4,'Y'))

# ---------------------------------------------------------------- Runde 4: Astra-Hand und Klinge unveraendert, Originalarm starr angeschlossen
sys.path.insert(0, str(BASE / 'runde3'))
bpy.ops.import_scene.gltf(filepath=str(ASSETS / 'blade_hand.glb'))
cuff, arm = [bpy.data.objects[n] for n in ('arm_cuff', 'arm_forearm')]
bpy.context.view_layer.update()


def dateiraum(o):
    return np.array([(v.x, v.z, -v.y) for v in (o.matrix_world @ p.co for p in o.data.vertices)])


def zeile(von, nach):
    a = np.asarray(von, float); a = a / np.linalg.norm(a)
    b = np.asarray(nach, float); b = b / np.linalg.norm(b)
    c = float(a @ b)
    if c < -0.9999:
        q = np.cross(a, (1, 0, 0)); q /= np.linalg.norm(q)
        return 2 * np.outer(q, q) - np.eye(3)
    v = np.cross(a, b)
    Kx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return (np.eye(3) + Kx + Kx @ Kx / (1 + c)).T


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


Pc0, Pa0 = dateiraum(cuff), dateiraum(arm)
PIV0 = np.array(arm.location)[[0, 2, 1]] * [1, 1, -1]
PIV0 = np.array((arm.location.x, arm.location.z, -arm.location.y))
MUND0 = np.array((0.0, 0.0, -0.0054))
ACHSE0 = nrm(MUND0 - Pc0[np.linalg.norm(Pc0 - MUND0, axis=1).argmax()])   # grob: hinten -> Mund
# Rueckseite der Manschette: Mittelpunkt der entferntesten Punkte (Achse der Rohre)
fern = np.linalg.norm(Pc0 - MUND0, axis=1)
hinten = Pc0[fern > fern.max() - 0.02].mean(0)
ACHSE0 = nrm(MUND0 - hinten)
back = bpy.data.objects['Ruecken']
Pr = dateiraum(back)
ring = lambda k: Pr[k * 10:(k + 1) * 10].mean(0)
c0, c1, c2 = ring(0), ring(1), ring(2)
handachse = nrm(c1 - c0)
IN = float(os.environ.get('MUND_VOR', '0.022'))       # Mund liegt so weit vor der hintersten Handring-Mitte
mund = c0 + handachse * IN
Rc = zeile(ACHSE0, handachse)
mv = lambda P: mund + (P - MUND0) @ Rc
Pc1 = mv(Pc0); Pa1 = mv(Pa0); piv1 = mv(PIV0)

hand_teile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
F = {sword: dateiraum(sword), hilt: dateiraum(hilt)}
for o in hand_teile:
    F[o] = dateiraum(o)
tipp = F[sword][np.isclose(F[sword][:, 2], F[sword][:, 2].max())].mean(0)
tab = np.loadtxt(BASE / 'tabelle-A3.csv', delimiter=',')
tab[:, 3] -= .016
tab[:, 4] += .026
tab[:, 5] += .194
x, y, _ = np.array(hk.GRIP) + tab[80, 3:]
pitch = math.asin(y / tipp[2])
yaw = math.asin(-x / (tipp[2] * math.cos(pitch)))
tab[:, 1:3] += np.degrees([pitch, yaw]) - tab[80, 1:3]
np.savetxt(OUT / 'degen.csv', tab, fmt='%.8f', delimiter=',')


def hmat(row):
    return np.array(hk.haltung(dict(zip(('roll', 'kipp', 'gier', 'sx', 'sy', 'sz'), row))))


def schulter_datei(row):
    m = hmat(row)
    return (np.array(hk.SHOULDER) - m[3, :3]) @ m[:3, :3].T


fe = np.linalg.norm(Pa1 - piv1, axis=1)
ende = Pa1[fe > fe.max() - 0.12].mean(0)
d_ruhe = nrm(schulter_datei(tab[0]) - piv1)
Rf = np.eye(3)  # Unterarm bleibt starr wie im Original (kein Knick)
Pa1 = (Pa1 - piv1) @ Rf + piv1
fe_mask = fe > fe.max() - 0.12
print('Mund', mund, 'Handachse', handachse, 'Unterarm-Drehung grad', math.degrees(math.acos(float(np.clip(nrm(ende - piv1) @ d_ruhe, -1, 1)))))
print('Knick Manschette-Unterarm (Ruhe) grad', math.degrees(math.acos(float(np.clip(handachse @ -d_ruhe, -1, 1)))))
F[cuff] = Pc1
F[arm] = Pa1
for o in (cuff, arm):
    o.parent = None
    o.matrix_world = Matrix.Identity(4)
    o.data.vertices.foreach_set('co', (F[o][:, [0, 2, 1]] * [1, -1, 1]).astype('f').flatten())
    o.data.update()
objects = list(F)
f = 240 / math.tan(math.radians(35))
turns, wr, zmin_l, ende_l = [], [], [], []
for i, row in enumerate(tab):
    m = hmat(row); R, tt = m[:3, :3], m[3, :3]
    dp = nrm(schulter_datei(row) - piv1)
    Tn = np.eye(3)
    turns.append(Tn)
    wr.append(math.degrees(math.acos(float(np.clip(handachse @ -dp, -1, 1)))))
    Pf = ((Pa1 - piv1) @ Tn + piv1) @ R + tt
    e = Pf[fe_mask]
    px = np.stack([427 + f * e[:, 0] / np.maximum(e[:, 2], 1e-6), 240 - f * e[:, 1] / np.maximum(e[:, 2], 1e-6)], 1)
    ende_l.append(int(((e[:, 2] > .01) & (px[:, 0] > 0) & (px[:, 0] < 854) & (px[:, 1] > 0) & (px[:, 1] < 480)).sum()))
    zmin_l.append(min((F[o] @ R + tt)[:, 2].min() for o in objects if o is not arm))
spx = lambda i: hk.proj(hk.punkt(hmat(tab[i]), tipp))
wr_r = math.degrees(math.acos(float(np.clip(handachse @ nrm(piv1 - ende), -1, 1))))
print('MESS Winkel Handachse zu starrem Unterarm %.1f' % wr_r)
print('MESS (alt, Schultersicht) Handgelenk/Knick max grad %.1f ruhe %.1f tick4 %.1f tick8 %.1f' % (max(wr), wr[0], wr[40], wr[80]))
print('MESS Armende sichtbar max', max(ende_l), 'zmin', min(zmin_l))
print('MESS Spitze', [np.round(spx(i), 1) for i in (0, 40, 80)])
for o in objects:
    print(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons))
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'FLAT'
sc.display.shading.color_type = 'TEXTURE'
sc.display.render_aa = 'OFF'
sc.view_settings.view_transform = 'Standard'
sc.world = bpy.data.worlds.new('Grau')
sc.world.color = (.125, .12, .15)
cam = bpy.data.cameras.new('Kamera')
eye = bpy.data.objects.new('Kamera', cam)
sc.collection.objects.link(eye)
sc.camera = eye
cam.clip_start = .005
cam.sensor_fit = 'VERTICAL'
cam.angle_y = math.radians(70)
sc.render.resolution_percentage = 100
sc.render.image_settings.file_format = 'PNG'


def render(path, w=854, h=480):
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def kreuz(path, w=854, h=480):
    img = bpy.data.images.load(str(path))
    a = np.array(img.pixels[:], dtype='f').reshape(h, w, 4)
    for s in (-1, 1):
        for j in range(4, 10):
            a[240 + s * j, 426:428] = a[239:241, 427 + s * j] = (1, .83, .3, 1)
    img.pixels.foreach_set(a.ravel())
    img.save()
    bpy.data.images.remove(img)


def frame(i, path):
    m = hmat(tab[i]); R, tt = m[:3, :3], m[3, :3]
    for o, v in F.items():
        o.matrix_world = Matrix.Identity(4)
        P = ((v - piv1) @ turns[i] + piv1) if o is arm else v
        c = (P @ R + tt) * .5
        o.data.vertices.foreach_set('co', c[:, [0, 2, 1]].astype('f').flatten())
        o.data.update()
    eye.location = (0, 0, 0)
    eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path)
    kreuz(path)


for i in (0, 40, 80):
    frame(i, OUT / f'tick{i // 10}.png')
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(BASE / 'astra2/tick0.png'), '-i', str(OUT / 'tick0.png'), '-i', str(BASE / 'bilder/axt_referenz.png'),
                '-filter_complex', '[0]scale=640:-1[a];[1]scale=640:-1[b];[2]scale=640:-1[c];[a][b][c]hstack=3', '-frames:v', '1', str(OUT / 'vergleich.png')], check=True)
if 'film' in sys.argv:
    work = OUT / 'tmp'
    work.mkdir(exist_ok=True)
    for j in range(68):
        frame(round(2.5 * j), work / f'{j:03}.png')
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-framerate', '60', '-i', str(work / '%03d.png'), '-filter_complex',
                    '[0:v]split=2[a][b];[a]select=not(mod(n\\,4)),setpts=N/60/TB,tpad=start_mode=clone:start=24:stop_mode=clone:stop=24[r];'
                    '[r][b]concat=n=2:v=1:a=0,fps=60,format=yuv420p', '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/stoss.mp4')], check=True)
    for j in range(68):
        (work / f'{j:03}.png').unlink()
# Nahansichten (Dateiraum, ungedreht)
for o, v in F.items():
    o.data.vertices.foreach_set('co', (v[:, [0, 2, 1]] * [1, -1, 1]).astype('f').flatten())
    o.data.update()
cam.type = 'ORTHO'
cam.clip_start = .01
mid = (c0 + Pc1[:, :].mean(0)) / 2
ctr = Vector((c0[0], -c0[2] - .02, c0[1]))
for name, d in (('n1', (-1, .2, .08)), ('n2', (0, .15, 1))):
    dv = Vector(d).normalized()
    cam.ortho_scale = .40
    eye.location = ctr + dv * 2
    eye.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
    render(OUT / f'{name}.png', 700, 620)
subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', str(OUT / 'n1.png'), '-i', str(OUT / 'n2.png'), '-filter_complex', 'hstack', str(OUT / 'nah.png')], check=True)
(OUT / 'n1.png').unlink(); (OUT / 'n2.png').unlink()
# Export: Unterarm um den Drehpunkt (Knoten = Drehpunkt wie im Spiel)
arm.data.vertices.foreach_set('co', ((Pa1 - piv1)[:, [0, 2, 1]] * [1, -1, 1]).astype('f').flatten())
arm.data.update()
arm.location = Vector((piv1[0], -piv1[2], piv1[1]))
bpy.data.objects.remove(eye)
bpy.ops.object.select_all(action='DESELECT')
for o in objects:
    o.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(OUT / 'degen.glb'), export_format='GLB', use_selection=True, export_cameras=False)
