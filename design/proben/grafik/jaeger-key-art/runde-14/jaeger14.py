"""Jaeger Runde 14 (Issue #938): Pistolenhand neu fuer beide Fassungen, Locken nur fuer die Fassung ohne Hut.

Urteil zu Runde 13b: Haar mit Hut passt (bleibt unveraendert). Ohne Hut wirkt es glatt wie ein Topfschnitt, und die
Pistolenhand sieht seltsam aus (kleine Faust tief am Griff, Finger umschliessen nicht, Handgelenk knickt).

Hand: echter Pistolengriff in Griff-Koordinaten (s laengs des Griffs, u Breite, v nach vorn):
- Handflaeche rechts und hinten am Griff, Ballen hinter dem Rueckenstueck; der Griff laeuft schraeg durch die Faust.
- Mittel-, Ring- und kleiner Finger legen sich ueber die Vorderseite des Griffs, Spitzen auf der linken Seite.
- Zeigefinger gestreckt seitlich am Rahmen ueber dem Abzugsbuegel, Daumen links seitlich am Griff.
- Handgelenk gerade: Das Handgelenk wird so gesetzt, dass Ellbogen -> Handgelenk -> Knoechel auf einer Linie liegen
  (der Arm folgt per IK, die Pistole bleibt wo sie war, damit Muendung und Krempe unveraendert frei bleiben).

Haar (nur JAEGER_HUT=aus): siehe Abschnitt HAAR.

Aufruf:  blender --background --python jaeger14.py   (JAEGER_HUT=an|aus, JAEGER_AUS=pfad.glb)
Laedt runde-13b/jaeger13b.py ohne dessen main-Aufruf.
"""
import math
import os
import types

import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", "..", "tools", "models")))
import figur_bausteine as FB  # noqa: E402  (allgemeine Bausteine: Straehne, Guertel, Taille, Griff-Hand)
HUT = os.environ.get("JAEGER_HUT", "an")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger14_erhoben.glb" if HUT != "aus" else "jaeger14_ohne_hut_erhoben.glb"))


def load_r13b():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-13b", "jaeger13b.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rstrip().rfind("\nJ12.main()")]
    mod = types.ModuleType("jaeger13b")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J13B = load_r13b()
J13, J12, J9, sst = J13B.J13, J13B.J12, J13B.J9, J13B.sst
J11 = J12.J11
J12.HERE = HERE


nrm = FB.nrm


# =================================================================================================================================
# PISTOLENHAND (Pistolen-Koordinaten wie Runde 11: Lauf -y, oben +z; Griff-Rahmen gp(s, u, v))
# Griff gemessen: s 0..0.10 (darunter Kolbenkappe), u +-0.022, v -0.030 (Rueckenstueck) .. +0.020 (Vorderseite).
# =================================================================================================================================
gp = J11.gp
R_F = 0.0110                                           # Fingerradius (Handschuh), groesser als Runde 13

# drei Finger um den Griff: (s, Radius) – MCP rechts vorn, PIP vorn rechts, DIP vorn links, Spitze links
WRAP = [(0.020, 1.00), (0.041, 0.97), (0.061, 0.88)]


def wrap_finger(s, k):
    return FB.finger_um_griff(gp, s, R_F * k)


def index_finger():
    p0 = gp(0.001, 0.031, 0.004)
    fwd = np.array((0.0, -1.0, 0.04))                  # gestreckt nach vorn, am Rahmen entlang ueber dem Abzugsbuegel
    side = np.array((0.033, 0.0, 0.0))
    pts = [p0, p0 + fwd * 0.030 + np.array((0.002, 0, 0.002)), p0 + fwd * 0.048, p0 + fwd * 0.062]
    pts[1][0] = pts[2][0] = side[0]
    pts[3][0] = side[0] - 0.002
    return pts, (R_F * 1.0, R_F * 0.95, R_F * 0.88, R_F * 0.78)


def thumb():
    return [gp(0.060, -0.018, -0.040), gp(0.034, -0.032, -0.024), gp(0.014, -0.031, -0.008), gp(0.000, -0.028, 0.004)], \
           (0.0175, 0.0135, 0.0118, 0.0100)


