"""Bausteine fuer Props (Issue #1399): Koerper bauen, Atlas mit fester Texeldichte packen, Textur im Raum malen,
Schattierung je Texel backen, als .glb mit einem Knoten je Gruppe ausgeben. Blender noetig (bpy), NumPy aus Blender.

Koordinaten wie im Spiel: x seitlich, y oben, z vorn, Meter. Blender-Achsen erst beim Bauen (psx.G).

Ablauf je Stueck:
    netz = Netz()
    netz.quader(...), netz.drehkoerper(...), netz.rohr(...), ...      Jeder Aufruf ergibt einen geschlossenen Koerper.
    bauen(netz, "name", palette, maler, ordner)                        -> .glb, .png, Kennzahlen

Jede Flaeche liegt in einem Feld (Chart) mit Koordinaten in Metern. Ein Feld wird mit ppm Pixeln je Meter in den Atlas
gelegt (ganze Pixel, Naht an Pixelgrenzen), darum sitzen Fugen und Maserung gerade im Texelraster. Verdeckte Flaechen
bekommen ein gemeinsames 2x2-Feld in einer Farbe ("flach").
Gemalt wird je Texel mit Ort, Normale und Feld-Koordinaten; danach Licht von oben, Verdeckung (AO), Schlagschatten und
Schmutz am Boden in Stufen der Reihe (Art Bible, Regel 33). Kein Dithering, keine Zwischenfarben.
"""
import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import psx
import textur_bausteine as TB

LICHT = Vector((0.25, 1.0, 0.35)).normalized()
ATLAS_GROESSEN = ((64, 64), (128, 64), (128, 128), (256, 128), (256, 256))


def lage(x=0.0, y=0.0, z=0.0, gier=0.0, nick=0.0, roll=0.0):
    """Verschiebung und Drehung (Grad): gier um y (oben), nick um x, roll um z. Reihenfolge: roll, nick, gier."""
    return (Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(gier), 4, "Y")
            @ Matrix.Rotation(math.radians(nick), 4, "X") @ Matrix.Rotation(math.radians(roll), 4, "Z"))


def flach(reihe, stufe):
    """Feld fuer eine verdeckte oder einfarbige Flaeche."""
    return ("flach", reihe, stufe)


