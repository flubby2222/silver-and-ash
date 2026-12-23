"""Probestueck Brunnen "Sirius' Relief", Ueberarbeitung (Issue #1410), Schritt 2: Entwurf A "Vier Hunde" ausgearbeitet.

Geometrie aus brunnen_formen.py, eine Textur 128 x 256 (Richtwert 64 Pixel je Meter, nur Farben der Hauptpalette), die
Schattierung je Texel aus dem Modell gerechnet und in Palettenstufen gemalt. Das Wasser haelt sich an das Schema des
Spiels (WellOfSiriusLook): Wasserflaechen ruecken je Bild um 1/4, Faelle um 1/8 der Texturbreite weiter, vier Bilder.

Aufruf (Wurzelverzeichnis, TEMP auf einen eigenen Ordner):
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/runde1/brunnen.py -- <ausgabeordner>
Schreibt brunnen_bereit.glb, brunnen_verbraucht.glb und textur.png. Die Bilder macht ansichten.py.
"""

import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
from brunnen_formen import (G, RAMPS, V, Part, figur_hund, kopf_ausguss, lathe, neue_szene, richtung, strahl,  # noqa: E402
                            wasser_kegel)
import bmesh  # noqa: E402
import bpy  # noqa: E402
import numpy as np  # noqa: E402
import psx  # noqa: E402
import textur_bausteine as TB  # noqa: E402
from mathutils import Vector  # noqa: E402

W, H, D = 128, 256, 64.0              # Atlas und Pixel je Meter
SEED = 1410

# ---------------------------------------------------------------- Masse (Spiel-Achsen, Meter)

BECKEN = [(0, 0, None), (0.97, 0, "boden"), (0.97, 0.12, "stufe"), (0.87, 0.14, "stufe_oben"), (0.87, 0.22, "plinthe"),
          (0.78, 0.30, "kehle"), (0.76, 0.60, "wand"), (0.85, 0.69, "unterschnitt"), (0.85, 0.79, "rand"),
          (0.82, 0.81, "fase"), (0.67, 0.81, "rand_oben"), (0.64, 0.40, "innen"), (0, 0.36, "grund")]
PFEILER = [(0, 0.30, None), (0.27, 0.30, "boden"), (0.27, 0.46, "fuss"), (0.17, 0.54, "fuss_oben"), (0.155, 1.01, "schaft"),
           (0.35, 1.17, "schale_bauch"), (0.42, 1.27, "schale_lippe"), (0.42, 1.35, "schale_rand"), (0.35, 1.36, "schale_oben"),
           (0.32, 1.28, "schale_innen"), (0.14, 1.28, "schale_grund"), (0.13, 1.49, "hals"), (0.24, 1.56, "platte_unten"),
           (0.24, 1.63, "platte"), (0, 1.63, "platte_oben")]
SPIEGEL, SPIEGEL_SCHALE = 0.755, 1.325
KOPF_R, KOPF_Y, KOPF_S = 0.27, 1.21, 1.25
HUND_Y, HUND_H = 1.63, 0.724
HUND_S = HUND_H / 0.67

# ---------------------------------------------------------------- Aufteilung des Atlas (Pixel, y von unten)

WASSER = (0, 0, 32, 24)               # Bild 0; Bilder 1 bis 3 je 32 px weiter rechts
FALL = (0, 24, 16, 52)                # Bild 0; Bilder 1 bis 3 je 16 px weiter rechts
FIGUR = (0, 148, 76, 224)             # Quadrat fuer Hund und Hundekopf (Blender-Abwicklung)
SPALTEN = {"becken0": (0, 52, 48), "becken1": (48, 52, 48), "pfeiler0": (77, 148, 26), "pfeiler1": (103, 148, 25)}
GRUND = (96, 52, 32, 40)
DUNKEL = (126, 128)                   # ein dunkler Texel fuer unsichtbare Unterseiten

TAGS, FELD = [], {}                   # Flaechenname -> Nummer; (Name, Variante) -> (x, y, Breite, Laenge) in Pixeln


def rauschen(P, frequenz, seed=0, oktaven=1):
    """Rauschen im Raum, 0 bis 1."""
    return TB.rauschen3(P, frequenz, seed, oktaven) * 0.5 + 0.5


def tag_nr(name):
    if name not in TAGS:
        TAGS.append(name)
    return TAGS.index(name)


