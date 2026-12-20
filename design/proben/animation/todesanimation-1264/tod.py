"""Todesanimationen Ghul (kriechend, Haltung h1) und Gorm (faellt nach vorn), Probestueck #1264 - nichts davon ist Spielcode.

Blender im Hintergrund (kein Fenster, kein Ton):
  blender -b --python tod.py -- --figur ghul|gorm --variante a|b --modus messung|skizze|film [--aus zwischen] [--ticks 0,10,20]

Rechnung wie im Spiel (Spiegel von Rig.cs: Teil-Rahmen = Drehung x Verschiebung(Drehpunkt - Drehpunkt der Eltern) x Rahmen der Eltern;
Drehpunkte aus den Knoten der .glb). Haltungen sind Schluesselbilder mit Verlauf; Tick 0 = Tick des toedlichen Treffers.
60 Ticks je Sekunde. Der Boden ist y = 0. Die Wurzel (Figur in der Welt) hat Ort, Neigung (pitch um x, roll um z, yaw um y) um einen
Drehpunkt (pvy, pvz) und eine Hoehe py; 'Auflage' hebt die Figur, wenn ihr tiefster Punkt unter dem Boden laege (Gewicht liegt auf).
"""
import argparse, json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, HIER)
ap = argparse.ArgumentParser()
ap.add_argument("--figur", default="ghul")
ap.add_argument("--variante", default="a")
ap.add_argument("--modus", default="messung")
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen"))
ap.add_argument("--ticks", default="")
ap.add_argument("--ansichten", default="spiel,seite")
ap.add_argument("--schritt", type=int, default=2)
ap.add_argument("--samples", type=int, default=6)
ap.add_argument("--glb", default="")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.aus = os.path.abspath(args.aus)
os.makedirs(args.aus, exist_ok=True)
GHUL = args.figur == "ghul"


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0, 0], [0, c, -s, 0], [0, s, c, 0], [0, 0, 0, 1]], float)


def ry(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, 0, s, 0], [0, 1, 0, 0], [-s, 0, c, 0], [0, 0, 0, 1]], float)


def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]], float)


def tr(v):
    m = np.eye(4)
    m[:3, 3] = v
    return m


# ------------------------------------------------------------------------------------------------------------------
# Modell und Rig
# ------------------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=args.glb or os.path.join(ROOT, "assets", "models", "ghoul.glb" if GHUL else "gorm.glb"))
OBJ = {o.name: o for o in sc.objects if o.type == "MESH"}
if not GHUL:
    for n in ("chain_link", "hook"):          # Kette und Haken gehoeren zum Sturmangriff, nicht zum Tod (hier ausgeblendet)
        OBJ[n].hide_render = True
        del OBJ[n]
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
Ci = C.inverted()
PIVOT = {n: np.array([o.location.x, o.location.z, -o.location.y], float) for n, o in OBJ.items()}
LOKAL = {n: np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices], float) for n, o in OBJ.items()}
for o in OBJ.values():
    o.rotation_mode = "QUATERNION"

if GHUL:
    import kriech_haltung as KH
    KH.setze_modell(PIVOT, LOKAL)
    TEILE = list(KH.TEILE)
    ELTERN = KH.ELTERN
    SEITE = {n: 0 for n in TEILE}
else:
    ELTERN = {"torso": None, "head": "torso", "jaw": "head", "upper_arm_px": "torso", "forearm_px": "upper_arm_px", "club": "forearm_px",
              "upper_arm_nx": "torso", "forearm_nx": "upper_arm_nx", "wrap_nx": "forearm_nx",
              "thigh_px": "torso", "shin_px": "thigh_px", "thigh_nx": "torso", "shin_nx": "thigh_nx"}
    SEITE = {n: (1 if n.endswith("_px") or n == "club" else -1 if n.endswith("_nx") or n == "wrap_nx" else 0) for n in ELTERN}
    TEILE = list(ELTERN)
    GELENK = {"club": "forearm_px", "wrap_nx": "forearm_nx"}       # Keule und Wickel folgen dem Unterarm (eigene Haltung = Null)


