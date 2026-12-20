"""Gruftwaechter K2 (Issue #1325): derselbe Waechter wie K1, ueberholt und in bewegliche Teile gegliedert.

Aufruf: blender --background --python warden_k2.py   (Ausgabe W1325_OUT, sonst dieser Ordner)
Teile mit Drehpunkt (Knotenverschiebung), nichts bewegt sich in der Datei; wer an wem haengt, steht in PARENT unten.
Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn), Meter. Linke Seite = -x (wie K1).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, HERE)
OUT = os.environ.get("W1325_OUT") or HERE

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402
from psx import V, G, Part, tube, save_image, export_material, export_glb, report_parts  # noqa: E402
import warden_texturen as T  # noqa: E402

R4 = os.environ.get('W1325_VAR', '').startswith('R4')   # Runde 4: Texturen mit voller Hoehe je Band, grosses Gesicht
R5 = os.environ.get('W1325_VAR', '') == 'R5'   # Runde 5: Textur von Runde 2, Faeuste als Bloecke (Finger nur gemalt)
R6 = os.environ.get('W1325_VAR', '') == 'R6'   # Runde 6: Stand Runde 2, Daumen an beiden Haenden neu
FULLNAMES = {'pale', 'shroud', 'hide'}

UV = T.UV
if R5:      # Faustfelder: untere und obere Haelfte des freien Feldes "bone" (96..128 x 96..128)
    from psx import rects_from_pixels as _rfp
    UV = dict(UV, **_rfp({"fistr": (96, 96, 128, 112), "fistl": (96, 112, 128, 128)}, 128))
PARENT = {"torso": "", "head": "torso", "eyes": "head", "tabard": "torso",
          "upper_arm_l": "torso", "forearm_l": "upper_arm_l", "hand_l": "forearm_l",
          "upper_arm_r": "torso", "forearm_r": "upper_arm_r", "hand_r": "forearm_r",
          "pole": "hand_r", "lantern": "pole",
          "thigh_l": "", "shin_l": "thigh_l", "foot_l": "shin_l",
          "thigh_r": "", "shin_r": "thigh_r", "foot_r": "shin_r"}


def P(name, pivot):
    return Part(name, pivot, UV, parent=PARENT[name])


def lq(part, rings, rects, period=0.6, dome=("flat", "flat"), closed=False, fullv=False):
    """Ringe verbinden; rects: ein Name, Liste je Band oder Funktion (band, ecke). Texeldichte: ein Wiederholen der Textur
    je `period` Meter Bandlaenge. Kappen: "dome" = gewoelbt, "flat" = flache Spitze, None = offen (nur fuer geschlossene Ringe)."""
    n, m = len(rings[0]), len(rings)
    verts = [[part.bm.verts.new(G(p - part.pivot)) for p in r] for r in rings]
    cen = [sum(r, V(0, 0, 0)) / n for r in rings]
    faces, acc = [], 0.0
    nb = m if closed else m - 1
    for i in range(nb):
        j = (i + 1) % m
        d = (cen[j] - cen[i]).length if not closed else (rings[j][0] - rings[i][0]).length
        dv = min(max(d / period, 0.12), 1.0)
        n0 = rects(i, 0) if callable(rects) else (rects[i] if isinstance(rects, (list, tuple)) else rects)
        if fullv == "fist" or (R4 and (fullv or (isinstance(n0, str) and n0 in FULLNAMES))):
            dv, acc = 1.0, 0.0
        if acc + dv > 1.0:
            acc = 0.0
        va, vb = acc, acc + dv
        acc += dv
        for k in range(n):
            name = rects(i, k) if callable(rects) else (rects[i] if isinstance(rects, (list, tuple)) else rects)
            fr = (0, 0, 1, 1)
            if isinstance(name, tuple):
                name, *fr = name
            u0, v0, u1, v1 = part.rects[name]
            u0, v0, u1, v1 = (u0 + (u1 - u0) * fr[0], v0 + (v1 - v0) * fr[1], u0 + (u1 - u0) * fr[2], v0 + (v1 - v0) * fr[3])
            ta, tb = (0.0, 1.0) if fr != (0, 0, 1, 1) else (va, vb)
            ua, ub = (u0, u1) if fr != (0, 0, 1, 1) else (u0 + (u1 - u0) * k / n, u0 + (u1 - u0) * (k + 1) / n)
            f = part._face((verts[i][k], verts[i][(k + 1) % n], verts[j][(k + 1) % n], verts[j][k]),
                           ((ua, v0 + (v1 - v0) * ta), (ub, v0 + (v1 - v0) * ta), (ub, v0 + (v1 - v0) * tb),
                            (ua, v0 + (v1 - v0) * tb)))
            faces.append(f)
    if not closed:
        for idx, mode in ((0, dome[0]), (m - 1, dome[1])):
            if mode is None:
                continue
            nbr = 1 if idx == 0 else m - 2
            away = cen[idx] - cen[nbr]
            apex = cen[idx] + (away * 0.55 if mode == "dome" else V(0, 0, 0))
            pole = part.bm.verts.new(G(apex - part.pivot))
            bi = 0 if idx == 0 else m - 2
            name = rects(bi, 0) if callable(rects) else (rects[bi] if isinstance(rects, (list, tuple)) else rects)
            if isinstance(name, tuple):
                name = name[0]
            u0, v0, u1, v1 = part.rects[name]
            vv = v0 + (v1 - v0) * (0.02 if idx == 0 else 0.98)
            for k in range(n):
                ua, ub = u0 + (u1 - u0) * k / n, u0 + (u1 - u0) * (k + 1) / n
                faces.append(part._face((verts[idx][k], verts[idx][(k + 1) % n], pole),
                                        ((ua, vv), (ub, vv), ((ua + ub) / 2, vv))))
    import bmesh
    bmesh.ops.recalc_face_normals(part.bm, faces=faces)
    return faces


def ellipse_rings(centres, shapes, n, ref_up):
    return tube([V(*c) for c in centres], shapes, n, V(*ref_up))


def limb(part, pts, radii, rects, n=10, ref=(0, 0, 1), dome=("dome", "dome"), period=0.5, k=None):
    k = k or (1.45 if part.name.startswith('hand') else 1.0 if part.name.startswith('pole') else 1.45 if 'arm' in part.name else 1.30)
    radii = [tuple(q * k for q in r) if isinstance(r, tuple) else r * k for r in radii]
    rings = tube([V(*p) for p in pts], [(r, r, r) if not isinstance(r, tuple) else r for r in radii], n, V(*ref))
    return lq(part, rings, rects, period=period, dome=dome)


class Surf:
    """Oberflaeche eines (noch offenen) Teils zum Aufsetzen von Ausruestung: Strahl von vorn in -z."""

    def __init__(self, part):
        vs = [v.co.copy() for v in part.bm.verts]
        idx = {v: i for i, v in enumerate(part.bm.verts)}
        polys = [[idx[v] for v in f.verts] for f in part.bm.faces]
        self.tree = BVHTree.FromPolygons(vs, polys)
        self.pv = part.pivot

    def hit(self, x, y, off=0.0, zs=3.0):
        o = G(V(x, y, zs) - self.pv)
        loc, nrm, _, _ = self.tree.ray_cast(o, G(V(0, 0, -1)))
        assert loc is not None, f"Strahl trifft nichts bei {x:.2f} {y:.2f}"
        g = lambda b: V(b.x, b.z, -b.y)
        n = g(nrm)
        if n.z < 0:
            n = -n
        return g(loc) + self.pv + n * off, n


# --- Rumpf ---------------------------------------------------------------------------------------------------------------

# y, z der Mitte, halbe Breite, Tiefe hinten, Tiefe vorn
TR = [(.92, -.02, .26, .17, .19), (1.04, -.02, .27, .18, .21), (1.16, .00, .29, .19, .24), (1.30, .03, .28, .19, .23),
      (1.46, .06, .32, .21, .25), (1.62, .09, .40, .24, .27), (1.76, .11, .47, .25, .25), (1.86, .13, .34, .20, .19),
      (1.94, .16, .15, .13, .13), (2.00, .18, .12, .11, .11)]
TR_RECT = ["hide", "shroud", "pale", "shroud", "pale", "pale", "shroud", "shroud", "flesh"]
TR_R4 = ["hide", "hide", "hide", "pale", "pale", "pale", "dark", "dark", "flesh"]
TORSO_PIVOT = (0, 1.0, 0.0)


def torso_rings(n=14):
    sh = [(.0, 1.0)] * len(TR)
    def ramp(y, a, b):
        return a + (b - a) * min(max((y - 1.1) / .4, 0.0), 1.0)
    shapes = [(hw * 1.10, b * 1.05 * ramp(y, 1.5, 1.9), f * 1.05 * ramp(y, 1.25, 1.6)) for (y, _, hw, b, f) in TR]
    cs = [(0, y, z) for (y, z, *_r) in TR]
    rings = ellipse_rings(cs, shapes, n, (0, 0, 1))
    # Wirbelgrat hinten und Schulterblaetter: kleine Wulst
    for i, ring in enumerate(rings):
        if 3 <= i <= 6:
            c = V(0, TR[i][0], TR[i][1])
            ring[0] = c + (ring[0] - c) * 1.08
    return rings


def build_torso():
    t = P("torso", TORSO_PIVOT)
    rings = torso_rings()
    lq(t, rings, lambda i, k: "hide" if (i >= 2 and (i <= 5 or not R4) and k in ((12, 13, 0, 1, 2) if R4 else (10, 11, 12, 13, 0, 1, 2, 3))) else (TR_R4[i] if R4 else TR_RECT[i]), period=1.0, dome=("flat", "dome"))
    s = Surf(t)
    # Guertel (Leder) mit Messingschnalle
    def ring_at(y):
        for a, b, ra, rb in zip(TR, TR[1:], rings, rings[1:]):
            if a[0] <= y <= b[0]:
                u = (y - a[0]) / (b[0] - a[0])
                return [p + (q - p) * u for p, q in zip(ra, rb)]
    ra, rb = ring_at(1.06), ring_at(1.15)
    ca, cb = sum(ra, V(0, 0, 0)) / len(ra), sum(rb, V(0, 0, 0)) / len(rb)
    loop = []
    for p, q in zip(ra, rb):
        da, db = V(p.x - ca.x, 0, p.z - ca.z).normalized(), V(q.x - cb.x, 0, q.z - cb.z).normalized()
        loop.append([p + da * 0.0, p + da * 0.032, q + db * 0.032, q + db * 0.0])
    lq(t, loop, "leather", period=0.5, closed=True)
    pt, nrm = s.hit(0.0, 1.105, 0.0)
    t.prism([(-.05, 1.065, pt.z + .03), (.05, 1.065, pt.z + .03), (.05, 1.145, pt.z + .03), (-.05, 1.145, pt.z + .03)],
            (0, 0, .024), "brass")
    # gekreuzte Ketten (Eisen, blaue Glieder), enden an den Guertelflanken unter Messingklammern
    for (a, b, w, off) in (((-.40, 1.78), (.28, 1.18), .048, .034), ((.40, 1.78), (-.28, 1.18), .048, .066)):
        pts = []
        for k in range(11):
            x, y = a[0] + (b[0] - a[0]) * k / 10, a[1] + (b[1] - a[1]) * k / 10
            p, nr = s.hit(x, y, off)
            pts.append(p)
        rr = tube(pts, [(w * (1.0 if j % 2 == 0 else .7), .020, .020) for j in range(len(pts))], 4, V(0, 0, 1))
        lq(t, rr, "chain", period=0.3, dome=("flat", "flat"))
        for (x, y) in (b,):
            p, nr = s.hit(x, y, off + .01)
            t.prism([(x - .04, y - .035, p.z), (x + .04, y - .035, p.z), (x + .04, y + .035, p.z), (x - .04, y + .035, p.z)],
                    (0, 0, .018), "brass")
    p, nr = s.hit(0.0, 1.50, 0.075)
    hexa = [(.05 * math.cos(2 * math.pi * k / 6), 1.50 + .05 * math.sin(2 * math.pi * k / 6), p.z) for k in range(6)]
    t.prism(hexa, (0, 0, .024), "brass")
    # loses Verbandsende am Ruecken (haengt vom Gurt)
    ends = []
    for k in range(5):
        y = 1.34 - k * .09
        x = .16 + k * .012
        ends.append(V(x, y, -(.205 + .002)))
    # flache Binde ueber dem Ruecken
    back_pts = []
    tr = Surf(t)
    for k in range(5):
        y = 1.62 - k * .09
        o = G(V(.18 + k * .01, y, -3.0) - t.pivot)
        loc, nrm_, _, _ = tr.tree.ray_cast(o, G(V(0, 0, 1)))
        if loc is None:
            continue
        g = V(loc.x, loc.z, -loc.y) + t.pivot
        back_pts.append(g + V(0, 0, -.022))
    if len(back_pts) >= 3:
        rr = tube(back_pts, [(.035, .009, .009)] * len(back_pts), 4, V(0, 0, 1))
        lq(t, rr, "band", period=0.4, dome=("flat", "flat"))
    return t


def build_tabard(torso_surf):
    tb = P("tabard", (0, 1.08, .20))
    for (x, ys, w) in ((.14, [1.04, .90, .76, .62], .052), (-.16, [1.04, .88, .72, .56], .070)):
        pts = []
        for y in ys:
            zc = .0 + (0.98 - y) * (-.12)          # Oberschenkel liegen vorn leicht nach vorn
            pts.append(V(x, y, .27 + (1.04 - y) * .16))
        rr = tube(pts, [(w, .012, .012)] * len(pts), 4, V(0, 0, 1))
        lq(tb, rr, "tabard", period=0.5, dome=("flat", "flat"))
    return tb


# --- Kopf ----------------------------------------------------------------------------------------------------------------

HEAD_PIVOT = (0, 1.98, .18)
HR = [(1.94, .17, .11, .10, .10), (2.00, .18, .14, .14, .13), (2.08, .205, .165, .17, .15), (2.16, .215, .175, .175, .165),
      (2.25, .225, .16, .16, .155), (2.33, .235, .11, .105, .11)]


def build_head():
    h = P("head", HEAD_PIVOT)
    rings = ellipse_rings([(0, 1.94 + (y - 1.94) * .78, z) for (y, z, *_r) in HR], [(hw, b, f) for (_, _, hw, b, f) in HR], 12, (0, 0, 1))
    if R4:
        lq(h, rings, lambda i, k: ("face", (k - 4) / 5, (i - 1) / 4, (k - 3) / 5, i / 4) if i in (1, 2, 3, 4) and k in (4, 5, 6, 7, 8) else "coif",
           period=.7, dome=("flat", "dome"))
    else:
        lq(h, rings, lambda i, k: "face" if i in (2, 3) and k in (5, 6, 7) else "coif", period=.7, dome=("flat", "dome"))
    s = Surf(h)
    # Kapuzenrand: Eisenband ueber der Stirn
    e = P("eyes", HEAD_PIVOT)
    p, n = s.hit(-.05, 2.10, .003)
    e.prism([(-.05 - .035 + .035 * math.cos(a + .39), 2.10 + .022 * math.sin(a + .39), p.z) for a in
             np.linspace(0, 2 * math.pi, 9)[:-1]], (0, 0, .010), "eye")
    return h, e


# --- Arme und Haende -----------------------------------------------------------------------------------------------------

SH = {-1: V(-.58, 1.72, .10), 1: V(.58, 1.72, .10)}
EL = {-1: V(-.68, 1.32, .16), 1: V(.68, 1.34, .16)}
WR = {-1: V(-.70, 1.06, .40), 1: V(.70, 1.16, .50)}
GRIP = V(.70, 1.14, .66)


def build_arm(s):
    side = "l" if s < 0 else "r"
    sh, el, wr = SH[s], EL[s], WR[s]
    up = P(f"upper_arm_{side}", sh)
    d = (el - sh).normalized()
    limb(up, [sh - d * .06, sh, sh + (el - sh) * .5, el, el + d * .03], [.09, .145, .118, .10, .09],
         ["shroud"] * 4 if s > 0 else ["hide"] * 4, n=10)
    if s < 0:      # Eisenkappe der linken Schulter: ein Dom aus einer Loft (keine doppelten Ringe)
        def ring(y, r):
            return [V(sh.x - .02 + r * math.cos(2 * math.pi * j / 10), sh.y + y, sh.z + r * math.sin(2 * math.pi * j / 10))
                    for j in range(10)]
        lq(up, [ring(-.06, .20), ring(.0, .235), ring(.07, .22), ring(.13, .15), ring(.17, .07)], "dark", period=.4,
           dome=("flat", "flat"), fullv=True)
    fo = P(f"forearm_{side}", el)
    d2 = (wr - el).normalized()
    pts = [el - d2 * .04, el, el + (wr - el) * .5, wr - d2 * .09, wr, wr + d2 * .04]
    rad = [.085, .10, .088, .082, .105, .098]
    rec = ["shroud", "shroud", "shroud", "leather", "dark"] if s > 0 else ["hide", "hide", "hide", "leather", "dark"]
    limb(fo, pts, rad, rec, n=10, ref=(0, 1, 0), dome=("dome", "flat"))
    return up, fo


def finger_tube(part, pts, r, rect="flesh", n=4):
    rr = tube([V(*p) for p in pts], [(r * (1 - .25 * i / (len(pts) - 1)),) * 3 for i in range(len(pts))], n, V(0, 1, 0))
    lq(part, rr, rect, period=.15, dome=("flat", "dome"))


def build_hand_r5():
    wr = WR[1]
    h = P("hand_r", wr)
    gx, gy, gz = GRIP.x, GRIP.y, GRIP.z
    limb(h, [wr + V(0, 0, -.03), wr + V(0, 0, .04), V(gx, gy, gz - .09)], [.088, .092, .085], "pale", n=10, ref=(0, 1, 0),
         dome=("dome", "flat"))
    # Faust um den Stab: ein achteckiger Block (Stab geht oben und unten hindurch), Daumen oben darueber
    rr = tube([V(gx, gy - .115, gz), V(gx, gy - .06, gz), V(gx, gy + .06, gz), V(gx, gy + .115, gz)],
              [(.085, .082, .082), (.108, .104, .104), (.108, .104, .104), (.088, .084, .084)], 8, V(0, 0, 1))
    lq(h, rr, "fistr", period=1.0, dome=("flat", "flat"), fullv="fist")
    th = tube([V(gx + .07, gy + .06, gz - .09), V(gx + .075, gy + .13, gz - .03), V(gx + .02, gy + .15, gz + .06)],
              [(.044, .044, .044), (.042, .042, .042), (.036, .036, .036)], 6, V(0, 1, 0))
    lq(h, th, "fistr", period=1.0, dome=("flat", "flat"), fullv="fist")
    return h


def build_hand_l5():
    wr = WR[-1]
    h = P("hand_l", wr)
    d = V(0, -.42, .9).normalized()
    limb(h, [wr - d * .02, wr + d * .03, wr + d * .08], [(.085, .06, .06), (.095, .05, .05), (.10, .08, .08)], "pale",
         n=10, ref=(0, 1, 0), dome=("dome", "flat"))
    rr = tube([wr + d * .05, wr + d * .10, wr + d * .17, wr + d * .215],
              [(.09, .08, .08), (.118, .102, .102), (.115, .10, .10), (.085, .072, .072)], 8, V(0, 0, 1))
    lq(h, rr, "fistl", period=1.0, dome=("flat", "flat"), fullv="fist")
    th = tube([wr + d * .06 + V(.09, .0, .05), wr + d * .15 + V(.11, -.02, .09), wr + d * .23 + V(.08, -.03, .10)],
              [(.04, .04, .04), (.04, .04, .04), (.033, .033, .033)], 6, V(0, 1, 0))
    lq(h, th, "fistl", period=1.0, dome=("flat", "flat"), fullv="fist")
    return h


def build_hand_r():
    if R5:
        return build_hand_r5()
    wr = WR[1]
    h = P("hand_r", wr)
    gx, gy, gz = GRIP.x, GRIP.y, GRIP.z
    limb(h, [wr + V(0, 0, -.03), wr + V(0, 0, .04), V(gx, gy, gz - .09)], [.088, .092, .085], "pale", n=10, ref=(0, 1, 0),
         dome=("dome", "flat"))
    for dy in (-.099, -.033, .033, .099):
        loop = []
        for k in range(8):
            a = 2 * math.pi * k / 8
            c, s_ = math.cos(a), math.sin(a)
            cy = gy + dy
            loop.append([V(gx + .044 * c, cy - .028, gz + .044 * s_), V(gx + .112 * c, cy - .028, gz + .112 * s_),
                         V(gx + .112 * c, cy + .028, gz + .112 * s_), V(gx + .044 * c, cy + .028, gz + .044 * s_)])
        lq(h, loop, "flesh", period=.3, closed=True)
    if R6:      # Daumen von der Koerperseite (-x), oben ueber den Fingern, Kuppe vorn ueber dem Zeigefinger
        finger_tube(h, [(gx - .085, gy + .03, gz - .11), (gx - .105, gy + .12, gz - .05), (gx - .07, gy + .175, gz + .05),
                        (gx - .01, gy + .15, gz + .135)], .054, "flesh")
        return h
    finger_tube(h, [(gx + .05, gy + .15, gz - .10), (gx + .03, gy + .16, gz), (gx - .02, gy + .15, gz + .08)], .042,
                "flesh")
    return h


def build_hand_l():
    if R5:
        return build_hand_l5()
    wr = WR[-1]
    h = P("hand_l", wr)
    d = V(0, -.42, .9).normalized()
    p0 = wr + d * .02
    limb(h, [wr - d * .02, wr + d * .03, wr + d * .10], [(.085, .06, .06), (.095, .042, .042), (.09, .03, .03)], "pale",
         n=10, ref=(0, 1, 0), dome=("dome", "flat"))
    kn = wr + d * .10
    if R6:      # entspannt, leicht gekruemmt; Daumen an der Koerperseite (+x), zeigt nach vorn, deutlich abgesetzt
        for dx in (-.075, -.025, .025, .075):
            a = kn + V(dx, -.005, 0)
            finger_tube(h, [a, a + V(dx * .1, -.045, .06), a + V(dx * .15, -.11, .09), a + V(dx * .15, -.16, .07)], .038,
                        "flesh")
        finger_tube(h, [wr + V(.09, .02, .03), wr + V(.145, -.01, .10), wr + V(.16, -.05, .17), wr + V(.15, -.07, .22)],
                    .046, "flesh")
        return h
    for dx in (-.08, -.027, .027, .08):
        a = kn + V(dx, -.005, 0)
        finger_tube(h, [a, a + V(dx * .1, -.07, .06), a + V(dx * .2, -.13, .04), a + V(dx * .2, -.15, -.02)], .040, "flesh")
    finger_tube(h, [wr + V(.09, .0, .04), wr + V(.10, -.06, .10), wr + V(.06, -.10, .15)], .042, "flesh")
    return h


# --- Beine ---------------------------------------------------------------------------------------------------------------

def build_leg(s):
    side = "l" if s < 0 else "r"
    hip, knee, ank = V(s * .25, .98, -.02), V(s * .26, .52, .07), V(s * .26, .10, -.03)
    th = P(f"thigh_{side}", hip)
    d = (knee - hip).normalized()
    limb(th, [hip - d * .06, hip, hip + (knee - hip) * .5, knee, knee + d * .02], [.10, .155, .14, .115, .10],
         ["shroud", "shroud", "shroud", "shroud"] if s < 0 else ["hide", "hide", "hide", "hide"], n=10)
    sh = P(f"shin_{side}", knee)
    d2 = (ank - knee).normalized()
    mid = knee + (ank - knee) * .45
    boot = knee + (ank - knee) * .72
    pts = [knee - d2 * .04, knee, mid, boot, ank, ank + d2 * .02]
    rad = [.09, .115, .095, .105, .088, .08]
    rec = (["shroud", "shroud", "leather", "leather", "leather"] if s < 0 else ["hide", "hide", "leather", "leather",
                                                                                  "leather"])
    limb(sh, pts, rad, rec, n=10, ref=(0, 0, 1), dome=("dome", "flat"))
    # Wadenband: links Lederriemen mit Messingschnalle, rechts Kettenband
    for yc in (.40,):
        def r(y, rr, o=0.0):
            return [V(s * .18 + (rr + o) * math.cos(2 * math.pi * j / 10), y, .066 - (.07 - .07 * (.52 - y) / .42 * -1)
                      + (rr + o) * math.sin(2 * math.pi * j / 10)) for j in range(10)]
    foot = P(f"foot_{side}", ank)
    FR = [(-.12, .075, .085, .070, .07), (-.05, .09, .09, .075, .09), (.04, .10, .095, .070, .10), (.15, .095, .10, .06, .075),
          (.27, .075, .095, .05, .055), (.34, .06, .06, .04, .04)]
    rings = tube([V(s * .26, y, z) for (z, y, *_r) in FR], [(hw, b, f) for (_, _, hw, b, f) in FR], 10, V(0, 1, 0))
    lq(foot, rings, lambda i, k: "dark" if k in (0, 9, 1) else "leather", period=.5, dome=("dome", "dome"))
    return th, sh, foot


# --- Stab mit Haken und Laterne -------------------------------------------------------------------------------------------

HOOK_END = V(GRIP.x, 1.92, GRIP.z)


def build_pole():
    p = P("pole", GRIP)
    x, z = GRIP.x, GRIP.z
    pts = [V(x, .03, z), V(x, .12, z), V(x, 1.0, z), V(x, 1.90, z)]
    rr = tube(pts, [(r, r, r) for r in (.045, .043, .040, .046)], 8, V(0, 0, 1))
    lq(p, rr, ["dark", "wood", "wood"], period=.7, dome=("flat", "flat"))
    return p


def build_lantern():
    l = P("lantern", HOOK_END)
    cx, cz = HOOK_END.x, HOOK_END.z

    def ring(y, r, n=6):
        return [V(cx + r * math.cos(2 * math.pi * k / n + math.pi / 6), y, cz + r * math.sin(2 * math.pi * k / n + math.pi / 6))
                for k in range(n)]
    y0 = HOOK_END.y - .02
    ys = [y0, y0 + .03, y0 + .06, y0 + .14, y0 + .27, y0 + .36, y0 + .38, y0 + .43, y0 + .48]
    rs = [.07, .12, .115, .15, .15, .12, .15, .08, .035]
    lq(l, [ring(y, r) for y, r in zip(ys, rs)], ["dark", "dark", "lantern", "lantern", "lantern", "lantern", "brass", "brass"],
       period=.4, dome=("flat", "flat"))
    rr = tube([V(cx, y0 + .47, cz), V(cx, y0 + .56, cz)], [(.045, .045, .045), (.045, .045, .045)], 6, V(0, 0, 1))
    lq(l, rr, "dark", period=.3, dome=("flat", "flat"))
    return l


def build_all():
    parts = {}
    t = build_torso()
    parts["torso"] = t
    h, e = build_head()
    parts["head"], parts["eyes"] = h, e
    parts["tabard"] = build_tabard(None)
    for s in (-1, 1):
        side = "l" if s < 0 else "r"
        up, fo = build_arm(s)
        parts[up.name], parts[fo.name] = up, fo
        hnd = build_hand_l() if s < 0 else build_hand_r()
        parts[hnd.name] = hnd
        th, sh, ft = build_leg(s)
        parts[th.name], parts[sh.name], parts[ft.name] = th, sh, ft
    parts["pole"] = build_pole()
    parts["lantern"] = build_lantern()
    assert set(parts) == set(PARENT), set(PARENT) ^ set(parts)
    return parts


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    var = os.environ.get("W1325_VAR", "")
    if var == "R5":
        import warden_faeuste as F
        atlas = F.make_atlas(T.make_atlas("rest"))
    elif var == "R6":
        atlas = T.make_atlas("rest")
    elif var:
        if var.startswith("R4"):
            import warden_texturen4 as T4
            atlas, _n = T4.make_atlas(var, "rest")
        else:
            import warden_texturen3 as T3
            atlas, _n = T3.make_atlas(var, "rest")
    else:
        atlas = T.make_atlas("rest")
    name = "warden_" + var.lower() if var else "warden_k2"
    cols = {tuple(c) for c in atlas.reshape(-1, 3)}
    pal = {tuple(c) for rows in T.PAL.values() for c in rows}
    assert cols <= pal and len(cols) <= 32, (len(cols), [c for c in cols if c not in pal])
    img = save_image(name, atlas, os.path.join(OUT, name + ".png").replace("\\", "/"))
    mat = export_material(name, img)
    coll = bpy.data.collections.new("K2")
    bpy.context.scene.collection.children.link(coll)
    parts = build_all()
    objs = [p.build(coll, mat, smooth=True) for p in parts.values()]
    tri = {o.name: len(o.data.polygons) for o in objs}
    print("DREIECKE", tri, "SUMME", sum(tri.values()), "FARBEN", len(cols))
    export_glb(objs, os.path.join(OUT, name + ".glb").replace("\\", "/"))
    report_parts("k2", objs)


main()
