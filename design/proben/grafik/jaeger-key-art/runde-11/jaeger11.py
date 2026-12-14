"""Jaeger Runde 11 (Issue #938): Key-Art-Figur als Low-Poly-Hauptfigur im Stil eines spaeten PS2-Spiels. Nur Form, keine Texturen.

Richtungswechsel in Runde 11: etwa 8 000 bis 20 000 Dreiecke, klare Silhouette, weiche Schattierung ueber Normalen.
Feine Details (Knoepfe, Naehte, Gesichtszuege, feine Falten) malt spaeter die Textur; die Form traegt nur das Grosse.
Gerendert wird glatt und ohne Punktmuster (ADR 0012).
Alles per Skript:  blender --background --python jaeger11.py      (JAEGER_FEIN=1: alte feine Fassung ohne Low-Poly-Schritt)
Achsen: gerechnet wird in Spiel-Achsen (x rechts, y oben, z vorn), Blender-Punkt = (x, -z, y).

Aufbau
- Die Formen entstehen als Distanzfelder (tools/models/sdf_netz.py) und werden danach je Teil auf ein Dreiecksziel
  gebracht (LOW_TARGET): geschlossene Huellen per QuadriFlow (saubere Vierecke), duenne Flaechen per Decimate;
  Knoepfe, Knopfloecher und Hutniete fallen weg.
- Kopf: gesetztes Raster aus 36 Laengen- und 27 Breitenkreisen, im Gesicht dicht; jede Ecke liegt auf der Kopfflaeche.
  So laufen Kanten ueber Brauen, Nasenruecken, Lippen und Kinn. Ohren als kleine eigene Huellen.
- Haar: eine Lage grosser, flacher Bueschel ueber einer Haarmasse.
- Outfit spaetes 17. bis fruehes 18. Jahrhundert: offener Justaucorps (Rock mit Schoessen, Seitenfalten, Rueckenschlitz,
  grossen Aufschlaegen), lange Weste, Halsbinde (Jabot), Guertel mit einfacher Schnalle, Kniebundhose, Reitstiefel mit
  Stulpe ueber dem Knie, Rueschen an den Handgelenken wie am Aermel der Ich-Sicht. Hut, Kragen und Pistole wie Runde 9.
Jedes Teil bekommt ein einfarbiges, mattes Material in den Farbtoenen von Runde 9.
"""

import math
import os
import sys
import time
import types

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import sdf_netz as S                                                       # noqa: E402
from sdf_netz import ang_gauss, ellipsoid, gauss, limb, nrm, rot_cols, round_box, round_cone, smax, smin, sphere  # noqa: E402


def load_r9():
    """Hilfsfunktionen, Hut, Kragen und Pistole aus Runde 9 uebernehmen (ohne deren main())."""
    path = os.path.abspath(os.path.join(HERE, "..", "runde-9", "jaeger9.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nmain()")]
    mod = types.ModuleType("jaeger9")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J9 = load_r9()
FAST = bool(os.environ.get("JAEGER_SCHNELL"))
LOW = not os.environ.get("JAEGER_FEIN")                  # Low-Poly-Fassung (Richtungswechsel Runde 11): Standard
ONLY = os.environ.get("JAEGER_TEIL", "")
T0 = time.time()

COAT, SKIN, HAIR, LEATHER, BOOT = J9.COAT, J9.SKIN, J9.HAIR, J9.LEATHER, J9.BOOT
SILVER, GLOVE, TROUSER, FELT, BRIGHT = J9.SILVER, J9.GLOVE, J9.TROUSER, J9.FELT, J9.BRIGHT
SOLE = (22, 20, 22)
LINEN = (150, 144, 134)                                  # Ruesche und Halstuch: helles Leinen (x BRIGHT ~ 232, 223, 208)
WAISTCOAT = (56, 50, 46)                                 # lange Weste: dunkles, warmes Grau
EYE = (150, 140, 136)


def res(fine, coarse):
    return coarse if FAST else fine


def want(part):
    return not ONLY or part in ONLY.split(",")


