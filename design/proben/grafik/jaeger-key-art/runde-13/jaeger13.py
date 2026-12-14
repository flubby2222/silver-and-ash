"""Jaeger Runde 13 (Issue #938): kurze Runde vor den Texturen. Alles aus Runde 12 bleibt, geaendert werden nur drei Dinge.

1. Haende: breite Mittelhand als flacher Sechskant-Kasten, dicke Finger, die sich zu einem Faeustling-Block beruehren,
   Daumen dick und abgesetzt. Griffhand umschliesst den Pistolengriff, freie Hand ruhig halb geschlossen. ~240 Dreiecke je Hand.
2. Haar: braun, schulterlang, gelockt. Eine schlichte Kappe und zehn dicke Lockenbuendel (flache Fuenfkant-Roehren mit
   Welle, Drehung und nach aussen gedrehter Spitze). Die Spitzen liegen hinten auf dem Kragen, seitlich ueber den Schultern.
3. Hut: Filz dunkel, etwas grauer und dunkler als der Mantel, das rote Band bleibt.
Kopf: Variante B aus Runde 12 (16 Spalten, weich schattiert) ist gesetzt.

Alles per Skript:  blender --background --python jaeger13.py
  JAEGER_HAAR=offen|zopf  Haarvariante (Standard offen)
  JAEGER_TEIL=...      nur diese Teile bauen (koerper, kopf, haar, haende, stiefel, mantel, aermel, hut)
  JAEGER_AUS=pfad.glb  Ausgabedatei (Standard jaeger13_erhoben.glb)
Achsen: gerechnet wird in Spiel-Achsen (x rechts, y oben, z vorn). Haar im Kopf-System (Ursprung Kopfmitte, Blick +z).
"""

import math
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))


def load_r12():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-12", "jaeger12.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nmain()")]
    mod = types.ModuleType("jaeger12")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J12 = load_r12()
J11, J9 = J12.J11, J12.J9
V, nrm, sst = J9.V, J12.nrm, J12.sst

J12.KOPF = os.environ.get("JAEGER_KOPF", "B")
J12.HERE = HERE
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger13_erhoben.glb"))

# Farben: Hut dunkler und grauer als der Mantel (COAT 30, 33, 48), damit er sich absetzt; Haar warmes Mittelbraun.
J12.FELT = (27, 28, 35)
HAIR13 = (80, 54, 37)


# =================================================================================================================================
# HAENDE
# =================================================================================================================================
def build_grip_hand13(pm):
    m = J9.M()
    mcps = []
    for s, uv, rr in J11.GRIP_FINGERS:                       # drei Finger um den Griff, dick genug, dass sie sich beruehren
        pts = [J11.gp(s + 0.002 * i, u * 1.10, v * 1.10) for i, (u, v) in enumerate(uv)]
        J12.finger(m, pts, [r * 1.40 for r in rr], n=4, up=tuple(J11.G_AX))
        mcps.append(pts[0])
    ip = [np.array(q) for q in J11.INDEX_PTS]
    J12.finger(m, ip, (0.0128, 0.0116, 0.0104, 0.0090), n=4, up=(1.0, 0, 0))
    mcps.append(ip[0])
    tp = [np.array(q) for q in J11.THUMB_PTS]
    tp[-1] = tp[-1] + np.array((-0.004, 0.0, 0.0))
    J12.finger(m, tp, (0.0185, 0.0160, 0.0138, 0.0115), n=4, up=(-1.0, 0, 0))
    mc = np.mean(mcps, axis=0)
    w0 = J11.W0_P + np.array((0.010, -0.004, 0.006))
    J12.flat_tube(m, [J11.WJ_P, w0 + (mc - w0) * 0.35, mc + np.array((0.008, 0, 0))], (0.030, 0.038, 0.040),
                  (0.025, 0.020, 0.016), (1.0, 0, 0), sides=6, n=3)
    u = nrm(J11.WJ_P - J11.W0_P)
    J12.flat_tube(m, [J11.WJ_P - u * 0.006, J11.WJ_P + u * 0.032], (0.030, 0.033), (0.030, 0.033), (1.0, 0, 0), sides=8, n=2)
    m.v = [tuple(q) for q in pm(np.array(m.v))]
    J9.finish("hand_r", m, J12.GLOVE, bright=1.45)


