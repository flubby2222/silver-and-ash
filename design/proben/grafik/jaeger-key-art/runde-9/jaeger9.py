"""Jaeger Runde 9 (Issue #938): Key-Art-Figur, neu aufgebaut. Nur Form, keine Texturen.

Nach ADR 0012 gelten die Grenzen der Art Bible fuer die Key-Art nicht: Subdivision, Bevel, Solidify, glatte Normalen.
Alles per Skript:  blender --background --python jaeger9.py
Achsen: Der Entwurf rechnet in Spiel-Achsen (x rechts, y oben, z vorn), Blender-Punkt = (x, -z, y).
Jedes Teil bekommt ein einfarbiges, mattes Material (Farbe aus der Palette, etwas heller, damit die Form lesbar ist).
"""

import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector as _V


def V(*a):
    if len(a) == 0:
        return _V((0.0, 0.0, 0.0))
    if len(a) == 1:
        return _V(a[0])
    return _V(a)


HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE)))))
SMALL = bool(os.environ.get("JAEGER_SCHNELL"))      # grobere Netze fuer schnelle Versuche

# --- Farben (sRGB 0..255, wie Runde 8, etwas heller) -------------------------------------------------------------------------
COAT = (54, 50, 66)
CAPE = (60, 58, 78)
SLEEVE = (46, 45, 60)
SKIN = (176, 138, 120)
HAIR = (150, 152, 164)
LEATHER = (72, 50, 38)
BOOT = (36, 32, 36)
SILVER = (206, 210, 222)
GLOVE = (46, 42, 46)
TROUSER = (32, 30, 40)
LACE = (214, 214, 226)
FELT = (48, 46, 62)
BAND = (66, 24, 32)
BRIGHT = 1.55                                       # Aufhellung der dunklen Tuchfarben


def sst(x0, x1, x):
    t = np.clip((x - x0) / (x1 - x0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def sgn(x):
    return -1.0 if x < 0 else 1.0


def spline(xs, ys):
    """Kubischer Hermite-Verlauf durch (xs, ys); ys darf Vektoren enthalten."""
    xs = np.array(xs, float)
    ys = np.array(ys, float)
    n = len(xs)
    m = np.zeros_like(ys)
    for i in range(n):
        i0, i1 = max(i - 1, 0), min(i + 1, n - 1)
        m[i] = (ys[i1] - ys[i0]) / (xs[i1] - xs[i0])

    def f(x):
        x = min(max(x, xs[0]), xs[-1])
        i = min(int(np.searchsorted(xs, x, side="right")) - 1, n - 2)
        h = xs[i + 1] - xs[i]
        t = (x - xs[i]) / h
        return ((2 * t ** 3 - 3 * t ** 2 + 1) * ys[i] + (t ** 3 - 2 * t ** 2 + t) * h * m[i]
                + (-2 * t ** 3 + 3 * t ** 2) * ys[i + 1] + (t ** 3 - t ** 2) * h * m[i + 1])
    return f


def crpath(points, n):
    """Glatte Kurve durch die Punkte, n Stuetzstellen (Spiel-Achsen)."""
    pts = np.array([tuple(p) for p in points], float)
    f = spline(np.arange(len(pts)), pts)
    return [V(tuple(f(t))) for t in np.linspace(0, len(pts) - 1, n)]


def lin(ctrl, n):
    """ctrl = [(t, wert)] -> n Werte auf glattem Verlauf."""
    f = spline([c[0] for c in ctrl], [c[1] for c in ctrl])
    return [float(f(t)) for t in np.linspace(ctrl[0][0], ctrl[-1][0], n)]


# --- Netz ---------------------------------------------------------------------------------------------------------------------
class M:
    def __init__(self):
        self.v = []
        self.f = []

    def add(self, p):
        self.v.append((float(p[0]), float(p[1]), float(p[2])))
        return len(self.v) - 1

    def grid(self, P, wrap=False, wrapr=False, cap0=False, cap1=False, flip=False):
        rows, cols = len(P), len(P[0])
        idx = [[self.add(p) for p in row] for row in P]
        for r in range(rows if wrapr else rows - 1):
            r2 = (r + 1) % rows
            for c in range(cols if wrap else cols - 1):
                c2 = (c + 1) % cols
                q = (idx[r][c], idx[r][c2], idx[r2][c2], idx[r2][c])
                self.f.append(q[::-1] if flip else q)
        for cap, row in ((cap0, idx[0]), (cap1, idx[-1])):
            if cap:
                ctr = self.add(sum((V(self.v[i]) for i in row), V()) / len(row))
                for c in range(cols):
                    t = (row[c], row[(c + 1) % cols], ctr)
                    self.f.append(t[::-1] if flip else t)

    def transform(self, fn):
        self.v = [tuple(fn(V(p))) for p in self.v]


OBJS = []
STATS = {}


def make_mat(name, color, rough=0.92):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    lin_c = [(c / 255.0) ** 2.2 for c in color]
    b.inputs["Base Color"].default_value = (*lin_c, 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = 0.0
    return m


def finish(name, m, color, sub=0, solid=0.0, offset=-1.0, bevel=0.0, axis=None, weld=0.0, rough=0.92, bright=1.0,
           bevel_angle=45, rim=True):
    """Netz -> Blender-Objekt mit Modifikatoren (angewendet), glatt schattiert, einfarbiges mattes Material."""
    verts = [(x, -z, y) for (x, y, z) in m.v]
    faces = [tuple(f) for f in m.f]
    if axis is not None:
        ax = np.array([(p[0], -p[2], p[1]) for p in axis], float)
        va = np.array(verts, float)
        s = 0.0
        for f in faces:
            p = va[list(f)]
            n = np.cross(p[1] - p[0], p[2] - p[0])
            c = p.mean(axis=0)
            j = np.argmin(((ax - c) ** 2).sum(axis=1))
            s += math.copysign(1.0, float(np.dot(n, c - ax[j])) or 1.0)
        if s < 0:
            faces = [f[::-1] for f in faces]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate()
    me.update()
    if weld > 0 or axis is None:
        bm = bmesh.new()
        bm.from_mesh(me)
        if weld > 0:
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld)
        if axis is None:
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = make_mat(name, tuple(min(255, c * bright) for c in color), rough)
    me.materials.append(mat)
    if solid > 0:
        md = ob.modifiers.new("solid", "SOLIDIFY")
        md.thickness = solid
        md.offset = offset
        md.use_even_offset = False
        md.use_rim = rim
    if bevel > 0:
        md = ob.modifiers.new("bevel", "BEVEL")
        md.width = bevel
        md.segments = 2
        md.limit_method = "ANGLE"
        md.angle_limit = math.radians(bevel_angle)
    if sub > 0:
        md = ob.modifiers.new("sub", "SUBSURF")
        md.levels = sub
        md.render_levels = sub
    bpy.context.view_layer.update()
    if ob.modifiers:
        ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
        new = bpy.data.meshes.new_from_object(ev)
        old = ob.data
        ob.modifiers.clear()
        ob.data = new
        new.materials.clear()
        new.materials.append(mat)
        bpy.data.meshes.remove(old)
    for p in ob.data.polygons:
        p.use_smooth = True
    OBJS.append(ob)
    return ob


def tube(m, path, rad, sides=12, up=V(0, 0, 1), mod=None, caps=(True, True), closed=False):
    """Roehre entlang path; rad[i] = (a, b): a in Richtung 'up' (Parallelverschiebung), b quer dazu."""
    n = len(path)
    if len(rad) != n:
        ra_ = [r[0] for r in rad]
        rb_ = [r[1] for r in rad]
        fa = spline(np.linspace(0, 1, len(rad)), ra_)
        fb = spline(np.linspace(0, 1, len(rad)), rb_)
        rad = [(float(fa(t)), float(fb(t))) for t in np.linspace(0, 1, n)]
    T = []
    for i in range(n):
        t = (path[(i + 1) % n] - path[(i - 1) % n]) if closed else (path[min(i + 1, n - 1)] - path[max(i - 1, 0)])
        T.append(t.normalized())
    nrm = up - T[0] * up.dot(T[0])
    if nrm.length < 1e-6:
        nrm = V(1, 0, 0) - T[0] * T[0].x
    nrm.normalize()
    P = []
    for i in range(n):
        nrm = nrm - T[i] * nrm.dot(T[i])
        nrm.normalize()
        b = T[i].cross(nrm)
        a_, b_ = rad[i]
        row = []
        for k in range(sides):
            ph = 2 * math.pi * k / sides
            w = nrm * math.cos(ph) + b * math.sin(ph)
            f = mod(i, ph, w) if mod else 1.0
            row.append(path[i] + nrm * (a_ * math.cos(ph) * f) + b * (b_ * math.sin(ph) * f))
        P.append(row)
    m.grid(P, wrap=True, wrapr=closed, cap0=caps[0] and not closed, cap1=caps[1] and not closed)
    if os.environ.get("JAEGER_DEBUG"):
        pa = np.array([[q.x, q.y, q.z] for row in P for q in row])
        sp = pa.max(axis=0) - pa.min(axis=0)
        if sp.max() > 0.45 or not np.isfinite(pa).all() or os.environ["JAEGER_DEBUG"] == "2":
            print("WEIT", n, sides, sp, path[0], path[-1])


def blob(m, c, axis, ra, h, sides=10, rings=7, up=V(0, 1, 0)):
    """Flache Kuppe/Ellipsoid: Halbachse h entlang axis, Radius ra quer dazu."""
    ax = V(axis).normalized()
    p0 = V(c) - ax * h
    p1 = V(c) + ax * h
    path = [p0.lerp(p1, i / (rings - 1)) for i in range(rings)]
    rad = []
    for i in range(rings):
        z = -1 + 2 * i / (rings - 1)
        r = ra * math.sqrt(max(0.0, 1 - z * z))
        r = max(r, ra * 0.12)
        rad.append((r, r))
    tube(m, path, rad, sides, up=up if abs(ax.dot(up)) < 0.95 else V(1, 0, 0))


def ring_loop(m, center, axis, ra, rb, r, n=24, sides=6):
    """Geschlossene Schlaufe (Riemen, Naht) um eine Achse."""
    ax = V(axis).normalized()
    u = V(1, 0, 0) - ax * ax.x
    if u.length < 1e-3:
        u = V(0, 0, 1) - ax * ax.z
    u.normalize()
    w = ax.cross(u)
    path = [V(center) + u * (ra * math.cos(2 * math.pi * i / n)) + w * (rb * math.sin(2 * math.pi * i / n)) for i in range(n)]
    tube(m, path, [(r, r)] * n, sides, up=ax, closed=True)


def box(m, lo, hi):
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    c = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    i = [m.add(p) for p in c]
    for q in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 4, 7, 3)):
        m.f.append(tuple(i[k] for k in q))