def bandlagen():
    """Jedem Band des Drehkoerpers sein Feld geben: Baender uebereinander, wie sie am Stein aufeinander folgen."""
    for v in (0, 1):
        x, y, b = SPALTEN["becken%d" % v]
        for (r0, y0, _), (r1, y1, name) in zip(BECKEN, BECKEN[1:]):
            if name in ("boden", "grund"):
                continue
            l = math.hypot((r1 - r0) * math.cos(math.pi / 8), y1 - y0) * D
            FELD[(name, v)] = (x, y, b, l)
            y += l
    x, y, b = SPALTEN["pfeiler0"]
    for (r0, y0, _), (r1, y1, name) in zip(PFEILER, PFEILER[1:]):
        if name == "boden":
            continue
        l = math.hypot((r1 - r0) * math.cos(math.pi / 8), y1 - y0) * D
        if y + l > H - 0.5:
            x, y, b = SPALTEN["pfeiler1"]
        FELD[(name, 0)] = (x, y, b, l)
        y += l


bandlagen()


def band_uv(profil, varianten):
    """UV fuer lathe: jede Seite flach abgewickelt (Trapez in echter Groesse), mittig im Feld ihres Bandes."""
    start = {name: (r0, y0) for (r0, y0, _), (r1, y1, name) in zip(profil, profil[1:])}

    def uv(tag, ecken, k):
        a = math.radians(22.5) + 2 * math.pi * (k + 0.5) / 8
        quer, aussen = V(math.cos(a), 0, -math.sin(a)), V(math.sin(a), 0, math.cos(a))
        if tag == "boden":
            return [((DUNKEL[0] + 0.5) / W, (DUNKEL[1] + 0.5) / H)] * len(ecken)
        if tag == "grund":
            x, y, b, h = GRUND
            return [((x + b / 2 + p.dot(quer) * D * 0.94) / W, (y + h - 1 - p.dot(aussen) * D) / H) for p in ecken]
        x, y, b, l = FELD[(tag, k % 2 if varianten == 2 else 0)]
        r0, y0 = start[tag]
        c = math.cos(math.pi / 8)
        aus = []
        for p in ecken:
            t = math.hypot(p.dot(aussen) - r0 * c, p.y - y0) * D
            aus.append(((x + b / 2 + p.dot(quer) * D) / W, (y + min(max(t, 0.25), l - 0.25)) / H))
        return aus
    uv.seite = True
    return uv


def tags_setzen(part, flaechen, name):
    lay = part.bm.faces.layers.int.get("tag") or part.bm.faces.layers.int.new("tag")
    for f in flaechen:
        f[lay] = tag_nr(name)