def build_free_hand13():
    m = J9.M()
    for mcp, sp, fl, ln, rr in J11.FREE_FINGERS:            # ruhig halb geschlossen: etwas weniger gebeugt als in Runde 12
        pts = J11.free_finger_pts(mcp, sp * 0.6, tuple(f * 0.85 for f in fl), ln)
        J12.finger(m, pts, [r * 1.38 for r in rr], n=4, up=(0, 0, 1.0))
    tp = [np.array((0.026, 0.020, 0.010))]
    for dv, L in (((0.55, 0.75, 0.45), 0.038), ((0.25, 0.78, 0.75), 0.030), ((-0.10, 0.60, 0.90), 0.022)):
        tp.append(tp[-1] + nrm(dv) * L)
    J12.finger(m, tp, (0.0185, 0.0160, 0.0138, 0.0115), n=4, up=(0, 0, 1.0))
    J12.flat_tube(m, [(0.0, -0.028, 0.0), (0.0, 0.040, 0.002), (0.0, 0.094, 0.0)],
                  (0.030, 0.044, 0.044), (0.024, 0.0165, 0.0140), (0, 0, 1.0), sides=6, n=3)
    J12.flat_tube(m, [(0.0, -0.002, 0.0), (0.0, -0.036, -0.002)], (0.030, 0.033), (0.030, 0.033), (0, 0, 1.0), sides=8, n=2)
    R = J11.free_hand_frame()
    m.v = [tuple(q) for q in np.array(m.v) @ R.T + J11.WR_L]
    J9.finish("hand_l", m, J12.GLOVE, bright=1.45)


# =================================================================================================================================
# HAAR: Kappe aus Runde 12 (ohne Karten), darueber zehn Lockenbuendel.
# Ein Buendel: Mittellinie auf Hoehe y bei Azimut phi (0 = vorn), Abstand vom Kopf e; darunter frei bis y_end,
# die Spitze dreht nach aussen und etwas hoch. Querschnitt flaches Fuenfeck, das sich entlang der Locke dreht.
# =================================================================================================================================
# (phi, y_end, Breite, Phase der Welle, Drehsinn)
LOCKS = [(-46, -0.070, 0.016, 0.3, 1), (46, -0.070, 0.016, 2.1, -1),
         (-80, -0.152, 0.026, 1.2, -1), (80, -0.152, 0.026, 4.0, 1),
         (-108, -0.148, 0.028, 2.6, 1), (108, -0.148, 0.028, 0.6, -1),
         (-136, -0.124, 0.028, 4.4, -1), (136, -0.124, 0.028, 3.1, 1),
         (-162, -0.136, 0.028, 0.9, 1), (162, -0.136, 0.028, 5.2, -1)]
LOCK_N = 9


def hair_point(phi, y, e):
    """Punkt im Kopf-System auf Azimut phi (0 = vorn) und Hoehe y, e ueber der Kopfflaeche (unter y=-0.03 senkrecht weiter)."""
    s = np.array(J12.head_surface(max(y, -0.03), phi, J12.HEAD_VAR[J12.KOPF]))
    r = math.hypot(s[0], s[2])
    k = (r + e) / r
    return np.array((s[0] * k, y, s[2] * k))


def lock_profile(phi, y_end):
    side = abs(math.sin(math.radians(phi)))
    return [(0.082, 0.000), (0.040, 0.010), (-0.018, 0.016 + 0.006 * side),
            (y_end + 0.040, 0.026 + 0.004 * side), (y_end + 0.006, 0.040), (y_end + 0.002, 0.054)]


def lock_center(phi, y_end):
    pts = [hair_point(phi, y, e) for y, e in lock_profile(phi, y_end)]
    return [np.array(tuple(p)) for p in J9.crpath([V(tuple(p)) for p in pts], LOCK_N)]