# =================================================================================================================================
# KOPF
# =================================================================================================================================
HA, HB, HC = 0.074, 0.116, 0.096                     # Halbachsen des Schaedels
HEAD_C = V(-0.010, 1.690, 0.018)                      # Kopfmitte
HEAD_YAW = math.radians(-13.0)                        # Blick leicht zur Windseite (-x)
NECK_PIV = V(-0.006, 1.600, 0.010)


def macro(u):
    """Grundform des Schaedels: Ellipsoid, verjuengter Unterkiefer, vorgeschobenes Kinn, schmaler Nacken, Hinterhaupt."""
    X = u[:, 0] * HA
    Y = u[:, 1] * HB
    Z = u[:, 2] * HC
    uz = u[:, 2]
    X = X * (1 - 0.22 * sst(0.0, -0.105, Y))
    Z = Z + 0.016 * sst(-0.02, -0.10, Y) * sst(-0.1, 0.5, uz)
    tn = sst(-0.03, -0.115, Y) * sst(0.15, -0.6, uz)
    X = X * (1 - 0.12 * tn)
    Z = Z * (1 - 0.12 * tn)
    Z = Z * (1 + 0.045 * sst(0.0, -0.6, uz) * sst(-0.12, 0.05, Y))
    return X, Y, Z


# (x, y, sx, sy, amp): Gauss-Beulen in der Ebene (x, y), nur auf der Gesichtsseite, bei x0>0 an der Mittelachse gespiegelt
FACE = [
    (0.031, 0.012, 0.0140, 0.0090, -0.0070),   # Augenhoehle
    (0.030, 0.031, 0.0260, 0.0070, 0.0060),    # Brauenbogen
    (0.000, 0.026, 0.0120, 0.0120, 0.0030),    # Glabella
    (0.043, -0.020, 0.0160, 0.0120, 0.0050),   # Wangenknochen
    (0.040, -0.052, 0.0140, 0.0160, -0.0040),  # Wangenhoehle
    (0.000, 0.002, 0.0070, 0.0200, 0.0070),    # Nasenruecken
    (0.000, -0.034, 0.0090, 0.0080, 0.0120),   # Nasenspitze
    (0.011, -0.036, 0.0060, 0.0050, 0.0040),   # Nasenfluegel
    (0.000, -0.0655, 0.0160, 0.0020, -0.0040), # Mundspalt
    (0.000, -0.058, 0.0140, 0.0040, 0.0030),   # Oberlippe
    (0.000, -0.074, 0.0130, 0.0050, 0.0040),   # Unterlippe
    (0.000, -0.086, 0.0120, 0.0030, -0.0030),  # Kinnfurche
    (0.000, -0.103, 0.0130, 0.0120, 0.0070),   # Kinn
    (0.052, -0.070, 0.0120, 0.0200, 0.0030),   # Kaumuskel
]
HEAD_SURF = {}


def face_disp(X, Y):
    disp = np.zeros_like(X)
    for (x0, y0, sx, sy, amp) in FACE:
        g = np.exp(-(((X - x0) ** 2) / (2 * sx * sx) + ((Y - y0) ** 2) / (2 * sy * sy)))
        if x0 > 0.001:
            g = g + np.exp(-(((X + x0) ** 2) / (2 * sx * sx) + ((Y - y0) ** 2) / (2 * sy * sy)))
        disp = disp + amp * g
    return disp


def surf(x, y, off=0.0):
    """Punkt auf der fertigen Gesichtsflaeche (Kopf-Koordinaten) bei x, y; um off nach aussen."""
    P, N = HEAD_SURF["P"], HEAD_SURF["N"]
    d = (P[:, 0] - x) ** 2 + (P[:, 1] - y) ** 2 + np.where(P[:, 2] > 0.02, 0.0, 1.0)
    idx = np.argsort(d)[:4]
    w = 1.0 / (d[idx] + 1e-7)
    pt = (P[idx] * w[:, None]).sum(0) / w.sum()
    nn = (N[idx] * w[:, None]).sum(0) / w.sum()
    nn /= np.linalg.norm(nn)
    return V((float(pt[0]), float(pt[1]), float(pt[2]))) + V((float(nn[0]), float(nn[1]), float(nn[2]))) * off


def build_head():
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=5, radius=1.0)
    u = np.array([v.co[:] for v in bm.verts], float)
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    X, Y, Z = macro(u)
    wf = sst(0.15, 0.55, u[:, 2])
    n = np.stack([X / HA ** 2, Y / HB ** 2, Z / HC ** 2], axis=1)
    n /= np.linalg.norm(n, axis=1)[:, None]
    disp = face_disp(X, Y)
    P = np.stack([X, Y, Z], axis=1) + n * (disp * wf)[:, None]
    HEAD_SURF['P'] = P
    HEAD_SURF['N'] = n
    m = M()
    m.v = [tuple(p) for p in P]
    m.f = faces
    return m


def build_ear(side):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    u = np.array([v.co[:] for v in bm.verts], float)
    faces = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    ex, ey, ez = 0.0135, 0.033, 0.0225
    P = np.stack([u[:, 0] * ex, u[:, 1] * ey, u[:, 2] * ez], axis=1)
    r2 = (P[:, 1] / ey) ** 2 + (P[:, 2] / ez) ** 2
    out = np.sign(P[:, 0])
    bowl = -0.0105 * np.exp(-((P[:, 1] / 0.017) ** 2 + ((P[:, 2] + 0.002) / 0.012) ** 2)) * (out > 0)
    rim = 0.0060 * np.exp(-((r2 - 0.74) / 0.16) ** 2) * (out > 0)
    anti = 0.0025 * np.exp(-(((P[:, 1] - 0.006) / 0.010) ** 2 + ((P[:, 2] + 0.004) / 0.006) ** 2)) * (out > 0)
    P[:, 0] += bowl + rim + anti
    P[:, 2] += 0.002 * (P[:, 1] / ey)
    lobe = sst(-0.010, -0.031, P[:, 1])
    P[:, 0] *= (1 - 0.35 * lobe)
    P[:, 2] *= (1 - 0.15 * lobe)
    m = M()
    ang = math.radians(16)                                # Ohrmuschel steht oben leicht ab
    rot = Matrix.Rotation(-ang * side, 3, "Z")
    pts = [rot @ V(tuple(p)) for p in P]
    m.v = [(side * 0.0 + p.x * side, p.y, p.z) for p in pts]
    m.f = faces if side > 0 else [f[::-1] for f in faces]
    m.transform(lambda p: p + V(side * 0.0705, -0.004, -0.014))
    return m


