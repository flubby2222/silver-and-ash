"""Runde 5: Film und Prüfung der Kisten-Öffnung (Probestück #1309). Läuft unter Blender, Zeitverlauf aus r5_kiste_zeit.py.

  blender -b --python r3_kiste_film.py -- --stufe 3 --neu 1 --aus <Ordner> [--von 0 --bis 200 --schritt 2] [--pruefen] [--b 640 --h 480]

Bilder: <aus>/f<Tick:04d>.png. Mit --pruefen wird nicht gerendert, sondern jeder Tick auf Durchstiche
(Deckel/Kiste, Deckel/Stück, Kiste/Stück, Deckel/Wand) und Abstand gemessen (Ausgabe: PRUEFUNG-Zeilen).
Alle Pfade absolut angeben. Platzhalter: Kiste A1 (#1307, noch in Arbeit), Schwert als Stück.
"""
import bpy, sys, os, math, argparse
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import r5_kiste_zeit as Z

ap = argparse.ArgumentParser()
ap.add_argument("--stufe", type=int, required=True)
ap.add_argument("--neu", type=int, default=1)
ap.add_argument("--aus", required=True)
ap.add_argument("--von", type=int, default=0)
ap.add_argument("--bis", type=int, default=-1)
ap.add_argument("--schritt", type=int, default=2)
ap.add_argument("--b", type=int, default=640)
ap.add_argument("--h", type=int, default=480)
ap.add_argument("--ansicht", default="front", choices=["front", "schraeg", "seite"], help="Kamera: front, schraeg (30 Grad seitlich), seite (90 Grad)")
ap.add_argument("--pruefen", action="store_true")
ap.add_argument("--kiste", default="D:/Game/.claude/worktrees/grafik-1307/design/proben/grafik/kistenmodell-1307/modelle_r4/kiste_h2_platte_futter.glb")
ap.add_argument("--offen", type=float, default=0.0, help="größter Deckelwinkel in Grad (Standard 113); 96 zeigt die Variante mit weniger Platzbedarf")
ap.add_argument("--stueck", default="D:/Game/assets/models/blade_whole.glb")
ap.add_argument("--boden", default="D:/Game/assets/textures/catacomb_floor.png")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
STUFE, NEU = a.stufe, bool(a.neu)
if a.offen:
    Z.OPEN_FINAL = a.offen
STUECK_SKALA = Z.STUECK_SKALA
BIS = a.bis if a.bis >= 0 else Z.total(STUFE) + (60 + Z.TURN_DUR + 60 if NEU else 120)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def lin(c):  # sRGB (0-1) -> linear: Blender rechnet Farben linear
    return tuple(x ** 2.2 for x in c)


def G(x, y, z):  # Spielachsen (y oben, z nach vorn) -> Blender
    return Vector((x, -z, y))


def importiere(pfad):
    vor = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=pfad)
    return {o.name: o for o in bpy.data.objects if o not in vor}


def pixel_look(obj):
    for s in obj.material_slots:
        m = s.material
        if m and m.use_nodes:
            for n in m.node_tree.nodes:
                if n.type == "TEX_IMAGE":
                    n.interpolation = "Closest"
                if n.type == "BSDF_PRINCIPLED":
                    n.inputs["Roughness"].default_value = 1.0
                    for k in ("Specular IOR Level", "Specular"):
                        if k in n.inputs:
                            n.inputs[k].default_value = 0.0


def emissiv(name, rgb=(1, 1, 1)):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    e = nt.nodes.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*rgb, 1)
    e.inputs["Strength"].default_value = 1.1
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(e.outputs[0], o.inputs[0])
    return m, e


# ---------- Kiste ----------
kiste = importiere(a.kiste)
wurzel = bpy.data.objects.new("kiste_wurzel", None)
sc.collection.objects.link(wurzel)
for o in kiste.values():
    o.parent = wurzel
    pixel_look(o)
base, lid = kiste["base"], kiste["lid"]
lid.rotation_mode = "XYZ"

# Inhaltsfläche (Knoten glow): gleichmäßig leuchtend (Atmen über die Stärke), von Wand zu Wand, oben im Kasten
lf_m, lf_e = emissiv("leuchtflaeche")
lf_e.inputs["Strength"].default_value = 0.0
leucht = kiste["glow"]
leucht.data.materials.clear()
leucht.data.materials.append(lf_m)
leucht.scale = (Z.GLOW_SCALE, Z.GLOW_SCALE, 1.0)
leucht.location.z = Z.GLOW_TOP - 0.006 * Z.GLOW_SCALE   # Netz ist 6 mm hoch, Oberkante auf GLOW_TOP