def rahmen(w, W):
    """Teil-Rahmen (Spaltenmatrizen). w: Teil -> (Heben, Gier/Spreizen, Rollen/Drehen) in Grad."""
    F = {}
    for n in TEILE:
        h, a, b = w.get(n, (0.0, 0.0, 0.0))
        if GHUL:
            t = rx(-h) @ ry(a) @ rz(b)            # wie kriech_haltung.rahmen
        else:
            t = ry(b) @ rz(a * SEITE[n]) @ rx(-h)  # wie gorm_sturm.rahmen: Drehen, Spreizen, Heben
        p = PIVOT[n]
        if ELTERN[n] is None:
            F[n] = W @ tr(p) @ t
        else:
            F[n] = F[ELTERN[n]] @ tr(p - PIVOT[ELTERN[n]]) @ t
    return F


def weltpunkte(F, n):
    return (F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3]


def kasten(n):
    p = LOKAL[n]
    mn, mx = p.min(0), p.max(0)
    mid = (mn + mx) / 2
    return mid - (mx - mn) * 0.4, mid + (mx - mn) * 0.4


KASTEN = {n: kasten(n) for n in ("torso", "head")}
ARME = ["upper_arm_px", "upper_arm_nx", "forearm_px", "forearm_nx"] + ([] if GHUL else ["club", "wrap_nx"])


def eindringen(F):
    worst, wo = 0.0, ""
    for arm in ARME:
        w = weltpunkte(F, arm)
        for k in ("torso", "head"):
            lo, hi = KASTEN[k]
            loc = (np.linalg.inv(F[k]) @ np.c_[w, np.ones(len(w))].T).T[:, :3]
            m = np.minimum(loc - lo, hi - loc).min(1).max()
            if m > worst:
                worst, wo = float(m), "%s->%s" % (arm, k)
    return worst, wo


# ------------------------------------------------------------------------------------------------------------------
# Schluesselbilder
# ------------------------------------------------------------------------------------------------------------------
EASE = {
    "io": lambda u: u * u * (3 - 2 * u),
    "aus": lambda u: 1 - (1 - u) ** 3,      # schneller Ruck, weich gebremst
    "ein": lambda u: u ** 2.2,              # Schwerkraft: langsam anfangen, beschleunigen
    "lin": lambda u: u,
    "aus2": lambda u: 1 - (1 - u) ** 2,
}
ROOTK = ["px", "py", "pz", "pitch", "roll", "yaw", "pvy", "pvz"]


def kanaele(winkel, wurzel):
    c = {}
    for n, v in winkel.items():
        for i in range(3):
            c["w.%s.%d" % (n, i)] = float(v[i])
    for k, v in wurzel.items():
        c["r." + k] = float(v)
    return c


def schluessel(start_w, start_r, keys):
    """keys: [(tick, verlauf, {teil: (a,b,c)}, {wurzel: wert}, name)]. Liefert Liste von Kanaldicts je Tick 0..letzter."""
    cur = kanaele(start_w, start_r)
    pts = [(0, "lin", dict(cur), "Start")]
    for t, ease, w, r, name in keys:
        for n, v in w.items():
            for i in range(3):
                cur["w.%s.%d" % (n, i)] = float(v[i])
        for k, v in r.items():
            cur["r." + k] = float(v)
        pts.append((t, ease, dict(cur), name))
    out = []
    for t in range(pts[-1][0] + 1):
        for i in range(1, len(pts)):
            if t <= pts[i][0]:
                a, b = pts[i - 1], pts[i]
                u = 0.0 if b[0] == a[0] else (t - a[0]) / (b[0] - a[0])
                e = EASE[b[1]](u)
                out.append({k: a[2].get(k, 0.0) + (b[2][k] - a[2].get(k, 0.0)) * e for k in b[2]})
                break
    return out, [(p[0], p[3]) for p in pts]


def zustand(ch):
    w = {}
    for n in TEILE:
        w[n] = tuple(ch.get("w.%s.%d" % (n, i), 0.0) for i in range(3))
    if not GHUL:                               # Keule und Wickel haengen am Unterarm, Eigenwinkel 0
        pass
    r = {k: ch.get("r." + k, 0.0) for k in ROOTK}
    pv = np.array([0.0, r["pvy"], r["pvz"]])
    W = tr([r["px"], r["py"], r["pz"]]) @ tr(pv) @ ry(r["yaw"]) @ rx(r["pitch"]) @ rz(r["roll"]) @ tr(-pv)
    F = rahmen(w, W)
    ymin = min(float(weltpunkte(F, n)[:, 1].min()) for n in TEILE)
    stuetz = max(0.0, -ymin)
    if stuetz > 0:
        W = tr([0, stuetz, 0]) @ W
        F = rahmen(w, W)
    return F, ymin, stuetz, w, r