def head_xf(p):
    """Kopf-Koordinaten -> Welt: drehen um den Hals, dann an die Kopfmitte."""
    q = p + HEAD_C - NECK_PIV
    c, s = math.cos(HEAD_YAW), math.sin(HEAD_YAW)
    return V(q.x * c + q.z * s, q.y, -q.x * s + q.z * c) + NECK_PIV


def end_y(phi):
    """Haaransatz: untere Grenze des Haars (Kopf-y) je Azimut (0 = Nacken, pi = Stirn)."""
    p = abs(((phi + math.pi) % (2 * math.pi)) - math.pi)
    p = min(p, 2 * math.pi - p)
    f = spline([0.0, 0.35, 1.0, 1.75, 2.35, 2.55, 3.2], [-0.078, -0.075, -0.020, 0.036, 0.062, 0.078, 0.082])
    return float(f(p))


def hair_point(y, phi, off):
    """Punkt auf der Schaedelflaeche bei Hoehe y und Azimut phi (0 hinten), um off nach aussen."""
    cth = max(-1.0, min(1.0, y / HB))
    sth = math.sqrt(1 - cth * cth)
    u = np.array([[sth * math.sin(phi), cth, -sth * math.cos(phi)]])
    X, Y, Z = macro(u)
    p = V((float(X[0]), float(Y[0]), float(Z[0])))
    n = V((p.x / HA ** 2, p.y / HB ** 2, p.z / HC ** 2)).normalized()
    return p + n * off


def build_hair(rng):
    m = M()
    ncl = 44 if SMALL else 70
    layers = ((0.100, 0.0), (0.055, 0.5))
    for li, (root_y, shift) in enumerate(layers):
        for i in range(ncl):
            phi = 2 * math.pi * (i + shift + rng.uniform(-0.18, 0.18)) / ncl
            pp = abs(((phi + math.pi) % (2 * math.pi)) - math.pi)
            pp = min(pp, 2 * math.pi - pp)
            if pp > 2.45:
                continue                                         # Stirn frei
            ey = end_y(phi) + rng.uniform(-0.008, 0.006)
            ry = root_y + rng.uniform(-0.01, 0.01)
            if ry - ey < 0.02:
                continue
            side = 1.0 if math.sin(phi) >= 0 else -1.0
            nr = 9
            pts = []
            for k in range(nr):
                t = k / (nr - 1)
                y = ry + (ey - ry) * t
                ph = phi - side * 0.22 * t * smooth((pp - 0.5) / 0.8) + 0.05 * math.sin(6 * t + phi * 3)
                off = 0.0036 + 0.0012 * t * t + 0.0030 * t ** 5 + 0.0020 * li
                pts.append(hair_point(y, ph, off))
            nrm0 = V((pts[0].x / HA ** 2, pts[0].y / HB ** 2, pts[0].z / HC ** 2)).normalized()
            rad = []
            wmul = rng.uniform(0.85, 1.25)
            for k in range(nr):
                t = k / (nr - 1)
                wd = 0.0092 * wmul * (1 - 0.10 * t) * (1 - 0.95 * float(sst(0.70, 1.0, t)))
                th = 0.0072 * (1 - 0.30 * t) * (1 - 0.65 * float(sst(0.80, 1.0, t)))
                rad.append((th, wd))
            tube(m, pts, rad, 8, up=nrm0, caps=(False, True))
    return m


def build_scalp():
    """Haarkappe unter den Straehnen (ein Ring-Netz bis zum Haaransatz)."""
    m = M()
    cols = 72
    rows = 14
    P = []
    for r in range(rows):
        row = []
        for c in range(cols):
            phi = 2 * math.pi * c / cols
            pp = abs(((phi + math.pi) % (2 * math.pi)) - math.pi)
            top = 0.114
            bot = end_y(phi) + 0.004
            if pp > 2.45:
                bot = max(bot, 0.082)
            y = top + (bot - top) * (r / (rows - 1)) ** 0.9
            row.append(hair_point(y, phi, 0.0028))
        P.append(row)
    m.grid(P, wrap=True, cap0=True)
    return m


def build_head_group():
    rng = np.random.RandomState(11)
    m = build_head()
    m.transform(head_xf)
    finish("skin_head", m, SKIN, bright=1.0)
    for side in (1, -1):
        e = build_ear(side)
        e.transform(head_xf)
        finish("skin_ear%+d" % side, e, SKIN)
    # Augen: Kugeln in der Augenhoehle
    m = M()
    for sx in (-1, 1):
        c = surf(sx * 0.031, 0.012, -0.0050)
        blob(m, c, V(0, 0, 1), 0.0120, 0.0108, 12, 8)
    m.transform(head_xf)
    finish("eyes", m, (206, 200, 196), bright=1.0)
    m = M()
    for sx in (-1, 1):
        c = surf(sx * 0.031, 0.012, -0.0050) + V(sx * 0.0004, 0.0, 0.0092)
        blob(m, c, V(0, 0, 1), 0.0056, 0.0022, 10, 5)
    m.transform(head_xf)
    finish("iris", m, (40, 34, 30))
    # Lider: Waelste um das Auge, oben schwer, unten schmal
    m = M()
    for sx in (-1, 1):
        c = surf(sx * 0.031, 0.012, -0.0050) + V(0, 0, 0.0)
        for (a0, a1, rr) in ((0.15, 2.99, 0.0036), (3.5, 5.9, 0.0024)):
            pts = [c + V(math.cos(a) * 0.0128, math.sin(a) * 0.0114, 0.0062 - 0.0030 * abs(math.cos(a))) for a in np.linspace(a0, a1, 9)]
            tube(m, pts, [(rr * 0.5, rr)] + [(rr, rr * 1.3)] * 7 + [(rr * 0.5, rr)], 6, up=V(0, 0, 1), caps=(True, True))
    m.transform(head_xf)
    finish("lids", m, (160, 124, 108))
    # Brauen: schmale Streifen auf dem Brauenbogen
    m = M()
    for sx in (-1, 1):
        pts = [surf(sx * 0.012, 0.0285, 0.0012), surf(sx * 0.027, 0.0345, 0.0012), surf(sx * 0.043, 0.0345, 0.0012), surf(sx * 0.056, 0.0280, 0.0012)]
        tube(m, crpath(pts, 10), [(0.0012, 0.0048)] * 3 + [(0.0014, 0.0058)] * 4 + [(0.0010, 0.0035)] * 3, 6, up=V(0, 0, 1), caps=(True, True))
    m.transform(head_xf)
    finish("brows", m, (84, 82, 90))
    # Lippen: zwei Wuelste auf der Flaeche
    m = M()
    up = [surf(sx * 0.0, -0.0615, 0.0010) for sx in (0,)]
    for (yy, rr, hw) in ((-0.0605, 0.0034, 0.0150), (-0.0725, 0.0040, 0.0125)):
        pts = [surf(-hw, yy + 0.003, 0.0006), surf(-hw * 0.5, yy, 0.0012), surf(0.0, yy - 0.0006, 0.0014), surf(hw * 0.5, yy, 0.0012), surf(hw, yy + 0.003, 0.0006)]
        tube(m, crpath(pts, 12), [(rr * 0.4, rr * 0.9)] + [(rr, rr * 1.2)] * 10 + [(rr * 0.4, rr * 0.9)], 6, up=V(0, 0, 1), caps=(True, True))
    m.transform(head_xf)
    finish("lips", m, (150, 104, 98))
    h = build_hair(rng)
    h.transform(head_xf)
    finish("hair_strands", h, HAIR, bright=1.0)
    s = build_scalp()
    s.transform(head_xf)
    ax = [head_xf(V(0, y, 0)) for y in np.linspace(-0.1, 0.12, 12)]
    finish("hair_cap", s, tuple(c * 0.92 for c in HAIR), solid=0.003, offset=-1.0, axis=ax)


def build_neck():
    m = M()
    path = crpath([V(-0.004, 1.470, -0.004), V(-0.005, 1.540, 0.004), V(-0.006, 1.600, 0.010), V(-0.007, 1.650, 0.014)], 12)
    ra = lin([(0, 0.056), (1, 0.052), (2, 0.0495), (3, 0.048)], 12)
    tube(m, path, [(r * 1.0, r * 1.04) for r in ra], 16, up=V(1, 0, 0))
    finish("skin_neck", m, SKIN, sub=1)
    # Halsmuskeln (M. sternocleidomastoideus) und Kehlkopf
    m = M()
    for sx in (-1, 1):
        pts = [V(sx * 0.014, 1.503, 0.042), V(sx * 0.024, 1.55, 0.040), V(sx * 0.031, 1.598, 0.030), V(sx * 0.033, 1.630, 0.020)]
        tube(m, crpath(pts, 9), [(0.0050, 0.0090)] * 3 + [(0.0058, 0.0100)] * 3 + [(0.0038, 0.0070)] * 3, 8, up=V(0, 0, 1))
    blob(m, V(-0.005, 1.568, 0.046), V(0, 0, 1), 0.0085, 0.0075, 8, 6)
    finish("skin_neck_muscles", m, SKIN, sub=1)