class Netz:
    def __init__(self):
        self.flaechen = []
        self.koerper = 0
        self.knoten = "body"
        self.drehpunkte = {}

    # ------------------------------------------------------------------------------------------------------------ Grundlage
    def gruppe(self, name, drehpunkt=(0.0, 0.0, 0.0)):
        """Alles danach gehoert zum Knoten `name` (ein Netz, ein Material in der .glb)."""
        self.knoten = name
        self.drehpunkte[name] = Vector(drehpunkt)

    def neu(self):
        self.koerper += 1
        return self.koerper

    def flaeche(self, koerper, pts, tag, feld, uv=None, daten=0, glatt=False):
        if not isinstance(feld, tuple):
            feld = ("feld", feld)
        if uv is None:
            uv = [(0.0, 0.0)] * len(pts)
        self.flaechen.append({"k": koerper, "node": self.knoten, "pts": [Vector(p) for p in pts], "tag": tag,
                              "feld": feld, "uv": [tuple(map(float, q)) for q in uv], "daten": daten, "glatt": glatt})

    # -------------------------------------------------------------------------------------------------------------- Koerper
    def quader(self, groesse, m, tag, feld, maser="x", daten=0, verdeckt=(), ersatz=("Altholz", 2), teilfeld=True):
        """Quader groesse (dx, dy, dz) um den Ursprung, Lage m. maser: Achse der Maserung (u). verdeckt: Seiten aus
        {"+x","-x","+y","-y","+z","-z"}, die nie zu sehen sind (kein Platz im Atlas)."""
        k = self.neu()
        h = [g / 2 for g in groesse]
        ai = "xyz".index(maser)
        for n in range(3):
            for s in (-1, 1):
                name = ("+" if s > 0 else "-") + "xyz"[n]
                a, b = [i for i in range(3) if i != n]
                if b == ai:
                    a, b = b, a
                ecken = []
                for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    p = [0.0] * 3
                    p[n], p[a], p[b] = s * h[n], sa * h[a], sb * h[b]
                    ecken.append(p)
                uv = [(e[a] + h[a], e[b] + h[b]) for e in ecken]
                pts = [m @ Vector(e) for e in ecken]
                f = flach(*ersatz) if name in verdeckt else ("feld", "%s%d%s" % (feld, 0, name) if teilfeld else feld)
                self.flaeche(k, pts, tag, f, uv, daten)

    def prisma(self, umriss, dicke, m, tag, feld, daten=0, seiten=("Altholz", 3), rueck=("Altholz", 2)):
        """Umriss [(x, y)] in der xy-Ebene, Dicke entlang z (mittig)."""
        k = self.neu()
        h = dicke / 2
        vorn = [m @ Vector((x, y, h)) for x, y in umriss]
        hinten = [m @ Vector((x, y, -h)) for x, y in umriss]
        uv = [(x, y) for x, y in umriss]
        self.flaeche(k, vorn, tag, feld + "v", uv, daten)
        self.flaeche(k, hinten[::-1], tag, feld + "h" if rueck is None else flach(*rueck), uv[::-1], daten)
        n = len(umriss)
        for i in range(n):
            j = (i + 1) % n
            self.flaeche(k, [vorn[j], vorn[i], hinten[i], hinten[j]], tag, flach(*seiten), None, daten)

    def drehkoerper(self, profil, seg, m, tag, feld, rmod=None, daten=0, glatt=False, start=-90.0, r_ref=None,
                    innen_ab=None, innen_feld=None):
        """Profil [(r, y)] von unten nach oben um die y-Achse; r = 0 am Anfang/Ende schliesst mit Spitze.
        rmod(i, seg) -> Faktor auf r (Rippen). Feld: abgewickelt (u = Winkel x r_ref, v = Bogenlaenge).
        start: Winkel (Grad) der Naht; -90 = hinten. innen_ab: ab diesem Profilpunkt eigenes Feld innen_feld."""
        k = self.neu()
        r_ref = r_ref or max(r for r, _ in profil)
        s = [0.0]
        for (r0, y0), (r1, y1) in zip(profil, profil[1:]):
            s.append(s[-1] + math.hypot(r1 - r0, y1 - y0))
        da = 2 * math.pi / seg

        def punkt(i, j):
            r, y = profil[j]
            a = math.radians(start) + i * da
            f = rmod(i % seg, seg) if rmod and r > 0 else 1.0
            return m @ Vector((r * f * math.cos(a), y, r * f * math.sin(a)))

        for j in range(len(profil) - 1):
            r0, r1 = profil[j][0], profil[j + 1][0]
            fd = innen_feld if (innen_ab is not None and j >= innen_ab) else feld
            for i in range(seg):
                u0, u1, um = i * da * r_ref, (i + 1) * da * r_ref, (i + 0.5) * da * r_ref
                if r0 <= 0:
                    pts = [punkt(i, 0), punkt(i + 1, j + 1), punkt(i, j + 1)]
                    uv = [(um, s[j]), (u1, s[j + 1]), (u0, s[j + 1])]
                elif r1 <= 0:
                    pts = [punkt(i, j), punkt(i + 1, j), punkt(i, j + 1)]
                    uv = [(u0, s[j]), (u1, s[j]), (um, s[j + 1])]
                else:
                    pts = [punkt(i, j), punkt(i + 1, j), punkt(i + 1, j + 1), punkt(i, j + 1)]
                    uv = [(u0, s[j]), (u1, s[j]), (u1, s[j + 1]), (u0, s[j + 1])]
                self.flaeche(k, pts, tag, fd, uv, daten, glatt)
        return k

    def scheibe(self, r, y0, y1, seg, m, tag, feld, start=-90.0, unten=("Altholz", 1), rand=("Altholz", 2), daten=0):
        """Flache Scheibe (Vieleck-Prisma) mit ebener Oberseite in Draufsicht."""
        k = self.neu()
        da = 2 * math.pi / seg
        ring = [(r * math.cos(math.radians(start) + i * da), r * math.sin(math.radians(start) + i * da)) for i in range(seg)]
        oben = [m @ Vector((x, y1, z)) for x, z in ring]
        unt = [m @ Vector((x, y0, z)) for x, z in ring]
        self.flaeche(k, oben, tag, feld, [(x + r, z + r) for x, z in ring], daten)
        self.flaeche(k, unt, tag, flach(*unten), None, daten)
        for i in range(seg):
            j = (i + 1) % seg
            self.flaeche(k, [unt[i], unt[j], oben[j], oben[i]], tag, flach(*rand), None, daten)

    def ring(self, querschnitt, seg, m, tag, feld, start=-90.0, r_ref=None, spiegeln=True, daten=0):
        """Geschlossener Ring: querschnitt [(r, y)] (Vieleck) um die y-Achse. spiegeln: beide Haelften teilen ein Feld."""
        k = self.neu()
        da = 2 * math.pi / seg
        r_ref = r_ref or max(r for r, _ in querschnitt)
        n = len(querschnitt)
        s = [0.0]
        for q in range(n):
            (r0, y0), (r1, y1) = querschnitt[q], querschnitt[(q + 1) % n]
            s.append(s[-1] + max(math.hypot(r1 - r0, y1 - y0), 0.016))

        def punkt(i, q):
            r, y = querschnitt[q % n]
            a = math.radians(start) + i * da
            return m @ Vector((r * math.cos(a), y, r * math.sin(a)))

        def u(i):
            if spiegeln:
                t = i * da
                return (math.pi - abs(t - math.pi)) * r_ref
            return i * da * r_ref

        for i in range(seg):
            for q in range(n):
                self.flaeche(k, [punkt(i, q), punkt(i + 1, q), punkt(i + 1, q + 1), punkt(i, q + 1)], tag, feld,
                             [(u(i), s[q]), (u(i + 1), s[q]), (u(i + 1), s[q + 1]), (u(i), s[q + 1])], daten)

    def rohr(self, punkte, radien, seg, tag, feld, daten=0, m=None, glatt=False):
        """Rohr entlang der Punkte (beide Enden zu). radien: Zahl oder Liste je Punkt."""
        k = self.neu()
        P = [m @ Vector(p) if m else Vector(p) for p in punkte]
        R = [radien] * len(P) if isinstance(radien, (int, float)) else list(radien)
        ref = Vector((0, 1, 0))
        ringe, s = [], [0.0]
        u_vec = None
        for i, p in enumerate(P):
            t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
            if u_vec is None:
                u_vec = t.orthogonal().normalized() if abs(t.dot(ref)) > 0.95 else t.cross(ref).normalized()
            u_vec = (u_vec - t * u_vec.dot(t)).normalized()
            w = t.cross(u_vec)
            ringe.append([p + (u_vec * math.cos(2 * math.pi * j / seg) + w * math.sin(2 * math.pi * j / seg)) * R[i]
                          for j in range(seg)])
            if i:
                s.append(s[-1] + (p - P[i - 1]).length)
        umf = 2 * math.pi * max(R)
        for i in range(len(P) - 1):
            for j in range(seg):
                v0, v1 = umf * j / seg, umf * (j + 1) / seg
                self.flaeche(k, [ringe[i][j], ringe[i][(j + 1) % seg], ringe[i + 1][(j + 1) % seg], ringe[i + 1][j]], tag,
                             feld, [(s[i], v0), (s[i], v1), (s[i + 1], v1), (s[i + 1], v0)], daten, glatt)
        for i, umkehr in ((0, True), (len(P) - 1, False)):
            ende = ringe[i][::-1] if umkehr else ringe[i]
            self.flaeche(k, ende, tag, feld, [(s[i], umf / 2)] * seg, daten, glatt)

    def daube(self, a0, a1, ringe, dicke, m, tag, feld_aussen, feld_innen, feld_stirn, r_ref, daten=0,
              seite=("Altholz", 1)):
        """Eine Daube zwischen den Winkeln a0..a1 (Grad) mit Aussenradius je Hoehe: ringe [(y, r)]."""
        k = self.neu()
        aa = [math.radians(a0 - 0.25), math.radians(a1 + 0.25)]

        def p(a, r, y):
            return m @ Vector((r * math.cos(a), y, r * math.sin(a)))

        u = [math.radians(a0 + 90) * r_ref, math.radians(a1 + 90) * r_ref]
        for (y0, r0), (y1, r1) in zip(ringe, ringe[1:]):
            self.flaeche(k, [p(aa[0], r0, y0), p(aa[1], r0, y0), p(aa[1], r1, y1), p(aa[0], r1, y1)], tag, feld_aussen,
                         [(u[0], y0), (u[1], y0), (u[1], y1), (u[0], y1)], daten)
            self.flaeche(k, [p(aa[1], r0 - dicke, y0), p(aa[0], r0 - dicke, y0), p(aa[0], r1 - dicke, y1),
                             p(aa[1], r1 - dicke, y1)], tag, feld_innen,
                         [(u[1], y0), (u[0], y0), (u[0], y1), (u[1], y1)], daten)
            for a in aa:
                self.flaeche(k, [p(a, r0, y0), p(a, r1, y1), p(a, r1 - dicke, y1), p(a, r0 - dicke, y0)], tag,
                             flach(*seite), None, daten)
        for y, r in (ringe[0], ringe[-1]):
            self.flaeche(k, [p(aa[0], r, y), p(aa[1], r, y), p(aa[1], r - dicke, y), p(aa[0], r - dicke, y)], tag,
                         feld_stirn, [(u[0], dicke), (u[1], dicke), (u[1], 0.0), (u[0], 0.0)], daten)

    # --------------------------------------------------------------------------------- Schlanke Koerper (Issue #1443)
    # Gleicher Umriss, weniger Dreiecke, trotzdem rundum geschlossen (Art Bible, Regel 21): gespart wird nur innen.
    def band(self, unten, oben, tag, feld, innen, uv, daten=0, rundum=False):
        """Blechband aus zwei Punktreihen (Reif): 4 Dreiecke je Feld statt 6 bis 12. Die Innenhaut spannt sich je ueber
        zwei Felder, so hat das Band Dicke und jede Kante genau zwei Flaechen. uv(j, 0|1): Feld-Koordinaten.
        innen: Farbe der Innenhaut."""
        k = self.neu()
        n = len(unten)
        U, O = [Vector(p) for p in unten], [Vector(p) for p in oben]
        felder = n if rundum else n - 1
        for i in range(felder):
            j = (i + 1) % n
            self.flaeche(k, [U[i], U[j], O[j]], tag, feld, [uv(i, 0), uv(i + 1, 0), uv(i + 1, 1)], daten)
            self.flaeche(k, [U[i], O[j], O[i]], tag, feld, [uv(i, 0), uv(i + 1, 1), uv(i, 1)], daten)
        for i in range(n if rundum else n - 2):
            a, b = (i + 1) % n, (i + 2) % n
            self.flaeche(k, [O[i], U[b], U[a]], tag, innen, None, daten)
            self.flaeche(k, [O[i], O[a], U[b]], tag, innen, None, daten)
        if not rundum:
            self.flaeche(k, [O[0], U[1], U[0]], tag, innen, None, daten)
            self.flaeche(k, [O[n - 2], O[n - 1], U[n - 1]], tag, innen, None, daten)

    def daube_schlank(self, a0, a1, ringe, dicke, m, tag, feld_aussen, daten=0, r_ref=0.345, stirn=("Altholz", 4),
                      seite=("Altholz", 1)):
        """Daube wie daube(), aussen und oben gleich, innen eine einzige gerade Flaeche: 18 statt 28 Dreiecke."""
        k = self.neu()
        aa = [math.radians(a0 - 0.25), math.radians(a1 + 0.25)]

        def p(a, r, y):
            return m @ Vector((r * math.cos(a), y, r * math.sin(a)))

        u = [math.radians(a0 + 90) * r_ref, math.radians(a1 + 90) * r_ref]
        aussen = [[p(a, r, y) for y, r in ringe] for a in aa]
        oben = [p(a, ringe[-1][1] - dicke, ringe[-1][0]) for a in aa]
        fuss = p((aa[0] + aa[1]) / 2, ringe[0][1] - dicke, ringe[0][0])
        for i in range(len(ringe) - 1):
            y0, y1 = ringe[i][0], ringe[i + 1][0]
            self.flaeche(k, [aussen[0][i], aussen[1][i], aussen[1][i + 1], aussen[0][i + 1]], tag, feld_aussen,
                         [(u[0], y0), (u[1], y0), (u[1], y1), (u[0], y1)], daten)
        self.flaeche(k, [aussen[0][-1], aussen[1][-1], oben[1], oben[0]], tag, flach(*stirn), None, daten)
        self.flaeche(k, [oben[0], oben[1], fuss], tag, flach(*seite), None, daten)
        self.flaeche(k, [aussen[1][0], aussen[0][0], fuss], tag, flach(*seite), None, daten)
        for q in (0, 1):
            self.flaeche(k, aussen[q] + [oben[q]], tag, flach(*seite), None, daten)
            self.flaeche(k, [aussen[q][0], oben[q], fuss], tag, flach(*seite), None, daten)