# ---------- Stück ----------
st = importiere(a.stueck)
st_pivot = bpy.data.objects.new("st_pivot", None)
st_neigung = bpy.data.objects.new("st_neigung", None)
sc.collection.objects.link(st_pivot)
sc.collection.objects.link(st_neigung)
st_neigung.parent = st_pivot
st_neigung.rotation_euler = (math.radians(-90), 0, 0)
st_neigung.location = (0, 0, -0.10)
orig_mat = {}
for o in st.values():
    o.parent = st_neigung
    pixel_look(o)
    orig_mat[o.name] = [s.material for s in o.material_slots]
dunkel = bpy.data.materials.new("dunkel")
dunkel.use_nodes = True
for n in dunkel.node_tree.nodes:
    if n.type == "BSDF_PRINCIPLED":
        n.inputs["Base Color"].default_value = (0.012, 0.010, 0.014, 1)
        n.inputs["Roughness"].default_value = 1.0
st_dunkel = None


def setze_dunkel(an):
    global st_dunkel
    if st_dunkel == an:
        return
    st_dunkel = an
    for o in st.values():
        for i, s in enumerate(o.material_slots):
            s.material = dunkel if an else orig_mat[o.name][i]


# ---------- Aufblitzende Gegenstände (Platzhalter-Modelle des Spiels) ----------
FL_DATEIEN = ["blade_whole", "club", "pistol", "rifle", "blunderbuss", "hunters_axe", "throwing_knife", "whip_rest"]
FL_LAENGE = 0.40   # längste Kante in Metern
fl_wurzel = bpy.data.objects.new("fl_wurzel", None)
sc.collection.objects.link(fl_wurzel)
fl_items = []
for i, dn in enumerate(FL_DATEIEN):
    teile = importiere("D:/Game/assets/models/%s.glb" % dn)
    pv = bpy.data.objects.new("fl_%d" % i, None)
    sc.collection.objects.link(pv)
    pv.parent = fl_wurzel
    ng = bpy.data.objects.new("fl_n%d" % i, None)
    sc.collection.objects.link(ng)
    ng.parent = pv
    ng.rotation_euler = (math.radians(-90), 0, 0)
    pv.rotation_mode = "XYZ"
    mats = {}
    for o in teile.values():
        o.parent = ng
        pixel_look(o)
        mats[o.name] = [sl.material for sl in o.material_slots]
    fl_items.append(dict(pv=pv, ng=ng, teile=teile, mats=mats, schwarz=None))
