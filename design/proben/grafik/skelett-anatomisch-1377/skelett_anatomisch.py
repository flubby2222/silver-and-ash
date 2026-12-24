"""Probestueck zu Issue #1377: Armbrust-Skelett anatomisch ueberarbeitet (ausserhalb des Spiels).

Neu gegenueber assets/models/crossbow_skeleton_*.glb (tools/models/crossbow_skeleton.py):
  Wirbelsaeule als S-Kurve mit Einzelwirbeln und Dornfortsaetzen, Brustkorb aus zehn Rippenpaaren (kegelfoermig, ovaler
  Querschnitt, Rippenknorpel dunkel) mit Brustbein, Schluesselbein und Schulterblatt, Becken aus Darmbeinschaufeln,
  Kreuzbein, Scham- und Sitzbein; Oberschenkel mit Hals und Kopf, Kniescheibe, Schien- und Wadenbein, Fuss mit Zehen;
  Oberarm, Elle und Speiche, Haende mit Fingern; Unterkiefer mit aufsteigendem Ast. Haltungen mit Standbein und
  Spielbein, keine T-Pose. Die Armbrust (Fassung F), die Textur-Malerei und die Palette stammen unveraendert aus dem
  alten Skript; es wird mit exec geladen (ohne den Aufruf von main()).

Runde 2 (Urteil des Menschen: "Mit dem Kiefer des Skeletts stimmt etwas nicht"): Schaedel und Unterkiefer neu aus
  tools/models/schaedel_bausteine.py. Der Mund oeffnet sich als Drehung um das Kiefergelenk (POSES: "mund" in Grad).
  Hals und Lende laufen als durchgehende Wirbelkette, die Schulterplatte sitzt auf dem Gelenk.

Aufruf:
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python <dieses Skript>
Ausgabe nach modelle/: <variante>_<haltung>.glb und .png. Varianten: wache (A), gebeugt (B). Haltungen: rest, announce.
"""

import math
import os
import sys

MYDIR = os.path.dirname(os.path.abspath(__file__))
HERE = MYDIR
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
ALT = os.path.join(ROOT, "tools", "models", "crossbow_skeleton.py")
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
# Seit dem Einbau (#1453) steht unter ALT das neue Skelett; die Probe baut auf dem Stand davor auf, der hier liegt.
# __file__ bleibt ALT, damit ROOT und psx von dort aus gefunden werden.
_src = open(os.path.join(MYDIR, "vorher", "crossbow_skeleton_497.py"), encoding="utf-8").read().rstrip()
assert _src.endswith("main()")
_ns = {"__file__": ALT, "__name__": "crossbow_skeleton_alt"}
exec(compile(_src[:-len("main()")], ALT, "exec"), _ns)
globals().update({k: v for k, v in _ns.items() if not k.startswith("__")})

import numpy as np  # noqa: E402,F811
import schaedel_bausteine as sb  # noqa: E402
from psx import G  # noqa: E402
from mathutils import Matrix  # noqa: E402,F811

OUT = os.environ.get("SKELETT_OUT") or os.path.join(MYDIR, "modelle")
MAX_TRI = 4000


def rx(th, q):
    return Matrix.Rotation(th, 3, "X") @ V(*q)


def bn(p, pts, rad, rect="bone", sides=5, ref=(0, 1, 0)):
    """Rohr durch pts (Weltachsen). rad: je Punkt Zahl (rund) oder (halbe Breite, unten, oben)."""
    c = [V(*q) for q in pts]
    sh = [(r, r, r) if np.isscalar(r) else r for r in rad]
    p.loft(tube(c, sh, sides, ref_up=V(*ref)), rect)
    # Die Kappe von loft ragt ein Viertel des letzten Ringabstands hinaus: Lange Knochen endeten dadurch als Dorn, das
    # Wadenbein stach durch den Fuss in den Boden (Runde 2). Die beiden Pole (zuletzt angelegt) ruecken heran.
    if rect.startswith("bone"):
        p.bm.verts.ensure_lookup_table()
        for pole, end, inner in ((-2, 0, 1), (-1, -1, -2)):
            seg = c[end] - c[inner]
            p.bm.verts[pole].co = G(c[end] + seg.normalized() * min(seg.length * 0.25, max(sh[end]) * 0.4) - p.pivot)


def ball(p, c, r, rect="bone", sides=5):
    c = V(*c)
    rings = [[c + V(r * 0.55 * math.sin(2 * math.pi * k / sides), -r * 0.8, r * 0.55 * math.cos(2 * math.pi * k / sides)) for k in range(sides)],
             [c + V(r * math.sin(2 * math.pi * k / sides), 0, r * math.cos(2 * math.pi * k / sides)) for k in range(sides)],
             [c + V(r * 0.55 * math.sin(2 * math.pi * k / sides), r * 0.8, r * 0.55 * math.cos(2 * math.pi * k / sides)) for k in range(sides)]]
    p.loft(rings, rect)


