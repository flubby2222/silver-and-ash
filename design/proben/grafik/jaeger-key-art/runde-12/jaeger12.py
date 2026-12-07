"""Jaeger Runde 12 (Issue #938): die Form der Low-Poly-Hauptfigur fertig machen. Nur Form, Texturen folgen in der naechsten Runde.

Leitlinie (Urteil zu Runde 11 und Ergaenzungen des Menschen): klare, flache Flaechen, saubere Silhouette, wenige gut gesetzte
Dreiecke. Was eine Textur besser traegt (Knoepfe, Naehte, Augen, Mund, kleine Stofffalten), wird nicht modelliert.
Kein Decimate mehr: jedes sichtbare Teil ist ein gesetztes Raster (Ringe, Profile, Streifen, Karten); nur Haende und
Stiefel entstehen noch als Distanzfeld und werden per QuadriFlow in saubere Vierecke umgelegt.

Alles per Skript:  blender --background --python jaeger12.py
  JAEGER_KOPF=A|B|C   Kopfvariante (Standard C, siehe HEAD_VAR)
  JAEGER_TEIL=...      nur diese Teile bauen (koerper, kopf, haar, haende, stiefel, mantel, aermel, hut)
  JAEGER_AUS=pfad.glb  Ausgabedatei (Standard jaeger12_erhoben.glb)
Achsen: gerechnet wird in Spiel-Achsen (x rechts, y oben, z vorn), Blender-Punkt = (x, -z, y).

Uebernommen aus Runde 11 (jaeger11.py, ohne dessen main()): Pose, Pistole aus dem Spiel, Haende, Stiefel-Distanzfeld,
Rumpfform als Messkoerper, Mantelrock-Verlauf. Neu in Runde 12: Kopf, Haar, Rumpf, Arme, Beine, Aufschlaege, Rueschen,
Jabot, Kragen, Guertel, Hut, Mantelfarbe.
"""

import math
import os
import time
import types

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
T0 = time.time()


def load_r11():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-11", "jaeger11.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nmain()")]
    mod = types.ModuleType("jaeger11")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J11 = load_r11()
J9 = J11.J9
V = J9.V
nrm, sst = J11.nrm, J11.sst
ONLY = os.environ.get("JAEGER_TEIL", "")
KOPF = os.environ.get("JAEGER_KOPF", "C")

# Farben: Mantel jetzt dunkelblau wie der Aermel der Ich-Sicht (tools/models/arm.py, NAVY_C mit Faltenlicht im Mittel
# etwa 46, 51, 73). Mit der Aufhellung BRIGHT = 1,55 der Probebuehne ergibt COAT unten diesen Ton.
BRIGHT = J9.BRIGHT
COAT = (30, 33, 48)
SKIN, HAIR, LEATHER, BOOT = J9.SKIN, J9.HAIR, J9.LEATHER, J9.BOOT
SILVER, TROUSER, FELT, BAND = J9.SILVER, J9.TROUSER, J9.FELT, J9.BAND
LINEN, WAISTCOAT = J11.LINEN, J11.WAISTCOAT
J11.COAT = COAT


def log(*a):
    print("[%6.1fs]" % (time.time() - T0), *a, flush=True)


