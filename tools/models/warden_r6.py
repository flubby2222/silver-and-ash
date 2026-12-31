"""Gruftwaechter (Crypt Warden): die Teile und das Bild assets/models/warden_r6.png (Issues #1445, #1455).

Seit Issue #1802 steht im Spiel warden_r7.glb (warden_r7.py): dieselben Teile und dieselbe Textur, im Ruecken eine offene Wunde. Das
Modell ohne Wunde liegt im Archiv (design/archiv/modelle/gruftwaechter-vor-1802/); dorthin schreibt es dieses Skript.

Die Ueberholung O1 des Probestuecks zu Issue #1445 (design/proben/grafik/gruftwaechter-1445, am 23.12.2026 angenommen);
Teile, Drehpunkte, Stab, Laterne und Hoehe wie beim Vorgaenger "R6" aus Issue #1325, daher der Dateiname. Jede Insel des
Atlas ist ein Rechteck auf ganzen Texeln; die Schattierung (Verdeckung aus Strahlen, Licht von oben) wird je Texel
berechnet und auf Stufen der Hauptpalette gerundet (Art Bible, Regel 33). Die Textur ist die der Probe, Byte fuer Byte.

Gegenueber der Probe nur eines: nach dem Backen wird der innere obere Ring des Schosses um ein Fuenftel weiter gestellt
(schoss_innen_weiten). Die Flaeche sieht man nur von unten, die Schenkel stachen dort in Ruhe hindurch.

Aufruf (aus dem Repository-Wurzelverzeichnis), danach das Bild mit dem roten Auge und die Pruefsummen:
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python-exit-code 1 --python tools/models/warden_r6.py
    python tools/models/warden_r6_auge.py
    python tools/models/checksums.py
Ein Ordner nach "--" leitet die Ausgabe um (fuer den Vergleich zweier Laeufe).
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.abspath(os.path.join(HIER, "..", ".."))
sys.path.insert(0, HIER)
import psx  # noqa: E402
import textur_bausteine as tb  # noqa: E402
import warden_r6_malen as malen  # noqa: E402

RES = 128
SOHLE = 0.0065538                                   # tiefster Punkt wie bei warden_r6 (CryptWardenSwing.FootLift)
SH = {-1: (-.58, 1.72, .10), 1: (.58, 1.72, .10)}
EL = {-1: (-.68, 1.32, .16), 1: (.68, 1.34, .16)}
WR = {-1: (-.70, 1.06, .40), 1: (.70, 1.16, .50)}
GRIP = (.70, 1.14, .66)
HAKEN = (.70, 1.92, .66)
HIP = {s: (s * .25, .98, -.02) for s in (-1, 1)}
KNIE = {s: (s * .26, .52, .07) for s in (-1, 1)}
ANK = {s: (s * .26, .10, -.03) for s in (-1, 1)}

# Atlas: x0, y0 (von unten), Breite, Hoehe in Texeln. Das Augenfeld liegt wie bisher in x 96-128, y 64-96.
INSEL = {
    "torso": (0, 0, 64, 38), "thigh_l": (64, 0, 32, 19), "thigh_r": (96, 0, 32, 19), "shin_l": (64, 19, 32, 19),
    "shin_r": (96, 19, 32, 19), "upper_l": (0, 38, 28, 24), "upper_r": (28, 38, 28, 24), "fore_l": (56, 38, 28, 24),
    "fore_r": (84, 38, 28, 24), "finger": (112, 38, 8, 16), "thumb": (120, 38, 8, 16), "knee": (112, 54, 16, 8),
    "skirt": (0, 62, 64, 14), "mantle": (0, 76, 64, 12), "belt": (0, 88, 64, 6), "lantern": (64, 62, 32, 24),
    "palm_r": (64, 86, 16, 10), "palm_l": (80, 86, 16, 10), "eye": (96, 64, 12, 10), "brass": (108, 64, 12, 12),
    "tag": (120, 64, 8, 12), "iron": (96, 76, 16, 4), "pauldron": (96, 80, 32, 16), "face": (0, 96, 32, 28),
    "hood": (32, 96, 48, 28), "strip_a": (80, 96, 8, 28), "strip_b": (88, 96, 8, 28), "chain": (96, 96, 8, 32),
    "pole": (104, 96, 8, 32), "foot": (112, 96, 16, 32),
}


def v3(p):
    return np.array(p, float)


def nrm(p):
    return p / np.linalg.norm(p)


def g(p, m, s):
    """Gauss-Huegel ueber (x, y) oder mehr Achsen."""
    return math.exp(-sum(((a - b) / c) ** 2 for a, b, c in zip(p, m, s)))


class Teil:
    def __init__(self, name, pivot, parent=None):
        self.name, self.pivot, self.parent = name, v3(pivot), parent
        self.P, self.F = [], []                     # Ecken; Flaechen (indizes, uvs, insel)

    def ecken(self, pts):
        i0 = len(self.P)
        self.P += [v3(p) for p in pts]
        return list(range(i0, i0 + len(pts)))

    def flaeche(self, idx, uv, insel):
        self.F.append((idx, uv, insel))

    def loft(self, ringe, insel, kappen=(0.0, 0.0), us=None, v=(0.0, 1.0), wiederholen=None):
        """Ringe verbinden. insel: Name oder Funktion (band, spalte) -> Name | (Name, uv-Funktion(P)). kappen: Vorwoelbung
        der beiden Endfaecher als Anteil des Abstands zum Nachbarring. us: u je Spalte (n + 1 Werte)."""
        R = [np.array(r, float) for r in ringe]
        n = len(R[0])
        idx = [self.ecken(r) for r in R]
        lauf = [0.0]
        for a, b in zip(R, R[1:]):
            lauf.append(lauf[-1] + float(np.linalg.norm(b - a, axis=1).mean()))
        t = [v[0] + (v[1] - v[0]) * x / lauf[-1] for x in lauf]
        if us is None:
            w = sum(np.linalg.norm(np.roll(r, -1, 0) - r, axis=1) for r in R)
            us = np.concatenate([[0], np.cumsum(w)]) / w.sum()
        for i in range(len(R) - 1):
            for k in range(n):
                q = (k + 1) % n
                ids = (idx[i][k], idx[i][q], idx[i + 1][q], idx[i + 1][k])
                uv = ((us[k], t[i]), (us[k + 1], t[i]), (us[k + 1], t[i + 1]), (us[k], t[i + 1]))
                name = insel(i, k) if callable(insel) else insel
                if isinstance(name, tuple):
                    name, fn = name
                    uv = tuple(fn(self.P[j]) for j in ids)
                self.flaeche(ids, uv, name)
        for ende, nachbar, tt, kap in ((0, 1, t[0], kappen[0]), (-1, -2, t[-1], kappen[1])):
            if kap is None:
                continue
            c = R[ende].mean(0) + (R[ende].mean(0) - R[nachbar].mean(0)) * kap
            j = self.ecken([c])[0]
            name = insel(0 if ende == 0 else len(R) - 2, 0) if callable(insel) else insel
            name = name[0] if isinstance(name, tuple) else name
            for k in range(n):
                self.flaeche((idx[ende][k], idx[ende][(k + 1) % n], j), ((us[k], tt), (us[k + 1], tt), ((us[k] + us[k + 1]) / 2, tt)), name)

    def ring_profil(self, spalten, insel, vs):
        """Geschlossener Reif: je Spalte ein geschlossenes Profil (gleich viele Punkte). vs: v je Profilpunkt (+ Schluss)."""
        S = [np.array(s, float) for s in spalten]
        n, m = len(S), len(S[0])
        idx = [self.ecken(s) for s in S]
        w = [np.linalg.norm(S[(k + 1) % n] - S[k], axis=1).mean() for k in range(n)]
        us = np.concatenate([[0], np.cumsum(w)]) / sum(w)
        for k in range(n):
            for j in range(m):
                a, b = idx[k], idx[(k + 1) % n]
                j2 = (j + 1) % m
                self.flaeche((a[j], b[j], b[j2], a[j2]), ((us[k], vs[j]), (us[k + 1], vs[j]), (us[k + 1], vs[j + 1]), (us[k], vs[j + 1])), insel)

    def platte(self, vorn, tiefe, insel, uv=None):
        """Flache Platte: Vieleck vorn (Reihenfolge rundum) und um den Vektor tiefe versetzt."""
        A = np.array(vorn, float)
        n = len(A)
        a, b = self.ecken(A), self.ecken(A + v3(tiefe))
        if uv is None:
            c, r = A.mean(0), np.abs(A - A.mean(0)).max(0)
            uv = [(.5 + .5 * (p[0] - c[0]) / max(r[0], 1e-6), .5 + .5 * (p[1] - c[1]) / max(r[1], 1e-6)) for p in A]
        self.flaeche(tuple(a), uv, insel)
        self.flaeche(tuple(reversed(b)), list(reversed(uv)), insel)
        for k in range(n):
            q = (k + 1) % n
            self.flaeche((a[k], b[k], b[q], a[q]), (uv[k], uv[k], uv[q], uv[q]), insel)

    def bauen(self, sammlung):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([psx.G(Vector(p - self.pivot)) for p in self.P], [], [f[0] for f in self.F])
        uvl = me.uv_layers.new(name="UVMap")
        e = 0.02                                    # Rand der Insel: knapp innerhalb der Texelgrenze
        for poly, (_, uv, insel) in zip(me.polygons, self.F):
            x0, y0, b, h = INSEL[insel]
            for li, (u, w) in zip(poly.loop_indices, uv):
                u, w = min(max(u, 0), 1), min(max(w, 0), 1)
                uvl.data[li].uv = ((x0 + e + u * (b - 2 * e)) / RES, (y0 + e + w * (h - 2 * e)) / RES)
        me.validate()
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.normal_update()
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        for f in bm.faces:
            f.smooth = True
        for ed in bm.edges:
            ed.smooth = len(ed.link_faces) == 2 and ed.calc_face_angle(0) < math.radians(48)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(self.name, me)
        ob.location = psx.G(Vector(self.pivot))
        sammlung.objects.link(ob)
        return ob


def ring(c, ux, uz, hw, hinten, vorn, n, eck=1.0, versatz=0.0):
    """Ring ab Hinterseite: ux seitlich, uz nach vorn. eck < 1: kantiger."""
    out = []
    for k in range(n):
        a = 2 * math.pi * (k + versatz) / n
        s, co = math.sin(a), math.cos(a)
        s, co = math.copysign(abs(s) ** eck, s), math.copysign(abs(co) ** eck, co)
        out.append(v3(c) + v3(ux) * hw * s - v3(uz) * co * (hinten if co > 0 else vorn))
    return out


X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)


# --- Rumpf -----------------------------------------------------------------------------------------------------------------------
#      y     z    halbe Breite  hinten vorn
TR = [(.88, -.02, .20, .15, .15), (1.03, -.01, .325, .25, .25), (1.15, .00, .315, .25, .255),
      (1.28, .02, .325, .28, .265), (1.42, .045, .40, .335, .325), (1.56, .07, .475, .385, .355), (1.69, .09, .505, .40, .335),
      (1.81, .115, .43, .36, .25)]
NT = 14


def rumpf_form(p):
    """Brust, Rippenbogen, eingefallener Bauch, Schulterblaetter und Rueckgrat als sanfte Buckel auf der Ringform."""
    x, y, z = p
    if z > .1:
        p = p + v3(Z) * (.045 * (g((abs(x), y), (.20, 1.62), (.14, .09))) - .035 * g((x, y), (0, 1.56), (.06, .16))
                         - .045 * g((x, y), (0, 1.29), (.20, .08)) + .02 * g((abs(x), y), (.22, 1.42), (.10, .05)))
    if z < .0:
        p = p - v3(Z) * (.04 * g((abs(x), y), (.22, 1.64), (.11, .11)) - .025 * g((x, y), (0, 1.5), (.07, .25)))
    return p


def rumpf_ringe():
    return [[rumpf_form(p) for p in ring((0, y, z), X, Z, hw, b, f, NT, .92)] for y, z, hw, b, f in TR]


def ring_bei(ringe, y):
    for a, b in zip(ringe, ringe[1:]):
        if a[0][1] <= y <= b[0][1]:
            u = (y - a[0][1]) / (b[0][1] - a[0][1])
            return [p + (q - p) * u for p, q in zip(a, b)]


def torso():
    t = Teil("torso", (0, 1.0, 0))
    R = rumpf_ringe()
    t.loft(R, "torso", kappen=(0.0, 0.0))
    baum = BVHTree.FromPolygons([tuple(p) for p in t.P], [f[0] for f in t.F])

    def vorn(x, y, ab):
        o, no, *_ = baum.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))
        no = no if no.z > 0 else -no
        return v3(o) + v3(no) * ab, v3(no)

    # Guertel: Reif mit flacher Aussenseite
    u, o = ring_bei(R, 1.045), ring_bei(R, 1.145)
    sp = []
    for k, (a, b) in enumerate(zip(u, o)):
        r = nrm(v3((a[0], 0, a[2])))
        kipp = v3((0, -.012 * math.cos(2 * math.pi * k / NT + 2.4), 0))
        sp.append([(a + b) / 2 - r * .03, a + r * .034 + kipp, b + r * .034 + kipp])
    t.ring_profil(sp, "belt", (0, 0, 1, 1))
    # Kettengewebe-Kragen: liegt auf Brust und Schultern, der Kopf dreht sich darin
    kr = []
    for y, z, hw, b, f, zack in ((1.745, .10, .47, .37, .30, 0), (1.735, .10, .515, .41, .375, .018), (1.83, .115, .455, .385, .29, 0),
                                 (1.925, .15, .235, .22, .195, 0), (1.975, .175, .155, .145, .145, 0)):
        kr.append([p + v3((0, zack * (1 if k % 2 else -1) - (.06 * g((p[0], p[2]), (0, .45), (.16, .12)) if zack else 0), 0))
                   for k, p in enumerate(ring((0, y, z), X, Z, hw, b, f, NT, .95))])
    t.loft(kr, "mantle", kappen=(0.0, 0.0))
    kragen = BVHTree.FromPolygons([tuple(p) for p in t.P], [f[0] for f in t.F])
    # gekreuzte Ketten: laufen unter dem Kragen hervor und verschwinden im Guertel
    for (a, b, ab) in (((-.36, 1.72), (.235, 1.12), .004), ((.36, 1.72), (-.235, 1.12), .022)):
        m = 7
        ringe = []
        for i in range(m):
            x, y = a[0] + (b[0] - a[0]) * i / (m - 1), a[1] + (b[1] - a[1]) * i / (m - 1)
            y -= .03 * math.sin(math.pi * i / (m - 1))
            p, no = vorn(x, y, 0)
            quer = nrm(np.cross(no, nrm(v3((b[0] - a[0], b[1] - a[1], 0)))))
            h = ab if abs(x) < .12 else .004
            ringe.append([p + quer * .034 + no * (h - .006), p + no * (h + .030), p - quer * .034 + no * (h - .006)])
        t.loft(ringe, "chain", us=[0, .5, 1, 1], v=(0, 3.0), kappen=(0.0, 0.0))
    # Messingplatte ueber der Kreuzung, Schnalle am Guertel
    p, no = vorn(0, 1.40, .04)
    kreuz = p
    t.platte([(kreuz[0] + .062 * math.sin(a), kreuz[1] + .062 * math.cos(a), kreuz[2] + .02) for a in np.arange(6) * math.pi / 3],
             (0, 0, -.045), "brass")
    zf = max(q[2] for q in o) + .045
    t.platte([(-.055, 1.048, zf), (.055, 1.048, zf), (.055, 1.142, zf), (-.055, 1.142, zf)], (0, 0, -.03), "brass")
    return t


# --- Kopf: Haube aus Kettengewebe, darin ein eingefallenes Gesicht ---------------------------------------------------------------

HEBEN_U = (0, 0, 0, .008, .024, .004, 0, .004, .024, .008, 0, 0)
HEBEN_O = (0, 0, 0, -.008, -.016, .002, .006, .002, -.016, -.008, 0, 0)


def kopf():
    h = Teil("head", (0, 1.98, .18), "torso")
    #   y     z0   hinten  (x,z) hinten-seitl  (x,z) Seite     Rand aussen    Rand innen     Auge/Wange     Mitte
    T = [(1.885, .175, -.165, (.115, -.12), (.165, .01), (.135, .09), (.100, .125), (.055, .148), .155),
         (1.966, .196, -.160, (.112, -.12), (.156, .00), (.130, .108), (.098, .142), (.052, .166), .176),
         (1.970, .196, -.160, (.112, -.12), (.157, .00), (.131, .109), (.084, .106), (.040, .130), .142),
         (2.014, .200, -.168, (.118, -.12), (.163, .00), (.133, .113), (.090, .096), (.046, .131), .148),
         (2.046, .203, -.170, (.119, -.12), (.166, .00), (.134, .115), (.094, .094), (.050, .128), .150),
         (2.066, .205, -.172, (.120, -.12), (.168, .00), (.134, .116), (.097, .108), (.058, .146), .184),
         (2.108, .208, -.174, (.120, -.12), (.168, .00), (.134, .118), (.099, .104), (.049, .112), .148),
         (2.146, .210, -.172, (.118, -.12), (.165, .00), (.131, .118), (.096, .112), (.050, .150), .154),
         (2.166, .212, -.166, (.114, -.118), (.158, .00), (.125, .118), (.090, .118), (.048, .142), .146),
         (2.170, .212, -.165, (.113, -.118), (.157, .00), (.123, .124), (.092, .152), (.050, .172), .180),
         (2.226, .212, -.135, (.090, -.10), (.122, .00), (.097, .080), (.072, .108), (.038, .125), .130),
         (2.258, .212, -.075, (.050, -.06), (.066, .00), (.052, .040), (.040, .054), (.020, .064), .068)]
    ringe = []
    for y, z0, b, bs, se, ra, ri, au, vo in T:
        halb = [bs, se, ra, ri, au]
        r = [(0, y, z0 + b)] + [(x, y, z0 + z) for x, z in halb] + [(0, y, z0 + vo)] + [(-x, y, z0 + z) for x, z in reversed(halb)]
        if 1.96 < y < 1.98:                             # Oeffnung als Oval: unten seitlich hoeher, oben seitlich tiefer
            r = [(a, q + HEBEN_U[k], c) for k, (a, q, c) in enumerate(r)]
        if 2.16 < y < 2.18:
            r = [(a, q + HEBEN_O[k], c) for k, (a, q, c) in enumerate(r)]
        ringe.append(r)

    def insel(i, k):
        if 2 <= i <= 7 and 4 <= k <= 7:
            return ("face", lambda p: (.5 + p[0] / .20, (p[1] - 1.962) / .212))
        return "hood"
    h.loft(ringe, insel, kappen=(0.0, .35), us=[0, .10, .21, .31, .36, .43, .5, .57, .64, .69, .79, .90, 1])
    e = Teil("eyes", (0, 1.98, .18), "head")
    ax, ay, az = -.049, 2.107, .208 + .131
    e.platte([(ax + .031 * math.sin(a + math.pi / 8), ay + .021 * math.cos(a + math.pi / 8), az + .10 * (.049 - abs(ax + .031 * math.sin(a + math.pi / 8))))
              for a in np.arange(8) * math.pi / 4], (0, 0, -.02), "eye")
    return h, e


# --- Huefte: kurzer Schoss des Steppwamses, zwei Wappenstreifen, drei Grabmarken --------------------------------------------------

def schoss():
    t = Teil("tabard", (0, 1.08, .20), "torso")
    sp = []
    for k in range(NT):
        def p(y, hw, b, f):
            return ring((0, y, -.01), X, Z, hw, b, f, NT, .85)[k]
        saum = .80 + (.05, -.03, .02, -.045, .03, -.02, .05, .02, .035, -.05, .04, -.035, .02, -.04)[k]
        sp.append([p(1.02, .30, .22, .22), p(1.115, .315, .245, .25), p(.985, .435, .290, .29), p(saum, .472, .305, .312)])
    t.ring_profil(sp, "skirt", (0, 1, .55, 0, 0))
    for (x, hw, ys, zs, insel) in ((-.155, .080, (1.085, .96, .80, .64, .53), (.272, .312, .336, .345, .335), "strip_a"),
                                   (.120, .058, (1.085, .96, .80, .68, .60), (.272, .312, .336, .342, .338), "strip_b")):
        ringe = [[(x - hw, y, z - .012), (x, y, z + .016), (x + hw, y + (.045 if i == 4 else 0), z - .012), (x, y, z - .022)]
                 for i, (y, z) in enumerate(zip(reversed(ys), reversed(zs)))]
        t.loft(ringe, insel, us=[0, .5, 1, .5, 0], kappen=(0.0, 0.0))
    baum = BVHTree.FromPolygons([tuple(p) for p in t.P], [f[0] for f in t.F])
    for x, y in ((-.285, .945), (-.335, .915), (-.385, .950)):
        o, n, *_ = baum.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))
        n = v3(n if n.z > 0 else -n)
        c = v3(o) + n * .016
        n = nrm(v3((n[0], 0, n[2])))
        q = np.cross(v3(Y), n)
        t.platte([c - q * .026 + v3(Y) * .06, c - q * .026 - v3(Y) * .045, c + q * .026 - v3(Y) * .045, c + q * .026 + v3(Y) * .06],
                 -n * .02, "tag", uv=[(0, 1), (0, 0), (1, 0), (1, 1)])
    return t


def schoss_innen_weiten(ob):
    """Die inneren oberen Ecken des Schoss-Reifs (je Spalte die erste von vier) seitlich nach aussen. Erst nach dem Backen,
    damit Textur und Schattierung die der abgenommenen Probe bleiben."""
    for k in range(NT):
        ob.data.vertices[4 * k].co.x *= 1.2


# --- Glieder ---------------------------------------------------------------------------------------------------------------------

def rahmen(a, b, vorn):
    d = nrm(v3(b) - v3(a))
    uz = v3(vorn) - d * np.dot(v3(vorn), d)
    uz = nrm(uz)
    return d, np.cross(uz, d) * -1, uz


def glied(t, a, b, reihen, n, insel, vorn=Z, kappen=(.2, .2), us=None, v=(1.0, 0.0), form=None):
    """reihen: (t entlang, halbe Breite, hinten, vorn, seitlicher Versatz, Versatz vorn)."""
    d, ux, uz = rahmen(a, b, vorn)
    ux = ux if ux[0] > 0 else -ux
    L = np.linalg.norm(v3(b) - v3(a))
    R = [ring(v3(a) + d * L * s + ux * sx + uz * sz, ux, uz, hw, hi, vo, n, .95) for s, hw, hi, vo, sx, sz in reihen]
    if form:
        R = [[form(p, i, k) for k, p in enumerate(r)] for i, r in enumerate(R)]
    t.loft(R, insel, kappen=kappen, us=us, v=v)


def arm(s):
    seite = "l" if s < 0 else "r"
    o = Teil(f"upper_arm_{seite}", SH[s], "torso")
    glied(o, SH[s], EL[s], [(-.36, .085, .10, .10, -s * .075, 0), (-.17, .165, .165, .165, -s * .018, 0), (.10, .195, .185, .185, s * .012, 0),
                            (.36, .165, .165, .17, s * .008, .008), (.66, .135, .135, .145, 0, .012), (.95, .122, .13, .12, 0, 0),
                            (1.12, .085, .09, .085, 0, 0)], 8, f"upper_{seite}", kappen=(.2, .1))
    if s < 0:                                           # Schulterschutz: Kappe und zwei Lamellen
        cx, cy, cz = -.60, 0, .10
        prof = [(1.945, .07), (1.905, .175), (1.82, .245), (1.735, .262), (1.728, .232), (1.655, .252), (1.648, .220), (1.575, .238), (1.572, .14)]
        o.loft([ring((cx - .10 * (1.945 - y), y, cz), X, Z, r, r * .98, r * .98, 8, 1.0) for y, r in prof], "pauldron", kappen=(.3, 0.0), v=(1, 0))
    f = Teil(f"forearm_{seite}", EL[s], o.name)
    glied(f, EL[s], WR[s], [(-.24, .085, .08, .08, 0, 0), (-.02, .125, .122, .125, 0, 0), (.28, .138, .125, .135, s * .01, 0),
                            (.55, .112, .105, .11, 0, 0), (.58, .134, .127, .132, 0, 0), (.96, .110, .100, .104, 0, 0), (1.06, .118, .108, .112, 0, 0)],
          8, f"fore_{seite}", vorn=Y, kappen=(.2, -.5))
    return o, f


def finger(t, punkte, aussen, breite, dicke, insel="finger"):
    """Finger als vierseitiger Schlauch: breite Rueckenflaeche, Knoechel dicker als die Glieder, Kuppe spitz zulaufend."""
    P = [v3(p) for p in punkte]
    R = []
    for i, p in enumerate(P):
        d = nrm(P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)])
        a = v3(aussen[i]) - d * np.dot(v3(aussen[i]), d)
        a = nrm(a)
        q = np.cross(d, a)
        w = breite * (1.0, 1.0, .92, .66)[min(i, 3)]
        h = dicke * (1.05, 1.1, 1.0, .62)[min(i, 3)]
        R.append([p + q * w - a * h, p + q * w * .82 + a * h, p - q * w * .82 + a * h, p - q * w - a * h])
    t.loft(R, insel, us=[.0, .22, .78, 1.0, 1.0], kappen=(0.0, .25))


def hand_rechts():
    """Faust um den Stab: Handruecken aussen, vier Finger vorn herum bis zur Koerperseite, Daumen innen darueber."""
    h = Teil("hand_r", WR[1], "forearm_r")
    gx, gy, gz = GRIP
    w = v3(WR[1])
    pal = []
    for z, xm, hx, ym, hy in ((-.05, 0, .080, .012, .080), (.02, .006, .084, .0, .092), (.095, .026, .068, -.020, .112), (.165, .066, .034, -.022, .114)):
        c = w + v3((xm, ym, z))
        pal.append([c + v3((-hx, -hy * .75, 0)), c + v3((0, -hy, 0)), c + v3((hx, -hy * .72, 0)), c + v3((hx, hy * .72, 0)), c + v3((0, hy, 0)), c + v3((-hx, hy * .75, 0))])
    h.loft(pal, "palm_r", kappen=(.2, 0.0))
    for i, y in enumerate((.088, .030, -.030, -.086)):
        k = (1.0, 1.05, 1.0, .88)[i]
        r = .074 * k
        cy = gy + y - .008
        bahn = [(gx + r + .012, cy, gz - .025), (gx + r * .80, cy - .004, gz + r * .86), (gx - r * .62, cy - .006, gz + r * .92), (gx - r * .98, cy - .006, gz - .012)]
        finger(h, bahn, [(1, 0, .15), (.75, 0, .75), (-.6, 0, .85), (-1, 0, .1)], .0285 * k, .027 * k)
    finger(h, [(gx - .055, gy + .060, gz - .115), (gx - .092, gy + .108, gz - .055), (gx - .078, gy + .132, gz + .02), (gx - .030, gy + .125, gz + .075)],
           [(-1, .5, -.2), (-1, .6, 0), (-.7, .7, .3), (-.3, .8, .6)], .036, .032, "thumb")
    return h


def hand_links():
    """Haengt halb offen: Mittelhand, vier unterschiedlich gekruemmte Finger, Daumen an der Koerperseite."""
    h = Teil("hand_l", WR[-1], "forearm_l")
    w = v3(WR[-1])
    d = nrm(v3((0, -.62, .78)))
    n = nrm(v3((0, .78, .62)))                          # Handruecken
    q = v3(X)
    pal = []
    for s, hx, hn, ab in ((-.05, .082, .070, 0), (.02, .080, .056, .004), (.09, .102, .046, .010), (.150, .100, .038, .010)):
        c = w + d * s + n * ab
        pal.append([c - q * hx * .8 - n * hn, c - q * hx, c - q * hx * .7 + n * hn, c + q * hx * .7 + n * hn, c + q * hx, c + q * hx * .8 - n * hn])
    h.loft(pal, "palm_l", kappen=(.2, 0.0))
    for i, x in enumerate((.078, .026, -.026, -.076)):   # Zeigefinger innen
        k = (.96, 1.05, 1.0, .85)[i]
        beuge = (18, 30, 40, 50)[i]
        p = w + d * .140 + q * x + n * .012
        P, A = [p], [n]
        dd, wk = d, 0
        for L, b in ((.066, beuge), (.048, beuge * .9), (.040, beuge * .6)):
            wk += b
            r = math.radians(wk)
            dd = d * math.cos(r) - n * math.sin(r)
            P.append(P[-1] + dd * L * k)
            A.append(n * math.cos(r) + d * math.sin(r))
        finger(h, P, A, .0270 * k, .0255 * k)
    b = w + d * .03 + q * .070 - n * .010
    finger(h, [b, b + d * .055 + q * .046 - n * .012, b + d * .108 + q * .052 - n * .040, b + d * .142 + q * .036 - n * .064],
           [q + n * .4, q + n * .5, q + n * .6, q + n * .7], .034, .030, "thumb")
    return h


def bein(s):
    seite = "l" if s < 0 else "r"
    o = Teil(f"thigh_{seite}", HIP[s], "torso")
    glied(o, HIP[s], KNIE[s], [(-.16, .08, .09, .08, -s * .05, 0), (-.02, .122, .145, .140, -s * .030, 0), (.24, .146, .160, .168, -s * .016, 0), (.58, .160, .150, .168, 0, .008),
                               (.88, .135, .128, .138, 0, 0), (1.06, .110, .105, .110, 0, 0)], 8, f"thigh_{seite}", kappen=(.2, .2))
    u = Teil(f"shin_{seite}", KNIE[s], o.name)
    glied(u, KNIE[s], ANK[s], [(-.17, .095, .095, .095, 0, 0), (.02, .130, .125, .136, 0, 0), (.24, .124, .140, .112, s * .004, -.008), (.40, .122, .132, .106, 0, -.008),
                               (.42, .150, .156, .134, 0, -.006), (.52, .142, .148, .126, 0, -.004), (.80, .105, .108, .100, 0, 0), (1.05, .098, .100, .100, 0, 0)],
          8, f"shin_{seite}", kappen=(.2, 0.0))
    if s > 0:                                           # Knieblech rechts
        k = v3(KNIE[1])
        P = [k + v3((x, y, z)) for x, y, z in ((0, .105, .105), (.085, .045, .105), (.075, -.055, .105), (0, -.105, .100), (-.075, -.055, .105), (-.085, .045, .105))]
        mitte, hint = k + v3((0, .008, .172)), k + v3((0, 0, .04))
        idx = u.ecken(P + [mitte, hint])
        uvs = [(.5, 1), (1, .7), (.95, .2), (.5, 0), (.05, .2), (0, .7)]
        for j in range(6):
            j2 = (j + 1) % 6
            u.flaeche((idx[j], idx[j2], idx[6]), (uvs[j], uvs[j2], (.5, .5)), "knee")
            u.flaeche((idx[j2], idx[j], idx[7]), (uvs[j2], uvs[j], uvs[j]), "knee")
    f = Teil(f"foot_{seite}", ANK[s], u.name)
    ax = ANK[s][0]
    ringe = []
    #      z     Sohle-Halbbreite  Breite oben  Hoehe  Absatz  Versatz nach aussen
    for z, so, hw, ho, ab, dx in ((-.150, .058, .050, .100, 0, 0), (-.110, .078, .092, .165, 0, 0), (.000, .078, .098, .175, 0, 0), (.035, .078, .094, .155, .022, 0),
                                  (.120, .092, .094, .118, .008, .006), (.225, .094, .086, .088, .0, .008), (.300, .062, .052, .056, .012, .002)):
        cx, y0 = ax + s * dx, SOHLE + ab
        y0 = SOHLE if ab == .012 or ab == .008 else y0
        ringe.append([(cx - so, y0, z), (cx + so, y0, z), (cx + so * 1.06, y0 + .034, z), (cx + hw, SOHLE + ho * .62, z), (cx + hw * .45, SOHLE + ho, z),
                      (cx - hw * .45, SOHLE + ho, z), (cx - hw, SOHLE + ho * .62, z), (cx - so * 1.06, y0 + .034, z)])
    f.loft(ringe, "foot", us=[0, .16, .24, .40, .54, .70, .84, .92, 1.0], kappen=(0.0, .3))
    return o, u, f


# --- Stab und Laterne: Lage und Umriss unveraendert ------------------------------------------------------------------------------

def stab():
    p = Teil("pole", GRIP, "hand_r")
    x, _, z = GRIP
    p.loft([ring((x, y, z), X, Z, r, r, r, 6) for y, r in ((.03, .030), (.05, .045), (.135, .045), (.14, .041), (1.90, .046))], "pole", kappen=(0.0, 0.0))
    return p


def laterne():
    l = Teil("lantern", HAKEN, "pole")
    x, _, z = HAKEN
    y0 = 1.90
    prof = [(0, .07), (.03, .12), (.06, .115), (.075, .128), (.14, .150), (.27, .150), (.345, .126), (.36, .165), (.43, .085), (.47, .045), (.56, .045)]
    prof[-1] = (.56, .040)
    l.loft([ring((x, y0 + y, z), X, Z, r, r, r, 6, versatz=.5) for y, r in prof], "lantern", kappen=(0.0, 0.0))
    return l


def alle_teile():
    kopf_, augen = kopf()
    teile = [torso(), kopf_, augen, schoss()]
    for s in (-1, 1):
        o, f = arm(s)
        teile += [o, f, hand_links() if s < 0 else hand_rechts()]
        teile += list(bein(s))
    return teile + [stab(), laterne()]


# --- Schattierung ----------------------------------------------------------------------------------------------------------------

def verdeckung(L, objs):
    """Je Texel: Anteil verdeckter Richtungen (0 frei .. 1 zu) bis 0,28 m, ohne Stab, Laterne und Haende als Schattengeber."""
    V, F = [], []
    for ob in objs:
        if ob.name in ("pole", "lantern", "hand_l", "hand_r", "eyes"):
            continue
        n0 = len(V)
        V += [ob.matrix_world @ v.co for v in ob.data.vertices]
        F += [tuple(n0 + i for i in p.vertices) for p in ob.data.polygons]
    baum = BVHTree.FromPolygons(V, F)
    rng = np.random.default_rng(3)
    n = 72
    i = np.arange(n) + .5
    r, th = np.sqrt(i / n), math.pi * (1 + 5 ** .5) * i
    lokal = np.stack([r * np.cos(th), r * np.sin(th), np.sqrt(1 - i / n)], 1)
    ao = np.zeros((RES, RES))
    weit = .28
    for y, x in zip(*np.nonzero(L["obj"] >= 0)):
        N, P = L["N"][y, x], L["P"][y, x]
        h = v3((1, 0, 0)) if abs(N[0]) < .8 else v3((0, 1, 0))
        a = nrm(np.cross(N, h))
        b = np.cross(N, a)
        w = rng.random() * 6.28
        a, b = a * math.cos(w) + b * math.sin(w), b * math.cos(w) - a * math.sin(w)
        o = Vector(P + N * .006)
        s = 0.0
        for q in lokal:
            tr = baum.ray_cast(o, Vector(a * q[0] + b * q[1] + N * q[2]), weit)
            if tr[0] is not None:
                s += 1 - tr[3] / weit
        ao[y, x] = s / n
    return ao


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    aus = os.path.abspath(args[0] if args else os.path.join(WURZEL, "assets", "models"))
    archiv = os.path.abspath(args[0] if args else os.path.join(WURZEL, "design", "archiv", "modelle", "gruftwaechter-vor-1802"))
    os.makedirs(aus, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sammlung = bpy.data.collections.new("Waechter")
    bpy.context.scene.collection.children.link(sammlung)
    objs = [t.bauen(sammlung) for t in alle_teile()]
    bpy.context.view_layer.update()
    L = tb.backen(objs, RES)
    ao = verdeckung(L, objs)
    ruhe = malen.atlas(L, ao, INSEL)
    im = tb.bild_speichern(ruhe, os.path.join(aus, "warden_r6.png"), "warden_r6")
    im.pack()
    mat = psx.export_material("warden_r6", im)
    for o in objs:
        o.data.materials.append(mat)
    schoss_innen_weiten(next(o for o in objs if o.name == "tabard"))
    psx.export_glb(objs, os.path.join(archiv, "warden_r6.glb"))
    print("SUMME", sum(len(o.data.polygons) for o in objs), {o.name: len(o.data.polygons) for o in objs})


if __name__ == "__main__":
    main()