def unit(v):
    v = np.array(v, float)
    return v / np.linalg.norm(v)


# --- Koerper aus Gelenken -------------------------------------------------------------------------------------------

SPINE = np.array([(-0.03, -0.075), (0.06, -0.058), (0.17, -0.040), (0.27, -0.055), (0.38, -0.085), (0.50, -0.078),
                  (0.58, -0.050), (0.66, -0.012), (0.73, 0.020)])
LUMBAR = (0.06, 0.13, 0.20)
THORACIC = (0.28, 0.34, 0.40, 0.46, 0.52, 0.575)
CERVICAL = (0.62, 0.67, 0.715)
W_RIB = (0.080, 0.105, 0.125, 0.140, 0.150, 0.156, 0.158, 0.152, 0.140)
D_RIB = (0.085, 0.105, 0.120, 0.130, 0.135, 0.135, 0.130, 0.118, 0.105)
RIB_STEP = 0.040
RIB_TOP = 0.585            # Hoehe ueber dem Beckenmittelpunkt, an der die erste Rippe sitzt


class Body:
    def __init__(self, cfg):
        self.cfg = cfg
        self.P = V(*cfg["pelvis"])
        top, bot = self.spine(0.58), self.spine(0.27)
        self.th = math.atan2(top.z - bot.z, top.y - bot.y)
        self.O = self.spine(RIB_TOP)

    def spine(self, dy):
        c = self.cfg
        z = float(np.interp(dy, SPINE[:, 0], SPINE[:, 1]))
        bump = math.sin(math.pi * min(max((dy - 0.2) / 0.45, 0.0), 1.0))
        z += c["kyph"] * -0.035 * bump + c["lean"] * max(dy, 0.0)
        x = c["sway"] * min(max(dy / 0.7, 0.0), 1.0) ** 1.5
        return V(self.P.x + x, self.P.y + dy, self.P.z + z)

    def C(self, q):
        """Brustkorb-Koordinaten (x rechts, y oben, z vorn; Ursprung an der ersten Rippe) -> Welt."""
        return self.O + rx(self.th, q)

    def Cd(self, q):
        return rx(self.th, q)


def spine_bones(p, B):
    sb.wirbelkette(p, [B.spine(dy) for dy in (0.02, 0.075, 0.13, 0.185, 0.24, 0.29)], 0.030, 0.018, dorn=0.040)      # Lende
    for dy in THORACIC:
        a, b = B.spine(dy - 0.012), B.spine(dy + 0.012)
        r = 0.027 if dy < 0.25 else (0.024 if dy < 0.6 else 0.019)
        bn(p, [a, b], [(r, r * 0.9, r * 0.9)] * 2, "bone_dark", 4, ref=(0, 0, 1))
        c = B.spine(dy)
        tip = c + V(0, -0.035 if dy > 0.28 else -0.005, -0.062 if dy < 0.6 else -0.045)
        if dy < 0.6:
            p.spike(c + V(0, 0, -0.018), tip, 0.0085, "bone_dark")


def ribcage_anat(p, B):
    n = len(W_RIB)
    fronts = []
    for i in range(n):
        h = -0.015 - RIB_STEP * i
        W, D = W_RIB[i], D_RIB[i]
        angles = (0, 55, 115, 172) if 1 <= i <= 6 else ((0, 45, 100, 150) if i == 0 else (0, 50, 120))
        pts = []
        s0 = B.spine(RIB_TOP + h * math.cos(B.th))
        delta = s0 - B.C((0, h, 0))
        for s in (1, -1):
            row = []
            for a in angles:
                t = math.radians(a)
                q = (s * W * math.sin(t), h - 0.07 * a / 180.0, D * 0.5 * (1 - math.cos(t)))
                row.append(B.C(q) + delta * (1 - a / 175.0))
            pts.append(row)
        for row in pts:
            cart = len(angles) == 4
            k = 2 if cart else len(angles) - 1
            shape = (0.0055, 0.0125, 0.0125)
            bn(p, row[:k + 1], [shape] * (k + 1), "bone", 4, ref=(0, 1, 0))
            if cart:
                shape2 = (0.0050, 0.010, 0.010)
                bn(p, row[k:], [shape2] * (len(row) - k), "bone_dark", 4, ref=(0, 1, 0))     # Rippenknorpel
        fronts.append(pts[0][-1])
    top = B.C((0, -0.062, D_RIB[0] * 0.97))
    bot = B.C((0, -0.015 - RIB_STEP * 6 - 0.067, D_RIB[6] * 0.97))
    bn(p, [top, bot], [(0.020, 0.012, 0.012), (0.014, 0.012, 0.012)], "bone", 4, ref=(0, 0, 1))
    ball(p, tuple(top + V(0, 0.01, 0)), 0.022, "bone")                                        # Handgriff des Brustbeins


