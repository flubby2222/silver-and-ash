"""Bilder fuer das Probestueck Jaeger (Issue #938): Ansichten, Gegenlicht vor rotem Himmel, Spielaufloesung, Vergleiche.

Aufruf:  blender --background --python buehne.py -- <modus> <haltung> <ausgabe.png> [weitere]
Modi:
  ansicht   haltung  out  <name>    eine Ansicht im neutralen Licht (hinten, schraeg, seite, vorn, oben)
  gegenlicht haltung out  <name>    Silhouette vor rotem Himmel und Blutmond, Huegelkuppe
  vergleich haltung out             Aermel und Pistole der Figur neben pistol_hand.glb / pistol.glb des Spiels
  groesse   haltung out             die Figur neben Gruftwaechter und Ghul des Spiels (gleicher Massstab)
"""

import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE)))))
MODELS = os.path.join(ROOT, "assets", "models")
RIM_DIR = (0.50, 0.78, -0.38)       # Blender-Achsen: scheint von vorn-links-oben auf die Figur, streift ihre Kanten (Saum von hinten gesehen)
RIM_ENERGY = 7.5
args = sys.argv[sys.argv.index("--") + 1:]
MODE, POSE, OUT = args[0], args[1], args[2]
EXTRA = args[3:]


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path, offset=(0, 0, 0), rot_z=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.parent is None:
            o.location = o.location + Vector(offset)
            o.rotation_euler[2] += rot_z
        if o.type == "MESH":
            for m in o.data.materials:
                if m and m.use_nodes:
                    for n in m.node_tree.nodes:
                        if n.type == "TEX_IMAGE":
                            n.interpolation = "Closest"
    return new


def engine(w, h):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    return sc


def world(color, strength=1.0):
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (*color, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = strength
    bpy.context.scene.world = w


def sun(rot, energy, color=(1, 1, 1)):
    d = bpy.data.lights.new("s", "SUN")
    d.energy = energy
    d.color = color
    o = bpy.data.objects.new("s", d)
    o.rotation_euler = rot
    bpy.context.scene.collection.objects.link(o)


def camera(loc, target, lens=50, ortho=None):
    c = bpy.data.cameras.new("c")
    if ortho:
        c.type = "ORTHO"
        c.ortho_scale = ortho
    else:
        c.lens = lens
    o = bpy.data.objects.new("c", c)
    bpy.context.scene.collection.objects.link(o)
    d = Vector(target) - Vector(loc)
    o.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    o.location = loc
    bpy.context.scene.camera = o


def B(x, y, z):
    """Spiel-Achsen -> Blender-Achsen."""
    return (x, -z, y)


def render(path):
    """Rendert und spiegelt das Bild waagerecht: das Spiel rechnet linkshaendig (rechte Hand = +x), Blender rechtshaendig;
    das gespiegelte Bild zeigt die Figur so, wie das Spiel sie zeigt (Pistole in der rechten Hand, Schloss auf der Spielseite)."""
    import numpy as np
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    w, h = img.size
    arr = np.array(img.pixels[:]).reshape(h, w, 4)[:, ::-1].copy()
    img.pixels = arr.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def figure(offset=(0, 0, 0)):
    if os.environ.get("JAEGER_BEIDE"):            # Runde 10 links, Runde 11 rechts (gleiche Kamera, gleicher Massstab)
        base = os.path.dirname(HERE)
        a = load(os.path.join(base, "runde-10", "jaeger10_erhoben.glb"), (-0.6, 0, 0))
        b = load(os.environ.get("JAEGER_MODELL", os.path.join(HERE, "jaeger11_erhoben.glb")), (0.6, 0, 0))
        return a + b
    return load(os.environ.get("JAEGER_MODELL", os.path.join(HERE, "jaeger11_erhoben.glb")), offset)


VIEWS = {   # Name -> (Kamerarichtung vom Ziel aus in Spiel-Achsen, Hoehe des Ziels, Abstand)
    "hinten": ((0, 0.05, -1), 0.92, 4.6), "schraeg": ((-0.62, 0.12, -0.78), 0.92, 4.6),
    "seite": ((1, 0.02, 0), 0.92, 4.6), "vorn": ((0, 0.05, 1), 0.92, 4.6),
    "oben": ((-0.5, 0.75, -0.55), 0.95, 4.2), "nah": ((-0.55, 0.15, -0.8), 1.3, 2.6), "nah_hinten": ((0, 0.1, -1), 1.35, 2.6),
    "hand": ((0.35, 0.1, -0.9), 1.35, 1.6),
}


def mode_ansicht():
    name = EXTRA[0]
    clear()
    engine(900, 1100)
    figure()
    world((0.30, 0.28, 0.36), 1.0)
    sun((math.radians(50), 0, math.radians(35)), 3.0)
    sun((math.radians(60), 0, math.radians(-150)), 1.2, (0.7, 0.75, 1.0))
    d, ty, dist = VIEWS[name]
    d = Vector(d).normalized()
    camera(B(d.x * dist, ty + d.y * dist, d.z * dist), B(0, ty, 0), lens=float(os.environ.get("ANSICHT_LINSE", "70")))
    floor = bpy.data.objects.new("f", bpy.data.meshes.new("f"))
    render(OUT)


def mode_nah():
    """Naheinstellung im neutralen Licht: EXTRA = dx,dy,dz  tx,ty,tz  abstand  brennweite  [breitxhoehe]  (Spiel-Achsen)."""
    d = Vector([float(v) for v in EXTRA[0].split(",")]).normalized()
    t = [float(v) for v in EXTRA[1].split(",")]
    dist, lens = float(EXTRA[2]), float(EXTRA[3])
    w, h = (int(v) for v in (EXTRA[4] if len(EXTRA) > 4 else "800x800").split("x"))
    clear()
    engine(w, h)
    figs = figure()
    if os.environ.get("HUT_AUS"):                     # Hut ausblenden: zeigt Gesicht und Frisur
        for o in figs:
            if o.name.startswith("hat_"):
                o.hide_render = True
    world((0.34, 0.33, 0.40), 1.0)
    sun((math.radians(50), 0, math.radians(35)), 3.4)
    sun((math.radians(60), 0, math.radians(-150)), 1.5, (0.7, 0.75, 1.0))
    sun((math.radians(95), 0, math.radians(100)), 0.8, (1.0, 0.9, 0.85))
    camera(B(t[0] + d.x * dist, t[1] + d.y * dist, t[2] + d.z * dist), B(*t), lens=lens)
    render(OUT)


def hill(radius=6.0):
    """Huegelkuppe: flache Kuppe, einfache Ringe, dunkel."""
    import bmesh
    bm = bmesh.new()
    rings = 30
    segs = 36
    verts = []
    for i in range(rings + 1):
        r = radius * (i / rings) ** 1.6
        h = -2.0 * (1 - math.exp(-(r / 10) ** 2))
        row = [bm.verts.new((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), h)) for k in range(segs)]
        verts.append(row)
    for i in range(rings):
        for k in range(segs):
            bm.faces.new((verts[i][k], verts[i][(k + 1) % segs], verts[i + 1][(k + 1) % segs], verts[i + 1][k]))
    bm.faces.ensure_lookup_table()
    me = bpy.data.meshes.new("hill")
    bm.to_mesh(me)
    o = bpy.data.objects.new("hill", me)
    bpy.context.scene.collection.objects.link(o)
    m = bpy.data.materials.new("hm")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.012, 0.008, 0.012, 1)
    m.node_tree.nodes["Principled BSDF"].inputs[2].default_value = 1.0
    o.data.materials.append(m)