bpy.context.view_layer.update()
for it_ in fl_items:   # Mitte und Größe aus der Hülle bestimmen
    vs = []
    for o in it_["teile"].values():
        if o.type == "MESH":
            vs += [o.matrix_world @ v.co for v in o.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    gr = max(mx - mn)
    it_["sk"] = FL_LAENGE / gr
    it_["mitte"] = (mn + mx) / 2 - it_["pv"].matrix_world.translation


fl_schwarz, _fe = emissiv("fl_schwarz", (0, 0, 0))
_fe.inputs["Strength"].default_value = 0.0


def fl_zeige(f):
    fl_ld.energy = 14 if f is not None else 0
    for i, it_ in enumerate(fl_items):
        an = f is not None and f["idx"] == i
        for o in it_["teile"].values():
            o.hide_render = not an
        if an:
            if it_["schwarz"] != f["schwarz"]:
                it_["schwarz"] = f["schwarz"]
                for o in it_["teile"].values():
                    for k, sl in enumerate(o.material_slots):
                        sl.material = fl_schwarz if f["schwarz"] else it_["mats"][o.name][k]
            sk = it_["sk"] * f["skala"]
            it_["pv"].scale = (sk, sk, sk)
            it_["pv"].rotation_euler = (math.radians(-22), 0, math.radians(f["gier"]))
            m = it_["mitte"]
            it_["ng"].location = (-m.x, -m.y, -m.z)
            it_["pv"].location = G(0, f["y"], Z.FL_Z)


# ---------- Umgebung ----------
boden_m = bpy.data.materials.new("boden")
boden_m.use_nodes = True
bn = boden_m.node_tree.nodes
bi = bn.new("ShaderNodeTexImage")
bi.image = bpy.data.images.load(a.boden)
bi.interpolation = "Closest"
mp = bn.new("ShaderNodeMapping")
mp.inputs["Scale"].default_value = (6, 6, 1)
tc = bn.new("ShaderNodeTexCoord")
boden_m.node_tree.links.new(tc.outputs["UV"], mp.inputs["Vector"])
boden_m.node_tree.links.new(mp.outputs[0], bi.inputs["Vector"])
pb = [n for n in bn if n.type == "BSDF_PRINCIPLED"][0]
boden_m.node_tree.links.new(bi.outputs["Color"], pb.inputs["Base Color"])
pb.inputs["Roughness"].default_value = 1.0
for kind, loc, rot, size in (("boden", (0, 0, 0), (0, 0, 0), 8), ("wand", (0, 0.95, 2), (math.radians(90), 0, 0), 8)):
    bpy.ops.mesh.primitive_plane_add(size=size, location=loc, rotation=rot)
    p = bpy.context.active_object
    p.name = kind
    p.data.materials.append(boden_m)
wand = bpy.data.objects["wand"]

# Kamera: Spielerauge 1,55 m, 2,0 m vor der Kiste, leicht nach unten
cam_d = bpy.data.cameras.new("cam")
cam_d.lens_unit = "FOV"
cam_d.angle = math.radians(72)
cam = bpy.data.objects.new("cam", cam_d)
sc.collection.objects.link(cam)
_w = {"front": 0.0, "schraeg": 30.0, "seite": 90.0}[a.ansicht]
cam.location = (1.75 * math.sin(math.radians(_w)), -1.75 * math.cos(math.radians(_w)), 1.5)
ziel = Vector((0, 0.0, 0.72))
cam.rotation_euler = (ziel - cam.location).to_track_quat("-Z", "Y").to_euler()
sc.camera = cam

# Lichter: Fackel (warm, von links oben vorn), schwaches Fülllicht, Innenlicht, Halo über dem Stück
def lampe(name, art, ort, energie, farbe=(1, 1, 1)):
    d = bpy.data.lights.new(name, art)
    d.energy = energie
    d.color = farbe
    if art == "POINT":
        d.shadow_soft_size = 0.05
    o = bpy.data.objects.new(name, d)
    o.location = ort
    sc.collection.objects.link(o)
    return o, d


_fl_l, fl_ld = lampe("fl_licht", "POINT", (0, -0.8, 1.2), 0.0, (1.0, 0.95, 0.9))
_f1, fackel_d = lampe("fackel", "POINT", (-1.6, -1.3, 2.0), 160, (1.0, 0.72, 0.45))
_f2, fuell_d = lampe("fuell", "POINT", (1.8, -2.0, 1.4), 25, (0.55, 0.62, 0.9))
_f3, raum_d = lampe("raum", "POINT", (0, 0.05, 1.0), 0.0)
_f4, fund_d = lampe("fundlicht", "POINT", (0.55, -0.9, 1.0), 0.0, (1.0, 0.92, 0.8))   # hellt den Fund vom Farblicht ab
innen, innen_d = lampe("innen", "POINT", (0, 0.0, 0.36), 0.0)
halo, halo_d = lampe("halo", "POINT", (0, -0.15, 1.35), 0.0)
sc.world = bpy.data.worlds.new("w")
sc.world.use_nodes = True
sc.world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.012, 0.012, 0.016, 1)
sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0

for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        sc.render.engine = eng
        break
    except TypeError:
        pass
sc.render.resolution_x, sc.render.resolution_y = a.b, a.h
sc.render.resolution_percentage = 100
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"
try:
    sc.eevee.taa_render_samples = 16
except Exception:
    pass

# ---------- Pools ----------
def wuerfel_pool(n, prefix, groesse=1.0, emission=True):
    pool = []
    for i in range(n):
        bpy.ops.mesh.primitive_cube_add(size=1.0)
        o = bpy.context.active_object
        o.name = "%s%d" % (prefix, i)
        m, e = emissiv("%s_m%d" % (prefix, i))
        o.data.materials.append(m)
        o.hide_render = True
        o.hide_viewport = True
        pool.append((o, e))
    return pool


funken = wuerfel_pool(240, "funke")
tropfen = wuerfel_pool(6, "tropfen")
punkte = wuerfel_pool(80, "ring")
saeule = wuerfel_pool(14, "saeule")
# Strahlen mit Punktmuster (Bayer 4x4, wie in der Effekt-Probe r2/r3 des Effektdesigners): Dichte nimmt zur Spitze ab,
# heller Kern in der Mitte, Randfarbe die Stufenfarbe
BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]
bay = bpy.data.images.new("bayer", 4, 4, alpha=False, float_buffer=False)
px = []
for yy in range(4):
    for xx in range(4):
        v = (BAYER[yy * 4 + xx] + 0.5) / 16.0
        px += [v, v, v, 1.0]
bay.pixels = px
bay.filepath_raw = os.path.join(HERE, "r4_bayer4.png")
bay.file_format = "PNG"
bay.save()
bay = bpy.data.images.load(os.path.join(HERE, "r4_bayer4.png"))
bay.colorspace_settings.name = "Non-Color"
ZELLE = 0.018   # Kantenlänge einer Punktzelle in Metern