def shoulder_girdle(p, B):
    """Schluesselbein, Schulterblatt; liefert die Schultergelenke (Welt)."""
    out = {}
    for s in (1, -1):
        cl = [B.C((s * 0.015, -0.063, D_RIB[0] * 0.98)), B.C((s * 0.075, -0.055, D_RIB[0] * 0.90 + 0.012)),
              B.C((s * 0.145, -0.048, 0.075)), B.C((s * 0.200, -0.040, 0.035))]
        bn(p, cl, [(0.011, 0.009, 0.009)] * 4, "bone", 4, ref=(0, 1, 0))
        poly = [B.C((s * 0.050, -0.060, -0.012)), B.C((s * 0.190, -0.048, 0.030)), B.C((s * 0.155, -0.125, 0.026)),
                B.C((s * 0.058, -0.195, -0.004))]
        if s < 0:
            poly = poly[::-1]
        p.prism(poly, tuple(B.Cd((0, 0, -0.016))), "bone")
        p.spike(B.C((s * 0.080, -0.075, -0.020)), B.C((s * 0.195, -0.052, 0.020)), 0.009, "bone_dark")     # Schulterblattgraet
        out[s] = B.C((s * 0.200, -0.042, 0.035))
    return out


def pelvis_anat(p, B):
    P = B.P
    for s in (1, -1):
        loc = [(s * 0.040, 0.075, -0.070), (s * 0.170, 0.085, -0.015), (s * 0.140, 0.040, 0.080), (s * 0.090, -0.020, 0.020),
               (s * 0.050, 0.0, -0.060)]
        poly = [P + V(*q) for q in loc]
        if s < 0:
            poly = poly[::-1]
        p.prism(poly, (s * 0.011, 0.0, -0.007), "bone")
        pub = [(s * 0.080, -0.020, 0.040), (s * 0.060, -0.060, 0.070), (s * 0.016, -0.070, 0.076)]
        isch = [(s * 0.085, -0.030, -0.010), (s * 0.080, -0.085, -0.020), (s * 0.050, -0.095, 0.020), (s * 0.030, -0.075, 0.060)]
        bn(p, [P + V(*q) for q in pub], [(0.012, 0.011, 0.011)] * 3, "bone", 4)
        bn(p, [P + V(*q) for q in isch], [(0.012, 0.011, 0.011)] * 4, "bone", 4)
    p.box(tuple(P + V(-0.018, -0.080, 0.066)), tuple(P + V(0.018, -0.056, 0.084)), "bone")           # Schamfuge
    p.prism([P + V(-0.040, 0.075, -0.066), P + V(0.040, 0.075, -0.066), P + V(0.016, -0.040, -0.074), P + V(-0.016, -0.040, -0.074)],
            (0, 0, -0.026), "bone_dark")                                                          # Kreuzbein
    p.spike(P + V(0, -0.040, -0.086), P + V(0, -0.088, -0.060), 0.011, "bone_dark")               # Steissbein


def leg_anat(p, B, s, ankle, yaw):
    P = B.P
    H = P + V(s * 0.085, -0.030, 0.0)
    el = np.array(ik(tuple(H), ankle, (s * 0.2, 0, 1), 0.43, 0.40))
    Kn = V(*el)
    A = V(*ankle)
    Tr = H + V(s * 0.050, -0.040, 0.0)
    ball(p, tuple(H), 0.027)                                                                        # Oberschenkelkopf
    bn(p, [H, Tr + V(-s * 0.004, -0.012, 0)], [0.016, 0.018], "bone", 4)                              # Schenkelhals
    mid = (Tr + Kn) * 0.5
    bn(p, [Tr, mid, Kn], [(0.024, 0.021, 0.021), (0.018, 0.017, 0.017), (0.025, 0.022, 0.022)], "bone", 5, ref=(0, 0, 1))
    ball(p, tuple(Kn + V(s * 0.012, 0.0, 0)), 0.034, "bone_dark")                                   # Kniegelenk
    p.spike(tuple(Kn + V(0, 0.0, 0.020)), tuple(Kn + V(0, 0.0, 0.058)), 0.020, "bone")                # Kniescheibe
    tm = (Kn + A) * 0.5
    bn(p, [Kn + V(0, -0.02, 0), tm, A + V(0, 0.01, 0)], [(0.025, 0.02, 0.02), (0.018, 0.017, 0.017), (0.022, 0.019, 0.019)], "bone", 5, ref=(0, 0, 1))
    bn(p, [Kn + V(s * 0.030, -0.045, -0.012), A + V(s * 0.030, 0.0, -0.012)], [0.010, 0.011], "bone_dark", 4)
    p.spike(tuple(A + V(s * 0.010, 0.0, -0.012)), tuple(A + V(s * 0.046, -0.004, -0.012)), 0.017, "bone_dark")   # Knoechel
    ball(p, tuple(A + V(s * 0.006, -0.020, -0.004)), 0.031, "bone_dark")                             # Sprungbein: traegt das Schienbein auf dem Fuss
    f = V(math.sin(yaw), 0, math.cos(yaw))
    sd = V(math.cos(yaw), 0, -math.sin(yaw))
    g = A + V(0, -0.058, 0)
    foot = [g - f * 0.060, g - f * 0.01 + V(0, -0.004, 0), g + f * 0.085 + V(0, -0.004, 0), g + f * 0.155 + V(0, -0.006, 0)]
    bn(p, foot, [(0.026, 0.020, 0.020), (0.030, 0.020, 0.020), (0.030, 0.014, 0.014), (0.022, 0.010, 0.010)], "bone", 5, ref=(0, 1, 0))
    for k in (-1, 1):                                                                                # zwei Seitenzehen
        base = g + f * 0.125 + sd * (k * 0.018) + V(0, -0.012, 0)
        p.spike(tuple(base), tuple(base + f * 0.06 + sd * (k * 0.006)), 0.0095, "bone")
    return H, Kn