def lathe_mit_tags(part, profil, varianten):
    lay = part.bm.faces.layers.int.get("tag") or part.bm.faces.layers.int.new("tag")
    neu = lathe(part, profil, band_uv(profil, varianten))
    for i, f in enumerate(neu):
        f[lay] = tag_nr(profil[1 + i // 8][2])


# ---------------------------------------------------------------- Modell

def sektor_uv(massstab=1.0):
    """Wasserspiegel: jeder Achtelsektor (Strahlachse bis Diagonale) zeigt dasselbe Feld, gespiegelt: u nach aussen, v quer."""
    x0, y0, x1, y1 = WASSER

    def uv(ecken):
        m = sum(ecken, V(0, 0, 0)) / len(ecken)
        w = math.degrees(math.atan2(m.x, m.z)) % 90
        achse = math.floor((math.degrees(math.atan2(m.x, m.z)) + 45) / 90) * 90
        o, q = richtung(achse)
        assert 0 < w < 90
        return [((x0 + 0.3 + p.dot(o) * massstab / 0.62 * (x1 - x0 - 0.6)) / W,
                 (y0 + 0.3 + abs(p.dot(q)) * massstab / 0.47 * (y1 - y0 - 0.6)) / H) for p in ecken]
    return uv


def figur_abwickeln(coll, mat):
    """Hund und ein Hundekopf: automatische Abwicklung in das Quadrat FIGUR. Liefert zwei Objekte."""
    eins = {"x": (0, 0, 1, 1)}
    teile = []
    for name in ("hund", "ausguss"):
        p = Part(name, (0, 0, 0), eins)
        nr = {}
        if name == "hund":
            vorher = 0
            lay = p.bm.faces.layers.int.new("tag")

            def fuer(glied):
                def uv(ecken):
                    nr.setdefault("folge", []).append(glied)
                    return [(0, 0)] * len(ecken)
                return uv
            figur_hund(p, HUND_Y, HUND_H, fuer)
            for f, g in zip(p.bm.faces, nr["folge"]):
                f[lay] = tag_nr("hund_" + g)
        else:
            lay = p.bm.faces.layers.int.new("tag")
            kopf_ausguss(p, 0, KOPF_R, KOPF_Y, "x", "x", KOPF_S)
            for f in p.bm.faces:
                f[lay] = tag_nr("ausguss")
        teile.append(p.build(coll, mat, smooth=False))
    TB.uv_atlas(teile, gewichte={"hund": 1.0, "ausguss": 1.0}, rand=0.016)
    x0, y0, x1, y1 = FIGUR
    for ob in teile:
        d = ob.data.uv_layers.active.data
        a = np.empty(len(d) * 2)
        d.foreach_get("uv", a)
        a = a.reshape(-1, 2)
        a[:, 0] = (x0 + a[:, 0] * (x1 - x0)) / W
        a[:, 1] = (y0 + a[:, 1] * (y1 - y0)) / H
        d.foreach_set("uv", a.ravel())
        d_name = ob.data.uv_layers.active.name
        ob.data.uv_layers[d_name].name = "UVMap"
    return teile


def verbinden(ziel, andere):
    bpy.ops.object.select_all(action="DESELECT")
    for o in [ziel] + andere:
        o.select_set(True)
    bpy.context.view_layer.objects.active = ziel
    bpy.ops.object.join()
    return ziel


def modell(coll, mat, nass=True):
    """Alle Teile als Objekte: body, column und (nass) water_basin, water_bowl1, falls. Knotennamen wie im Spiel."""
    body, col = Part("body", (0, 0, 0), {}), Part("column", (0, 0, 0), {})
    lathe_mit_tags(body, BECKEN, 2)
    lathe_mit_tags(col, PFEILER, 1)
    objs = [body.build(coll, mat, smooth=False), col.build(coll, mat, smooth=False)]
    for o in objs:
        o.data.uv_layers.active.name = "UVMap"
    hund, kopf = figur_abwickeln(coll, mat)
    koepfe = [kopf]
    for k in (1, 2, 3):
        c = kopf.copy()
        c.data = kopf.data.copy()
        coll.objects.link(c)
        c.rotation_euler = (0, 0, math.radians(90 * k))
        koepfe.append(c)
    bpy.context.view_layer.update()
    for c in koepfe:
        c.data.transform(c.matrix_world)
        c.matrix_world.identity()
    objs[1] = verbinden(objs[1], [hund] + koepfe)
    if nass:
        wb, w1, f = Part("water_basin", (0, 0, 0), {}), Part("water_bowl1", (0, 0, 0), {}), Part("falls", (0, 0, 0), {})
        wasser_kegel(wb, 0.66, SPIEGEL, 0.45, sektor_uv())
        wasser_kegel(w1, 0.342, SPIEGEL_SCHALE, 1.285, sektor_uv(1.0))
        x0, y0, x1, y1 = FALL
        for k in range(4):
            strahl(f, 90 * k, 0.48, 1.138, SPIEGEL - 0.01, 0.175, ((x0 + 0.2) / W, (y0 + 0.2) / H, (x1 - 0.2) / W, (y1 - 0.2) / H),
                   weit=0.055, fuss=1.5, tiefe=0.05)
        def schleier(tag, ecken, k):                         # Quelle unter dem Podest: Schleier rundum in die Schale
            a = math.radians(22.5) + 2 * math.pi * (k + 0.5) / 8
            quer = V(math.cos(a), 0, -math.sin(a))
            return [((x0 + 8 + p.dot(quer) * 84) / W, (y0 + 0.2 + max(0.0, p.y - 1.315) * 68) / H) for p in ecken]
        schleier.seite = True
        lathe(f, [(0, 1.315, None), (0.225, 1.315, "s"), (0.205, 1.530, "s"), (0, 1.530, "s")], schleier)
        for p in (wb, w1, f):
            o = p.build(coll, mat, smooth=False)
            o.data.uv_layers.active.name = "UVMap"
            objs.append(o)
    return objs


# ---------------------------------------------------------------- Schattierung je Texel

def rastern(objs):
    """Je Texel Ort, Normale und Flaechenname (zuletzt gezeichnete Seite gewinnt: gleiche Seiten teilen sich ein Feld)."""
    P, N, T = np.zeros((H, W, 3)), np.zeros((H, W, 3)), np.full((H, W), -1)
    for ob in objs:
        me = ob.data
        me.calc_loop_triangles()
        tag = me.attributes["tag"].data
        uvl = me.uv_layers["UVMap"].data
        def kardinal(tri):                                   # Seiten mit Ausguss zuerst: das Feld zeigt danach die freie Seite
            m = sum((me.vertices[v].co for v in tri.vertices), Vector()) / 3
            w = math.degrees(math.atan2(m.x, m.y)) % 90
            return not 22.5 < w < 67.5
        for tri in sorted(me.loop_triangles, key=lambda t: -kardinal(t)) if ob.name.startswith("column") else me.loop_triangles:
            q = np.array([(uvl[l].uv[0] * W - 0.5, uvl[l].uv[1] * H - 0.5) for l in tri.loops])
            p = np.array([tuple(me.vertices[v].co) for v in tri.vertices])
            den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
            if abs(den) < 1e-9:
                continue
            x0, x1 = max(0, math.floor(q[:, 0].min())), min(W - 1, math.ceil(q[:, 0].max()))
            y0, y1 = max(0, math.floor(q[:, 1].min())), min(H - 1, math.ceil(q[:, 1].max()))
            X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
            a = ((q[1, 1] - q[2, 1]) * (X - q[2, 0]) + (q[2, 0] - q[1, 0]) * (Y - q[2, 1])) / den
            b = ((q[2, 1] - q[0, 1]) * (X - q[2, 0]) + (q[0, 0] - q[2, 0]) * (Y - q[2, 1])) / den
            c = 1 - a - b
            m = (a > -0.02) & (b > -0.02) & (c > -0.02)
            P[Y[m], X[m]] = np.stack([a[m], b[m], c[m]], 1) @ p
            N[Y[m], X[m]] = tuple(tri.normal)
            T[Y[m], X[m]] = tag[tri.polygon_index].value
    return P, N, T


def verdeckung(objs, P, N, T, strahlen=40, weite=0.28):
    """Umgebungsverdeckung und Schlagschatten (Licht schraeg von oben, rundum) je Texel, gegen Modell und Fussboden."""
    from mathutils.bvhtree import BVHTree
    vs, fs = [(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [(0, 1, 2), (0, 2, 3)]
    for ob in objs:
        o = len(vs)
        vs += [tuple(v.co) for v in ob.data.vertices]
        ob.data.calc_loop_triangles()
        fs += [tuple(o + i for i in t.vertices) for t in ob.data.loop_triangles]
    baum = BVHTree.FromPolygons(vs, fs)
    HK = TB._halbkugel(strahlen)
    ao, sch = np.zeros((H, W)), np.zeros((H, W))
    for y, x in zip(*np.nonzero(T >= 0)):
        n, p = N[y, x], P[y, x]
        t = np.cross(n, (1.0, 0, 0) if abs(n[0]) < 0.9 else (0, 1.0, 0))
        t /= np.linalg.norm(t)
        b = np.cross(n, t)
        o = Vector(p + n * 0.004)
        s = 0.0
        for d in HK[:, :1] * t + HK[:, 1:2] * b + HK[:, 2:] * n:
            hit = baum.ray_cast(o, Vector(d), weite)
            if hit[0] is not None:
                s += 1.0 - 0.6 * hit[3] / weite
        ao[y, x] = s / strahlen
        flach = np.array((n[0], n[1], 0.0))                 # Licht von oben und von der Seite, zu der die Flaeche schaut
        l = np.linalg.norm(flach)
        flach = flach / l if l > 0.05 else np.zeros(3)
        treffer = 0
        for neig in (0.25, 0.45, 0.7):
            d = Vector(tuple(flach * neig + np.array((0, 0, 1.0)))).normalized()
            treffer += d.dot(Vector(tuple(n))) <= 0 or baum.ray_cast(o, d, 0.45)[0] is not None
        sch[y, x] = treffer / 3
    return ao, sch


# ---------------------------------------------------------------- Malerei: Steinstufen als Kommazahl

STERN = """
.......o.......
.......o.......
.......o.......
...o..oox..o...
....o.oox.x....
.....ooxxx.....
...oooooxxxx...
oooooooOxxxxxxx
...xxxxxoooo...
.....xxxoo.....
....x.xxo.o....
...x..xxo..o...
.......x.......
.......x.......
.......x.......
""".split()                                                              # Hundsstern: o belichtete, x abgewandte Facette


def stern(ix, iy):
    """Relief des Sterns ueber ganze Pixel (Mitte 0, 0): 0 ausserhalb, +1 belichtet, -1 abgewandt."""
    aus = np.zeros(ix.shape)
    for z, zeile in enumerate(STERN):
        for x, c in enumerate(zeile):
            if c != ".":
                aus[(ix == x - 7) & (iy == 7 - z)] = -1 if c == "x" else 1
    return aus


def feld_koordinaten(name, v):
    """Pixelgitter eines Feldes: Ausschnitt im Atlas, dx (von der Mitte), t (ab Unterkante), Laenge."""
    x, y, b, l = FELD[(name, v)]
    y0, y1 = int(round(y)), int(round(y + l))
    X, Y = np.meshgrid(np.arange(x, x + b) + 0.5 - (x + b / 2), np.arange(y0, y1) - y0)
    return (slice(y0, y1), slice(x, x + b)), X, Y, y1 - y0


def malen_stein(P, N, T):
    """Grundstufe je Texel ohne Schattierung: gehauener Stein, Relief, Fugen, Spuren des Wassers."""
    grund = {"stufe": 7.6, "stufe_oben": 8.6, "plinthe": 8.2, "kehle": 8.8, "wand": 8.6, "unterschnitt": 8.2, "rand": 9.8, "fase": 11.4,
             "rand_oben": 10.2, "innen": 7.4, "grund": 4.6, "fuss": 8.0, "fuss_oben": 9.0, "schaft": 8.6, "schale_bauch": 8.8,
             "schale_lippe": 9.2, "schale_rand": 10.0, "schale_oben": 11.0, "schale_innen": 6.5, "schale_grund": 5.5, "hals": 8.8,
             "platte_unten": 8.6, "platte": 10.0, "platte_oben": 9.6, "ausguss": 10.4, "hund_rumpf": 10.6, "hund_kopf": 11.0,
             "hund_ohr": 10.6, "hund_lauf": 10.8, "hund_keule": 10.8, "boden": 2.0}
    S = np.zeros((H, W))
    for name, g in grund.items():
        if name in TAGS:
            S[T == TAGS.index(name)] = g
    flach = P.reshape(-1, 3)
    grob = rauschen(flach, 5.0, SEED, 2).reshape(H, W)
    fein = rauschen(flach, 22.0, SEED + 1).reshape(H, W)
    S += (grob - 0.5) * 3.2                                              # ruhige Flecken: Verwitterung
    S -= 1.6 * (fein > 0.80)                                             # Poren und Scharten
    S += 0.8 * (fein < 0.16)

    def auf(name, v, fn):
        s, X, Y, l = feld_koordinaten(name, v)
        S[s] = fn(S[s], X, Y, l)

    def breite(name, v, Y, l, profil):
        i = [p[2] for p in profil].index(name)
        r0, r1 = profil[i - 1][0], profil[i][0]
        return (r0 + (r1 - r0) * (Y + 0.5) / l) * math.sin(math.pi / 8) * D

    scharte = rauschen(flach, 9.0, SEED + 2).reshape(H, W)
    for (name, v) in FELD:                                               # Grate: helle Kante an jeder Ecke, stellenweise ausgebrochen
        s, X, Y, l = feld_koordinaten(name, v)
        profil = BECKEN if name in [p[2] for p in BECKEN] else PFEILER
        kante = np.abs(X) > breite(name, v, Y, l, profil) - 1.15
        S[s] += kante * np.where(scharte[s] > 0.60, -1.4, 1.3)
        if name in ("stufe", "plinthe", "rand", "platte", "schale_rand", "fuss"):
            oben = Y == l - 1
            S[s] += oben * np.where(scharte[s] > 0.66, -1.5, 1.6)

    for v in (0, 1):
        def wand(a, X, Y, l, v=v):
            halb = 15.0
            innen = (np.abs(X) < halb) & (Y >= 3) & (Y < l - 2)
            a = np.where(innen, a - 1.2, a)                              # vertieftes Feld
            a = np.where((np.abs(X) < halb) & (Y == l - 3), a - 2.6, a)     # Schatten der Oberkante
            a = np.where((np.abs(X) < halb) & (Y == 2), a + 2.2, a)         # Licht auf der Unterkante
            a = np.where((Y >= 3) & (Y < l - 2) & (np.abs(X - halb) < 0.6), a + 1.2, a)
            a = np.where((Y >= 3) & (Y < l - 2) & (np.abs(X + halb) < 0.6), a - 1.6, a)
            if v == 1:                                                   # Seiten unter den Ausguessen: der Hundsstern
                ix, iy = np.floor(X), Y - l // 2
                f, rand = stern(ix, iy), stern(ix - 1, iy + 1)
                a = np.where((f == 0) & (rand != 0), a - 2.0, a)         # Schatten unter dem Relief
                a = np.where(f > 0, 14.0, np.where(f < 0, 10.6, a))
            return a
        auf("wand", v, wand)

        def rand_band(a, X, Y, l):                                       # Wulst ueber einer Hohlkehle
            return a + np.where(Y == 1, -3.2, np.where(Y == 0, -0.6, np.where(Y == l - 2, 0.8, 0.0)))
        auf("rand", v, rand_band)

        def oben(a, X, Y, l, v=v):
            if v == 0:                                                   # Stossfuge der Randsteine
                a = np.where(np.abs(X) < 0.6, 3.0, a)
            return a
        for n in ("rand_oben", "fase"):
            auf(n, v, oben)
        auf("rand", v, oben)

        def stufe(a, X, Y, l, v=v):
            return np.where(np.abs(X - (6 if v else -9)) < 0.6, a - 4.0, a)
        for n in ("stufe", "stufe_oben"):
            auf(n, v, stufe)

        def innen(a, X, Y, l):
            hoehe = 0.81 - (Y + 0.5) / l * 0.41                          # Band laeuft von oben nach unten
            a = np.where(np.abs(hoehe - SPIEGEL + 0.012) < 0.017, a + 3.2, a)    # Kalkrand am Wasserspiegel
            return np.where(hoehe < SPIEGEL - 0.03, a - 1.6 - 1.5 * (SPIEGEL - hoehe), a)
        auf("innen", v, innen)

    def pfeifen(a, X, Y, l):                                             # Pfeifen (runde Zungen) am Schalenbauch
        w = breite("schale_bauch", 0, Y, l, PFEILER)
        ph = (X / np.maximum(w, 1)) * 1.5
        z = np.abs((ph + 0.5) % 1.0 - 0.5) * 2
        a = np.where(z > 0.70, a - 2.6, a + 1.4 * (1 - z))
        return np.where(Y >= l - 2, a + 0.6, a)
    auf("schale_bauch", 0, pfeifen)

    def lippe(a, X, Y, l):
        return np.where(Y == 0, a - 2.4, a)
    auf("schale_lippe", 0, lippe)

    def kanne(a, X, Y, l):                                               # eine Hohlkehle je Seite des Schafts
        m = (Y > 2) & (Y < l - 3)
        a = np.where(m & (np.abs(X + 0.5) < 1.1), a - 2.2, a)
        return np.where(m & (np.abs(X - 1.5) < 0.6), a + 1.6, a)
    auf("schaft", 0, kanne)
    x, y, b, h = GRUND                                                   # trockener Grund: Schlamm mit Rissen, helle Raender
    s = (slice(y, y + h), slice(x, x + b))
    netz = rauschen(P[s].reshape(-1, 3), 7.0, SEED + 5).reshape(h, b)
    S[s] = np.where(np.abs(netz - 0.5) < 0.045, 2.0, S[s] + 1.0 * (np.abs(netz - 0.5) < 0.12))

    # Hund und Ausguesse: Augen, Nase, Halsband mit Stern, Maulspalt - ueber den Ort am Modell
    gx, gy, gz = P[..., 0], P[..., 2], -P[..., 1]                        # Spiel-Achsen
    hk = T == TAGS.index("hund_kopf")
    ax, up = np.array((0, math.sin(math.radians(16)), math.cos(math.radians(16)))), np.array((0, math.cos(math.radians(16)), -math.sin(math.radians(16))))
    gx, gy, gz = gx / HUND_S, HUND_Y + (gy - HUND_Y) / HUND_S, gz / HUND_S      # Grundmass des Hundes
    ky, kz = gy - 2.13, gz - 0.015
    t, u = ky * ax[1] + kz * ax[2], ky * up[1] + kz * up[2]
    S[hk & (np.hypot(t - 0.066, u - 0.018) < 0.014)] = 2.5               # Augen
    S[hk & (t > 0.183) & (u > -0.012)] = 3.5                                            # Nase
    S[hk & (np.abs(u + 0.013 - (t - 0.1) * 0.05) < 0.010) & (t > 0.085) & (np.abs(gx) > 0.012)] = 5.0      # Maulspalt
    rumpf = T == TAGS.index("hund_rumpf")
    S[rumpf & (np.abs(gy - 2.035 - (gz - 0.02) * 0.25) < 0.014)] = 5.2     # Halsband
    S[rumpf & (gy > 1.92) & (gy < 1.99) & (gz > 0.05) & (np.abs(gx) < 0.016)] += 2.0   # Brustbein
    lauf = T == TAGS.index("hund_lauf")
    S[lauf & (gy < 1.665) & (gz > 0.13) & (np.abs(np.abs(gx) - 0.056) % 0.024 < 0.006)] -= 3.0     # Zehen
    aus = T == TAGS.index("ausguss")
    gx, gy, gz = P[..., 0], P[..., 2], -P[..., 1]
    laengs = np.maximum(np.abs(gx), np.abs(gz))
    quer = np.minimum(np.abs(gx), np.abs(gz))
    tl = laengs - KOPF_R
    hoch = gy - KOPF_Y + tl * 0.247
    S[aus & (np.hypot(tl - 0.122, hoch - 0.055) < 0.017) & (quer > 0.02)] = 2.0                    # Augen
    S[aus & (tl > 0.238) & (hoch > 0.004)] = 4.5                                                   # Nase
    S[aus & (hoch < -0.02) & (N[..., 2] > 0.3) & (tl > 0.0)] = 3.0                                  # Rachen (Oberseite Unterkiefer)
    return S


def moos_maske(P, N, T, ao):
    """Wenig Moos (Haut/Knochen 1 bis 3): am Fuss, in feuchten Fugen, am Wasserrand innen; nie auf dem Hund."""
    flach = P.reshape(-1, 3)
    n = rauschen(flach, 6.0, SEED + 7, 2).reshape(H, W) * 0.7 + rauschen(flach, 26.0, SEED + 8).reshape(H, W) * 0.3
    y = P[..., 2]
    neigung = 0.20 * np.clip(1 - y / 0.35, 0, 1) + 0.16 * np.clip(ao - 0.25, 0, 0.5) / 0.5 + 0.05 * (N[..., 2] > 0.5)
    ok = np.zeros((H, W), bool)
    for name in ("stufe", "stufe_oben", "plinthe", "kehle", "wand", "unterschnitt", "innen", "fuss", "fuss_oben", "schale_bauch", "rand_oben"):
        ok |= T == TAGS.index(name)
    mitte = (T == TAGS.index("wand")) & (np.minimum(np.abs(P[..., 0]), np.abs(P[..., 1])) < 0.15)
    ok &= ~mitte                                                         # der Stern bleibt frei
    innen = T == TAGS.index("innen")
    neigung = np.where(innen, 0.10 + 0.14 * (y < SPIEGEL - 0.03), neigung)
    m = ok & (n < 0.25 + neigung * 0.60)
    stufe = np.where(ao > 0.45, 1, 2) + (n < 0.21 + neigung * 0.45)
    return m, np.clip(stufe, 1, 3)


# ---------------------------------------------------------------- Wasser

MUENZEN = ((19, 18), (18, 8))                                 # Mitte im Sektorfeld (Pixel)


def malen_wasser(k):
    """Bild k des Achtelsektors: Ringe laufen vom Aufprall des Strahls weg, Schaum in der Mitte, Muenzen am Grund."""
    x0, y0, x1, y1 = WASSER
    X, Y = np.meshgrid(np.arange(x1 - x0) + 0.5, np.arange(y1 - y0) + 0.5)
    aussen, quer = X / (x1 - x0) * 0.62, Y / (y1 - y0) * 0.47
    d = np.hypot(aussen - 0.545, quer)
    welle = np.sin(2 * math.pi * (d / 0.150 - k / 4)) * np.exp(-d / 0.45)
    gegen = np.sin(2 * math.pi * (np.hypot(aussen - 0.30, quer - 0.62) / 0.21 + k / 4)) * 0.22
    s = 4.15 + 1.25 * welle + gegen
    s -= 1.0 * (np.hypot(aussen, quer) < 0.20) + 0.5 * (np.hypot(aussen, quer) < 0.25)                    # Schatten am Pfeiler
    st = np.clip(np.round(s), 2, 6).astype(int)
    rng = np.random.default_rng(SEED + 20 + k)
    schaum = d + (rng.random(d.shape) - 0.5) * 0.05
    st[schaum < 0.135] = 6
    st[schaum < 0.095] = 7
    img = np.array(RAMPS["Stoff"], float)[st]
    gold = np.array(RAMPS["Messing/Gold"], float)
    form = {(-1, 1): 6, (0, 1): 5, (-2, 0): 6, (-1, 0): 6, (0, 0): 5, (1, 0): 4, (-2, -1): 5, (-1, -1): 5, (0, -1): 4, (1, -1): 3,
            (-1, -2): 3, (0, -2): 3}                                     # Scheibe 4 x 4 ohne Ecken, Licht von links oben
    for i, (mx, my) in enumerate(MUENZEN):
        for (dx, dy), g in form.items():
            blitz = (k + i) % 4 == 0 and (dx, dy) in ((-1, 1), (-2, 0), (-1, 0))
            if st[my + dy, mx + dx] < 6:
                img[my + dy, mx + dx] = gold[7 if blitz else g]
    return img


def malen_fall(k):
    """Bild k des Strahls: Straehnen laufen je Bild 7 Pixel nach unten (Periode 28), oben geschlossen, unten Schaum."""
    x0, y0, x1, y1 = FALL
    b, h = x1 - x0, y1 - y0
    rng = np.random.default_rng(SEED + 40)
    muster = np.full((h, b), 6)
    for x in range(b):
        r = abs(x + 0.5 - b / 2) / (b / 2)
        a = int(rng.integers(0, h))
        for i in range(int(rng.integers(5, 10))):
            muster[(a + i) % h, x] = 7
        a = int(rng.integers(0, h))
        for i in range(int(rng.integers(3, 8))):
            muster[(a + i) % h, x] = 5 if r < 0.8 else 4
    img = np.stack([muster[(y + 7 * k) % h] for y in range(h)])
    img[:, [0, b - 1]] = np.minimum(img[:, [0, b - 1]], 5)
    rng = np.random.default_rng(SEED + 50 + k)
    unten = np.arange(h)[:, None] + rng.integers(0, 3, (h, b))
    img = np.where(unten < 5, 7, img)
    return np.array(RAMPS["Stoff"], float)[img]


# ---------------------------------------------------------------- Zusammensetzen

def textur(objs, mit_schatten=True, werte=None):
    stein = [o for o in objs if o.name.split(".")[0] in ("body", "column")]
    P, N, T, ao, sch = werte
    S = malen_stein(P, N, T)
    moos, moosstufe = moos_maske(P, N, T, ao)
    if mit_schatten:
        verd = np.clip(0.75 * ao + 0.30 * sch, 0, 1)
        S = TB.schattieren(S, verd, TB.verlauf(N[..., 2], 0.5, 0.9), tief=5.2, hell=0.7, schwelle=0.12, spanne=0.62)
        moosstufe = np.where(verd > 0.45, 1, moosstufe)
    st = np.clip(np.round(S), 1, 13).astype(int)
    img = np.array(RAMPS["Stein"], float)[st]
    img[moos] = np.array(RAMPS["Haut/Knochen"], float)[moosstufe[moos]]
    belegt = T >= 0
    img = TB.ausbluten(img, belegt, 3)
    img[~belegt & (img.sum(-1) == 0)] = RAMPS["Stein"][1]
    for k in range(4):
        x0, y0, x1, y1 = WASSER
        img[y0:y1, x0 + 32 * k:x1 + 32 * k] = malen_wasser(k)
        x0, y0, x1, y1 = FALL
        img[y0:y1, x0 + 16 * k:x1 + 16 * k] = malen_fall(k)
    img[DUNKEL[1] - 1:DUNKEL[1] + 2, DUNKEL[0] - 1:DUNKEL[0] + 2] = RAMPS["Stein"][1]
    return img


def bauen(coll, nass=True, mit_schatten=True, pfad=None):
    """Modell mit fertiger Textur in die Szene legen. Liefert (Objekte, Blender-Bild)."""
    leer = bpy.data.materials.new("leer")
    objs = modell(coll, leer, nass)
    stein = objs[:2]
    P, N, T = rastern(stein)
    ao, sch = verdeckung(stein, P, N, T)
    img = textur(objs, mit_schatten, (P, N, T, ao, sch))
    bild = psx.save_image("well_of_sirius", img, pfad or os.path.join(os.environ.get("TEMP", "."), "brunnen_textur.png"))
    mat = psx.export_material("well_of_sirius", bild)
    for o in objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
        if "tag" in o.data.attributes:
            o.data.attributes.remove(o.data.attributes["tag"])
        o["parent"] = ""
        o["smooth"] = False
    return objs, bild


def main():
    aus = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else HERE
    os.makedirs(aus, exist_ok=True)
    for nass, name in ((True, "bereit"), (False, "verbraucht")):
        objs, _ = bauen(neue_szene(), nass, True, os.path.join(aus, "textur.png"))
        psx.export_glb(objs, os.path.join(aus, "brunnen_%s.glb" % name))
        for o in objs:
            k = [psx.to_game(v.co) for v in o.data.vertices]
            print("TEIL %-11s %-11s %4d Dreiecke  y %.2f bis %.2f  r %.3f" % (
                name, o.name, len(o.data.polygons), min(p.y for p in k), max(p.y for p in k), max(math.hypot(p.x, p.z) for p in k)))


if __name__ == "__main__":
    main()
