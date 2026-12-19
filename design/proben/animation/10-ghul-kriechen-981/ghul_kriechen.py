"""Ghul: Kriechbewegung heute gegen ueberholte Fassungen (Probestueck #981), nichts davon ist Spielcode.

Blender im Hintergrund (kein Fenster, kein Ton):
  blender -b --python ghul_kriechen.py -- --modus bilder|messung|stand [--aus zwischen] [--ansichten seite_folgt,...]
                                          [--varianten heute,a,e,h1,h2] [--ticks 0:149] [--breite 300 --hoehe 260]

Rig und Rechnung sind ein Spiegel von Rig.cs und GhoulPose.cs (Haltung = Heben um x, Rig.Lift(d) = RotX(-d)); die neuen
Fassungen nutzen zusaetzlich Rollen/Gieren von Rumpf und Kopf (im Spiel: statt Lift eine volle Matrix je Teil, siehe README).
Die Drehpunkte stehen nicht im Skript, sie kommen aus assets/models/ghoul.glb (Knoten-Verschiebung).
Zeit: 60 Ticks je Sekunde. Ablauf des Clips (Ticks): 0..29 Lauern, ab 30 Kriechen mit 5 m/s (balance.json ghoul.speed),
ab 120 Stand + Ankuendigung (WindUp 0..1 in 30 Ticks = windUpTime 0,5 s), bis 149.
"""
import argparse, json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen"))
ap.add_argument("--modus", default="messung")
ap.add_argument("--ansichten", default="seite_folgt,seite_fest,vorn,spieler")
ap.add_argument("--varianten", default="heute,a,e,h1,h2")
ap.add_argument("--ticks", default="0:150")
ap.add_argument("--schritt", type=int, default=1)
ap.add_argument("--breite", type=int, default=300)
ap.add_argument("--hoehe", type=int, default=260)
ap.add_argument("--samples", type=int, default=6)
ap.add_argument("--spur", type=int, default=1)
ap.add_argument("--glb", default=os.path.join(ROOT, "assets", "models", "ghoul.glb"))
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.aus = os.path.abspath(args.aus)
os.makedirs(args.aus, exist_ok=True)
T0, T1 = (int(x) for x in args.ticks.split(":"))
TICKS = list(range(T0, T1 + 1, args.schritt))

import kriech_haltung as KH   # Bewegungsentwurf: Haltung je Variante und Tick (reine Rechnung, ohne Blender)

TEILE = KH.TEILE
ELTERN = KH.ELTERN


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
KH.setze_modell(PIVOT, LOKAL)


def rahmen(w, W):
    """Rahmen je Teil (Teil-Ecke relativ zum Drehpunkt -> Welt). w[n] = (heben, gieren, rollen) in Grad. Wie Rig.Pose."""
    F = {}
    for n in TEILE:
        h, g, r = w[n]
        t = rx(-h) @ ry(g) @ rz(r)
        p = PIVOT[n]
        if ELTERN[n] is None:
            F[n] = W @ tr(p) @ t
        else:
            F[n] = F[ELTERN[n]] @ tr(p - PIVOT[ELTERN[n]]) @ t
    return F


def punkte(F):
    return {n: (F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3] for n in TEILE}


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


def lin(rgb255):
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


