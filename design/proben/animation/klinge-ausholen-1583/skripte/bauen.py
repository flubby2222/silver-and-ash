"""Baut die Probe der Klingenhand (Issue #1583): klinge_faust.glb (Knoten sword: Klinge, Griff und Hand) und klinge_aermel.glb
(arm_cuff, arm_forearm). Die Waffe kommt aus klinge.py (vorher in denselben Ordner bauen). Dateiachsen = blade_whole.glb. Schattierung nach Regel 33 in den acht Lederstufen der Pistolenhand.
Aufruf: blender --background --python bauen.py -- <Ausgabeordner>"""
import math, os, sys
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import hand as H, aermel
SH = H.SH
sys.path.insert(0, os.path.join(H.WURZEL, "tools", "models"))
import psx, hand_bausteine as hb

MODELLE = os.path.join(H.WURZEL, "design", "archiv", "modelle")       # die fruehere blade_fist.glb (Textur von Hand und Aermel)
B = lambda p: (p[0], -p[2], p[1])
G = lambda v: (v.x, v.z, -v.y)
KUGEL = [Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
         for i in range(64) for z in [1 - (2 * i + 1) / 64] for a in [i * 2.39996]]
# Licht im Dateiraum: von oben im Bild der Ruhehaltung (die Flaeche, die der Spieler sieht, ist die helle).
LICHT = SH._n((-0.55, 0.10, 0.55))


def dreiecke(netz):
    D, von = [], []
    for i, f in enumerate(netz["f"]):
        for k in range(1, len(f) - 1):
            D.append((f[0], f[k], f[k + 1])); von.append(i)
    return D, von


def verdeckung(P, D, N, mehr, weite=0.028):
    V, F = [tuple(p) for p in P], list(D)
    for W, K in mehr:
        n = len(V); V += [tuple(p) for p in W]; F += [tuple(n + i for i in g) for g in K]
    baum, aus = BVHTree.FromPolygons(V, F), []
    for d, nn in zip(D, N):
        n, summe, zu, m = Vector(nn), 0.0, 0.0, P[list(d)].mean(0)
        for g in (m, *(0.6 * P[e] + 0.4 * m for e in d)):
            for r in KUGEL:
                c = r.dot(n)
                if c <= 0.05: continue
                summe += c
                t = baum.ray_cast(Vector(g) + n * 0.0005, r, weite)
                if t[0] is not None: zu += c * (1 - 0.5 * t[3] / weite)
        aus.append(zu / summe)
    return np.array(aus)


def objekt(name, V, F, uv, ort, mat):
    m = bpy.data.meshes.new(name)
    m.from_pydata([B(p) for p in V], [], F)
    lage = m.uv_layers.new(name="UVMap")
    for p, u in zip(m.polygons, uv):
        for l, k in zip(p.loop_indices, u): lage.data[l].uv = k
    m.materials.append(mat)
    o = bpy.data.objects.new(name, m); o.location = B(ort)
    bpy.context.scene.collection.objects.link(o)
    return o


def main():
    aus = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    os.makedirs(aus, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(MODELLE, "blade_fist.glb"))
    bild = [i for i in bpy.data.images if i.size[0] == 128][0]
    quelle = os.path.join(aus, "textur.png"); bild.filepath_raw = quelle; bild.file_format = "PNG"; bild.save()
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    bpy.ops.import_scene.gltf(filepath=os.path.join(aus, "klinge_ganz.glb"))
    waffe = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.context.view_layer.update()
    mat = psx.export_material("klingenhand", bpy.data.images.load(os.path.join(aus, "klinge.png")))

    netz = H.bauen()
    P = netz["v"] * 0.001
    abstand = hb.abstand_aus_objekten(waffe)
    P = SH.freischieben(netz, P, abstand, luft=0.0006, luft_kante=0.0004)
    P = SH.entschneiden(netz, P, waffe)
    # Nach aussen gedrehte Flaechen je Teil (die Schlaeuche laufen je nach Bezugsachse links oder rechts herum).
    D, von = dreiecke(netz)
    teil = np.array(netz["teil"])[von]
    D = np.array(D)
    for t in set(teil):
        d = D[teil == t]; q = P[d]
        if np.einsum("ij,ij->i", q[:, 0], np.cross(q[:, 1], q[:, 2])).sum() < 0: D[teil == t] = d[:, ::-1]
    N = np.array([SH._n(np.cross(P[d[1]] - P[d[0]], P[d[2]] - P[d[0]]) + 1e-15) for d in D])
    W = [(np.array([G(o.matrix_world @ v.co) for v in o.data.vertices]), [tuple(p.vertices) for p in o.data.polygons]) for o in waffe]
    ao = verdeckung(P, [tuple(d) for d in D], N, W)
    rolle = np.array(netz["rolle"])[von]
    stufe = 4.6 + 1.7 * (N @ LICHT) - 4.2 * np.clip(ao - 0.12, 0, 1) + 0.9 * ((rolle == "knoechel") & (ao < 0.35)) - 0.8 * (rolle == "saum")
    stufe = np.clip(np.round(stufe), 0, 7).astype(int)
    print("STUFEN", np.bincount(stufe, minlength=8).tolist(), "Hand-Dreiecke", len(D), "Abstand zum Griff mm", round(float(abstand(P).min()) * 1000, 3))
    ecken, flaechen, uv = [], [], []
    for d, s in zip(D, stufe):
        n = len(ecken); ecken += [P[e] for e in d]; flaechen.append((n, n + 1, n + 2))
        uv.append([((8 * s + 4) / 128, H.HANDZEILE / 128)] * 3)
    hand = objekt("hand", ecken, flaechen, uv, (0, 0, 0), mat)
    for o in waffe:
        o.data.materials.clear(); o.data.materials.append(mat)
        o.data.transform(o.matrix_world); o.matrix_world.identity(); o.parent = None
    bpy.ops.object.select_all(action="DESELECT")
    for o in waffe + [hand]: o.select_set(True)
    klinge = [o for o in waffe if o.name.startswith("sword")][0]
    bpy.context.view_layer.objects.active = klinge
    for o in waffe + [hand]:
        for u in o.data.uv_layers: u.name = "UVMap"
    bpy.ops.object.join()
    klinge.name = "sword"
    psx.export_glb([klinge], os.path.join(aus, "klinge_faust.glb"))
    gelenk, teile = H.GELENK * 0.001, []
    mat = psx.export_material("klingenaermel", bpy.data.images.load(quelle))      # Aermel: Textur wie heute
    for name, V, F, u in aermel.teile(gelenk, H.ARM):
        ort = np.zeros(3) if name == "arm_cuff" else aermel.drehpunkt(gelenk, H.ARM)
        teile.append(objekt(name, V - ort, F, u, ort, mat))
    psx.export_glb(teile, os.path.join(aus, "klinge_aermel.glb"))
    os.remove(quelle)


main()
