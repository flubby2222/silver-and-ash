"""Gorm: Einleitung von Phase 2 (Aufbaeumen, Bruellen, Sturm-Ausgangshaltung) - Probestueck #1230.

Blender im Hintergrund (nichts Sichtbares, nichts Hoerbares):
  blender -b --python gorm_bruellen.py -- --aus zwischen [--varianten A,B] [--nur-messung]

Baut die Rig-Rechnung des Spiels nach (GormPose/Rig: Turn = Lift * RotZ(Spread*Seite) * RotY(Turn), Rahmen =
Turn * Verschiebung(Drehpunkt - Eltern-Drehpunkt) * Eltern-Rahmen, Zeilenvektoren) und stellt die Teile von
assets/models/gorm.glb damit. Haltungen sind (Lift, Spread, Turn) in Grad je Gelenk. Neu gegenueber dem Spiel ist
nur 'Absenkung' (Wurzelhoehe der Hueften): beim Ducken muss der Koerper sinken, sonst schweben die Fuesse.
Die Zeiten (Abschnitte, Ticks, Verlauf) stehen in VARIANTEN und sind die Vorschlaege fuer balance.json.
"""
import argparse, json, math, os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--aus", default=os.path.join(HIER, "zwischen"))
ap.add_argument("--varianten", default="A,B")
ap.add_argument("--nur-messung", action="store_true")
ap.add_argument("--ticks", default="", help="statt der Schluesselbilder diese Ticks rendern")
ap.add_argument("--ansichten", default="n4,f12,seite")
ap.add_argument("--phase2", action="store_true", help="Phase-2-Koerpertextur statt der im glb eingebetteten")
ap.add_argument("--samples", type=int, default=24)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
args.aus = os.path.abspath(args.aus)
os.makedirs(args.aus, exist_ok=True)

# ------------------------------------------------------------------------------------------------------------------
# Rig (Spiegel von Rig.cs / GormPose.cs; glTF-Achsen: x seitlich, y oben, z vorn)
# ------------------------------------------------------------------------------------------------------------------
PIVOT = {
    "torso": (0, 1.15, 0), "head": (0, 2.5, 0.42), "jaw": (0, 2.7, 0.58),
    "upper_arm_px": (0.86, 2.3, 0.26), "upper_arm_nx": (-0.86, 2.22, 0.26),
    "forearm_px": (1.04, 1.46, 0.42), "forearm_nx": (-1.04, 1.38, 0.42), "wrap_nx": (-1.04, 1.38, 0.42),
    "club": (1.0, 0.56, 0.58),
    "thigh_px": (0.36, 1.12, 0), "thigh_nx": (-0.36, 1.12, 0), "shin_px": (0.44, 0.6, 0.12), "shin_nx": (-0.44, 0.6, 0.12),
}
# Teil: (Gelenk, Eltern, Seite)
TEILE = {
    "torso": ("torso", None, 0), "head": ("head", "torso", 0), "jaw": ("jaw", "head", 0),
    "upper_arm_px": ("uaP", "torso", 1), "forearm_px": ("faP", "upper_arm_px", 1), "club": ("club", "forearm_px", 0),
    "upper_arm_nx": ("uaN", "torso", -1), "forearm_nx": ("faN", "upper_arm_nx", -1), "wrap_nx": ("wrap", "forearm_nx", -1),
    "thigh_px": ("thP", "torso", 1), "shin_px": ("shP", "thigh_px", 1),
    "thigh_nx": ("thN", "torso", -1), "shin_nx": ("shN", "thigh_nx", -1),
}
GELENKE = ["torso", "head", "jaw", "uaP", "uaN", "faP", "faN", "thP", "thN", "shP", "shN"]
FAUST = np.array([0, -0.88, 0.06])      # GormPose.Fist, im Rahmen von forearm_nx
MAUL = np.array([0, 0.15, 0.40])        # Maulmitte, im Rahmen von head (Ursprung des Bruell-Effekts)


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


