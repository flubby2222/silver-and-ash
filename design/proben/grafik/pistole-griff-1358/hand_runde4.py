"""Pistole #1358, Runde 4: Handschuhhand am Griff D3, Unterarm geht gerade (0 Grad) in Manschette und Hand ueber.

Baut D3 wie Runde 3 (ohne Muendungsfeuer), dazu die Hand (tools/models/hand_bausteine.py) im Griff, eine Manschette
hinter dem Handgelenk auf der Achse Hand-Unterarm, einen Hahn mit Schlosskoerper. Ausgabe: runde-4/D4/pistol.glb,
pistol_hand.glb (nur Probe, nichts in assets/), runde-4/pruefung.txt.
Umgebung: SCHULTER="x,y,z" (Kamera-Raum, nur fuer die Pistole), HS (Handmassstab, 0,85), RUNDE4_OUT.
Aufruf: blender --background --python hand_runde4.py"""
import math
import os
import sys

import numpy as np

HERE0 = os.path.dirname(os.path.abspath(__file__))
_s = open(os.path.join(HERE0, "griff_runde3.py"), encoding="utf-8").read()
exec(compile(_s[:_s.rindex("main3()")], "griff_runde3.py", "exec"), globals())
sys.path.insert(0, os.path.join(ROOT_DIR, "tools", "models")) if "ROOT_DIR" in globals() else None
import hand_bausteine as HB  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

_arm = NS["_arm"]
OUT4 = os.environ.get("RUNDE4_OUT", os.path.join(HERE0, "runde-4", "D4"))
SCHULTER = tuple(float(x) for x in os.environ.get("SCHULTER", "0.25,-0.2,-0.9").split(","))
HS = float(os.environ.get("HS", "0.85"))
LUFT = 0.0022
_arm._sim.SHOULDER["pistol"] = SCHULTER
LOG = []


def log(*a):
    LOG.append(" ".join(str(x) for x in a))
    print("H4", *a)


def norm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


# --- Koordinaten: Entwurf (Spiel-Achsen, x spiegelt Kamera-rechts) <-> Hand-Welt (X rechts, reale Groesse) --------------
def hw(p):
    p = np.atleast_2d(np.asarray(p, float))
    return np.stack([-p[:, 0], p[:, 1], p[:, 2]], 1) / HS


def hw_zurueck(P):
    P = np.atleast_2d(np.asarray(P, float))
    return np.stack([-P[:, 0], P[:, 1], P[:, 2]], 1) * HS


# --- Griffrahmen (Entwurfs-Koordinaten): s abwaerts entlang des Griffs, u rechts, v nach vorn (senkrecht zu s) ------------
S_ACHSE = norm((0, -0.894, -0.447))
V_ACHSE = norm((0, -0.447, 0.894))
C0 = np.array((0.0, -0.030, -0.021))
BREIT, TIEF = 0.0103, 0.0150            # halbe Griffbreite und halbe Griffdicke (Entwurf)


def gd(s, u, v):
    """Griffkoordinaten in Hand-Welt-Einheiten -> Hand-Welt."""
    return hw(C0)[0] + np.array((u, 0, 0)) + S_ACHSE * s + V_ACHSE * v


def tool_objs(coll):
    """Teile von D3 ohne Hand als Blender-Objekte; Kopien in Hand-Welt-Massstab fuer das Abstandsfeld."""
    parts = {"stock": build_stock_v("D3"), "barrel": NS["build_barrel"](), "fittings": build_fittings_v("D3"),
             "cock": build_cock4()}
    return parts


def build_cock4():
    """Hahn wie Runde 3 plus Schlosskoerper (Quader unter dem Hals, bis ins Holz), damit er nicht schwebt."""
    part = NS["build_cock"]()
    part.box((-0.0105, 0.0040, 0.0040), (-0.0045, 0.0115, 0.0160), "lock")
    return part


def hand_frame_objs(parts, coll, mat):
    objs = {k: p.build(coll, mat, smooth=False) for k, p in parts.items()}
    bpy.context.view_layer.update()
    return objs


def spiegel_kopien(objs):
    out = []
    M = Matrix(((-1 / HS, 0, 0, 0), (0, 1 / HS, 0, 0), (0, 0, 1 / HS, 0), (0, 0, 0, 1)))
    for k, o in objs.items():
        c = o.copy()
        c.data = o.data.copy()
        c.matrix_world = M @ o.matrix_world
        out.append(c)
    return out