def back_hair(m):
    """Haarkoerper hinten und seitlich unter den Locken: schliesst die Luecken zum Nacken. Unterkante leicht gewellt."""
    phis = list(np.linspace(72, 288, 13))
    ends = {abs(((lk[0] + 180) % 360) - 180): lk[1] for lk in LOCKS}
    ka, kv = zip(*sorted(ends.items()))
    rows = []
    for t in np.linspace(0.0, 1.0, 6):
        row = []
        for ci, ph in enumerate(phis):
            pa = abs(((ph + 180) % 360) - 180)
            y_end = float(np.interp(pa, ka, kv)) + 0.016 + 0.006 * math.cos(ci * 2.3)
            prof = lock_profile(pa, y_end)
            y = 0.050 + (y_end - 0.050) * t
            e = float(np.interp(-y, [-p[0] for p in prof[:5]], [p[1] for p in prof[:5]])) - 0.006
            row.append(tuple(hair_point(ph, y, max(e, 0.004))))
        rows.append(row)
    m.grid(rows)


def build_lock(m, phi, y_end, wide, phase, spin):
    build_lock_path(m, np.array(lock_center(phi, y_end)), phi, wide, phase, spin)


def build_lock_path(m, P, phi, wide, phase, spin, wave=1.0, turn=0.7):
    n = len(P)
    s = np.linspace(0.0, 1.0, n)
    ph = math.radians(phi)
    d_out = np.array((math.sin(ph), 0.0, math.cos(ph)))
    d_lat = np.array((math.cos(ph), 0.0, -math.sin(ph)))
    env = sst(0.0, 0.35, s)                                  # an der Wurzel keine Welle, sonst taucht sie aus der Kappe
    P = P + d_lat[None, :] * (0.014 * wave * env * np.sin(2 * math.pi * 1.6 * s + phase))[:, None]
    P = P + d_out[None, :] * (0.007 * wave * env * np.cos(2 * math.pi * 1.6 * s + phase))[:, None]
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    taper = 1.0 - 0.55 * s ** 2.0
    twist = spin * math.pi * turn * sst(0.15, 1.0, s)
    thick = 0.0100
    rows = []
    for i in range(n):
        N = d_out - T[i] * (d_out @ T[i])
        N /= np.linalg.norm(N)
        B = np.cross(T[i], N)
        c, sn = math.cos(twist[i]), math.sin(twist[i])
        row = []
        for j in range(5):
            a = 2 * math.pi * j / 5 + 0.3
            u, v = math.cos(a) * wide * taper[i], math.sin(a) * thick * taper[i]
            row.append(tuple(P[i] + B * (u * c - v * sn) + N * (u * sn + v * c)))
        rows.append(row)
    m.grid(rows, wrap=True, cap0=True, cap1=True)


# ---------------------------------------------------------------------------------------------------------------------------------
# Variante ZOPF: dieselben Locken, hinten zum Nacken gekaemmt und dort mit einer roten Schleife gebunden; der Zopf ist ein
# gedrehter Strang aus zwei Straengen und liegt ueber dem Kragen auf dem Ruecken bis zwischen die Schulterblaetter.
# ---------------------------------------------------------------------------------------------------------------------------------
HAAR = os.environ.get("JAEGER_HAAR", "offen")
NAPE_Y = -0.074                                             # Bindestelle im Kopf-System
LOOSE_LOCKS = [(-46, -0.060, 0.015, 0.3, 1), (46, -0.064, 0.015, 2.1, -1), (-22, 0.032, 0.014, 1.0, 1)]
GATHER = [(-82, 0.024), (82, 0.024), (-122, 0.026), (122, 0.026), (-160, 0.026), (160, 0.026)]
G_YS = [0.082, 0.040, -0.008, -0.048, NAPE_Y]
G_F = [1.0, 0.96, 0.84, 0.50, 0.06]                     # Seitenhaar bleibt bis ueber das Ohr breit, erst im Nacken zusammen
G_E = [0.000, 0.010, 0.014, 0.012, 0.012]


def gathered_point(phi, y, f, e):
    tgt = math.copysign(180.0, phi)
    return hair_point(tgt + (phi - tgt) * f, y, e)