def red_sky(width_scale=1.0):
    """Himmel: dunkles Rot mit hellem Hof um den Mond, als Hintergrundkugel (Emission)."""
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    tex = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    # Verlauf nach der Hoehe des Blickstrahls (Blender-z)
    nt.links.new(tex.outputs["Generated"] if False else tex.outputs["Window"], sep.inputs[0])
    nt.links.new(ramp.outputs["Color"], bg.inputs[0])
    nt.links.new(bg.outputs[0], out.inputs[0])
    bpy.context.scene.world = w
    return w


def mode_gegenlicht():
    name = EXTRA[0] if EXTRA else "hinten"
    clear()
    rw, rh = (int(v) for v in (EXTRA[1] if len(EXTRA) > 1 else '1280x800').split('x'))
    sc = engine(rw, rh)
    # Himmel: Blutrot, Verlauf vom Horizont (hell) zum Zenit (dunkel)
    w = bpy.data.worlds.new("sky")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    bg = nt.nodes.new("ShaderNodeBackground")
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(tc.outputs["Window"], sep.inputs[0])
    nt.links.new(sep.outputs["Y"], ramp.inputs[0])
    nt.links.new(ramp.outputs["Color"], bg.inputs[0])
    nt.links.new(bg.outputs[0], out.inputs[0])
    ramp.color_ramp.elements[0].position = 0.18
    ramp.color_ramp.elements[0].color = (0.46, 0.035, 0.03, 1)
    ramp.color_ramp.elements[1].position = 0.95
    ramp.color_ramp.elements[1].color = (0.035, 0.004, 0.02, 1)
    bpy.context.scene.world = w
    hill(60.0)
    fig = figure()
    # Mond: Scheibe mit Emission hinter dem Schloss, in Blickrichtung der Figur (+z = Blender -y)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=4.6, location=(0.4, -60, 9.5), segments=24, ring_count=12)
    moon = bpy.context.object
    m = bpy.data.materials.new("moon")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[0].default_value = (1.0, 0.30, 0.16, 1)
    em.inputs[1].default_value = 1.0
    o = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], o.inputs[0])
    moon.data.materials.append(m)
    # Gegenlicht: rotes Licht von vorn (Mond) und schwacher Randschein; die Figur ist von hinten dunkel
    sun((math.radians(62), 0, math.radians(14)), 6.0, (1.0, 0.22, 0.12))        # kommt von vorn (-y Blender, Sonne blickt nach +y)
    sun((math.radians(20), 0, math.radians(-160)), 0.25, (0.5, 0.55, 0.9))     # kaltes Fuelllicht von hinten, sehr schwach
    # Kantenlicht (nur Buehne): schmales, kuehles Licht von schraeg hinten oben; es streift Haar, Cape-Kante, Arm und
    # Pistole und gibt ihnen einen hellen Saum, waehrend die Flaechen im Schatten bleiben.
    rim = Vector(RIM_DIR).normalized()                                  # Richtung, in die das Licht scheint (Blender)
    rd = bpy.data.lights.new("rim", "SUN")
    rd.energy = RIM_ENERGY
    rd.color = (0.78, 0.88, 1.0)
    rd.angle = math.radians(2.0)
    ro = bpy.data.objects.new("rim", rd)
    ro.rotation_euler = rim.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(ro)
    # Das Kantenlicht trifft nur die Figur (Lichtverknuepfung), nicht Boden und Himmel: so bleibt es ein Gegenlicht.
    coll = bpy.data.collections.new("rim_empfaenger")
    bpy.context.scene.collection.children.link(coll)
    for o in fig:
        for c in o.users_collection:
            pass
        coll.objects.link(o)
    ro.light_linking.receiver_collection = coll
    d, ty, dist = VIEWS[name]
    d = Vector(d).normalized()
    camera(B(d.x * dist, 1.0, d.z * dist), B(0.0, 0.93, 0.0), lens=40 if not os.environ.get("JAEGER_BEIDE") else 30)
    if os.environ.get("HUT_NAH"):
        camera(B(d.x * 1.9, 1.98, d.z * 1.9), B(0.0, 1.86, 0.06), lens=60)
    if os.environ.get("KOPF_NAH"):                # Kopf im Profil gegen das Licht
        camera(B(d.x * 1.0, 1.72, d.z * 1.0), B(0.0, 1.70, 0.02), lens=85)
    render(OUT)


