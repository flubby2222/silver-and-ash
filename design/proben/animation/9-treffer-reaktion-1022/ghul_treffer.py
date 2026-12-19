"""Ghul: Treffer-Reaktion heute gegen Vorschlag (Probestueck #1022), nichts davon ist Spielcode.

Blender im Hintergrund (kein Fenster, kein Ton):
  blender -b --python ghul_treffer.py -- --modus messung|bilder [--aus zwischen] [--richtungen vorn,seite,hinten]
                                         [--varianten heute,a,b] [--ticks -4:30] [--breite 420 --hoehe 360]

Rig und Rechnung sind ein Spiegel von Rig.cs und GhoulPose.cs (Haltung = Heben um x, Rig.Lift(d) = RotX(-d)).
Die Drehpunkte stehen nicht im Skript, sie kommen aus assets/models/ghoul.glb (Knoten-Verschiebung).
Zeit: 60 Ticks je Sekunde. Tick 0 ist der Tick des Treffers (das Ereignis liegt nach dem Tick vor, das Bild des selben
Ticks zeigt die Reaktion schon). Die Figur steht auf der Stelle, die Kriechbewegung laeuft weiter (wie bei 5 m/s).
"""
import argparse, json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen"))
ap.add_argument("--modus", default="messung")
ap.add_argument("--richtungen", default="vorn,seite,hinten")
ap.add_argument("--varianten", default="heute,a,b")
ap.add_argument("--ticks", default="-4:30")
ap.add_argument("--breite", type=int, default=420)
ap.add_argument("--hoehe", type=int, default=360)
ap.add_argument("--samples", type=int, default=8)
ap.add_argument("--glb", default=os.path.join(ROOT, "assets", "models", "ghoul.glb"))
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.aus = os.path.abspath(args.aus)
os.makedirs(args.aus, exist_ok=True)
T0, T1 = (int(x) for x in args.ticks.split(":"))
TICKS = list(range(T0, T1 + 1))

# ------------------------------------------------------------------------------------------------------------------
# Rig: Teile, Eltern (GhoulPose.Parts, Reihenfolge der Winkel = degrees[0..10])
# ------------------------------------------------------------------------------------------------------------------
TEILE = ["torso", "head", "jaw", "upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
ELTERN = {"torso": None, "head": "torso", "jaw": "head", "upper_arm_nx": "torso", "forearm_nx": "upper_arm_nx",
          "upper_arm_px": "torso", "forearm_px": "upper_arm_px", "thigh_nx": None, "shin_nx": "thigh_nx", "thigh_px": None, "shin_px": "thigh_px"}

# GhoulPose.cs
JAW_REST = -12.0
CRAWL_ARM, CRAWL_FORE, CRAWL_THIGH = 20.0, -10.0, 12.0
CRAWL_RAD_PER_TICK = 5.0 / 60.0 * 0.9 * 2 * math.pi   # balance.json ghoul.speed 5 m/s, GhoulAnimations.CrawlCyclesPerMetre 0.9


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]], float)


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]], float)