# ------------------------------------------------------------------------------------------------------------------
# Entwuerfe
# ------------------------------------------------------------------------------------------------------------------
import entwuerfe as EN
if GHUL:
    ST_W, ST_R = EN.ghul_start(KH)
    KEYS = EN.GHUL[args.variante]
else:
    ST_W, ST_R = EN.gorm_start()
    KEYS = EN.GORM[args.variante]
BAHN, PHASEN = schluessel(ST_W, ST_R, KEYS)
LIEGEN_AB = PHASEN[-1][0]
HALTEN = 40                                  # Liegenbleiben im Clip, damit man sieht, dass nichts mehr rutscht
BAHN = BAHN + [dict(BAHN[-1]) for _ in range(HALTEN)]
PHASEN = PHASEN + [(LIEGEN_AB + HALTEN, "Liegen")]


def messen():
    zeilen = []
    for t, ch in enumerate(BAHN):
        F, ymin, stuetz, w, r = zustand(ch)
        pts = np.vstack([weltpunkte(F, n) for n in TEILE])
        d, wo = eindringen(F)
        zeilen.append(dict(tick=t, y_roh_min=round(ymin, 3), auflage=round(stuetz, 3), y_min=round(float(pts[:, 1].min()), 3),
                           y_max=round(float(pts[:, 1].max()), 3), z_min=round(float(pts[:, 2].min()), 3), z_max=round(float(pts[:, 2].max()), 3),
                           x_halb=round(float(np.abs(pts[:, 0]).max()), 3), eindringen=round(d, 3), wo=wo,
                           wurzel_y=round(float(F["torso"][1, 3] - PIVOT["torso"][1]), 3),
                           kopf_y=round(float(F["head"][1, 3]), 3)))
    return zeilen


def bericht(zeilen):
    ymin = min(z["y_min"] for z in zeilen)
    auf = max(z["auflage"] for z in zeilen)
    letzte = zeilen[-1]
    e0 = zeilen[0]["eindringen"]
    emax = max(zeilen, key=lambda z: z["eindringen"])
    print("figur=%s variante=%s ticks=%d" % (args.figur, args.variante, len(zeilen)))
    print("y_min ueber alle Ticks nach Auflage: %.3f (muss >= 0 sein)" % ymin)
    print("groesste Auflage (Boden haette durchstochen): %.3f m bei Tick %d" % (auf, max(zeilen, key=lambda z: z["auflage"])["tick"]))
    print("letzter Tick: y_min %.3f, y_roh_min %.3f, Auflage %.3f, Kopf y %.2f, z %.2f..%.2f, x_halb %.2f" % (
        letzte["y_min"], letzte["y_roh_min"], letzte["auflage"], letzte["kopf_y"], letzte["z_min"], letzte["z_max"], letzte["x_halb"]))
    print("Eindringen Arme/Keule in Rumpf/Kopf: Start %.3f, groesstes %.3f bei Tick %d (%s)" % (e0, emax["eindringen"], emax["tick"], emax["wo"]))


# ------------------------------------------------------------------------------------------------------------------
# Szene
# ------------------------------------------------------------------------------------------------------------------
def lin(rgb255):
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