def want(part):
    return not ONLY or part in ONLY.split(",")


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def finish_multi(name, verts, faces, mat_idx, colors, brights):
    """Netz mit mehreren Materialien (Spiel-Achsen) -> Blender-Objekt, glatt schattiert."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([(x, -z, y) for (x, y, z) in verts], [], [tuple(f) for f in faces])
    me.validate()
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for i, (c, b) in enumerate(zip(colors, brights)):
        me.materials.append(J9.make_mat("%s_%d" % (name, i), tuple(min(255, k * b) for k in c)))
    me.polygons.foreach_set("material_index", np.asarray(mat_idx, np.int32))
    for p in me.polygons:
        p.use_smooth = True
    J9.OBJS.append(ob)
    return ob


def quad_grid_faces(rows, cols, base=0, wrap=False):
    F = []
    for r in range(rows - 1):
        for c in range(cols if wrap else cols - 1):
            c2 = (c + 1) % cols
            F.append((base + r * cols + c, base + r * cols + c2, base + (r + 1) * cols + c2, base + (r + 1) * cols + c))
    return F


# =================================================================================================================================
# KOPF: schlichte Ringe (lokal: Ursprung Kopfmitte, Blick +z). Kiefer und Kinn kantig, Nase als Keil (nur die Mittelspalte tritt
# vor), Augenpartie als flache Mulde unter der Stirn. Keine Augen, kein Mund: das malt die Textur.
# Zeile: (y, Breite vorn, Breite hinten, Tiefe vorn, Tiefe hinten, Eckigkeit p, Nase, Mulde)
# =================================================================================================================================
ROWS_B = [
    (-0.190, 0.049, 0.049, 0.032, 0.064, 2.0, 0.0, 0.0),     # Hals unten (steckt im Kragen)
    (-0.140, 0.047, 0.047, 0.033, 0.064, 2.0, 0.0, 0.0),
    (-0.106, 0.050, 0.047, 0.042, 0.066, 2.2, 0.0, 0.0),     # Kehle
    (-0.088, 0.056, 0.048, 0.068, 0.068, 3.8, 0.0, 0.0),     # Unterkante Kinn und Kiefer
    (-0.070, 0.060, 0.052, 0.082, 0.074, 3.6, 0.0, 0.0),     # Kinn, Kieferwinkel
    (-0.045, 0.060, 0.057, 0.086, 0.084, 2.6, 0.002, 0.0),   # Mund
    (-0.022, 0.065, 0.064, 0.083, 0.094, 2.6, 0.025, 0.0),   # Nasenspitze
    (0.002, 0.068, 0.068, 0.079, 0.102, 2.6, 0.014, 0.010),  # Augen
    (0.024, 0.069, 0.069, 0.090, 0.107, 2.6, 0.001, 0.0),    # Brauen
    (0.055, 0.069, 0.070, 0.081, 0.110, 2.4, 0.0, 0.0),      # Stirn
    (0.088, 0.059, 0.062, 0.060, 0.098, 2.2, 0.0, 0.0),
    (0.106, 0.040, 0.044, 0.036, 0.068, 2.0, 0.0, 0.0),
]
ROWS_A = [ROWS_B[i] for i in (0, 2, 3, 4, 5, 6, 7, 8, 9)] + [(0.098, 0.052, 0.055, 0.050, 0.086, 2.1, 0.0, 0.0)]
HEAD_VAR = {
    "A": dict(cols=[0, 18, 42, 75, 110, 150, 180], rows=ROWS_A, eye=18, sharp=False, text="A: 12 Spalten, 10 Ringe"),
    "B": dict(cols=[0, 12, 30, 52, 80, 110, 140, 165, 180], rows=ROWS_B, eye=30, sharp=False,
              text="B: 16 Spalten, 12 Ringe"),
    "C": dict(cols=[0, 12, 30, 52, 80, 110, 140, 165, 180], rows=ROWS_B, eye=30, sharp=True,
              text="C: wie B, harte Kanten ab 46 Grad (Nase, Kinn, Ohr)"),
}
HEAD_TOP = 0.116


def head_angles(cols):
    return list(cols) + [-c for c in reversed(cols[1:-1])]


def ring_point(row, phi_deg, eye_col=None, features=True, nose_col=None):
    y, wf, wb, zf, zb, p, nose, eye = row
    ph = math.radians(phi_deg)
    s, c = math.sin(ph), math.cos(ph)
    e = 2.0 / p
    w = wb + (wf - wb) * (c + 1) / 2
    x = w * math.copysign(abs(s) ** e, s)
    z = zf * abs(c) ** e if c >= 0 else -zb * abs(c) ** e
    if features and abs(phi_deg) < 1e-6:
        z += nose
    if features and nose_col is not None and abs(abs(phi_deg) - nose_col) < 1e-6:
        z += 0.30 * nose - 0.3 * eye                         # Nasenflanke: der Keil hat zwei Seiten
    if features and eye_col is not None and abs(abs(phi_deg) - eye_col) < 1e-6:
        z -= eye
    return (x, y, z)


def head_surface(y, phi_deg, var):
    """Punkt der Kopfflaeche ohne Nase und Mulde, zwischen den Ringen linear (fuer das Haar)."""
    rows = var["rows"] + [(HEAD_TOP, 0.0, 0.0, 0.0, 0.0, 2.0, 0.0, 0.0)]
    ys = [r[0] for r in rows]
    y = min(max(y, ys[0]), ys[-1])
    vals = [float(np.interp(y, ys, [r[k] for r in rows])) for k in range(1, 6)]
    return ring_point((y, *vals, 0.0, 0.0), phi_deg, features=False)


def ear_mesh(m, s):
    """Ohr als flacher Keil: acht Ecken, sechs Flaechen."""
    c = np.array((s * 0.0, -0.006, -0.016))
    outline = [(0.024, -0.002), (0.027, -0.034), (-0.022, -0.022), (-0.028, -0.002)]       # (y, z) relativ zu c
    xin, xout = 0.062, 0.073
    inner = [m.add((s * xin, c[1] + yy, c[2] + zz)) for yy, zz in outline]
    outer = [m.add((s * xout, c[1] + yy * 0.86, c[2] + zz * 0.86 - 0.002)) for yy, zz in outline]
    for k in range(4):
        k2 = (k + 1) % 4
        m.f.append((inner[k], inner[k2], outer[k2], outer[k]))
    m.f.append(tuple(outer[::-1]))
    m.f.append(tuple(inner))


def build_head(var):
    angles = head_angles(var["cols"])
    rows = [[ring_point(r, a, var["eye"], nose_col=var["cols"][1]) for a in angles] for r in var["rows"]]
    m = J9.M()
    m.grid(rows, wrap=True, cap1=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, HEAD_TOP, z - 0.012)
    for s in (-1, 1):
        ear_mesh(m, s)
    m.v = [tuple(p) for p in J11.head_to_game(np.array(m.v))]
    ob = J9.finish("head", m, SKIN, bright=1.0)
    if var["sharp"]:
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        for e in bm.edges:                                   # harte Kante, wo zwei Flaechen staerker als 46 Grad knicken
            if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(46):
                e.smooth = False
        bm.to_mesh(ob.data)
        bm.free()
    return ob


# =================================================================================================================================
# HAAR: eine Haarkappe als Raster bis zur Haarlinie, darueber wenige zurueckgekaemmte Straehnen-Karten (je drei Ecken quer:
# Rand, erhabene Mitte, Rand). Die Karten haengen hinten ueber den Nacken hinaus und geben dort die Silhouette.
# =================================================================================================================================
HAIR_C = np.array((0.0, -0.010, -0.015))
HAIR_O = np.array((0.0, 0.020, -0.012))


def hair_cap_rows(var, cols=20, ts=(0.0, 0.22, 0.45, 0.68, 0.86, 1.0)):
    phis = [360.0 * k / cols - 180.0 for k in range(cols)]
    rows = []
    for t in ts:
        row = []
        for ph in phis:
            yc = float(J11.ycut(np.array([math.radians(ph)]))[0])
            y = 0.110 - (0.110 - yc) * t ** 1.1
            p = np.array(head_surface(y, ph, var))
            k = 0.12 * (1 - t) + 0.035 * t - 0.025 * max(0.0, t - 0.86) / 0.14
            row.append(HAIR_C + (p - HAIR_C) * (1 + k))
        rows.append(row)
    # Haarlinie mit Dicke: die letzte Reihe biegt unter die Kopfhaut zurueck, so endet die Kappe mit einer Kante statt Papier
    rows.append([HAIR_C + (q - HAIR_C) * (1 - 0.012 / (1 + 0.012)) for q in rows[-1]])
    return rows


def build_hair(var):
    rows = hair_cap_rows(var)
    m = J9.M()
    m.grid([[tuple(p) for p in r] for r in rows], wrap=True, cap0=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, HEAD_TOP + 0.016, z)
    cap_v = np.array(m.v)
    bvh = BVHTree.FromPolygons([tuple(p) for p in cap_v], [tuple(f) for f in m.f])
    m.v = [tuple(p) for p in J11.head_to_game(cap_v)]
    J9.finish("hair_mass", m, HAIR, bright=0.86)

    mc = J9.M()
    betas = np.linspace(1.15, -2.9, 90)
    gams = np.radians(np.linspace(-64, 64, 11))
    for gi, gam in enumerate(gams):
        D = J11.comb_dir(gam, betas)
        pts, nrs = [], []
        for d in D:
            loc, n, _, _ = bvh.ray_cast(tuple(HAIR_O), tuple(d), 0.3)
            if loc is None:
                if pts:
                    break
                continue
            p = np.array(loc)
            n = np.array(n)
            if n @ (p - HAIR_O) < 0:
                n = -n
            pts.append(p)
            nrs.append(n)
        if len(pts) < 6:
            continue
        pts, nrs = np.array(pts), np.array(nrs)
        seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
        L = np.concatenate([[0], np.cumsum(seg)])
        ns = 6
        tt = np.linspace(0, L[-1] * 0.98, ns)
        P = np.stack([np.interp(tt, L, pts[:, k]) for k in range(3)], axis=1)
        N = np.stack([np.interp(tt, L, nrs[:, k]) for k in range(3)], axis=1)
        N /= np.linalg.norm(N, axis=1)[:, None]
        tip_dir = nrm(P[-1] - P[-2] + np.array((0.0, -0.5, 0.0)) * np.linalg.norm(P[-1] - P[-2]))
        tail = P[-1] + tip_dir * (0.012 + 0.006 * (gi % 2))
        P = np.vstack([P, tail])
        N = np.vstack([N, N[-1]])
        u = np.linspace(0, 1, len(P))
        lift = 0.0012 + 0.0040 * sst(0.0, 0.3, u) + 0.0035 * u ** 2
        P = P + N * lift[:, None]
        T = np.gradient(P, axis=0)
        lat = np.cross(T, N)
        lat /= np.linalg.norm(lat, axis=1)[:, None]
        width = 0.030 * (0.55 + 0.45 * sst(0.0, 0.25, u)) * (1 - 0.6 * u ** 1.4)
        ridge = 0.0030 * (1 - 0.6 * u) * sst(0.0, 0.25, u)
        grid = [[tuple(p - l * w / 2), tuple(p + n * r), tuple(p + l * w / 2)] for p, l, n, w, r in zip(P, lat, N, width, ridge)]
        mc.grid(grid)
    mc.v = [tuple(p) for p in J11.head_to_game(np.array(mc.v))]
    J9.finish("hair_cards", mc, HAIR, bright=0.90)


# =================================================================================================================================
# RUMPF, ARME, BEINE: Ringe und Roehren. Die Form misst der Rumpf am Distanzfeld aus Runde 11, aber ohne Stofffalten.
# Vorn liegt die Weste frei: zwei Spalten sitzen genau auf der Mantelkante, der Mantel steht dort 7 mm vor.
# =================================================================================================================================
J11.ridges = lambda P, folds: np.zeros(len(P))
J11.coat_front = lambda P: np.zeros(len(P))
TORSO_Y = [0.90, 0.98, 1.05, 1.12, 1.20, 1.28, 1.36, 1.42, 1.465, 1.495, 1.515]


def build_torso():
    rows, mats_rows, nc = [], [], None
    for y in TORSO_Y:
        step = 1.11 <= y <= 1.47
        zf = J11.radial_hit(J11.torso_sdf, np.array([[0.0, y, 0.0]]), np.array([[0.0, 0.0, 1.0]]), 0.4)[0, 2]
        a_in = math.asin(min(0.9, J11.coat_open(y) / max(zf, 0.05))) if step else 0.30
        a_out = a_in + (0.035 if step else 0.04)
        side = [a_in, a_out] + list(np.linspace(a_out, math.pi, 8)[1:-1])
        ang = [0.0] + side + [math.pi] + [-a for a in reversed(side)]
        ang = np.array(ang)
        O = np.tile((0.0, y, 0.0), (len(ang), 1))
        D = np.stack([np.sin(ang), np.zeros(len(ang)), np.cos(ang)], axis=1)
        P = J11.radial_hit(J11.torso_sdf, O, D, 0.4)
        if step:
            coat = np.abs(ang) > a_in + 1e-6
            P[coat] += D[coat] * 0.007
        if y > 1.50:
            P[:, [0, 2]] *= 0.90
        rows.append(P)
        mats_rows.append((y, step, a_in))
        nc = len(ang)
    verts = [tuple(p) for r in rows for p in r]
    F = quad_grid_faces(len(rows), nc, wrap=True)
    mats = []
    for r in range(len(rows) - 1):
        y0, step0, a0 = mats_rows[r]
        y1, step1, _ = mats_rows[r + 1]
        for c in range(nc):
            if (y0 + y1) / 2 < 1.04:
                mats.append(1)
            elif step0 and step1 and (c == 0 or c == nc - 1 or c in (1, nc - 2)) and c in (0, nc - 1, nc - 2):
                mats.append(2)
            else:
                mats.append(0)
    # Westenfelder: Spalten 0..1 und -1..0 (Flaechen c = 0 und c = nc - 1); die Flaeche c = 1 (a_in -> a_out) ist die Mantelkante
    for r in range(len(rows) - 1):
        y0, step0, _ = mats_rows[r]
        y1, step1, _ = mats_rows[r + 1]
        if step0 and step1 and (y0 + y1) / 2 >= 1.04:
            mats[r * nc + 0] = 2
            mats[r * nc + nc - 1] = 2
            mats[r * nc + nc - 2] = 0
    ctr = len(verts)
    verts.append(tuple(rows[0].mean(axis=0) - np.array((0, 0.02, 0))))
    for c in range(nc):
        F.append((c, ctr, (c + 1) % nc))
        mats.append(1)
    finish_multi("body", verts, F, mats, [COAT, TROUSER, WAISTCOAT], [BRIGHT, BRIGHT, BRIGHT])


def limb_tube(name, pts, radii, color, bright, sides=10, n=None):
    m = J9.M()
    path = J9.crpath([V(tuple(p)) for p in pts], n or len(pts))
    J9.tube(m, path, [(r, r) for r in radii], sides, up=V(0, 1, 0.3))
    return J9.finish(name, m, color, bright=bright)


def build_arms():
    for name, sh, el, wr in (("arm_r", J11.SH_R, J11.POSE["el_r"], J11.POSE["wr_r"]), ("arm_l", J11.SH_L, J11.EL_L, J11.WR_L)):
        sh, el, wr = np.asarray(sh), np.asarray(el), np.asarray(wr)
        u = nrm(wr - el)
        we = wr - 0.040 * u
        d0 = nrm(el - sh)
        pts = [sh - d0 * 0.025 + np.array((0, 0.004, 0)), sh + (el - sh) * 0.5, el, el + (we - el) * 0.5, we]
        limb_tube(name, pts, [0.050, 0.053, 0.047, 0.045, 0.040, 0.039, 0.039], COAT, BRIGHT, sides=10, n=7)


def build_legs():
    for name, hip, knee, ank in (("leg_r", J11.HIP_R, J11.KNEE_R, J11.ANK_R), ("leg_l", J11.HIP_L, J11.KNEE_L, J11.ANK_L)):
        pts = [hip + np.array((0, 0.03, 0)), hip + (knee - hip) * 0.5, knee, knee + (ank - knee) * 0.5, ank + np.array((0, 0.04, 0))]
        limb_tube(name, pts, [0.076, 0.072, 0.064, 0.054, 0.050, 0.046, 0.042], TROUSER, BRIGHT, sides=10, n=7)


# =================================================================================================================================
# AUFSCHLAEGE, RUESCHEN, JABOT, KRAGEN: Profile und gefaltete Streifen
# =================================================================================================================================
def build_cuffs():
    """Grosser Aufschlag: ein geschlossenes Profil (innen, Mund, aussen, Wulst oben) um die Handgelenkachse gedreht."""
    cols = 14
    for side, wr, u, e1, e2 in J11.arm_frames():
        P = []
        prof = None
        for j in range(cols):
            th = 2 * math.pi * j / cols
            top = -0.125 - 0.018 * math.cos(th - side * 0.6)
            r_m, r_t = 0.066, 0.054
            prof = [(r_m - 0.009, -0.010), (r_m + 0.001, -0.010), (r_t + 0.005, top + 0.010), (r_t - 0.001, top),
                    (r_t - 0.009, top + 0.006)]
            radial = e1 * math.cos(th) + e2 * math.sin(th)
            P.append([tuple(wr + u * t + radial * rho) for rho, t in prof])
        grid = [[P[j][k] for j in range(cols)] for k in range(len(prof))]
        m = J9.M()
        m.grid(grid, wrap=True, wrapr=True)
        J9.finish("cuff_%d" % side, m, COAT, bright=BRIGHT * 1.08)


def build_ruffles():
    """Rueschen: je Handgelenk zwei Lagen aus gefalteten Streifen (Zickzack: jede zweite Spalte aussen, jede zweite innen)."""
    down = np.array((0.0, -1.0, 0.0))
    for side, wr, u, e1, e2 in J11.arm_frames():
        for L, (r0, ln, nf) in enumerate(((0.036, 0.054, 7), (0.044, 0.040, 8))):
            cols = 2 * nf
            grid = []
            for t in (0.0, 0.5, 1.0):
                row = []
                for j in range(cols):
                    th = 2 * math.pi * (j + 0.5 * L) / cols
                    amp = 0.0012 + 0.0042 * t
                    rr = r0 + 0.020 * t + (amp if j % 2 == 0 else -amp)
                    longer = 1.0 + 0.18 * math.cos(th - 1.0 + L)
                    a = -0.030 + (ln * longer + 0.030) * t
                    p = wr + u * a + (e1 * math.cos(th) + e2 * math.sin(th)) * rr + down * 0.014 * t * t
                    row.append(tuple(p))
                grid.append(row)
            m = J9.M()
            m.grid(grid, wrap=True)
            J9.finish("ruffle_%d_%d" % (side, L), m, LINEN, bright=BRIGHT * (1.0 - 0.05 * L))


def build_jabot():
    """Halstuch: drei gestufte Lagen, jede ein gefalteter Streifen (neun Spalten im Zickzack, vier Zeilen)."""
    for L in range(3):
        y0, y1 = 1.515 - 0.004 * L, 1.395 - 0.020 * L
        grid = []
        for t in np.linspace(0, 1, 4):
            y = y0 + (y1 - y0) * t
            p, _ = J11.torso_point(0.0, y, 0.0)
            zc = p[0][2]
            w = 0.016 + 0.020 * t + 0.004 * L
            row = []
            for j, v in enumerate(np.linspace(-1, 1, 9)):
                amp = (0.0020 + 0.0045 * t) * (1 if (j + L) % 2 == 0 else -1)
                z = zc + 0.012 + 0.006 * L - 0.012 * v * v + amp
                row.append((v * w, y - 0.004 * v * v * t, z))
            grid.append(row)
        m = J9.M()
        m.grid(grid)
        J9.finish("jabot_%d" % L, m, LINEN, bright=BRIGHT * (1.0 - 0.04 * L))


def build_collar():
    """Stehkragen: ein geschlossenes Profil entlang des Halses, vorn offen, beide Enden mit einer Flaeche zu."""
    a0, a1 = 0.38, 2 * math.pi - 0.38
    cols = 17
    prof_n = 5
    m = J9.M()
    grid = [[None] * cols for _ in range(prof_n)]
    for c in range(cols):
        th = a0 + (a1 - a0) * c / (cols - 1)
        back = max(0.0, -math.cos(th)) ** 0.8
        h = 0.012 + 0.052 * back
        rb = 0.0
        rt = 0.012 * back + 0.004
        prof = [(rb - 0.002, -0.006), (rb + 0.006, -0.006), (rt + 0.008, h - 0.004), (rt + 0.002, h + 0.003), (rt - 0.003, h - 0.003)]
        for k, (dr, dy) in enumerate(prof):
            grid[k][c] = (-0.0045 + (0.066 + dr) * math.sin(th), 1.500 + dy, 0.004 + (0.069 + dr) * math.cos(th))
    base = len(m.v)
    m.grid(grid, wrapr=True)
    m.f.append(tuple(base + k * cols for k in range(prof_n)))
    m.f.append(tuple(base + k * cols + cols - 1 for k in reversed(range(prof_n))))
    J9.finish("collar", m, COAT, bright=BRIGHT * 1.04)


# =================================================================================================================================
# MANTELROCK, WESTENSCHOSS, GUERTEL: grobe Raster, nur die grossen Falten
# =================================================================================================================================
FOLDS12 = [f for f in J11.FOLDS10 if f[4] >= 0.09 and abs(f[3]) >= 0.03]


def coat12(th, yn, off=0.0):
    """Wie coat10 aus Runde 11, aber nur mit den grossen Falten (kein Kleinwellen-Rauschen am Saum)."""
    th = np.asarray(th, float)
    yn = np.asarray(yn, float)
    s = sst(0.0, 1.0, (0.95 - yn) / 0.62)
    sn, cs = np.sin(th), np.cos(th)
    left = np.maximum(0.0, -sn)
    back = np.maximum(0.0, -cs)
    rx = np.interp(yn, J11._YS, J11._CRX) * (1 + 0.16 * s * left * left + 0.08 * s)
    rz = np.interp(yn, J11._YS, J11._CRZ) * (1 + 0.10 * s * back)
    d = np.zeros_like(th) - 0.026 * sst(0.0, 1.0, (1.06 - yn) / 0.55)
    for c0, drift, y0, amp, w in FOLDS12:
        g = sst(0.0, 1.0, (y0 - yn) / 0.55)
        c = c0 + drift * np.maximum(0.0, y0 - yn)
        dp = (th - c + np.pi) % (2 * np.pi) - np.pi
        ww = w * 1.25 * (0.6 + 0.6 * g)
        d += amp * g ** 1.15 * np.exp(-(dp / ww) ** 2) * (1.0 + 0.45 * sst(0.75, 0.40, yn))
    d += off
    nx, nz = sn / rx, cs / rz
    nl = np.maximum(np.hypot(nx, nz), 1e-9)
    nx, nz = nx / nl, nz / nl
    x = rx * sn + nx * d
    z = -0.004 + rz * cs + nz * d
    mot = sst(0.0, 1.0, (0.92 - yn) / 0.52) ** 2
    x += -0.050 * mot - 0.022 * mot * np.sin(2.1 * th + 0.4) - 0.04 * s * left
    z += -0.060 * mot * (0.45 + 0.55 * back) + 0.020 * s - 0.018 * mot * np.sin(3.3 * th + 1.2)
    hem = (0.030 * np.sin(2.3 * th + 0.7) - 0.012 + 0.075 * left ** 1.5 + 0.018 * np.maximum(0.0, sn) * (1 - 0.6 * back))
    y = yn + hem * sst(0.0, 1.0, (1.0 - yn) / 0.6)
    return np.stack([x, y, z], axis=-1)


J11.coat10 = coat12


def build_skirt():
    ax = [V(0, y, 0) for y in np.linspace(0.4, 1.1, 20)]
    for pn in ("l", "r"):
        P = J11.skirt_grid(pn, 9, 21)
        J9.finish("coat_" + pn, J11.grid_to_m(P), COAT, solid=0.008, offset=-1.0, axis=ax, bright=BRIGHT)


def build_waistcoat_skirt():
    rows, cols = 5, 9
    yn = np.linspace(0.74, 1.07, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None, :]
    a_r, _ = J11.front_edges(yn)
    th = u * (np.abs(a_r) + 0.30)
    P = coat12(th, yn + 0 * u, -0.014)
    P[..., 0] += 0.010 * sst(0.92, 0.80, yn) * np.sign(u)
    P = J11.push_out(P, 0.006)
    J9.finish("waistcoat_skirt", J11.grid_to_m(P), WAISTCOAT, solid=0.005, offset=-1.0,
              axis=[V(0, y, 0) for y in np.linspace(0.7, 1.1, 8)], bright=BRIGHT)


def box(m, c, ex, ey, ez):
    c = np.asarray(c, float)
    idx = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                idx.append(m.add(tuple(c + ex * sx + ey * sy + ez * sz)))
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        m.f.append(tuple(idx[k] for k in f))


def build_belt():
    BY = (1.035, 1.105)
    cols = 24
    rows = []
    th = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    for yn in np.linspace(BY[0], BY[1], 3):
        p, _ = J11.torso_point(th, yn, 0.0)
        sk = coat12(th, np.full_like(th, 1.07))
        rr = np.maximum(np.hypot(p[:, 0], p[:, 2]), np.hypot(sk[:, 0], sk[:, 2])) + 0.012
        rows.append(np.stack([rr * np.sin(th), np.full_like(th, yn), rr * np.cos(th)], axis=1))
    m = J9.M()
    m.grid([[tuple(q) for q in r] for r in rows], wrap=True)
    J9.finish("belt", m, LEATHER, solid=0.009, offset=1.0, axis=[V(0, y, 0) for y in np.linspace(0.9, 1.2, 8)], bright=1.3)
    m = J9.M()
    bp = rows[1][cols // 2] + np.array((0, 0, 0.012))
    box(m, bp, np.array((0.024, 0, 0)), np.array((0, 0.028, 0)), np.array((0, 0, 0.004)))
    J9.finish("buckle", m, SILVER)


# =================================================================================================================================
# HUT: steif und kantig. Krone aus vier Ringen mit 16 Ecken, Krempe aus drei Ringen, Band als ein Streifen.
# =================================================================================================================================
def build_hat():
    y0, ncol = J9.HAT_Y, 16
    crown = [(-0.004, 0.152, 0.168), (0.095, 0.128, 0.143), (0.138, 0.104, 0.118), (0.1500, 0.070, 0.080)]
    ax = [J9.hat_xf(V(J9.HAT_HX, y, J9.HAT_CZ)) for y in np.linspace(y0, y0 + 0.15, 8)]
    m = J9.M()
    P = []
    for ri, (dy, rx, rz) in enumerate(crown):
        row = []
        for c in range(ncol):
            th = 2 * math.pi * c / ncol
            dent = 1 - 0.07 * min(1.0, max(0, ri - 1) / 2.0) * math.cos(2 * th)
            row.append(V((J9.HAT_HX + rx * dent * math.sin(th), y0 + dy, J9.HAT_CZ + rz * dent * math.cos(th))))
        P.append(row)
    m.grid(P, wrap=True, cap1=True)
    m.v[-1] = (m.v[-1][0], y0 + 0.1515, m.v[-1][2])
    m.transform(J9.hat_xf)
    J9.finish("hat_crown", m, FELT, axis=ax, bright=BRIGHT)
    m = J9.M()
    rin, rout = (0.1515, 0.1675), (0.322, 0.343)
    P = []
    for rf in (0.0, 0.6, 1.0):
        row = []
        for c in range(ncol * 2):
            th = 2 * math.pi * c / (ncol * 2)
            cs, sn = math.cos(th), math.sin(th)
            front, back = max(0.0, cs), max(0.0, -cs)
            w = rf ** 3
            dy = w * (0.040 * back + 0.026 * abs(sn) ** 1.5 * (1 - front) - 0.034 * front ** 1.6)
            rx = rin[0] + (rout[0] - rin[0]) * rf
            rz = rin[1] + (rout[1] - rin[1]) * rf
            row.append(V((J9.HAT_HX + rx * sn, y0 - 0.002 + dy, J9.HAT_CZ + rz * cs)))
        P.append(row)
    m.grid(P, wrap=True)
    m.transform(J9.hat_xf)
    J9.finish("hat_brim", m, FELT, solid=0.0075, offset=0.0, axis=ax, bright=BRIGHT)
    m = J9.M()
    P = []
    for dy in (0.010, 0.054):
        f = dy / 0.099
        rx, rz = 0.152 + (0.128 - 0.152) * f + 0.0015, 0.168 + (0.143 - 0.168) * f + 0.0015
        P.append([V((J9.HAT_HX + rx * math.sin(2 * math.pi * c / ncol), y0 + dy, J9.HAT_CZ + rz * math.cos(2 * math.pi * c / ncol)))
                  for c in range(ncol)])
    m.grid(P, wrap=True)
    m.transform(J9.hat_xf)
    J9.finish("hat_band", m, BAND, solid=0.003, offset=1.0, axis=ax, bright=BRIGHT)


# =================================================================================================================================
# HAENDE UND STIEFEL: ebenfalls gesetzt. Finger als fuenfeckige Roehren entlang der Gelenkketten aus Runde 11, Mittelhand als
# flache Roehre, Stiefel aus Querschnitten (Fuss) und Ringen (Schaft, Stulpe). Kein Distanzfeld, kein Decimate, kein QuadriFlow.
# =================================================================================================================================
GLOVE = J9.GLOVE
SOLE = J11.SOLE


def finger(m, pts, radii, sides=5, n=5, up=(0.0, 0.0, 1.0)):
    path = J9.crpath([V(tuple(p)) for p in pts], n)
    J9.tube(m, path, [(r, r) for r in radii], sides, up=V(up), caps=(True, True))


def flat_tube(m, pts, half_w, half_t, up, sides=8, n=None):
    path = J9.crpath([V(tuple(p)) for p in pts], n or len(pts))
    J9.tube(m, path, [(t, w) for w, t in zip(half_w, half_t)], sides, up=V(tuple(up)), caps=(True, True))


def build_grip_hand12(pm):
    m = J9.M()
    mcps = []
    for s, uv, rr in J11.GRIP_FINGERS:
        pts = [J11.gp(s + 0.002 * i, u, v) for i, (u, v) in enumerate(uv)]
        finger(m, pts, [r * 1.06 for r in rr], up=tuple(J11.G_AX))
        mcps.append(pts[0])
    ip = [np.array(q) for q in J11.INDEX_PTS]
    finger(m, ip, (0.0106, 0.0094, 0.0084, 0.0072), up=(1.0, 0, 0))
    mcps.append(ip[0])
    finger(m, [np.array(q) for q in J11.THUMB_PTS], (0.0140, 0.0115, 0.0100, 0.0085), up=(-1.0, 0, 0))
    mc = np.mean(mcps, axis=0)
    w0 = J11.W0_P + np.array((0.010, -0.004, 0.006))
    flat_tube(m, [J11.WJ_P, w0, w0 + (mc - w0) * 0.55, mc + np.array((0.006, 0, 0))], (0.024, 0.026, 0.030, 0.032),
              (0.024, 0.018, 0.015, 0.012), (1.0, 0, 0), sides=8, n=5)
    u = nrm(J11.WJ_P - J11.W0_P)
    flat_tube(m, [J11.WJ_P - u * 0.006, J11.WJ_P + u * 0.032], (0.028, 0.031), (0.028, 0.031), (1.0, 0, 0), sides=8, n=2)
    m.v = [tuple(q) for q in pm(np.array(m.v))]
    J9.finish("hand_r", m, GLOVE, bright=1.45)


def build_free_hand12():
    m = J9.M()
    for mcp, sp, fl, ln, rr in J11.FREE_FINGERS:
        pts = J11.free_finger_pts(mcp, sp, fl, ln)
        finger(m, pts, [r * 1.06 for r in rr], up=(0, 0, 1.0))
    tp = [np.array((0.024, 0.020, 0.010))]
    for dv, L in (((0.55, 0.75, 0.45), 0.038), ((0.25, 0.78, 0.75), 0.030), ((-0.10, 0.60, 0.90), 0.024)):
        tp.append(tp[-1] + nrm(dv) * L)
    finger(m, tp, (0.0145, 0.0115, 0.0100, 0.0085), up=(0, 0, 1.0))
    flat_tube(m, [(0.0, -0.030, 0.0), (0.0, 0.010, 0.002), (0.0, 0.050, 0.002), (0.0, 0.094, 0.0)],
              (0.026, 0.036, 0.042, 0.040), (0.024, 0.016, 0.0135, 0.011), (0, 0, 1.0), sides=8, n=5)
    flat_tube(m, [(0.0, -0.002, 0.0), (0.0, -0.036, -0.002)], (0.0285, 0.031), (0.0285, 0.031), (0, 0, 1.0), sides=8, n=2)
    R = J11.free_hand_frame()
    m.v = [tuple(q) for q in np.array(m.v) @ R.T + J11.WR_L]
    J9.finish("hand_l", m, GLOVE, bright=1.45)


# Fuss: Querschnitte entlang der Fusslaenge (z), je (z, Unterkante, Oberkante, halbe Breite)
FOOT_ROWS = [(-0.072, 0.000, 0.098, 0.032), (-0.056, 0.000, 0.112, 0.043), (-0.026, 0.000, 0.114, 0.046),
             (0.006, 0.014, 0.106, 0.046), (0.034, 0.010, 0.098, 0.046), (0.072, 0.000, 0.078, 0.048),
             (0.112, 0.000, 0.062, 0.046), (0.150, 0.000, 0.052, 0.040), (0.178, 0.002, 0.044, 0.028)]
SOLE_IDX = {0, 1, 8, 9}


def foot_ring(yb, yt, w):
    h = yt - yb
    return [(w * 0.85, yb), (w * 1.03, yb + 0.012), (w * 0.98, yb + 0.016 + 0.30 * h), (w * 0.80, yt - 0.22 * h),
            (w * 0.38, yt), (-w * 0.38, yt), (-w * 0.80, yt - 0.22 * h), (-w * 0.98, yb + 0.016 + 0.30 * h),
            (-w * 1.03, yb + 0.012), (-w * 0.85, yb)]


def ring_frame(d, fwd=(0.0, 0.0, 1.0)):
    d = nrm(np.asarray(d, float))
    f = np.asarray(fwd, float) - d * (np.asarray(fwd) @ d)
    f = nrm(f)
    return f, np.cross(d, f)


def build_boot(name, ank, toe, knee, hip):
    up = np.array((0.0, 1.0, 0.0))
    zf = np.asarray(toe, float)
    xf = np.cross(up, zf)
    O = np.array((ank[0], 0.0, ank[2]))
    to_w = lambda x, y, z: O + xf * x + up * y + zf * z
    verts, faces, mats = [], [], []
    # Fuss
    nr = 10
    for (z, yb, yt, w) in FOOT_ROWS:
        for (x, y) in foot_ring(yb, yt, w):
            verts.append(tuple(to_w(x, y, z)))
    rows = len(FOOT_ROWS)
    for f in quad_grid_faces(rows, nr, wrap=True):
        faces.append(f)
        mats.append(1 if all((i % nr) in SOLE_IDX for i in f) else 0)
    for r, cz, ty in ((0, -0.082, 0.050), (rows - 1, 0.190, 0.022)):
        ctr = len(verts)
        verts.append(tuple(to_w(0.0, ty, cz)))
        for c in range(nr):
            a, b = r * nr + c, r * nr + (c + 1) % nr
            faces.append((b, a, ctr) if r == 0 else (a, b, ctr))
            mats.append(0)
    # Schaft und Stulpe: Ringe entlang Knoechel -> Knie -> Oberschenkel, oben schraeg (vorn hoeher) mit umgelegtem Rand
    sh = nrm(knee - ank)
    th_d = nrm(hip - knee)
    ns = 10
    ring_def = [(ank - up * 0.028, sh, 0.050, 0.0), (ank + up * 0.030, sh, 0.055, 0.0), (ank + sh * 0.16, sh, 0.058, 0.0), (knee - sh * 0.15, sh, 0.064, 0.0),
                (knee - sh * 0.07, sh, 0.068, 0.0), (knee + th_d * 0.02, nrm(sh + th_d), 0.078, 0.010),
                (knee + th_d * 0.085, th_d, 0.090, 0.026), (knee + th_d * 0.083, th_d, 0.095, 0.026),
                (knee + th_d * 0.060, th_d, 0.082, 0.026)]
    base = len(verts)
    for c, d, r, tilt in ring_def:
        e1, e2 = ring_frame(d)
        for k in range(ns):
            ph = 2 * math.pi * k / ns
            radial = e1 * math.cos(ph) + e2 * math.sin(ph)
            verts.append(tuple(c + radial * r + d * tilt * math.cos(ph)))
    for f in quad_grid_faces(len(ring_def), ns, base=base, wrap=True):
        faces.append(f)
        mats.append(0)
    finish_multi(name, verts, faces, mats, [BOOT, SOLE], [1.5, 1.5])


def build_boots12():
    for name, ank, toe, knee, hip in (("boot_r", J11.ANK_R, J11.TOE_R, J11.KNEE_R, J11.HIP_R),
                                      ("boot_l", J11.ANK_L, J11.TOE_L, J11.KNEE_L, J11.HIP_L)):
        build_boot(name, ank, toe, knee, hip)


# =================================================================================================================================
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    var = HEAD_VAR[KOPF]
    pistol, rot = J9.pistol_objects(J11.R_WR_R9, J11.AIM)
    pm = J11.PistolMap(rot)
    wj = pm(J11.WJ_P)[0]
    u = nrm(pm(J11.WJ_P + nrm(J11.WJ_P - J11.W0_P) * 0.02)[0] - wj)
    J11.POSE["wr_r"] = wj + u * 0.012
    J11.POSE["el_r"] = J11.ik(J11.SH_R, J11.POSE["wr_r"], J11.L_UP, J11.L_FORE, (0.35, -1.0, -0.25))
    if want("koerper"):
        build_torso()
        build_arms()
        build_legs()
    if want("kopf"):
        build_head(var)
    if want("haar"):
        build_hair(var)
    if want("haende"):
        build_grip_hand12(pm)
        build_free_hand12()
    if want("stiefel"):
        build_boots12()
    if want("mantel"):
        build_skirt()
        build_belt()
        build_waistcoat_skirt()
        build_jabot()
        build_collar()
    if want("aermel"):
        build_cuffs()
        build_ruffles()
    if want("hut"):
        build_hat()
    objs = list(J9.OBJS) + pistol
    for ob in objs:
        log("TEIL", ob.name, tris(ob))
    log("DREIECKE", J9.tri_count(objs), "Teile", len(objs), "Kopf", KOPF)
    out = os.environ.get("JAEGER_AUS", os.path.join(HERE, "jaeger12_erhoben.glb"))
    J9.export(objs, out)


main()