def sst(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def log(*a):
    print("[%6.1fs]" % (time.time() - T0), *a, flush=True)


# =================================================================================================================================
# Netz -> Blender
# =================================================================================================================================
def apply_mods(ob):
    bpy.context.view_layer.update()
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    new = bpy.data.meshes.new_from_object(ev)
    mats = list(ob.data.materials)
    old = ob.data
    ob.modifiers.clear()
    ob.data = new
    idx = np.zeros(len(new.polygons), dtype=np.int32)
    new.polygons.foreach_get("material_index", idx)       # materials.clear() setzt die Indizes zurueck: merken
    new.materials.clear()
    for m in mats:
        new.materials.append(m)
    new.polygons.foreach_set("material_index", idx)
    bpy.data.meshes.remove(old)


def finish_sdf(name, V, Q, colors, mats=None, budget=None, bright=BRIGHT):
    """Surface-Nets-Netz (Spiel-Achsen) -> Objekt; Materialien je Flaeche; auf ein Dreiecksbudget reduziert; glatt."""
    Vb = np.stack([V[:, 0], -V[:, 2], V[:, 1]], axis=1)
    me = bpy.data.meshes.new(name)
    me.from_pydata(Vb.tolist(), [], Q.tolist())
    me.validate()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for i, c in enumerate(colors):
        b = bright[i] if isinstance(bright, (list, tuple)) else bright
        me.materials.append(J9.make_mat("%s_%d" % (name, i), tuple(min(255, k * b) for k in c)))
    if mats is not None and len(colors) > 1:
        cen = np.zeros(len(me.polygons) * 3)
        me.polygons.foreach_get("center", cen)
        cen = cen.reshape(-1, 3)
        cg = np.stack([cen[:, 0], cen[:, 2], -cen[:, 1]], axis=1)
        me.polygons.foreach_set("material_index", mats(cg).astype(np.int32))
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    if budget and tris > budget:
        md = ob.modifiers.new("dec", "DECIMATE")
        md.ratio = budget / tris
        md.use_collapse_triangulate = True
        apply_mods(ob)
    for p in ob.data.polygons:
        p.use_smooth = True
    J9.OBJS.append(ob)
    log("NETZ", name, len(V), "Ecken ->", sum(len(p.vertices) - 2 for p in ob.data.polygons), "Dreiecke")
    return ob


# Ziel-Dreiecke je Teil in der Low-Poly-Fassung (PS2-Hauptfigur, ~8-20k gesamt). 0 = Teil faellt weg (Textur malt es spaeter).
# "qf": geschlossene SDF-Huelle -> QuadriFlow (saubere Vierecke); sonst Decimate (duenne Flaechen, Raster).
LOW_TARGET = [
    ("head", 0, "keep"), ("ear_", 0, "keep"), ("eye", 0, "keep"), ("hair_mass", 900, "qf"), ("hair", 0, "keep"),
    ("body", 3200, "qf"), ("hand_", 560, "qf"), ("boot_", 1100, "qf"), ("cuff_buttons", 0, ""), ("cuff_", 260, "qf"),
    ("buckle", 80, "dec"), ("buttonholes", 0, ""), ("waistcoat_buttons", 0, ""), ("buttons", 0, ""),
    ("coat_hem", 260, "dec"), ("coat_edge", 120, "dec"), ("coat_", 900, "dec"), ("ruffle", 260, "dec"),
    ("jabot", 220, "dec"), ("waistcoat_skirt", 260, "dec"), ("belt", 260, "dec"), ("collar_roll", 120, "dec"),
    ("collar", 300, "dec"), ("hat_rivet", 0, ""), ("hat_brim", 420, "dec"), ("hat_crown", 360, "dec"),
    ("hat_band", 160, "dec"),
]


def low_rule(name):
    for pre, t, how in LOW_TARGET:
        if name.startswith(pre):
            return t, how
    return None, "keep"


def quadriflow(ob, tris):
    """Geschlossene Huelle neu vernetzen (Blender-QuadriFlow); Materialien vom alten Netz uebernehmen."""
    from mathutils.bvhtree import BVHTree
    old = ob.data.copy()
    mats = list(ob.data.materials)
    diag = max(ob.dimensions)
    log("QF", ob.name, tuple(round(d, 3) for d in ob.dimensions), len(ob.data.polygons))
    bm = bmesh.new()                                     # Netz schliessen: QuadriFlow braucht eine geschlossene Huelle
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.holes_fill(bm, edges=bm.edges, sides=0)
    for _ in range(4):                                   # Reste aus dem Decimate: Flaechen an kaputten Kanten weg, Loch fuellen
        bad = [e for e in bm.edges if not e.is_manifold] + []
        badv = [v for v in bm.verts if not v.is_manifold]
        if not bad and not badv:
            break
        faces = {f for e in bad for f in e.link_faces} | {f for v in badv for f in v.link_faces}
        bmesh.ops.delete(bm, geom=list(faces), context="FACES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bmesh.ops.holes_fill(bm, edges=bm.edges, sides=0)
    log("QF offen", len([e for e in bm.edges if not e.is_manifold]))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    ok = bpy.ops.object.quadriflow_remesh(target_faces=max(8, tris // 2), use_mesh_symmetry=False, use_preserve_sharp=False,
                                          use_preserve_boundary=False, smooth_normals=False, seed=938)
    me = ob.data
    if len(me.polygons) == 0 or "FINISHED" not in ok:
        log("QuadriFlow scheitert an", ob.name, ok, len(me.polygons), "-> Decimate")
        ob.data = old
        return False
    me.materials.clear()
    for m in mats:
        me.materials.append(m)
    if len(mats) > 1:
        bvh = BVHTree.FromPolygons([v.co[:] for v in old.vertices], [p.vertices[:] for p in old.polygons])
        for p in me.polygons:
            _, _, idx, _ = bvh.find_nearest(p.center)
            p.material_index = old.polygons[idx].material_index if idx is not None else 0
    bpy.data.meshes.remove(old)
    return True


def decimate(ob, tris):
    now = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if now > tris:
        md = ob.modifiers.new("dec", "DECIMATE")
        md.ratio = tris / now
        md.use_collapse_triangulate = True
        apply_mods(ob)


def lowpoly(objs):
    keep = []
    for ob in objs:
        t, how = low_rule(ob.name)
        if t == 0 and how != "keep":
            bpy.data.objects.remove(ob, do_unlink=True)
            continue
        if how == "qf":
            if not quadriflow(ob, t):
                decimate(ob, t)
        elif how == "dec":
            decimate(ob, t)
        for p in ob.data.polygons:
            p.use_smooth = True
        log("LOW", ob.name, sum(len(p.vertices) - 2 for p in ob.data.polygons))
        keep.append(ob)
    return keep


def radial_hit(fn, O, D, rmax, it=30):
    """Erster Uebergang innen -> aussen entlang O + r D (O innen)."""
    lo = np.zeros(len(O))
    hi = np.full(len(O), rmax)
    for _ in range(it):
        mid = 0.5 * (lo + hi)
        inside = fn(O + D * mid[:, None]) < 0
        lo = np.where(inside, mid, lo)
        hi = np.where(inside, hi, mid)
    return O + D * lo[:, None]


def unit_grad(fn, P, eps=5e-4):
    g = S._grad(fn, P, eps)
    return g / np.maximum(np.linalg.norm(g, axis=1), 1e-9)[:, None]


def ridges(P, folds):
    """Stofffalten: weiche Grate (amp > 0) und Rinnen (amp < 0) entlang von Strecken a -> b, an den Enden auslaufend."""
    out = np.zeros(len(P))
    for a, b, amp, w in folds:
        a = np.asarray(a, float)
        ab = np.asarray(b, float) - a
        t = np.clip(((P - a) @ ab) / float(ab @ ab), 0.0, 1.0)
        dist = np.linalg.norm(P - a - np.outer(t, ab), axis=1)
        out += amp * np.exp(-(dist / w) ** 2) * np.sin(np.pi * t) ** 0.6
    return out


def ik(sh, wr, l1, l2, pole):
    sh, wr, pole = (np.asarray(v, float) for v in (sh, wr, pole))
    d = np.linalg.norm(wr - sh)
    d = min(d, (l1 + l2) * 0.999)
    u = (wr - sh) / np.linalg.norm(wr - sh)
    a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
    h = math.sqrt(max(l1 * l1 - a * a, 0.0))
    q = pole - u * (pole @ u)
    q /= np.linalg.norm(q)
    return sh + u * a + q * h


# =================================================================================================================================
# HALTUNG
# =================================================================================================================================
R_WR_R9 = (0.425, 1.285, 0.090)                      # Pistole etwas tiefer und nach aussen geneigt: Seitenansicht 2.8 cm frei (R9: 0.4 cm)
AIM = (0.26, 1.0, 0.30)
L_UP, L_FORE = 0.305, 0.265
SH_R = np.array((0.182, 1.442, -0.004))
SH_L = np.array((-0.182, 1.442, -0.004))
EL_L = np.array((-0.236, 1.148, -0.062))
WR_L = np.array((-0.262, 0.896, 0.006))
HIP_R, KNEE_R, ANK_R = np.array((0.090, 0.965, 0.004)), np.array((0.104, 0.530, 0.012)), np.array((0.110, 0.098, -0.022))
HIP_L, KNEE_L, ANK_L = np.array((-0.090, 0.948, 0.004)), np.array((-0.128, 0.520, 0.072)), np.array((-0.160, 0.098, 0.018))
TOE_R = nrm((0.12, 0.0, 1.0))
TOE_L = nrm((-0.42, 0.0, 1.0))
BOOT_TOP = 0.372

POSE = {}


class PistolMap:
    """Pistolen-Koordinaten (Blender-lokal der pistol.glb: Lauf -y, oben +z) -> Spiel-Achsen, wie Runde 9."""

    def __init__(self, rot):
        self.R = np.array([[rot[i][j] for j in range(3)] for i in range(3)])
        self.Wb = np.array((R_WR_R9[0], -R_WR_R9[2], R_WR_R9[1]))
        self.WL = np.array(tuple(J9.WRIST_LOCAL))

    def __call__(self, P):
        P = np.atleast_2d(np.asarray(P, float))
        B = (P - self.WL) @ self.R.T + self.Wb
        return np.stack([B[:, 0], B[:, 2], -B[:, 1]], axis=1)


# =================================================================================================================================
# KOERPER: Mantel-Oberteil, Aermel und Hose als ein Netz
# =================================================================================================================================
TORSO_FOLDS = [
    # Ruecken: Zugfalten von den Schulterblaettern schraeg zum Guertel, Rinnen dazwischen
    ((0.050, 1.300, -0.121), (0.014, 1.112, -0.101), 0.0060, 0.010),
    ((-0.052, 1.296, -0.121), (-0.018, 1.110, -0.101), 0.0050, 0.009),
    ((0.118, 1.335, -0.104), (0.058, 1.118, -0.097), 0.0065, 0.013),
    ((-0.112, 1.318, -0.104), (-0.066, 1.116, -0.097), 0.0050, 0.012),
    ((0.088, 1.262, -0.118), (0.036, 1.128, -0.101), -0.0045, 0.008),
    ((-0.086, 1.255, -0.118), (-0.042, 1.128, -0.101), -0.0040, 0.008),
    ((0.150, 1.300, -0.080), (0.118, 1.140, -0.085), 0.0040, 0.012),
    # Seite unter dem erhobenen Arm: Zugfalten nach vorn und hinten
    ((0.150, 1.350, -0.030), (0.122, 1.150, -0.062), 0.0055, 0.011),
    ((0.152, 1.335, 0.030), (0.122, 1.160, 0.054), 0.0045, 0.010),
    # Stauchfalten ueber dem Guertel
    ((-0.100, 1.128, 0.088), (-0.010, 1.122, 0.098), 0.0030, 0.006),
    ((0.030, 1.134, 0.097), (0.105, 1.126, 0.086), 0.0032, 0.006),
    ((-0.090, 1.127, -0.095), (0.010, 1.121, -0.101), 0.0030, 0.006),
    ((0.040, 1.132, -0.100), (0.115, 1.130, -0.085), 0.0025, 0.006),
    # Zugfalten aus der Achsel zur Brust und zum Schulterblatt (beide Seiten), Stauchung ueber dem Guertel
    ((0.165, 1.372, 0.040), (0.070, 1.300, 0.112), 0.0050, 0.010),
    ((0.160, 1.340, 0.030), (0.085, 1.230, 0.104), 0.0040, 0.009),
    ((0.160, 1.380, -0.060), (0.080, 1.330, -0.118), 0.0050, 0.011),
    ((-0.165, 1.360, 0.040), (-0.075, 1.290, 0.110), 0.0040, 0.010),
    ((-0.160, 1.375, -0.058), (-0.082, 1.325, -0.117), 0.0045, 0.011),
    ((-0.120, 1.145, -0.090), (-0.020, 1.140, -0.100), 0.0028, 0.006),
    ((0.020, 1.150, -0.100), (0.110, 1.143, -0.088), 0.0026, 0.006),
    # Rueckennaht
    ((0.0, 1.470, -0.120), (0.0, 1.100, -0.101), -0.0024, 0.0028),
]


def coat_open(y):
    """Halbe Breite der Mantel-Oeffnung vorn (Justaucorps, offen getragen): oben am Hals schmal, zur Taille weiter."""
    return 0.034 + 0.030 * sst(1.46, 1.12, y)


def waistcoat_region(P):
    """1 in der Oeffnung vorn (dort liegt die Weste frei), 0 auf dem Mantel."""
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    a = coat_open(y)
    return (1.0 - sst(a - 0.0015, a + 0.0015, np.abs(x))) * sst(0.02, 0.05, z) * (1.0 - sst(1.50, 1.52, y))


def coat_front(P):
    """Mantel als eigene Lage: aussen 7 mm ueber der Weste, Kante mit Dicke an der Oeffnung."""
    return 0.0070 * (1.0 - waistcoat_region(P))


def torso_sdf(P):
    d = ellipsoid(P, (0, 1.300, -0.008), (0.146, 0.180, 0.110))                       # Brustkorb
    d = smin(d, ellipsoid(P, (0, 1.362, 0.026), (0.152, 0.084, 0.092)), 0.04)           # Brust
    d = smin(d, ellipsoid(P, (0, 1.350, -0.050), (0.150, 0.112, 0.070)), 0.04)          # Ruecken (Stoff glaettet die Blaetter)
    for s in (-1, 1):
        d = smin(d, ellipsoid(P, (s * 0.078, 1.372, -0.070), (0.064, 0.074, 0.048)), 0.05)   # Schulterblatt, mehr Volumen
        d = smin(d, round_cone(P, (s * 0.040, 1.490, -0.016), (s * 0.186, 1.466, -0.010), 0.044, 0.046), 0.040)  # Schulterlinie
        d = smin(d, round_box(P, (s * 0.150, 1.478, -0.012), (0.040, 0.018, 0.052), None, 0.016), 0.020)   # eckige Schulter
        d = smin(d, ellipsoid(P, (s * 0.066, 1.350, 0.050), (0.070, 0.070, 0.060)), 0.04)    # Brust, Stoffvolumen
    d = smin(d, ellipsoid(P, (0, 1.125, -0.002), (0.128, 0.110, 0.092)), 0.05)          # Taille, schmal
    d = smin(d, round_cone(P, (-0.004, 1.46, -0.006), (-0.004, 1.565, 0.000), 0.050, 0.044), 0.03)   # Halsansatz
    d = smin(d, ellipsoid(P, (0, 0.990, 0.0), (0.158, 0.100, 0.110)), 0.05)            # Becken
    yoke = 0.0030 * sst(1.418, 1.424, P[:, 1]) * sst(-0.04, -0.07, P[:, 2])                 # Schulterpasse hinten als Stufe
    return d - ridges(P, TORSO_FOLDS) - coat_front(P) - yoke


def arm_sdf(P, sh, el, wr, side):
    """Aermel: Deltamuskel, Oberarm, Ellenbogen, Unterarm bis zum Handgelenk, Stulpe mit offener Kante."""
    def r_up(t, th):
        r = 0.057 - 0.011 * t + 0.009 * gauss(t, 0.10, 0.16)
        r = r + 0.0050 * np.cos(34 * t + 0.8 * th) * gauss(t, 0.88, 0.10) * ang_gauss(th, 0.0, 0.9)   # Stauchung innen
        r = r + 0.0030 * np.sin(2.5 * np.pi * t + 2.0 * th + side) * sst(0.15, 0.4, t)                # Durchhang
        r = r + 0.0035 * ang_gauss(th, np.pi, 0.7) * gauss(t, 0.55, 0.2)                              # Trizeps
        return r

    def r_fore(t, th):
        r = 0.050 - 0.010 * t ** 1.2 + 0.004 * gauss(t, 0.18, 0.2) * ang_gauss(th, np.pi * 0.75, 1.0)
        r = r + 0.0065 * np.cos(44 * t + th) * gauss(t, 0.10, 0.10) * ang_gauss(th, 0.0, 1.1)         # Ellenbeuge
        r = r + 0.0050 * np.maximum(0.0, np.sin(36 * t + 1.3 * th)) * gauss(t, 0.50, 0.07)          # Stauchung ueber der Stulpe
        r = r + 0.0025 * np.sin(6 * t + 3 * th + side)
        return r

    d1, _ = limb(P, sh, el, wr - el, r_up)
    d2, g2 = limb(P, el, wr, sh - el, r_fore)
    d = smin(d1, d2, 0.022)
    d = smin(d, sphere(P, el, 0.047), 0.02)
    d = smin(d, sphere(P, sh + np.array((side * 0.004, 0.006, 0.0)), 0.053), 0.03)      # Deltamuskel
    u = g2["u"]
    return smax(d, np.dot(P - (wr - 0.040 * u), u), 0.004)                 # Aermel endet unter dem Aufschlag


def leg_sdf(P, hip, knee, ank, side):
    fwd = (0.0, 0.0, 1.0)

    def r_thigh(t, th):
        r = 0.081 - 0.024 * t ** 0.9 + 0.006 * gauss(t, 0.40, 0.3) * ang_gauss(th, 0.0, 1.2)
        r = r + 0.0040 * np.cos(62 * t) * gauss(t, 0.93, 0.06) * ang_gauss(th, np.pi, 0.8)          # Kniekehle
        r = r + 0.0030 * np.cos(3 * th + 4 * t + side)
        return r

    def r_shin(t, th):
        r = 0.052 + 0.010 * gauss(t, 0.22, 0.15) * ang_gauss(th, np.pi, 1.4)                         # Wade
        r = r + (0.0095 + 0.0045 * np.cos(5 * th + side * 1.7)) * gauss(t, 0.31, 0.055)               # Bausch ueber dem Stiefel
        r = r + 0.0040 * np.cos(75 * t + 2 * th) * gauss(t, 0.27, 0.06)
        r = r + 0.0040 * np.cos(60 * t) * gauss(t, 0.05, 0.06) * ang_gauss(th, np.pi, 0.8)           # Kniekehle
        r = r + 0.0025 * np.cos(2 * th + 3 * t + side)
        return r * (1 - 0.24 * sst(0.34, 0.42, t))                                                  # im Schaft eingesteckt

    d1, _ = limb(P, hip, knee, fwd, r_thigh)
    d2, _ = limb(P, knee, ank, fwd, r_shin)
    d = smin(d1, d2, 0.025)
    d = smin(d, sphere(P, knee, 0.054), 0.02)
    d = smin(d, ellipsoid(P, knee + np.array((0, 0.004, 0.034)), (0.030, 0.034, 0.020)), 0.012)   # Kniescheibe
    return d


def upper_sdf(P):
    d = torso_sdf(P)
    d = smin(d, arm_sdf(P, SH_R, POSE["el_r"], POSE["wr_r"], 1), 0.03)
    d = smin(d, arm_sdf(P, SH_L, EL_L, WR_L, -1), 0.03)
    return d


def legs_sdf(P):
    d = leg_sdf(P, HIP_R, KNEE_R, ANK_R, 1)
    d = smin(d, leg_sdf(P, HIP_L, KNEE_L, ANK_L, -1), 0.02)
    return smin(d, ellipsoid(P, (0, 0.975, 0.0), (0.158, 0.105, 0.110)), 0.05)


def body_sdf(P):
    return smin(upper_sdf(P), legs_sdf(P), 0.03)


def body_mats(C):
    m = (legs_sdf(C) < upper_sdf(C)).astype(int)
    wc = (waistcoat_region(C) > 0.5) & (m == 0) & (torso_sdf(C) < 0.012)
    return np.where(wc, 2, m)


def build_body():
    h = res(0.0040, 0.0070)
    V, Q = S.mesh_sdf(body_sdf, (-0.36, 0.05, -0.20), (0.56, 1.60, 0.22), h, verbose=True)
    finish_sdf("body", V, Q, [COAT, TROUSER, WAISTCOAT], body_mats, budget=res(30000, 20000),
               bright=[BRIGHT, BRIGHT, BRIGHT])


# --- Aufschlaege und Rueschen (wie der Aermel der Ich-Sicht: weiter Aufschlag, darunter helle Rueschenmanschette) --
def arm_frames():
    out = []
    for side, el, wr in ((1, POSE["el_r"], POSE["wr_r"]), (-1, EL_L, WR_L)):
        u = nrm(np.asarray(wr) - np.asarray(el))
        e1 = nrm(np.cross(u, (0.0, 0.0, 1.0)) if abs(u[2]) < 0.9 else np.cross(u, (1.0, 0, 0)))
        e2 = np.cross(u, e1)
        out.append((side, np.asarray(wr, float), u, e1, e2))
    return out


def cuff_sdf_for(wr, u, e1, e2, side):
    def f(P):
        t = (P - wr) @ u
        q = P - wr - np.outer(t, u)
        th = np.arctan2(q @ e2, q @ e1)
        # Aufschlag: weiter Trichter, aussen etwas hoeher (Schraegschnitt), mit Dicke an beiden Raendern
        top = -0.125 - 0.018 * np.cos(th - side * 0.6)
        r_out = 0.054 + 0.012 * sst(top, -0.010, t) + 0.0012 * np.cos(7 * th)
        rho = np.linalg.norm(q, axis=1)
        shell = np.maximum(np.abs(rho - (r_out - 0.0045)) - 0.0045, np.maximum(top - t, t + 0.010))
        rim_hi = np.sqrt((rho - r_out + 0.002) ** 2 + (t - top) ** 2) - 0.0060      # Wulst an der Oberkante
        rim_lo = np.sqrt((rho - r_out + 0.001) ** 2 + (t + 0.010) ** 2) - 0.0050      # Wulst am Mund
        return smin(smin(shell, rim_hi, 0.004), rim_lo, 0.003)
    return f


def build_cuffs():
    h = res(0.0018, 0.0035)
    m_btn = J9.M()
    for side, wr, u, e1, e2 in arm_frames():
        f = cuff_sdf_for(wr, u, e1, e2, side)
        c = wr - 0.07 * u
        V, Q = S.mesh_sdf(f, tuple(c - 0.12), tuple(c + 0.12), h)
        finish_sdf("cuff_%d" % side, V, Q, [COAT], budget=res(3000, 1500), bright=BRIGHT * 1.08)
        out = nrm(e1 * side * 0.6 - e2 * 0.8)                                     # zwei Knoepfe aussen am Aufschlag
        for k, t in enumerate((-0.085, -0.050)):
            p = wr + u * t + out * (0.067 - 0.004 * k)
            J9.blob(m_btn, J9.V(tuple(p)), J9.V(tuple(out)), 0.0075, 0.0035, 10, 5)
    J9.finish("cuff_buttons", m_btn, SILVER, sub=1)


def build_ruffles():
    """Rueschenmanschette: drei Lagen weicher Wellen, die aus dem Aufschlag ueber den Handschuh fallen."""
    for side, wr, u, e1, e2 in arm_frames():
        for L, (r0, ln, nw, ph) in enumerate(((0.036, 0.058, 9, 0.0), (0.041, 0.048, 10, 0.9), (0.046, 0.038, 11, 2.1))):
            rows, cols = 12, 132
            m = J9.M()
            grid = []
            for i in range(rows):
                t = i / (rows - 1)
                row = []
                for j in range(cols):
                    th = 2 * math.pi * j / cols
                    amp = 0.0015 + 0.0085 * t ** 1.2
                    wave = math.cos(nw * th + ph + 0.8 * math.sin(3 * th + L)) * amp
                    longer = 1.0 + 0.25 * math.cos(th - 1.0 + L)                       # unregelmaessige Laenge
                    rr = r0 + 0.020 * t + wave
                    a = -0.030 + (ln * longer + 0.030) * t
                    p = wr + u * a + (e1 * math.cos(th) + e2 * math.sin(th)) * rr
                    p = p + np.array((0.0, -1.0, 0.0)) * 0.016 * t ** 2                 # faellt nach unten
                    row.append(tuple(p))
                grid.append(row)
            m.grid(grid, wrap=True)
            J9.finish("ruffle_%d_%d" % (side, L), m, LINEN, solid=0.0011, offset=0.0, bright=BRIGHT * (1.0 - 0.05 * L))


# =================================================================================================================================
# KOPF UND HALS (lokal: Ursprung Kopfmitte, Blick +z)
# =================================================================================================================================
HEAD_C = np.array(tuple(J9.HEAD_C))
NECK_PIV = np.array(tuple(J9.NECK_PIV))
YAW = J9.HEAD_YAW
EYE_L = [np.array((s * 0.0295, 0.0010, 0.0640)) for s in (-1, 1)]


def head_to_game(P):
    q = np.atleast_2d(P) + HEAD_C - NECK_PIV
    c, s = math.cos(YAW), math.sin(YAW)
    return np.stack([q[:, 0] * c + q[:, 2] * s, q[:, 1], -q[:, 0] * s + q[:, 2] * c], axis=1) + NECK_PIV


def ear_sdf(P, s):
    a = math.radians(16)
    nout = np.array((s * math.cos(a), 0.0, math.sin(a)))
    up = nrm((0.0, 1.0, -0.22))
    wd = np.cross(nout, up)
    R = rot_cols(nout, up, wd)
    c = np.array((s * 0.071, -0.004, -0.014))
    e = ellipsoid(P, c + nout * 0.006, (0.0075, 0.031, 0.019), R)
    e = smin(e, ellipsoid(P, c + nout * 0.004 - up * 0.022, (0.0065, 0.010, 0.010), R), 0.006)       # Ohrlaeppchen
    e = smax(e, -ellipsoid(P, c + nout * 0.0125 + up * 0.003 + wd * 0.002, (0.0055, 0.021, 0.012), R), 0.0025)   # Muschel
    e = smin(e, ellipsoid(P, c + nout * 0.009 + up * 0.002 - wd * 0.006, (0.004, 0.014, 0.004), R), 0.003)       # Gegenleiste
    return e


def poly(vals, k):
    """Konvexer Block aus Ebenen (Werte n.p - o), Kanten weich mit Radius ~k."""
    d = vals[0]
    for v in vals[1:]:
        d = smax(d, v, k)
    return d


def head_sdf(P, ears=True):
    """Kopf aus wenigen grossen Flaechen (Runde 11): Schaedel, Brauenbogen, Wangenblock mit Kante am Jochbein und
    hohler Flaeche darunter, Kieferblock mit klarem Winkel und eckigem Kinn, schmale gerade Nase als Keil."""
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    ax = np.abs(x)
    d = ellipsoid(P, (0, 0.026, -0.014), (0.071, 0.088, 0.096))                                     # Schaedel
    d = smax(d, ax - 0.0675, 0.016)                                                                 # flache Schlaefen
    for s in (-1, 1):
        d = smin(d, round_cone(P, (0, 0.0215, 0.0790), (s * 0.047, 0.0195, 0.0600), 0.0098, 0.0058), 0.012)   # Brauenbogen
    # Wangenblock: Vorderflaeche, schraege Wangenebene, Seite mit Kante am Jochbein und hohler Flaeche darunter
    cheek = poly([z - 0.0780,
                  0.766 * ax + 0.643 * z - 0.0700,
                  ax - 0.0625 + 0.34 * np.maximum(-0.004 - y, 0.0),
                  y - 0.0100,
                  -y - 0.0660 + 0.70 * np.maximum(ax - 0.022, 0.0),
                  0.022 - z], 0.0060)
    d = smin(d, cheek, 0.012)
    for s in (-1, 1):
        d = smin(d, round_cone(P, (s * 0.0585, -0.0040, 0.0360), (s * 0.0650, -0.0070, -0.0040), 0.0050, 0.0042), 0.014)   # Jochbogen
    # Kieferblock: schmal, kurz, klarer Winkel, eckiges Kinn
    jaw = poly([0.9135 * ax + 0.4067 * z - 0.0452,
                -y - 0.26 * z - 0.0755,
                (-0.028 - 0.12 * (y + 0.010)) - z,
                z - 0.0830,
                0.8 * z - 0.6 * y - 0.1180,
                0.707 * ax + 0.707 * z - 0.0670,
                y + 0.0050], 0.0050)
    d = smin(d, jaw, 0.014)
    d = smin(d, ellipsoid(P, (0, -0.0550, 0.0575), (0.0245, 0.0200, 0.0245)), 0.012)             # Zahnbogen
    d = smin(d, ellipsoid(P, (0, -0.0835, 0.0740), (0.0130, 0.0100, 0.0090)), 0.008)             # Kinnspitze
    # Nase: gerader, schmaler Keil mit kleiner Spitze und knappen Fluegeln
    zd = 0.0835 + (0.0995 - 0.0835) * (0.0120 - y) / 0.0420
    nose = poly([0.819 * ax + 0.574 * (z - zd) + 0.0008,
                 -y - 0.0350,
                 y - 0.0140,
                 0.0640 - z], 0.0030)
    d = smin(d, nose, 0.006)
    d = smin(d, sphere(P, (0, -0.0275, 0.0985), 0.0052), 0.006)                                     # Nasenspitze
    for s in (-1, 1):
        d = smin(d, ellipsoid(P, (s * 0.0088, -0.0340, 0.0905), (0.0044, 0.0040, 0.0055)), 0.003)  # Nasenfluegel
        d = smax(d, -ellipsoid(P, (s * 0.0060, -0.0385, 0.0975), (0.0030, 0.0018, 0.0042)), 0.0012)   # Nasenloch
        d = smax(d, -ellipsoid(P, (s * 0.0230, -0.0440, 0.0790), (0.0032, 0.0120, 0.0035)), 0.006)   # Nasolabialfalte, leicht
    # Mund: flach und schmal, hinter der Linie Nase-Kinn
    d = smin(d, ellipsoid(P, (0, -0.0515, 0.0835), (0.0165, 0.0034, 0.0048)), 0.004)               # Oberlippe
    d = smin(d, ellipsoid(P, (0, -0.0600, 0.0815), (0.0140, 0.0036, 0.0048)), 0.004)               # Unterlippe
    d = smax(d, -ellipsoid(P, (0, -0.0556, 0.0870), (0.0175, 0.0008, 0.0070)), 0.0014)              # Mundspalte
    d = smax(d, -ellipsoid(P, (0, -0.0460, 0.0895), (0.0024, 0.0048, 0.0018)), 0.0015)              # Philtrum
    d = smax(d, -ellipsoid(P, (0, -0.0712, 0.0845), (0.0110, 0.0024, 0.0034)), 0.003)               # Kinnfurche
    # Augen: tief unter dem Brauenbogen, ruhige Lider
    for s in (-1, 1):
        e = EYE_L[(s + 1) // 2]
        d = smax(d, -ellipsoid(P, (e[0], 0.0025, 0.0805), (0.0175, 0.0122, 0.0145)), 0.007)        # Augenhoehle
        lid_u = smax(sphere(P, e, 0.0140), (e[1] + 0.0028 - 0.10 * s * (x - e[0]) + 3.0 * (x - e[0]) ** 2) - y, 0.0008)
        lid_l = smax(sphere(P, e, 0.0134), y - (e[1] - 0.0060 - 2.5 * (x - e[0]) ** 2), 0.0008)
        d = smin(d, lid_u, 0.0014)
        d = smin(d, lid_l, 0.0014)
        if ears:
            d = smin(d, ear_sdf(P, s), 0.004)
    # Hals mit Kopfwender und Nackenmuskel
    d = smin(d, round_cone(P, (0, -0.050, -0.024), (0, -0.180, -0.008), 0.045, 0.054), 0.02)
    for s in (-1, 1):
        d = smin(d, round_cone(P, (s * 0.050, -0.036, -0.024), (s * 0.013, -0.178, 0.040), 0.0110, 0.0100), 0.012)
        d = smin(d, round_cone(P, (s * 0.024, -0.060, -0.044), (s * 0.044, -0.185, -0.034), 0.015, 0.016), 0.016)
    d = smin(d, ellipsoid(P, (0, -0.124, 0.031), (0.0080, 0.015, 0.007)), 0.012)                   # Kehlkopf
    return d


# Low-Poly-Kopf: gesetztes Raster aus Laengen- und Breitenkreisen, dicht im Gesicht, duenn am Hinterkopf; jede Ecke wird
# entlang ihres Strahls auf die Kopfflaeche (head_sdf) gesetzt. So liegen Kanten auf Brauen, Nasenruecken, Lippen und Kinn.
HEAD_O = np.array((0.0, 0.004, -0.006))
HEAD_LAT = [-66, -58, -51, -45, -39, -33, -28, -23, -18.5, -14, -10, -6, -2, 2.5, 7, 12, 17, 23, 30, 39, 50, 63, 75, 84]
HEAD_NECK_Y = [-0.100, -0.122, -0.145]


def head_low_mesh(cols=36):
    fn = lambda P: head_sdf(P, ears=False)
    u = (np.arange(cols) + 0.5) / cols * 2 - 1                     # -1..1, 0 = vorn
    phi = math.pi * u * (0.50 + 0.50 * np.abs(u))                  # vorn dichter
    rows = []
    for yy in HEAD_NECK_Y[::-1]:                                   # Hals: waagerechte Strahlen
        O = np.tile((0.0, yy, -0.012), (cols, 1))
        D = np.stack([np.sin(phi), np.zeros(cols), np.cos(phi)], axis=1)
        rows.append(radial_hit(fn, O, D, 0.12))
    for lat in HEAD_LAT:
        th = math.radians(lat)
        O = np.tile(HEAD_O, (cols, 1))
        D = np.stack([np.sin(phi) * math.cos(th), np.full(cols, math.sin(th)), np.cos(phi) * math.cos(th)], axis=1)
        r = radial_hit(fn, O, D, 0.20)
        prev = rows[-1]
        low = r[:, 1] < prev[:, 1] + 0.006                        # Strahl faellt hinter den Hals: Zeile darf nicht umklappen
        if low.any():
            Oh = np.stack([np.zeros(low.sum()), prev[low, 1] + 0.010, np.full(low.sum(), -0.012)], axis=1)
            Dh = np.stack([np.sin(phi[low]), np.zeros(low.sum()), np.cos(phi[low])], axis=1)
            r[low] = radial_hit(fn, Oh, Dh, 0.12)
        rows.append(r)
    m = J9.M()
    m.grid([[tuple(p) for p in head_to_game(r)] for r in rows], wrap=True, cap1=True)
    return m


def build_head_low():
    m = head_low_mesh()
    ob = J9.finish("head", m, SKIN, bright=1.0)
    for s in (-1, 1):                                             # Ohren: kleine eigene Huelle, stark reduziert
        V, Q = S.mesh_sdf(lambda P: ear_sdf(P, s), (min(0, s * 0.10), -0.05, -0.05), (max(0, s * 0.10), 0.04, 0.03), 0.0018)
        finish_sdf("ear_%d" % s, head_to_game(V), Q, [SKIN], budget=90, bright=1.0)
    return ob


def build_head():
    if LOW:
        build_head_low()
    else:
        h = res(0.0014, 0.0026)
        V, Q = S.mesh_sdf(head_sdf, (-0.10, -0.195, -0.125), (0.10, 0.125, 0.13), h, verbose=True)
        finish_sdf("head", head_to_game(V), Q, [SKIN], budget=res(18000, 12000), bright=1.0)
    for i, e in enumerate(EYE_L):
        seg = (10, 6) if LOW else (20, 12)
        bpy.ops.mesh.primitive_uv_sphere_add(segments=seg[0], ring_count=seg[1], radius=0.0122)
        ob = bpy.context.active_object
        ob.name = "eye%d" % i
        g = head_to_game(e)[0]
        ob.location = (g[0], -g[2], g[1])
        ob.data.materials.append(J9.make_mat("eye%d" % i, EYE, 0.6))
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.create_uvsphere(bm, u_segments=8 if LOW else 16, v_segments=5 if LOW else 8, radius=0.0056,
                                  matrix=Matrix.Translation((0.0070 * math.sin(YAW), -0.0070 * math.cos(YAW), 0.0)))   # Hornhaut
        bm.to_mesh(ob.data)
        bm.free()
        for p in ob.data.polygons:
            p.use_smooth = True
        bpy.context.view_layer.update()
        ob.data.transform(ob.matrix_world)
        ob.matrix_world = Matrix.Identity(4)
        J9.OBJS.append(ob)


# --- Haar ------------------------------------------------------------------------------------------------------------------------
YCUT_A = np.radians([0, 40, 55, 63, 72, 84, 100, 118, 140, 160, 180])
YCUT_Y = np.array([0.078, 0.074, 0.040, -0.006, 0.012, 0.036, 0.040, 0.004, -0.040, -0.062, -0.070])


def ycut(phi):
    return np.interp(np.abs(phi), YCUT_A, YCUT_Y)


def hair_gamma(P):
    q = P - HAIR_O
    return np.arcsin(np.clip(q[:, 0] / np.maximum(np.linalg.norm(q, axis=1), 1e-9), -1, 1))


def hair_mass_sdf(P):
    phi = np.arctan2(P[:, 0], P[:, 2] + 0.012)
    y = P[:, 1]
    yc = ycut(phi)
    off = (0.003 + 0.009 * sst(-0.02, 0.07, y)) * (0.25 + 0.75 * sst(yc, yc + 0.025, y))
    g = hair_gamma(P)
    off = off + (0.0 if LOW else 0.0016) * np.cos(2 * np.pi * g / GAMMA_STEP) * sst(yc + 0.008, yc + 0.03, y)    # ruhige Rillen in Kammrichtung
    return smax(head_sdf(P, False) - off, ycut(phi) - y, 0.006)


HAIR_O = np.array((0.0, 0.020, -0.012))


def sph_dir(alpha, phi):
    return np.stack([np.sin(alpha) * np.sin(phi), np.cos(alpha), np.sin(alpha) * np.cos(phi)], axis=-1)


def surf_along(D, off):
    """Punkte auf der Kopfflaeche in Richtungen D (vom Schaedelmittelpunkt), um off nach aussen versetzt."""
    O = np.tile(HAIR_O, (len(D), 1))
    f = lambda Q: head_sdf(Q, False)                                       # noqa: E731
    Sp = radial_hit(f, O, D, 0.2)
    n = unit_grad(f, Sp)
    return Sp + n * np.asarray(off)[:, None], n


def resample(pts, n):
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    L = np.concatenate([[0], np.cumsum(seg)])
    t = np.linspace(0, L[-1], n)
    return np.stack([np.interp(t, L, pts[:, k]) for k in range(3)], axis=1)


def head_surface(y, phi, off):
    O = np.stack([np.zeros_like(y), y, np.full_like(y, -0.012)], axis=1)
    D = np.stack([np.sin(phi), np.zeros_like(y), np.cos(phi)], axis=1)
    Sp = radial_hit(head_sdf, O, D, 0.2)
    n = unit_grad(head_sdf, Sp)
    return Sp + n * off[:, None], n


def ribbon(m, pts, nrms, width, thick, sides=5):
    n = len(pts)
    T = np.gradient(pts, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    P = []
    for i in range(n):
        b = np.cross(T[i], nrms[i])
        b /= max(np.linalg.norm(b), 1e-9)
        nn = np.cross(b, T[i])
        row = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            row.append(pts[i] + b * (0.5 * width[i] * math.cos(a)) + nn * (0.5 * thick[i] * (math.sin(a) + 0.35 * math.sin(a) ** 2)))
        P.append(row)
    m.grid(P, wrap=True, cap0=True, cap1=True)


GAMMA_STEP = math.radians(8.0)


def comb_dir(gam, beta):
    """Kammrichtung: Laengenkreise mit dem Pol auf der x-Achse. gam seitlich (0 Mitte), beta von vorn (+) ueber den
    Scheitel (0) nach hinten (-)."""
    D = np.stack([np.full_like(beta, math.sin(gam)), math.cos(gam) * np.cos(beta), math.cos(gam) * np.sin(beta)], axis=-1)
    sx = np.abs(D[:, 0])
    D[:, 1] -= 0.75 * sx * np.maximum(-D[:, 2], 0.0) ** 0.8        # hinter dem Ohr faellt das Haar nach unten
    D[:, 1] += 0.25 * sx * np.maximum(D[:, 2], 0.0)                 # an der Schlaefe nach oben zurueckgestrichen
    return D / np.linalg.norm(D, axis=1)[:, None]


def comb_strand(gam, n_raw=120):
    """Punkte (Kopf-Oberflaeche) einer zurueckgekaemmten Straehne von der Haarlinie bis zum Nackenende."""
    beta = np.linspace(1.75, -2.75, n_raw)
    D = comb_dir(gam, beta)
    P0, _ = surf_along(D, np.zeros(len(D)))
    phi = np.arctan2(P0[:, 0], P0[:, 2] + 0.012)
    ok = P0[:, 1] > ycut(phi) + 0.002
    idx = np.nonzero(ok)[0]
    if len(idx) < 6:
        return None
    i0 = idx[0]
    i1 = i0
    while i1 + 1 < len(ok) and ok[i1 + 1]:
        i1 += 1
    return beta[i0:i1 + 1]


def build_hair():
    h = res(0.0016, 0.003)
    V, Q = S.mesh_sdf(hair_mass_sdf, (-0.105, -0.11, -0.13), (0.105, 0.135, 0.115), h)
    finish_sdf("hair_mass", head_to_game(V), Q, [HAIR], budget=res(7000, 3000), bright=0.82)
    rng = np.random.default_rng(938)
    m = J9.M()
    n = 13
    t = np.linspace(0, 1, n)
    for layer in ((0,) if LOW else (0, 1)):
        g0 = GAMMA_STEP * 0.5 * layer
        for gam in np.arange(-math.radians(70) + g0, math.radians(70.1), GAMMA_STEP):
            gam = gam + rng.normal(0, 0.012)
            bt = comb_strand(gam)
            if bt is None:
                continue
            if layer == 1:                                   # obere Lage beginnt etwas hinter der Haarlinie
                bt = bt[int(len(bt) * (0.04 + 0.05 * rng.random())):]
            bt = np.interp(t, np.linspace(0, 1, len(bt)), bt)
            D = comb_dir(gam, bt)
            side = abs(math.sin(gam))
            front = sst(0.0, 0.25, t) * (1 - sst(0.25, 0.6, t))
            lift = (0.0040 + 0.0030 * layer + (0.0060 + 0.003 * rng.random()) * front * (1 - side)
                    + (0.0015 + 0.003 * rng.random()) * np.sin(np.pi * t) + 0.0050 * sst(0.75, 1.0, t) ** 2)
            lift = lift * (0.45 + 0.55 * sst(0.0, 0.10, t))   # Ansatz liegt an der Haarlinie an
            pts, nr = surf_along(D, lift)
            tang = np.gradient(pts, axis=0)
            lat = np.cross(tang, nr)
            lat /= np.linalg.norm(lat, axis=1)[:, None]
            w0 = 0.030 + 0.008 * rng.random()
            nsub = 1 if LOW else 3
            for k in range(nsub):
                c = (k - 1) / 1.0 if nsub == 3 else 0.0
                ph = rng.random() * 6.28
                spread = c * (0.26 * w0 + 0.06 * w0 * sst(0.7, 1.0, t)) + 0.10 * w0 * np.sin(5.0 * t + ph) * sst(0.1, 0.4, t)
                p2 = pts + lat * spread[:, None] + nr * (0.0012 * (k == 1))
                mm = n - int(round(abs(c) * 2 * rng.random()))
                tt = np.linspace(0, 1, mm)
                width = (w0 * (1.0 if LOW else 0.42)) * (1 - 0.75 * tt ** 1.6) * (0.55 + 0.45 * sst(0.0, 0.12, tt))
                thick = 0.0030 * (1 - 0.7 * tt ** 1.5) * (0.35 + 0.65 * sst(0.0, 0.12, tt)) + 0.0005
                if LOW:                                       # wenige grosse Bueschel: grob abgetastet, dicker
                    ks = np.linspace(0, mm - 1, 6).astype(int)
                    ribbon(m, p2[ks], nr[ks], width[ks] * 0.95, thick[ks] * 1.8 + 0.0015, sides=4)
                else:
                    ribbon(m, p2[:mm], nr[:mm], width, thick)
    m.v = [tuple(r) for r in head_to_game(np.array(m.v))]
    J9.finish("hair", m, HAIR, bright=0.9)


# =================================================================================================================================
# HAENDE
# =================================================================================================================================
def chain_sdf(pts, radii, knuckle_dirs=None):
    def f(P):
        d = None
        for i in range(len(pts) - 1):
            e = round_cone(P, pts[i], pts[i + 1], radii[i], radii[i + 1])
            d = e if d is None else smin(d, e, 0.004)
        if knuckle_dirs is not None:
            for i in range(1, len(pts) - 1):
                d = smin(d, sphere(P, pts[i] + knuckle_dirs[i] * 0.0022, radii[i] * 1.02), 0.003)
        return d
    return f


# Pistolenhand in Pistolen-Koordinaten. Griffachse oben -> unten, Breite x, vorn = Richtung Lauf.
G_TOP = np.array((0.0, -0.008, -0.035))
G_BOT = np.array((0.0, 0.035, -0.120))
G_AX = nrm(G_BOT - G_TOP)
G_X = np.array((1.0, 0.0, 0.0))
G_F = -nrm(np.cross(G_X, G_AX))
G_R = rot_cols(G_X, G_F, G_AX)


def gp(s, u, v):
    return G_TOP + G_AX * s + G_X * u + G_F * v


def grip_sdf(P):
    return round_box(P, 0.5 * (G_TOP + G_BOT) + G_F * 0.0, (0.0165, 0.0160, 0.052), G_R, 0.006)


GRIP_FINGERS = [   # (s, [(u, v), ...] MCP, PIP, DIP, Spitze), Radien
    (0.040, [(0.031, -0.020), (0.027, 0.024), (0.002, 0.030), (-0.021, 0.017)], (0.0098, 0.0088, 0.0080, 0.0068)),
    (0.059, [(0.031, -0.022), (0.027, 0.020), (0.003, 0.028), (-0.019, 0.016)], (0.0095, 0.0086, 0.0078, 0.0066)),
    (0.077, [(0.028, -0.025), (0.025, 0.010), (0.006, 0.024), (-0.012, 0.018)], (0.0085, 0.0077, 0.0070, 0.0060)),
]
INDEX_PTS = [(0.026, 0.020, -0.040), (0.020, -0.022, -0.041), (0.015, -0.042, -0.046), (0.012, -0.055, -0.053)]
THUMB_PTS = [(-0.016, 0.042, -0.086), (-0.027, 0.013, -0.053), (-0.027, -0.015, -0.041), (-0.023, -0.035, -0.037)]
WJ_P = np.array((0.006, 0.088, -0.088))                # Handgelenk in Pistolen-Koordinaten
W0_P = np.array((0.010, 0.058, -0.094))


def grip_hand_sdf(P):
    fingers = []
    for s, uv, rr in GRIP_FINGERS:
        pts = [gp(s + 0.002 * i, u, v) for i, (u, v) in enumerate(uv)]
        outw = [nrm(np.array(p) - gp(s, 0, 0)) for p in pts]
        fingers.append((pts, rr, outw))
    ip = [np.array(p) for p in INDEX_PTS]
    fingers.append((ip, (0.0100, 0.0088, 0.0079, 0.0068), [np.array((1.0, 0, 0))] * 4))
    tp = [np.array(p) for p in THUMB_PTS]
    fingers.append((tp, (0.0130, 0.0108, 0.0095, 0.0080), [np.array((-1.0, 0, 0))] * 4))
    d = None
    for pts, rr, kd in fingers:
        e = chain_sdf(pts, rr, kd)(P)
        d = e if d is None else smin(d, e, 0.0035)
    # Mittelhand: von der Handwurzel zu den Grundgelenken, Handruecken auf der rechten Griffseite
    for pts, rr, kd in fingers[:4]:
        d = smin(d, round_cone(P, W0_P + np.array((0.010, -0.004, 0.006)), pts[0], 0.016, rr[0] * 1.08), 0.010)
        d = smin(d, sphere(P, pts[0] + kd[0] * 0.004, rr[0] * 1.05), 0.004)                    # Knoechel
    d = smin(d, round_cone(P, THUMB_PTS[0], THUMB_PTS[1], 0.017, 0.012), 0.008)                  # Daumenballen
    d = smin(d, ellipsoid(P, gp(0.062, 0.004, -0.030), (0.020, 0.017, 0.040), G_R), 0.010)      # Handflaeche am Rueckengriff
    d = smin(d, round_cone(P, gp(0.090, 0.020, -0.026), gp(0.078, 0.028, -0.024), 0.015, 0.011), 0.008)  # Kleinfingerballen
    d = smin(d, round_cone(P, W0_P, WJ_P, 0.026, 0.0245), 0.012)                                  # Handgelenk
    u = nrm(WJ_P - W0_P)
    d = smin(d, round_cone(P, WJ_P - u * 0.004, WJ_P + u * 0.030, 0.0275, 0.0300), 0.004)       # Stulpe des Handschuhs
    return smax(d, -(grip_sdf(P) + 0.0006), 0.0025)


def build_grip_hand(pm):
    h = res(0.0011, 0.002)
    V, Q = S.mesh_sdf(grip_hand_sdf, (-0.050, -0.075, -0.145), (0.052, 0.165, -0.018), h, verbose=True)
    finish_sdf("hand_r", pm(V), Q, [GLOVE], budget=res(6000, 5000), bright=1.45)


FREE_FINGERS = [   # MCP (x Daumenseite, y distal, z Handflaeche), Spreizung, Beugung MCP/PIP/DIP (Grad), Laengen, Radien
    ((0.026, 0.092, 0.000), 0.10, (24, 40, 22), (0.036, 0.022, 0.017), (0.0098, 0.0088, 0.0079, 0.0068)),
    ((0.008, 0.096, 0.000), 0.02, (28, 46, 26), (0.039, 0.024, 0.018), (0.0100, 0.0090, 0.0081, 0.0069)),
    ((-0.010, 0.093, 0.000), -0.06, (32, 52, 28), (0.037, 0.023, 0.017), (0.0096, 0.0086, 0.0078, 0.0066)),
    ((-0.027, 0.085, 0.001), -0.15, (38, 58, 32), (0.029, 0.018, 0.015), (0.0086, 0.0077, 0.0070, 0.0060)),
]


def free_finger_pts(mcp, spread, flex, lens):
    pts = [np.array(mcp, float)]
    A = 0.0
    for fl, L in zip(flex, lens):
        A += math.radians(fl)
        d = np.array((math.sin(spread) * math.cos(A), math.cos(spread) * math.cos(A), math.sin(A)))
        pts.append(pts[-1] + d * L)
    return pts


def free_hand_sdf(P):
    d = round_box(P, (0.0, 0.050, 0.001), (0.040, 0.046, 0.0125), None, 0.010)                   # Mittelhand
    d = smax(d, -ellipsoid(P, (-0.002, 0.052, 0.022), (0.022, 0.028, 0.0095)), 0.006)             # Hohlhand
    d = smin(d, round_cone(P, (0.020, 0.012, 0.006), (0.031, 0.050, 0.010), 0.016, 0.011), 0.010)  # Daumenballen
    d = smin(d, ellipsoid(P, (-0.030, 0.042, 0.006), (0.012, 0.032, 0.011)), 0.008)              # Kleinfingerballen
    d = smin(d, round_cone(P, (0, 0.010, 0.0), (0, -0.040, -0.002), 0.026, 0.025), 0.012)         # Handgelenk
    d = smin(d, round_cone(P, (0, -0.004, 0.0), (0, -0.036, -0.002), 0.0278, 0.0300), 0.004)       # Stulpe
    for mcp, sp, fl, ln, rr in FREE_FINGERS:
        pts = free_finger_pts(mcp, sp, fl, ln)
        kd = [np.array((0, 0, -1.0))] * 4
        d = smin(d, chain_sdf(pts, rr, kd)(P), 0.005)
        d = smin(d, sphere(P, np.array(mcp) + np.array((0, 0, -0.005)), rr[0] * 1.08), 0.004)    # Knoechel
    tp = [np.array((0.024, 0.020, 0.010))]
    for dv, L in (((0.55, 0.75, 0.45), 0.038), ((0.25, 0.78, 0.75), 0.030), ((-0.10, 0.60, 0.90), 0.024)):
        tp.append(tp[-1] + nrm(dv) * L)
    d = smin(d, chain_sdf(tp, (0.0135, 0.0108, 0.0095, 0.0080), [np.array((0, 0, -1.0))] * 4)(P), 0.008)
    return d


def free_hand_frame():
    yl = nrm(WR_L - EL_L)
    zl = np.array((1.0, 0.0, -0.40))
    zl = nrm(zl - yl * (zl @ yl))
    xl = np.cross(yl, zl)
    return rot_cols(xl, yl, zl)


def build_free_hand():
    h = res(0.0011, 0.002)
    V, Q = S.mesh_sdf(free_hand_sdf, (-0.050, -0.045, -0.030), (0.068, 0.200, 0.090), h, verbose=True)
    R = free_hand_frame()
    Vg = V @ R.T + WR_L
    finish_sdf("hand_l", Vg, Q, [GLOVE], budget=res(6000, 5000), bright=1.45)


# =================================================================================================================================
# STIEFEL
# =================================================================================================================================
def bucket_parts(P, knee, hip, ank):
    """Stulpe des Reitstiefels ueber dem Knie: weiter Eimer, vorn hoeher, oben umgeschlagen mit Wulst."""
    th_d = nrm(hip - knee)
    sh_d = nrm(knee - ank)
    b0 = knee - sh_d * 0.075
    b1 = knee + th_d * 0.085
    fwd = np.array((0.0, 0.0, 1.0))
    n_top = nrm(th_d - 0.45 * fwd)
    outer = round_cone(P, b0, b1, 0.060, 0.082)
    inner = round_cone(P, b0 + th_d * 0.02, b1 + th_d * 0.06, 0.050, 0.073)
    cut = (P - b1) @ n_top
    shell = smax(smax(outer, -inner, 0.002), cut, 0.002)
    c_top = b1 - n_top * 0.004
    q = P - c_top
    h = q @ n_top
    rad = np.linalg.norm(q - np.outer(h, n_top), axis=1)
    rim = np.sqrt((rad - 0.081) ** 2 + h ** 2) - 0.0065                        # umgeschlagener Rand
    fold = 0.0022 * np.cos(5 * np.arctan2(q[:, 0], q[:, 2] + 1e-9)) * sst(0.0, -0.05, h)   # weiche Knicke im Leder
    return smin(shell - fold, rim, 0.004), outer


def boot_parts(P, ank, toe, knee, hip=None):
    up = np.array((0.0, 1.0, 0.0))
    zf = toe
    xf = np.cross(up, zf)
    R = rot_cols(xf, up, zf)
    O = np.array((ank[0], 0.0, ank[2]))
    q = (P - O) @ R
    x, y, z = q[:, 0], q[:, 1], q[:, 2]
    s0 = 0.019 * (1 - sst(-0.005, 0.060, z))                                    # Hoehe der Sohlenunterkante (Absatz)
    sole_top = s0 + 0.011
    # Oberleder
    u = ellipsoid(q, (0, 0.060, -0.030), (0.041, 0.052, 0.045))                                  # Ferse
    shin = nrm(knee - ank)
    top = knee - shin * 0.05
    shaft, gs = limb(P, ank + np.array((0, 0.005, 0)), top, (0, 0, 1),
                     lambda t, th: (0.051 + 0.011 * t) * (1 + 0.06 * np.cos(2 * th))
                     + 0.0030 * np.cos(46 * t + 2 * th) * gauss(t, 0.12, 0.08)                     # Knoechelfalten
                     + 0.0018 * np.cos(30 * t + 3 * th) * gauss(t, 0.35, 0.12))                    # Schaft mit Stauchfalten
    u = smin(u, shaft, 0.03)
    u = smin(u, round_cone(q, (0, 0.092, -0.004), (0, 0.044, 0.112), 0.045, 0.031), 0.03)          # Spann
    u = smin(u, ellipsoid(q, (0, 0.040, 0.082), (0.047, 0.035, 0.050)), 0.025)                    # Ballen
    u = smin(u, ellipsoid(q, (0, 0.034, 0.135), (0.043, 0.029, 0.058)), 0.02)                     # Kappe
    # Spannfalten quer ueber dem Rist
    u = u - 0.0017 * np.cos(2 * np.pi * (z - 0.020) / 0.017) * gauss(z, 0.040, 0.030) * sst(0.060, 0.085, y) * gauss(x, 0.0, 0.035)
    # Fersenkappe: aufgesetztes Leder hinten mit Kante
    cap = ellipsoid(q, (0, 0.050, -0.040), (0.045, 0.040, 0.040))
    u = smin(u, smax(cap, y - 0.075 - 0.25 * (z + 0.040), 0.002), 0.002)
    u = smax(u, sole_top - 0.002 - y, 0.003)
    # Schaftoeffnung mit Rand
    st = gs["t"]
    if hip is not None:
        bk, _ = bucket_parts(P, knee, hip, ank)
        u = smin(u, bk, 0.012)
    # Sohle: Umriss des Fusses, etwas abgesetzt, mit Absatzblock
    heel2 = np.sqrt(x * x + (z + 0.032) ** 2) - 0.045
    toe2 = np.sqrt((x / 1.0) ** 2 + ((z - 0.128) / 1.25) ** 2) - 0.050
    waist = np.sqrt(x * x + np.maximum(np.maximum(-0.032 - z, z - 0.128), 0) ** 2) - 0.037
    f2 = smin(smin(heel2, toe2, 0.03), waist, 0.03) - 0.004
    slab = np.abs(y - (s0 + 0.0055)) - 0.0055
    sole = smax(f2, slab, 0.002)
    heel_blk = smax(smax(heel2 - 0.002, y - 0.020, 0.0), smax(-y, z - 0.004, 0.0), 0.002)
    sole = smin(sole, heel_blk, 0.002)
    # Riemen ueber dem Spann mit Schnalle
    sc = np.array((0.0, 0.088, 0.000))
    Rs = rot_cols((1, 0, 0), nrm((0, 1.0, -0.62)), np.cross((1, 0, 0), nrm((0, 1.0, -0.62))))
    qs = (q - sc) @ Rs
    rho = np.sqrt((qs[:, 0] / 1.0) ** 2 + (qs[:, 2] / 1.12) ** 2)
    strap = np.maximum(np.abs(rho - 0.051) - 0.0028, np.abs(qs[:, 1]) - 0.0085) - 0.0008
    buckle = round_box(qs, (0.054, 0.0, 0.010), (0.004, 0.012, 0.011), None, 0.0015)
    return u, sole, strap, buckle


def boot_sdf_for(ank, toe, knee, hip):
    def f(P):
        u, so, st, bu = boot_parts(P, ank, toe, knee, hip)
        return smin(smin(u, so, 0.002), np.minimum(st, bu), 0.0015)

    def mats(P):
        u, so, st, bu = boot_parts(P, ank, toe, knee, hip)
        return np.argmin(np.stack([u, so + 0.0005, st, bu]), axis=0)
    return f, mats


def build_boots():
    h = res(0.0022, 0.0040)
    for name, ank, toe, knee, hip in (("boot_r", ANK_R, TOE_R, KNEE_R, HIP_R), ("boot_l", ANK_L, TOE_L, KNEE_L, HIP_L)):
        f, mats = boot_sdf_for(ank, toe, knee, hip)
        lo = (ank[0] - 0.16, -0.004, ank[2] - 0.16)
        hi = (ank[0] + 0.16, knee[1] + 0.16, ank[2] + 0.24)
        V, Q = S.mesh_sdf(f, lo, hi, h, verbose=True)
        finish_sdf(name, V, Q, [BOOT, SOLE, LEATHER, SILVER], mats, budget=res(7000, 4000), bright=[1.5, 1.5, 1.3, 1.0])


def boot_outer_sdf(P):
    d = None
    for ank, knee, hip in ((ANK_R, KNEE_R, HIP_R), (ANK_L, KNEE_L, HIP_L)):
        _, o = bucket_parts(P, knee, hip, ank)
        d = o if d is None else np.minimum(d, o)
    return d


# =================================================================================================================================
# MANTELROCK, GUERTEL, REVERS, KNOEPFE, BEUTEL
# =================================================================================================================================
_YS = np.linspace(0.38, 1.12, 200)
_CRX = np.array([float(J9.ct_rx(y)) for y in _YS])
_CRZ = np.array([float(J9.ct_rz(y)) for y in _YS])
FOLDS10 = [  # Mittelwinkel (0 vorn, +x rechts, pi hinten), Drift je Meter abwaerts, Beginn, Hoehe, Breite
    (-2.95, 0.35, 1.07, 0.050, 0.15), (-2.42, -0.30, 1.07, 0.042, 0.13), (-1.92, 0.25, 0.98, 0.058, 0.20),
    (-1.32, -0.20, 0.92, 0.036, 0.16), (-0.78, 0.45, 0.90, 0.046, 0.18), (-0.30, 0.10, 0.86, 0.030, 0.12),
    (0.48, -0.35, 0.88, 0.040, 0.15), (0.98, 0.20, 0.95, 0.052, 0.19), (1.52, -0.15, 0.93, 0.030, 0.13),
    (2.06, 0.40, 1.05, 0.056, 0.17), (2.58, -0.25, 1.07, 0.044, 0.14), (3.06, 0.15, 1.07, 0.038, 0.12),
    (-2.70, 0.0, 1.02, -0.020, 0.06), (2.32, 0.1, 1.02, -0.018, 0.06),
    # Seitenfalten des Justaucorps: tief eingelegt unter einem Knopf an der Huefte
    (1.62, 0.05, 1.04, 0.070, 0.09), (1.80, 0.00, 1.04, -0.034, 0.045), (1.97, 0.08, 1.04, 0.072, 0.09),
    (-1.64, -0.05, 1.04, 0.068, 0.09), (-1.82, 0.00, 1.04, -0.032, 0.045), (-1.99, -0.08, 1.04, 0.074, 0.09),
    (0.75, 0.30, 0.80, 0.034, 0.10), (-0.95, -0.25, 0.75, 0.040, 0.11), (2.85, 0.20, 0.78, 0.030, 0.09),
]


def vent(y):
    return 0.17 * sst(0.0, 1.0, (1.02 - y) / 0.5) ** 0.9


def coat10(th, yn, off=0.0):
    """Mantelrock unter dem Guertel. th, yn Arrays gleicher Form; liefert (..., 3) Spiel-Achsen."""
    th = np.asarray(th, float)
    yn = np.asarray(yn, float)
    s = sst(0.0, 1.0, (0.95 - yn) / 0.62)
    sn, cs = np.sin(th), np.cos(th)
    left = np.maximum(0.0, -sn)
    back = np.maximum(0.0, -cs)
    rx = np.interp(yn, _YS, _CRX) * (1 + 0.16 * s * left * left + 0.08 * s)
    rz = np.interp(yn, _YS, _CRZ) * (1 + 0.10 * s * back)
    d = np.zeros_like(th) - 0.026 * sst(0.0, 1.0, (1.06 - yn) / 0.55)
    for c0, drift, y0, amp, w in FOLDS10:
        g = sst(0.0, 1.0, (y0 - yn) / 0.55)
        c = c0 + drift * np.maximum(0.0, y0 - yn)
        dp = (th - c + np.pi) % (2 * np.pi) - np.pi
        ww = w * (0.6 + 0.6 * g)
        d += amp * g ** 1.15 * np.exp(-(dp / ww) ** 2) * (1.0 + 0.45 * sst(0.75, 0.40, yn))
    g = sst(0.0, 1.0, (1.06 - yn) / 0.55)
    d += 0.006 * g * np.sin(17 * th + 3 * yn) + 0.004 * g * np.sin(29 * th - 5 * yn + 1)
    d += 0.004 * np.exp(-((yn - 1.12) / 0.03) ** 2) * np.cos(11 * th)
    d += off
    nx, nz = sn / rx, cs / rz
    nl = np.maximum(np.hypot(nx, nz), 1e-9)
    nx, nz = nx / nl, nz / nl
    x = rx * sn + nx * d
    z = -0.004 + rz * cs + nz * d
    mot = sst(0.0, 1.0, (0.92 - yn) / 0.52) ** 2                                   # Bewegung: Saum weht nach hinten links
    x += -0.050 * mot - 0.022 * mot * np.sin(2.1 * th + 0.4) - 0.04 * s * left
    z += -0.060 * mot * (0.45 + 0.55 * back) + 0.020 * s - 0.018 * mot * np.sin(3.3 * th + 1.2)
    hem = (0.030 * np.sin(2.3 * th + 0.7) + 0.015 * np.sin(5.3 * th + 2.1) - 0.012 + 0.075 * left ** 1.5
           + 0.018 * np.maximum(0.0, sn) * (1 - 0.6 * back))
    y = yn + hem * sst(0.0, 1.0, (1.0 - yn) / 0.6)
    return np.stack([x, y, z], axis=-1)


def push_out(Pts, margin):
    shp = Pts.shape
    P = Pts.reshape(-1, 3).copy()
    for _ in range(3):
        d = np.minimum(body_sdf(P), boot_outer_sdf(P))
        bad = d < margin
        if not bad.any():
            break
        g = unit_grad(lambda Q: np.minimum(body_sdf(Q), boot_outer_sdf(Q)), P[bad])
        P[bad] += g * (margin - d[bad])[:, None]
    return P.reshape(shp)


def front_edges(yn):
    s = sst(0.0, 1.0, (1.0 - yn) / 0.6)
    return 0.36 + 0.30 * s * s, -0.36 - 0.32 * s * s          # offen getragen: rechtes Vorderteil beginnt bei, linkes endet bei


def skirt_grid(panel, rows, cols, y0=0.40, y1=1.09, off=0.0):
    yn = np.linspace(y0, y1, rows)[:, None]
    u = np.linspace(0, 1, cols)[None, :]
    a_r, b_l = front_edges(yn)
    if panel == "r":
        t0, t1 = a_r, np.pi - vent(yn)
        extra = 0.0
    else:
        t0, t1 = -np.pi + vent(yn), b_l
        extra = 0.0
    th = t0 + (t1 - t0) * u
    P = coat10(th, yn + 0 * u, off + extra)
    return push_out(P, 0.010 + off)


def grid_to_m(P, m=None, flip=False):
    m = m or J9.M()
    m.grid([[tuple(p) for p in row] for row in P], flip=flip)
    return m


def build_skirt():
    rows, cols = res(46, 40), res(62, 50)
    ax = [J9.V(0, y, 0) for y in np.linspace(0.4, 1.1, 20)]
    for pn in ("l", "r"):
        P = skirt_grid(pn, rows, cols)
        J9.finish("coat_" + pn, grid_to_m(P), COAT, solid=0.007, offset=-1.0, axis=ax, bright=BRIGHT)
        Ph = skirt_grid(pn, 6, cols, 0.40, 0.475, off=0.0035)
        J9.finish("coat_hem_" + pn, grid_to_m(Ph), COAT, solid=0.006, offset=1.0, axis=ax, bevel=0.0012, bright=BRIGHT * 1.08)
        # Paspel an Vorderkante und Schlitz
        m = J9.M()
        for edge in (0, -1):
            pts = [J9.V(tuple(p)) for p in P[:, edge]]
            J9.tube(m, J9.crpath(pts[::3], 40), [(0.0040, 0.0040)] * 40, 6, up=J9.V(0, 0, 1))
        J9.finish("coat_edge_" + pn, m, COAT, bright=BRIGHT * 1.18)


def torso_point(th, y, off=0.0):
    th = np.atleast_1d(np.asarray(th, float))
    y = np.broadcast_to(np.asarray(y, float), th.shape).astype(float)
    O = np.stack([np.zeros_like(th), y, np.zeros_like(th)], axis=1)
    D = np.stack([np.sin(th), np.zeros_like(th), np.cos(th)], axis=1)
    Sp = radial_hit(torso_sdf, O, D, 0.4)
    n = unit_grad(torso_sdf, Sp)
    off = np.asarray(off, float).reshape(-1, 1) if np.ndim(off) else off
    return Sp + n * off, n


def build_belt_and_front():
    BY = (1.035, 1.105)
    rows = []
    for yn in np.linspace(BY[0], BY[1], 6):
        th = np.linspace(-np.pi, np.pi, 120, endpoint=False)
        bulge = 0.0025 * math.sin(math.pi * (yn - BY[0]) / (BY[1] - BY[0]))
        p, _ = torso_point(th, yn, 0.0)
        # Rock und Guertel muessen ueber dem Koerper liegen: Abstand zum Rockansatz
        sk = coat10(th, np.full_like(th, 1.07))
        rr = np.maximum(np.hypot(p[:, 0], p[:, 2]), np.hypot(sk[:, 0], sk[:, 2])) + 0.010 + bulge
        rows.append(np.stack([rr * np.sin(th), np.full_like(th, yn), rr * np.cos(th)], axis=1))
    m = J9.M()
    m.grid([[tuple(q) for q in r] for r in rows], wrap=True)
    ax = [J9.V(0, y, 0) for y in np.linspace(0.9, 1.2, 8)]
    J9.finish("belt", m, LEATHER, solid=0.009, offset=1.0, bevel=0.0015, axis=ax, bright=1.3)
    # einfache Schnalle: Rahmen mit abgerundeten Ecken und Dorn
    bp = rows[3][60] + np.array((0, 0, 0.010))
    def buckle_sdf(P):
        q = P - bp
        fr = round_box(q, (0, 0, 0), (0.026, 0.030, 0.003), None, 0.003)
        fr = smax(fr, -round_box(q, (0, 0, 0), (0.017, 0.021, 0.02), None, 0.004), 0.001)
        prong = round_cone(q, (0.0, 0.0, 0.004), (0.020, 0.0, 0.004), 0.0022, 0.0018)
        return np.minimum(fr, prong)
    V, Q = S.mesh_sdf(buckle_sdf, tuple(bp - 0.04), tuple(bp + 0.04), res(0.0008, 0.0016))
    finish_sdf("buckle", V, Q, [SILVER], budget=res(1200, 600), bright=1.0)
    m = J9.M()
    for i, yn in enumerate(np.linspace(1.445, 1.135, 9)):                    # eine Knopfreihe an der rechten Mantelkante
        if abs(yn - 1.07) < 0.04:
            continue
        a_ = coat_open(yn) + 0.014
        th = math.asin(min(0.9, a_ / 0.13))
        p, n = torso_point(th, yn, 0.0075)
        J9.blob(m, J9.V(tuple(p[0])), J9.V(tuple(n[0])), 0.0072, 0.0036, 10, 6)
    for sx in (-1, 1):                                                     # Knoepfe ueber den Seitenfalten
        th = sx * 1.80
        a_ = coat10(np.array([th]), np.array([1.035]), 0.012)[0]
        n = np.array((math.sin(th), 0.0, math.cos(th)))
        J9.blob(m, J9.V(tuple(a_)), J9.V(tuple(n)), 0.0080, 0.0038, 10, 6)
    J9.finish("buttons", m, SILVER, sub=1)
    m = J9.M()                                                             # Knopfloecher an der linken Kante (Tuch, dunkler)
    for yn in np.linspace(1.445, 1.135, 9):
        if abs(yn - 1.07) < 0.04:
            continue
        a_ = coat_open(yn) + 0.013
        th = -math.asin(min(0.9, a_ / 0.13))
        p, n = torso_point(th, yn, 0.0068)
        c = p[0]
        J9.tube(m, J9.crpath([J9.V(tuple(c + np.array((0.010, 0, 0)))), J9.V(tuple(c - np.array((0.010, 0, 0))))], 4),
                [(0.0022, 0.0022)] * 4, 6, up=J9.V(0, 1, 0))
    J9.finish("buttonholes", m, tuple(int(k * 0.55) for k in COAT), bright=BRIGHT)
    m = J9.M()                                                             # kleine Westenknoepfe in der Mitte
    for yn in np.linspace(1.43, 1.12, 11):
        if abs(yn - 1.07) < 0.04:
            continue
        p, n = torso_point(0.0, yn, 0.0035)
        J9.blob(m, J9.V(tuple(p[0])), J9.V(tuple(n[0])), 0.0045, 0.0025, 8, 5)
    J9.finish("waistcoat_buttons", m, SILVER, sub=1, bright=0.85)


def build_waistcoat_skirt():
    """Lange Weste: Schoesse unter dem offenen Mantel bis zur Mitte des Oberschenkels."""
    rows, cols = res(20, 12), res(36, 20)
    yn = np.linspace(0.74, 1.07, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None, :]
    a_r, b_l = front_edges(yn)
    th = u * (np.abs(a_r) + 0.30)
    P = coat10(th, yn + 0 * u, -0.014)
    split = 0.010 * sst(0.92, 0.80, yn) * np.sign(u)                       # unten leicht geteilt
    P[..., 0] += split
    P = push_out(P, 0.006)
    J9.finish("waistcoat_skirt", grid_to_m(P), WAISTCOAT, solid=0.005, offset=-1.0,
              axis=[J9.V(0, y, 0) for y in np.linspace(0.7, 1.1, 8)], bright=BRIGHT)


def build_jabot():
    """Halstuch mit schlichtem Jabot: helles Leinen, drei gestufte Lagen mit weichen Wellen."""
    for L in range(3):
        y0, y1 = 1.515 - 0.004 * L, 1.395 - 0.020 * L
        rows, cols = 14, 24
        grid = []
        for i in range(rows):
            t = i / (rows - 1)
            y = y0 + (y1 - y0) * t
            w = 0.016 + 0.020 * t + 0.004 * L
            row = []
            for j in range(cols):
                v = j / (cols - 1) * 2 - 1
                p, n = torso_point(0.0, y, 0.0)
                p = p[0]
                x = v * w
                z = p[2] + 0.010 + 0.006 * L - 0.012 * v * v + (0.0020 + 0.0045 * t) * math.cos(9 * v + 2.0 * L)
                row.append((x + 0.002 * math.sin(3 * t + L), y - 0.004 * v * v * t, z))
            grid.append(row)
        m = J9.M()
        m.grid(grid)
        J9.finish("jabot_%d" % L, m, LINEN, solid=0.0012, offset=0.0, bright=BRIGHT * (1.0 - 0.04 * L))


# =================================================================================================================================
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    pistol, rot = J9.pistol_objects(R_WR_R9, AIM)
    pm = PistolMap(rot)
    wj = pm(WJ_P)[0]
    u = nrm(pm(WJ_P + nrm(WJ_P - W0_P) * 0.02)[0] - wj)
    POSE["wr_r"] = wj + u * 0.012
    POSE["el_r"] = ik(SH_R, POSE["wr_r"], L_UP, L_FORE, (0.35, -1.0, -0.25))
    log("Ellenbogen rechts", np.round(POSE["el_r"], 3), "Handgelenk", np.round(POSE["wr_r"], 3))
    if want("koerper"):
        build_body()
    if want("kopf"):
        build_head()
    if want("haar"):
        build_hair()
    if want("haende"):
        build_grip_hand(pm)
        build_free_hand()
    if want("stiefel"):
        build_boots()
    if want("mantel"):
        build_skirt()
        build_belt_and_front()
        build_waistcoat_skirt()
        build_jabot()
        J9.build_collar()
    if want("aermel"):
        build_cuffs()
        build_ruffles()
    if want("hut"):
        J9.build_hat()
    objs = J9.OBJS + pistol
    if LOW:
        objs = lowpoly(objs)
    log("DREIECKE erhoben", J9.tri_count(objs), "Teile", len(objs))
    out = os.environ.get("JAEGER_AUS", os.path.join(HERE, "jaeger11_erhoben.glb"))
    J9.export(objs, out)


main()
