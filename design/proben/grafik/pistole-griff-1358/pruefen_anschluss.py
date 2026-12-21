"""Rechnerische Pruefung fuer #1358 Runde 2: Laufspitze am Holz, keine schwebenden Teile, Seitenplatten anliegend.
Aufruf: blender --background --python pruefen_anschluss.py -- <pistol.glb> [<pistol.glb> ...]
Masse in Modellmass (glb-Werte / 1,8). Liefert je Datei BESTANDEN oder FEHLER je Pruefung; Gegenprobe: D aus Runde 1."""
import sys
import bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector

S = 1.8
TOL_TIP = 0.0004      # Laufspitze: hoechstens so weit ueber dem Holz (oder darin)
TOL_TOUCH = 0.0006    # jedes Bauteil beruehrt ein anderes (Abstand oder darin)
TOL_PLATE = 0.0025    # Seitenplatte: jede Ecke hoechstens so weit von der Holzflaeche (innen = 0)


def world_mesh(o):
    m = o.matrix_world
    vs = [m @ v.co for v in o.data.vertices]
    tris = [tuple(p.vertices) for p in o.data.polygons]
    return vs, tris


def components(vs, tris):
    parent = {}
    key = {}
    ids = []
    for i, v in enumerate(vs):
        k = (round(v.x, 5), round(v.y, 5), round(v.z, 5))
        ids.append(key.setdefault(k, i))
    def find(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for t in tris:
        for a, b in zip(t, t[1:] + t[:1]):
            parent[find(ids[a])] = find(ids[b])
    comp = {}
    for i in range(len(vs)):
        comp.setdefault(find(ids[i]), []).append(i)
    return list(comp.values())


def inside(p, bvh):
    votes = 0
    for d in (Vector((1, 0.01, 0.02)), Vector((-0.02, 1, 0.01)), Vector((0.01, 0.02, 1))):
        n, q = 0, p.copy()
        for _ in range(40):
            hit = bvh.ray_cast(q, d)
            if hit[0] is None:
                break
            n += 1
            q = hit[0] + d.normalized() * 1e-5
        votes += n % 2
    return votes >= 2


def dist(p, bvh):
    if inside(p, bvh):
        return 0.0
    loc, _, _, d = bvh.find_nearest(p)
    return d / S


def check(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = {o.name.split(".")[0]: o for o in bpy.data.objects if o.type == "MESH"}
    data = {k: world_mesh(o) for k, o in objs.items()}
    def bvh_of(parts):
        vs, tr = [], []
        for vv, tt in parts:
            off = len(vs)
            vs += vv
            tr += [tuple(i + off for i in t) for t in tt]
        return BVHTree.FromPolygons(vs, tr)
    stock = bvh_of([data["stock"]])
    out = []
    # 1. Laufspitze: der am weitesten hinten liegende Punkt des Laufs (glb: groesstes y)
    bv, _ = data["barrel"]
    tip = max(bv, key=lambda v: v.y)
    d_tip = dist(tip, stock)
    out.append((d_tip <= TOL_TIP, f"Laufspitze zum Holz: {d_tip*1000:.2f} mm-Einheiten (Grenze {TOL_TOUCH*0+TOL_TIP*1000:.1f})"))
    # 2. jedes Bauteil beruehrt ein anderes Bauteil (nicht sich selbst); Bauteile = zusammenhaengende Netze ueber alle Objekte
    comps = []
    for name, (vs, tr) in data.items():
        for ci, idx in enumerate(components(vs, tr)):
            ts = [t for t in tr if t[0] in set(idx)]
            comps.append((name, ci, vs, idx, ts))
    for k, (name, ci, vs, idx, ts) in enumerate(comps):
        if name == "stock":
            continue
        rest = bvh_of([(c[2], c[4]) for j, c in enumerate(comps) if j != k])
        dmin = min(dist(vs[i], rest) for i in idx)
        if dmin > TOL_TOUCH:
            zz = [-vs[i].y / S for i in idx]; yy = [vs[i].z / S for i in idx]; xx = [-vs[i].x / S for i in idx]
            out.append((False, f"Bauteil {name}#{ci} ({len(idx)} Punkte, z {min(zz):.3f}..{max(zz):.3f}, y {min(yy):.3f}..{max(yy):.3f}, x {min(xx):.3f}..{max(xx):.3f}): Abstand zum Rest {dmin*1000:.2f}"))
    # 3. Seitenplatten (Bauteile von fittings seitlich am Schloss): jede Ecke nahe der Holzflaeche
    vs, tr = data["fittings"]
    for ci, idx in enumerate(components(vs, tr)):
        xs = [-vs[i].x / S for i in idx]
        zs = [-vs[i].y / S for i in idx]
        if min(abs(x) for x in xs) > 0.0025 and min(zs) > -0.01 and min(zs) < 0.0 and max(zs) < 0.04 and len(idx) > 8:
            dmax = max(dist(vs[i], stock) for i in idx)
            out.append((dmax <= TOL_PLATE, f"Seitenplatte #{ci} (x {sum(xs)/len(xs)*1000:+.1f}): weiteste Ecke {dmax*1000:.2f} von der Holzflaeche (Grenze {TOL_PLATE*1000:.1f})"))
    return out


argv = sys.argv[sys.argv.index("--") + 1:]
for path in argv:
    print("DATEI", path)
    res = check(path)
    for ok, msg in res:
        print("PRUEF", "BESTANDEN" if ok else "FEHLER   ", msg)
    print("PRUEF", "GESAMT", "BESTANDEN" if all(o for o, _ in res) else "FEHLER")