# ================================================================================================================ Blender
def netz_objekte(netz, sammlung):
    """Ein Objekt je Knoten; Ecken je Koerper zusammengelegt, Normalen nach aussen. Liefert (Objekte, Normalen je Flaeche)."""
    knoten = []
    for f in netz.flaechen:
        if f["node"] not in knoten:
            knoten.append(f["node"])
    normalen = [None] * len(netz.flaechen)
    objs = []
    for name in knoten:
        dp = netz.drehpunkte.get(name, Vector((0, 0, 0)))
        bm = bmesh.new()
        fid = bm.faces.layers.int.new("fid")
        ecken = {}
        for i, f in enumerate(netz.flaechen):
            if f["node"] != name:
                continue
            vs = []
            for p in f["pts"]:
                key = (f["k"], round(p.x, 5), round(p.y, 5), round(p.z, 5))
                if key not in ecken:
                    ecken[key] = bm.verts.new(psx.G(p - dp))
                vs.append(ecken[key])
            fc = bm.faces.new(vs)
            fc[fid] = i
            fc.smooth = f["glatt"]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.normal_update()
        for fc in bm.faces:
            n = fc.normal
            normalen[fc[fid]] = Vector((n.x, n.z, -n.y))
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        ob = bpy.data.objects.new(name, me)
        ob.location = psx.G(dp)
        ob["smooth"] = True
        sammlung.objects.link(ob)
        objs.append((ob, bm))
    return objs, normalen


