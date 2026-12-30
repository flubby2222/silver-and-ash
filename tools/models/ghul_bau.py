"""Bausteine beider Ghule (Issues #248, #1456): Koerper aus Querschnitten, Textur aus der Lage im Raum gebacken.

ghoul.py und ghoul_strong.py rufen baue("ghoul", ...) bzw. baue("ghoul_strong", ...). Achsen wie im Spiel: x seitlich,
y oben, z vorn, Meter. Teile, Eltern und Drehpunkte wie GhoulPose.Parts (docs/modelle.md); die Kriechtabelle des Spiels (GhoulCrawlTable) rechnet
mit diesen Drehpunkten.

Kurzauftrag (docs/design/kurzauftrag.md)
1. Was: Ghul - ein Toter, der auf Haenden und Zehen kriecht; der starke ist dasselbe Wesen, dem der Ruecken aufbricht.
2. Wo: Katakomben, vor violettgrauem Stein, meist 3 bis 10 m weg im Laternenlicht.
3. Wer: niemand hat ihn gebaut; er war ein Mensch, begraben mit einem Leinentuch um die Huefte.
4. Alter: seit Jahrzehnten tot. Fettlos, Haut klebt auf dem Knochen, an einer Flanke ist sie gerissen, Naegel gewachsen.
5. Stimmung: zu nah am Menschen, um ein Tier zu sein; hungrig, nicht wuetend. Beim Ausholen reisst der Kiefer auf.
6. Dazu gehoert: Kriechen h1, Schlag von oben, rote Augen beim Ausholen, Tod - alles unveraendert.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import psx  # noqa: E402
from psx import G, V, Part  # noqa: E402

TEX = 128
RECTS = {"torso": (0, 64, 64, 128), "head": (64, 80, 128, 128), "jaw": (64, 64, 96, 80), "neck": (96, 64, 128, 80),
         "upper_arm": (0, 24, 32, 64), "forearm": (32, 24, 64, 64), "thigh": (64, 24, 96, 64), "shin": (96, 24, 128, 64),
         "hand": (0, 0, 24, 24), "finger": (24, 0, 40, 24), "foot": (40, 0, 72, 24), "rags": (72, 0, 100, 24),
         "hair": (100, 0, 108, 12), "cheek": (100, 12, 108, 24), "ear": (108, 0, 116, 24), "bone": (116, 0, 128, 24)}
UV = {k: tuple(c / TEX for c in r) for k, r in RECTS.items()}

HAUT, STOFF, HAAR = "Haut/Knochen", "Stoff", "Haarbraun"
HEAD_C = V(0, 0.81, 0.34)
NECK = V(0, 0.68, 0.24)
# Obere Enden der Wangen (vorn, je Seite) und des Rachens (Mitte) in Kopfmassen: (seitlich, Hoehe, vor)
WANGE = {1: (.025, -.022, .024), -1: (-.028, -.016, .024)}
RACHEN = (0, -.036, -.030)


def palette():
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        d = json.load(f)
    rows = {r["name"]: r["farben"] for g in ("grund", "akzent") for r in d[g]}
    rows[HAAR] = [[34, 27, 26], [50, 40, 36], [68, 54, 46], [90, 72, 58], [114, 92, 72]]   # Zusatzreihe, art-bible "Farben" Regel 8
    return rows


# --- Formen ---------------------------------------------------------------------------------------------------------

def loft(part, rings, rect, us=None, vs=None, poles=(0.01, 0.01), an=None):
    """Ringe verbinden, Kappen mit eigenem Ueberstand (Meter) statt des Viertels aus psx.Part.loft (Dorn-Falle).
    Kappe None = ebenes Vieleck (zwei Dreiecke weniger, fuer Enden, die im Nachbarteil stecken); False = offen, dort setzt der
    naechste Loft mit an=<Eckenring> an (kein doppeltes Ende, keine Naht). Rueckgabe: der letzte Eckenring.
    us: u je Ecke (0..1, eins mehr als Ecken) fuer mehr Textur im Gesicht; vs: v je Ring, sonst nach Laenge."""
    u0, v0, u1, v1 = part.rects[rect]
    n = len(rings[0])
    mids = [sum(r, V(0, 0, 0)) / n for r in rings]
    if vs is None:
        run = [0.0]
        for a, b in zip(mids, mids[1:]):
            run.append(run[-1] + (b - a).length)
        vs = [r / run[-1] for r in run]
    us = us or [k / n for k in range(n + 1)]
    inset = 0.5 / TEX                                   # halber Texel: kein Ausbluten in das Nachbarfeld
    uv = lambda k, i: (u0 + inset + (u1 - u0 - 2 * inset) * us[k], v0 + inset + (v1 - v0 - 2 * inset) * vs[i])
    vert = [an if an and not i else [part.bm.verts.new(G(p - part.pivot)) for p in ring] for i, ring in enumerate(rings)]
    faces = []
    for i in range(len(rings) - 1):
        for k in range(n):
            q = (k + 1) % n
            faces.append(part._face((vert[i][k], vert[i][q], vert[i + 1][q], vert[i + 1][k]),
                                    (uv(k, i), uv(k + 1, i), uv(k + 1, i + 1), uv(k, i + 1))))
    for idx, inner, out in ((0, 1, poles[0]), (len(rings) - 1, len(rings) - 2, poles[1])):
        if out is False:
            continue
        if out is None:
            faces.append(part._face(vert[idx], [uv(k, idx) for k in range(n)]))
            continue
        axis = (mids[idx] - mids[inner]).normalized()
        pole = part.bm.verts.new(G(mids[idx] + axis * out - part.pivot))
        for k in range(n):
            a, b = uv(k, idx), uv(k + 1, idx)
            faces.append(part._face((vert[idx][k], vert[idx][(k + 1) % n], pole), (a, b, ((a[0] + b[0]) / 2, a[1]))))
    psx.bmesh.ops.recalc_face_normals(part.bm, faces=list(part.bm.faces) if an else faces)
    return vert[-1]


def spiegelring(half, place):
    """half: Halbprofil von der unteren zur oberen Mitte [(x, y), ...]; place(x, y) setzt den Punkt in den Raum."""
    pts = list(half) + [(-x, y) for x, y in reversed(half[1:-1])]
    return [place(x, y) for x, y in pts]


def glied(points, radii, sides, out, s=1):
    """Glied um eine Mittellinie: radii je Ring (innen, vorn, aussen, hinten); out = grobe Richtung nach aussen.
    Die vier Radien sind verschieden, damit Muskelbauch, Ellbogenspitze und Kniescheibe auf ihrer Seite sitzen."""
    rings = []
    for i, c in enumerate(points):
        axis = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        o = (out - axis * out.dot(axis)).normalized()
        f = o.cross(axis).normalized()
        if f.z < 0 or (abs(f.z) < 0.3 and f.y < 0):
            f = -f
        ri, rf, ro, rb = radii[i]
        ring = []
        for k in range(sides):
            a = math.pi + 2 * math.pi * k / sides
            x, y = math.cos(a), math.sin(a)
            ring.append(c + o * (x * (ro if x > 0 else ri)) + f * (y * (rf if y > 0 else rb)))
        rings.append(ring)
    return [[V(p.x * s, p.y, p.z) for p in r] for r in rings]


def tuch(part, cols, dicke, rect="rags"):
    """Tuchbahn: cols = [(oben, unten), ...]; geschlossene duenne Huelle, der Saum folgt den unteren Punkten."""
    u0, v0, u1, v1 = part.rects[rect]
    n = len(cols)
    mid = sum((a + b for a, b in cols), V(0, 0, 0)) / (2 * n)
    lay = []
    for off in (0.0, 1.0):
        lay.append([[part.bm.verts.new(G(p + (V(mid.x, p.y, -0.22) - p).normalized() * dicke * off - part.pivot)) for p in col]
                    for col in cols])
    uv = lambda c, r: (u0 + 0.004 + (u1 - u0 - 0.008) * c / (n - 1), v0 + 0.004 + (v1 - v0 - 0.008) * (1 - r))
    faces = []
    for c in range(n - 1):
        for L in lay:
            faces.append(part._face((L[c][0], L[c + 1][0], L[c + 1][1], L[c][1]), (uv(c, 0), uv(c + 1, 0), uv(c + 1, 1), uv(c, 1))))
        for r in (0, 1):
            faces.append(part._face((lay[0][c][r], lay[0][c + 1][r], lay[1][c + 1][r], lay[1][c][r]), (uv(c, r), uv(c + 1, r), uv(c + 1, r), uv(c, r))))
    for c in (0, n - 1):
        faces.append(part._face((lay[0][c][0], lay[0][c][1], lay[1][c][1], lay[1][c][0]), (uv(c, 0), uv(c, 1), uv(c, 1), uv(c, 0))))
    psx.bmesh.ops.recalc_face_normals(part.bm, faces=faces)


def dorn(part, base, tip, laengs, quer, rect, sides=4):
    """Spitze mit laenglichem Fuss (halbe Masse laengs = in Rueckenrichtung z, quer = x)."""
    ring = [base + V(quer * math.sin(2 * math.pi * k / sides), 0, laengs * math.cos(2 * math.pi * k / sides)) for k in range(sides)]
    u0, v0, u1, v1 = part.rects[rect]
    vs = [part.bm.verts.new(G(p - part.pivot)) for p in ring]
    t = part.bm.verts.new(G(tip - part.pivot))
    um = (u0 + u1) / 2
    faces = [part._face((vs[k], vs[(k + 1) % sides], t), ((u0 + (u1 - u0) * k / sides, v0 + 0.004), (u0 + (u1 - u0) * (k + 1) / sides, v0 + 0.004), (um, v1 - 0.004)))
             for k in range(sides)]
    faces.append(part._face(list(reversed(vs)), [(um, v0 + 0.004)] * sides))
    psx.bmesh.ops.recalc_face_normals(part.bm, faces=faces)


# --- Koerper --------------------------------------------------------------------------------------------------------

def glatt(a, b, t):
    t = min(max((t - a) / (b - a), 0.0), 1.0)
    return t * t * (3 - 2 * t)


class Bau:
    def __init__(self, strong):
        self.strong = strong
        k = strong
        self.shoulder = V(0.2375, 0.702, 0.16) if k else V(0.19, 0.67, 0.16)
        self.elbow = V(0.3575, 0.397, 0.2332) if k else V(0.31, 0.38, 0.22)
        self.wrist = V(0.296, 0.052, 0.458) if k else V(0.25, 0.05, 0.40)
        self.neck = V(0, 0.687, 0.24) if k else NECK
        self.jaw = V(0, 0.7606, 0.3228) if k else V(0, 0.76, 0.33)
        self.hs = 0.92 if k else 1.0
        self.hip, self.knee = V(0.10, 0.44, -0.22), V(0.22, 0.07, -0.04)
        self.parts, self.dornen = [], []

    def wuchs(self, p):
        """Der starke Ghul: Schulterguertel breiter, Buckel ueber den Schulterblaettern (Fassung C, angenommen)."""
        if not self.strong:
            return p
        w = 1 + 0.27 * glatt(-0.12, 0.10, p.z)
        up = 0.092 * math.exp(-((p.z - 0.04) / 0.14) ** 2) * glatt(0.52, 0.70, p.y)
        return V(p.x * w, p.y + up + 0.012 * glatt(0.0, 0.2, p.z), p.z)

    def kopf(self, p):
        """Kopfpunkt (Bestandsmasse) in die Figur setzen: beim starken Ghul 0,92-fach um den Halsansatz."""
        return self.neck + (p - NECK) * self.hs

    def torso(self):
        part = Part("torso", (0, 0.46, -0.23), UV)
        # (y, z, Neigung Grad, Halbprofil Bauch -> Ruecken). Becken, eingefallener Bauch, vorstehender Rippenbogen,
        # Brustkorb, Schulterblaetter; Punkt 4 ist das Schulterblatt / der Rueckenstrecker, Punkt 5 der Dornfortsatz.
        R = [
            (0.430, -0.325, 50, [(0, -.040), (.040, -.036), (.062, -.004), (.050, .026), (.022, .034), (0, .030)]),
            (0.462, -0.265, 38, [(0, -.072), (.066, -.066), (.128, -.014), (.112, .040), (.040, .060), (0, .058)]),
            (0.503, -0.180, 27, [(0, -.066), (.062, -.062), (.124, -.004), (.104, .046), (.034, .066), (0, .074)]),
            (0.553, -0.095, 26, [(0, -.040), (.042, -.036), (.076, -.006), (.070, .040), (.030, .066), (0, .080)]),
            (0.593, -0.015, 23, [(0, -.074), (.060, -.082), (.112, -.022), (.102, .044), (.036, .078), (0, .092)]),
            (0.627, 0.070, 20, [(0, -.108), (.074, -.098), (.150, -.024), (.140, .052), (.052, .094), (0, .098)]),
            (0.654, 0.145, 16, [(0, -.100), (.082, -.086), (.182, -.012), (.176, .046), (.068, .094), (0, .088)]),
            (0.680, 0.212, 26, [(0, -.066), (.070, -.054), (.164, .000), (.146, .036), (.048, .056), (0, .056)]),
        ]
        rings = []
        for y, z, deg, half in R:
            a = math.radians(deg)
            up = V(0, math.cos(a), -math.sin(a))
            rings.append(spiegelring(half, lambda x, d, c=V(0, y, z), up=up: self.wuchs(c + V(x, 0, 0) + up * d)))
        loft(part, rings, "torso", poles=(None, 0.02))
        # Leinentuch: hinten breit und zerfetzt, vorn ein schmaler Streifen; der Bund ist auf den Rumpf gemalt.
        hinten = [(V(-.100, .468, -.262), V(-.118, .335, -.268)), (V(-.042, .478, -.352), V(-.066, .252, -.372)),
                  (V(.044, .478, -.350), V(.030, .316, -.384)),
                  (V(.100, .468, -.262), V(.104, .236, -.300))]
        tuch(part, hinten, 0.008)
        vorn = [(V(-.066, .424, -.222), V(-.050, .296, -.196)), (V(.066, .424, -.222), V(.034, .238, -.190))]
        tuch(part, vorn, 0.008)
        if self.strong:
            self.kamm(part)
        self.parts.append(part)

    def ruecken(self, z):
        """Hoehe des Dornfortsatzkamms ueber z (Rippenring-Mitten, nach wuchs)."""
        pts = [(-.30, .500), (-.21, .570), (-.13, .626), (-.05, .680), (.037, .718), (.121, .741), (.187, .728)]
        for (z0, y0), (z1, y1) in zip(pts, pts[1:]):
            if z <= z1:
                t = (z - z0) / (z1 - z0)
                return y0 + (y1 - y0) * t
        return pts[-1][1]

    def kamm(self, part):
        """Zehn gebrochene Fortsaetze, die durch den Buckel stossen: hohe Mittelreihe, daneben versetzt Rippenkoepfe, die nach aussen
        kippen. Von vorn steht so ein gezackter Bogen ueber den Schultern, nicht ein einzelner Stachel. Dreiseitig, breite Seite nach vorn."""
        # (z, x am Fuss, Hoehe, Neigung nach aussen, halbe Breite); links und rechts nie gleich hoch und nie gleich weit vorn
        for z, x, h, aus, b in ((-.225, .004, .070, .006, .022), (-.150, -.008, .105, -.014, .026), (-.070, .008, .160, .018, .030),
                                (.012, -.006, .205, -.022, .042), (.100, .010, .135, .020, .036),
                                (.030, .088, .165, .080, .046), (.075, -.100, .180, -.092, .050), (-.050, -.070, .125, -.055, .036),
                                (.125, .112, .105, .080, .042), (-.095, .062, .085, .042, .030)):
            fuss = self.wuchs(V(x / 1.2, self.ruecken(z) - .10 * abs(x) - (.020 if abs(x) < .02 else .034), z))
            self.dornen.append((fuss.x, fuss.z))
            dorn(part, fuss, fuss + V(aus, h + .02, -h * .38), .030, b, "bone", 3)

    def head(self):
        part = Part("head", self.neck, UV, parent="torso")
        t, r = math.radians(14), math.radians(10)
        # dieselben Achsen wie EyeBoxesInFigure in GhoulViews.cs: sonst sitzen die roten Augen nicht in den Hoehlen
        up = V(math.sin(r), math.cos(r) * math.cos(t), -math.sin(t) * math.cos(r)).normalized()
        fwd = V(0, math.sin(t), math.cos(t))
        fwd = (fwd - up * fwd.dot(up)).normalized()
        side = up.cross(fwd).normalized()
        self.kopfachsen = (up, side, fwd)
        # (Hoehe, Halbprofil hinten -> vorn (x, vor)): Zahnbogen, Nase, Jochbein, Augenhoehle, Brauenbogen, Stirn, Scheitel
        R = [
            (-.078, [(0, -.028), (.030, -.022), (.042, .014), (.034, .046), (.017, .064), (0, .069)]),
            (-.048, [(0, -.060), (.042, -.044), (.055, .008), (.042, .046), (.022, .070), (0, .078)]),
            (-.026, [(0, -.080), (.053, -.056), (.069, .014), (.056, .052), (.022, .062), (0, .078)]),
            (-.004, [(0, -.089), (.060, -.060), (.067, .008), (.048, .036), (.017, .049), (0, .070)]),
            (.022, [(0, -.092), (.062, -.062), (.071, .008), (.057, .056), (.024, .078), (0, .073)]),
            (.058, [(0, -.092), (.060, -.062), (.069, -.002), (.053, .044), (.026, .064), (0, .068)]),
            (.094, [(0, -.076), (.045, -.054), (.053, -.008), (.041, .026), (.020, .043), (0, .047)]),
            (.116, [(0, -.042), (.022, -.034), (.027, -.010), (.021, .008), (.010, .016), (0, .018)]),
        ]
        put = lambda h: (lambda x, f: self.kopf(HEAD_C + side * x + up * h + fwd * f))
        us = [0, .12, .235, .325, .425, .5, .575, .675, .765, .88, 1]
        loft(part, [spiegelring(half, put(h)) for h, half in R], "head", us=us, poles=(-.012, .006))
        # Ohren: links ganz, rechts abgerissen
        for s, l in ((1, .034), (-1, .016)):
            p = put(0)
            a, b, c, d = [self.kopf(HEAD_C + side * s * x + up * h + fwd * f) for x, h, f in
                          ((.064, -.022, .006), (.064, .016, .004), (.064, .000, -.022), (.066 + l * .55, .012 + l * .5, -.020 - l * .3))]
            part.convex([[a, b, d], [b, c, d], [c, a, d], [a, b, c]], "ear")
        # Hals: aus dem Schulterguertel in die Schaedelbasis, vorn der Kehlkopf. Gehoert zum Kopf und dreht um den Halsansatz.
        base = self.neck - NECK
        H = [(V(0, .652, .172) + base, V(0, .60, -.80), [(0, -.056), (.060, -.028), (.066, .020), (0, .048)]),
             (V(0, .712, .228) + base, V(0, .72, -.69), [(0, -.048), (.040, -.026), (.048, .012), (0, .036)]),
             (V(0, .772, .292) + base, V(0, .80, -.60), [(0, -.036), (.036, -.018), (.044, .016), (0, .034)])]
        k = 1.12 if self.strong else 1.0
        loft(part, [spiegelring([(x * k, d * k) for x, d in half], lambda x, d, c=c, u=u: c + V(x, 0, 0) + u * d) for c, u, half in H], "neck", poles=(None, None))
        if not self.strong:                                          # der starke Ghul ist kahl: Kopf bleibt frei vor dem Kamm
            for x, h, f, dx, dl in ((-.058, .040, -.030, -.012, .120), (-.026, .064, -.078, -.012, .135),
                                    (.050, .044, -.058, .012, .085)):
                b = self.kopf(HEAD_C + side * x + up * h + fwd * f)
                tip = b + V(dx, -dl, -.012 if f < .0 else .012)
                part.convex([[b + V(-.013, .008, 0), b + V(.013, .008, 0), tip], [b + V(.013, .008, 0), b + V(0, -.004, .016), tip],
                             [b + V(0, -.004, .016), b + V(-.013, .008, 0), tip],
                             [b + V(-.013, .008, 0), b + V(0, -.004, .016), b + V(.013, .008, 0)]], "hair")
        self.parts.append(part)

    def kiefer(self):
        part = Part("jaw", self.jaw, UV, parent="head")
        up, side, fwd = self.kopfachsen
        put = lambda h, tilt: (lambda x, f: self.kopf(HEAD_C + side * x + up * (h + tilt * (f - .02)) + fwd * f))
        k = 1.16 if self.strong else 1.0                              # schwererer Unterkiefer
        R = [(-.129, -.02, [(0, .026), (.017, .030), (.021, .052), (0, .068)]),
             (-.104, -.06, [(0, -.002), (.038, .002), (.034, .054), (0, .076)]),
             (-.074, -.10, [(0, -.010), (.047, -.004), (.034, .048), (0, .069)])]
        us = [0, .2, .34, .5, .66, .8, 1]
        rand = loft(part, [spiegelring([(x * k, f) for x, f in half], put(h, tl)) for h, tl, half in R], "jaw", us=us, vs=[0, .45, 1], poles=(.002, False))
        self.wangen(part, rand)
        self.parts.append(part)

    def wangen(self, part, rand):
        """Aufsteigender Ast mit Kaumuskel je Seite, Rachenwand und Mundboden (#1826). Der Kiefer dreht mitten im Schaedel; was ihn
        haelt, steckt bei geschlossenem Maul im Schaedel (bis auf wenige Millimeter am Kieferwinkel) und faehrt beim Oeffnen
        faecherfoermig heraus. Bis 58 Grad (Rueckstoss aus dem Kriechen) bleibt der obere Rand drin. Die Wangen enden links und
        rechts verschieden weit aussen, weil der Kopf rollt, der Kiefer aber um die Querachse der Figur dreht. Der Kinnpol in
        kiefer() muss bleiben: ghoul_deaths.bin rechnet mit seinen Ecken (GhoulDeathBody)."""
        up, side, fwd = self.kopfachsen
        ecke = lambda x, h, f: part.bm.verts.new(G(self.kopf(HEAD_C + side * x + up * h + fwd * f) - part.pivot))
        hinten, rechts, zahn_r, _, zahn_l, links = rand
        wange = {s: ecke(*WANGE[s]) for s in (1, -1)}
        rachen = ecke(*RACHEN)
        boden = ecke(0, -.086, .030)
        # Wange aussen: eigenes Feld, u von hinten nach vorn, v vom Kieferrand zum Schaedel
        u0, v0, u1, v1 = part.rects["cheek"]
        i = .5 / TEX
        feld = lambda u, v: (u0 + i + (u1 - u0 - 2 * i) * u, v0 + i + (v1 - v0 - 2 * i) * v)
        for s, winkel, zahn in ((1, rechts, zahn_r), (-1, links, zahn_l)):
            part._face((winkel, zahn, wange[s]), (feld(0, 0), feld(1, 0), feld(1, 1)))
            part._face((winkel, wange[s], rachen), (feld(0, 0), feld(1, 1), feld(0, 1)))
        # Mundhoehle: der dunkle Saum des Kieferfelds
        x0, _, x1, y1 = part.rects["jaw"]
        dunkel = [(x0 + (x1 - x0) * t, y1 - i) for t in (.35, .65, .5)]
        for a, b, c in ((hinten, rechts, rachen), (hinten, rachen, links), (rachen, wange[1], boden), (wange[-1], rachen, boden),
                        (wange[1], zahn_r, boden), (zahn_l, wange[-1], boden), (zahn_r, rand[3], boden), (rand[3], zahn_l, boden)):
            part._face((a, b, c), dunkel)
        psx.bmesh.ops.recalc_face_normals(part.bm, faces=list(part.bm.faces))

    def arm(self, s, reach):
        n = "px" if s > 0 else "nx"
        S, E = self.shoulder, self.elbow
        W = self.wrist + V(0, 0, reach)
        k = 1.28 if self.strong else 1.0
        P = lambda p: V(p.x * s, p.y, p.z)
        out = V(1, 0.25, 0)
        up = Part(f"upper_arm_{n}", P(S), UV, parent="torso")
        d = E - S
        # Schulter und Ellbogen sind Kugeln um den Drehpunkt: gedreht decken sie dieselbe Stelle, es klafft nichts.
        L = d.length
        pts = [S - d * (.036 * k / L), S + d * (.022 * k / L), S + d * .42, S + d * .76, E - d * (.010 * k / L)]
        rad = [(.048, .046, .044, .046), (.058, .057, .053, .057), (.032, .046, .034, .042), (.028, .032, .029, .033),
               (.037, .036, .037, .040)]
        loft(up, glied(pts, [tuple(r * k for r in q) for q in rad], 6, out, s), "upper_arm", poles=(.022 * k, .026 * k))
        fo = Part(f"forearm_{n}", P(E), UV, parent=up.name)
        d = W - E
        L = d.length
        pts = [E - d * (.016 * k / L), E + d * (.024 * k / L), E + d * .30, E + d * .72, W]
        rad = [(.030, .029, .031, .034), (.035, .033, .037, .039), (.043, .036, .047, .036), (.024, .021, .025, .021),
               (.029, .022, .030, .022)]
        ende = glied(pts, [tuple(r * k for r in q) for q in rad], 6, out, s)[-1]
        ring = loft(fo, glied(pts, [tuple(r * k for r in q) for q in rad], 6, out, s), "forearm", poles=(None, False))
        # Hand: flacher Mittelhandkasten, Finger mit angehobenem Mittelgelenk, lange Naegel im Boden.
        h = 1.16 if self.strong else 1.0
        rings = [ende]                                               # die Hand waechst aus dem letzten Ring des Unterarms
        for dz, dy, w, th in ((.040, -.010, .036, .020), (.078, -.020, .040, .015)):
            c = W + V(0, dy * h, dz * h)
            rings.append([P(c + V(x * w * h, y * th * h, 0)) for x, y in ((-1, .1), (-.75, -.9), (.75, -.9), (1, .1), (.5, 1), (-.5, 1))])
        loft(fo, rings, "hand", poles=(False, None), an=ring)
        for x0, x1, dz1, ly in ((-.031, -.054, .096, .030), (-.011, -.016, .114, .038), (.011, .020, .108, .036), (.031, .058, .082, .028)):
            a = W + V(x0 * h, -.022 * h, .066 * h)
            m = W + V((x0 + (x1 - x0) * .45) * h, -.022 * h + ly * h * .55, (.078 + dz1 * .42) * h)
            t = V(W.x + x1 * h, -.012, W.z + (.078 + dz1) * h)
            self.finger(fo, a, m, t, .0125 * h, P)
        a = W + V(-.022 * h, -.008 * h, .012 * h)
        t = V(W.x - .076 * h, -.010, W.z + .082 * h)
        self.finger(fo, a, a.lerp(t, .5) + V(-.010, .012, 0), t, .0135 * h, P)
        self.parts += [up, fo]

    def finger(self, part, a, m, t, r, P):
        rings = []
        for c, axis, q in ((a, m - a, 1.0), (m, t - a, 1.05)):
            axis = axis.normalized()
            sd = axis.cross(V(0, 1, 0)).normalized()
            u = sd.cross(axis)
            rings.append([P(c + (sd * math.sin(w) + u * -math.cos(w)) * r * q) for w in (0, 2.0944, 4.18879)])
        u0, v0, u1, v1 = part.rects["finger"]
        vert = [[part.bm.verts.new(G(p - part.pivot)) for p in ring] for ring in rings]
        pole = part.bm.verts.new(G(P(t) - part.pivot))
        uv = lambda k, v: (u0 + .004 + (u1 - u0 - .008) * k / 3, v0 + .004 + (v1 - v0 - .008) * v)
        faces = []
        for k in range(3):
            q = (k + 1) % 3
            faces.append(part._face((vert[0][k], vert[0][q], vert[1][q], vert[1][k]), (uv(k, 0), uv(k + 1, 0), uv(k + 1, .42), uv(k, .42))))
            faces.append(part._face((vert[1][k], vert[1][q], pole), (uv(k, .42), uv(k + 1, .42), uv(k + .5, 1))))
        faces.append(part._face(list(reversed(vert[0])), [uv(k, 0) for k in (2, 1, 0)]))
        psx.bmesh.ops.recalc_face_normals(part.bm, faces=faces)

    def bein(self, s):
        n = "px" if s > 0 else "nx"
        P = lambda p: V(p.x * s, p.y, p.z)
        k = 1.12 if self.strong else 1.0
        H, K = self.hip, self.knee
        out = V(1, 0, -0.4)
        th = Part(f"thigh_{n}", P(H), UV)
        d = K - H
        L = d.length
        pts = [H - d * (.034 * k / L), H + d * (.026 * k / L), H + d * .46, H + d * .84, K + d * .03]
        rad = [(.046, .048, .044, .050), (.056, .060, .054, .062), (.042, .056, .042, .046), (.029, .034, .030, .028),
               (.036, .044, .037, .030)]
        loft(th, glied(pts, [tuple(r * k for r in q) for q in rad], 6, out, s), "thigh", poles=(.020 * k, None))
        A = V(.202, .125, -.352)
        sh = Part(f"shin_{n}", P(K), UV, parent=th.name)
        d = A - K
        pts = [K - d * .02, K + d * .38, A + d * .10]
        rad = [(.031, .031, .033, .031), (.036, .026, .038, .048), (.024, .022, .024, .024)]
        loft(sh, glied(pts, [tuple(r * k for r in q) for q in rad], 5, V(1, 0, 0), s), "shin", poles=(None, None))
        # Fuss auf den Zehen: runde Ferse oben hinten, eingezogenes Gewoelbe, breiter Ballen am Boden, vier gespreizte Krallenzehen.
        f = 1.10 if self.strong else 1.0
        rings = []
        # dx: das Gewoelbe weicht innen zurueck, der Grosszehenballen steht innen vor - daran erkennt man den Fuss auch von hinten
        for (y0, z0), (y1, z1), w, dx in (((.146, -.440), (.118, -.338), .026, .002), ((.084, -.420), (.088, -.360), .021, .009),
                                          ((.024, -.454), (.056, -.380), .044, -.004), ((-.010, -.438), (.004, -.386), .036, -.004)):
            lo, hi = V(.204 + dx * f, y0, z0), V(.204 + dx * f, y1, z1)
            rings.append([P(lo + (hi - lo) * t + V(x * w * f, 0, 0)) for x, t in ((0, 0), (.80, .20), (.92, .72), (0, 1), (-.92, .72), (-.80, .20))])
        loft(sh, rings, "foot", vs=[0, .34, .78, 1], poles=(.022, None))
        for x0, x1, vor, r in ((-.030, -.064, .104, .0160), (-.009, -.016, .104, .0130), (.012, .030, .090, .0125), (.031, .078, .062, .0120)):
            a = V(.204 + x0 * f, .010, -.408)
            m = V(.204 + (x0 + (x1 - x0) * .5) * f, .030, -.408 + vor * .45 * f)
            self.finger(sh, a, m, V(.204 + x1 * f, -.012, -.408 + vor * f), r * f, P)
        self.parts += [th, sh]


# --- Textur: jede Texelstelle kennt ihren Ort auf der Figur ---------------------------------------------------------

def rauschen(p, freq, seed):
    """Weiches Rauschen im Raum (Gitter mit Zufallswerten, glatt gemischt), 0..1."""
    q = np.asarray(p) * freq + 100.0
    i = np.floor(q).astype(int)
    f = q - i
    f = f * f * (3 - 2 * f)
    def h(a, b, c):
        n = np.sin(a * 127.1 + b * 311.7 + c * 74.7 + seed * 19.19) * 43758.5453
        return n - np.floor(n)
    r = 0.0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = (f[..., 0] if a else 1 - f[..., 0]) * (f[..., 1] if b else 1 - f[..., 1]) * (f[..., 2] if c else 1 - f[..., 2])
                r = r + w * h(i[..., 0] + a, i[..., 1] + b, i[..., 2] + c)
    return r


def karten(objs):
    """Je Texel: Ort und Normale (Spiel-Achsen), Verdeckung (0 offen .. 1 zu), Feldname. Die Flaeche, die den Texel am sichersten deckt, gewinnt."""
    pos, nor = np.zeros((TEX, TEX, 3)), np.zeros((TEX, TEX, 3))
    best = np.full((TEX, TEX), -1e9)
    tris, verts = [], []
    order = sorted(objs, key=lambda o: o.name.endswith("_nx"))
    for o in order:
        me, M = o.data, o.matrix_world
        uvl = me.uv_layers.active.data
        base = len(verts)
        W = [M @ v.co for v in me.vertices]
        N = [(M.to_3x3() @ v.normal) for v in me.vertices]
        verts += W
        for poly in me.polygons:
            idx = list(poly.vertices)
            tris.append([base + i for i in idx])
            if o.name.endswith("_nx"):
                continue
            uv = np.array([uvl[li].uv[:] for li in poly.loop_indices]) * TEX
            P = np.array([psx.to_game(W[i])[:] for i in idx])
            Q = np.array([psx.to_game(N[i])[:] for i in idx])
            det = (uv[1, 0] - uv[0, 0]) * (uv[2, 1] - uv[0, 1]) - (uv[2, 0] - uv[0, 0]) * (uv[1, 1] - uv[0, 1])
            if abs(det) < 1e-6:
                continue
            lo, hi = np.floor(uv.min(0) - 1).astype(int), np.ceil(uv.max(0) + 1).astype(int)
            ys, xs = np.mgrid[max(lo[1], 0):min(hi[1], TEX), max(lo[0], 0):min(hi[0], TEX)]
            x, y = xs + 0.5, ys + 0.5
            b = ((x - uv[0, 0]) * (uv[2, 1] - uv[0, 1]) - (uv[2, 0] - uv[0, 0]) * (y - uv[0, 1])) / det
            c = ((uv[1, 0] - uv[0, 0]) * (y - uv[0, 1]) - (x - uv[0, 0]) * (uv[1, 1] - uv[0, 1])) / det
            a = 1 - b - c
            inside = np.minimum(np.minimum(a, b), c)
            take = (inside > -0.12) & (inside > best[ys, xs])
            w = np.clip(np.stack([a, b, c], -1), 0, 1)
            w /= w.sum(-1, keepdims=True)
            yy, xx = ys[take], xs[take]
            pos[yy, xx], nor[yy, xx], best[yy, xx] = w[take] @ P, w[take] @ Q, inside[take]
    nor /= np.maximum(np.linalg.norm(nor, axis=-1, keepdims=True), 1e-6)
    known = best > -1e8
    tree = BVHTree.FromPolygons(verts, tris)
    rays = []
    for i in range(40):                                                # gleichmaessig auf der Kugel
        z = 1 - (2 * i + 1) / 40
        r = math.sqrt(1 - z * z)
        rays.append(Vector((r * math.cos(i * 2.39996), r * math.sin(i * 2.39996), z)))
    occ = np.zeros((TEX, TEX))
    for y, x in zip(*np.where(known)):
        n = G(V(*nor[y, x]))
        o = G(V(*pos[y, x])) + n * 0.006
        tot = hit = 0.0
        for d in rays:
            c = d.dot(n)
            if c < 0.1:
                continue
            tot += c
            loc, _, _, dist = tree.ray_cast(o, d, 0.20)
            if loc is not None:
                hit += c * (1 - dist / 0.20) ** 0.6
        occ[y, x] = hit / max(tot, 1e-6)
    return pos, nor, occ, known


def male(bau, objs, schattiert=True):
    pal = palette()
    pos, nor, occ, known = karten(objs)
    reihe = np.full((TEX, TEX), HAUT, dtype=object)
    wert = np.full((TEX, TEX), 4.0)
    X, Y, Z = pos[..., 0], pos[..., 1], pos[..., 2]
    AX = np.abs(X)
    n1 = rauschen(pos, 14, 3)
    n2 = rauschen(pos, 34, 7)
    licht = np.where(nor[..., 1] > 0, 1.15, 1.0) * nor[..., 1]
    schatten = np.clip(occ - 0.10, 0, 1)
    schatt = (licht * 0.95 - 3.4 * schatten) if schattiert else np.zeros_like(occ)
    linie = lambda d, w: np.clip(1 - np.abs(d) / w, 0, 1)
    stufe = lambda a, b, t: (lambda q: q * q * (3 - 2 * q))(np.clip((t - a) / (b - a), 0, 1))
    F = {}
    for name, (x0, y0, x1, y1) in RECTS.items():
        m = np.zeros((TEX, TEX), bool)
        m[y0:y1, x0:x1] = True
        F[name] = m
    n3 = rauschen(pos, 11, 23)                                            # grosse Totenflecken, scharf berandet
    haut = 4.55 + (n1 - 0.5) * 0.9
    haut = haut - .9 * (n3 > .64) - .6 * (n3 > .76)
    if bau.strong:                                                        # hell oben, dunkel unten: die Masse trennt sich von Wand und Boden
        haut = haut + .95 - .7 * (n3 > .64) + .55 * stufe(.25, .75, nor[..., 1]) - .5 * stufe(.2, .7, -nor[..., 1])

    def gelenk(v, punkt, r0, r1, ton=5.6 if bau.strong else 5.0):
        """Rund um einen Drehpunkt derselbe Ton auf beiden Teilen: dreht sich das Glied, bleibt keine Farbkante stehen."""
        d = np.linalg.norm(pos - np.array(punkt[:]), axis=-1)
        w = 1 - stufe(r0, r1, d)
        return v * (1 - w) + ton * w

    gk = 1.28 if bau.strong else 1.0

    # Rumpf: Rippen, Dornfortsaetze, Schulterblattkante, Brustbein, Schluesselbein, Rippenbogen, Riss in der Flanke
    m = F["torso"]
    k = 1.27 if bau.strong else 1.0
    tx = np.where(Z > -0.12, AX / (1 + (k - 1) * stufe(-0.12, 0.10, Z)), AX)
    grat = np.interp(Z, [-.33, -.21, -.13, -.05, .037, .121, .187, .25], [.47, .570, .626, .680, .718, .741, .728, .71])
    if bau.strong:
        grat = grat + 0.092 * np.exp(-((Z - 0.04) / 0.14) ** 2) + .012
    tief = grat - Y                                                     # wie weit unter der Rueckenlinie
    v = haut + schatt
    brust = stufe(-0.055, -0.02, Z) * (1 - stufe(0.165, 0.19, Z))
    flanke = stufe(0.018, 0.030, tx) * brust * stufe(.022, .045, tief)
    rippe = np.cos(2 * np.pi * (Z + tief * 0.30) / 0.0470)
    v = v + flanke * np.where(rippe < -0.25, -1.7, np.where(rippe > .55, .75, 0.1))
    v = v - 0.9 * linie(tx - 0.030, 0.012) * (tief < 0.05) * stufe(-.2, -.1, Z)      # Rinne neben der Wirbelsaeule
    knopf = np.cos(2 * np.pi * Z / 0.047)
    v = v + linie(X, 0.022) * (tief < 0.05) * (Z > -.24) * np.where(knopf > 0, 1.2, -1.0)
    unten = nor[..., 1] < -0.15
    v = v - 1.5 * unten * linie(X + .004 * np.sin(Z * 70), 0.011) * (Z > 0.0) * (Z < .165)                              # Brustbein
    v = v - unten * linie(Z + 0.045 - tx * 0.35, 0.016) * 1.3 * (tx < .10)            # Rippenbogen
    sb = Y - (0.655 + 0.012 * bau.strong + 0.26 * (tx - .03))                              # Schluesselbein mit Grube darueber
    vo = (nor[..., 2] > 0.15) & (Z > .10) & (tx > .012) & (tx < .15)
    v = np.where(vo & (np.abs(sb) < .009), v + 1.5, np.where(vo & (sb < .019) & (sb > 0), v - 1.2, np.where(vo & (sb > -.022) & (sb < 0), v - .8, v)))
    riss = ((X + 0.115 * k) / 0.045) ** 2 + ((Z - 0.035) / 0.052) ** 2 + ((tief - 0.105) / 0.055) ** 2
    offen = (riss + (n2 - 0.5) * 0.9 < 1.0) & m & (X < 0)
    rand = (riss + (n2 - 0.5) * 0.9 < 1.6) & m & (X < 0) & ~offen
    v = np.where(rand, v - 1.3, v)
    oben = nor[..., 1] > -.05
    for i, (dx, dz) in enumerate(bau.dornen):                             # die Haut reisst um jeden Fortsatz: dunkler Kranz, von dort Adern
        r, w = np.hypot(X - dx, Z - dz), np.arctan2(X - dx, Z - dz)
        v = np.where(oben & (r < .031 + .008 * np.sin(w * 3 + i)), 2.3, v)
        strahl = np.abs(np.angle(np.exp(1j * (w * 1.0 - 1.9 * np.sign(dx) + 9 * (r - .05)))))
        v = v - 1.6 * oben * (r > .04) * (r < .115) * (strahl * r < .0075)
    for s in (1, -1):                                                     # Brustadern vom Hals zur Achsel, links und rechts verschieden
        a, b, c = V(.035, 0, .235), V(.088 * k, 0, .165 + .02 * s), V(.120 * k, 0, .095)
        for p0, p1 in ((a, b), (b, c), (b, V(.075 * k, 0, .085 - .02 * s))):
            ab = np.array([p1.x - p0.x, p1.z - p0.z])
            q = np.stack([X * s - p0.x, Z - p0.z], -1)
            tt = np.clip(q @ ab / (ab @ ab), 0, 1)
            v = v - 1.5 * (nor[..., 1] < .1) * (np.linalg.norm(q - tt[..., None] * ab, axis=-1) < .0050)
    v = gelenk(v, bau.shoulder, .050 * gk, .085 * gk)
    v = np.where(offen, np.where(rippe > 0.05, 6.4, 0.4), v)
    wert[m] = v[m]
    # Leinentuch um die Huefte, der Bund ein gedrehter Strick
    kante = -0.178 + 0.016 * np.sin(X * 60) + 0.010 * np.sin(X * 143 + 1)
    tuchm = m & (Z < kante)
    reihe[tuchm] = STOFF
    falte = np.cos(2 * np.pi * (X * 13 + Y * 5) + 3 * n1)
    tv = 2.6 + falte * 0.75 + schatt * 0.7
    wert[tuchm] = tv[tuchm]
    saum = m & (Z >= kante) & (Z < kante + 0.012)
    wert[saum] -= 1.6

    # Kopf
    m = F["head"]
    up, side, fwd = bau.kopfachsen
    q = (pos - np.array(bau.kopf(HEAD_C)[:])) / bau.hs
    kx, kh, kf = q @ np.array(side[:]), q @ np.array(up[:]), q @ np.array(fwd[:])
    kax = np.abs(kx)
    vorn = kf > 0.012
    v = haut + 1.0 + schatt * 0.8
    v = v + vorn * linie(kh - 0.021 + kax * 0.12, 0.010) * (kax < .062) * 1.0          # Brauenbogen
    v = v + linie(kh + 0.024 + (kax - .045) * 0.3, 0.011) * (kax > .034) * (kf > 0) * 1.0       # Jochbein
    v = v - linie(kh + 0.048, 0.017) * (kax > .030) * (kf > -.01) * 2.4                # eingefallene Wange
    v = v - linie(kax - 0.063, 0.012) * linie(kh - 0.040, .03) * 1.0                   # Schlaefe
    # Augenhoehlen: gross, aussen haengend, links und rechts verschieden
    for s, rx, ry, dy in ((1, .0205, .0118, -.004), (-1, .0220, .0132, -.005)):
        d = ((kx * s - .033) / rx) ** 2 + ((kh - dy + (kx * s - .033) * -.20) / ry) ** 2
        v = np.where(vorn & (d < 1.9), v - 1.3, v)
        v = np.where(vorn & (d < 1.0), 0.6, v)
        v = np.where(vorn & (((kx * s - .0315) / .0058) ** 2 + ((kh + .004) / .0050) ** 2 < 1), 5.0 if s > 0 else 4.0, v)  # truebes Auge
    v = v + vorn * (kax < .0055) * (kh < .012) * (kh > -.034) * .8 - vorn * linie(kax - .0125, .0045) * (kh < .004) * (kh > -.030) * 1.0   # Nasenruecken
    nase = vorn & (kh < -.031 + kax * .25) & (kh > -.0425 + kax * .2) & (kax < .0135) & (kax > .0030)       # Nasenspitze weggefault, zwei Schlitze
    v = np.where(nase, 0.7, v)
    # Zahnfleisch und Zaehne: Oberlippe weggezogen, Rand gezackt
    lippe = -.056 + .005 * np.sin(kx * 190 + .8) + .004 * np.sin(kx * 420)
    zahnzone = vorn & (kax < .040) & (kh < lippe)
    zahn = np.cos(2 * np.pi * (kx + .002) / .0118) > -0.35
    v = np.where(zahnzone, np.where(zahn & (kh > -.0755 + .006 * (np.sin(kx * 260) > .3)), 6.9, 0.6), v)
    v = np.where(vorn & (kax < .044) & (kh >= lippe) & (kh < lippe + .006), v - 1.6, v)
    v = np.where(m & (kh < -.0772), 0.5, v)
    if bau.strong:                                                                     # Skalp aufgerissen: blanker Knochen mit dunklem Rand
        d = ((kx + .022) / .026) ** 2 + ((kh - .086) / .026) ** 2 + (n2 - .5) * 1.1
        v = np.where((kf > -.04) & (d < 1.45), v - 2.2, v)
        v = np.where((kf > -.04) & (d < .85), 6.6, v)
    else:
        v = v - vorn * linie(kx - .022 - .010 * np.sin(kh * 95), .0036) * (kh > .034) * (kh < .078) * 1.6     # Ader auf der Stirn
    wert[m] = v[m]
    # Haarreste: struppiger Rand am Hinterkopf (beim starken nur Flecken)
    straehne = rauschen(np.stack([kx * 3.2, kh * .5, kf * 3.2], -1), 34, 11)                # duenne Straehnen, dazwischen Kopfhaut
    haarm = m & (kf < -.006 + .03 * (straehne - .5)) & (kh > -.030 + .11 * straehne) & (kh < .100) & (straehne > .30)
    if bau.strong:
        haarm &= straehne > .66
    reihe[haarm] = HAAR
    wert[haarm] = (1.6 + 1.3 * np.cos(kx * 330 + 4 * n1) + schatt * .6)[haarm]

    m = F["jaw"]
    v = haut + 0.55 + schatt * 0.7
    ob = np.zeros((TEX, TEX))
    x0, y0, x1, y1 = RECTS["jaw"]
    ob[y0:y1, x0:x1] = (np.arange(y1 - y0)[:, None] + .5) / (y1 - y0)
    vj = kf > .030
    zahn = np.cos(2 * np.pi * (kx + .005) / .0125) > -0.30
    v = np.where(vj & (ob > .62) & (kax < .040), np.where(zahn & (ob < .93 - .12 * (np.sin(kx * 310) > .2)), 6.6, .6), v)
    v = np.where(vj & (ob > .52) & (ob <= .62), v - 1.7, v)
    v = np.where(~vj & (ob > .60), 1.4 + 1.2 * (np.cos(kf * 420) > 0), v)              # Kaumuskel als Straenge
    v = np.where(ob > .94, .5, v)
    wert[m] = v[m]

    m = F["neck"]
    v = haut + schatt
    straenge = np.cos(np.arctan2(X, Z - .25) * 7)
    wert[m] = (v + np.where(straenge > .35, .7, np.where(straenge < -.5, -1.2, 0)))[m]

    # Glieder: Muskelfurchen laengs, Gelenke knochig hell mit dunkler Falte
    def laengs(name, a, b):
        ab = np.array((b - a)[:])
        d = pos - np.array(a[:])
        t = d @ ab / (ab @ ab)
        quer = d - t[..., None] * ab
        return F[name], t, quer
    def rund(qv, a, b):
        """Winkel um die Gliedachse: 0 aussen, +90 Grad vorn/oben."""
        ax = (b - a).normalized()
        o = (V(1, .25, 0) - ax * V(1, .25, 0).dot(ax)).normalized()
        f = o.cross(ax).normalized()
        f = f if f.z > 0 else -f
        return np.arctan2(qv @ np.array(f[:]), qv @ np.array(o[:]))
    def zweig(v, t, w, zuege, tiefe=1.5):
        """Adern in Gliedkoordinaten: zuege = [(t0, t1, w0, w1, Schwung)]; ein Texel breit, verzweigt."""
        for t0, t1, w0, w1, schwung in zuege:
            s = np.clip((t - t0) / (t1 - t0), 0, 1)
            soll = w0 + (w1 - w0) * s + schwung * np.sin(s * 7)
            v = v - tiefe * (t > min(t0, t1)) * (t < max(t0, t1)) * (np.abs(np.angle(np.exp(1j * (w - soll)))) < .115)
        return v
    m, t, qv = laengs("upper_arm", bau.shoulder, bau.elbow)
    w = rund(qv, bau.shoulder, bau.elbow)
    v = haut + schatt * (1 - .75 * stufe(.78, .94, t)) + 0.70
    v = v - linie(t - .30 - .10 * np.cos(w), .035) * 1.5 * (np.abs(w) < 2.2)                  # Deltamuskel laeuft spitz aus
    v = v - linie(w - .25, .20) * (t > .38) * (t < .86) * 1.4 - linie(w + 2.6, .20) * (t > .30) * (t < .8) * 1.2     # Bizeps/Trizeps
    v = zweig(v, t, w, [(.34, .90, 1.5, 1.0, .16), (.58, .40, 1.25, .62, 0)])
    v = gelenk(v, bau.shoulder, .050 * gk, .085 * gk)
    v = zweig(v, t, w, [(-.02, .46, .9, 1.35, .22), (.16, .36, 1.12, .35, 0), (.02, .30, -.5, -.9, .15)], 1.2)      # Adern ueber dem Schulterkopf
    wert[m] = gelenk(v, bau.elbow, .040 * gk, .066 * gk)[m]
    m, t, qv = laengs("forearm", bau.elbow, bau.wrist)
    w = rund(qv, bau.elbow, bau.wrist)
    v = haut + schatt * (1 - .75 * (1 - stufe(.04, .20, t))) + 0.75
    v = v - linie(w - .3, .20) * (t > .16) * (t < .70) * 1.35 - linie(w + 1.5, .20) * (t > .16) * (t < .60) * 1.2            # Speiche/Elle
    v = zweig(v, t, w, [(.92, .22, 1.9, 1.1, .18), (.62, .34, 1.45, 2.2, 0)])
    for w0 in (.9, 1.6):                                                                       # Strecksehnen zum Handruecken
        v = v + linie(w - w0, .20) * (t > .74) * 1.0
    v = v + linie(t - .95, .05) * (np.abs(w) < .7) * 1.2
    wert[m] = gelenk(v, bau.elbow, .040 * gk, .066 * gk)[m]
    A = V(.202, .125, -.352)
    m, t, qv = laengs("thigh", bau.hip, bau.knee)
    w = rund(qv, bau.hip, bau.knee)
    v = haut + schatt * (1 - .6 * stufe(.80, .95, t)) - 0.25
    v = v - linie(w - .35, .17) * (t > .30) * (t < .82) * 1.3 - linie(w - 2.4, .17) * (t > .30) * (t < .78) * 1.2
    v = zweig(v, t, w, [(.86, .30, -.5, .1, .20), (.60, .36, -.35, -1.0, 0)])
    v = v + (np.abs(w + 1.0) < .22) * (t > .74) * (t < .98) * 1.0                                 # Sehne an der Kniekehle
    wert[m] = gelenk(v, bau.knee, .036, .060, 4.6)[m]
    m2 = m & (t < .20 + .05 * np.sin(w * 3 + .8) + .035 * np.sin(w * 7))                       # zerrissener Rand des Hueftleinens laeuft ueber den Schenkelkopf
    reihe[m2] = STOFF
    wert[m2] = (2.6 + .75 * np.cos(w * 5 + 3 * n1) + schatt * .4)[m2]
    rand = m & ~m2 & (t < .235 + .05 * np.sin(w * 3 + .8) + .035 * np.sin(w * 7))
    wert[rand] -= 1.4
    m, t, qv = laengs("shin", bau.knee, A)
    v = haut + schatt - 0.40
    v = v + linie(qv[..., 0], .008) * (qv[..., 1] < 0) * .9 - linie(qv[..., 0] - .012, .007) * (t > .15) * (t < .8) * 1.1
    v = v + linie(qv[..., 0], .010) * (qv[..., 1] > 0) * (t > .55) * 1.3 - linie(np.abs(qv[..., 0]) - .016, .006) * (qv[..., 1] > 0) * (t > .5) * 1.4   # Achillessehne
    wert[m] = gelenk(v, bau.knee, .036, .060, 4.6)[m]

    # Haende: Sehnen, Knoechel; Naegel dunkel, Horn
    m = F["hand"]
    W = bau.wrist
    h = 1.16 if bau.strong else 1.0
    hx, hz = (X - W.x) / h, (Z - W.z) / h
    ob_ = nor[..., 1] > -.1
    v = haut + schatt * .7 + 0.75
    for x0 in (-.031, -.011, .011, .031):
        d = hx - x0 * np.clip(hz / .07, .35, 1)
        v = v + ob_ * linie(d, .0055) * .8
        v = v + ob_ * linie(d, .009) * linie(hz - .070, .012) * .9
    for x0 in (-.021, 0, .021):
        v = v - ob_ * linie(hx - x0 * np.clip(hz / .07, .35, 1), .005) * (hz > .015) * 1.5
    wert[m] = np.where(ob_, v, 2.6)[m]
    def feld(name):
        x0, y0, x1, y1 = RECTS[name]
        a, b = np.zeros((TEX, TEX)), np.zeros((TEX, TEX))
        a[y0:y1, x0:x1] = (np.arange(x1 - x0)[None] + .5) / (x1 - x0)
        b[y0:y1, x0:x1] = (np.arange(y1 - y0)[:, None] + .5) / (y1 - y0)
        return F[name], a, b
    m, a, b = feld("finger")
    dors = np.abs(a - .5) < .34
    v = np.where(dors, 5.3, 3.2) - .5 * b
    v = v + dors * (linie(b - .42, .08) * 1.3 - linie(b - .28, .06) * 1.3 - linie(b - .56, .05) * 1.0)
    v = np.where(b > .70, np.where(dors, 2.2, 1.2), v)
    v = np.where((b > .64) & (b <= .70), 1.4, v)
    wert[m] = v[m]
    m, a, b = feld("foot")
    sohle = nor[..., 2] < -.25
    v = haut + schatt * .7 + .10
    ballen = ((X - .204) / .040) ** 2 + ((Y - .016) / .024) ** 2
    v = np.where(sohle, 3.6 + 1.9 * (((X - .206) / .020) ** 2 + ((Y - .150) / .034) ** 2 < 1) + 1.8 * (ballen < 1) - 1.6 * (Y < .000) - 1.2 * linie(ballen - 1.35, .4) - .8 * linie(X - .218, .008) * (Y > .05) * (Y < .11), v)
    v = v + ~sohle * (Y > .128) * .9
    for x0 in (-.024, -.004, .016):                                                            # Strecksehnen zu den Zehen
        v = v + ~sohle * linie(X - .204 - x0 * (1.3 - Y * 6), .006) * (Y < .10) * 1.2
    wert[m] = v[m]
    m, a, b = feld("rags")
    reihe[m] = STOFF
    fal = np.cos(2 * np.pi * (a * 5 + .25 * np.sin(b * 5)))
    wert[m] = (2.7 + fal * .85 + (b - .5) * 1.1 - 1.2 * (n2 > .66) - 1.3 * (b < .12))[m]
    m, a, b = feld("hair")
    reihe[m] = HAAR
    wert[m] = (1.5 + 1.2 * np.cos(a * 14 + b * 3))[m]
    m, a, b = feld("ear")
    wert[m] = (4.6 - 1.6 * (b < .3) - 1.2 * linie(a - .5, .2))[m]
    m, a, b = feld("cheek")                                               # gespannter Kaumuskel: Straenge zum Jochbein, unter dem Schaedelrand dunkler
    strang = np.cos(2 * np.pi * (a * 2.4 + .30 * b))
    v = 4.3 - 1.5 * (strang < -.25) + .7 * (strang > .75)
    v = v - .6 * (b > .34) - .8 * (b > .46) - .8 * (b > .58) - 1.6 * (a > .86)
    wert[m] = np.where(b < .20, 1.2 + .8 * (strang > .3), v)[m]          # Falte ueber dem Kieferrand; geschlossen verschwindet sie in der Wangenkante
    m, a, b = feld("bone")
    wert[m] = (3.6 + 3.2 * b + .7 * np.where((a * 4) % 1 < .5, 1, -1) - 1.6 * (b < .14))[m]

    # Dreck und eingetrocknetes Blut: braune Krusten, wo er kniet, auftritt und frisst. Zusammenhaengende Flecken, keine Koernung.
    def kruste(maske, hell):
        reihe[maske] = HAAR
        wert[maske] = np.clip(hell + schatt * .6, 1, 4)[maske]
    m, t, qv = laengs("thigh", bau.hip, bau.knee)
    kruste(m & (t > .92) & (nor[..., 1] < -.1) & (n1 > .55), 3.0)
    m, t, qv = laengs("shin", bau.knee, V(.202, .125, -.352))
    kruste(m & (nor[..., 1] < -.1) & (t > .10) & (n1 > .58), 3.0)
    kruste(F["jaw"] & (kf > .02) & (kh < -.1045) & (kh > -.128 + .020 * np.sin(kx * 330 + 1)) & (kx < .018), 2.6)   # laeuft ueber die Lippe

    # Runden auf Stufen, Einzelpixel ausserhalb von Kopf, Kiefer und Haenden glaetten
    st = np.rint(wert)
    for _ in range(2):
        alt = st.copy()
        for y in range(TEX):
            for x in range(TEX):
                f = next((n for n, (x0, y0, x1, y1) in RECTS.items() if x0 <= x < x1 and y0 <= y < y1), None)
                if f in (None, "head", "jaw", "finger", "bone"):
                    continue
                x0, y0, x1, y1 = RECTS[f]
                nb = [alt[yy, xx] for yy, xx in ((y - 1, x), (y + 1, x), (y, x - 1), (y, x + 1)) if x0 <= xx < x1 and y0 <= yy < y1
                      and reihe[yy, xx] == reihe[y, x]]
                if nb and all(q != alt[y, x] for q in nb):
                    st[y, x] = sorted(nb)[len(nb) // 2]
    img = np.zeros((TEX, TEX, 3))
    for name, farben in pal.items():
        m = reihe == name
        if m.any():
            f = np.array(farben, float)
            lo = 0 if name != HAUT else 1
            img[m] = f[np.clip(st[m], lo, len(f) - 1).astype(int)]
    return img


def baue(name, strong, out, schattiert=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(out, exist_ok=True)
    bau = Bau(strong)
    bau.torso(); bau.head(); bau.kiefer()
    bau.arm(1, 0.0); bau.arm(-1, 0.05 * (1.12 if strong else 1.0))
    bau.bein(1); bau.bein(-1)
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    order = ["torso", "head", "jaw", "upper_arm_px", "forearm_px", "upper_arm_nx", "forearm_nx", "thigh_px", "shin_px", "thigh_nx", "shin_nx"]
    parts = sorted(bau.parts, key=lambda p: order.index(p.name))
    objs = [p.build(coll, None) for p in parts]
    psx.pose(objs, {})
    bpy.context.view_layer.update()
    img = male(bau, objs, schattiert)
    image = psx.save_image(name, img, os.path.join(out, name + ".png"))
    mat = psx.export_material(name, image)
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
    psx.export_glb(objs, os.path.join(out, name + ".glb"))
    psx.report_parts(name, objs)
    print("DREIECKE", name, sum(len(o.data.polygons) for o in objs), "FARBEN", len(np.unique(img.reshape(-1, 3), axis=0)))