KNUCKLE = gp(0.034, 0.032, -0.002)                     # Mitte der Knoechellinie (rechts am Griff)
HEEL = gp(0.050, 0.004, -0.044)                        # Handballen hinter dem Rueckenstueck
PALM_L = 0.082                                         # Handgelenk -> Knoechel


def set_wrist(pm, rot):
    """Handgelenk so setzen, dass Ellbogen, Handgelenk und Knoechel fluchten (gerades Handgelenk)."""
    R = np.array([[rot[i][j] for j in range(3)] for i in range(3)])

    def inv(g):
        g = np.asarray(g, float)
        B = np.array((g[0], -g[2], g[1]))
        return (B - pm.Wb) @ R + pm.WL

    K = pm(KNUCKLE)[0]
    wr, d = FB.handgelenk_fluchten(K, lambda w: J11.ik(J11.SH_R, w, J11.L_UP, J11.L_FORE, (0.35, -1.0, -0.25)), PALM_L,
                                   start=pm(J11.WJ_P)[0])
    wj = inv(wr)
    toward_elbow = inv(wr - d * 0.03) - wj
    print("HANDGELENK alt", np.round(pm(J11.WJ_P)[0], 3), "neu", np.round(wr, 3))
    J11.WJ_P = wj
    J11.W0_P = wj - toward_elbow
    return wj


def build_grip_hand14(pm):
    m = J9.M()
    for s, k in WRAP:
        pts, rr = wrap_finger(s, k)
        J12.finger(m, pts, rr, sides=6, n=5, up=tuple(J11.G_AX))
    ip, rr = index_finger()
    J12.finger(m, ip, rr, sides=6, n=4, up=(1.0, 0, 0))
    tp, rr = thumb()
    J12.finger(m, tp, rr, sides=6, n=4, up=(-1.0, 0, 0))
    wj, w0 = J11.WJ_P, J11.W0_P
    d = nrm(KNUCKLE - wj)
    # Handrücken/Handflaeche: flacher Block vom Handgelenk ueber den Ballen zur Knoechellinie, breit laengs des Griffs
    mid = wj + d * 0.040 + (HEEL - (wj + d * (d @ (HEEL - wj)))) * 0.45
    J12.flat_tube(m, [wj - d * 0.004, mid, KNUCKLE - d * 0.006], (0.026, 0.040, 0.044), (0.022, 0.024, 0.016),
                  tuple(J11.G_AX), sides=8, n=4)
    J12.flat_tube(m, [HEEL + d * 0.012, gp(0.040, -0.020, -0.030)], (0.020, 0.016), (0.016, 0.015), tuple(J11.G_AX), sides=6, n=2)
    u = nrm(wj - w0)
    J12.flat_tube(m, [wj - u * 0.006, wj + u * 0.034], (0.031, 0.034), (0.031, 0.034), tuple(J11.G_AX), sides=8, n=2)
    m.v = [tuple(q) for q in pm(np.array(m.v))]
    J9.finish("hand_r", m, J12.GLOVE, bright=1.45)


# =================================================================================================================================
# TAILLE: Guertel eng an der Taille (vorn leicht abgesenkt), Mantel darunter eingeschnuert und in Falten auseinander,
# Westenschoss nur in der vorderen Oeffnung und kuerzer, damit er nirgends durch den Mantel sticht.
# Schichten an der Taille (Abstand zur Koerperoberflaeche): Weste 0.007 | Mantel innen 0.010, aussen 0.018 | Guertel 0.022..0.028
# =================================================================================================================================
BELT_Y, BELT_H, BELT_DIP = 1.072, 0.023, 0.016          # Mitte hinten, halbe Hoehe, Absenkung vorn
COAT_R, VEST_R, BELT_R = 0.018, 0.007, 0.025
FOLD_TH = (1.05, 1.75, 2.45)                            # gezielte Faltenkanten, die am Guertel ansetzen (je Seite)


def belt_dip(th):
    return FB.senke_vorn(th, BELT_DIP)


def torso_r(th, y):
    T, _ = J11.torso_point(th, y, 0.0)
    return np.hypot(T[:, 0], T[:, 2])