def gathered_center(phi):
    pts = [gathered_point(phi, y, f, e) for y, f, e in zip(G_YS, G_F, G_E)]
    return np.array([tuple(p) for p in J9.crpath([V(tuple(p)) for p in pts], LOCK_N)])


def back_hair_gathered(m):
    phis = list(np.linspace(72, 288, 13))
    rows = []
    for y, f, e in zip(G_YS, G_F, G_E):
        rows.append([tuple(gathered_point(((ph + 180) % 360) - 180 or 180.0, y, f, max(e - 0.004, 0.003))) for ph in phis])
    m.grid(rows)


def back_z(y, x=0.0, names=("body", "collar")):
    """Hinterste Flaeche von Rumpf und Kragen bei Hoehe y (Spiel-Achsen): z-Wert des ersten Treffers von hinten."""
    import bpy
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    dg = bpy.context.evaluated_depsgraph_get()
    best = None
    for ob in bpy.data.objects:
        if ob.type != "MESH" or ob.name.split(".")[0] not in names:
            continue
        bvh = BVHTree.FromObject(ob, dg)
        loc, _, _, _ = bvh.ray_cast(Vector((x, 1.0, y)), Vector((0, -1.0, 0)), 2.0)
        if loc is not None:
            z = -loc.y
            best = z if best is None else min(best, z)
    return best


def collar_back_z(y):
    """Der Kragen wird erst nach dem Haar gebaut: seine Rueckseite aus build_collar (Spiel-Achsen) nachgerechnet."""
    if 1.494 <= y <= 1.570:
        return 0.004 - (0.069 + 0.016 + 0.008)
    return None