# ================================================================================================================ Atlas
def _felder(netz):
    felder = {}
    for i, f in enumerate(netz.flaechen):
        felder.setdefault(f["feld"], []).append(i)
    info = {}
    for key, ids in felder.items():
        if key[0] == "flach":
            info[key] = None
            continue
        U = [q for i in ids for q in netz.flaechen[i]["uv"]]
        u0, v0 = min(q[0] for q in U), min(q[1] for q in U)
        info[key] = (u0, v0, max(q[0] for q in U) - u0, max(q[1] for q in U) - v0)
    return felder, info


def _packen(info, ppm, W, H, rand=1):
    boxen = []
    for key, b in info.items():
        if b is None:
            boxen.append((2, 2, key, False))
        else:
            w, h = max(1, int(round(b[2] * ppm))), max(1, int(round(b[3] * ppm)))
            rot = h > w
            boxen.append((max(w, h), min(w, h), key, rot))
    boxen.sort(key=lambda b: (-b[1], -b[0], str(b[2])))
    # Regale mit Luecken: jedes Feld kommt ins erste Regal, in das es passt
    regale, y, lage_ = [], 0, {}
    for w, h, key, rot in boxen:
        if w + rand > W:
            return None
        for r in regale:
            if h <= r[1] and r[2] + w + rand <= W:
                lage_[key] = (r[2], r[0], w, h, rot)
                r[2] += w + rand
                break
        else:
            if y + h > H:
                return None
            regale.append([y, h, w + rand])
            lage_[key] = (0, y, w, h, rot)
            y += h + rand
    return lage_


