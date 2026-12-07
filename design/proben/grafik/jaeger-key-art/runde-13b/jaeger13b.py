"""Jaeger Runde 13b (Issue #938): nur das offene Haar neu, alles andere wie Runde 13.

Urteil zu Runde 13: offenes Haar gewaehlt, die Straehnen wirkten aber verfilzt. Darum hier:
- 18 statt 10 Straehnen, je etwa halb so dick (0,005 statt 0,010), als flache Baender (Rautenquerschnitt) statt Roehren.
- kaum Drehung, ruhige gleichmaessige Welle; benachbarte Straehnen wellen fast im Takt, alle fallen nach hinten-unten.
- Spitzen laufen spitz aus (Breite gegen null), Laengen unten leicht versetzt.
- Kappe und Schale darunter bleiben (keine Luecken auf den Kopf).

Aufruf:  blender --background --python jaeger13b.py     (JAEGER_AUS=pfad.glb, Standard jaeger13b_erhoben.glb)
Laedt runde-13/jaeger13.py (ohne dessen main-Aufruf) und ersetzt dort LOCKS und build_lock_path.
"""
import math
import os
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger13b_erhoben.glb"))
os.environ["JAEGER_HAAR"] = "offen"


def load_r13():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-13", "jaeger13.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nJ12.main()")]
    mod = types.ModuleType("jaeger13")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J13 = load_r13()
J12, J9, sst = J13.J12, J13.J9, J13.sst
J12.HERE = HERE

# (phi, y_end, Breite, Phase, Drehsinn): je Seite neun Baender, von der Schlaefe bis zur Mitte hinten.
# Laengen leicht versetzt (+-1 cm im Wechsel), damit die Unterkante nicht wie ein Block wirkt.
_SIDE = [(44, -0.066, 0.012), (60, -0.104, 0.014), (76, -0.146, 0.016), (92, -0.162, 0.017), (108, -0.156, 0.017),
         (124, -0.150, 0.017), (140, -0.140, 0.017), (156, -0.146, 0.018), (172, -0.140, 0.018)]
LOCKS = []
for i, (p, ye, w) in enumerate(_SIDE):
    LOCKS.append((-p, ye + (0.008 if i % 2 else 0.0), w, 0.25 * i, 1))          # Phase steigt langsam: Wellen laufen
    LOCKS.append((p, ye + (0.0 if i % 2 else 0.008), w, 0.25 * i + 0.3, -1))    # wie gekaemmt nebeneinander her
J13.LOCKS = LOCKS


def lock_profile(phi, y_end):
    """Wie Runde 13, aber die Spitze faellt nach unten aus und knickt nicht waagerecht nach aussen."""
    side = abs(math.sin(math.radians(phi)))
    return [(0.082, 0.000), (0.040, 0.010), (-0.018, 0.016 + 0.006 * side),
            (y_end + 0.040, 0.024 + 0.004 * side), (y_end + 0.012, 0.031), (y_end, 0.035)]


J13.lock_profile = lock_profile
J13.LOCK_N = 9


def cap_point(phi, t, de):
    """Punkt auf der Haarkappe aus Runde 12 (gleiche Formel wie hair_cap_rows), de = Abstand nach innen (-) oder aussen (+)."""
    var = J12.HEAD_VAR[J12.KOPF]
    yc = float(J13.J11.ycut(np.array([math.radians(phi)]))[0])
    y = 0.110 - (0.110 - yc) * t ** 1.1
    p = np.array(J12.head_surface(y, phi, var))
    k = 0.12 * (1 - t) + 0.035 * t
    q = J12.HAIR_C + (p - J12.HAIR_C) * (1 + k)
    d = q - J12.HAIR_C
    return q + d / np.linalg.norm(d) * de


def lock_center(phi, y_end):
    """Straehne waechst knapp unter dem Wirbel schmal aus der Kappe (2 mm darunter) und faellt dann wie in Runde 13."""
    prof = lock_profile(phi, y_end)
    t0 = float(os.environ.get("WURZEL_T", "0.20")); d0 = float(os.environ.get("WURZEL_D", "-0.006"))
    pts = [cap_point(phi, t0, d0), cap_point(phi, 0.50, 0.0005)] + [J13.hair_point(phi, y, e) for y, e in prof[2:]]
    return [np.array(tuple(p)) for p in J9.crpath([J12.V(tuple(p)) for p in pts], J13.LOCK_N)]


_cap_rows_r12 = J12.hair_cap_rows