def strahl_material(i):
    m = bpy.data.materials.new("strahl_m%d" % i)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    N = nt.nodes.new
    uv = N("ShaderNodeTexCoord")
    sep = N("ShaderNodeSeparateXYZ")
    nt.links.new(uv.outputs["UV"], sep.inputs[0])
    mp = N("ShaderNodeMapping")
    nt.links.new(uv.outputs["UV"], mp.inputs[0])
    tx = N("ShaderNodeTexImage")
    tx.image = bay
    tx.interpolation = "Closest"
    tx.extension = "REPEAT"
    nt.links.new(mp.outputs[0], tx.inputs[0])
    # Dichte = (1 - v) * faktor + 0.08
    um = N("ShaderNodeMath"); um.operation = "SUBTRACT"; um.inputs[0].default_value = 1.0
    nt.links.new(sep.outputs["Y"], um.inputs[1])
    fk = N("ShaderNodeValue")
    ml = N("ShaderNodeMath"); ml.operation = "MULTIPLY"
    nt.links.new(um.outputs[0], ml.inputs[0]); nt.links.new(fk.outputs[0], ml.inputs[1])
    ad0 = N("ShaderNodeMath"); ad0.operation = "ADD"; ad0.inputs[1].default_value = 0.08
    nt.links.new(ml.outputs[0], ad0.inputs[0])
    fu = N("ShaderNodeMath"); fu.operation = "DIVIDE"; fu.use_clamp = True
    nt.links.new(sep.outputs["Y"], fu.inputs[0]); fu.inputs[1].default_value = 0.16     # Fuß: untere 16 % blenden aus
    fu2 = N("ShaderNodeMath"); fu2.operation = "POWER"; fu2.inputs[1].default_value = 1.5
    nt.links.new(fu.outputs[0], fu2.inputs[0])
    ad = N("ShaderNodeMath"); ad.operation = "MULTIPLY"
    nt.links.new(ad0.outputs[0], ad.inputs[0]); nt.links.new(fu2.outputs[0], ad.inputs[1])
    gt = N("ShaderNodeMath"); gt.operation = "GREATER_THAN"
    nt.links.new(ad.outputs[0], gt.inputs[0]); nt.links.new(tx.outputs["Color"], gt.inputs[1])
    # Kern: |u - 0.5| < 0.25 (1 - v)
    us = N("ShaderNodeMath"); us.operation = "SUBTRACT"; us.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs["X"], us.inputs[0])
    ab = N("ShaderNodeMath"); ab.operation = "ABSOLUTE"
    nt.links.new(us.outputs[0], ab.inputs[0])
    kw = N("ShaderNodeMath"); kw.operation = "MULTIPLY"; kw.inputs[1].default_value = 0.25
    nt.links.new(um.outputs[0], kw.inputs[0])
    kern = N("ShaderNodeMath"); kern.operation = "LESS_THAN"
    nt.links.new(ab.outputs[0], kern.inputs[0]); nt.links.new(kw.outputs[0], kern.inputs[1])
    c_main = N("ShaderNodeRGB"); c_hell = N("ShaderNodeRGB")
    mixc = N("ShaderNodeMix"); mixc.data_type = "RGBA"
    nt.links.new(kern.outputs[0], mixc.inputs[0])
    nt.links.new(c_main.outputs[0], mixc.inputs[6]); nt.links.new(c_hell.outputs[0], mixc.inputs[7])
    em = N("ShaderNodeEmission"); em.inputs["Strength"].default_value = 2.6
    nt.links.new(mixc.outputs[2], em.inputs["Color"])
    tr = N("ShaderNodeBsdfTransparent")
    ms = N("ShaderNodeMixShader")
    nt.links.new(gt.outputs[0], ms.inputs[0]); nt.links.new(tr.outputs[0], ms.inputs[1]); nt.links.new(em.outputs[0], ms.inputs[2])
    out = N("ShaderNodeOutputMaterial")
    nt.links.new(ms.outputs[0], out.inputs[0])
    try:
        m.surface_render_method = "DITHERED"
    except Exception:
        pass
    return m, dict(map=mp, fak=fk, main=c_main, hell=c_hell)


strahlen = []
for i in range(max(Z.RAYS.values())):
    me = bpy.data.meshes.new("strahl%d" % i)
    me.from_pydata([(-0.5, 0, 0), (0.5, 0, 0), (0, 1, 0)], [], [(0, 1, 2)])
    uvl = me.uv_layers.new(name="UVMap")
    for li, uvv in zip(me.polygons[0].loop_indices, [(0, 0), (1, 0), (0.5, 1)]):
        uvl.data[li].uv = uvv
    o = bpy.data.objects.new("strahl%d" % i, me)
    sc.collection.objects.link(o)
    m, info = strahl_material(i)
    o.data.materials.append(m)
    o.hide_render = True
    o.rotation_mode = "XYZ"
    strahlen.append((o, info))