# =================================================================================================================================
# HUT (Form wie Runde 8: breite, steife, kantige Krempe; neu mit Dicke und gerundeten Kanten)
# =================================================================================================================================
HAT_Y = 1.778
HAT_TILT = math.radians(7)
HAT_PITCH = math.radians(4)
HAT_HX, HAT_CZ = -0.012, 0.068


def hat_xf(p):
    pv = V((HAT_HX, HAT_Y, HAT_CZ))
    ct, st_ = math.cos(-HAT_TILT), math.sin(-HAT_TILT)
    cp, sp = math.cos(HAT_PITCH), math.sin(HAT_PITCH)
    x, y, z = p.x - pv.x, p.y - pv.y, p.z - pv.z
    x, y = x * ct - y * st_, x * st_ + y * ct
    y, z = y * cp - z * sp, y * sp + z * cp
    return V((x + pv.x, y + pv.y, z + pv.z))


def build_hat():
    y0 = HAT_Y
    ncol = 40 if SMALL else 56
    crown = [(-0.004, 0.152, 0.168), (0.040, 0.147, 0.162), (0.095, 0.128, 0.143), (0.132, 0.108, 0.122), (0.145, 0.098, 0.112),
             (0.1485, 0.088, 0.100), (0.1500, 0.070, 0.080), (0.1508, 0.040, 0.046)]
    rxf = spline([c[0] for c in crown[:5]], [c[1] for c in crown[:5]])
    rzf = spline([c[0] for c in crown[:5]], [c[2] for c in crown[:5]])
    m = M()
    P = []
    for ri, (dy, rx, rz) in enumerate(crown):
        row = []
        for c in range(ncol):
            th = 2 * math.pi * c / ncol
            top = max(0, ri - 2) / 5.0
            dent = 1 - 0.07 * min(1.0, top * 1.4) * math.cos(2 * th)
            row.append(V((HAT_HX + rx * dent * math.sin(th), y0 + dy, HAT_CZ + rz * dent * math.cos(th))))
        P.append(row)
    m.grid(P, wrap=True, cap1=True)
    m.transform(hat_xf)
    ax = [hat_xf(V(HAT_HX, y, HAT_CZ)) for y in np.linspace(y0, y0 + 0.15, 8)]
    finish("hat_crown", m, FELT, solid=0.0045, offset=-1.0, bevel=0.0015, axis=ax, bright=BRIGHT)
    # Krempe: flacher Ring, hinten und seitlich steif aufgebogen, vorn nach unten
    m = M()
    rin = (0.1515, 0.1675)
    rout = (0.322, 0.343)
    P = []
    nr = 12
    for r in range(nr):
        rf = r / (nr - 1)
        row = []
        for c in range(ncol * 2):
            th = 2 * math.pi * c / (ncol * 2)
            cs, sn = math.cos(th), math.sin(th)
            front, back = max(0.0, cs), max(0.0, -cs)
            w = rf ** 3
            dy = w * (0.040 * back + 0.026 * abs(sn) ** 1.5 * (1 - front) - 0.034 * front ** 1.6)
            rx = rin[0] + (rout[0] - rin[0]) * rf
            rz = rin[1] + (rout[1] - rin[1]) * rf
            row.append(V((HAT_HX + rx * sn, y0 - 0.002 + dy, HAT_CZ + rz * cs)))
        P.append(row)
    m.grid(P, wrap=True)
    m.transform(hat_xf)
    finish("hat_brim", m, FELT, solid=0.0075, offset=0.0, bevel=0.0018, axis=ax, bright=BRIGHT, bevel_angle=30)
    # Band
    m = M()
    P = []
    for dy in (0.010, 0.020, 0.036, 0.054):
        row = []
        rx, rz = float(rxf(dy)) + 0.0012, float(rzf(dy)) + 0.0012
        for c in range(ncol):
            th = 2 * math.pi * c / ncol
            row.append(V((HAT_HX + rx * math.sin(th), y0 + dy, HAT_CZ + rz * math.cos(th))))
        P.append(row)
    m.grid(P, wrap=True)
    m.transform(hat_xf)
    finish("hat_band", m, BAND, solid=0.0035, offset=1.0, bevel=0.001, axis=ax, bright=BRIGHT)
    # Niete: kleine runde Silberniete auf der Waffenseite
    m = M()
    cx = HAT_HX + float(rxf(0.033)) + 0.006
    blob(m, V(cx, y0 + 0.033, HAT_CZ), V(1, 0, 0), 0.0105, 0.0045, 10, 6)
    m.transform(hat_xf)
    finish("hat_rivet", m, SILVER, sub=1)


# =================================================================================================================================
# MANTEL
# =================================================================================================================================
CT_Y = [0.40, 0.55, 0.75, 0.95, 1.07, 1.20, 1.32, 1.42, 1.48, 1.52, 1.545]
CT_RX = [0.300, 0.255, 0.215, 0.178, 0.150, 0.168, 0.182, 0.200, 0.178, 0.120, 0.075]
CT_RZ = [0.215, 0.185, 0.150, 0.125, 0.103, 0.112, 0.120, 0.118, 0.100, 0.085, 0.075]
ct_rx, ct_rz = spline(CT_Y, CT_RX), spline(CT_Y, CT_RZ)
sway = lambda y: 0.022 * smooth((y - 0.5) / 0.5) - 0.012 * smooth((y - 1.0) / 0.5)      # noqa: E731
FALTEN = ((-1.0, -0.5), (-0.35, -0.15), (0.3, 0.15), (0.95, 0.4), (2.2, 0.2), (-2.3, -0.2), (3.0, 0.1), (-2.9, 0.1))
BELT_Y = (1.035, 1.105)


def vent(y):
    return 0.17 * smooth((1.02 - y) / 0.5) ** 0.9


def coat_point(th, yn, off=0.0, cx=None):
    """Punkt des Mantels bei Winkel th (0 = vorn, +x rechts, pi = hinten) und Nennhoehe yn; off = nach aussen."""
    s = smooth((0.95 - yn) / 0.62)
    sn, cs = math.sin(th), math.cos(th)
    left = max(0.0, -sn)
    back = max(0.0, -cs)
    rx = float(ct_rx(yn)) * (1 + 0.22 * s * left * left)
    rz = float(ct_rz(yn)) * (1 + 0.10 * s * back)
    p = 2.0 + 0.55 * smooth((yn - 1.12) / 0.2) * (1 - smooth((yn - 1.45) / 0.08))
    ex = sgn(sn) * abs(sn) ** (2 / p)
    ez = sgn(cs) * abs(cs) ** (2 / p)
    nx, nz = ex / rx, ez / rz
    nl = math.hypot(nx, nz) or 1.0
    nx, nz = nx / nl, nz / nl
    # Falten: senkrechte Falten, die am Guertel beginnen, nach unten tiefer und breiter werden (Schwerkraft)
    g = smooth((1.07 - yn) / 0.55)
    d = 0.0
    q = 9 * th + 0.8 * yn + 0.6 * math.sin(2 * th)
    cq = math.cos(q)
    tri = 1 - 2 * abs(((q / math.pi) % 2.0) - 1.0)                                    # Dreieckswelle: scharfe Grate und Taeler
    d += g * (0.014 + 0.026 * g) * (0.55 * (sgn(cq) * abs(cq) ** 0.8) + 0.45 * tri)
    d += g * 0.016 * math.cos(5 * th + 1.0 - 0.8 * yn) * (0.5 + 0.5 * math.sin(4 * yn + th))
    d -= 0.030 * g
    for c0, fan in FALTEN:
        dpsi = (th - (c0 + fan * g) + math.pi) % (2 * math.pi) - math.pi
        wd = 0.17 + 0.10 * g
        d += 0.052 * g ** 1.1 * math.exp(-dpsi * dpsi / (2 * wd * wd))
    d += 0.005 * math.exp(-((yn - 1.12) / 0.035) ** 2) * math.cos(10 * th)           # Zugfalten ueber dem Guertel
    d += off
    x = (sway(yn) if cx is None else cx) + rx * ex + nx * d
    z = -0.004 + rz * ez + nz * d
    x += -0.12 * s * s - 0.05 * s * left
    z += -0.10 * s * s * (0.4 + back) + 0.025 * s
    x += -0.045 * s * math.sin(7.5 * yn + 0.6)
    z += -0.05 * s * back * math.sin(6.5 * yn + 1.6)
    hem = 0.050 * math.cos(3 * th + 0.6) * (0.6 + 0.8 * back) - 0.02 + 0.10 * left ** 1.5 + 0.07 * max(0.0, sn) * (1 - 0.6 * back)
    y = yn + hem * smooth((1.0 - yn) / 0.6)
    return V((x, y, z))