def build_queue(gather_game):
    """Zopf: Mittellinie ueber den Kragen den Ruecken hinab, zwei umeinander gedrehte Straenge, unten eine Locke."""
    ys = [1.548, 1.500, 1.440, 1.380, 1.330]
    ctrl = [gather_game]
    for i, y in enumerate(ys):
        zs = [z for z in (back_z(y, gather_game[0]), collar_back_z(y)) if z is not None]
        zb = min(zs) if zs else -0.12
        ctrl.append(np.array((gather_game[0] + 0.004 * i, y, zb - 0.032 + 0.002 * i)))
    C = np.array([tuple(p) for p in J9.crpath([V(tuple(p)) for p in ctrl], 11)])
    n = len(C)
    s = np.linspace(0, 1, n)
    T = np.gradient(C, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    back = np.array((0.0, 0.0, -1.0))
    m = J9.M()
    taper = 1.0 - 0.35 * s
    for k in (0, 1):
        path = []
        for i in range(n):
            N = back - T[i] * (back @ T[i])
            N /= np.linalg.norm(N)
            B = np.cross(T[i], N)
            th = 2 * math.pi * 2.0 * s[i] + k * math.pi
            path.append(V(tuple(C[i] + (N * math.cos(th) + B * math.sin(th)) * 0.0085 * taper[i])))
        J9.tube(m, path, [(0.0132 * t, 0.0132 * t) for t in taper], 5, up=V((1.0, 0, 0)), caps=(True, True))
    # Endlocke: kurz, breiter, nach aussen gedreht
    e0 = C[-1]
    tail = [e0 - T[-1] * 0.010, e0 + np.array((0.004, -0.030, -0.006)), e0 + np.array((0.000, -0.058, -0.014)),
            e0 + np.array((-0.008, -0.074, -0.028)), e0 + np.array((-0.010, -0.074, -0.040))]
    J9.tube(m, J9.crpath([V(tuple(p)) for p in tail], 7), [(0.010, 0.013), (0.011, 0.016), (0.008, 0.012), (0.003, 0.004)],
            5, up=V((0, 0, -1.0)), caps=(True, True))
    J9.finish("hair_queue", m, HAIR13, bright=1.12)
    return C, T


def build_bow(g, t):
    """Schleife im Nacken: Knoten als Ring um den Zopf, zwei flache Schlaufen, zwei kurze Baender."""
    m = J9.M()
    t = nrm(t)
    back = nrm(np.array((0.0, 0.0, -1.0)) - t * t[2] * -1.0 * -1.0)
    path = [V(tuple(g - t * 0.010)), V(tuple(g + t * 0.010))]
    J9.tube(m, path, [(0.0175, 0.0175), (0.0175, 0.0175)], 6, up=V((0, 0, -1.0)), caps=(True, True))
    side = np.array((1.0, 0.0, 0.0))
    for sg in (-1, 1):
        c = g + side * sg * 0.026 + np.array((0, 0.004, -0.012))
        loop = [c + side * sg * 0.018 * math.cos(a) + np.array((0, 1.0, 0)) * 0.011 * math.sin(a)
                - side * sg * 0.004 for a in np.linspace(0, 2 * math.pi, 9)[:-1]]
        J9.tube(m, [V(tuple(p)) for p in loop], [(0.0028, 0.0085)] * 8, 4, up=V((0, 0, -1.0)), closed=True)
        tail = [g + np.array((sg * 0.006, -0.010, -0.016)), g + np.array((sg * 0.016, -0.040, -0.022)),
                g + np.array((sg * 0.022, -0.068, -0.024))]
        J9.tube(m, J9.crpath([V(tuple(p)) for p in tail], 4), [(0.0025, 0.0075), (0.0022, 0.0070), (0.0020, 0.0060)], 4,
                up=V((0, 0, -1.0)), caps=(True, True))
    J9.finish("hair_bow", m, J12.BAND, bright=J12.BRIGHT)


def clear_collar(V_game, margin=0.006):
    """Haar-Ecken, die im Kragen (build_collar, Runde 12) laegen, radial nach aussen schieben. Spiel-Achsen."""
    out = []
    for x, y, z in V_game:
        dx, dz = x + 0.0045, z - 0.004
        th = math.atan2(dx, dz)
        back = max(0.0, -math.cos(th)) ** 0.8
        top = 1.500 + 0.012 + 0.052 * back + 0.003
        r_out = 0.082 + 0.012 * back
        r = math.hypot(dx, dz)
        if y < top + margin and r < r_out + margin and r > 0.04:
            k = (r_out + margin) / r
            x, z = -0.0045 + dx * k, 0.004 + dz * k
        out.append((x, y, z))
    return out


def build_hair13(var):
    rows = J12.hair_cap_rows(var)
    m = J9.M()
    m.grid([[tuple(p) for p in r] for r in rows], wrap=True, cap0=True)
    x, _, z = m.v[-1]
    m.v[-1] = (x, J12.HEAD_TOP + 0.016, z)
    m.v = [tuple(p) for p in J11.head_to_game(np.array(m.v))]
    J9.finish("hair_mass", m, HAIR13, bright=1.0)
    mb = J9.M()
    (back_hair_gathered if HAAR == "zopf" else back_hair)(mb)
    mb.v = clear_collar([tuple(p) for p in J11.head_to_game(np.array(mb.v))])
    J9.finish("hair_back", mb, HAIR13, solid=0.004, bright=0.95)
    ml = J9.M()
    if HAAR == "zopf":
        for lk in LOOSE_LOCKS:
            build_lock(ml, *lk)
        for i, (phi, w) in enumerate(GATHER):
            build_lock_path(ml, gathered_center(phi), phi, w, 0.7 * i, 1 if phi > 0 else -1, wave=0.35, turn=0.25)
    else:
        for lk in LOCKS:
            build_lock(ml, *lk)
    ml.v = clear_collar([tuple(p) for p in J11.head_to_game(np.array(ml.v))])
    J9.finish("hair_locks", ml, HAIR13, bright=1.12)
    if HAAR == "zopf":
        g = J11.head_to_game(np.array([hair_point(180.0, NAPE_Y, 0.014)]))[0]
        C, T = build_queue(g)
        build_bow(C[0], T[0])


J12.build_grip_hand12 = build_grip_hand13
J12.build_free_hand12 = build_free_hand13
J12.build_hair = build_hair13

J12.main()