# Glut der Inhaltsfläche am Strahlenfuß (weicher Übergang, Farbe wie die Strahlen)
bpy.ops.mesh.primitive_plane_add(size=1.0)
glut = bpy.context.active_object
glut.name = "glut"
gm = bpy.data.materials.new("glut_m")
gm.use_nodes = True
gnt = gm.node_tree
for n in list(gnt.nodes):
    gnt.nodes.remove(n)
gtc = gnt.nodes.new("ShaderNodeTexCoord")
ggr = gnt.nodes.new("ShaderNodeTexGradient"); ggr.gradient_type = "SPHERICAL"
gmp = gnt.nodes.new("ShaderNodeMapping"); gmp.inputs["Location"].default_value = (0.5, 0.5, 0.0)
gnt.links.new(gtc.outputs["UV"], gmp.inputs[0]); gnt.links.new(gmp.outputs[0], ggr.inputs[0])
gmp.inputs["Scale"].default_value = (2.0, 2.0, 2.0)
gmp.inputs["Location"].default_value = (-1.0, -1.0, 0.0)
gem = gnt.nodes.new("ShaderNodeEmission"); gem.inputs["Strength"].default_value = 2.2
gtr = gnt.nodes.new("ShaderNodeBsdfTransparent")
gms = gnt.nodes.new("ShaderNodeMixShader")
gnt.links.new(ggr.outputs["Fac"], gms.inputs[0]); gnt.links.new(gtr.outputs[0], gms.inputs[1]); gnt.links.new(gem.outputs[0], gms.inputs[2])
gout = gnt.nodes.new("ShaderNodeOutputMaterial")
gnt.links.new(gms.outputs[0], gout.inputs[0])
glut.data.materials.append(gm)
glut.hide_render = True
glanz = wuerfel_pool(Z.SPARK_N, "glanz")
innen_p = wuerfel_pool(max(Z.IN_N.values()), "innen_p")
scherben = []
for i in range(Z.SHARD_N):
    bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.5, depth=1.0)
    o = bpy.context.active_object
    o.name = "scherbe%d" % i
    m = bpy.data.materials.new("scherbe%d" % i)
    m.use_nodes = True
    for n in m.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED":
            n.inputs["Base Color"].default_value = (0.01, 0.008, 0.012, 1)
            n.inputs["Roughness"].default_value = 1.0
    o.data.materials.append(m)
    o.rotation_euler = (i * 0.9, i * 1.7, i * 2.3)
    o.hide_render = True
    scherben.append(o)


def zeige(pool, items, f):
    """items: Liste von Daten; f(obj, emission_node, data) setzt Ort/Größe/Farbe."""
    for i, (o, e) in enumerate(pool):
        if i < len(items):
            o.hide_render = False
            f(o, e, items[i])
        else:
            o.hide_render = True