def baue_hand(abstand):
    S_h, Vv = S_ACHSE, V_ACHSE
    u = np.array((1.0, 0, 0))
    # Handachse: Unterarm geradeaus. Ruheachse aus Schulter und Drehpunkt (Iteration, der Drehpunkt haengt vom Handgelenk ab)
    palmar0 = norm(-u + 0.7 * Vv)
    ziel0 = gd(-0.006, BREIT / HS + 0.0095, TIEF / HS - 0.007)
    piv_d = hw_zurueck(ziel0)[0] + np.array((0, -0.02, -0.06))
    for _ in range(6):
        achse = np.array(_arm._sim.rest_axis("pistol", tuple(1.8 * c for c in piv_d)))   # vom Drehpunkt zur Schulter (Datei)
        distal_d = -achse                                                                  # Entwurfs-Achsen, Richtung zur Hand
        distal = norm((-distal_d[0], distal_d[1], distal_d[2]))                            # Hand-Welt
        welt = HB.rahmen(np.zeros(3), distal, palmar0, spiegeln=True)
        welt = HB.rahmen(ziel0 - welt(np.array([HB.FINGER["mittel"][0]]))[0], distal, palmar0, spiegeln=True)
        piv_d = hw_zurueck(welt.o)[0] - distal_d * 0.075
    log("Schulter", SCHULTER, "Handachse (Entwurf)", np.round(distal_d, 3).tolist(),
        "Winkel zur Griffachse oben", round(float(np.degrees(np.arccos(distal_d @ (-S_ACHSE)))), 1))
    H = HB.haltung("pistole")
    for f in ("mittel", "ring", "klein"):
        H[f] = (H[f][0], 0.0, 5.0, 5.0)
    for _ in range(4):
        P = welt(np.vstack(HB.mittelhand(H, "key")))
        e = float(np.min(abstand(P))) - LUFT
        welt = HB.rahmen(welt.o + norm(welt.R[:, 2]) * e, distal, palmar0, spiegeln=True)
    protokoll = []
    daumen = [(0.026, -0.030, -0.030), (0.034, -0.030, -0.014), (0.042, -0.026, 0.004)]
    zl = welt.zurueck(np.array([gd(-q[0], q[1], q[2]) for q in [(-0.020, -0.034, -0.026), (-0.030, -0.033, -0.010),
                                                                   (-0.040, -0.027, 0.012)]]))
    pol = (welt.zurueck(np.array([gd(0, 0.01, 0)])) - welt.zurueck(np.array([gd(0, 0, 0)])))[0]
    H, _ = HB.daumen_ruhig(H, zl, welt, abstand, norm(pol), luft=LUFT, protokoll=protokoll)
    H = HB.anlegen(H, abstand, welt, finger=("mittel", "ring", "klein"), luft=LUFT, protokoll=protokoll)
    zz = welt.zurueck(np.array([gd(*q) for q in [(-0.026, BREIT / HS + 0.0, 0.026), (-0.032, BREIT / HS + 0.0, 0.048),
                                                   (-0.036, BREIT / HS + 0.0, 0.066)]]))
    H, rest = HB.finger_flach(H, "zeige", zz, welt, abstand, luft=LUFT)
    H, sch = HB.schwimmhaut_frei(H, welt, abstand, luft=LUFT * 0.5, richtung=(0, -1, -0.7))
    for f in protokoll:
        log("Anlegen", f)
    log("zeige", tuple(round(x, 1) for x in H["zeige"]), "Rest", round(rest, 4), "Schwimmhaut mm", round(sch * 1000, 1))
    m = HB.netz(H, "key", mit_stulpe=False)
    m.v = [tuple(q) for q in welt(np.array(m.v))]
    # Schaft des Handschuhs: vom Handgelenk 5 cm zurueck, schmaler als die Manschette
    hinten = welt.o - distal * 0.052
    st_welt = HB.rahmen(welt.o, welt.o - hinten, palmar0, spiegeln=True)
    st = HB.Netz()
    HB._schlauch(st, HB.stulpe("key", laenge=0.052, weite=(0.030, 0.030), dicke=(0.021, 0.021)), None, boden=False, deckel=True)
    n0 = len(m.v)
    m.v += [tuple(q) for q in st_welt(np.array(st.v))]
    m.f += [tuple(i + n0 for i in f) for f in st.f]
    return m, welt, distal_d, piv_d