def coat_normal(th, yn):
    a = coat_point(th, yn)
    b = coat_point(th + 0.01, yn)
    c = coat_point(th, yn + 0.01)
    n = (b - a).cross(c - a)
    n = V((n.x, 0.0, n.z)) if abs(n.y) < 1e9 else n
    return n.normalized() if n.length > 1e-9 else V(0, 0, 1)


def build_coat():
    rows = 40 if SMALL else 54
    cols = 60 if SMALL else 100
    m = M()
    P = []
    for r in range(rows):
        yn = 0.40 + (1.545 - 0.40) * r / (rows - 1)
        dl = vent(yn)
        row = []
        for c in range(cols + 1):
            th = -math.pi + dl + (2 * math.pi - 2 * dl) * c / cols
            row.append(coat_point(th, yn))
        P.append(row)
    m.grid(P)
    ax = [V(0, y, 0) for y in np.linspace(0.4, 1.55, 24)]
    finish("coat", m, COAT, solid=0.007, offset=-1.0, axis=ax, weld=1e-5, bright=BRIGHT)
    # Umschlag am Saum: umgeschlagener Streifen mit sichtbarer Kante
    m = M()
    P = []
    hr = 6
    for r in range(hr):
        yn = 0.40 + 0.075 * r / (hr - 1)
        dl = vent(yn)
        row = []
        for c in range(cols + 1):
            th = -math.pi + dl + (2 * math.pi - 2 * dl) * c / cols
            row.append(coat_point(th, yn, off=0.0035))
        P.append(row)
    m.grid(P)
    finish("coat_hem", m, COAT, solid=0.006, offset=1.0, axis=ax, bevel=0.0012, bright=BRIGHT * 1.08)
    # Schlitzkanten (Paspel) und Rueckennaht
    m = M()
    for sgn_ in (-1, 1):
        pts = []
        for yn in np.linspace(0.41, 0.985, 20):
            pts.append(coat_point(sgn_ * (math.pi - vent(yn)), float(yn), off=0.0012))
        tube(m, crpath(pts, 20), [(0.0042, 0.0042)] * 20, 6, up=V(0, 0, -1))
    pts = [coat_point(math.pi, float(yn), off=0.0015) for yn in np.linspace(0.98, 1.235, 14)]
    tube(m, crpath(pts, 16), [(0.0040, 0.0034)] * 16, 6, up=V(1, 0, 0))
    finish("coat_seams", m, COAT, bright=BRIGHT * 1.2)
    # Gurt mit Schnalle, Rueckenschnalle
    m = M()
    P = []
    for yn in np.linspace(BELT_Y[0], BELT_Y[1], 6):
        row = []
        for c in range(96):
            th = -math.pi + 2 * math.pi * c / 96
            row.append(coat_point(th, float(yn), off=0.009 + 0.0025 * math.sin(math.pi * (yn - BELT_Y[0]) / (BELT_Y[1] - BELT_Y[0]))))
        P.append(row)
    m.grid(P, wrap=True)
    finish("belt", m, LEATHER, solid=0.009, offset=1.0, bevel=0.0015, axis=ax, bright=1.3)
    bp = coat_point(0.0, 1.07, 0.020)
    m = M()
    box(m, (bp.x - 0.036, bp.y - 0.034, bp.z - 0.005), (bp.x + 0.036, bp.y + 0.034, bp.z + 0.006))
    finish("buckle_frame", m, SILVER, bevel=0.0022)
    m = M()
    box(m, (bp.x - 0.026, bp.y - 0.024, bp.z + 0.004), (bp.x + 0.026, bp.y + 0.024, bp.z + 0.0075))
    finish("buckle_inner", m, (96, 64, 48), bevel=0.001)
    m = M()
    box(m, (bp.x - 0.004, bp.y - 0.030, bp.z + 0.0075), (bp.x + 0.004, bp.y + 0.030, bp.z + 0.0105))
    finish("buckle_bar", m, SILVER, bevel=0.001)
    # Doppelreihe Knoepfe und Revers
    m = M()
    for sx in (-1, 1):
        for yn in (1.37, 1.265, 1.16):
            th = sx * 0.30
            p = coat_point(th, yn, off=0.0045)
            nn = coat_normal(th, yn)
            blob(m, p, nn, 0.0105, 0.0042, 10, 6)
    finish("buttons", m, SILVER, sub=1)
    for sx in (-1, 1):
        m = M()
        P = []
        for r in range(10):
            v = r / 9.0
            yn = 1.515 - 0.20 * v
            tin = 0.10
            tout = 0.62 - 0.30 * v ** 0.85
            row = []
            for c in range(8):
                u = c / 7.0
                th = sx * (tin + u * (tout - tin))
                lift = 0.0065 + 0.007 * math.sin(math.pi * min(1.0, v * 1.2)) * u
                row.append(coat_point(th, yn, off=lift))
            P.append(row)
        m.grid(P)
        finish("lapel%+d" % sx, m, COAT, solid=0.006, offset=1.0, axis=[V(0, y, 0) for y in np.linspace(1.3, 1.52, 8)],
               bevel=0.0012, bright=BRIGHT * 1.12)
    # Beutel an der rechten Huefte
    px_th = 2.3
    bpp = coat_point(px_th, 0.97, 0.030)
    nn = coat_normal(px_th, 0.97)
    ang = math.atan2(nn.x, nn.z)
    rot = Matrix.Rotation(ang, 3, "Y")
    m = M()
    box(m, (-0.055, -0.060, -0.028), (0.055, 0.050, 0.028))
    m.transform(lambda p: rot @ p + bpp + V(0, -0.045, 0))
    finish("pouch", m, LEATHER, bevel=0.007, bright=1.3)
    m = M()
    box(m, (-0.060, -0.020, 0.026), (0.060, 0.062, 0.036))
    m.transform(lambda p: rot @ p + bpp + V(0, -0.045, 0))
    finish("pouch_flap", m, LEATHER, bevel=0.005, bright=1.5)
    m = M()
    box(m, (-0.010, -0.032, 0.035), (0.010, -0.004, 0.0415))
    m.transform(lambda p: rot @ p + bpp + V(0, -0.045, 0))
    finish("pouch_buckle", m, SILVER, bevel=0.0012)


def cape_hem(th):
    return 1.255 + 0.040 * math.cos(th) + 0.012 * math.cos(12 * th + 1.0) - 0.030 * math.sin(th) ** 2


CP_Y = [1.20, 1.28, 1.35, 1.41, 1.455, 1.49, 1.52]
CP_RX = [0.312, 0.310, 0.298, 0.272, 0.215, 0.135, 0.085]
CP_RZ = [0.163, 0.162, 0.158, 0.150, 0.130, 0.105, 0.085]
cp_rx, cp_rz = spline(CP_Y, CP_RX), spline(CP_Y, CP_RZ)
CAPE_GAP = 0.30


def cape_point(th, v, off=0.0):
    hem = cape_hem(th)
    yc = 1.52 - v * (1.52 - hem)
    rx, rz = float(cp_rx(max(yc, 1.20))), float(cp_rz(max(yc, 1.20)))
    p = 2.2
    sn, cs = math.sin(th), math.cos(th)
    ex = sgn(sn) * abs(sn) ** (2 / p)
    ez = sgn(cs) * abs(cs) ** (2 / p)
    nx, nz = ex / rx, ez / rz
    nl = math.hypot(nx, nz) or 1.0
    nx, nz = nx / nl, nz / nl
    d = 0.007 * v * v * math.cos(7 * th + 0.5 + 2 * v) + 0.010 * v ** 2.2 * math.cos(11 * th + 1.7) + off
    d += 0.014 * v ** 1.6 * math.exp(-((th - math.pi) / 0.5) ** 2) * math.cos(5 * th)
    x = sway(yc) - 0.004 + rx * ex + nx * d
    z = -0.014 + rz * ez + nz * d
    droop = 0.0
    return V((x, yc + droop, z))