def rahmen(pose, absenkung=0.0):
    """Spaltenmatrizen (v' = F v); Teil-Eckpunkte liegen relativ zum Drehpunkt."""
    F = {}
    for name in TEILE:
        j, eltern, seite = TEILE[name]
        lift, spread, turn = pose.get(j, (0, 0, 0))
        T = rx(-lift) if False else np.eye(4)
        # Rig.Lift(d) = RotX(-d); Zeilen Lift*RotZ*RotY  ==  Spalten RotY @ RotZ @ Lift
        t = ry(turn) @ rz(spread * seite) @ rx(-lift)
        if j == "head":
            t = t @ ry(pose.get("_kopfnach", 0.0))      # Astra: Maske nach der Neigung zurueckdrehen (um die Kopf-Hochachse)
        p = np.array(PIVOT[name], float)
        if eltern is None:
            F[name] = tr(p + [0, -absenkung, 0]) @ t
        else:
            F[name] = F[eltern] @ tr(p - np.array(PIVOT[eltern], float)) @ t
    return F


def punkt(F, teil, lokal):
    v = F[teil] @ np.array([*lokal, 1.0])
    return v[:3]


# ------------------------------------------------------------------------------------------------------------------
# Haltungen und Abschnitte
# ------------------------------------------------------------------------------------------------------------------
def H(**kw):
    p = {g: (0, 0, 0) for g in GELENKE}
    p.update(kw)
    return p


REST2 = H(torso=(-8, 0, 0), head=(-6, 0, 0), jaw=(-22, 0, 0), uaP=(8, 18, 0), uaN=(8, 18, 0), faP=(24, 0, 0), faN=(24, 0, 0))

# Variante A (zurueckhaltend): bestehendes Bruell-Bild, Arme als V nach vorn-oben, 4 Schlaege = 2,0 s
A_ATEM = H(torso=(-18, 0, 0), head=(-16, 0, 0), jaw=(-10, 0, 0), uaP=(-14, 22, 0), uaN=(-14, 22, 0), faP=(30, 0, 0), faN=(30, 0, 0),
           thP=(12, 6, 0), thN=(12, 6, 0), shP=(-18, 0, 0), shN=(-18, 0, 0))
A_AUF = H(torso=(16, 0, 0), head=(38, 0, 0), jaw=(-45, 0, 0), uaP=(135, -22, 0), uaN=(135, -22, 0), faP=(0, 0, 0), faN=(0, 0, 0),
          thP=(0, 10, 0), thN=(0, 10, 0))
A_STURM = H(torso=(-34, 0, 32), head=(26, 0, -28), jaw=(-12, 0, 0), uaN=(35, 14, 0), faN=(45, 0, 0), uaP=(-22, 10, 0), faP=(75, 0, 0),
            thN=(22, 6, 0), shN=(-12, 0, 0), thP=(-16, 6, 0), shP=(-30, 0, 0))

# Variante B (deutlich): tiefes Ducken, Aufrichten mit weit gespreizten Armen (Y), langes Bruellen mit Beben, tiefe Sturmhaltung
B_DUCK = H(torso=(-32, 0, 10), head=(-8, 0, -8), jaw=(-4, 0, 0), uaP=(-10, 16, 0), uaN=(-30, 16, 0), faP=(95, 0, 0), faN=(36, 0, 0),
           thP=(55, 14, 0), thN=(55, 14, 0), shP=(-75, 0, 0), shN=(-75, 0, 0))
B_AUF = H(torso=(28, 0, 0), head=(50, 0, 0), jaw=(-54, 0, 0), uaP=(10, 132, 0), uaN=(10, 132, 0), faP=(0, 0, 0), faN=(0, 0, 0),
          thP=(0, 14, 0), thN=(0, 14, 0))
B_HALT = H(torso=(22, 0, 0), head=(42, 0, 0), jaw=(-48, 0, 0), uaP=(14, 124, 0), uaN=(14, 124, 0), faP=(0, 0, 0), faN=(0, 0, 0),
           thP=(0, 14, 0), thN=(0, 14, 0))