def tr(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


def basis_winkel(tick):
    """GhoulPose.Angles fuer Kriechen mit voller Fahrt (WindUp 0, Lunge 0), in Grad, Reihenfolge von TEILE."""
    phase = tick * CRAWL_RAD_PER_TICK
    r = math.sin(phase)
    l = -r
    return {"torso": 0.0, "head": 0.0, "jaw": JAW_REST,
            "upper_arm_nx": CRAWL_ARM * l, "forearm_nx": CRAWL_FORE * l,
            "upper_arm_px": CRAWL_ARM * r, "forearm_px": CRAWL_FORE * r,
            "thigh_nx": CRAWL_THIGH * r,   # degrees[7] = ThighCrawlSwing * right
            "shin_nx": 0.0, "thigh_px": CRAWL_THIGH * l, "shin_px": 0.0}


# ------------------------------------------------------------------------------------------------------------------
# Varianten. Treffer-Haltung (Heben in Grad, ersetzt die Kriechhaltung mit Gewicht w), Ganzfigur, Zeiten in Ticks.
# ------------------------------------------------------------------------------------------------------------------
VARIANTEN = {
    # heute: GhoulViews.cs, Figur um -12 Grad nach hinten und 0,06 m zurueck, Gewicht (1-k/12)^2, keine Gliedmassen, keine Drehung
    "heute": {"haltung": None, "kippen": 12.0, "schub": 0.06, "halten": 0, "rueck": 12, "dreh": False},
    # a: stark. Oberkoerper reisst hoch, Kopf in den Nacken, Maul auf, Arme hoch, Figur kippt und rutscht 0,14 m weg
    "a": {"haltung": {"torso": 28.0, "head": 18.0, "jaw": -44.0, "upper_arm_nx": 66.0, "forearm_nx": -34.0,
                      "upper_arm_px": 78.0, "forearm_px": -46.0, "thigh_nx": 0.0, "shin_nx": 0.0, "thigh_px": 0.0, "shin_px": 0.0},
          "kippen": 9.0, "schub": 0.14, "halten": 3, "rueck": 18, "dreh": True},
    # b: schwaecher. Dieselbe Richtung, etwa halber Ausschlag, kuerzer
    "b": {"haltung": {"torso": 15.0, "head": 9.0, "jaw": -30.0, "upper_arm_nx": 34.0, "forearm_nx": -18.0,
                      "upper_arm_px": 40.0, "forearm_px": -24.0, "thigh_nx": 0.0, "shin_nx": 0.0, "thigh_px": 0.0, "shin_px": 0.0},
          "kippen": 7.0, "schub": 0.07, "halten": 2, "rueck": 12, "dreh": True},
}
FLASH_TICKS = 9          # FlashSeconds 0,15 s


def gewicht(v, k):
    """Gewicht der Reaktion k Ticks nach dem Treffer: halten Ticks voll, dann (1-u)^2 ueber 'rueck' Ticks (schneller Ruck, weicher Rueckweg)."""
    if k < 0:
        return 0.0
    if k < v["halten"]:
        return 1.0
    u = (k - v["halten"]) / v["rueck"]
    return 0.0 if u >= 1 else (1 - u) ** 2


def drehgewicht(v, k):
    """Die Drehung zum Angreifer haelt zwei Ticks laenger als die Haltung und kehrt dann weich zur eigenen Blickrichtung zurueck."""
    return gewicht(v, k - 2) if k >= 2 else gewicht(v, k)


def winkel(vname, tick):
    v = VARIANTEN[vname]
    b = basis_winkel(tick)
    w = gewicht(v, tick)
    if v["haltung"] is None:
        return b, w
    return {n: b[n] + (v["haltung"][n] - b[n]) * w for n in TEILE}, w


# ------------------------------------------------------------------------------------------------------------------
# Szene
# ------------------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=args.glb)
OBJ = {o.name: o for o in sc.objects if o.type == "MESH"}
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # glTF (x,y,z) -> Blender (x,-z,y)
Ci = C.inverted()
PIVOT = {n: np.array([o.location.x, o.location.z, -o.location.y], float) for n, o in OBJ.items()}   # glTF-Achsen
LOKAL = {n: np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices], float) for n, o in OBJ.items()}
for o in OBJ.values():
    o.rotation_mode = "QUATERNION"


def rahmen(w):
    F = {}
    for n in TEILE:
        p = PIVOT[n]
        t = rx(-w[n])
        if ELTERN[n] is None:
            F[n] = tr(p) @ t
        else:
            F[n] = F[ELTERN[n]] @ tr(p - PIVOT[ELTERN[n]]) @ t
    return F


def figur(vname, tick, to_att):
    """Figur: Platz und Drehung in der Welt (glTF-Achsen, x seitlich, y oben, z vorn). to_att: Einheitsvektor Ghul -> Angreifer (flach)."""
    v = VARIANTEN[vname]
    w = gewicht(v, tick)
    eigen = 0.0                                   # eigene Blickrichtung +z
    if vname == "heute":
        return ry(math.degrees(eigen)) @ tr([0, 0, -v["schub"] * w]) @ rx(-v["kippen"] * w), 0.0
    att = math.atan2(to_att[0], to_att[2])
    delta = (att - eigen + math.pi) % (2 * math.pi) - math.pi
    tw = drehgewicht(v, tick)
    gier = eigen + delta * tw
    schub = -np.array([to_att[0], 0, to_att[2]]) * v["schub"] * w
    return tr(schub) @ ry(math.degrees(gier)) @ rx(-v["kippen"] * w), math.degrees(delta * tw)


def welt_von_frame(F, W):
    return {n: W @ F[n] for n in F}


# Material: Textur auf "Closest", Blitz als Emission
FLASH = None
MATS = []
for o in OBJ.values():
    for m in o.data.materials:
        if m and m.use_nodes and m not in MATS:
            MATS.append(m)
            for nd in m.node_tree.nodes:
                if nd.type == "TEX_IMAGE":
                    nd.interpolation = "Closest"
            bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            bsdf.inputs["Roughness"].default_value = 1.0
            for nm in ("Specular IOR Level", "Specular"):
                if nm in bsdf.inputs:
                    bsdf.inputs[nm].default_value = 0.0
            bsdf.inputs["Emission Color"].default_value = (1.0, 0.98, 0.92, 1)
            bsdf.inputs["Emission Strength"].default_value = 0.0


def blitz(menge):
    for m in MATS:
        next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 0.28 * menge


def lin(rgb255):
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
try:
    sc.eevee.taa_render_samples = args.samples