def build_cape():
    rows = 24 if SMALL else 28
    cols = 70 if SMALL else 100
    m = M()
    P = []
    a0, a1 = CAPE_GAP, 2 * math.pi - CAPE_GAP
    for r in range(rows):
        v = r / (rows - 1)
        P.append([cape_point(a0 + (a1 - a0) * c / cols, v) for c in range(cols + 1)])
    m.grid(P)
    ax = [V(0, y, 0) for y in np.linspace(1.2, 1.52, 12)]
    finish("cape", m, CAPE, solid=0.009, offset=-1.0, axis=ax, bright=BRIGHT)
    m = M()
    pts = [cape_point(a0 + (a1 - a0) * c / 160, 1.0, 0.0) for c in range(161)]
    tube(m, crpath(pts[::4], 80), [(0.0075, 0.0075)] * 80, 6, up=V(0, 1, 0))
    for sx, th in ((0, a0), (1, a1)):
        pts = [cape_point(th, v / 10.0) for v in range(11)]
        tube(m, crpath(pts, 16), [(0.0065, 0.0065)] * 16, 6, up=V(0, 1, 0))
    finish("cape_piping", m, CAPE, bright=BRIGHT * 1.22)


def build_collar():
    """Niedriger Stehkragen: hinten etwa bis zum Nacken, vorn offen bis unters Kinn; gerollter Rand."""
    m = M()
    a0, a1 = 0.38, 2 * math.pi - 0.38
    cols = 56
    rows = 7
    P = []
    for r in range(rows):
        v = r / (rows - 1)
        row = []
        for c in range(cols + 1):
            th = a0 + (a1 - a0) * c / cols
            back = max(0.0, -math.cos(th)) ** 0.8
            h = 0.012 + 0.052 * back
            y = 1.500 + h * v
            rx = 0.066 + 0.012 * v * back + 0.004 * v
            rz = 0.069 + 0.012 * v * back + 0.004 * v
            row.append(V((-0.0045 + rx * math.sin(th), y, 0.004 + rz * math.cos(th))))
        P.append(row)
    m.grid(P)
    ax = [V(-0.0045, y, 0.004) for y in np.linspace(1.5, 1.56, 5)]
    finish("collar", m, FELT, solid=0.006, offset=1.0, axis=ax, bevel=0.0012, bright=BRIGHT)
    m = M()
    pts = []
    for c in range(cols + 1):
        th = a0 + (a1 - a0) * c / cols
        back = max(0.0, -math.cos(th)) ** 0.8
        y = 1.500 + 0.012 + 0.052 * back
        rx = 0.066 + 0.012 * back + 0.004
        rz = 0.069 + 0.012 * back + 0.004
        pts.append(V((-0.0045 + (rx + 0.003) * math.sin(th), y, 0.004 + (rz + 0.003) * math.cos(th))))
    tube(m, crpath(pts[::2], 56), [(0.0045, 0.0045)] * 56, 6, up=V(0, 1, 0))
    finish("collar_roll", m, FELT, bright=BRIGHT * 1.15)


# =================================================================================================================================
# ARME UND HAENDE
# =================================================================================================================================
def to_game(v):
    return V((v.x, v.z, -v.y))


def finger(m, pts, r0, r1, sides=8, n=12):
    path = crpath(pts, n)
    rad = []
    for i in range(n):
        t = i / (n - 1)
        r = r0 + (r1 - r0) * t
        if t > 0.9:
            r *= 1 - 0.55 * (t - 0.9) / 0.1
        if i == 0:
            r *= 0.8
        rad.append((r, r * 0.96))
    tube(m, path, rad, sides, up=V(0, 1, 0))


def build_sleeve(name, sh, el, wr, bend0, bend1, wr_extra, side):
    """Einteiliger Aermel: verjuengt von der Schulter zum Handgelenk, Falten am Ellbogen, gestaucht am Handgelenk."""
    sh, el, wr = V(sh), V(el), V(wr)
    d_f = (el - wr).normalized()
    wr_end = wr + d_f * wr_extra
    d0 = (el - sh).normalized()
    pts = [sh + d0 * 0.035, sh + (el - sh) * 0.5 + bend0, el, el + (wr_end - el) * 0.5 + bend1, wr_end]
    n = 44 if SMALL else 64
    path = crpath(pts, n)
    # Bogenlaenge
    seg = [0.0]
    for i in range(1, n):
        seg.append(seg[-1] + (path[i] - path[i - 1]).length)
    L = seg[-1]
    i_el = min(range(n), key=lambda i: (path[i] - el).length)
    s_el = seg[i_el]
    fe = s_el / L
    rc = [(0.0, 0.034), (0.05, 0.046), (0.2 * fe, 0.0480), (0.55 * fe, 0.0440), (fe * 0.93, 0.0385), (fe, 0.0380),
          (fe + 0.12 * (1 - fe), 0.0385), (fe + 0.42 * (1 - fe), 0.0340), (fe + 0.82 * (1 - fe), 0.0275), (0.965, 0.0285),
          (1.0, 0.0300)]
    rs = lin(rc, n)
    v_in = ((sh - el).normalized() + (wr - el).normalized()).normalized()

    def mod(i, ph, w):
        s = seg[i]
        f = 1.0
        # Querfalten an der Innenseite des Ellbogens
        e = (s - s_el) / 0.09
        win = math.exp(-e * e)
        inner = max(0.0, w.dot(v_in))
        f -= 0.16 * win * inner ** 1.3 * (0.55 + 0.45 * math.cos(2 * math.pi * (s - s_el) / 0.034))
        f += 0.06 * win * max(0.0, -w.dot(v_in)) ** 1.5                                  # Stoffwulst aussen am Ellbogen
        # Laengsfalten (Schwerkraft)
        f += 0.034 * math.cos(3 * ph + 5.5 * s) * (0.3 + 0.7 * math.sin(math.pi * s / L)) * (1 - 0.8 * math.exp(-e * e * 0.0))
        # Stauchung am Handgelenk: Ringfalten
        q = (L - s) / 0.15
        if q < 1.0:
            f += 0.075 * (1 - q) ** 0.7 * math.cos(2 * math.pi * (L - s) / 0.021) + 0.07 * (1 - q)
        # Schulter: Naht, Stoff liegt auf
        return f
    m = M()
    rad = [(r, r * 0.97) for r in rs]
    tube(m, path, rad, 18 if not SMALL else 12, up=V(0, 0, 1), mod=mod)
    finish(name, m, SLEEVE, sub=1, bright=BRIGHT, solid=0.0, rough=0.95)
    return path, L, wr_end, d_f


def build_cuff(name, wr_end, d_f):
    """Weisse Rueschenmanschette am Ende des Aermels."""
    m = M()
    P = []
    ax_ = d_f
    u = (V(0, 1, 0) - ax_ * ax_.y).normalized()
    w = ax_.cross(u)
    rows = 5
    cols = 40
    for r in range(rows):
        v = r / (rows - 1)
        row = []
        for c in range(cols):
            th = 2 * math.pi * c / cols
            rr = 0.038 + 0.012 * v ** 1.5 + 0.0035 * v * math.cos(12 * th)
            dz = -0.040 * v + 0.006 * v * math.cos(12 * th + 0.5)
            row.append(wr_end + ax_ * (0.012 + dz * -1.0 * -1.0) * 0.0 + (-ax_) * (0.0) + ax_ * (-0.0)
                       + (u * math.cos(th) + w * math.sin(th)) * rr + (-ax_) * (0.0) + (-ax_) * (dz * 0.0) + (-ax_) * (-dz))
        P.append(row)
    m.grid(P, wrap=True)
    finish(name, m, LACE, solid=0.003, offset=1.0, axis=[wr_end + (-d_f) * t for t in (-0.01, 0.02, 0.04)],
           bevel=0.0008, bright=1.0)


def hand_frame(origin, f, n):
    f = V(f).normalized()
    n = (V(n) - f * V(n).dot(f)).normalized()
    l = f.cross(n).normalized()
    return V(origin), f, n, l