def atlas_legen(netz, ppm=64.0, min_ppm=62.0):
    felder, info = _felder(netz)
    for W, H in ATLAS_GROESSEN:
        p = ppm
        while p >= min_ppm:
            l = _packen(info, p, W, H)
            if l:
                return felder, info, l, W, H, p
            p *= 0.97
    W, H = ATLAS_GROESSEN[-1]
    p = min_ppm
    while p > 16:
        l = _packen(info, p, W, H)
        if l:
            return felder, info, l, W, H, p
        p *= 0.97
    raise RuntimeError("Atlas passt nicht")


class Texel:
    """Alle belegten Texel eines Tags. Maler schreiben mit setzen(maske, reihe, stufe)."""

    def __init__(self, ids, daten):
        for k, v in daten.items():
            setattr(self, k, v[ids])
        self.n = len(self.x)
        self.reihe = np.full(self.n, "", dtype=object)
        self.stufe = np.zeros(self.n)

    def setzen(self, maske, reihe, stufe):
        if maske is None:
            maske = np.ones(self.n, bool)
        self.reihe[maske] = reihe
        self.stufe[maske] = stufe[maske] if np.ndim(stufe) else stufe

    def dazu(self, maske, delta):
        self.stufe[maske] += delta[maske] if np.ndim(delta) else delta

    def rauschen(self, frequenz, seed=0, streck=(1.0, 1.0, 1.0)):
        """Wertrauschen -1..1 im Raum; streck dehnt je Achse."""
        P = np.stack([self.x, self.y, self.z], 1) / np.asarray(streck, float)
        return TB.rauschen3(P + 7.3, frequenz, seed)

    def maserung(self, laengs=2.5, quer=20.0, seed=0):
        """Streifen entlang u (Feld-Koordinaten), je Brett (daten) anders."""
        P = np.stack([self.u * laengs, self.v * quer, self.daten * 3.7], 1)
        return TB.rauschen3(P + 11.1, 1.0, seed)