def mode_silhouette():
    """Ganz schwarze Figur vor hellem Grund (Kamera wie im Gegenlicht): zeigt, ob die Kontur allein traegt."""
    name = EXTRA[0] if EXTRA else "hinten"
    clear()
    engine(1280, 800)
    bpy.context.scene.view_settings.view_transform = "Standard"
    world((0.93, 0.90, 0.84), 1.0)
    for o in figure():
        if o.type != "MESH":
            continue
        m = bpy.data.materials.new("blk")
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs[0].default_value = (0, 0, 0, 1)
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(em.outputs[0], out.inputs[0])
        o.data.materials.clear()
        o.data.materials.append(m)
    d, ty, dist = VIEWS[name]
    d = Vector(d).normalized()
    camera(B(d.x * dist, 1.0, d.z * dist), B(0.0, 0.93, 0.0), lens=40)
    render(OUT)


def mode_vergleich():
    """Aermel und Pistole: EXTRA = <spiel|figur> <seite|schraeg>. Gleiche Kamera (orthogonal, gleicher Massstab), gleiches Licht;
    die Bilder werden mit blatt.py nebeneinandergesetzt."""
    what, view = EXTRA[0], EXTRA[1]
    clear()
    engine(700, 700)
    world((0.32, 0.30, 0.38), 1.0)
    sun((math.radians(50), 0, math.radians(35)), 3.0)
    sun((math.radians(60), 0, math.radians(-150)), 1.2, (0.7, 0.75, 1.0))
    d = Vector((1, 0, 0) if view == "seite" else (0.6, 0.45, -0.66)).normalized()
    if what == "spiel":
        load(os.path.join(MODELS, "pistol_hand.glb"))
        load(os.path.join(MODELS, "pistol.glb"))
        for o in list(bpy.data.objects):
            if o.name.startswith("flash"):
                bpy.data.objects.remove(o, do_unlink=True)
        c = (0.0, -0.05, 0.12)                        # Spiel-Achsen: Mitte um Faust und Pistole
    else:
        figure()
        c = (0.33, 1.38, 0.10)
    cam_c = B(*c)
    camera((cam_c[0] + d.x * 4, cam_c[1] - d.z * 4, cam_c[2] + d.y * 4), cam_c, ortho=0.75)
    render(OUT)


def mode_groesse():
    clear()
    engine(1400, 900)
    world((0.30, 0.28, 0.36), 1.0)
    sun((math.radians(50), 0, math.radians(35)), 3.0)
    sun((math.radians(60), 0, math.radians(-150)), 1.2, (0.7, 0.75, 1.0))
    figure((0, 0, 0))
    import glob
    names = [os.path.basename(p) for p in glob.glob(os.path.join(MODELS, "*.glb"))]
    pick = [n for n in EXTRA]
    x = 1.5
    for n in pick:
        load(os.path.join(MODELS, n), (x, 0, 0), 0.0)
        x += 1.9
    d = Vector((0, 0.05, -1)).normalized()
    camera(B(1.7, 1.2, 9.5), B(1.7, 1.0, 0), lens=50)
    render(OUT)


{"ansicht": mode_ansicht, "gegenlicht": mode_gegenlicht, "vergleich": mode_vergleich, "groesse": mode_groesse, "nah": mode_nah, "silhouette": mode_silhouette}[MODE]()