B_STURM = H(torso=(-42, 0, 36), head=(34, 0, -32), jaw=(-14, 0, 0), uaN=(40, 16, 0), faN=(55, 0, 0), uaP=(-25, 12, 0), faP=(95, 0, 0),
            thN=(30, 8, 0), shN=(-20, 0, 0), thP=(-20, 10, 0), shP=(-48, 0, 0))

EASE = {
    "io": lambda u: u * u * (3 - 2 * u),
    "aus": lambda u: 1 - (1 - u) ** 3,       # schnell hinein, weich abgebremst
    "ein": lambda u: u * u,                  # beschleunigt
    "halt": lambda u: 1.0,
}
# (Name, Ticks, Verlauf, Zielhaltung)
VARIANTEN = {
    "A": dict(titel="A  zurueckhaltend", start=REST2, schluessel=[0, 30, 38, 45, 70, 105, 120], abschnitte=[
        ("Sammeln", 30, "io", A_ATEM), ("Aufrichten", 15, "aus", A_AUF), ("Bruellen", 45, "halt", A_AUF), ("Uebergang", 30, "io", A_STURM)]),
    "B": dict(titel="B  deutlich", start=REST2, schluessel=[0, 30, 38, 45, 80, 128, 180], abschnitte=[
        ("Ducken", 30, "io", B_DUCK), ("Aufrichten", 15, "aus", B_AUF), ("Setzen", 10, "io", B_HALT), ("Bruellen", 50, "halt", B_HALT),
        ("Uebergang", 45, "io", B_STURM), ("Scharren", 30, "halt", B_STURM)]),
    "AB": dict(titel="Astra B", start=None, schluessel=[0, 30, 60, 120, 150, 180], abschnitte=[
        ("Einsinken", 30, "io", None), ("Aufrichten", 30, "ein", None), ("Bruellen", 60, "lin", None), ("Uebergang", 60, "io", None)]),
}


# Astra B (Probe 4-gorm-bruellen-astra-1230, probe.py "keys"): Rumpf, Kopf, Kiefer, Keulenarm (heben, spreizen, beugen), Kettenarm ebenso.
# Gleiche Winkelkonvention wie GormPose (raise_fwd/abduct), daher unveraendert uebernommen. Zeit in Schlaegen (0,5 s), 30 Ticks je Schlag.
ASTRA_START = (0, 0, -6, 0, 0, 14, 0, 0, 10)
ASTRA_B = [(0, ASTRA_START), (1, (-16, -10, -9, 12, 5, 33, 22, 4, 22)), (2, (19, 8, -45, -24, 65, 36, -21, 68, 32)),
           (4, (14, 3, -40, -20, 57, 30, -18, 61, 28)), (5, (-20, 9, -19, -14, 32, 56, 11, 26, 32)), (6, (-34, 26, -8, -12, 19, 76, -6, 22, 46))]
ASTRA_VERLAUF = {0: "io", 1: "ein", 2: "lin", 4: "io", 5: "io"}      # Segment ab Schlag n; Astra gibt nur Schluessel an, Verlaeufe nach seiner README


def astra_haltung(w):
    t, h, j, a, b, c, d, e, f = w
    return H(torso=(t, 0, 16), head=(h, 0, 0), jaw=(j, 0, 0), uaP=(a, b, 0), faP=(c, 0, 0), uaN=(d, e, 0), faN=(f, 0, 0),
             thP=(-t, 0, 0), thN=(-t, 0, 0))


def astra_pose_bei(tick):
    beat = min(6.0, max(0.0, tick / 30.0))
    for (b0, w0), (b1, w1) in zip(ASTRA_B, ASTRA_B[1:]):
        if beat <= b1:
            u = (beat - b0) / (b1 - b0)
            u = EASE.get(ASTRA_VERLAUF[b0], lambda x: x)(u)
            p = tuple(x0 + (x1 - x0) * u for x0, x1 in zip(w0, w1))
            break
    pose = astra_haltung(p)
    pose["_kopfnach"] = -16.0
    pose["_fest"] = True
    name = "Einsinken" if beat < 1 else "Aufrichten" if beat < 2 else "Bruellen" if beat < 4 else "Uebergang"
    return pose, name


