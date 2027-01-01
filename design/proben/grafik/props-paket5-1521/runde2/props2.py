"""Props Paket 5, Runde 2 (#1521): Spinnweben (zwei Fassungen), Fassstapel und Tonkrug zerbrochen, Schutthaufen heller.

Aufruf: blender --background --python-exit-code 1 --python props2.py [-- --nur spinnweben,spinnweben_bild,...]
Schreibt nur nach runde2/modell/; die angenommenen Modelle aus Runde 1 (../modell) bleiben unberuehrt. Nutzt die
Bausteine und Maler aus ../props.py.

spinnweben      Faeden als Geometrie (laeuft mit dem heutigen Shader)
spinnweben_bild ausgestanztes Netzbild mit harter Alphakante (braucht beim Einbau eine Zeile in assets/shaders/level.fs:
                Pixel mit Alpha unter 0,5 verwerfen)
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HIER))
sys.dont_write_bytecode = True
import props as P  # noqa: E402  (setzt auch den Pfad nach tools/models)
import psx  # noqa: E402
import prop_bausteine as PB  # noqa: E402
import prop_formen as F  # noqa: E402
import bruch_bausteine as BB  # noqa: E402
from prop_bausteine import Netz, lage, flach  # noqa: E402

MODELL = os.path.join(HIER, "modell")


def farbe(reihe, stufe):
    return np.array(P.PALETTE[reihe][stufe], np.uint8)


# ================================================================================================= Netz: gemeinsame Lage
# Eckstueck: Ursprung in der Raumecke an der Decke, Waende bei x = 0 und z = 0.
A = Vector((1.26, -0.02, 0.012))          # an der Wand z = 0 unter der Decke
B = Vector((0.012, -0.02, 1.26))          # an der Wand x = 0 unter der Decke
C = Vector((0.03, -1.27, 0.03))           # in der Wandkante unten
NORMALE = (B - A).cross(C - A).normalized()
if NORMALE.dot(Vector((1, -1, 1))) < 0:
    NORMALE = -NORMALE                    # zeigt in den Raum
NABE = A * 0.355 + B * 0.355 + C * 0.29 - NORMALE * 0.085


def rand_punkt(p, q, t, zug, schwer=0.0):
    """Rahmenfaden zwischen zwei Ankern: zur Nabe hin eingezogen, oben zusaetzlich durchhaengend."""
    m = p.lerp(q, t)
    w = 4 * t * (1 - t)
    return m.lerp(NABE, zug * w) + Vector((0, -schwer * w, 0))


def rahmen(je_kante=(4, 3, 3)):
    """Punkte auf dem Rahmen, in denen die Speichen enden (einmal herum)."""
    aus = []
    for (p, q, zug, schwer), k in zip(((A, B, 0.10, 0.075), (B, C, 0.17, 0.0), (C, A, 0.17, 0.0)), je_kante):
        aus += [rand_punkt(p, q, i / k, zug, schwer) for i in range(k)]
    return aus


def ringpunkt(fr, i, t):
    return NABE.lerp(fr[i % len(fr)], t)


def bogenmitte(a, b, t):
    """Fadenstueck zwischen zwei Speichen: zur Nabe gezogen (Zacken wie beim Radnetz) und etwas durchhaengend."""
    return a.lerp(b, 0.5).lerp(NABE, 0.13) + Vector((0, -0.012 - 0.022 * t, 0))


# ============================================================================================= Fassung A: Faeden
# Fahles Leinen: die hellste Prop-Reihe; kein Silber (gehoert dem Jaeger)
WEB_HELL, WEB_MITTE, WEB_MATT = ("Wachsleinen", 4), ("Ton", 6), ("Rusteisen", 6)


def band(n, pts, breite, tag, feld):
    """Flacher Faden in der Netzebene, von beiden Seiten: Vorder- und Rueckflaeche auf denselben Ecken (Regel 21;
    im Spiel verdeckt das Rueckseiten-Aussortieren jeweils eine)."""
    for a, b in zip(pts, pts[1:]):
        s = (b - a).cross(NORMALE).normalized() * (breite / 2)
        vorn = [a - s, b - s, b + s, a + s]
        if (vorn[1] - vorn[0]).cross(vorn[2] - vorn[0]).dot(NORMALE) < 0:
            vorn.reverse()
        k = n.neu()
        uv = [(0.0, 0.0), ((b - a).length, 0.0), ((b - a).length, breite), (0.0, breite)]
        n.flaeche(k, vorn, tag, feld, uv)
        n.flaeche(n.neu(), vorn[::-1], tag, feld, uv[::-1])


def spinnweben():
    n = Netz()
    n.gruppe("web")
    fr = rahmen()
    anz = len(fr)
    for i in range(anz):                                              # Rahmen und Speichen
        band(n, [fr[i], fr[(i + 1) % anz]], 0.027, "rahmen", flach(*WEB_HELL))
        band(n, [NABE, fr[i]], 0.022, "speiche", flach(*WEB_HELL))
    r = random.Random(7)
    loecher = {(1, 3), (2, 3), (6, 4), (7, 4), (8, 1), (4, 2)}         # (Feld, Ring): gerissen
    for ring, t in enumerate((0.17, 0.33, 0.50, 0.68, 0.85)):
        for i in range(anz):
            a, b = ringpunkt(fr, i, t), ringpunkt(fr, i + 1, t)
            if (i, ring) in loecher:
                ende = a + Vector((r.uniform(-0.03, 0.03), -0.11 - 0.02 * ring, r.uniform(-0.03, 0.03)))
                band(n, [a, a.lerp(ende, 0.5) + Vector((0.012, 0, -0.012)), ende], 0.017, "lose",
                     flach(*WEB_MITTE))
                continue
            band(n, [a, bogenmitte(a, b, t), b], 0.018, "ring", flach(*(WEB_MITTE if ring > 0 else WEB_HELL)))
    for p, laenge in ((fr[2], 0.30), (ringpunkt(fr, 6, 0.85), 0.34)):   # zwei lange lose Faeden
        band(n, [p, p + Vector((0.012, -laenge * 0.55, 0.0)), p + Vector((-0.006, -laenge, 0.008))], 0.017, "lose",
             flach(*WEB_MITTE))
    return n, {}, {}


# ============================================================================================= Fassung B: Netzbild
TEX = 128
E_U = (A - B).normalized()
E_V = NORMALE.cross(E_U).normalized()
if E_V.y < 0:
    E_V = -E_V


def ebene(p):
    d = p - NABE
    return d.dot(E_U), d.dot(E_V)


_ecken = [ebene(p) for p in (A, B, C)]
U0, U1 = min(u for u, _ in _ecken), max(u for u, _ in _ecken)
V0, V1 = min(v for _, v in _ecken), max(v for _, v in _ecken)
SEITE = max(U1 - U0, V1 - V0) * 1.02


def texel(p):
    u, v = ebene(p)
    return ((u - (U0 + U1) / 2) / SEITE + 0.5) * TEX, ((v - (V0 + V1) / 2) / SEITE + 0.5) * TEX      # Zeile 0 unten


def linie(bild, p, q, dick, rgb):
    (x0, y0), (x1, y1) = texel(p), texel(q)
    schritte = int(max(abs(x1 - x0), abs(y1 - y0)) * 2) + 1
    for k in range(schritte + 1):
        x, y = x0 + (x1 - x0) * k / schritte, y0 + (y1 - y0) * k / schritte
        for dx in range(dick):
            for dy in range(dick):
                ix, iy = int(math.floor(x - (dick - 1) / 2 + dx)), int(math.floor(y - (dick - 1) / 2 + dy))
                if 0 <= ix < TEX and 0 <= iy < TEX:
                    bild[iy, ix] = (*rgb, 255)


def netzbild():
    bild = np.zeros((TEX, TEX, 4), np.uint8)
    bild[..., :3] = farbe(*WEB_MITTE)
    hell, mittel, matt = farbe(*WEB_HELL), farbe(*WEB_MITTE), farbe(*WEB_MATT)
    fr = rahmen((6, 4, 4))
    anz = len(fr)
    r = random.Random(31)
    # Staubfetzen: nur in drei Feldern, damit es nicht wie eine Zielscheibe aussieht
    for i, k0, k1 in ((1, 1, 7), (6, 0, 5), (11, 2, 8)):
        for k in range(k0, k1):
            t = 0.05 + 0.026 * k
            linie(bild, ringpunkt(fr, i, t + r.uniform(-0.01, 0.01)), ringpunkt(fr, i + 1, t + r.uniform(-0.015, 0.015)), 1, matt)
    for i in range(anz):
        linie(bild, fr[i], fr[(i + 1) % anz], 2, hell)
        linie(bild, NABE, fr[i], 1 if i % 2 else 2, hell)
    loecher = {(2, 4), (3, 4), (3, 5), (9, 5), (10, 3), (12, 2), (7, 6), (8, 6), (0, 4), (5, 2)}
    ringe = (0.17, 0.27, 0.40, 0.50, 0.64, 0.74, 0.89)
    for ring, t in enumerate(ringe):
        for i in range(anz):
            a, b = ringpunkt(fr, i, t + r.uniform(-0.035, 0.035)), ringpunkt(fr, i + 1, t + r.uniform(-0.035, 0.035))
            if (i, ring) in loecher:
                linie(bild, a, a + Vector((0.01, -0.09, 0.01)), 1, mittel)
                continue
            m = bogenmitte(a, b, t)
            linie(bild, a, m, 1, mittel)
            linie(bild, m, b, 1, mittel)
    for p, laenge in ((fr[3], 0.26), (ringpunkt(fr, 9, 0.9), 0.20)):
        linie(bild, p, p + Vector((0.005, -laenge, 0.005)), 1, mittel)
    return bild


def netzbild_bauen(ordner):
    """Sechs Dreiecke (drei, von beiden Seiten) mit dem Netzbild; die Nabe liegt zur Ecke zurueck (Schuessel)."""
    os.makedirs(ordner, exist_ok=True)
    name = "spinnweben_bild"
    bild = netzbild()
    img = bpy.data.images.new(name, TEX, TEX, alpha=True)
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels = (bild.astype(np.float32) / 255).ravel()
    img.filepath_raw = os.path.join(ordner, name + ".png")
    img.file_format = "PNG"
    img.save()
    img.pack()

    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    rund = nt.nodes.new("ShaderNodeMath")
    rund.operation = "ROUND"                                          # glTF: alphaMode MASK, Schwelle 0,5
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tex.outputs["Alpha"], rund.inputs[0])
    nt.links.new(rund.outputs[0], bsdf.inputs["Alpha"])

    punkte, flaechen, uvs = [], [], []
    for p, q in ((A, B), (B, C), (C, A)):
        for rueck in (False, True):
            tri = [NABE, p, q]
            if (tri[1] - tri[0]).cross(tri[2] - tri[0]).dot(NORMALE) < 0:
                tri = [NABE, q, p]
            if rueck:
                tri = tri[::-1]
            o = len(punkte)
            punkte += [psx.G(v) for v in tri]
            flaechen.append((o, o + 1, o + 2))
            uvs += [tuple(c / TEX for c in texel(v)) for v in tri]
    me = bpy.data.meshes.new("web")
    me.from_pydata(punkte, [], flaechen)
    uv = me.uv_layers.new(name="UVMap")
    for i, q in enumerate(uvs):
        uv.data[i].uv = q
    me.materials.append(mat)
    ob = bpy.data.objects.new("web", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    psx.export_glb([ob], os.path.join(ordner, name + ".glb"))
    alle = [psx.to_game(v.co) for v in me.vertices]
    masse = [round(max(v[i] for v in alle) - min(v[i] for v in alle), 2) for i in range(3)]
    deckt = int((bild[..., 3] > 0).sum())
    z = {"name": name, "masse": masse, "unten": round(min(v.y for v in alle), 3), "dreiecke": len(flaechen),
         "atlas": [TEX, TEX], "ppm": round(TEX / SEITE, 1),
         "farben": len(np.unique(bild[bild[..., 3] > 0].reshape(-1, 4), axis=0)),
         "deckung_prozent": round(100 * deckt / TEX / TEX, 1), "knoten": {"web": len(flaechen)}}
    bpy.data.objects.remove(ob)
    return z


# ============================================================================================= Fassstapel zerbrochen
def stab(n, k, unten, oben, seed, daten=0, bauch=1.0):
    """Daube des angenommenen Fasses mit gezacktem Bruchende, innen rohes, helleres Holz, Bruch ganz hell."""
    winkel = P.daube_winkel(k)
    u = P.jitter(seed, [unten] * 3, 0.055) if unten > 0.001 else 0.0
    o = P.jitter(seed + 1, [oben] * 3, 0.055) if oben < 0.959 else 0.96
    winkel = [winkel[0], (winkel[1] + winkel[2]) / 2, winkel[3]]
    mitte = (winkel[0] + winkel[-1]) / 2
    halb = math.radians((winkel[-1] - winkel[0]) / 2)
    sehne = lambda g: math.cos(halb) / math.cos(math.radians(g - mitte))
    a, i, uv = BB.mantel(lambda y: P.FASS_REF - (P.FASS_REF - P.r_bei(y)) * bauch, winkel, u, o, 0.038, (0.0, 0.35, 0.68, 1.0), sehne, P.FASS_REF, P.FASS_START)
    v = len(n.flaechen)
    BB.schale(n, a, i, "fass", F.neu("daube"), "", flach("Altholz", 7), uv, daten=daten)
    for f in n.flaechen[v:]:
        if f["feld"] == ("feld", ""):
            f["feld"] = flach("Altholz", 5 if (k % 2) else 4)


def reif(n, y, grad0=0.0, grad1=360.0, daten=0, teile=12, r=None):
    """Eisenreif um die Fassachse: breiter als beim heilen Fass, damit er als Ring liest."""
    r = (P.r_bei(y) + 0.02) if r is None else r
    ganz = grad1 - grad0 >= 360.0                                       # geschlossen: keine Stirnflaechen an der Naht
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile if ganz else teile + 1)]
    a, i, uv = BB.mantel(lambda _: r, winkel, y - 0.032, y + 0.032, 0.022, (0.0, 1.0), None, r, grad0)
    BB.schale(n, a, i, "reif", F.neu("reif"), F.neu("reifi"), flach("Rusteisen", 4), uv, rundum=ganz, daten=daten)


def reif_maler(t):
    s = np.full(t.n, 3.4)
    s += 0.9 * (t.rauschen(17.0, 2) > 0.3)
    t.setzen(None, "Rusteisen", s)
    t.setzen(t.rauschen(9.0, 9) > 0.36, "Rost", 2.0)


def deckel(n, y0):
    """Ganzer Deckel mit Brandzeichen (im stehenden Fassraum bei y0 .. y0 + 0.03)."""
    n.scheibe(0.262, y0, y0 + 0.03, 10, Matrix.Identity(4), "fass", F.neu("deckel_ganz"), start=P.FASS_START,
              unten=("Altholz", 3), rand=("Altholz", 6))


HALB_GIER = -42.0


def daube_legen(n, x, z, gier, seite, unten, oben, seed, daten):
    """Lose Daube flach am Boden: seite -90 = Innenseite oben, 90 = Aussenseite oben, 0 = hochkant. Bauch betont."""
    v = len(n.flaechen)
    stab(n, 0, unten, oben, seed, daten=daten, bauch=2.2)
    punkte = [p for f in n.flaechen[v:] for p in f["pts"]]
    mitte = sum(punkte, Vector()) / len(punkte)
    nach_x = Vector((mitte.x, 0, mitte.z)).normalized().rotation_difference(Vector((1, 0, 0))).to_matrix().to_4x4()
    lege = Matrix.Rotation(math.radians(90), 4, "X") if seite == 0 else Matrix.Rotation(math.radians(seite), 4, "Z")
    BB.bewegen(n, v, Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(gier), 4, "Y") @ lege @ nach_x
               @ Matrix.Translation(-mitte))
    BB.aufsetzen(n, v)


def fass_zerbrochen():
    heil, _, _ = P.fassstapel()
    n = Netz()
    n.zone = BB.zone_von(heil)
    # 1) Halbes Fass: die vordere Haelfte mit Deckel und Zeichen, hinten rundum abgebrochen, ein Reif
    n.gruppe("barrel_left")
    v = len(n.flaechen)
    for k, ab in enumerate((0.74, 0.66, 0.46, 0.56, 0.36, 0.46, 0.38, 0.60, 0.50, 0.70)):
        stab(n, k, ab, 0.96, 110 + k, daten=k)
    deckel(n, 0.915)
    reif(n, 0.855, daten=1)
    BB.bewegen(n, v, Matrix.Translation((-0.34, 0, -0.02)) @ Matrix.Rotation(math.radians(HALB_GIER), 4, "Y")
               @ Matrix.Translation((0, 0, -0.17)) @ P.liege(0.0, P.FLACHSEITE - 0.012, 0.0))
    BB.aufsetzen(n, v)
    # 2) Lose Dauben: einmal Innenseite oben (Schale), einmal Aussenseite oben, einmal hochkant
    n.gruppe("barrel_right")
    for i, (gx, gz, gier, seite, ab, bis) in enumerate(((0.48, 0.36, 32, -90, 0.10, 0.90), (0.54, -0.08, -10, 90, 0.04, 0.80),
                                                        (0.22, -0.40, 24, 0, 0.12, 0.92))):
        daube_legen(n, gx, gz, gier, seite, ab, bis, 140 + i, 10 + i)
    # 3) Der zweite Reif liegt flach am Boden, eine Daube quer darueber
    n.gruppe("barrel_top")
    v = len(n.flaechen)
    reif(n, 0.0, daten=4, teile=14, r=0.27)
    BB.bewegen(n, v, Matrix.Translation((0.17, 0.033, 0.10)) @ Matrix.Rotation(math.radians(5), 4, "Z"))
    BB.aufsetzen(n, v)
    daube_legen(n, -0.10, 0.41, 86, -90, 0.28, 0.92, 173, 40)
    n.gruppe("chocks")
    for gx, gz in ((-0.63, -0.10), (0.62, -0.40)):
        v = len(n.flaechen)
        P.keil(n, gx, gz, -1 if gx < 0 else 1)
        BB.bewegen(n, v, Matrix.Identity(4))

    def keil_maler(t):
        t.setzen(None, "Altholz", 3.0 + 0.9 * (t.rauschen(14.0, 3) > 0.25))
        t.setzen(t.ny > 0.3, "Altholz", 4.6)

    return n, {"fass": P.fass_maler, "reif": reif_maler, "keil": keil_maler}, {}


# ================================================================================================ Tonkrug zerbrochen
def scherbe(n, grad0, grad1, unten, oben, daten, dicke=0.028, teile=3):
    """Dicke Scherbe aus der Krugwand mit hellen Bruchkanten."""
    winkel = [grad0 + (grad1 - grad0) * k / teile for k in range(teile + 1)]
    ys = [y for _, y in P.KRUG[1:9]]
    rs = [r for r, _ in P.KRUG[1:9]]
    a, i, uv = BB.mantel(lambda y: float(np.interp(y, ys, rs)), winkel, unten, oben, dicke, (0.0, 0.4, 0.7, 1.0), None,
                         0.19, P.KRUG_START)
    BB.schale(n, a, i, "krug", F.neu("scherbe"), F.neu("innen"), flach("Ton", 6), uv, daten=daten, tag_i="innen")


KRUG_GROSS = 1.15


def tonkrug_zerbrochen():
    heil, _, _ = P.tonkrug()
    n = Netz()
    x0, x1, z0, z1, hoch = BB.zone_von(heil)
    # breiter verteilt als der heile Krug und am Ende um KRUG_GROSS vergroessert, damit die Teile aus 6 m lesen
    n.zone = tuple(v / KRUG_GROSS for v in (x0 - 0.25, x1 + 0.25, z0 - 0.22, z1 + 0.22)) + (hoch,)
    n.gruppe("body")
    # Boden mit gezacktem Rand: hinten hoch, vorn niedrig, damit man hineinsieht
    v = len(n.flaechen)
    for a0, a1, o in ((216, 288, (0.19, 0.12, 0.16, 0.10)), (288, 360, (0.09, 0.12, 0.05, 0.07)),
                      (0, 72, (0.07, 0.035, 0.06, 0.04)), (72, 144, (0.04, 0.065, 0.04, 0.08)),
                      (144, 216, (0.09, 0.07, 0.13, 0.18))):
        scherbe(n, a0, a1, 0.0, list(o), a0)
    n.drehkoerper([(0.0, 0.0), (0.110, 0.0), (0.118, 0.014), (0.0, 0.022)], 10, lage(), "innen", "boden",
                  start=P.KRUG_START, r_ref=0.12)
    BB.bewegen(n, v, Matrix.Translation((-0.13, 0, 0.09)))
    # Grosse Bauchscherbe mit Glasurrand, Aussenseite oben
    v = len(n.flaechen)
    scherbe(n, 30, 140, [0.06, 0.035, 0.085, 0.05], [0.37, 0.40, 0.33, 0.36], 11)
    BB.legen(n, v, x=0.17, z=-0.11, gier=150, nick=-52, hoch=0.4, kippen=12.0, ruhen=False)
    # Zweite Scherbe liegt hohl nach oben: helles Inneres
    v = len(n.flaechen)
    scherbe(n, 150, 240, [0.05, 0.085, 0.045, 0.075], [0.30, 0.27, 0.33, 0.26], 12)
    BB.legen(n, v, x=-0.23, z=-0.11, gier=-20, nick=92, hoch=0.4)
    # Hals mit Henkel: liegt flach, die Muendung zeigt nach vorn
    v = len(n.flaechen)
    n.drehkoerper([(0.0, 0.392), (0.052, 0.362), (0.100, 0.330), (0.092, 0.350), (0.064, 0.386), (0.060, 0.430),
                   (0.094, 0.478), (0.070, 0.484), (0.046, 0.440), (0.0, 0.440)], 10, lage(), "krug", "hals",
                  start=P.KRUG_START, r_ref=0.19)
    for i, f in enumerate(n.flaechen[v:]):
        if i < 20:
            f["feld"] = flach("Tiefe", 0) if i < 10 else flach("Ton", 5)
    n.rohr([(-0.062, 0.458, 0), (-0.158, 0.474, 0), (-0.220, 0.394, 0), (-0.216, 0.300, 0), (-0.150, 0.262, 0)],
           [0.026, 0.031, 0.031, 0.029, 0.027], 5, "henkel", "henkel")
    BB.legen(n, v, x=0.17, z=0.13, gier=35, nick=84, roll=0, hoch=0.4)
    for i, (gx, gz, w, g) in enumerate(((0.34, 0.02, 200, 20), (-0.32, 0.12, 310, 130), (0.02, -0.19, 80, -70))):
        v = len(n.flaechen)
        scherbe(n, w, w + 46, [0.15, 0.17, 0.15, 0.18], [0.25, 0.24, 0.27, 0.23], 20 + i, teile=3)
        BB.legen(n, v, x=gx, z=gz, gier=g, nick=88 if i % 2 else -86, hoch=0.35)
    BB.bewegen(n, 0, Matrix.Scale(KRUG_GROSS, 4))
    n.zone = tuple(v * KRUG_GROSS for v in n.zone[:4]) + (hoch,)

    _, maler, _ = P.tonkrug()

    def innen(t):
        s = np.full(t.n, 4.2)
        s += 0.9 * (t.rauschen(17.0, 3) > 0.3) - 0.9 * (t.rauschen(11.0, 5) > 0.35)
        t.setzen(None, "Ton", s)

    def henkel(t):
        t.setzen(None, "Altholz", 2.8 + 0.9 * (t.rauschen(19.0, 14) > 0.3))
        t.setzen(t.ny > 0.45, "Altholz", 5.4)

    maler["innen"], maler["henkel"] = innen, henkel
    return n, maler, {}


# ==================================================================================================== Bauen
STUECKE = {"spinnweben": spinnweben, "fassstapel_zerbrochen": fass_zerbrochen, "tonkrug_zerbrochen": tonkrug_zerbrochen,
           "schutthaufen": P.schutthaufen}
SPREIZ, SPREIZ_MITTE = 1.8, 9.0                                        # Schutt: Stufen der Reihe Stein


def abheben(ordner, name):
    """Nur die Textur: Stein-Stufen gespreizt, helle Flaechen heller, Schatten dunkler. Das Netz bleibt das angenommene."""
    bild = bpy.data.images[name]
    a = np.array(bild.pixels[:], np.float32).reshape(-1, 4)
    rgb = np.round(a[:, :3] * 255).astype(int)
    stein = np.array(P.PALETTE["Stein"], int)
    neu = rgb.copy()
    for i in range(1, len(stein)):                                     # Stufe 0 (Fugenschwarz) bleibt
        ziel = int(round(SPREIZ_MITTE + (i - SPREIZ_MITTE) * SPREIZ + 1.0))
        neu[np.all(rgb == stein[i], axis=1)] = stein[max(1, min(len(stein) - 1, ziel))]
    a[:, :3] = neu / 255
    bild.pixels = a.ravel()
    bild.filepath_raw = os.path.join(ordner, name + ".png")
    bild.file_format = "PNG"
    bild.save()
    bild.pack()
    return len(np.unique(neu, axis=0))


def bauen(name, ordner):
    netz, maler, _ = STUECKE[name]()
    if name.endswith("_zerbrochen"):
        ueber = BB.ausserhalb(netz)
        if ueber > 0.0005:
            print("WARNUNG %s ragt %.3f m aus der Zone" % (name, ueber))
    os.makedirs(ordner, exist_ok=True)
    z = PB.bauen(netz, name, P.PALETTE, maler, ordner, boden=name != "spinnweben", max_farben=32, exportieren=False)
    if name == "schutthaufen":
        z["farben"] = abheben(ordner, name)
    psx.export_glb(z["objekte"], os.path.join(ordner, name + ".glb"))
    for o in z.pop("objekte"):
        bpy.data.objects.remove(o)
    return z


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = argv[argv.index("--ordner") + 1] if "--ordner" in argv else MODELL
    alle = list(STUECKE) + ["spinnweben_bild"]
    nur = argv[argv.index("--nur") + 1].split(",") if "--nur" in argv else alle
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liste = []
    for name in nur:
        z = netzbild_bauen(ordner) if name == "spinnweben_bild" else bauen(name, ordner)
        print("MODELL %s masse=%s unten=%s dreiecke=%d atlas=%s ppm=%.1f farben=%d knoten=%s" % (
            name, z["masse"], z["unten"], z["dreiecke"], z["atlas"], z["ppm"], z["farben"], z["knoten"]))
        liste.append(z)
    pfad = os.path.join(ordner, "kennzahlen.json")
    alt = {}
    if os.path.exists(pfad):
        alt = {e["name"]: e for e in json.load(open(pfad, encoding="utf-8"))}
    alt.update({z["name"]: z for z in liste})
    PB.kennzahlen_schreiben([alt[n] for n in alle if n in alt], pfad)


if __name__ == "__main__":
    main()