def hair_cap_rows(var, cols=20, ts=(0.0, 0.22, 0.45, 0.68, 0.86, 1.0)):
    """Kappe aus Runde 12 mit Graten: jede zweite Spalte 2,5 mm hoeher, die Grate laufen vom Wirbel nach unten wie die
    Straehnen darunter. Ohne Hut liest der Oberkopf so als gekaemmtes Haar statt als glatte Haube."""
    rows = _cap_rows_r12(var, cols, ts)
    for ri in range(1, len(ts) - 1):
        for c in range(cols):
            q = np.array(rows[ri][c])
            d = q - J12.HAIR_C
            rows[ri][c] = q + d / np.linalg.norm(d) * (0.0025 if c % 2 == 0 else -0.0005) * min(1.0, ts[ri] / 0.3)
    return rows


J12.hair_cap_rows = hair_cap_rows


J13.lock_center = lock_center


def build_lock_path(m, P, phi, wide, phase, spin, wave=1.0, turn=0.7):
    """Flaches Band: Rautenquerschnitt (Breite wide, Dicke 0,005), ruhige Welle, kaum Drehung, spitz auslaufend."""
    n = len(P)
    s = np.linspace(0.0, 1.0, n)
    ph = math.radians(phi)
    d_out = np.array((math.sin(ph), 0.0, math.cos(ph)))
    d_lat = np.array((math.cos(ph), 0.0, -math.sin(ph)))
    env = sst(0.15, 0.5, s) * (0.35 + 0.65 * sst(50.0, 85.0, abs(phi)))   # Schlaefenstraehnen fast glatt
    P = P + d_lat[None, :] * (0.011 * env * np.sin(2 * math.pi * 1.5 * s + phase))[:, None]
    P = P + d_out[None, :] * (0.004 * env * np.cos(2 * math.pi * 1.5 * s + phase))[:, None]
    T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1)[:, None]
    taper = np.maximum(1.0 - 0.94 * sst(0.45, 1.0, s) ** 1.2, 0.06)   # bis zur Mitte voll breit, dann spitz
    taper = taper * (0.5 + 0.5 * sst(0.0, 0.25, s))                    # am Wirbel schmal, sonst klumpen die Wurzeln
    twist = spin * 0.25 * sst(0.3, 1.0, s)                             # hoechstens ~14 Grad Drehung
    thick = 0.0050
    rows = []
    for i in range(n):
        N = d_out - T[i] * (d_out @ T[i])
        N /= np.linalg.norm(N)
        B = np.cross(T[i], N)
        c, sn = math.cos(twist[i]), math.sin(twist[i])
        row = []
        for u0, v0 in ((1, 0), (0, 1), (-1, 0), (0, -1)):
            u, v = u0 * wide * taper[i], v0 * thick * min(1.0, taper[i] * 1.6)
            row.append(tuple(P[i] + B * (u * c - v * sn) + N * (u * sn + v * c)))
        rows.append(row)
    m.grid(rows, wrap=True, cap1=True)                                  # Wurzel liegt in der Kappe: kein Deckel noetig


J13.build_lock_path = build_lock_path


# =================================================================================================================================
# HUT an Kopf B und Haar angepasst. Die Krone wird je Spalte aus dem Umriss von Haar und Kopf im Hut-System bemessen (plus 5 mm),
# oben steif verjuengt; die Krempe behaelt ihre breite, kantige Aussenkante. Gekippt zur freien Seite (-x), damit die Krempe
# ueber der Pistole hoch bleibt; vorn leicht gesenkt, damit das Gesicht im Schatten liegt.
# JAEGER_HUT=an|aus  (aus: kein Hut, Haar oben vollstaendig)
# =================================================================================================================================
HUT = os.environ.get("JAEGER_HUT", "an")
HAT_Y0 = 1.752                    # Unterkante der Krone an der Drehachse
HAT_ROLL = math.radians(-4.0)     # zur freien Seite gekippt
HAT_PITCH = math.radians(4.0)     # vorn gesenkt
MARGIN = 0.005
NCOL = 16


def hat_frame(cx, cz):
    cr, sr = math.cos(HAT_ROLL), math.sin(HAT_ROLL)
    cp, sp = math.cos(HAT_PITCH), math.sin(HAT_PITCH)
    Rr = np.array([[cr, sr, 0], [-sr, cr, 0], [0, 0, 1.0]])       # rechte Seite (+x) sinkt bei positivem Winkel
    Rp = np.array([[1.0, 0, 0], [0, cp, -sp], [0, sp, cp]])       # vorn (+z) sinkt bei positivem Winkel
    R = Rp @ Rr
    pv = np.array((cx, HAT_Y0, cz))
    return R, pv