def _raster(netz, felder, info, lage_, W, H, normalen):
    n = W * H
    d = {k: np.zeros(n) for k in ("x", "y", "z", "nx", "ny", "nz", "u", "v", "u0", "u1", "v0", "v1", "daten",
                                  "mx", "my", "mz")}                  # m*: Ort, an dem gemalt wird (siehe "mal")
    tag = np.full(n, "", dtype=object)
    fest = {}
    belegt = np.zeros(n, bool)
    uvpx = {}
    for key, ids in felder.items():
        x0, y0, w, h, rot = lage_[key]
        if key[0] == "flach":
            for i in ids:
                uvpx[i] = [(x0 + 1.0, y0 + 1.0)] * len(netz.flaechen[i]["pts"])
            for dy in range(2):
                for dx in range(2):
                    fest[(y0 + dy) * W + x0 + dx] = (key[1], key[2])
            continue
        u0, v0, du, dv = info[key]
        sx, sy = (h, w) if rot else (w, h)
        for i in ids:
            f = netz.flaechen[i]
            q = []
            for u, v in f["uv"]:
                a = (u - u0) / du * sx if du > 1e-9 else 0.5 * sx
                b = (v - v0) / dv * sy if dv > 1e-9 else 0.5 * sy
                q.append((x0 + (b if rot else a), y0 + (a if rot else b)))
            uvpx[i] = q
            fu = [c[0] for c in f["uv"]]
            fv = [c[1] for c in f["uv"]]
            nrm = normalen[i]
            gesetzt = 0
            for t in range(1, len(q) - 1):
                idx = (0, t, t + 1)
                A = np.array([q[k] for k in idx])
                den = (A[1, 1] - A[2, 1]) * (A[0, 0] - A[2, 0]) + (A[2, 0] - A[1, 0]) * (A[0, 1] - A[2, 1])
                if abs(den) < 1e-9:
                    continue
                X0, X1 = int(max(0, math.floor(A[:, 0].min()))), int(min(W - 1, math.ceil(A[:, 0].max())))
                Y0, Y1 = int(max(0, math.floor(A[:, 1].min()))), int(min(H - 1, math.ceil(A[:, 1].max())))
                X, Y = np.meshgrid(np.arange(X0, X1 + 1), np.arange(Y0, Y1 + 1))
                cx, cy = X + 0.5, Y + 0.5
                w0 = ((A[1, 1] - A[2, 1]) * (cx - A[2, 0]) + (A[2, 0] - A[1, 0]) * (cy - A[2, 1])) / den
                w1 = ((A[2, 1] - A[0, 1]) * (cx - A[2, 0]) + (A[0, 0] - A[2, 0]) * (cy - A[2, 1])) / den
                w2 = 1 - w0 - w1
                m = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4)
                if not m.any():
                    continue
                Wb = np.stack([w0[m], w1[m], w2[m]], 1)
                j = Y[m] * W + X[m]
                P = Wb @ np.array([tuple(f["pts"][k]) for k in idx])
                uvw = Wb @ np.array([f["uv"][k] for k in idx])
                for c, col in zip("xyz", P.T):
                    d[c][j] = col
                M = Wb @ np.array([tuple(f.get("mal", f["pts"])[k]) for k in idx])
                for c, col in zip("xyz", M.T):
                    d["m" + c][j] = col
                d["u"][j], d["v"][j] = uvw[:, 0], uvw[:, 1]
                d["nx"][j], d["ny"][j], d["nz"][j] = nrm
                d["u0"][j], d["u1"][j], d["v0"][j], d["v1"][j] = min(fu), max(fu), min(fv), max(fv)
                if "v_teile" in f:                      # gemalte Teilung (Fugen) auf einer ungeteilten Flaeche
                    g = np.asarray(f["v_teile"], float)
                    s = np.clip(np.searchsorted(g, uvw[:, 1], "right") - 1, 0, len(g) - 2)
                    d["v0"][j], d["v1"][j] = g[s], g[s + 1]
                d["daten"][j] = f["daten"]
                tag[j] = f["tag"]
                belegt[j] = True
                gesetzt += len(j)
            if not gesetzt:
                c = np.mean(np.array(q), 0)
                j = min(H - 1, int(c[1])) * W + min(W - 1, int(c[0]))
                if not belegt[j]:
                    P = np.mean(np.array([tuple(p) for p in f["pts"]]), 0)
                    d["x"][j], d["y"][j], d["z"][j] = P
                    d["mx"][j], d["my"][j], d["mz"][j] = np.mean(np.array([tuple(p) for p in f.get("mal", f["pts"])]), 0)
                    d["u"][j], d["v"][j] = np.mean(np.array(f["uv"]), 0)
                    d["nx"][j], d["ny"][j], d["nz"][j] = nrm
                    d["u0"][j], d["u1"][j], d["v0"][j], d["v1"][j] = min(fu), max(fu), min(fv), max(fv)
                    d["daten"][j] = f["daten"]
                    tag[j] = f["tag"]
                    belegt[j] = True
    return d, tag, belegt, fest, uvpx