def setze_zustand(t):
    s = STUFE
    sx, sy = Z.chest_shake(s, t)
    hz, hs = Z.chest_hop(s, t)
    wurzel.location = (sx, sy, hz)
    wurzel.scale = (1, 1, hs)
    lid.rotation_euler = (-math.radians(Z.lid_angle(s, t)), 0, 0)
    col, inten = Z.light(s, t)
    innen_d.color = lin(col)
    innen_d.energy = 16 * inten
    raum_d.color = lin(col)
    raum_d.energy = 30 * inten
    dm = Z.dim(s, t)
    fackel_d.energy = 160 * dm
    fuell_d.energy = 25 * dm
    lf_e.inputs["Color"].default_value = (*lin(col), 1)
    lf_e.inputs["Strength"].default_value = 1.0 * min(inten, 1.6) * (0 if t < 10 else 1)
    halo_d.color = lin(col)
    halo_d.energy = 4 * inten if t >= Z.ts(s) + Z.C_DUR - 6 else 0
    fl_zeige(Z.flash(s, t, NEU))
    it = Z.item(s, t, NEU)
    st_pivot.hide_render = not it["sichtbar"]
    for o in st.values():
        o.hide_render = not it["sichtbar"]
    lv = Z.flash_level(t)
    fund_d.energy = ((55 + 70 * lv) if (it["sichtbar"] and not it["dunkel"]) else 0)
    fund_d.color = tuple((1 - lv) * c + lv * lin(col)[j] for j, c in enumerate((1.0, 0.92, 0.8)))
    if it["sichtbar"]:
        st_pivot.location = (sx, sy, it["y"] + hz + Z.RIM_Z * (hs - 1))   # folgt Sprung und Stauchung der Kiste
        sk = max(0.001, it["skala"]) * STUECK_SKALA
        st_pivot.scale = (sk, sk, sk)
        st_pivot.rotation_euler = (0, 0, math.radians(it["gier"]))
        setze_dunkel(it["dunkel"])
    else:
        setze_dunkel(NEU)

    def f_funke(o, e, d):
        x, y, z, gr, rgb = d
        o.location = G(x, y, z)
        o.scale = (gr, gr, gr)
        e.inputs["Color"].default_value = (*lin(rgb), 1)
    zeige(funken, Z.sparks(s, t, NEU) + Z.steady_sparks(s, t), f_funke)

    def f_tropfen(o, e, d):
        x, y, z, gr, rgb = d
        o.location = G(x, y, z)
        o.scale = (gr, gr, gr * 3)
        e.inputs["Color"].default_value = (*lin(rgb), 1)
    zeige(tropfen, Z.drops(s, t), f_tropfen)
    ry = Z.rays(s, t)
    for i, (o, e) in enumerate(strahlen):
        if i < len(ry):
            base, d, L, w, rgb = ry[i]
            o.hide_render = False
            bw, dw = G(*base) + wurzel.location, G(*d)
            zv = cam.location - bw
            zv = zv - dw * zv.dot(dw)
            zv.normalize()
            xv = dw.cross(zv)
            o.matrix_world = Matrix(((xv.x, dw.x, zv.x, bw.x), (xv.y, dw.y, zv.y, bw.y), (xv.z, dw.z, zv.z, bw.z), (0, 0, 0, 1)))
            o.scale = (w, L, 1.0)
            e["map"].inputs["Scale"].default_value = (w / (4 * ZELLE), L / (4 * ZELLE), 1.0)
            e["fak"].outputs[0].default_value = 0.95 if i % 2 == 0 else 0.7
            e["main"].outputs[0].default_value = (*lin(rgb), 1)
            e["hell"].outputs[0].default_value = (*lin(tuple(0.45 * c + 0.55 for c in rgb)), 1)
        else:
            o.hide_render = True

    def f_glanz(o, e, d):
        x, y, z, gr, rgb = d
        o.location = G(x + sx, y + hz, z)
        o.scale = (gr, gr, gr)
        o.rotation_euler = (t * 0.07, t * 0.05, 0)
        e.inputs["Color"].default_value = (*lin(rgb), 1)
    zeige(glanz, Z.shimmer(s, t, it["y"], it["skala"] * STUECK_SKALA / 1.6) if it["sichtbar"] else [], f_glanz)

    gk = Z.ray_k(s, t)
    if gk:
        st_ = Z.sm((t - Z.ts(gk)) / 16.0) * (1.0 if gk >= s else 1.0 - Z.sm((t - (Z.ts(gk + 1) - Z.PREP)) / 6.0))
        glut.hide_render = st_ <= 0.01
        glut.location = G(0, Z.GLOW_TOP + 0.004, -0.11) + wurzel.location
        glut.scale = (0.62, 0.34, 1.0)
        gc = tuple(x / 255 for x in Z.TIER_RGB[gk - 1])
        gem.inputs["Color"].default_value = (*lin(tuple(0.75 * c + 0.25 for c in gc)), 1)
        gem.inputs["Strength"].default_value = 2.0 * st_ * min(1.0, 0.6 + 0.4 * Z.light(s, t)[1])
    else:
        glut.hide_render = True

    def f_innen(o, e, d):
        x, y, z, gr, rgb = d
        o.location = G(x, y, z) + wurzel.location
        o.scale = (gr, gr, gr)
        o.rotation_euler = (t * 0.03, t * 0.02, 0)
        e.inputs["Color"].default_value = (*lin(rgb), 1)
    zeige(innen_p, Z.inner_particles(s, t), f_innen)

    def f_ring(o, e, d):
        x, z, gr, st_, rgb = d
        o.location = G(x, 0.012, z)
        o.scale = (gr, gr, 0.012)
        e.inputs["Color"].default_value = tuple(c * st_ for c in lin(rgb)) + (1,)
    zeige(punkte, Z.ring(s, t), f_ring)

    def f_saeule(o, e, d):
        y, st_, rgb = d
        o.location = G(0, y, -0.14)   # Säule hinter dem Fund
        o.scale = (0.05, 0.05, 0.05)
        e.inputs["Color"].default_value = tuple(c * st_ for c in lin(rgb)) + (1,)
    zeige(saeule, Z.beam(s, t), f_saeule)
    sh = Z.shards(s, t, NEU)
    for i, o in enumerate(scherben):
        if i < len(sh):
            x, y, z, gr = sh[i]
            o.hide_render = False
            o.location = G(x, y, z)
            o.scale = (gr, gr, gr * 1.8)
            o.rotation_euler = (i * 0.9 + t * 0.15, i * 1.7 + t * 0.11, i * 2.3)
        else:
            o.hide_render = True
    bpy.context.view_layer.update()