def game_verts(prefixes):
    out = []
    for ob in J9.OBJS:
        if ob.type == "MESH" and ob.name.split(".")[0].startswith(prefixes):
            mw = ob.matrix_world
            for v in ob.data.vertices:
                w = mw @ v.co
                out.append((w.x, w.z, -w.y))
    return np.array(out)


def build_hat13b():
    if HUT == "aus":
        return
    G = game_verts(("hair", "head"))
    top = G[G[:, 1] > HAT_Y0 - 0.01]
    cx, cz = float(np.mean([top[:, 0].min(), top[:, 0].max()])), float(np.mean([top[:, 2].min(), top[:, 2].max()]))
    R, pv = hat_frame(cx, cz)
    L = (G - pv) @ R                                          # ins Hut-System (Zeilenvektoren: R^T angewandt)
    H = max(float(L[:, 1].max()) + 0.034, 0.118)
    ths = [2 * math.pi * c / NCOL for c in range(NCOL)]

    def support(y_lo, th):
        sel = L[L[:, 1] >= y_lo]
        if len(sel) == 0:
            return 0.0
        return float((sel[:, 0] * math.sin(th) + sel[:, 2] * math.cos(th)).max()) + MARGIN

    base = [support(-0.032, th) / math.cos(math.pi / NCOL) for th in ths]
    rings = [(0.0, 1.0), (0.42 * H, 0.95), (0.86 * H, 0.80), (H, 0.56)]
    crown = []
    for ri, (dy, f) in enumerate(rings):
        row = []
        for c, th in enumerate(ths):
            dent = 1 - 0.07 * min(1.0, max(0, ri - 1) / 2.0) * math.cos(2 * th)
            r = base[c] * f * dent
            if dy < H - 0.001:
                r = max(r, support(dy - 0.012, th) / math.cos(math.pi / NCOL))
            row.append((r * math.sin(th), dy, r * math.cos(th)))
        crown.append(row)

    def to_game(pts):
        return [tuple(np.array(p) @ R.T + pv) for p in pts]

    ax = [J12.V(tuple(np.array((0.0, y, 0.0)) @ R.T + pv)) for y in np.linspace(0, H, 8)]
    m = J9.M()
    m.grid([to_game(r) for r in crown], wrap=True, cap1=True)
    m.v[-1] = tuple(np.array((0.0, H + 0.0015, 0.0)) @ R.T + pv)
    J9.finish("hat_crown", m, J12.FELT, axis=ax, bright=J12.BRIGHT)

    # Krempe: Innenring liegt auf der Kronen-Unterkante (Sehnenmitte zwischen den Kronenecken), Aussenring breit und nach vorn versetzt
    def base_at(k):                                           # k = Spalte der Krempe (2 * NCOL)
        if k % 2 == 0:
            return base[k // 2]
        a, b = base[(k // 2) % NCOL], base[(k // 2 + 1) % NCOL]
        return 0.5 * (a + b) * math.cos(math.pi / NCOL)
    rout, fwd = (0.300, 0.318), 0.040
    P = []
    for rf in (0.0, 0.6, 1.0):
        row = []
        for k in range(2 * NCOL):
            th = 2 * math.pi * k / (2 * NCOL)
            cs, sn = math.cos(th), math.sin(th)
            front, back = max(0.0, cs), max(0.0, -cs)
            w = rf ** 3
            dy = w * (0.040 * back + 0.026 * abs(sn) ** 1.5 * (1 - front) - 0.034 * front ** 1.6)
            ri = base_at(k)
            xi, zi = ri * sn, ri * cs
            xo, zo = rout[0] * sn, rout[1] * cs + fwd
            row.append((xi + (xo - xi) * rf, -0.002 + dy, zi + (zo - zi) * rf))
        P.append(to_game(row))
    m = J9.M()
    m.grid(P, wrap=True)
    J9.finish("hat_brim", m, J12.FELT, solid=0.0075, offset=0.0, axis=ax, bright=J12.BRIGHT)

    # Band: zwei Ringe auf der Kronenflaeche, 1,5 mm darueber
    P = []
    for dy in (0.010, 0.052):
        t = dy / rings[1][0]
        row = []
        for c, th in enumerate(ths):
            r0 = math.hypot(crown[0][c][0], crown[0][c][2])
            r1 = math.hypot(crown[1][c][0], crown[1][c][2])
            r = r0 + (r1 - r0) * min(t, 1.0) + 0.0015
            row.append((r * math.sin(th), dy, r * math.cos(th)))
        P.append(to_game(row))
    m = J9.M()
    m.grid(P, wrap=True)
    J9.finish("hat_band", m, J12.BAND, solid=0.003, offset=1.0, axis=ax, bright=J12.BRIGHT)


J12.build_hat = build_hat13b
J12.main()