def cinch(P, w, off):
    """Punkte radial zur Koerperoberflaeche + off ziehen, Gewicht w (je Punkt)."""
    return FB.radial_ziehen(P, w, lambda a, y: torso_r(a, y) + off)


def waist_shape(th, yn, P, off_t, folds=True):
    """Oberkante folgt dem Guertel, oben eingeschnuert, darunter gezielte Faltenkanten."""
    top = yn >= 0.999
    y = P[..., 1] - belt_dip(th) * sst(0.95, 1.09, yn)
    P = P.copy()
    P[..., 1] = y
    w = sst(0.92, 1.035, yn)
    P = cinch(P, w, off_t)
    if folds:
        g = sst(1.05, 0.90, yn) * (1 - 0.4 * sst(0.80, 0.50, yn))
        P = FB.radial_heraus(P, 0.022 * g * FB.faltenkanten(th, FOLD_TH, 0.13))
    return P


SKIRT_Y = np.array([0.40, 0.49, 0.58, 0.67, 0.76, 0.84, 0.91, 0.97, 1.02, 1.06, 1.09])


def skirt_grid14(panel, cols, off=0.0, ys=SKIRT_Y):
    yn = ys[:, None]
    u = np.linspace(0, 1, cols)[None, :]
    a_r, b_l = J11.front_edges(yn)
    if panel == "r":
        t0, t1 = a_r, np.pi - J11.vent(yn)
    else:
        t0, t1 = -np.pi + J11.vent(yn), b_l
    th = t0 + (t1 - t0) * u
    P = J12.coat12(th, yn + 0 * u, off)
    P = J11.push_out(P, 0.022 + off)
    return waist_shape(th, yn + 0 * u, P, COAT_R + off)


def build_skirt14():
    ax = [J9.V(0, y, 0) for y in np.linspace(0.4, 1.1, 20)]
    for pn in ("l", "r"):
        P = skirt_grid14(pn, 21)
        J9.finish("coat_" + pn, J11.grid_to_m(P), J12.COAT, solid=0.008, offset=-1.0, axis=ax, bright=J12.BRIGHT)


def build_waistcoat_skirt14():
    """Weste endet vorn sauber im Guertel: kein Schoss mehr unter dem Guertel (frueher Ursache der Durchdringung).
    Mit WESTENSCHOSS=1 laesst sich der kurze Schoss zum Vergleich noch bauen."""
    if os.environ.get("WESTENSCHOSS") != "1":
        return
    ys = np.array([0.88, 0.93, 0.98, 1.02, 1.06])
    yn = ys[:, None]
    u = np.linspace(-1, 1, 9)[None, :]
    a_r, _ = J11.front_edges(yn)
    th = u * (np.abs(a_r) + 0.10)                         # nur 0.10 rad unter die Mantelkante
    P = J12.coat12(th, yn + 0 * u, -0.022)
    P[..., 0] += 0.006 * sst(0.95, 0.88, yn) * np.sign(u)
    P = J11.push_out(P, 0.007)
    P = waist_shape(th, yn + 0 * u, P, VEST_R, folds=False)
    J9.finish("waistcoat_skirt", J11.grid_to_m(P), J12.WAISTCOAT, solid=0.004, offset=-1.0,
              axis=[J9.V(0, y, 0) for y in np.linspace(0.7, 1.1, 8)], bright=J12.BRIGHT)


def build_belt14():
    rows = FB.guertel_ringe(28, BELT_Y, BELT_H, BELT_DIP, torso_r, BELT_R)
    m = J9.M()
    m.grid([[tuple(q) for q in r] for r in rows], wrap=True)
    J9.finish("belt", m, J12.LEATHER, solid=0.006, offset=1.0, axis=[J9.V(0, y, 0) for y in np.linspace(0.9, 1.2, 8)], bright=1.3)
    # flache Schnalle: Rahmen aus vier Leisten, liegt 1 mm ueber dem Leder, folgt der Neigung des Guertels
    m = J9.M()
    FB.schnalle_rahmen(m, rows, 0.006)
    J9.finish("buckle", m, J12.SILVER)


J12.build_skirt = build_skirt14
J12.build_waistcoat_skirt = build_waistcoat_skirt14
J12.build_belt = build_belt14