def lerp_pose(a, b, e):
    return {g: tuple(a[g][i] + (b[g][i] - a[g][i]) * e for i in range(3)) for g in GELENKE}


def abschnitt_bei(v, t):
    start = 0
    vor = v["start"]
    for name, dauer, verlauf, ziel in v["abschnitte"]:
        if t < start + dauer or (name, dauer, verlauf, ziel) == v["abschnitte"][-1]:
            return name, start, dauer, verlauf, vor, ziel
        start += dauer
        vor = ziel
    raise RuntimeError


def pose_bei(vk, t):
    if vk == "AB":
        return astra_pose_bei(t)
    v = VARIANTEN[vk]
    name, start, dauer, verlauf, vor, ziel = abschnitt_bei(v, t)
    u = min(1.0, max(0.0, (t - start) / dauer))
    p = lerp_pose(vor, ziel, EASE[verlauf](u))
    add = {g: [0, 0, 0] for g in GELENKE}
    if name == "Bruellen":                       # Beben: Koerper und Arme zittern, Kiefer klappert; Staerke nimmt ab
        env = 1.0 - 0.6 * u
        s = math.sin(2 * math.pi * (t - start) / 5.0)       # 12 Hz
        s2 = math.sin(2 * math.pi * (t - start) / 4.0 + 1.0)
        k = 1.0 if vk == "A" else 1.6
        add["torso"][0] += 1.6 * k * env * s
        add["head"][0] += 1.2 * k * env * s2
        add["jaw"][0] += -3.5 * k * env * (0.5 + 0.5 * s2)
        add["uaP"][0] += 2.5 * k * env * s2
        add["uaN"][0] += 2.5 * k * env * s
        if vk == "B":
            add["uaP"][1] += 3 * env * s
            add["uaN"][1] += 3 * env * s2
    if name == "Scharren":                       # B: Atmen und zweimal Scharren mit dem hinteren (Keulen-)Bein
        s = math.sin(2 * math.pi * (t - start) / 30.0 * 2)
        add["torso"][0] += 1.5 * math.sin(2 * math.pi * (t - start) / 30.0)
        add["thP"][0] += 9 * max(0.0, s)
        add["shP"][0] += -14 * max(0.0, s)
    for g in GELENKE:
        p[g] = tuple(p[g][i] + add[g][i] for i in range(3))
    return p, name


# ------------------------------------------------------------------------------------------------------------------
# Modell laden
# ------------------------------------------------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", "gorm.glb"))
OBJ = {o.name: o for o in sc.objects if o.type == "MESH"}
C = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # glTF (x,y,z) -> Blender (x,-z,y)
Ci = C.inverted()
LOKAL = {}
for n, o in OBJ.items():                                                     # Eckpunkte im glTF-Teilrahmen
    LOKAL[n] = np.array([[v.co.x, v.co.z, -v.co.y] for v in o.data.vertices], float)
for o in OBJ.values():
    o.rotation_mode = "QUATERNION"
if args.phase2:                                                              # Phase-2-Koerpertextur (wie in Astras Probe)
    for o in OBJ.values():
        for m in o.data.materials:
            for nd in (m.node_tree.nodes if m and m.use_nodes else []):
                if nd.type == "TEX_IMAGE" and nd.image and "body" in nd.image.name.lower():
                    nd.image = bpy.data.images.load(os.path.join(ROOT, "assets", "models", "gorm_body_phase2.png"))
HOOK_FILE = LOKAL["hook"]


def absenkung_fuer(F):
    """Hueften so weit sinken/heben, dass der tiefste Punkt von Beinen und Keule den Boden gerade beruehrt."""
    tief = 1e9
    for n in ("shin_px", "shin_nx", "thigh_px", "thigh_nx", "club"):
        w = (F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3]
        tief = min(tief, w[:, 1].min())
    return tief


