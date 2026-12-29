"""Probe #1802, Runde 2: die Wunde mit dem Pfahl am Ruecken des Gruftwaechters, diesmal in den Rumpf hinein gebaut.

Der Pfahl hat den Ruecken aufgesprengt: Der Rumpf bekommt eine echte Hoehle (warden_<v>.glb, sonst Teil fuer Teil die
abgenommene Figur mit unveraenderter Textur), darin und davor liegt ein Zusatzstueck mit zwei Knoten am Drehpunkt des
Rumpfes (0, 1.0, 0):
    mark  - Laternenlicht wie der Rest: aufgeworfener Rand, zerrissene Binden, Stoffzacken, Rippen, Pfahl
    core  - leuchtet selbst: die Innenwand der Hoehle, hinten am hellsten, zum Rand hin dunkel
Eigene gemalte Textur 64 x 64 fuer das Zusatzstueck, nur Farben der Hauptpalette.

    python tools/blender-start.py --temp tmp/t design/proben/grafik/waechter-schwachpunkt-1802/wunde_r2.py -- <ausgabeordner>

Schreibt je Fassung v: warden_<v>.glb, mark_<v>.glb, mark_<v>.png, ganz_<v>.glb (Blaetter), teile_<v>.json (Verdeckung).
"""
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import schwachpunkt as r1  # noqa: E402  (main() ist geschuetzt)

w, psx, tb = r1.w, r1.psx, r1.tb
WURZEL, TORSO_PIVOT = r1.WURZEL, r1.TORSO_PIVOT
RES = 64

STEIN0 = (16, 11, 20)
HAUT = [(16, 25, 20), (40, 58, 43), (72, 89, 67), (109, 118, 96), (140, 148, 115), (170, 172, 139), (195, 192, 164), (216, 210, 192)]
HOLZ = [(30, 19, 26), (52, 27, 34), (80, 41, 37), (110, 76, 46), (138, 99, 58), (167, 125, 69), (187, 150, 89), (199, 172, 117)]
VIO = [(22, 12, 34), (38, 20, 58), (58, 30, 88), (82, 44, 120), (112, 62, 156), (150, 92, 190), (190, 140, 220), (226, 200, 240)]

# Atlas des Zusatzstuecks: x, y (von unten), Breite, Hoehe
FELD = {"hoehle": (0, 0, 26, 30), "rand": (0, 30, 64, 8), "binde": (26, 0, 8, 28), "binde_alt": (34, 0, 8, 28),
        "stoff": (42, 0, 8, 14), "rippe": (42, 14, 8, 14), "holz": (50, 0, 12, 28), "bruch": (62, 0, 2, 28)}

# --- Umriss: Grad (0 = oben, 90 = +x, von hinten gesehen links), Radius. Spitzen sind Risse, der laengste laeuft unter dem Pfahl.
MITTE = (-.005, 1.425)
UMRISS = [(0, .195), (20, .165), (42, .185), (60, .150), (69, .222), (78, .148), (102, .165), (128, .155), (148, .185),
          (162, .165), (169, .245), (177, .170), (200, .190), (222, .150), (246, .165), (270, .148), (292, .170),
          (316, .180), (329, .300), (341, .190)]
RISSE = (4, 10, 18)                                        # schmale Risse, dort ist der Rand flach
N = len(UMRISS)


def richtung(k):
    a = math.radians(UMRISS[k % N][0])
    return math.sin(a), math.cos(a)


def radius(grad):
    """Umriss zwischen den Ecken, linear im Winkel."""
    grad %= 360
    for k in range(N):
        a, ra = UMRISS[k]
        b, rb = UMRISS[(k + 1) % N]
        b = b if b > a else b + 360
        if a <= grad <= b:
            return ra + (rb - ra) * (grad - a) / (b - a)
    return UMRISS[0][1]


def punkt(R, k, faktor, tiefe, plus=0.0, deckel=None):
    """Punkt am Umriss: Radius * faktor + plus, tiefe Meter unter (+) oder ueber (-) der Haut."""
    r = UMRISS[k][1]
    r = min(r, deckel) if deckel else r
    s, c = richtung(k)
    x, y = MITTE[0] + s * (r * faktor + plus), MITTE[1] + c * (r * faktor + plus)
    return R.pt(x, y, -tiefe)