# =================================================================================================================================
# HAAR OHNE HUT (nur JAEGER_HUT=aus; mit Hut bleibt das Haar aus 13b unveraendert):
# feine Baender aus 13b, dazu je Straehne eine S-Welle ueber die Laenge, Spitze dreht sich ein (zum Nacken) oder nach aussen,
# Laengen unregelmaessig, Seitenscheitel, Stirnansatz unregelmaessig, zwei Straehnen fallen in die Stirn.
# =================================================================================================================================
PART = 32.0                                              # Scheitel: Azimut (0 = vorn), zur Seite versetzt
_rng = np.random.default_rng(14)
LOCKS14 = []
STYLE = {}                                               # phi -> (Eindrehen: +1 aussen / -1 innen, Staerke, S-Phase)
for i, (p, ye, w) in enumerate(J13B._SIDE):
    for sg in (-1, 1):
        phi = sg * p
        dy = float(_rng.uniform(-0.026, 0.014)) * (0.5 if p < 70 else 1.0)
        curl = 1 if (i + (sg > 0)) % 3 else -1
        if p < 70:
            curl = -1                                   # Schlaefe: Spitze dreht zum Gesicht hin ein, sticht nicht ab
        STYLE[phi] = (curl, float(_rng.uniform(0.75, 1.15)), float(_rng.uniform(0, 2 * math.pi)))
        LOCKS14.append((phi, ye + dy, w, STYLE[phi][2], -sg))


def build_lock_path14(m, P, phi, wide, phase, spin, wave=1.0, turn=0.7):
    """S-Welle (eine volle Periode) quer und leicht nach aussen, Spitze dreht sich ein oder aus und hebt sich etwas."""
    curl, amp, _ = STYLE.get(phi, (1, 1.0, phase))
    s = np.linspace(0.0, 1.0, len(P))
    d_out, d_lat = FB.richtungen(phi)
    env = sst(0.12, 0.45, s) * (0.45 + 0.55 * sst(50.0, 85.0, abs(phi)))   # Schlaefen welliger nur halb
    P = FB.welle_mit_locke(P, d_out, d_lat, amp, phase, curl, huelle=env)
    return _lock_band(m, P, phi, wide, spin)


def _lock_band(m, P, phi, wide, spin, thick=0.0050):
    FB.band_entlang(m, P, FB.richtungen(phi)[0], wide, spin, thick)


_angd = FB.winkel_diff


PART_LINE = []                                           # Punkte in der Scheitelrinne (fuer den Hautstreifen)


def hair_cap_rows14(var, cols=24, ts=(0.0, 0.12, 0.26, 0.42, 0.58, 0.72, 0.86, 1.0)):
    """Kappe mit Seitenscheitel (eine Spalte liegt genau auf dem Scheitel: Rinne, Nachbarn aufgeworfen), Grate wie 13b,
    Stirnansatz unregelmaessig: vorn springt die Haarlinie spaltenweise um einige Millimeter."""
    PART_LINE.clear()
    phis = [((PART - 180.0 + 360.0 * k / cols + 180.0) % 360.0) - 180.0 for k in range(cols)]
    jit = [0.0] * cols
    for c, ph in enumerate(phis):
        front = float(sst(75.0, 25.0, abs(ph)))
        jit[c] = front * (0.0100 * math.sin(ph * 0.21 + 0.7) + 0.0070 * math.cos(ph * 0.53 + 2.0))
    rows = []
    for t in ts:
        row = []
        for c, ph in enumerate(phis):
            yc = float(J11.ycut(np.array([math.radians(ph)]))[0]) + jit[c]
            y = 0.110 - (0.110 - yc) * t ** 1.1
            p = np.array(J12.head_surface(y, ph, var))
            k = 0.12 * (1 - t) + 0.035 * t - 0.025 * max(0.0, t - 0.86) / 0.14
            q = J12.HAIR_C + (p - J12.HAIR_C) * (1 + k)
            d = (q - J12.HAIR_C) / np.linalg.norm(q - J12.HAIR_C)
            dp = abs(_angd(ph, PART))
            pw = float(sst(0.06, 0.22, t)) * float(sst(1.0, 0.9, t) * 0.6 + 0.4) * float(sst(90.0, 40.0, abs(ph)) * 0.0 + 1.0)
            if t > 0.0 and t < 1.0:
                if dp < 1.0:
                    q = q - d * 0.0085 * pw
                    PART_LINE.append((q.copy(), d.copy(), t))
                elif dp < 16.0:
                    q = q + d * 0.0050 * pw
                else:
                    q = q + d * (0.0025 if c % 2 == 0 else -0.0005) * min(1.0, t / 0.3)
            row.append(q)
        rows.append(row)
    rows.append([J12.HAIR_C + (q - J12.HAIR_C) * (1 - 0.012 / (1 + 0.012)) for q in rows[-1]])
    return rows