def _baum(netz, boden):
    verts, tris = [], []
    for f in netz.flaechen:
        o = len(verts)
        verts.extend(tuple(p) for p in f["pts"])
        tris.extend((o, o + i, o + i + 1) for i in range(1, len(f["pts"]) - 1))
    ohne = BVHTree.FromPolygons(verts, tris)
    if boden:
        o = len(verts)
        verts.extend([(-4, -0.001, -4), (4, -0.001, -4), (4, -0.001, 4), (-4, -0.001, 4)])
        tris.extend([(o, o + 1, o + 2), (o, o + 2, o + 3)])
    return ohne, BVHTree.FromPolygons(verts, tris)


def schattierung(P, N, netz, boden=True, strahlen=32, weite=0.16):
    """Verdeckung (0..1) und Schlagschatten (0..1) je Punkt."""
    ohne, mit = _baum(netz, boden)
    H = TB._halbkugel(strahlen)
    ao = np.zeros(len(P))
    sch = np.zeros(len(P))
    jit = [Vector((0, 0, 0)), Vector((0.12, 0, 0)), Vector((-0.12, 0, 0)), Vector((0, 0, 0.12)), Vector((0, 0, -0.12))]
    for i, (p, n) in enumerate(zip(P, N)):
        n = Vector(n)
        o = Vector(p) + n * 0.004
        t = n.orthogonal().normalized()
        b = n.cross(t)
        s = 0.0
        for hx, hy, hz in H:
            hit = mit.ray_cast(o, t * hx + b * hy + n * hz, weite)
            if hit[0] is not None:
                s += 1.0 - 0.5 * hit[3] / weite
        ao[i] = s / strahlen
        if n.dot(LICHT) > 0.05:
            sch[i] = sum(ohne.ray_cast(o, (LICHT + j).normalized(), 2.0)[0] is not None for j in jit) / len(jit)
    return ao, sch


def malen(netz, maler, palette, normalen, ppm=64.0, schattiert=True, boden=True, schmutz=0.11, ohne=()):
    """ohne: Tags, die selbst leuchten und darum keine Schattierung bekommen (Issue #1575).
    Liefert (rgb H x W x 3 mit Zeile 0 unten, uv je Flaeche in 0..1, Kennzahlen)."""
    felder, info, lage_, W, H, p = atlas_legen(netz, ppm)
    d, tag, belegt, fest, uvpx = _raster(netz, felder, info, lage_, W, H, normalen)
    ids = np.nonzero(belegt)[0]
    N = np.stack([d["nx"], d["ny"], d["nz"]], 1)
    P = np.stack([d["x"], d["y"], d["z"]], 1)
    if schattiert:
        ao, sch = schattierung(P[ids], N[ids], netz, boden)
    rgb = np.zeros((H * W, 3))
    stufen = np.zeros(H * W)
    reihen = np.full(H * W, "", dtype=object)
    dm = dict(d, x=d["mx"], y=d["my"], z=d["mz"])                       # Maler sehen den Malraum, Licht und AO die Welt
    for t in sorted(set(tag[ids])):
        tid = ids[tag[ids] == t]
        tx = Texel(tid, dm)
        maler[t](tx)
        reihen[tid] = tx.reihe
        stufen[tid] = tx.stufe
    if schattiert:
        ny = d["ny"][ids]
        s = stufen[ids]
        s += 0.6 * TB.verlauf(ny, 0.6, 0.95) - 0.9 * TB.verlauf(-ny, 0.4, 0.8)
        s -= 2.2 * np.clip((ao - 0.09) / 0.42, 0, 1)
        s -= 0.9 * sch
        if boden:
            Q = P[ids]
            s -= (0.5 + 0.7 * np.clip(TB.rauschen3(Q + 3.1, 14.0, 5), 0, 1)) * TB.verlauf(Q[:, 1], schmutz, 0.0)
        if ohne:
            s = np.where(np.isin(tag[ids].astype(str), list(ohne)), stufen[ids], s)
        stufen[ids] = s
    for j in ids:
        ramp = palette[reihen[j]]
        rgb[j] = ramp[int(min(len(ramp) - 1, max(0, math.floor(stufen[j] + 0.5))))]
    for j, (reihe, stufe) in fest.items():
        rgb[j] = palette[reihe][stufe]
        belegt[j] = True
    bild = TB.ausbluten(rgb.reshape(H, W, 3), belegt.reshape(H, W), schritte=2)
    leer = (bild.sum(2) == 0)
    bild[leer] = palette["Tiefe"][0]
    uv = {i: [(x / W, y / H) for x, y in q] for i, q in uvpx.items()}
    return bild, uv, {"atlas": (W, H), "ppm": p}