def glove_faces(part, m, abstand, welt_wrist):
    """Hand-Netz (Hand-Welt) in den Teil arm_cuff schreiben; Schattierung je Flaeche aus Licht und Naehe zum Griff."""
    u0, v0, u1, v1 = part.rects["glove"]
    P = hw_zurueck(np.array(m.v)) * np.array((1, 1, 1))     # Entwurfs-Achsen (x gespiegelt zurueck)
    verts = [part.bm.verts.new(G(Vector(tuple(p) ) - part.pivot)) for p in P]
    L = norm((0.45, 0.75, -0.45))                        # Licht (Entwurfs-Achsen, von oben-hinten-rechts-links egal: Spiel nutzt eigenes)
    n_ok = 0
    for f in m.f:
        pts = np.array([P[i] for i in f])
        c = pts.mean(0)
        nrm = np.cross(pts[1] - pts[0], pts[2] - pts[0])
        if np.linalg.norm(nrm) < 1e-12:
            continue
        nrm = norm(nrm)
        if (c - P.mean(0)) @ nrm < 0:
            pass
        lam = float(np.clip(nrm @ L, -1, 1)) * 0.5 + 0.5
        d = float(abstand(hw(c))[0])
        ao = float(np.clip(d / 0.012, 0.0, 1.0))
        k = int(np.clip(round(1 + 5.0 * lam * (0.55 + 0.45 * ao)), 0, 7))
        uu = u0 + (u1 - u0) * (k + 0.5) / 8
        vv = (v0 + v1) / 2
        try:
            part._face([verts[i] for i in f], [(uu, vv)] * len(f))
            n_ok += 1
        except ValueError:
            pass
    return n_ok


def manschette_pfad(w_o, distal_d):
    """Pfad der Manschette (Eintrag: xr = -x) auf der Achse zurueck vom Handgelenk, gerade."""
    o = hw_zurueck(w_o)[0]
    ring = [o + distal_d * 0.010, o - distal_d * 0.004, o - distal_d * 0.030, o - distal_d * 0.075]
    return [(-p[0], p[1], p[2]) for p in ring], ring[3]


def main4():
    os.makedirs(OUT4, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    rects = NS["RECTS"]
    painters = dict(NS["PAINTERS"])
    painters["glove"] = glove_painter
    tex = NS["paint_atlas"](rects, painters, NS["TEX"], colors=32, seed=5)
    image = NS["save_image"]("pistol", tex, os.path.join(OUT4, "pistol.png"))
    coll = bpy.data.collections.new("Pistole")
    bpy.context.scene.collection.children.link(coll)
    mat = NS["export_material"]("pistol", image)
    parts = tool_objs(coll)
    objs = hand_frame_objs(parts, coll, mat)
    abstand = HB.abstand_aus_objekten(spiegel_kopien(objs))
    m, welt, distal_d, piv_d = baue_hand(abstand)
    pfad, piv = manschette_pfad(welt.o, distal_d)
    _arm._k_cuff_path = lambda weapon: pfad
    cuff, fore = NS["build_hand_parts"]()
    n = glove_faces(cuff, m, abstand, welt.o)
    hands = [cuff.build(coll, mat, smooth=False), fore.build(coll, mat, smooth=True)]
    model = [objs[k] for k in ("stock", "barrel", "fittings", "cock")]
    allp = model + hands
    NS["pose"](allp, {}, root=NS["Matrix"].Scale(NS["SCALE"], 4))
    NS["bake_scale"](allp)
    NS["export_glb"](model, os.path.join(OUT4, "pistol.glb"))
    NS["export_glb"](hands, os.path.join(OUT4, "pistol_hand.glb"))
    log("Handflaechen", n, "Dreiecke Hand", HB.dreiecke(m), "Drehpunkt (Entwurf)", np.round(piv, 4).tolist())
    log("Dreiecke Modell", {o.name: len(o.data.polygons) for o in model}, "Hand-Teile", {o.name: len(o.data.polygons) for o in hands})
    open(os.path.join(OUT4, "pruefung.txt"), "w", encoding="utf-8").write("\n".join(LOG) + "\n")


def glove_painter(U, V_):
    """Leder in acht Stufen (Spalte = Helligkeit), dunkles braungraues Leder wie die Klingenfaust."""
    k = np.clip((U * 8).astype(int), 0, 7)
    f = 0.42 + 0.115 * k
    base = np.array((92, 76, 64), float)
    return base * f[..., None]


main4()