def gestellte_haltung(pose):
    F0 = rahmen(pose, 0.0)
    if pose.get("_fest"):                      # Astras Probe kennt keine Fussanpassung: Huefte bleibt, wo die Datei sie hat
        return F0, 0.0
    ab = absenkung_fuer(F0)
    # nur die Fuesse (Schienbeine) bestimmen die Bodenhoehe; Keule darf den Boden nicht durchstechen (wird gemessen)
    tief = 1e9
    for n in ("shin_px", "shin_nx"):
        w = (F0[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3]
        tief = min(tief, w[:, 1].min())
    return rahmen(pose, tief), tief


def weltpunkte(F, n):
    return (F[n] @ np.c_[LOKAL[n], np.ones(len(LOKAL[n]))].T).T[:, :3]


# Kasten von Rumpf und Kopf (Naeherung fuer Durchstiche), im Rahmen des Teils, auf 80 % geschrumpft
def kasten(n):
    p = LOKAL[n]
    mn, mx = p.min(0), p.max(0)
    mid = (mn + mx) / 2
    return mid - (mx - mn) * 0.4, mid + (mx - mn) * 0.4


KASTEN = {n: kasten(n) for n in ("torso", "head")}


def eindringen(F):
    """Groesste Eindringtiefe (m) von Armen/Keule/Wickel in Rumpf- und Kopfkasten (Naeherung)."""
    worst = 0.0
    wo = ""
    for arm in ("upper_arm_px", "upper_arm_nx", "forearm_px", "forearm_nx", "club", "wrap_nx"):
        w = weltpunkte(F, arm)
        for k in ("torso", "head"):
            lo, hi = KASTEN[k]
            loc = (np.linalg.inv(F[k]) @ np.c_[w, np.ones(len(w))].T).T[:, :3]
            tief = np.minimum(loc - lo, hi - loc).min(1)
            m = tief.max()
            if m > worst:
                worst, wo = m, f"{arm}->{k}"
    return worst, wo


def messen(vk, t):
    pose, name = pose_bei(vk, t)
    F, ab = gestellte_haltung(pose)
    alle = np.vstack([weltpunkte(F, n) for n in TEILE])
    faust = punkt(F, "forearm_nx", FAUST)
    maul = punkt(F, "head", MAUL)
    d, wo = eindringen(F)
    # kleinster Abstand zur Spielersicht (Auge 1,6 m, 70 Grad senkrecht, 854x480), bei dem nichts am Bildrand abgeschnitten ist
    th = math.tan(math.radians(35))
    tw = th * 854 / 480

    def passt(D):
        z = D - alle[:, 2]
        if (z <= 0.3).any():
            return False
        return bool((np.abs((alle[:, 1] - 1.6) / z) / th <= 1).all() and (np.abs(alle[:, 0] / z) / tw <= 1).all())

    lo, hi = 2.0, 30.0
    for _ in range(30):
        mid = (lo + hi) / 2
        if passt(mid):
            hi = mid
        else:
            lo = mid
    return dict(tick=t, abschnitt=name, absenkung=round(ab, 3), hoehe_max=round(float(alle[:, 1].max()), 2),
                boden_min=round(float(alle[:, 1].min()), 3), keule_boden=round(float(weltpunkte(F, "club")[:, 1].min()), 3),
                breite_max=round(float(np.abs(alle[:, 0]).max()), 2), z_max=round(float(alle[:, 2].max()), 2),
                z_min=round(float(alle[:, 2].min()), 2),
                eindringen=round(float(d), 3), eindringen_wo=wo, faust_hoehe=round(float(faust[1]), 2),
                maul=[round(float(x), 2) for x in maul], bildrand_ab=round(hi, 2))


if args.nur_messung or True:
    mess = {}
    for vk, v in VARIANTEN.items():
        gesamt = sum(a[1] for a in v["abschnitte"])
        mess[vk] = [messen(vk, t) for t in range(0, gesamt + 1, 3)]
        mess[vk + "_gesamt"] = gesamt
    with open(os.path.join(args.aus, "messung.json"), "w", encoding="utf-8") as f:
        json.dump(mess, f, indent=1)
    for vk in VARIANTEN:
        m = mess[vk]
        print("MESSUNG", vk, "hoehe_max", max(x["hoehe_max"] for x in m), "boden_min", min(x["boden_min"] for x in m),
              "keule_boden", min(x["keule_boden"] for x in m), "eindringen", max(x["eindringen"] for x in m),
              "bildrand_ab", max(x["bildrand_ab"] for x in m), "breite", max(x["breite_max"] for x in m),
              "absenkung", min(x["absenkung"] for x in m), max(x["absenkung"] for x in m))
phasen = {}
for vk, v in VARIANTEN.items():
    st = 0
    ab = []
    for name, dauer, verlauf, ziel in v["abschnitte"]:
        ab.append(dict(name=name, start=st, dauer=dauer, verlauf=verlauf))
        st += dauer
    phasen[vk] = dict(titel=v["titel"], gesamt=st, abschnitte=ab,
                      schluessel=[dict(tick=t, abschnitt=pose_bei(vk, t)[1]) for t in v["schluessel"]])
with open(os.path.join(args.aus, "phasen.json"), "w", encoding="utf-8") as f:
    json.dump(phasen, f, indent=1, ensure_ascii=False)
if args.nur_messung:
    sys.exit(0)

# ------------------------------------------------------------------------------------------------------------------
# Szene
# ------------------------------------------------------------------------------------------------------------------
def lin(rgb255):
    return tuple(((c / 255) / 12.92) if c / 255 <= 0.04045 else (((c / 255) + 0.055) / 1.055) ** 2.4 for c in rgb255)


KETTE = [bpy.data.objects.new("kl%d" % i, OBJ["chain_link"].data) for i in range(60)]
for o in KETTE:
    sc.collection.objects.link(o)
    o.rotation_mode = "QUATERNION"
HAKEN = OBJ["hook"]
OBJ["chain_link"].hide_render = True

engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
try:
    sc.eevee.taa_render_samples = args.samples
except AttributeError:
    pass
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGBA"
pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
NEBEL = lin(pal["nebelfarbe"])

world = bpy.data.worlds.new("w")
sc.world = world
world.use_nodes = True
wn = world.node_tree
bg = wn.nodes["Background"]
bg.inputs[0].default_value = (0.30, 0.29, 0.36, 1)
bg.inputs[1].default_value = 1.0
sc.render.film_transparent = True


def material(name, farbe):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*farbe, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
    return m


def licht(name, art, staerke, ort, farbe, rot=None, groesse=1.0):
    d = bpy.data.lights.new(name, art)
    d.energy = staerke
    d.color = farbe
    if art == "AREA":
        d.size = groesse
    o = bpy.data.objects.new(name, d)
    sc.collection.objects.link(o)
    o.location = ort
    if rot:
        o.rotation_euler = rot
    return o


# Fackel des Spielers (warm, von vorn-links) und kuehles Randlicht von hinten
SONNE = licht("sonne", "SUN", 3.0, (0, 0, 10), lin((214, 170, 64)), rot=(math.radians(62), 0, math.radians(-20)))
RAND = licht("rand", "SUN", 1.0, (0, 0, 10), lin((126, 144, 165)), rot=(math.radians(110), 0, math.radians(160)))

cd = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam

mark = bpy.data.objects.new("maul", None)
sc.collection.objects.link(mark)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.12, location=(0, 0, 0))
marker = bpy.context.object
mm = bpy.data.materials.new("marker")
mm.use_nodes = True
nt = mm.node_tree
em = nt.nodes.new("ShaderNodeEmission")
em.inputs["Color"].default_value = (1.0, 0.1, 0.05, 1)
em.inputs["Strength"].default_value = 6.0
nt.links.new(em.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
marker.data.materials.append(mm)
marker.hide_render = True


def blender_pos(p):
    return Vector((p[0], -p[2], p[1]))


def setze_kette(F):
    """Kette von der Faust (hier: gerade nach unten) zum Boden, dort 1,1 m ausgelegt, am Ende der Haken (GormChain, vereinfacht)."""
    faust = blender_pos(punkt(F, "forearm_nx", FAUST))
    boden_p = Vector((faust.x, faust.y, 0.05))
    ende = boden_p + Vector((-0.5, -0.85, 0.0)) * 1.1       # glTF (-0.5,0,0.85) -> Blender (-0.5,-0.85,0)
    pts = [faust, boden_p, ende]
    gesamt = [(pts[i + 1] - pts[i]).length for i in range(2)]
    laenge = sum(gesamt)
    n = min(len(KETTE), max(1, int(laenge / 0.19)))
    for i, o in enumerate(KETTE):
        if i >= n:
            o.hide_render = True
            continue
        o.hide_render = False
        s = 0.17 + i * 0.19 if laenge > 0.35 else laenge / 2
        s = min(s, laenge)
        seg = 0 if s <= gesamt[0] or gesamt[1] < 1e-6 else 1
        a, b = pts[seg], pts[seg + 1]
        sl = s if seg == 0 else s - gesamt[0]
        tang = (b - a).normalized()
        p = a + tang * sl
        q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
        rot = Matrix.Rotation(math.radians(90 * (i % 2)), 4, "Z")
        o.matrix_world = Matrix.Translation(p) @ q @ rot
    tang = (ende - boden_p).normalized()
    q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
    s = 1.8
    HAKEN.matrix_world = Matrix.Translation(ende - tang * 0.35) @ q @ Matrix.Scale(s, 4)


def stelle(vk, t):
    pose, name = pose_bei(vk, t)
    F, ab = gestellte_haltung(pose)
    for n, o in OBJ.items():
        if n in F:
            o.matrix_world = C @ Matrix(F[n].tolist()) @ Ci
    setze_kette(F)
    return F, name, ab


def kamera_spieler(D):
    cd.type = "PERSP"
    cd.sensor_fit = "VERTICAL"
    cd.sensor_height = 24
    cd.lens = 12 / math.tan(math.radians(35))
    cd.clip_start, cd.clip_end = 0.1, 100
    cam.location = (0, -D, 1.6)
    cam.rotation_euler = (math.pi / 2, 0, 0)
    sc.render.resolution_x, sc.render.resolution_y = 854, 480
    sc.render.resolution_percentage = 100


def kamera_seite():
    cd.type = "ORTHO"
    cd.ortho_scale = 7.2
    cd.clip_start, cd.clip_end = 0.1, 100
    cam.location = (-20, -0.5, 3.2)
    cam.rotation_euler = (math.pi / 2, 0, -math.pi / 2)
    sc.render.resolution_x, sc.render.resolution_y = 600, 720
    sc.render.resolution_percentage = 100



FPX = 240 / math.tan(math.radians(35))          # Brennweite in Pixeln (854 x 480, 70 Grad senkrecht)
FOG = np.array([16, 11, 20]) / 255.0
BODEN, WAND, DECKE = np.array([44, 38, 46]) / 255.0, np.array([66, 58, 70]) / 255.0, np.array([34, 30, 38]) / 255.0


def nebelfaktor(d):
    """Nebel des Spiels: linear ab 3,25 m, bei 10 m ~43 % (volle Dichte ~19 m)."""
    return np.clip((d - 3.25) / 15.7, 0, 1)


def hintergrund_spieler(D):
    ys, xs = np.mgrid[0:480, 0:854]
    v = -(ys + 0.5 - 240) / FPX                     # Strahl: Hoehe je Meter Tiefe (oben positiv)
    tiefe_w = D + 9.0
    t = np.full(v.shape, tiefe_w)
    farbe = np.tile(WAND, (480, 854, 1))
    boden = v < -1e-6
    tb = np.where(boden, 1.6 / np.maximum(-v, 1e-6), 1e9)
    m = boden & (tb < tiefe_w)
    t[m] = tb[m]
    farbe[m] = BODEN
    decke = v > 1e-6
    td = np.where(decke, 4.4 / np.maximum(v, 1e-6), 1e9)
    m = decke & (td < tiefe_w)
    t[m] = td[m]
    farbe[m] = DECKE
    # einfache Aufhellung nahe der Fackel
    farbe = farbe * (0.55 + 0.45 * np.exp(-t / 9.0))[..., None]
    f = nebelfaktor(t)[..., None]
    return farbe * (1 - f) + FOG * f


def hintergrund_seite():
    ys, xs = np.mgrid[0:720, 0:600]
    z = 3.2 - (ys + 0.5 - 360) / 100.0              # Hoehe in m
    farbe = np.tile(np.array([40, 36, 46]) / 255.0, (720, 600, 1))
    farbe[z < 0] = np.array([22, 18, 26]) / 255.0
    farbe[z > 6.0] = np.array([22, 18, 26]) / 255.0
    for hoehe, c in ((0.0, (150, 140, 120)), (6.0, (190, 70, 60)), (3.5, (90, 90, 110))):
        zeile = (np.abs(z - hoehe) < 0.012)
        if hoehe == 3.5:
            zeile &= ((xs // 14) % 2 == 0)
        farbe[zeile] = np.array(c) / 255.0
    # Metermarken am Rand
    for m in range(0, 7):
        zeile = (np.abs(z - m) < 0.012) & (xs < 14)
        farbe[zeile] = np.array((150, 140, 120)) / 255.0
    return farbe


def fertig(roh, ziel, art, D):
    img = bpy.data.images.load(roh)
    h, w = img.size[1], img.size[0]
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    bpy.data.images.remove(img)
    rgb, a = px[..., :3], px[..., 3:4]
    if art == "spieler":
        bgr = hintergrund_spieler(D)
        f = float(nebelfaktor(D))
        rgb = rgb * (1 - f) + FOG * f
    else:
        bgr = hintergrund_seite()
    # Blender speichert linear; Bild ist 'Standard' (keine Umrechnung): Vordergrund und Hintergrund gleich behandeln
    out = rgb * a + bgr * (1 - a)
    out = np.clip(out, 0, 1)
    sr = (out[::-1].reshape(-1, 3))
    flat = np.concatenate([sr, np.ones((sr.shape[0], 1))], axis=1).astype(np.float32).ravel()
    n = bpy.data.images.new("fertig", w, h, alpha=False)
    n.pixels = flat
    n.filepath_raw = ziel
    n.file_format = "PNG"
    n.save()
    bpy.data.images.remove(n)
    os.remove(roh)


ANSICHT = {"n4": ("spieler", 4.0), "n6": ("spieler", 6.0), "n10": ("spieler", 10.0), "f12": ("spieler", 12.0), "f15": ("spieler", 15.0), "seite": ("seite", 0)}

for vk in args.varianten.split(","):
    v = VARIANTEN[vk]
    ticks = [int(t) for t in args.ticks.split(",") if t] or v["schluessel"]
    for t in ticks:
        F, name, ab = stelle(vk, t)
        for an in args.ansichten.split(","):
            art, D = ANSICHT[an]
            if art == "spieler":
                kamera_spieler(D)
                marker.hide_render = True
            else:
                kamera_seite()
                marker.location = blender_pos(punkt(F, "head", MAUL))
                marker.hide_render = not (name in ("Bruellen", "Setzen") or t in (38, 45))
            roh = os.path.join(args.aus, "_roh.png")
            sc.render.filepath = roh
            bpy.ops.render.render(write_still=True)
            ziel = os.path.join(args.aus, "%s_t%03d_%s.png" % (vk, t, an))
            fertig(roh, ziel, art, D)
            print("BILD", ziel, name)