class Ruecken(r1.Ruecken):
    """Wie in Runde 1; neben dem Rumpf (Taille) rueckt der Punkt nach innen, bis der Strahl die Seite trifft."""

    def pt(self, x, y, ab=0.0):
        for _ in range(60):
            if self.baum.ray_cast(w.Vector((x, y, -3)), w.Vector((0, 0, 1)))[0] is not None:
                break
            x *= .985
        return super().pt(x, y, ab)


# --- Rumpf oeffnen -------------------------------------------------------------------------------------------------------------

def rumpf_oeffnen(ob, R):
    """Schneidet die Hoehle aus der Rumpfhuelle (nur aus ihr: Guertel, Kragen und Ketten sind eigene Koerper und bleiben)."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    start = min(bm.verts, key=lambda v: (v.co - psx.G((0, .28, .045 - .335 + .02))).length)
    huelle, offen = {start}, [start]
    while offen:
        for e in offen.pop().link_edges:
            for v in e.verts:
                if v not in huelle:
                    huelle.add(v)
                    offen.append(v)
    rest = bm.copy()
    ids = {v.index for v in huelle}
    bmesh.ops.delete(rest, geom=[v for v in rest.verts if v.index in ids], context="VERTS")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in huelle], context="VERTS")
    haut = bpy.data.meshes.new("huelle")
    bm.to_mesh(haut)
    bm.free()
    a = bpy.data.objects.new("huelle", haut)
    bpy.context.scene.collection.objects.link(a)

    # Werkzeug: Kelch mit dem Umriss als Querschnitt, tiefer als die Innenwand des Zusatzstuecks
    k_ringe = [[punkt(R, k, 1.0, -.09) for k in range(N)], [punkt(R, k, 1.0, .065) for k in range(N)],
               [punkt(R, k, .80, .225, deckel=.17) for k in range(N)]]
    P = [psx.G(p - np.array(TORSO_PIVOT)) for ring in k_ringe for p in ring]
    F = [(i * N + k, i * N + (k + 1) % N, (i + 1) * N + (k + 1) % N, (i + 1) * N + k) for i in range(2) for k in range(N)]
    F += [tuple(range(N)), tuple(range(2 * N, 3 * N))]
    km = bpy.data.meshes.new("kelch")
    km.from_pydata([tuple(p) for p in P], [], F)
    uv = km.uv_layers.new(name="UVMap")
    for l in uv.data:
        l.uv = (30.5 / 128, 9.5 / 128)                      # dunkelster Texel der Rumpf-Insel
    kb = bmesh.new()
    kb.from_mesh(km)
    bmesh.ops.recalc_face_normals(kb, faces=kb.faces)
    kb.to_mesh(km)
    kb.free()
    b = bpy.data.objects.new("kelch", km)
    bpy.context.scene.collection.objects.link(b)
    mod = a.modifiers.new("loch", "BOOLEAN")
    mod.operation, mod.solver, mod.object = "DIFFERENCE", "EXACT", b
    bpy.context.view_layer.update()
    fertig = bpy.data.meshes.new_from_object(a.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(a)
    bpy.data.objects.remove(b)

    neu = bmesh.new()
    neu.from_mesh(fertig)
    bmesh.ops.triangulate(neu, faces=neu.faces)
    lage = neu.loops.layers.uv["UVMap"]

    def ist_wand(f):
        return all(abs(l[lage].uv.x - 30.5 / 128) < 1e-4 and abs(l[lage].uv.y - 9.5 / 128) < 1e-4 for l in f.loops)
    waende = {f for f in neu.faces if ist_wand(f)}
    for e in neu.edges:
        if len({f in waende for f in e.link_faces}) == 2:
            e.smooth = False
    for f in neu.faces:
        f.smooth = True
    neu.to_mesh(fertig)
    neu.free()
    rest.from_mesh(fertig)
    for f in rest.faces:
        f.material_index = 0
    rest.to_mesh(me)
    rest.free()
    me.update()


# --- Bauteile des Zusatzstuecks ----------------------------------------------------------------------------------------------------

def hoehle(core, R):
    """Innenwand: vom Riss steil hinein, darin hebt sich die gluehende Masse, in der der Pfahl steckt. Hinten geschlossen."""
    def uv(p):
        return ((p[0] - MITTE[0]) / .52 + .5, (p[1] - MITTE[1]) / .60 + .5)
    ringe = [[punkt(R, k, .985, .010) for k in range(N)], [punkt(R, k, .90, .075, deckel=.20) for k in range(N)],
             [punkt(R, k, .74, .135, deckel=.17) for k in range(N)], [punkt(R, k, .42, .072, deckel=.17) for k in range(N)]]
    idx = [core.ecken(r) for r in ringe]
    mitte = core.ecken([R.pt(MITTE[0], MITTE[1], -.050)])[0]
    for i in range(3):
        for k in range(N):
            q = (k + 1) % N
            f = (idx[i][k], idx[i][q], idx[i + 1][q], idx[i + 1][k])
            core.flaeche(f, [uv(core.P[j]) for j in f], "hoehle")
    hinten = core.ecken([punkt(R, k, .93, .190, deckel=.17) for k in range(N)])
    ende = core.ecken([R.pt(MITTE[0], MITTE[1], -.200)])[0]
    for k in range(N):
        q = (k + 1) % N
        core.flaeche((idx[3][k], idx[3][q], mitte), [uv(core.P[j]) for j in (idx[3][k], idx[3][q], mitte)], "hoehle")
        core.flaeche((idx[0][q], idx[0][k], hinten[k], hinten[q]), [(0, 0)] * 4, "hoehle")
        core.flaeche((hinten[q], hinten[k], ende), [(0, 0)] * 3, "hoehle")


def rand(mark, R):
    """Aufgeworfener Rand: Haut und Stoff sind nach aussen gewoelbt, ungleich hoch, an den Rissen flach."""
    hoch = (.040, .056, .036, .044, .012, .050, .034, .058, .040, .046, .012, .036, .054, .038, .060, .034, .048, .052, .014, .058)
    breit = (.060, .085, .058, .070, .028, .078, .055, .090, .066, .060, .024, .056, .082, .060, .092, .056, .074, .070, .030, .080)
    sp = [[punkt(R, k, 1.0, .012, breit[k]), punkt(R, k, 1.0, -hoch[k] * .8, breit[k] * .45), punkt(R, k, 1.0, -hoch[k], -.004),
           punkt(R, k, 1.0, .035, -.022)] for k in range(N)]
    idx = [mark.ecken(s) for s in sp]
    vs = (0, .45, .70, 1.0)
    for k in range(N):
        q = (k + 1) % N
        u0, u1 = k / N, (k + 1) / N
        for j in range(3):
            mark.flaeche((idx[k][j], idx[q][j], idx[q][j + 1], idx[k][j + 1]), ((u0, vs[j]), (u1, vs[j]), (u1, vs[j + 1]), (u0, vs[j + 1])), "rand")
        mark.flaeche((idx[k][3], idx[q][3], idx[q][0], idx[k][0]), ((u0, 1), (u1, 1), (u1, 1), (u0, 1)), "rand")


def streifen(mark, punkte, breiten, feld, dicke=.007, aussen=None, zungen=(.05, .02)):
    """Flacher Stoffstreifen, in der Mitte leicht gewoelbt; das Ende ist in zwei ungleiche Zungen gerissen."""
    P = [np.array(p, float) for p in punkte]
    n = len(P)
    ringe, d, q = [], None, None
    for i, p in enumerate(P):
        d = w.nrm(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        o = np.array((0, 0, -1) if aussen is None else aussen[i], float)
        o = w.nrm(o - d * np.dot(o, d))
        q = np.cross(d, o)
        q = q if q[1] >= -.2 else -q                       # erste Kante liegt oben
        ringe.append(mark.ecken([p + q * breiten[i], p + o * dicke, p - q * breiten[i], p - o * dicke]))
    for i in range(n - 1):
        a, b = i / (n - 1) * .86, (i + 1) / (n - 1) * .86
        for j, (u0, u1) in enumerate(((1, .5), (.5, 0), (0, .02), (.02, 0))):
            j2 = (j + 1) % 4
            mark.flaeche((ringe[i][j], ringe[i][j2], ringe[i + 1][j2], ringe[i + 1][j]), ((u0, a), (u1, a), (u1, b), (u0, b)), feld)
    mark.flaeche(tuple(ringe[0]), [(0, 0)] * 4, feld)
    T, M, B, U = ringe[-1]
    b = breiten[-1]
    t1, t2 = mark.ecken([P[-1] + d * zungen[0] + q * b * .75, P[-1] + d * zungen[1] - q * b * .8])
    for ecken, uv in (((T, M, t1), ((1, .86), (.5, .86), (.85, 1))), ((M, B, t2), ((.5, .86), (0, .86), (.1, 1)))):
        mark.flaeche(ecken, uv, feld)
    for ecken in ((M, U, t1), (U, T, t1), (B, U, t2), (U, M, t2)):
        mark.flaeche(ecken, [(0, .95)] * 3, feld)


def rippe(mark, punkte, dicken):
    """Rippe als vierkantiger, runder wirkender Stab: oben Licht, unten das Leuchten der Wunde."""
    P = [np.array(p, float) for p in punkte]
    n = len(P)
    ringe = []
    for i, p in enumerate(P):
        d = w.nrm(P[min(i + 1, n - 1)] - P[max(i - 1, 0)])
        o = w.nrm(np.array((0, 0, -1.0)) - d * -d[2])
        q = np.cross(d, o)
        q = q if q[1] > 0 else -q
        h = dicken[i]
        ringe.append(mark.ecken([p + q * h, p + o * h * .9, p - q * h, p - o * h * .7]))
    for i in range(n - 1):
        a, b = i / (n - 1), (i + 1) / (n - 1)
        for j, (u0, u1) in enumerate(((1, .55), (.55, .0), (.0, .0), (.1, .9))):
            j2 = (j + 1) % 4
            mark.flaeche((ringe[i][j], ringe[i][j2], ringe[i + 1][j2], ringe[i + 1][j]), ((u0, a), (u1, a), (u1, b), (u0, b)), "rippe")
    mark.flaeche(tuple(ringe[0]), [(.3, 0)] * 4, "rippe")
    d = w.nrm(P[-1] - P[-2])
    h = dicken[-1]
    r = ringe[-1]                                           # Bruch: zwei Splitter, dazwischen dunkles Mark
    s1, s2 = mark.ecken([np.array(mark.P[r[0]]) + d * h * .9, np.array(mark.P[r[2]]) + d * h * .3])
    mark.flaeche((r[0], r[1], s1), ((1, 1), (.6, 1), (.9, 1)), "rippe")
    mark.flaeche((r[3], r[0], s1), ((.2, 1), (.9, 1), (.6, 1)), "rippe")
    mark.flaeche((r[1], r[2], s2), ((.6, 1), (.1, 1), (.3, 1)), "rippe")
    mark.flaeche((r[2], r[3], s2), ((.1, 1), (.1, 1), (.1, 1)), "rippe")
    mark.flaeche((r[1], s2, s1), [(.5, .03)] * 3, "bruch")
    mark.flaeche((r[3], s1, s2), [(.5, .03)] * 3, "bruch")


def pfahl(mark, spitze, richt, laenge, radien, spaene=(.13, .035, .095, .02, .060, .045)):
    """Behauener Pflock mit sechs Kanten; die Spitze steckt in der Glut, das obere Ende ist abgebrochen."""
    achse = w.nrm(np.array(richt, float))
    quer = w.nrm(np.cross(achse, (0, 0, 1)))
    hoch = np.cross(quer, achse)

    def ring6(s, r, dreh=0.0):
        return [spitze + achse * laenge * s + (quer * math.cos(a + dreh) + hoch * math.sin(a + dreh)) * r * f
                for a, f in zip(np.arange(6) * math.pi / 3, (1.0, .92, 1.06, .97, 1.04, .90))]
    ri = [mark.ecken(ring6(s, r, s * .25)) for s, r in radien]
    for i in range(len(ri) - 1):
        a, b = radien[i][0], radien[i + 1][0]
        for k in range(6):
            q = (k + 1) % 6
            mark.flaeche((ri[i][k], ri[i][q], ri[i + 1][q], ri[i + 1][k]), ((k / 6, a), ((k + 1) / 6, a), ((k + 1) / 6, b), (k / 6, b)), "holz")
    mark.flaeche(tuple(ri[0]), [(0, 0)] * 6, "holz")
    r = radien[-1][1]
    kopf = spitze + achse * laenge
    tief = mark.ecken([kopf - achse * .02])[0]
    zack = mark.ecken([kopf + achse * l + (quer * math.cos(a) + hoch * math.sin(a)) * r * .72
                       for a, l in zip((np.arange(6) + .5) * math.pi / 3 + .25, spaene)])
    for k in range(6):
        q = (k + 1) % 6
        u = ((k + .1) / 6, (k + .5) / 6, (k + .9) / 6)
        mark.flaeche((ri[-1][k], ri[-1][q], zack[k]), ((u[0], .93), (u[2], .93), (u[1], 1)), "holz")
        mark.flaeche((zack[k], ri[-1][q], zack[q]), ((.5, .9), (.5, .55), (.5, .9)), "bruch")
        mark.flaeche((zack[k], zack[q], tief), ((.5, .95), (.5, .95), (.5, .2)), "bruch")


# --- Texturen ----------------------------------------------------------------------------------------------------------------------

def rauschen(rng, h, b, zelle):
    """Fleckiges Rauschen -1..1 aus groben Zellen, weich verbunden - nie ein einzelner Texel."""
    g = rng.uniform(-1, 1, (h // zelle + 3, b // zelle + 3))
    y, x = np.mgrid[0:h, 0:b] / zelle
    i, j = y.astype(int), x.astype(int)
    a, c = y - i, x - j
    return (g[i, j] * (1 - a) + g[i + 1, j] * a) * (1 - c) + (g[i, j + 1] * (1 - a) + g[i + 1, j + 1] * a) * c


GLUT_STUFEN = (.12, .22, .33, .45, .58, .72, .86)


def malen(rng, glut_mitte=(-.004, .004), flach=False):
    """Atlas des Zusatzstuecks; flach=True: nur Grundfarben ohne Schattierung (fuer das Vergleichsbild)."""
    bild = np.zeros((RES, RES, 3))
    bild[:] = STEIN0

    def feld(name):
        x, y, b, h = FELD[name]
        return bild[y:y + h, x:x + b], b, h

    # Hoehle: Helligkeit faellt vom Herz zum Rand, in groben unregelmaessigen Flecken; Risse tragen noch etwas Licht
    f, b, h = feld("hoehle")
    n = rauschen(rng, h, b, 4)
    for j in range(h):
        for i in range(b):
            x, y = ((i + .5) / b - .5) * .52, ((j + .5) / h - .5) * .60
            r = math.hypot(x, y)
            grad = math.degrees(math.atan2(x, y))
            rb = max(radius(grad), .05)
            d = math.hypot((x - glut_mitte[0]) / .175, (y - glut_mitte[1]) / .205)
            hell = 1.12 - .72 * d + .12 * n[j, i]
            hell -= .50 * max(0.0, r / min(rb, .175) - .66) / .34   # die steile Wand liegt im Schatten
            if rb > .20 and r > .16:                        # im Riss glimmt es nach
                hell = .40 - .10 * (r - .16) / .08
            hell = max(hell, .25 if n[j, i] > -.25 else .15)      # auch die Wand traegt Widerschein: von schraeg hinten sieht man vor allem sie
            stufe = int(np.searchsorted(GLUT_STUFEN, hell))
            f[j, i] = VIO[stufe] if stufe else (VIO[0] if n[j, i] > 0 else STEIN0)
    # dunkle Sehnen vor der Glut: drei krumme Zuege, zwei Texel breit, zwei Stufen dunkler
    for (x0, y0), (x1, y1), bauch in (((3, 8), (12, 13), 2.0), ((23, 11), (15, 13), -1.5), ((9, 26), (12, 18), 1.0)):
        for t in np.linspace(0, 1, 30):
            i = int(x0 + (x1 - x0) * t)
            j = int(y0 + (y1 - y0) * t + bauch * math.sin(math.pi * t))
            for dj in (0, 1):
                if 0 <= j + dj < h:
                    c = tuple(int(v) for v in f[j + dj, i])
                    if c in VIO:
                        f[j + dj, i] = VIO[max(VIO.index(c) - (2 if t < .75 else 1), 0)]
    f[0:1, 0:1] = STEIN0                                      # Rueckseite liest Texel (0, 0)

    # Rand: v unten = aussen (Stoff oder Binde), oben = innen (Fleisch, vom Leuchten gestreift)
    f, b, h = feld("rand")
    n = rauschen(rng, h, b, 3)
    for i in range(b):
        grad = UMRISS[int(i / b * N) % N][0]
        binde = 50 <= grad <= 150                            # dort liegt die gewickelte Haelfte
        oben = math.cos(math.radians(grad))
        aussen = (HAUT[4], HAUT[5]) if binde else (HAUT[1], HAUT[2])
        for j in range(h):
            v = (j + .5) / h
            if v < .28:
                c = aussen[0] if n[j, i] > -.3 else (HAUT[3] if binde else HAUT[0])
            elif v < .55:
                c = aussen[1] if n[j, i] > -.2 else aussen[0]
            elif v < .72:                                      # Kamm: aufgerissene Haut, hell nach oben
                c = HAUT[3 + (n[j, i] > .15) + (binde and n[j, i] > -.2)] if n[j, i] > -.45 else HAUT[2]
            else:                                              # Innenseite
                c = VIO[3] if v > .85 else (VIO[2] if n[j, i] > 0 else VIO[1])
            f[j, i] = c

    # Binden: Webkante hell oben (u = 1), Schatten unten; alt = schmutziger. v = 1 ist das abgerissene Ende
    for name, tief in (("binde", 0), ("binde_alt", 1)):
        f, b, h = feld(name)
        n = rauschen(rng, h, b, 4)
        for j in range(h):
            falte = (j % 9) in (0, 1)
            for i in range(b):
                s = (2, 3, 4, 5, 5, 5, 6, 4)[i] - tief
                s -= 1 if falte and i < 6 else 0
                s -= 1 if n[j, i] < -.35 else 0
                f[j, i] = HAUT[max(s, 2)]
            if j >= h - 6:
                f[j, :] = [HAUT[max(HAUT.index(tuple(int(v) for v in c)) - (1 if j < h - 3 else 2), 1)] for c in f[j]]
    # Stoffzacken: dunkles Steppwams mit heller Naht am Saum
    f, b, h = feld("stoff")
    for j in range(h):
        for i in range(b):
            f[j, i] = HAUT[1] if i in (0, 1) or j < 3 else HAUT[3] if i == 7 or (j >= h - 2) else HAUT[2]
    # Rippen: u = 1 oben, 0 unten; v = 1 das gebrochene Ende
    f, b, h = feld("rippe")
    n = rauschen(rng, h, b, 3)
    for j in range(h):
        for i in range(b):
            s = (4, 4, 5, 5, 6, 6, 7, 7)[i] - (2 if j < 3 else 1 if j < 5 else 0) - (1 if n[j, i] < -.45 else 0)
            f[j, i] = VIO[4] if i == 0 and j > 3 else VIO[3] if i <= 1 else HAUT[s]
    # Holz: Fasern laufen den Pfahl entlang (v), zwei Texel je Kante; unten dunkel und vom Leuchten gestreift
    f, b, h = feld("holz")
    grund = (3, 2, 2, 3, 3, 4, 3, 2, 3, 3, 2, 3)
    for i in range(b):
        j = 0
        while j < h:
            lauf = int(rng.integers(5, 11))
            s = grund[i] + int(rng.choice((-1, 0, 0, 1)))
            f[j:j + lauf, i] = HOLZ[min(max(s, 1), 4)]
            j += lauf
    for i, (j0, j1) in ((2, (9, 20)), (6, (16, 27)), (9, (11, 24)), (11, (20, 28))):   # Trockenrisse
        f[j0:j1, i] = HOLZ[1]
    tief = (6, 8, 7, 5, 7, 9, 6, 7, 8, 5, 8, 7)             # so weit steckt er: dunkel vor der Glut, ausgefranster Uebergang
    for i in range(b):
        for j in range(tief[i] + 5):
            c = tuple(int(v) for v in f[j, i])
            if j < tief[i]:
                f[j, i] = VIO[3] if i in (1, 7) else HOLZ[0]
            else:
                f[j, i] = HOLZ[1 if j < tief[i] + 2 else max(min(HOLZ.index(c), 2), 1)]
    f, b, h = feld("bruch")
    for j in range(h):
        f[j, :] = HOLZ[1 if j < 4 else 3 if j < 14 else 4]
    if flach:
        for name, c in (("hoehle", VIO[4]), ("rand", HAUT[2]), ("binde", HAUT[4]), ("binde_alt", HAUT[4]), ("stoff", HAUT[2]),
                        ("rippe", HAUT[6]), ("holz", HOLZ[3]), ("bruch", HOLZ[3])):
            feld(name)[0][:] = c
    return bild


# --- Fassungen --------------------------------------------------------------------------------------------------------------------

def fassung_d(R):
    mark, core = w.Teil("mark", TORSO_PIVOT), w.Teil("core", TORSO_PIVOT)
    hoehle(core, R)
    rand(mark, R)
    # Pfahl: von oben zwischen den Schulterblaettern hineingetrieben
    pfahl(mark, R.pt(.022, 1.395, -.110), (-.37, .75, -.42), .92, ((0, .030), (.14, .050), (.45, .058), (.80, .061), (1.0, .056)),
          spaene=(.15, .03, .10, .015, .055, .05))
    # Rippen: zwei Boegen quer durch die Wunde. Den oberen hat der Pfahl durchschlagen, vom unteren steht links das lange Stueck
    rippe(mark, [R.pt(.200, 1.530, -.090), R.pt(.150, 1.530, .000), R.pt(.090, 1.515, .022), R.pt(.045, 1.500, .024)], (.024, .026, .025, .022))
    rippe(mark, [R.pt(-.200, 1.440, -.090), R.pt(-.150, 1.445, .000), R.pt(-.105, 1.455, .030)], (.024, .026, .022))
    rippe(mark, [R.pt(.195, 1.390, -.090), R.pt(.140, 1.385, -.002), R.pt(.065, 1.355, .026), R.pt(-.005, 1.325, .026)], (.025, .028, .027, .021))
    # Binden der gewickelten Haelfte: liegen an wie die uebrigen Bahnen; die obere steht gerissen ab, die untere haengt
    streifen(mark, [R.pt(.400, 1.545, -.030), R.pt(.300, 1.565, .006), R.pt(.215, 1.590, .040), R.pt(.165, 1.625, .095)],
             (.040, .042, .042, .038), "binde_alt", zungen=(.020, .055))
    streifen(mark, [R.pt(.400, 1.440, -.030), R.pt(.300, 1.400, .006), R.pt(.235, 1.345, .040), R.pt(.215, 1.250, .062)],
             (.042, .046, .046, .042), "binde", zungen=(.025, .085))
    # ein Ende haengt aus der Wunde bis ueber den Guertel
    streifen(mark, [R.pt(.060, 1.300, .020), R.pt(.075, 1.235, .066), R.pt(.080, 1.140, .056), R.pt(.070, 1.060, .050)],
             (.040, .042, .040, .036), "binde_alt", aussen=[(0, .3, -1)] * 4, zungen=(.095, .030))
    # Wams: breite Lappen, vom Pfahl nach aussen geschlagen
    for k, l, b, sinkt in ((1, .110, .062, .00), (14, .150, .070, .03), (16, .120, .058, .00), (12, .130, .060, .05)):
        x, y = richtung(k)
        r = UMRISS[k][1]
        def auf(weit, ab):
            return R.pt(MITTE[0] + x * (r + weit), MITTE[1] + y * (r + weit) - sinkt * weit / l, ab)
        streifen(mark, [auf(-.01, .025), auf(l * .5, .070), auf(l, .048)], (b, b * .92, b * .55), "stoff", zungen=(.05, .015))
    return mark, core


FASSUNGEN = {"d": (fassung_d, 1802)}


def teil_bauen(teil, sammlung, felder=None):
    """Teil.bauen mit eigenem Atlas: w.INSEL und w.RES gelten nur fuer die Dauer des Baus."""
    alt_i, alt_r = w.INSEL, w.RES
    if felder:
        w.INSEL, w.RES = felder, RES
    try:
        return teil.bauen(sammlung)
    finally:
        w.INSEL, w.RES = alt_i, alt_r


def dreiecke(ob, pivot):
    """Dreiecke eines gebauten Teils in Modellkoordinaten (x, oben, vorn)."""
    out = []
    for p in ob.data.polygons:
        ecken = [ob.data.vertices[i].co for i in p.vertices]
        out.append([[float(c.x + pivot[0]), float(c.z + pivot[1]), float(-c.y + pivot[2])] for c in ecken])
    return out


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    aus = os.path.abspath(args[0]) if args else os.path.join(HIER, "modelle")
    os.makedirs(aus, exist_ok=True)
    for v, (baue, saat) in FASSUNGEN.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sammlung = bpy.data.collections.new("Waechter")
        bpy.context.scene.collection.children.link(sammlung)
        teile = w.alle_teile()
        R = Ruecken(teile[0])
        mark, core = baue(R)
        # Figur wie im Spiel, nur der Rumpf bekommt die Hoehle
        obs = [t.bauen(sammlung) for t in teile]
        vorher = len(obs[0].data.polygons)
        rumpf_oeffnen(obs[0], R)
        ruhe = bpy.data.images.load(os.path.join(WURZEL, "assets", "models", "warden_r6.png"))
        ruhe.pack()
        m0 = psx.export_material("warden_r6", ruhe)
        for o in obs:
            o.data.materials.clear()
            o.data.materials.append(m0)
        w.schoss_innen_weiten(next(o for o in obs if o.name == "tabard"))
        bpy.context.view_layer.update()
        psx.export_glb(obs, os.path.join(aus, "warden_%s.glb" % v))
        # Zusatzstueck
        im = tb.bild_speichern(malen(np.random.default_rng(saat)), os.path.join(aus, "mark_%s.png" % v), "mark_%s" % v)
        im.pack()
        mat = psx.export_material("warden_mark_%s" % v, im)
        neu = [teil_bauen(t, sammlung, FELD) for t in (mark, core)]
        for o in neu:
            o.data.materials.append(mat)
        bpy.context.view_layer.update()
        psx.export_glb(neu, os.path.join(aus, "mark_%s.glb" % v))
        psx.export_glb(obs + neu, os.path.join(aus, "ganz_%s.glb" % v))
        # Vergleichsbild ohne Schattierung
        platt = tb.bild_speichern(malen(np.random.default_rng(saat), flach=True), os.path.join(aus, "flach_%s.png" % v), "flach_%s" % v)
        platt.pack()
        mf = psx.export_material("flach_%s" % v, platt)
        for o in neu:
            o.data.materials.clear()
            o.data.materials.append(mf)
        psx.export_glb(obs + neu, os.path.join(aus, "flach_%s.glb" % v))
        dump = {t.name: {"pivot": [float(c) for c in t.pivot], "tris": dreiecke(o, t.pivot)} for t, o in zip(teile + [mark, core], obs + neu)}
        with open(os.path.join(aus, "teile_%s.json" % v), "w", encoding="utf-8") as f:
            json.dump(dump, f)
        tri = {o.name: len(o.data.polygons) for o in neu}
        figur = sum(len(o.data.polygons) for o in obs)
        print("MODELL %s: Rumpf %d -> %d, Zusatz %s = %d, Figur %d, zusammen %d Dreiecke"
              % (v, vorher, len(obs[0].data.polygons), tri, sum(tri.values()), figur, figur + sum(tri.values())))


if __name__ == "__main__":
    main()