# Augen: zwei kleine rote Quader, nur in der Ankuendigung (wie ShadedBox.DrawGlowing im Spiel)
AUGEN = []
rot = bpy.data.materials.new("augen")
rot.use_nodes = True
rb = next(n for n in rot.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
rb.inputs["Base Color"].default_value = (*lin((225, 58, 48)), 1)
rb.inputs["Emission Color"].default_value = (*lin((225, 58, 48)), 1)
rb.inputs["Emission Strength"].default_value = 6.0
for vz in (-1, 1):
    bpy.ops.mesh.primitive_cube_add(size=1)
    a = bpy.context.object
    a.scale = (0.024 / 2, 0.018 / 2, 0.012 / 2)
    a.data.materials.append(rot)
    a.hide_render = True
    AUGEN.append((vz, a))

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

# Boden: Raster in 0,25-m-Feldern, jede Linie sichtbar, damit man Rutschen der Haende und Fuesse sieht
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
boden = bpy.context.object
bm = bpy.data.materials.new("boden")
bm.use_nodes = True
nt = bm.node_tree
chk = nt.nodes.new("ShaderNodeTexChecker")
chk.inputs["Scale"].default_value = 4.0     # Felder von 0,25 m
chk.inputs["Color1"].default_value = (*lin((60, 54, 66)), 1)
chk.inputs["Color2"].default_value = (*lin((38, 33, 42)), 1)
coord = nt.nodes.new("ShaderNodeTexCoord")
mp = nt.nodes.new("ShaderNodeMapping")
nt.links.new(coord.outputs["Object"], mp.inputs["Vector"])
nt.links.new(mp.outputs["Vector"], chk.inputs["Vector"])
nt.links.new(chk.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
boden.data.materials.append(bm)
# Meterlinien (hellere Streifen quer zur Laufrichtung) als duenne Quader
BAND = bpy.data.materials.new("band")
BAND.use_nodes = True
bb = next(n for n in BAND.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
bb.inputs["Base Color"].default_value = (*lin((120, 100, 80)), 1)
bb.inputs["Roughness"].default_value = 1.0
BANDE = []
for k in range(-4, 40):
    bpy.ops.mesh.primitive_cube_add(size=1)
    q = bpy.context.object
    q.scale = (6.0, 0.012, 0.0015)           # quer zur Laufrichtung (Blender y = -glTF z)
    q.location = (0, -k * 0.5, 0.002)
    q.data.materials.append(BAND)
    BANDE.append(q)

cd = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam
cd.sensor_fit = "VERTICAL"
cd.sensor_height = 24
cd.lens = 12 / math.tan(math.radians(26))     # senkrechter Blickwinkel 52 Grad
cd.clip_start, cd.clip_end = 0.05, 60

ld = bpy.data.lights.new("fackel", "POINT")
ld.energy = 300
ld.color = lin((236, 196, 120))
ld.shadow_soft_size = 0.25
fackel = bpy.data.objects.new("fackel", ld)
sc.collection.objects.link(fackel)
sd = bpy.data.lights.new("rand", "SUN")
sd.energy = 0.9
sd.color = lin((126, 144, 175))
rand = bpy.data.objects.new("rand", sd)
sc.collection.objects.link(rand)
rand.rotation_euler = (math.radians(55), 0, math.radians(150))

SPUR_OBJ = []
SPUR_MAT = bpy.data.materials.new("spur")
SPUR_MAT.use_nodes = True
sb = next(n for n in SPUR_MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
sb.inputs["Base Color"].default_value = (*lin((240, 200, 60)), 1)
sb.inputs["Emission Color"].default_value = (*lin((240, 200, 60)), 1)
sb.inputs["Emission Strength"].default_value = 2.0


def spur_loeschen():
    for o in SPUR_OBJ:
        bpy.data.objects.remove(o, do_unlink=True)
    SPUR_OBJ.clear()


def spur_setzen(punkte_welt):
    """Gelbe Marken dort, wo ein Auflagepunkt (Hand, Knie, Schienbein) den Boden beruehrt: Rutschen zeigt sich als Strich."""
    for p in punkte_welt:
        bpy.ops.mesh.primitive_cube_add(size=1)
        q = bpy.context.object
        q.scale = (0.012, 0.012, 0.002)
        q.location = (p[0], -p[2], 0.004)
        q.data.materials.append(SPUR_MAT)
        SPUR_OBJ.append(q)


# ------------------------------------------------------------------------------------------------------------------
# Ansichten. Kamera als Funktion der Zeit: Rueckgabe (Kamera, Ziel, Brennweite-Faktor) in glTF-Achsen
# ------------------------------------------------------------------------------------------------------------------
def kamera_setzen(pos, ziel, blick=52.0):
    pb = Vector((pos[0], -pos[2], pos[1]))
    zb = Vector((ziel[0], -ziel[2], ziel[1]))
    cam.location = pb
    cam.rotation_euler = (zb - pb).to_track_quat("-Z", "Y").to_euler()
    cd.lens = 12 / math.tan(math.radians(blick / 2))
    fackel.location = pb + Vector((0.3, 0.0, 0.5))


def ansicht(name, z_fig, tick):
    """z_fig: Weg der Figur (m). Rueckgabe: Kamera und Ziel."""
    if name == "seite_folgt":                    # Seitenansicht, Kamera fahren mit; Raster zieht vorbei
        return np.array([1.75, 0.42, z_fig + 0.15]), np.array([0, 0.33, z_fig + 0.12]), 50.0
    if name == "seite_fest":                     # Seitenansicht, Kamera steht: die Figur laeuft durchs Bild
        return np.array([4.0, 0.7, 2.0]), np.array([0, 0.35, 2.0]), 66.0
    if name == "vorn":                           # von vorn auf 1,9 m Abstand, Augenhoehe 1,5 m, Kamera weicht mit zurueck
        return np.array([0.0, 1.5, z_fig + 1.9]), np.array([0, 0.42, z_fig]), 52.0
    if name == "spieler":                        # Spielersicht: Auge 1,5 m, Ghul laeuft schraeg von 5 m heran
        return np.array([0.0, 1.5, 0.0]), np.array([0.6, 0.1, 3.8]), 62.0
    raise ValueError(name)


def figur_matrix(name, z_fig):
    """Platz der Figur in der Welt je Ansicht. 'spieler': Ghul kommt von (x=2.0, z=5) auf den Spieler zu (Blick zum Spieler)."""
    if name == "spieler":
        return None
    return tr([0, 0, z_fig])


def stelle(F_welt):
    for n, o in OBJ.items():
        o.matrix_world = C @ Matrix((F_welt[n]).tolist()) @ Ci


def rendern(pfad):
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)


def modus_stand():
    """Ein Bild je Variante und Ansicht (Tick 'ticks' = erster) zum schnellen Ansehen."""
    t = TICKS[0]
    for vname in args.varianten.split(","):
        for an in args.ansichten.split(","):
            zustand_zeichnen(vname, an, t, os.path.join(args.aus, "stand_%s_%s.png" % (an, vname)))


def zustand_zeichnen(vname, an, t, pfad):
    s = KH.lauf(vname, t)
    z = s["z"]
    if an == "spieler":
        start = np.array([2.2, 0.0, 8.7])
        d = -start * np.array([1, 0, 1])
        d /= np.linalg.norm(d)
        pos = start + d * z
        W = tr(pos) @ ry(math.degrees(math.atan2(d[0], d[2])))
    else:
        W = tr([0, 0, z])
    kp, kz, blick = ansicht(an, z, t)
    F = rahmen(s["winkel"], W @ s["figur"])
    stelle(F)
    for vz, a in AUGEN:
        a.hide_render = s["augen"] is None
        if s["augen"] is not None:
            rot_rgb = lin(s["augen"])
            rb.inputs["Base Color"].default_value = (*rot_rgb, 1)
            rb.inputs["Emission Color"].default_value = (*rot_rgb, 1)
            M = F["head"] @ tr(-PIVOT["head"]) @ KH.augen_matrix(vz)
            a.matrix_world = C @ Matrix(M.tolist()) @ Ci
            a.scale = (0.024, 0.012, 0.018)
    kamera_setzen(kp, kz, blick)
    rendern(pfad)
    return F


def modus_bilder():
    for an in args.ansichten.split(","):
        for vname in args.varianten.split(","):
            ordner = os.path.join(args.aus, an, vname)
            os.makedirs(ordner, exist_ok=True)
            spur_loeschen()
            for t in TICKS:
                s = KH.lauf(vname, t)
                zustand_zeichnen(vname, an, t, os.path.join(ordner, "t%03d.png" % t))
                if args.spur:
                    pass


def modus_messung():
    """Messwerte je Variante: Rutschweg aufgesetzter Haende/Fuesse je Zyklus, tiefster Punkt, Ausdehnung, Sprung je Tick, WindUp-Gleichheit."""
    erg = {}
    ref_end = KH.lauf("heute", 150)
    for vname in args.varianten.split(","):
        pts_prev = None
        slip = {k: 0.0 for k in ("forearm_nx", "forearm_px", "shin_nx", "shin_px")}
        slip_fest = {k: 0.0 for k in slip}
        kont = {k: 0 for k in slip}
        ymin, ymin_t, ymin_n = 9.0, -1, ''
        ext = {"x": 0.0, "r": 0.0, "zv": -9.0, "zh": 9.0, "y": 0.0}
        sprung = {}
        prev_w = None
        r2 = {"huefte": [], "knie": [], "schulter": [], "kopf": [], "aussen": [], "aussen_y": 0.0, "aussen_n": 0, "ruecken": []}
        for t in range(0, 151):
            s = KH.lauf(vname, t)
            z = s["z"]
            W = tr([0, 0, z]) @ s["figur"] if False else tr([0, 0, z]) @ s["figur"]
            F = rahmen(s["winkel"], W)
            cont = {}
            for n in slip:
                pt = (KH.hand_welt(F, n[-2:]) if n.startswith("forearm") else KH.toe_welt(F, n[-2:]))
                cont[n] = pt[[0, 2]] if pt[1] < 0.03 else None
                cont[n + "_fest"] = pt[[0, 2]] if pt[1] < 0.012 else None
            if pts_prev is not None and 30 <= t < 120:
                for n in slip:
                    if cont[n] is not None and pts_prev[n] is not None:
                        slip[n] += float(np.linalg.norm(cont[n] - pts_prev[n]))
                        kont[n] += 1
                    if cont[n + "_fest"] is not None and pts_prev[n + "_fest"] is not None:
                        slip_fest[n] += float(np.linalg.norm(cont[n + "_fest"] - pts_prev[n + "_fest"]))
            pts_prev = cont
            allp = np.vstack([(F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3] for n in TEILE])
            m = float(allp[:, 1].min())
            if m < ymin:
                ymin, ymin_t = m, t
                ymin_n = min(TEILE, key=lambda n: float((F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, 1].min()))
            rel = allp - np.array([0, 0, z])
            if 30 <= t < 120:
                ext["x"] = max(ext["x"], float(np.abs(rel[:, 0]).max()))
                ext["r"] = max(ext["r"], float(np.linalg.norm(rel[:, [0, 2]], axis=1).max()))
                ext["zv"] = max(ext["zv"], float(rel[:, 2].max()))
                ext["zh"] = min(ext["zh"], float(rel[:, 2].min()))
                ext["y"] = max(ext["y"], float(allp[:, 1].max()))
            if 30 <= t < 120:
                r2["huefte"].append(float((F["thigh_px"] @ np.r_[0, 0, 0, 1.0])[1]))
                r2["knie"].append(float(min((F["shin_" + q] @ np.r_[0, 0, 0, 1.0])[1] for q in ("nx", "px"))))
                r2["schulter"].append(float((F["upper_arm_px"] @ np.r_[0, 0, 0, 1.0])[1]))
                r2["kopf"].append(float(max((F["head"] @ np.c_[LOKAL["head"], np.ones(len(LOKAL["head"]))].T).T[:, 1])))
                r2["ruecken"].append(float((F["torso"] @ np.c_[LOKAL["torso"], np.ones(len(LOKAL["torso"]))].T).T[:, 1].max()))
                py, px_, pz = rel[:, 1], rel[:, 0], rel[:, 2]
                im_t = (np.hypot(px_, pz - 0.05) <= 0.42) & (py <= 0.78)
                im_k = (np.hypot(px_, pz - 0.33) <= 0.11) & (py >= 0.69) & (py <= 0.95)
                im_h = (np.hypot(px_, pz - 0.01) <= 0.22) & (py >= 0.78) & (py <= 0.94)
                aus = ~(im_t | im_k | im_h)
                r2["aussen"].append(float(aus.mean()))
                if aus.any():
                    r2["aussen_y"] = max(r2["aussen_y"], float(py[aus].max()))
            if prev_w is not None:
                for n in TEILE:
                    d = max(abs(a - b) for a, b in zip(s["winkel"][n], prev_w[n]))
                    sprung[n] = max(sprung.get(n, 0.0), d)
            prev_w = {n: list(v) for n, v in s["winkel"].items()}
        dwn = {n: max(abs(a - b) for a, b in zip(KH.lauf(vname, 150)["winkel"][n], ref_end["winkel"][n])) for n in TEILE}
        dw = max(dwn.values())
        print(vname, "windup1 je Teil", {n: round(v, 2) for n, v in dwn.items() if v > 0.01})
        dm = max(float(np.abs(KH.lauf(vname, 150)["figur"] - ref_end["figur"]).max()), 0.0)
        C = KH.ENTWUERFE[vname].C if vname in KH.ENTWUERFE else 60.0 / (5.0 * 0.9)
        n_zyk = 90.0 / C
        erg[vname] = {"zyklus_ticks": C, "zyklen_im_kriechen": n_zyk, "rutsch_je_zyklus_cm": {k: 100.0 * v / n_zyk for k, v in slip.items()},
                      "rutsch_fest_je_zyklus_cm": {k: 100.0 * v / n_zyk for k, v in slip_fest.items()}, "rutsch_m_gesamt": slip, "kontakt_ticks": kont, "tiefster_punkt_m": ymin, "tiefster_tick": ymin_t, "tiefster_teil": ymin_n,
                      "ausdehnung_kriechen": ext, "max_sprung_grad_je_tick": sprung, "windup1_abweichung_grad": dw, "windup1_abweichung_figur": dm,
                      "huefte_m": [min(r2["huefte"]), sum(r2["huefte"]) / len(r2["huefte"]), max(r2["huefte"])],
                      "knie_tiefster_m": [min(r2["knie"]), sum(r2["knie"]) / len(r2["knie"]), max(r2["knie"])],
                      "schulter_m": [min(r2["schulter"]), sum(r2["schulter"]) / len(r2["schulter"]), max(r2["schulter"])],
                      "kopfspitze_m": [min(r2["kopf"]), sum(r2["kopf"]) / len(r2["kopf"]), max(r2["kopf"])],
                      "ruecken_max_m": [min(r2["ruecken"]), max(r2["ruecken"])], "ausserhalb_trefferzylinder": [sum(r2["aussen"]) / len(r2["aussen"]), max(r2["aussen"]), r2["aussen_y"]]}
    ruhe = KH.lauf("heute", 0)
    Fr = rahmen(ruhe["winkel"], tr([0, 0, 0]))
    erg["ruhe_tiefster_punkt_m"] = float(min(((Fr[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, 1].min()) for n in TEILE))
    with open(os.path.join(args.aus, "messung.json"), "w", encoding="utf-8") as f:
        json.dump(erg, f, indent=1)
    with open(os.path.join(args.aus, "zahlen.txt"), "w", encoding="utf-8") as f:
        f.write("Ruhehaltung tiefster Punkt: %.3f m\n" % erg["ruhe_tiefster_punkt_m"])
        for v, r in erg.items():
            if not isinstance(r, dict):
                continue
            f.write("\n== %s: Zyklus %.1f Ticks, %.2f Zyklen im Kriechen (90 Ticks)\n" % (v, r["zyklus_ticks"], r["zyklen_im_kriechen"]))
            f.write("  Rutsch je Zyklus (cm): " + ", ".join("%s %.0f" % (k, x) for k, x in r["rutsch_je_zyklus_cm"].items()) + "\n")
            f.write("  Rutsch je Zyklus nur bei Hoehe < 1,2 cm (cm): " + ", ".join("%s %.0f" % (k, x) for k, x in r["rutsch_fest_je_zyklus_cm"].items()) + "\n")
            f.write("  Kontakt (Ticks von 90): " + ", ".join("%s %d" % (k, x) for k, x in r["kontakt_ticks"].items()) + "\n")
            f.write("  tiefster Punkt %.3f m (Tick %d, %s)\n" % (r["tiefster_punkt_m"], r["tiefster_tick"], r["tiefster_teil"]))
            e = r["ausdehnung_kriechen"]
            f.write("  Ausdehnung im Kriechen: Breite +-%.2f m, vorn %.2f, hinten %.2f, groesster Abstand %.2f m, Hoehe %.2f m\n" % (e["x"], e["zv"], e["zh"], e["r"], e["y"]))
            f.write("  groesster Sprung je Tick (Grad): " + ", ".join("%s %.0f" % (k, x) for k, x in r["max_sprung_grad_je_tick"].items()) + "\n")
            f.write("  Hueftgelenk Hoehe (min/mittel/max): %.2f / %.2f / %.2f m; tiefstes Knie %.2f / %.2f / %.2f m; Schulter %.2f / %.2f / %.2f m; Kopfspitze %.2f / %.2f / %.2f m\n" % (tuple(r["huefte_m"]) + tuple(r["knie_tiefster_m"]) + tuple(r["schulter_m"]) + tuple(r["kopfspitze_m"])))
            f.write("  Rumpf hoechster Punkt (Ruecken): %.2f bis %.2f m (Rumpfzylinder des Treffers reicht bis 0,78, Buckel bis 0,94)\n" % tuple(r["ruecken_max_m"]))
            f.write("  Eckpunkte ausserhalb der Trefferzylinder (Rumpf, Kopf, Buckel): im Mittel %.1f %%, am schlimmsten %.1f %%, hoechster Punkt dort %.2f m\n" % (100 * r["ausserhalb_trefferzylinder"][0], 100 * r["ausserhalb_trefferzylinder"][1], r["ausserhalb_trefferzylinder"][2]))
            f.write("  WindUp 1: Abweichung von heute %.3f Grad, Figur %.3f\n" % (r["windup1_abweichung_grad"], r["windup1_abweichung_figur"]))
    print(open(os.path.join(args.aus, "zahlen.txt"), encoding="utf-8").read())


modus = {"stand": modus_stand, "bilder": modus_bilder, "messung": modus_messung}.get(args.modus)
if modus:
    modus()