def arm_anat(p, B, s, S, wr, pole):
    S = np.array(S, float)
    el = np.array(ik(tuple(S), tuple(wr), pole, 0.31, 0.27))
    Sv, Ev, Wv = V(*S), V(*el), V(*wr)
    ball(p, tuple(Sv + V(s * 0.010, -0.018, 0)), 0.026)                                             # Oberarmkopf
    mid = (Sv + Ev) * 0.5
    bn(p, [Sv + V(0, -0.02, 0), mid, Ev], [(0.020, 0.018, 0.018), (0.016, 0.015, 0.015), (0.020, 0.017, 0.017)], "bone", 5, ref=(0, 0, 1))
    ball(p, tuple(Ev), 0.022, "bone_dark")
    d = (Wv - Ev).normalized()
    out = d.cross(V(0, 0, 1))
    out = out.normalized() if out.length > 0.2 else d.cross(V(1, 0, 0)).normalized()
    back = (Ev - (Sv + Wv) * 0.5)
    back = (back - d * back.dot(d)).normalized()
    p.spike(tuple(Ev), tuple(Ev + back * 0.050), 0.011, "bone")                                     # Ellenhaken
    bn(p, [Ev + back * 0.010, (Ev + Wv) * 0.5 + back * 0.012 + out * 0.004, Wv + out * 0.0 + back * 0.004],
       [0.012, 0.009, 0.011], "bone", 4, ref=tuple(out))
    bn(p, [Ev - back * 0.008 + out * 0.012, (Ev + Wv) * 0.5 - back * 0.010 - out * 0.002, Wv - back * 0.008 - out * 0.012],
       [0.010, 0.0085, 0.013], "bone_dark", 4, ref=tuple(out))
    return Ev


def free_hand(p, s, el, wr, curl=(0, 0, 1)):
    """Haengende Hand: Handwurzel und Mittelhand als flache Platte, vier leicht gekruemmte Finger, Daumen."""
    El, Wr = V(*el), V(*wr)
    d = (Wr - El).normalized()
    side = d.cross(V(0, 0, 1))
    side = side.normalized() if side.length > 0.2 else d.cross(V(1, 0, 0)).normalized()
    cv = V(*curl)
    k0c = Wr + d * 0.080
    bn(p, [Wr, Wr + d * 0.04, k0c], [(0.030, 0.008, 0.008), (0.034, 0.008, 0.008), (0.034, 0.008, 0.008)], "bone_dark", 4, ref=tuple(cv))
    for j in range(4):
        k0 = k0c + side * (-0.026 + 0.0173 * j)
        ln = (0.035, 0.040, 0.037, 0.030)[j]
        bn(p, [k0, k0 + d * ln * 0.75 + cv * 0.008, k0 + d * ln * 1.15 + cv * 0.038],
           [0.0075, 0.0065, 0.0050], "bone", 4, ref=tuple(cv))
    th = Wr + d * 0.022 + side * (-0.030 * s)
    bn(p, [th, th + d * 0.035 + cv * 0.008 + side * (0.012 * s), th + d * 0.060 + cv * 0.020 + side * (0.020 * s)], [0.009, 0.008, 0.006], "bone", 4)


