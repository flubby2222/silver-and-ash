"""Blender 5.3 --background --python .../astra.py aus der Projektwurzel."""
from pathlib import Path
import bmesh
import math
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

OUT_A = Path(__file__).resolve().parent
probe = OUT_A.parent
# D3 stellt den Schaft und dessen Beschläge als Funktionen bereit.
__file__ = str(probe / "griff_runde3.py")
source = Path(__file__).read_text(encoding="utf8")
exec(compile(source[:source.rindex("main3()")], __file__, "exec"))
import hand_bausteine as hb
import arm

def atlas(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(path.resolve()))
    image = next(n.image for o in bpy.context.scene.objects if o.type == 'MESH'
                 for n in o.active_material.node_tree.nodes if n.type == 'TEX_IMAGE')
    return np.array(image.pixels[:]).reshape(128, 128, 4)[:, :, :3] * 255

def unit(p):
    return np.asarray(p) / np.linalg.norm(p)

# Entwurfsmaß in mm, x nach rechts, y nach oben, z nach vorn.
def point(p):
    return C(*(np.asarray(p) / 1000))

def tree(objects):
    vs, fs = [], []
    for ob in objects:
        mesh = ob.data
        mesh.calc_loop_triangles()
        fs.extend([tuple(i + len(vs) for i in t.vertices) for t in mesh.loop_triangles])
        vs.extend(ob.matrix_world @ v.co for v in mesh.vertices)
    return BVHTree.FromPolygons(vs, fs, all_triangles=True)