def build_hand_free(side, wr, el):
    """Linke Hand: lockere, halb geschlossene Lederhand mit fuenf Fingern, Knoecheln, Naehten und Stulpe."""
    f = (V(wr) - V(el)).normalized()
    nrm = V(1.0, 0.0, 0.25)
    o, f, n, l = hand_frame(wr, f, nrm)
    ts = l if l.z > 0 else -l                                  # Daumenseite zeigt nach vorn
    m = M()
    # Handteller / Handruecken
    pal = [o - f * 0.012, o + f * 0.030, o + f * 0.065, o + f * 0.092]
    tube(m, crpath(pal, 8), [(0.0300, 0.0215), (0.0350, 0.0215), (0.0385, 0.0205), (0.0410, 0.0195), (0.0425, 0.0180), (0.0430, 0.0165),
          (0.0430, 0.0160), (0.0420, 0.0150)], 12, up=ts)
    offs = (0.0295, 0.0100, -0.0100, -0.0290)
    lens = ((0.040, 0.026, 0.021), (0.045, 0.029, 0.023), (0.041, 0.027, 0.021), (0.033, 0.021, 0.018))
    curls = ((0.35, 0.65, 0.55), (0.42, 0.70, 0.55), (0.50, 0.75, 0.55), (0.60, 0.80, 0.55))
    base = o + f * 0.090
    for j in range(4):
        p0 = base + ts * offs[j] - n * 0.004
        pts = [p0 - f * 0.012]
        ang = 0.0
        p = p0
        for k in range(3):
            ang += curls[j][k]
            dirn = f * math.cos(ang) + n * math.sin(ang)
            p = p + dirn * lens[j][k]
            pts.append(p)
        # Knoechel
        blob(m, p0 - n * 0.0075, ts, 0.0110, 0.0120, 8, 6)
        finger(m, [pts[0], pts[0] + (pts[1] - pts[0]) * 0.5] + pts[1:], 0.0108, 0.0088, 8, 14)
    # Daumen
    tb = o + f * 0.030 + ts * 0.036 + n * 0.006
    tp = [tb - ts * 0.014, tb + f * 0.020 + n * 0.012 + ts * 0.010, tb + f * 0.046 + n * 0.026 + ts * 0.010,
          tb + f * 0.066 + n * 0.040 + ts * 0.004]
    finger(m, tp, 0.0128, 0.0100, 8, 10)
    finish("glove_free", m, GLOVE, sub=1, bright=1.35)
    # Stulpe
    m = M()
    path = [o + f * 0.012 - f * 0.087 * (i / 5.0) for i in range(6)]
    rad = [(0.0395, 0.0300), (0.0405, 0.0310), (0.0425, 0.0330), (0.0455, 0.0360), (0.0490, 0.0395), (0.0520, 0.0430)]
    tube(m, path, rad, 18, up=ts, caps=(False, False))
    finish("glove_free_cuff", m, GLOVE, solid=0.004, offset=1.0, bevel=0.0012, axis=path, bright=1.5)
    m = M()
    for j in (-1, 0, 1):                                       # Naehte auf dem Handruecken
        a = o + f * 0.010 + ts * (0.017 * j) - n * 0.0235
        b_ = o + f * 0.085 + ts * (0.019 * j + 0.003 * j) - n * 0.0225
        tube(m, crpath([a, a.lerp(b_, 0.5) - n * 0.001, b_], 6), [(0.0014, 0.0014)] * 6, 4, up=ts)
    finish("glove_free_seams", m, (24, 22, 24), bright=1.0)


def build_hand_grip(wr, rot, el):
    """Rechte Hand um den Pistolengriff: Handteller am Griffruecken, vier Finger um die Vorderseite, Daumen links am Schaft."""
    Wb = V((wr[0], -wr[2], wr[1]))

    def L(x, y, z):
        return to_game(Wb + rot @ (V((x, y, z)) - WRIST_LOCAL))
    m = M()
    # Handteller entlang des Griffs (senkrecht), Rueckseite der Hand zeigt nach aussen
    pal = [L(0.012, 0.074, -0.020), L(0.018, 0.071, -0.058), L(0.020, 0.071, -0.095), L(0.016, 0.071, -0.126)]
    tube(m, crpath(pal, 8), [(0.0235, 0.0170), (0.0300, 0.0190), (0.0320, 0.0195), (0.0310, 0.0190), (0.0300, 0.0185),
                              (0.0290, 0.0180), (0.0270, 0.0170), (0.0220, 0.0140)], 12, up=to_game(rot @ V((1, 0, 0))) * 0 + (L(1, 0, 0) - L(0, 0, 0)))
    # Handgelenk zur Handwurzel
    wp = [L(0.0, 0.115, -0.070), L(0.010, 0.095, -0.068), L(0.016, 0.076, -0.070)]
    tube(m, crpath(wp, 6), [(0.0285, 0.0270), (0.0310, 0.0275), (0.0330, 0.0230)], 12, up=L(1, 0, 0) - L(0, 0, 0))
    chains = [
        ([(0.029, 0.066, -0.040), (0.037, 0.034, -0.040), (0.031, 0.002, -0.040), (0.010, -0.017, -0.040), (-0.012, -0.020, -0.043)], 0.0102),
        ([(0.029, 0.070, -0.066), (0.038, 0.040, -0.066), (0.033, 0.006, -0.066), (0.012, -0.009, -0.066), (-0.016, -0.004, -0.066), (-0.027, 0.020, -0.066)], 0.0108),
        ([(0.028, 0.072, -0.092), (0.038, 0.040, -0.092), (0.032, 0.006, -0.092), (0.011, -0.009, -0.092), (-0.016, -0.004, -0.092), (-0.026, 0.020, -0.092)], 0.0104),
        ([(0.026, 0.070, -0.116), (0.036, 0.042, -0.115), (0.030, 0.010, -0.114), (0.011, -0.004, -0.114), (-0.014, 0.000, -0.113), (-0.022, 0.018, -0.113)], 0.0092),
    ]
    for pts, r in chains:
        gp = [L(*p) for p in pts]
        finger(m, gp, r, r * 0.82, 8, 16)
        blob(m, gp[0] + (gp[1] - gp[0]) * 0.18, L(1, 0, 0) - L(0, 0, 0), r * 1.12, 0.0105, 8, 6)       # Knoechel
    th = [L(0.010, 0.080, -0.028), L(-0.010, 0.066, -0.027), L(-0.031, 0.040, -0.034), L(-0.036, 0.014, -0.040), L(-0.030, -0.004, -0.040)]
    finger(m, th, 0.0135, 0.0105, 8, 14)
    finish("glove_grip", m, GLOVE, sub=1, bright=1.35)
    # Stulpe
    f = (V(wr) - V(el)).normalized()
    o = V(wr)
    mm = M()
    path = [o + f * 0.006 + (V(el) - V(wr)).normalized() * 0.087 * (i / 5.0) for i in range(6)]
    rad = [(0.0375, 0.0300), (0.0390, 0.0310), (0.0415, 0.0330), (0.0450, 0.0360), (0.0485, 0.0395), (0.0515, 0.0430)]
    tube(mm, path, rad, 18, up=V(1, 0, 0), caps=(False, False))
    finish("glove_grip_cuff", mm, GLOVE, solid=0.004, offset=1.0, bevel=0.0012, axis=path, bright=1.5)