def grip_hands(p, X):
    """Beide Haende an der Armbrust (lokale Armbrust-Koordinaten, per X versetzt)."""
    # rechte Hand: Griff, Handballen an der Rueckseite, Finger vorn herum
    p.prism([X.p((-0.030, -0.092, 0.118)), X.p((0.034, -0.092, 0.118)), X.p((0.034, -0.092, 0.158)), X.p((-0.030, -0.092, 0.158))],
            X.d((0, 0.060, 0)), "bone_dark")
    for j, y in enumerate((-0.043, -0.059, -0.075, -0.090)):
        path = [(0.030, y, 0.160), (0.026, y, 0.245), (-0.026, y, 0.236)]
        bn(p, [X.p(q) for q in path], [0.0085, 0.0080, 0.0070], "bone", 4, ref=tuple(X.d((0, 1, 0))))
    bn(p, [X.p((-0.026, -0.060, 0.135)), X.p((-0.030, -0.030, 0.185)), X.p((-0.012, -0.020, 0.215))], [0.011, 0.0095, 0.0075], "bone", 4)
    # linke Hand: unter dem Vorderschaft, Finger ueber die Aussenseite
    p.prism([X.p((-0.034, -0.080, 0.315)), X.p((0.020, -0.080, 0.315)), X.p((0.020, -0.080, 0.375)), X.p((-0.034, -0.080, 0.375))],
            X.d((0, 0.044, 0)), "bone_dark")
    for j, z in enumerate((0.327, 0.347, 0.367, 0.385)):
        path = [(-0.020, -0.050, z), (0.040, -0.040, z), (0.030, 0.026, z)]
        bn(p, [X.p(q) for q in path], [0.0085, 0.0080, 0.0070], "bone", 4, ref=tuple(X.d((0, 0, 1))))
    bn(p, [X.p((-0.030, -0.040, 0.305)), X.p((-0.030, 0.000, 0.325)), X.p((-0.020, 0.030, 0.350))], [0.011, 0.0095, 0.0075], "bone", 4)


# --- Kopf (Runde 2: neuer Schaedel, siehe tools/models/schaedel_bausteine.py) ---------------------------------------

# Felder im Atlas: die alten Felder "jaw" und "rust" sind in diesem Modell sonst unbenutzt.
KOPF_PX = {"kiefer_r": (32, 20, 64, 40), "kiefer_l": (32, 0, 64, 20), "oberkiefer": (64, 16, 96, 40), "rachen": (64, 0, 96, 16)}
UV.update(rects_from_pixels(KOPF_PX, 128))


def m_hirnschaedel(angry):
    def paint(U, V_):
        h, w = U.shape
        n = vnoise(h, w, 4, 5, 13)
        A = np.abs(U - 0.5)
        col = pick(n, (0.32,), (HK[5], HK[6]))
        col[V_ > 0.60 + 0.5 * A] = HK[6]
        rand = A + 0.10 * (n - 0.5)
        col[(V_ > 0.72 + 0.9 * rand)] = HK[7]                                       # Licht auf der Stirn, laeuft seitlich aus
        col[(rand > 0.40) & (V_ < 0.86)] = HK[5]                                    # Hinterkopf
        col[(A > 0.33) & (V_ < 0.30 + 0.10 * n)] = HK[4]
        grube = ((A - 0.285 - 0.10 * (V_ - 0.4)) / 0.055) ** 2 + ((V_ - 0.40) / 0.17) ** 2 + 0.5 * (n - 0.5)
        col[grube < 1.3] = HK[5]
        col[grube < 0.8] = HK[4]                                                     # Schlaefengrube
        col[(grube < 0.35) & (V_ < 0.40)] = HK[3]
        col[V_ < 0.17] = HK[3]                                                      # Schaedelbasis, Schatten unter dem Jochbogen
        col[V_ < 0.06] = HK[2]
        col[(A < 0.21) & (V_ > 0.475) & (V_ < 0.56)] = HK[7]                         # Lichtkante auf dem Brauenwulst
        col[(A < 0.05) & (V_ > 0.44) & (V_ < 0.53)] = HK[5]                          # Kerbe ueber der Nasenwurzel
        riss = np.abs((V_ - 0.56) - 1.9 * (U - 0.60) - 0.02 * np.sign(np.sin(V_ * 40))) < 0.030
        col[riss & (V_ > 0.55) & (V_ < 0.90)] = HK[3]                                # Riss ueber einem Auge
        for sgn in (-1, 1):
            du = (U - 0.5) * sgn                                                     # nach aussen positiv
            dv = V_ - 0.325 - sgn * 0.010 + 0.45 * (du - 0.135)                       # aussen tiefer: muede, nicht boese-grinsend
            r = np.abs((du - 0.132) / 0.088) ** 2.6 + np.abs(dv / 0.140) ** 2.6
            col[r < 1.55] = HK[4]
            col[r < 1.0] = EI[0]
            pup = (np.abs(du - 0.125) < 0.030) & (np.abs(V_ - 0.325) < 0.045)
            if angry:
                col[pup] = BR[5]
                col[(np.abs(du - 0.125) < 0.016) & (np.abs(V_ - 0.325) < 0.045)] = BR[6]
            else:
                col[(np.abs(du - 0.125) < 0.016) & (np.abs(V_ - 0.315) < 0.024)] = HK[2]   # truebe, tote Augenpunkte
        return col
    return paint


ZAHN = 32     # Texel ueber die Breite eines Kieferfelds