def fringe_center(pts_spec):
    pts = []
    for kind, a, b, c in pts_spec:
        pts.append(J13B.cap_point(a, b, c) if kind == "cap" else J13.hair_point(a, b, c))
    return np.array([tuple(p) for p in J9.crpath([J12.V(tuple(p)) for p in pts], 9)])


# zwei Straehnen aus dem Scheitel: eine faellt schraeg in die Stirn (endet ueber der Braue, frei vom Auge),
# eine kuerzere legt sich an die Schlaefe
FRINGE = [
    ([("cap", PART - 8, 0.30, -0.003), ("cap", PART - 14, 0.70, 0.004), ("hp", PART - 22, 0.070, 0.016),
      ("hp", PART - 30, 0.050, 0.014), ("hp", PART - 36, 0.040, 0.016)], 0.011, 1),
    ([("cap", PART + 8, 0.30, -0.003), ("cap", PART + 14, 0.72, 0.004), ("hp", PART + 22, 0.066, 0.016),
      ("hp", PART + 30, 0.040, 0.014), ("hp", PART + 34, 0.022, 0.017)], 0.010, -1),
]

_build_hair13 = J12.build_hair


def build_hair14(var):
    _build_hair13(var)
    m = J9.M()
    for spec, w, spin in FRINGE:
        P = fringe_center(spec)
        n = len(P)
        s = np.linspace(0, 1, n)
        P = P + np.array((0.0, 1.0, 0.0))[None, :] * (0.006 * sst(0.75, 1.0, s) ** 2)[:, None]
        _lock_band(m, P, PART, w, spin, thick=0.0045)
    m.v = [tuple(p) for p in J11.head_to_game(np.array(m.v))]
    J9.finish("hair_fringe", m, J13.HAIR13, bright=1.12)
    # Scheitel: schmaler Hautstreifen von der Stirn ueber den Oberkopf bis zum Wirbel, per Strahl auf die Kappe gelegt.
    # Nur so liest die Linie in Low Poly ohne Textur; die Rinne in der Kappe gibt vorn zusaetzlich eine Kerbe.
    import bpy
    front = PART_LINE[-1][0]
    strahlen, breiten = [], []
    zs = np.linspace(front[2] - 0.003, -0.040, 16)
    for z in zs:
        f = (z - zs[-1]) / (zs[0] - zs[-1])
        x = front[0] * (0.55 + 0.45 * f)                  # laeuft nach hinten leicht zur Mitte
        o_g, u_g, h_g = J11.head_to_game(np.array([(x, 0.30, z), (x, 0.20, z), (x, 0.30, z - 0.01)]))
        strahlen.append((o_g, u_g - o_g, h_g - o_g))
        breiten.append(0.0030 * (0.35 + 0.65 * math.sin(math.pi * (0.15 + 0.85 * f))))
    rows = FB.streifen_per_strahl(bpy.data.objects["hair_mass"], strahlen, breiten)
    ms = J9.M()
    ms.grid(rows)
    J9.finish("hair_part", ms, J12.SKIN, bright=0.9)


if HUT == "aus":
    J13.LOCKS = LOCKS14
    J13.LOCK_N = 11
    J13.build_lock_path = build_lock_path14
    J12.hair_cap_rows = hair_cap_rows14
    J12.build_hair = build_hair14


_main12 = J12.main


def main14():
    rot = J9.pistol_basis(J11.AIM)
    set_wrist(J11.PistolMap(rot), rot)
    _main12()


J12.build_grip_hand12 = build_grip_hand14

main14()