def welt_bvh(o):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    vs = [ev.matrix_world @ v.co for v in me.vertices]
    ps = [tuple(p.vertices) for p in me.polygons]
    ev.to_mesh_clear()
    return BVHTree.FromPolygons(vs, ps), vs


def stueck_bvh(teile=None):
    vs, ps = [], []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in (teile if teile is not None else st.values()):
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        n0 = len(vs)
        vs += [ev.matrix_world @ v.co for v in me.vertices]
        ps += [tuple(i + n0 for i in p.vertices) for p in me.polygons]
        ev.to_mesh_clear()
    return BVHTree.FromPolygons(vs, ps), vs


def verdeckung(t):
    """Anteil der sichtbaren Fund-Eckpunkte, vor denen (von der Kamera aus) Strahl, Funke, Tropfen, Säule oder Ring liegt.
    Zweiter Wert: dasselbe nur für die Scherben des Filters."""
    if not Z.item(STUFE, t, NEU)["sichtbar"]:
        return None
    bs, vs = stueck_bvh()
    occ = [o for o in funken + tropfen + strahlen + saeule + punkte + innen_p for o in [o[0]] if not o.hide_render]
    sh = [o for o in scherben if not o.hide_render]
    bo = stueck_bvh(occ)[0] if occ else None
    bh = stueck_bvh(sh)[0] if sh else None
    cp = cam.matrix_world.translation
    sicht = n1 = n2 = 0
    for v in vs:
        d = v - cp
        dist = d.length
        d.normalize()
        h = bs.ray_cast(cp, d, dist - 0.004)
        if h[0] is not None:
            continue   # vom Fund selbst verdeckt
        sicht += 1
        if bo is not None and bo.ray_cast(cp, d, dist - 0.004)[0] is not None:
            n1 += 1
        if bh is not None and bh.ray_cast(cp, d, dist - 0.004)[0] is not None:
            n2 += 1
    if not sicht:
        return None
    return n1 / sicht, n2 / sicht