def m_oberkiefer(U, V_):
    h, w = U.shape
    A = np.abs(U - 0.5)
    x = np.floor(U * w).astype(int)
    y = np.floor(V_ * h).astype(int)                                                 # 24 Zeilen, je 8 je Ring
    col = np.zeros((h, w, 3)) + HK[6]
    col[(A > 0.30)] = HK[5]
    col[(A > 0.40)] = HK[3]                                                         # Wange faellt nach hinten in den Schatten
    col[(y >= 8) & (y < 13) & (A > 0.17) & (A < 0.33)] = HK[4]                       # hohle Wange neben der Nase
    # Nasenoeffnung: Birne, unten breiter, mit Steg
    halb = np.where(y < 13, 0, np.where(y < 16, 4, np.where(y < 19, 3, np.where(y < 22, 2, 0))))
    d = np.abs(x - 15.5)
    col[d < halb] = EI[0]
    col[(d < 1) & (y >= 13) & (y < 15)] = HK[4]                                      # Nasendorn
    col[(y >= 11) & (y < 13) & (d < 5)] = HK[7]                                      # Lichtkante unter der Nase
    # Zahnreihe: ungleich breite Zaehne, zwei Zeilen Wurzelschatten, eine Luecke
    grenze = {1, 4, 7, 10, 13, 16, 19, 21, 24, 27, 30}
    zahn = y < 7
    col[zahn] = HK[7]
    col[zahn & (A > 0.33)] = HK[5]
    col[(y >= 6) & (y < 8)] = HK[4]
    for g in grenze:
        col[(x == g) & (y < 7)] = HK[2]
    col[(x > 19) & (x < 21) & (y < 6)] = EI[0]
    col[(x > 10) & (x < 13) & (y < 2)] = HK[2]                                       # abgebrochener Schneidezahn
    col[(y < 1)] = np.where((col[y < 1] == HK[7]).all(-1)[:, None], HK[5], col[y < 1])
    return col


def m_kiefer(links):
    """u: Gelenk 0 -> Kinn 1; v: 0..0.7 aussen, darueber Oberkante und Innenseite."""
    def paint(U, V_):
        h, w = U.shape
        x, y = np.floor(U * w).astype(int), np.floor(V_ * h).astype(int)             # 32 x 20
        n = vnoise(h, w, 3, 5, 71 + links)
        col = pick(n, (0.35,), (HK[5], HK[6]))
        col[y < 4] = HK[4]                                                           # Unterkante im Schatten
        col[(U < 0.24)] = HK[4]                                                      # Ast liegt im Schatten des Jochbogens
        col[(U < 0.10)] = HK[3]
        col[(U > 0.24) & (U < 0.36) & (y > 1) & (y < 7)] = HK[6]                               # Kieferwinkel faengt Licht
        col[(U > 0.80) & (y > 2) & (y < 7)] = HK[7]                                  # Kinn faengt Licht
        col[(U > 0.55) & (U < 0.80) & (y > 4) & (y < 8)] = HK[5]
        zahn = (U > 0.67) & (y >= 9) & (y < 14)                                       # nur so weit wie die obere Reihe: kein Grinsen
        col[zahn] = HK[6]
        col[zahn & (U < 0.80)] = HK[5]                                               # Backenzaehne dunkler: die Ecken der Reihe leuchten nicht hoch
        col[zahn & (y == 13)] = HK[4]                                                # Schatten der oberen Zahnreihe
        for g in ((19, 22, 24, 27, 30) if not links else (19, 22, 25, 29)):
            col[(x == g) & (y >= 9) & (y < 14)] = HK[2]
        if links:
            col[(x > 22) & (x < 25) & (y >= 9) & (y < 16)] = EI[0]                   # fehlender Zahn
        col[(U > 0.67) & (y == 8)] = HK[4]
        col[(U > 0.36) & (U <= 0.67) & (y >= 10) & (y < 14)] = HK[4]                 # Kieferkoerper hinter der Zahnreihe, im Schatten
        col[(y >= 14) & (y < 16)] = HK[5]                                            # Kauflaeche
        col[y >= 16] = HK[2]                                                         # Innenseite dunkel
        return col
    return paint


_alt_atlas = make_atlas


def make_atlas(angry):
    a = _alt_atlas(angry)
    felder = dict(KOPF_PX, skull=RECTS_PX["skull"])
    maler = {"skull": m_hirnschaedel(angry), "oberkiefer": m_oberkiefer, "kiefer_r": m_kiefer(0), "kiefer_l": m_kiefer(1),
             "rachen": lambda U, _v: np.zeros(U.shape + (3,)) + HK[1]}
    for name, (x0, y0, x1, y1) in felder.items():
        pw, ph = x1 - x0, y1 - y0
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        a[y0:y1, x0:x1] = maler[name](U, V_)
    return a


def skull_anat(p, c, T, grad):
    """grad: Oeffnung des Mundes in Grad um das Kiefergelenk."""
    W = lambda q: T(c + V(*q) * 1.05)                                                # noqa: E731
    sb.hirnschaedel(p, W)
    sb.oberkiefer(p, W, "oberkiefer", "rachen")
    sb.jochbogen(p, W)
    sb.unterkiefer(p, W, grad, "kiefer_r", "kiefer_l", schief=0.003)
    return W