# =================================================================================================================================
# BEINE UND STIEFEL
# =================================================================================================================================
def build_legs():
    legs = (
        ((0.108, 0.96, 0.0), (0.116, 0.53, 0.020), (0.120, 0.092, -0.015), (0.142, 0.030, 0.265), 0.0),
        ((-0.108, 0.96, 0.0), (-0.124, 0.53, 0.125), (-0.165, 0.165, -0.115), (-0.215, 0.030, 0.090), 1.0),
    )
    for li, (hip, knee, ankle, toe, lift) in enumerate(legs):
        hip, knee, ankle, toe = V(hip), V(knee), V(ankle), V(toe)
        thigh = [hip, hip.lerp(knee, 0.33) + V(0.004, 0, 0.004), hip.lerp(knee, 0.66), knee]
        shin = [knee, knee.lerp(ankle, 0.30) + V(0, 0, -0.012), knee.lerp(ankle, 0.62), ankle]
        n1, n2 = 12, 14
        pth = crpath(thigh, n1)
        pts_s = crpath(shin, n2)
        full = pth[:-1] + pts_s
        N = len(full)
        # Hose bis ueber den Stiefelschaft: Oberschenkel -> Knie -> Wade
        cut = N - 4
        rr = lin([(0, 0.092), (n1 * 0.5, 0.080), (n1 - 1, 0.063), (n1 + 3, 0.066), (n1 + 7, 0.058), (N - 1, 0.050)], N)
        back = V(0, 0, -1)

        def mod(i, ph, w, N=N):
            f = 1.0
            e = (i - (n1 - 1)) / 2.2
            f -= 0.08 * math.exp(-e * e) * max(0.0, w.dot(back)) ** 1.5                 # Kniekehle
            f += 0.05 * math.exp(-e * e) * max(0.0, -w.dot(back)) ** 2                   # Kniescheibe
            f += 0.018 * math.cos(3 * ph + 0.4 * i)
            return f
        m = M()
        tube(m, full[:cut + 1], [(r, r * 1.02) for r in rr[:cut + 1]], 14, up=V(1, 0, 0), mod=mod)
        finish("trouser%d" % li, m, TROUSER, sub=1, bright=BRIGHT)
        # Stiefelschaft: von der Wade bis zum Knoechel
        i0 = n1 + 1
        shaft = full[i0:]
        ns = len(shaft)
        sr = lin([(0, 0.0640), (ns * 0.3, 0.0585), (ns * 0.7, 0.0485), (ns - 1, 0.0460)], ns)
        m = M()
        tube(m, shaft, [(r, r * 1.02) for r in sr], 16, up=V(1, 0, 0), mod=lambda i, ph, w: 1 + 0.012 * math.cos(2 * ph + 1.0) + (0.02 if i == 0 else 0.0))
        finish("boot_shaft%d" % li, m, BOOT, sub=1, bright=1.6, solid=0.0)
        # umgeschlagene Stulpe am Schaftrand
        m = M()
        c0 = shaft[0]
        c1 = shaft[2]
        tube(m, [c0 + (c0 - c1).normalized() * 0.006, c0, c0.lerp(c1, 0.5), c1], [(0.0690, 0.0710), (0.0725, 0.0745), (0.0715, 0.0735), (0.0665, 0.0685)], 18,
             up=V(1, 0, 0), caps=(False, False))
        finish("boot_cuff%d" % li, m, LEATHER, solid=0.006, offset=1.0, bevel=0.0012, axis=[c0, c0.lerp(c1, 0.5), c1], bright=1.35)
        # Riemen mit Schnalle
        k = shaft[ns // 2 + 1]
        dd = (shaft[ns // 2 + 2] - shaft[ns // 2]).normalized()
        m = M()
        ring_loop(m, k, dd, 0.0565, 0.0585, 0.0070, 24, 6)
        finish("boot_strap%d" % li, m, LEATHER, bright=1.5)
        sx = 1 if hip.x > 0 else -1
        m = M()
        sb = k + V(sx * 0.0585 + sx * 0.002, 0.0, 0.0)
        box(m, (sb.x - 0.0035, sb.y - 0.013, sb.z - 0.011), (sb.x + 0.0035, sb.y + 0.013, sb.z + 0.011))
        finish("boot_buckle%d" % li, m, SILVER, bevel=0.0009)
        # Fuss: Ferse - Ballen - Zehe
        a = ankle
        t = toe
        hx = (a.x, a.z - 0.050)
        bx = (a.x + (t.x - a.x) * 0.60, a.z + (t.z - a.z) * 0.62)
        tx = (t.x, t.z)
        ex = (t.x + (t.x - a.x) * 0.06, t.z + 0.014)
        mx = ((hx[0] + bx[0]) / 2, (hx[1] + bx[1]) / 2)
        bsole = [lift * 0.095, lift * 0.050, lift * 0.004, 0.0, 0.0]               # Unterkante der Sohle je Station
        sth = [0.036, 0.024, 0.0145, 0.0145, 0.0145]                                # Dicke der Sohle (hinten der Absatz)
        fh5 = [0.040, 0.036, 0.029, 0.0225, 0.012]
        fr5 = [0.044, 0.046, 0.051, 0.0345, 0.014]
        xz = [hx, mx, bx, tx, ex]
        n_f = 14
        idx5 = np.linspace(0, 4, n_f)
        fl = lambda arr: [float(spline(range(5), arr)(v)) for v in idx5]            # noqa: E731
        bs_, sth_, fh_, fr_ = fl(bsole), fl(sth), fl(fh5), fl(fr5)
        xs_ = fl([p[0] for p in xz])
        zs_ = fl([p[1] for p in xz])
        top_ = [b + s for b, s in zip(bs_, sth_)]
        foot = [V((xs_[i], top_[i] + 0.5 * fh_[i], zs_[i])) for i in range(n_f)]
        m = M()
        tube(m, foot, list(zip(fh_, fr_)), 16, up=V(0, 1, 0), mod=lambda i, ph, w: min(1.0, 0.5 / max(1e-3, -math.cos(ph))) if math.cos(ph) < -0.5 else 1.0)
        finish("boot_foot%d" % li, m, BOOT, sub=1, bright=1.6)
        # Sohle mit Absatz: flache, unten ebene Platte, hinten dicker
        m = M()
        sole = [V((xs_[i], bs_[i] + 0.8 * sth_[i] / 1.8, zs_[i])) for i in range(n_f)]
        tube(m, sole, [(sth_[i] / 1.8, fr_[i] + 0.004) for i in range(n_f)], 16, up=V(0, 1, 0),
             mod=lambda i, ph, w: min(1.0, 0.8 / max(1e-3, -math.cos(ph))) if math.cos(ph) < -0.8 else 1.0)
        finish("boot_sole%d" % li, m, (22, 20, 22), sub=1, bright=1.5)


# =================================================================================================================================
# PISTOLE (aus dem Spiel)
# =================================================================================================================================
WRIST_LOCAL = V((0.0, 0.115, -0.07))


def pistol_basis(aim_game):
    a = V((aim_game[0], -aim_game[2], aim_game[1])).normalized()
    right = V((0, 0, 1)).cross(a).normalized()
    up = a.cross(right)
    return Matrix(((right.x, -a.x, up.x), (right.y, -a.y, up.y), (right.z, -a.z, up.z)))


def pistol_objects(wrist_game, aim_game):
    src = os.path.join(ROOT, "assets", "models", "pistol.glb")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=src)
    new = [o for o in bpy.data.objects if o not in before]
    rot = pistol_basis(aim_game)
    w = V((wrist_game[0], -wrist_game[2], wrist_game[1]))
    keep = []
    for o in new:
        if o.type != "MESH" or o.name == "flash":
            bpy.data.objects.remove(o, do_unlink=True)
            continue
        mw = o.matrix_world.copy()
        o.parent = None
        o.data.transform(mw)
        o.data.transform(Matrix.Translation(w) @ rot.to_4x4() @ Matrix.Translation(-WRIST_LOCAL))
        o.matrix_world = Matrix.Identity(4)
        for p in o.data.polygons:
            p.use_smooth = True
        keep.append(o)
    for o in list(bpy.data.objects):
        if o.type == "EMPTY":
            bpy.data.objects.remove(o, do_unlink=True)
    return keep, rot


# =================================================================================================================================
def tri_count(objs):
    t = 0
    for o in objs:
        for p in o.data.polygons:
            t += len(p.vertices) - 2
    return t


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = os.environ.get("JAEGER_TEIL", "")
    parts = {
        "kopf": build_head_group, "hals": build_neck, "hut": build_hat, "mantel": build_coat, "cape": build_cape,
        "kragen": build_collar, "beine": build_legs,
    }
    for k, fn in parts.items():
        if only and k not in only.split(","):
            continue
        fn()
        print("TEIL", k, tri_count(OBJS))
    r_sh, r_el, r_wr = (0.225, 1.465, 0.03), (0.500, 1.020, -0.030), (0.420, 1.310, 0.090)
    aim = (0.16, 1.0, 0.30)
    l_sh, l_el, l_wr = (-0.225, 1.465, 0.03), (-0.375, 1.140, -0.08), (-0.240, 0.800, 0.140)
    pistol_objs, rot = pistol_objects(r_wr, aim)
    if not only or "arme" in only:
        path, L, wend, dfv = build_sleeve("sleeve_r", r_sh, r_el, r_wr, V(0.012, -0.012, -0.020), V(0.030, 0.0, -0.012), 0.050, 1)
        build_cuff("cuff_r", wend, dfv)
        path, L, wend, dfv = build_sleeve("sleeve_l", l_sh, l_el, l_wr, V(-0.010, 0.0, -0.022), V(-0.018, 0.0, 0.030), 0.050, -1)
        build_cuff("cuff_l", wend, dfv)
        build_hand_grip(r_wr, rot, r_el)
        build_hand_free(-1, l_wr, l_el)
        print("TEIL arme", tri_count(OBJS))
    objs = OBJS + pistol_objs
    print("DREIECKE erhoben", tri_count(objs), "Teile", len(objs))
    if os.environ.get("JAEGER_BBOX"):
        for o in objs:
            c = [o.matrix_world @ V(b) for b in o.bound_box]
            lo = [min(p[i] for p in c) for i in range(3)]
            hi = [max(p[i] for p in c) for i in range(3)]
            print("BBOX %-18s game x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (o.name, lo[0], hi[0], lo[2], hi[2], -hi[1], -lo[1]))
    export(objs, os.path.join(HERE, "jaeger9_erhoben.glb"))


def export(objs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_yup=True, export_normals=True,
                              export_materials="EXPORT", export_texcoords=False)
    print("Modell:", path)


main()