def szene_bauen():
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    try:
        sc.eevee.taa_render_samples = args.samples
    except AttributeError:
        pass
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGB"
    for o in OBJ.values():
        for m in o.data.materials:
            if m and m.use_nodes:
                for nd in m.node_tree.nodes:
                    if nd.type == "TEX_IMAGE":
                        nd.interpolation = "Closest"
                    if nd.type == "BSDF_PRINCIPLED":
                        nd.inputs["Roughness"].default_value = 1.0
                        for nm in ("Specular IOR Level", "Specular"):
                            if nm in nd.inputs:
                                nd.inputs[nm].default_value = 0.0
    world = bpy.data.worlds.new("w")
    sc.world = world
    world.use_nodes = True
    bgn = world.node_tree.nodes["Background"]
    bgn.inputs[0].default_value = (*lin((30, 26, 38)), 1)
    bgn.inputs[1].default_value = 1.0
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, -0.1))
    bpy.context.object.scale = (40, 40, 0.2)
    bm = bpy.data.materials.new("boden")
    bm.use_nodes = True
    nt = bm.node_tree
    chk = nt.nodes.new("ShaderNodeTexChecker")
    chk.inputs["Scale"].default_value = 20.0
    chk.inputs["Color1"].default_value = (*lin((70, 62, 74)), 1)
    chk.inputs["Color2"].default_value = (*lin((48, 42, 54)), 1)
    nt.links.new(chk.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    bpy.context.object.data.materials.append(bm)


szene_bauen()
cd = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
cd.sensor_fit = "VERTICAL"
cd.sensor_height = 24
cd.clip_start, cd.clip_end = 0.05, 80
ld = bpy.data.lights.new("fackel", "POINT")
ld.energy = 2500 if not GHUL else 700
ld.color = lin((236, 196, 120))
ld.shadow_soft_size = 0.3
fackel = bpy.data.objects.new("fackel", ld)
sc.collection.objects.link(fackel)
sd = bpy.data.lights.new("rand", "SUN")
sd.energy = 2.5
sd.color = lin((126, 144, 175))
rand = bpy.data.objects.new("rand", sd)
sc.collection.objects.link(rand)
rand.rotation_euler = (math.radians(55), 0, math.radians(150))
sd2 = bpy.data.lights.new("fuell", "SUN")
sd2.energy = 3.0
sd2.color = lin((200, 170, 120))
fuell = bpy.data.objects.new("fuell", sd2)
sc.collection.objects.link(fuell)
fuell.rotation_euler = (math.radians(50), 0, math.radians(-25))

D_SPIEL = 3.2 if GHUL else 7.0       # Abstand des Spielers (Augenhoehe 1,6 m) vor der Figur


def kamera(an):
    if an == "spiel":
        cd.type = "PERSP"
        cd.lens = 12 / math.tan(math.radians(35))      # 70 Grad senkrecht wie CameraFrame.FieldOfViewDegrees
        sc.render.resolution_x, sc.render.resolution_y = 640, 360
        z0 = 0.0 if GHUL else 0.8
        cam.location = (0, -(D_SPIEL + z0), 1.6)
        cam.rotation_euler = (math.pi / 2, 0, 0)
        fackel.location = (0.3, -(D_SPIEL + z0) + 0.2, 1.9)
    else:
        cd.type = "ORTHO"
        cd.ortho_scale = 1.7 if GHUL else 5.2
        sc.render.resolution_x, sc.render.resolution_y = (640, 360) if GHUL else (640, 360)
        zc = 0.25 if GHUL else 1.3
        cam.location = (-20, -zc, (0.45 if GHUL else 1.4))
        cam.rotation_euler = (math.pi / 2, 0, -math.pi / 2)
        fackel.location = (-3, -zc - 2.0, 3.0)
    sc.render.resolution_percentage = 100


def stelle(F):
    for n, o in OBJ.items():
        o.matrix_world = C @ Matrix(F[n].tolist()) @ Ci


def balken(pfad, t):
    """Zeitleiste unten im Bild (ohne Schrift): Fuellung = Tick, helle Marken = Phasengrenzen."""
    img = bpy.data.images.load(pfad)
    h, w = img.size[1], img.size[0]
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    n = len(BAHN) - 1
    bar = 5
    px[:bar, :, :3] = 0.06
    fill = int(w * t / n)
    px[:bar, :fill, :3] = (0.78, 0.62, 0.25)
    for tp, _ in PHASEN[1:]:
        x = min(w - 2, int(w * tp / n))
        px[:bar + 3, x:x + 2, :3] = (0.95, 0.95, 0.95)
    out = bpy.data.images.new("o", w, h, alpha=False)
    out.pixels = px.ravel()
    out.filepath_raw = pfad
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)


def rendern(pfad, t=None):
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)
    if t is not None:
        balken(pfad, t)


if args.modus == "messung":
    z = messen()
    json.dump(dict(phasen=PHASEN, ticks=z), open(os.path.join(args.aus, "messung_%s_%s.json" % (args.figur, args.variante)), "w", encoding="utf-8"), indent=0)
    bericht(z)
else:
    if args.ticks:
        ticks = [int(x) for x in args.ticks.split(",")]
    else:
        ticks = list(range(0, len(BAHN), args.schritt))
        if ticks[-1] != len(BAHN) - 1:
            ticks.append(len(BAHN) - 1)
    for an in args.ansichten.split(","):
        kamera(an)
        o = os.path.join(args.aus, "%s_%s_%s" % (args.figur, args.variante, an))
        os.makedirs(o, exist_ok=True)
        for t in ticks:
            F, *_ = zustand(BAHN[t])
            stelle(F)
            rendern(os.path.join(o, "t%04d.png" % t), t if args.modus == "film" else None)