def pruefen():
    wand_y = wand.location.y
    bad = 0
    maxy = -9
    minkl = 9
    minfl = [9]
    mingl = [9, 9]
    verd = []
    nray = [0]
    pext = [0, 0, -9, 9]
    pn = [0]
    for t in range(0, BIS + 1):
        setze_zustand(t)
        bl, vl = welt_bvh(lid)
        bb, vb = welt_bvh(base)
        bg, vg = welt_bvh(leucht)
        gtop = max(v.z for v in vg)
        if bl.overlap(bg):
            fehler_gl = "Deckel/Leuchtfläche %d" % len(bl.overlap(bg))
        else:
            fehler_gl = None
        it = Z.item(STUFE, t, NEU)
        fehler = [fehler_gl] if fehler_gl else []
        if t >= 12:   # Knacken liegt auf der Kante (Berührung)
            ov = bl.overlap(bb)
            ang = Z.lid_angle(STUFE, t)
            if ov and ang > 2.0:
                fehler.append("Deckel/Kiste %d" % len(ov))
        if it["sichtbar"]:
            bs, vs = stueck_bvh()
            for nm, bt in (("Deckel", bl), ("Kiste", bb), ("Leuchtfläche", bg)):
                n = len(bs.overlap(bt))
                if n:
                    fehler.append("Stück/%s %d" % (nm, n))
            mi = min(v.z for v in vs)
            minkl = min(minkl, mi - Z.RIM_Z)
            mingl[0] = min(mingl[0], mi - gtop)
        fl = Z.flash(STUFE, t, NEU)
        if fl is not None:
            ft = [o for o in fl_items[fl["idx"]]["teile"].values() if o.type == "MESH"]
            bf, vf = stueck_bvh(ft)
            for nm, bt in (("Deckel", bl), ("Kiste", bb), ("Leuchtfläche", bg)):
                n = len(bf.overlap(bt))
                if n:
                    fehler.append("Blitz-Gegenstand/%s %d" % (nm, n))
            minfl[0] = min(minfl[0], min(v.z for v in vf) - 0.0)
            mingl[1] = min(mingl[1], min(v.z for v in vf) - gtop)
        rs = [o for o, _ in strahlen if not o.hide_render]
        if rs:
            br = stueck_bvh(rs)[0]
            for nm, bt in (("Deckel", bl), ("Kiste", bb)):
                n = len(br.overlap(bt))
                if n:
                    fehler.append("Strahl/%s %d" % (nm, n))
            nray[0] = max(nray[0], len(rs))
        for (px_, py_, pz_, pe_, _c) in Z.inner_particles(STUFE, t):
            pext[0] = max(pext[0], abs(px_) + pe_ / 2)
            pext[1] = max(pext[1], abs(pz_) + pe_ / 2)
            pext[2] = max(pext[2], py_ + pe_ / 2)
            pext[3] = min(pext[3], py_ - pe_ / 2)
        pn[0] = max(pn[0], len(Z.inner_particles(STUFE, t)))
        vd = verdeckung(t)
        if vd:
            verd.append((t, vd[0], vd[1]))
        my = max(v.y for v in vl)
        maxy = max(maxy, my)
        if my > wand_y - 0.02:
            fehler.append("Deckel/Wand y=%.3f" % my)
        if fehler:
            bad += 1
            print("PRUEFUNG stufe %d tick %d: %s" % (STUFE, t, "; ".join(fehler)))
    print("PRUEFUNG stufe %d: %d Ticks mit Befund von %d; Deckel hinten max y=%.3f m (Kistenhinterkante 0.350, Wand %.2f); Stück-Unterkante min %.3f m über Rand; Blitz-Gegenstand tiefster Punkt %.3f m über Boden der Kiste (Rand 0.43); Abstand zur Leuchtfläche (Oberkante %.3f): Fund/Stück min %.3f m, Blitz-Gegenstand min %.3f m" % (STUFE, bad, BIS + 1, maxy, wand_y, minkl, minfl[0], Z.GLOW_TOP, mingl[0], mingl[1]))

    print("PARTIKEL stufe %d: max %d gleichzeitig, Kante bis %.1f mm; Ausdehnung |x| max %.3f (Hohlraum 0.42), |z| max %.3f (0.27), y von %.3f (Flaeche 0.286) bis %.3f (Rand 0.43)" % (STUFE, pn[0], 1000 * Z.IN_EDGE[min(5, STUFE)], pext[0], pext[1], pext[3], pext[2]))
    fe = Z.ray_feet(STUFE)
    fl_ = sorted(f for f in fe if f[0] < 0)
    fr_ = sorted(f for f in fe if f[0] > 0)
    spiegel = all(abs(l[0] + r[0]) < 1e-9 and abs(l[1] - r[1]) < 1e-9 and abs(l[2] - r[2]) < 1e-9 for l, r in zip(fl_[::-1], fr_))
    print("STRAHLEN stufe %d: Strahlen gleichzeitig max %d; links %d, rechts %d, mittig %d; spiegelbildlich %s; Fussoberkante der Inhaltsflaeche y=%.3f" % (STUFE, nray[0], len(fl_), len(fr_), len(fe) - len(fl_) - len(fr_), spiegel, Z.GLOW_TOP))
    for f in fe:
        print("FUSSPUNKT stufe %d: x=%+.3f y=%.3f z=%+.3f (Spielachsen, Kistenmitte; Hoehe der Wand 0.43, Hohlraum x +-0.42, z +-0.27)" % ((STUFE,) + tuple(f)))
    if verd:
        t0 = Z.ts(STUFE) + Z.C_DUR
        nach = [x for x in verd if x[0] >= t0 + 10]
        print("VERDECKUNG stufe %d: Fund-Fläche verdeckt durch Strahlen/Funken/Tropfen/Säule/Ring: im Schlag (erste 10 Ticks ab Auftauchen Tick %d) max %.1f %%, danach max %.1f %% (Tick %d), Mittel %.1f %%; durch Scherben des Filters danach max %.1f %% (Tick %d)" % (
            STUFE, t0, 100 * max([x[1] for x in verd if x[0] < t0 + 10] or [0]),
            100 * max([x[1] for x in nach] or [0]), max(nach, key=lambda x: x[1])[0] if nach else -1,
            100 * sum(x[1] for x in nach) / max(1, len(nach)),
            100 * max([x[2] for x in nach] or [0]), max(nach, key=lambda x: x[2])[0] if nach else -1))


if a.pruefen:
    pruefen()
else:
    os.makedirs(a.aus, exist_ok=True)
    for t in range(a.von, BIS + 1, a.schritt):
        setze_zustand(t)
        sc.render.filepath = os.path.join(a.aus, "f%04d.png" % t)
        bpy.ops.render.render(write_still=True)
    open(os.path.join(a.aus, "FERTIG"), "w").write("ok")