def equipment_anat(K, rag, B, S):
    P = B.P
    # Bandelier: rechte Schulter, ueber die Brust, zur linken Huefte; beginnt am Koecher (Runde 2: endete frei)
    band = [B.C((0.075, -0.045, -0.085)), B.C((0.100, 0.012, -0.050)), B.C((0.115, 0.020, 0.020)), B.C((0.082, -0.050, D_RIB[0] + 0.030)), B.C((0.020, -0.150, D_RIB[3] + 0.018)),
            B.C((-0.075, -0.255, D_RIB[5] + 0.010)), B.C((-0.150, -0.345, D_RIB[7] * 0.5 + 0.015)), P + V(-0.170, 0.030, 0.010)]
    bn(K, band, [(0.021, 0.009, 0.009)] * len(band), "leather", 4, ref=(0, 0, 1))
    # Koecher hinten rechts
    qa, qb = B.C((0.085, -0.290, -0.105)), B.C((0.060, 0.020, -0.120))
    bn(K, [qa, (qa + qb) * 0.5, qb], [(0.046, 0.046, 0.046), (0.052, 0.052, 0.052), (0.058, 0.058, 0.058)], "wood", 6, ref=(0, 0, 1))
    for dx, dz in ((-0.022, 0.0), (0.020, 0.018), (0.028, -0.020)):
        base = qb + V(dx, 0.0, dz)
        K.spike(tuple(base), tuple(base + V(dx * 0.5, 0.15, dz * 0.5)), 0.012, "wood")
    # Schulterplatte links: Oberarmkopf und Schluesselbeinende stecken darin, nach aussen geneigt (Runde 2: kleiner, sass daneben)
    c = S[-1] + V(-0.014, 0.004, 0.0)
    neig = math.radians(20)
    rings = [[c + V(q.x * math.cos(neig) - y * math.sin(neig), q.x * math.sin(neig) + y * math.cos(neig), q.z)
              for q in (V(rx_ * math.sin(math.pi * k / 3), 0, rz_ * math.cos(math.pi * k / 3)) for k in range(6))]
             for y, rx_, rz_ in ((-0.046, 0.094, 0.088), (0.0, 0.092, 0.086), (0.038, 0.066, 0.062), (0.056, 0.030, 0.029))]
    K.loft(rings, "iron")
    # Guertel: liegt auf den Darmbeinkaemmen, Strick mit Knoten rechts
    ring = []
    for k in range(10):
        t = 2 * math.pi * k / 10
        ring.append(P + V(0.190 * math.sin(t), 0.082, 0.118 * math.cos(t)))
    K.loft(tube(ring, [(0.011, 0.010, 0.010)] * 10, 4, ref_up=V(0, 1, 0)), "leather", closed=True)
    # Tuchfetzen: ein langer vorn links, ein kurzer rechts, hinten ein Rest
    rag.prism([P + V(-0.190, 0.080, 0.070), P + V(-0.080, 0.080, 0.125), P + V(-0.075, -0.250, 0.118), P + V(-0.185, -0.200, 0.066)],
              (0, 0, 0.016), "cloth_light")
    rag.prism([P + V(0.100, 0.075, 0.075), P + V(0.190, 0.075, 0.020), P + V(0.200, -0.140, 0.020), P + V(0.115, -0.190, 0.075)],
              (0.010, 0, 0.012), "cloth")
    rag.prism([P + V(-0.080, 0.080, -0.118), P + V(0.070, 0.080, -0.118), P + V(0.050, -0.240, -0.126), P + V(-0.060, -0.190, -0.126)],
              (0, 0, -0.014), "cloth_dark")


# --- Haltungen --------------------------------------------------------------------------------------------------------

POSES = {
    "wache_rest": dict(pelvis=(0.0, 0.925, 0.0), kyph=0.5, lean=0.05, sway=0.018, nod=0.12, dx=0.0, mund=0,
                       feet=((-0.125, 0.0), (0.150, 0.125)), foot_yaw=(0.10, -0.22), rwr=(0.19, 1.19, 0.12),
                       pitch=-0.18, yaw=-0.55, announce=False, lh=None, rpole=(1.0, -0.6, -0.4), lpole=(-1.0, -0.6, -0.3)),
    "wache_announce": dict(pelvis=(0.0, 0.905, 0.0), kyph=0.35, lean=0.10, sway=0.02, nod=0.30, dx=0.040, mund=19,
                           feet=((-0.150, -0.050), (0.150, 0.160)), foot_yaw=(0.18, -0.20), rwr=(0.140, 1.420, 0.300),
                           pitch=0.03, yaw=-0.03, announce=True, lh=None, rpole=(1.0, -0.9, -0.3), lpole=(-1.0, -0.8, -0.1)),
    "gebeugt_rest": dict(pelvis=(0.0, 0.860, 0.010), kyph=1.7, lean=0.17, sway=-0.025, nod=0.42, dx=0.010, mund=4,
                         feet=((-0.130, -0.030), (0.140, 0.140)), foot_yaw=(0.12, -0.25), rwr=(0.240, 0.890, 0.050),
                         pitch=-1.25, yaw=0.0, announce=False, lh=(-0.230, 0.820, 0.060), rpole=(1.0, -0.4, -0.5),
                         lpole=(-1.0, -0.5, -0.4)),
    "gebeugt_announce": dict(pelvis=(0.0, 0.850, 0.020), kyph=1.5, lean=0.22, sway=0.0, nod=0.50, dx=0.045, mund=22,
                             feet=((-0.150, -0.060), (0.160, 0.170)), foot_yaw=(0.20, -0.25), rwr=(0.140, 1.300, 0.320),
                             pitch=0.0, yaw=-0.03, announce=True, lh=None, rpole=(1.0, -0.9, -0.2), lpole=(-1.0, -0.8, 0.0)),
}