def palette_laden(pfad):
    return TB.palette_laden(pfad)


def farben_begrenzen(bild, hoechstens):
    """Legt die entbehrlichsten Farben auf eine aehnliche vorhandene (wenige Pixel, kleiner Abstand), bis es passt."""
    farben, wo, anzahl = np.unique(bild.reshape(-1, bild.shape[-1]), axis=0, return_inverse=True, return_counts=True)
    ziel, anzahl = np.arange(len(farben)), anzahl.astype(float)
    bleiben = list(range(len(farben)))
    while len(bleiben) > hoechstens:
        f = farben[bleiben, :3].astype(float)
        d = ((f[:, None, :] - f[None, :, :]) ** 2).sum(2)
        np.fill_diagonal(d, np.inf)
        kosten = d.min(1) * anzahl[bleiben]
        i = int(np.argmin(kosten))
        weg, neu = bleiben[i], bleiben[int(np.argmin(d[i]))]
        ziel[ziel == weg] = neu
        anzahl[neu] += anzahl[weg]
        bleiben.pop(i)
    return farben[ziel][wo.reshape(-1)].reshape(bild.shape)


def bauen(netz, name, palette, maler, ordner, ppm=64.0, schattiert=True, boden=True, exportieren=True, schmutz=0.11,
          ohne=(), max_farben=None, leuchtend=()):
    """Baut die Objekte in eine neue Sammlung, malt den Atlas, schreibt <name>.png und <name>.glb. Liefert Kennzahlen.
    max_farben: hoechstens so viele Farben im Bild. leuchtend: wie ohne (Name aus Paket 4, Issue #1516)."""
    sammlung = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(sammlung)
    paare, normalen = netz_objekte(netz, sammlung)
    bild, uv, zahlen = malen(netz, maler, palette, normalen, ppm, schattiert, boden, schmutz, (*ohne, *leuchtend))
    if max_farben:
        bild = farben_begrenzen(bild, max_farben)
    os.makedirs(ordner, exist_ok=True)
    png = os.path.join(ordner, name + ".png")
    img = TB.bild_speichern(bild, png, name)
    mat = TB.atlas_material(name, img)
    objs = []
    for ob, bm in paare:
        me = ob.data
        uvl = me.uv_layers.new(name="UVMap")
        bm.faces.ensure_lookup_table()
        fid = bm.faces.layers.int["fid"]
        for poly, fc in zip(me.polygons, bm.faces):
            i = fc[fid]
            quelle = netz.flaechen[i]["pts"]
            dp = netz.drehpunkte.get(netz.flaechen[i]["node"], Vector((0, 0, 0)))
            welt = [psx.G(p - dp) for p in quelle]
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                k = min(range(len(welt)), key=lambda a: (welt[a] - co).length_squared)
                uvl.data[li].uv = uv[i][k]
        bm.free()
        me.materials.append(mat)
        objs.append(ob)
    bpy.context.view_layer.update()
    pts = np.array([tuple(p) for f in netz.flaechen for p in f["pts"]])
    lo, hi = pts.min(0), pts.max(0)
    tris = {}
    for f in netz.flaechen:
        tris[f["node"]] = tris.get(f["node"], 0) + len(f["pts"]) - 2
    zahlen.update({"name": name, "masse": [round(float(v), 2) for v in (hi - lo)], "unten": round(float(lo[1]), 3),
                   "dreiecke": sum(tris.values()), "knoten": tris,
                   "farben": len(set(map(tuple, bild.reshape(-1, 3).astype(int).tolist()))), "objekte": objs})
    if exportieren:
        psx.export_glb(objs, os.path.join(ordner, name + ".glb"))
    return zahlen


def kennzahlen_schreiben(liste, pfad):
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        json.dump([{k: v for k, v in z.items() if k != "objekte"} for z in liste], f, indent=1, ensure_ascii=False)
        f.write("\n")