def build():
    leather = atlas(Path("assets/models/blade_fist.glb"))
    tex = atlas(probe / "runde-3/D3/pistol.glb")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.context.scene.collection
    def material(pixels, name):
        img = NS["save_image"](name, pixels, str(OUT_A / (name + ".png")))
        return NS["export_material"](name, img)

    metal = material(tex, "drei")
    cock = NS["build_cock"]()
    parts = [build_stock_v("D3"), NS["build_barrel"](), build_fittings_v("D3")]
    gun = [p.build(coll, metal, smooth=i == 0) for i, p in enumerate(parts)]
    # Schlossblock von D6 am Drehpunkt, damit der Hahn am Holz sitzt.
    cock.box((-0.0105, 0.0040, 0.0040), (-0.0045, 0.0115, 0.0160), "lock")
    gun.append(cock.build(coll, metal, smooth=False))
    bpy.context.view_layer.update()
    dist = hb.abstand_aus_objekten(gun)

    tex[16:48, :64] = leather[16:48, :64]
    cloth = material(tex, "leder")
    cuff, fore = NS["build_hand_parts"]()
    mouth = np.array([30., -33., -56.])
    axis = unit([.52, -.39, -1.])
    # Die Hand rückt nach rechts. Gegenversatz im Modell hält den Ärmel
    # in Ruhe genau an seiner bisherigen Position im Kameraraum.
    grip = Vector((.134565, -.075, .263))
    roll = Matrix.Rotation(math.radians(15), 3, 'Z')
    delta = roll.inverted() @ (Vector((.113, -.075, .271)) - grip)
    shift = np.array(delta) / .0018
    mouth += shift
    start = G(point(mouth))
    old = G(C(*arm._k_cuff_path("pistol")[0]))
    direction = G(point(axis)).normalized()
    rotation = (G(fore.pivot) - old).rotation_difference(direction)
    for v in cuff.bm.verts:
        v.co = start + rotation @ (v.co - old)
    pivot = start + rotation @ (G(fore.pivot) - old)
    fore.pivot = V(pivot.x, pivot.z, -pivot.y)
    rot = G(V(*arm.k_parameters("pistol")["rest_axis"])).rotation_difference(direction)
    for v in fore.bm.verts:
        v.co = rot @ v.co
    shoulder = grip + roll @ (
        Vector(mouth)*.0018 + Vector(axis)*1.1)
    print("AST Schulter", tuple(round(x, 6) for x in shoulder))
    sleeve = cuff.build(coll, cloth, smooth=True)
    forearm = fore.build(coll, cloth, smooth=True)
    bpy.context.view_layer.update()
    print("AST Manschette/Waffe",len(tree([sleeve]).overlap(tree(gun))))

    glove = Part("Hand", (0,0,0), UV)
    groups = {}
    def sweep(name, path, ref=(0,1,0), sides=10):
        pts = np.array([row[:3] for row in path], float)
        rings = []
        u = np.asarray(ref)
        for i, row in enumerate(path):
            t = unit(pts[min(i+1,len(path)-1)] - pts[max(0,i-1)])
            u = unit(u - t * (u @ t))
            v = np.cross(t,u)
            rings.append([point(pts[i] + row[3]*u*math.cos(a) + row[-1]*v*math.sin(a))
                          for a in np.arange(sides)*2*math.pi/sides])
        first = len(glove.bm.verts)
        faces = glove.loft(rings, "glove", flat_end=True)
        groups[name] = range(first, len(glove.bm.verts))
        if name == "Hand":
            # Erster Querschnitt und Mittelpunkt der rückwärtigen Kappe
            wrist.extend(range(sides))
            wrist.append(sides * len(rings))
        for f in faces:
            f.material_index = 1 if name == "Daumen" else 0

    wrist = []
    # Fächer vom schmalen Handgelenk zu den vier Fingergrundgelenken.
    sweep("Hand", [(*mouth,13,11),(*(mouth-axis*8),15,12),
                   (21,-26,-40,17,11),(17,-22,-35,22,10),(16,-23,-26,23,8),
                   (17,-24,-17,21,7.5),(17,-21,-9,14,5.5)], sides=16)
    sweep("Ballen", [(15,-24,-48,10,9),(3,-16,-41,13,11),(-2,-11,-32,12,10),
                     (-6,-7,-24,9,8),(-9,-7,-19,7,6)])
    sweep("Daumen", [(1,-12,-39,9),(-7,-7,-32,9),(-13,-6,-25,8),
                    (-16,-7,-19,7),(-17,-9,-14,6.1),(-17,-12,-9,6.8),
                    (-16,-16,-5,6),(-14,-19,-3,5),(-13,-20,-2,3.8),(-12,-21,-1,1.8)])
    sweep("Zeige", [(16,-10,-27,8.5),(18,-10,-14,8.2),(18,-12,-4,6.6),
                    (18,-14,7,6),(17,-17,17,6.4),(13,-19,22,5.8),
                    (6,-20,22,5.2),(0,-20,20.5,5),(-4,-20,19,3.8)])
    for name,y,z,r in [("Mittel",-30,-9,6),("Ring",-40,-14,5.7),
                                      ("Klein",-49,-19,5)]:
        sweep(name, [(16,y+9,z-22,r+2),(17,y+2,z-14,r+1.6),(18,y,z-6,r+1),
                     (16,y-3,z+2,r),(11,y-6,z+6,r+.3),(4,y-8,z+8,r),
                     (-3,y-8,z+8,r),(-9,y-7,z+5,r-.3),
                     (-13,y-5,z+1,r-.5),(-14,y-4,z-3,r-1.3),(-14,y-3,z-5,r*.52),(-13.7,y-2.6,z-6,1.3)], ref=(0,1,.45))

    bm = glove.bm
    # Leder an die tatsächlichen Flächen des Vogelkopfs anlegen, auch zwischen den Ringen.
    def xyz(v):
        return np.array([v.co.x, v.co.z, -v.co.y])
    def push(p, gap):
        d = dist(p)[0]
        if d >= gap:
            return p
        e = np.eye(3)*.0001
        g = dist(p+e)-dist(p-e)
        return p + unit(g)*(gap-d) if np.linalg.norm(g)>1e-8 else p
    for _ in range(4):
        for v in bm.verts:
            v.co = G(push(xyz(v), .00055))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    for _ in range(5):
        for edge in bm.edges:
            a,b = edge.verts
            mid = (xyz(a)+xyz(b))/2
            shift = G(push(mid,.00035)-mid)
            a.co += shift
            b.co += shift
    # Kontaktkanten am Holz und am Bügel nach der Triangulation prüfen.
    bm.faces.ensure_lookup_table()
    for part, offset in [(gun[0], G(point((.25,0,0)))), (gun[2], G(point((0,-.25,0))))]:
        solid = tree([part])
        for step in range(24):
            hits = BVHTree.FromBMesh(bm).overlap(solid)
            if not hits:
                break
            for v in {v for i,j in hits for v in bm.faces[i].verts}:
                v.co += offset
    # Der Ärmel ist ein geschlossenes Netz. Den ersten Handring auf die Kappe setzen.
    cap = tree([sleeve])
    bm.verts.ensure_lookup_table()
    for i in wrist:
        v = bm.verts[i]
        hit = cap.ray_cast(v.co-direction*.02, direction)[0]
        v.co = hit-direction*.00006
    for step in range(120):
        hits = BVHTree.FromBMesh(bm).overlap(cap)
        if not hits:
            break
        for v in {v for i,j in hits for v in bm.faces[i].verts}:
            v.co -= direction*.00008
    bm.verts.index_update()
    bm.verts.ensure_lookup_table()
    # Die bisher sichtbare Abschlusskappe des Zeigefingers liegt jetzt innen.
    # Drei Punkte der Fingerwurzel und zwei am Rücken formen den Übergang.
    palm_start = groups["Hand"].start
    finger_start = groups["Zeige"].start
    for offset, pos in [(0,(17,-2.2,-27)),(1,(14.4,-3.9,-27)),(2,(12.4,-7.7,-26))]:
        bm.verts[finger_start + offset].co = G(point(pos))
    bm.verts[palm_start + 65].co = G(point((14.6,-1.45,-23.6)))
    bm.verts[palm_start + 66].co = G(point((11.3,-4.8,-23.7)))
    # Echte boolesche Vereinigung der zwei geschlossenen Körper. Die übrigen
    # Lederteile bleiben im ursprünglichen Netz und werden nicht neu abgetastet.
    pair = set(groups["Hand"]) | set(groups["Zeige"])
    def extract(indices):
        mesh = bpy.data.meshes.new("Teil")
        ids = sorted(indices)
        ix = {v:i for i,v in enumerate(ids)}
        mesh.from_pydata([bm.verts[i].co[:] for i in ids], [],
                         [[ix[v.index] for v in f.verts] for f in bm.faces if f.verts[0].index in indices])
        ob = bpy.data.objects.new("Teil", mesh)
        coll.objects.link(ob)
        return ob
    palm = extract(groups["Hand"])
    finger = extract(groups["Zeige"])
    mod = palm.modifiers.new("Naht","BOOLEAN")
    mod.operation = "UNION"
    mod.solver = "EXACT"
    mod.object = finger
    bpy.context.view_layer.objects.active = palm
    bpy.ops.object.modifier_apply(modifier=mod.name)
    joined = bmesh.new()
    joined.from_mesh(palm.data)
    bmesh.ops.triangulate(joined,faces=list(joined.faces))
    joined.normal_update()
    print("AST Naht", len(joined.faces), "offen",sum(not e.is_manifold for e in joined.edges),
          "Orientierung",sum(not e.is_contiguous for e in joined.edges),"Volumen",joined.calc_volume(signed=True))
    # Prüfe auch nicht benachbarte Dreiecke auf Selbstüberschneidungen.
    joined.faces.ensure_lookup_table()
    surface = BVHTree.FromBMesh(joined)
    collisions = [(i,j) for i,j in surface.overlap(surface)
                  if i<j and set(joined.faces[i].verts).isdisjoint(joined.faces[j].verts)]
    print("AST Selbstschnitte", len(collisions))
    for i,j in collisions[:3]:
        print("AST Kollision",xyz2(joined.faces[i].calc_center_median()),xyz2(joined.faces[j].calc_center_median()))
    assert not collisions
    assert all(e.is_contiguous for e in joined.edges) and joined.calc_volume(signed=True)>0
    assert len(bmesh.ops.find_doubles(joined,verts=list(joined.verts),dist=1e-8)["targetmap"])==0
    bmesh.ops.delete(bm,geom=[bm.verts[i] for i in pair],context='VERTS')
    mapping = {v:bm.verts.new(v.co) for v in joined.verts}
    for face in joined.faces:
        bm.faces.new([mapping[v] for v in face.verts])
    joined.free()
    for ob in (finger,palm):
        bpy.data.objects.remove(ob,do_unlink=True)
    bm.normal_update()
    for f in bm.faces:
        light = f.normal.dot(Vector((.38,-.46,.8)))
        k = np.clip(round(4.5+2.6*light+f.material_index),1,7)
        f.material_index = 0
        for loop in f.loops:
            loop[glove.uv].uv = ((4+8*k)/128, .25)
    hand = glove.build(coll, cloth, smooth=False)
    bpy.context.view_layer.update()
    print("AST Hand/Waffe",len(tree([hand]).overlap(tree(gun))),
          "Hand/Mund",len(tree([hand]).overlap(tree([sleeve]))),
          "Minimum mm",dist([xyz2(v.co) for v in hand.data.vertices]).min()*1000)
    for o in gun+[sleeve]:
        ids = sorted(set(i for i,j in tree([hand]).overlap(tree([o]))))
        pts = [np.round(np.array(xyz2(hand.data.polygons[i].center))*1000,1).tolist() for i in ids]
        assert not ids, (o.name,pts[:9])
    # Rig.Lift dreht den Hahn vorwärts um bis zu 38° um seinen eigenen Ursprung.
    moving = gun[-1]
    rest = moving.matrix_world.copy()
    fixed = tree([hand, sleeve])
    for degree in range(39):
        moving.matrix_world = rest @ Matrix.Rotation(math.radians(degree), 4, 'X')
        bpy.context.view_layer.update()
        assert not fixed.overlap(tree([moving])), degree
    moving.matrix_world = rest
    bpy.context.view_layer.update()
    print("AST Hahn 0..38 Grad frei")
    assert not tree([sleeve]).overlap(tree(gun))
    bpy.ops.object.select_all(action='DESELECT')
    for o in [hand,sleeve]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = sleeve
    bpy.ops.object.join()
    hands = [sleeve,forearm]
    NS["pose"](gun+hands, {}, root=Matrix.Scale(1.8, 4))
    NS["bake_scale"](gun+hands)
    for models, filename in [(gun,"pistol"),(hands,"pistol_hand")]:
        NS["export_glb"](models, str(OUT_A/(filename+".glb")))
    for name in ("leder","drei"):
        (OUT_A/(name+".png")).unlink()

def xyz2(co):
    return (co.x,co.z,-co.y)

build()