def build(key, report=None):
    cfg = POSES[key]
    body, gear, kit, rag, string = (Part(n, (0, 0, 0), UV) for n in PARTS)
    for q in (gear, kit, rag, string):
        q.flat = True
    B = Body(cfg)
    # Armbrust aus dem Handgelenk der rechten Hand
    X0 = Xf((0, 0, 0), cfg["pitch"], cfg["yaw"])
    butt = V(*cfg["rwr"]) - X0.M @ V(0.0, -0.06, 0.085)
    X = Xf(tuple(butt), cfg["pitch"], cfg["yaw"])
    def tri(label):
        n = sum(len(f.verts) - 2 for f in body.bm.faces)
        if report is not None and key == "wache_rest":
            report.append("  %-10s kumuliert %d" % (label, n))
    spine_bones(body, B)
    tri("wirbel")
    ribcage_anat(body, B)
    tri("rippen")
    S = shoulder_girdle(body, B)
    tri("schulter")
    pelvis_anat(body, B)
    tri("becken")
    for i, s in enumerate((-1, 1)):
        fx, fz = cfg["feet"][i]
        leg_anat(body, B, s, (fx, 0.085, fz), cfg["foot_yaw"][i])
    tri("beine")
    wrR = tuple(X.p((0.0, -0.060, 0.085)))
    elR = arm_anat(body, B, 1, S[1], wrR, cfg["rpole"])
    if cfg["lh"] is None:
        wrL = tuple(X.p((-0.010, -0.075, 0.300)))
        arm_anat(body, B, -1, S[-1], wrL, cfg["lpole"])
        grip_hands(body, X)
        dl = (V(*wrL) - S[-1]).length
    else:
        wrL = cfg["lh"]
        elL = arm_anat(body, B, -1, S[-1], wrL, cfg["lpole"])
        free_hand(body, -1, tuple(elL), wrL)
        grip_hands(body, X)
        dl = (V(*wrL) - S[-1]).length
    tri("arme+haende")
    dr = (V(*wrR) - S[1]).length
    if report is not None:
        report.append("%s: Reichweite rechts %.3f links %.3f (max 0.58)" % (key, dr, dl))
    nk = B.spine(0.735)
    c = nk + V(0, 0.092, 0.036)
    T = head_xf(c, cfg["nod"], cfg["dx"])
    W = skull_anat(body, c, T, cfg["mund"])
    # Hals: vom obersten Rippenwirbel bis in die Schaedelbasis; der Kopf sitzt dadurch immer auf der Saeule
    basis = W((0, -0.040, -0.030))
    unten = B.spine(0.575)
    sb.wirbelkette(body, [unten, B.spine(0.625), B.spine(0.675), (B.spine(0.715) + basis) * 0.5, basis], 0.020, 0.012, dorn=0.026)
    tri("schaedel")
    crossbow(gear, string, X, cfg["announce"])
    equipment_anat(kit, rag, B, S)
    return [body, gear, kit, rag, string]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    os.makedirs(OUT, exist_ok=True)
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else list(POSES)
    atlas = {"rest": make_atlas(False), "announce": make_atlas(True)}
    report = []
    for key in only:
        stance = key.split("_")[1]
        image = save_image("sk_" + key, atlas[stance], os.path.join(OUT, key + ".png"))
        objs = put_in_scene(build(key, report), export_material("sk_" + key, image), "exp_" + key)
        export_glb(objs, os.path.join(OUT, key + ".glb"))
        tris = {o.name: len(o.data.polygons) for o in objs}
        lo, hi = extent(objs)
        report.append("%s Dreiecke %s Summe %d  x %.2f..%.2f y %.2f..%.2f z %.2f..%.2f" % (
            key, tris, sum(tris.values()), lo[0], hi[0], lo[1], hi[1], lo[2], hi[2]))
        assert sum(tris.values()) <= MAX_TRI, tris
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
    print("\n".join(report))


main()