except AttributeError:
    pass
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGB"
sc.render.resolution_x, sc.render.resolution_y = args.breite, args.hoehe
sc.render.resolution_percentage = 100

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
bgn = world.node_tree.nodes["Background"]
bgn.inputs[0].default_value = (*lin((22, 16, 28)), 1)
bgn.inputs[1].default_value = 1.0

# Boden: dunkler Schachbrett-Stein, damit man Schub und Drehung sieht
bpy.ops.mesh.primitive_plane_add(size=14, location=(0, 0, 0))
boden = bpy.context.object
bm = bpy.data.materials.new("boden")
bm.use_nodes = True
nt = bm.node_tree
chk = nt.nodes.new("ShaderNodeTexChecker")
chk.inputs["Scale"].default_value = 14.0
chk.inputs["Color1"].default_value = (*lin((52, 46, 56)), 1)
chk.inputs["Color2"].default_value = (*lin((40, 35, 44)), 1)
nt.links.new(chk.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
boden.data.materials.append(bm)

cd = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
cd.sensor_fit = "VERTICAL"
cd.sensor_height = 24
cd.lens = 12 / math.tan(math.radians(26))     # senkrechter Blickwinkel 52 Grad
cd.clip_start, cd.clip_end = 0.05, 60

ld = bpy.data.lights.new("fackel", "POINT")
ld.energy = 260
ld.color = lin((236, 196, 120))
ld.shadow_soft_size = 0.25
fackel = bpy.data.objects.new("fackel", ld)
sc.collection.objects.link(fackel)
sd = bpy.data.lights.new("rand", "SUN")
sd.energy = 0.7
sd.color = lin((126, 144, 175))
rand = bpy.data.objects.new("rand", sd)
sc.collection.objects.link(rand)
rand.rotation_euler = (math.radians(55), 0, math.radians(150))

# Angreifer = Kamera. Richtung vom Ghul zum Angreifer in der Welt (glTF-Achsen), Ghul schaut nach +z.
ABSTAND, AUGE, ZIEL = 1.9, 1.5, np.array([0.0, 0.42, 0.0])
RICHTUNG = {"vorn": np.array([0.0, 0.0, 1.0]), "seite": np.array([1.0, 0.0, 0.0]), "hinten": np.array([0.0, 0.0, -1.0])}


def kamera(rich):
    pos = RICHTUNG[rich] * ABSTAND + np.array([0, AUGE, 0])
    pb = Vector((pos[0], -pos[2], pos[1]))
    zb = Vector((ZIEL[0], -ZIEL[2], ZIEL[1]))
    cam.location = pb
    cam.rotation_euler = (zb - pb).to_track_quat("-Z", "Y").to_euler()
    fackel.location = pb + Vector((0, 0, 0.35))


def stelle(F_welt):
    for n, o in OBJ.items():
        o.matrix_world = C @ Matrix((F_welt[n]).tolist()) @ Ci


def rendern(pfad):
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)


def zustand(vname, tick, rich):
    w, wg = winkel(vname, tick)
    F = rahmen(w)
    W, gier = figur(vname, tick, RICHTUNG[rich])
    FW = welt_von_frame(F, W)
    blitz(max(0.0, 1 - tick / FLASH_TICKS) if tick >= 0 else 0.0)
    return FW, wg, gier, w


def modus_messung():
    """Zahlen je Tick: Gewicht, Drehung, tiefster Punkt (Boden y=0), Bildrandabstand der Kamera, groesste Auslenkung vom Rumpf."""
    aus = {}
    for vname in args.varianten.split(","):
        for rich in args.richtungen.split(","):
            kamera(rich)
            zeilen = []
            for t in TICKS:
                FW, wg, gier, w = zustand(vname, t, rich)
                pts = np.vstack([(FW[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3] for n in TEILE])
                zeilen.append({"tick": t, "gewicht": round(wg, 3), "drehung_grad": round(gier, 1),
                               "y_min": round(float(pts[:, 1].min()), 3), "y_max": round(float(pts[:, 1].max()), 3),
                               "x_halb": round(float(np.abs(pts[:, 0]).max()), 3),
                               "z_min": round(float(pts[:, 2].min()), 3), "z_max": round(float(pts[:, 2].max()), 3),
                               "winkel": {n: round(w[n], 1) for n in TEILE}})
            aus["%s/%s" % (vname, rich)] = zeilen
    with open(os.path.join(args.aus, "messung.json"), "w", encoding="utf-8") as f:
        json.dump(aus, f, indent=1)


def modus_bilder():
    for vname in args.varianten.split(","):
        for rich in args.richtungen.split(","):
            kamera(rich)
            ordner = os.path.join(args.aus, rich, vname)
            os.makedirs(ordner, exist_ok=True)
            for t in TICKS:
                FW, wg, gier, w = zustand(vname, t, rich)
                stelle(FW)
                rendern(os.path.join(ordner, "t%+03d.png" % t))


if args.modus == "messung":
    modus_messung()
else:
    modus_bilder()
