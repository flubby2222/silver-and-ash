"""Brunnen "Sirius' Relief" (Issue #438, Name seit #716; Dateinamen bleiben well_of_sirius_*): achteckiges Becken mit Hundsstern,
Pfeiler mit Schale, Sims und Quellstein-Spitze, vier Speier; bereit (mit Wasser) und verbraucht (trocken).

Erzeuger fuer das Spiel (Issue #1423). Uebergabe aus dem Probestueck design/proben/grafik/brunnen-1410/brunnen.py und
brunnen_formen.py (Runde 3, Commit 85979232, vom Menschen am 2026-12-23 abgenommen). Bereinigt: nur diese Fassung, ohne die
abgelehnte Hunde-Fassung, ohne Probebilder. Geometrie, Textur und Seed sind unveraendert: Vergleich mit den Dateien der
Probe mit tools/models/glb_vergleichen.py (nur der Bildname in der Datei unterscheidet sich). Zwei Laeufe liefern
bitgleiche Dateien.

Aufruf (aus dem Repository-Wurzelverzeichnis), danach python tools/models/checksums.py:
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background -t 2 --python tools/models/well_of_sirius.py

Alles per Skript, nichts heruntergeladen. Spiel-Achsen (x seitlich, y oben, z vorn), Meter. Ursprung: Mitte am Boden.
Achteckig, Sockel-Umkreis 0,97 m, 2,30 m hoch. Erzeugt nach assets/models/:
  well_of_sirius_bereit.glb      Teile body, column, falls, water_basin, water_bowl1 (978 Dreiecke)
  well_of_sirius_verbraucht.glb  Teile body, column (662 Dreiecke): trockenes Becken ohne Muenzen
  well_of_sirius.png             der Atlas (128 x 256, nur Farben der Hauptpalette), in beiden glb eingebettet
Alle Teile fest, ohne Eltern, Drehpunkt im Ursprung.

Wasser-Animation: Die Wasser-Teile (water_*) zeigen Bild 0 des Felds WASSER, die Faelle (falls) Bild 0 des Felds FALL und der
Muenzgruppen. Die Bilder 1 bis 3 liegen im Atlas jeweils rechts daneben (Wasser: 32 px = 1/4 der Breite je Bild, Faelle und
Muenzgruppen: 16 px = 1/8). Das Spiel verschiebt die u-Koordinate dieser Teile alle 150 ms um ein Bild (WellOfSiriusLook im
Core). Die Muenzen unter Wasser sind auf die Wasserflaeche gemalt.
"""

import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import psx  # noqa: E402
import textur_bausteine as TB  # noqa: E402
from mathutils import Vector  # noqa: E402
from psx import G, V, Part  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT_DIR = os.path.join(ROOT, "assets", "models")

with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as _f:
    _PAL = json.load(_f)
RAMPS = {r["name"]: r["farben"] for r in _PAL["grund"] + _PAL["akzent"]}

W, H, D = 128, 256, 64.0              # Atlas und Pixel je Meter
SEED = 1410


# ---------------------------------------------------------------- Bauteile

def neue_szene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    psx.MATS.clear()
    coll = bpy.data.collections.new("Brunnen")
    bpy.context.scene.collection.children.link(coll)
    return coll


def richtung(grad):
    a = math.radians(grad)
    return V(math.sin(a), 0, math.cos(a)), V(math.cos(a), 0, -math.sin(a))


def eck(r, y, k, n, rot):
    a = math.radians(rot) + 2 * math.pi * k / n
    return V(r * math.sin(a), y, r * math.cos(a))


def lathe(part, profil, uv, n=8, rot=22.5):
    """Geschlossener Drehkoerper: profil [(Radius, Hoehe, Name der Flaeche bis hierher)], r = 0 ist ein Pol.
    uv(tag, ecken) -> UV je Ecke; bei uv.seite=True bekommt uv zusaetzlich die Seitennummer."""
    bm, cache = part.bm, {}
    geschlossen = profil[0][:2] == profil[-1][:2]

    def vert(r, y, k):
        key = (round(y, 5),) if r < 1e-6 else (k % n, round(r, 5), round(y, 5))
        if key not in cache:
            cache[key] = bm.verts.new(G(eck(r, y, k, n, rot) - part.pivot))
        return cache[key]

    neu = []
    for (r0, y0, _), (r1, y1, tag) in zip(profil, profil[1:]):
        for k in range(n):
            cs = [(r0, y0, k), (r0, y0, k + 1), (r1, y1, k + 1), (r1, y1, k)]
            if r0 < 1e-6:
                cs = [cs[0], cs[2], cs[3]]
            elif r1 < 1e-6:
                cs = cs[:3]
            pts = [eck(r, y, kk, n, rot) for r, y, kk in cs]
            uvs = uv(tag, pts, k) if getattr(uv, "seite", False) else uv(tag, pts)
            neu.append(part._face([vert(*c) for c in cs], uvs))
    bmesh.ops.recalc_face_normals(bm, faces=neu)
    assert geschlossen or (profil[0][0] == 0 and profil[-1][0] == 0)
    return neu


def koerper(part, polys, uv):
    """Geschlossener Koerper aus Vielecken (auch nicht konvex): Ecken je Koerper verschmolzen, Normalen nach aussen."""
    cache, neu = {}, []
    for q in polys:
        vs = []
        for p in q:
            key = tuple(round(c, 5) for c in p)
            if key not in cache:
                cache[key] = part.bm.verts.new(G(p - part.pivot))
            vs.append(cache[key])
        neu.append(part._face(vs, uv(q)))
    bmesh.ops.recalc_face_normals(part.bm, faces=neu)
    return neu


def speier(part, grad, uv, uv_loch):
    """Gotischer Speier ohne Figur: offene Rinne am Schalenrand, unten ein Kiel, vorn aufgeweitet; dahinter ein Spitzbogen-Loch
    im Rand, aus dem das Wasser kommt. uv(ecken) -> UV-Liste, uv_loch ebenso. Liefert (Flaechen des Speiers, Flaechen des Lochs)."""
    o, q = richtung(grad)

    def ring(w, wi, oben, mitte, kiel, grund):
        """Neun Ecken; oben, mitte, kiel, grund: (Radius, Hoehe)."""
        def p(x, rh):
            return q * x + o * rh[0] + V(0, rh[1], 0)
        return [p(-w, oben), p(-w, mitte), p(0, kiel), p(w, mitte), p(w, oben), p(wi, oben), p(wi * 0.75, grund), p(-wi * 0.75, grund), p(-wi, oben)]

    rr = [ring(*r) for r in SPEIER]
    polys = [[a[k], a[(k + 1) % 9], b[(k + 1) % 9], b[k]] for a, b in zip(rr, rr[1:]) for k in range(9)]
    for r in (rr[0], rr[-1]):
        polys += [[r[0], r[1], r[7], r[8]], [r[4], r[5], r[6], r[3]], [r[1], r[2], r[3], r[6], r[7]]]
    a = koerper(part, polys, uv)
    vorn, tief = 0.394, o * 0.36 + V(0, 1.31, 0)
    bogen = [q * x + o * vorn + V(0, y, 0) for x, y in ((-0.044, 1.275), (0.044, 1.275), (0.044, 1.318), (0, 1.352), (-0.044, 1.318))]
    b = koerper(part, [bogen] + [[bogen[i], bogen[(i + 1) % 5], tief] for i in range(5)], uv_loch)
    return a, b


SPEIER = [(0.082, 0.052, (0.37, 1.338), (0.35, 1.250), (0.28, 1.140), (0.37, 1.284)),       # halbe Breite, halbe Rinne, dann
          (0.064, 0.046, (0.455, 1.318), (0.460, 1.244), (0.430, 1.182), (0.455, 1.270)),   # (Radius, Hoehe) von Oberkante,
          (0.086, 0.060, (0.528, 1.306), (0.545, 1.244), (0.515, 1.190), (0.552, 1.254))]   # Seitenknick, Kiel, Rinnengrund


def helm(part, stufen, uv):
    """Facettierte Spitze: Quadrat mit gefasten Ecken, stufen [(halbe Breite, halbe Breite der Hauptseite, Hoehe)], zuletzt der
    Pol (0, 0, Hoehe). uv(ecken, stufe, seite) mit Seite 0 bis 7 (gerade = Hauptseite, Winkel 45 * seite)."""
    def ecken(a, c, y):
        return [V(x, y, z) for x, z in ((-c, a), (c, a), (a, c), (a, -c), (c, -a), (-c, -a), (-a, -c), (-a, c))]
    rr = [ecken(*s) for s in stufen[:-1]]
    pol = V(0, stufen[-1][2], 0)
    polys, wo = [list(reversed(rr[0]))], [(None, 0)]
    for i, r in enumerate(rr):
        for k in range(8):
            k2 = (k + 1) % 8
            polys.append([r[k], r[k2], pol] if i == len(rr) - 1 else [r[k], r[k2], rr[i + 1][k2], rr[i + 1][k]])
            wo.append((i, k))
    lauf = iter(wo)
    return koerper(part, polys, lambda ps: uv(ps, *next(lauf)))


def muenze(part, grad, r, y, gross, dreh, uv_mitte, uv_radius, uv_rand):
    """Liegende Muenze: Sechseck, 8 mm ueber dem Untergrund, darunter spitz zulaufend (steckt unsichtbar im Untergrund).
    uv_mitte/uv_radius (u, v): Ausschnitt der Praegung, uv_rand: dunkler Texel fuer die Kante."""
    m = richtung(grad)[0] * r + V(0, y, 0)
    e = [m + eck(gross, 0.008, k, 6, dreh) for k in range(6)]
    oben = [(uv_mitte[0] + uv_radius[0] * math.sin(math.pi * k / 3), uv_mitte[1] + uv_radius[1] * math.cos(math.pi * k / 3)) for k in range(6)]
    lauf = iter([oben] + [[uv_rand] * 3] * 6)
    return koerper(part, [e] + [[e[k], e[(k + 1) % 6], m - V(0, 0.02, 0)] for k in range(6)], lambda ps: next(lauf))


def strahl_bahn(part, grad, bahn, rect):
    """Wasser entlang einer Bahn [(Radius, Hoehe, halbe Breite, Tiefe nach aussen, Tiefe nach innen, Anteil)]: rautenfoermiger
    Querschnitt senkrecht zur Bahn. rect: UV-Rechteck, u quer ueber die Vorderseite, v einmal ueber die ganze Laenge (oben =
    Anfang), je Punkt nach seinem Anteil (0 bis 1)."""
    o, q = richtung(grad)
    u0, v0, u1, v1 = rect
    rr, vs = [], []
    for i, (r, y, w, t, hinten, anteil) in enumerate(bahn):
        a, b = bahn[max(0, i - 1)], bahn[min(len(bahn) - 1, i + 1)]
        dr, dy = b[0] - a[0], b[1] - a[1]
        l = math.hypot(dr, dy)
        n = o * (-dy / l) + V(0, dr / l, 0)                                  # nach aussen und oben
        c = o * r + V(0, y, 0)
        rr.append([c - q * w, c + n * t, c + q * w, c - n * hinten])
        vs.append(v1 + (v0 - v1) * anteil)
    um = (u0, (u0 + u1) / 2, u1, (u0 + u1) / 2)
    uvs, polys = [], []
    for i in range(len(rr) - 1):
        for k in range(4):
            k2 = (k + 1) % 4
            polys.append([rr[i][k], rr[i][k2], rr[i + 1][k2], rr[i + 1][k]])
            uvs.append([(um[k], vs[i]), (um[k2], vs[i]), (um[k2], vs[i + 1]), (um[k], vs[i + 1])])
    for i in (0, len(rr) - 1):
        polys.append(rr[i])
        uvs.append([(um[k], vs[i]) for k in range(4)])
    lauf = iter(uvs)
    return koerper(part, polys, lambda ps: next(lauf))


def wasser_flicken(part, ecken, tief, uv):
    """Flaches Vieleck knapp ueber dem Wasserspiegel, darunter spitz zulaufend (steckt unsichtbar im Wasserkoerper)."""
    mitte = sum(ecken, V(0, 0, 0)) / len(ecken) - V(0, tief, 0)
    return koerper(part, [ecken] + [[a, b, mitte] for a, b in zip(ecken, ecken[1:] + ecken[:1])], uv)


def wasser_kegel(part, r, y, y_tief, uv, n=8, rot=22.5):
    """Wasserspiegel als flacher Kegel nach unten (der Kegel steckt unsichtbar im Stein, spart Seiten und Boden)."""
    rand = [eck(r, y, k, n, rot) for k in range(n)]
    oben, unten = V(0, y, 0), V(0, y_tief, 0)
    polys = [[oben, rand[i], rand[(i + 1) % n]] for i in range(n)] + [[unten, rand[(i + 1) % n], rand[i]] for i in range(n)]
    return koerper(part, polys, uv)


# ---------------------------------------------------------------- Masse (Spiel-Achsen, Meter)

BECKEN = [(0, 0, None), (0.97, 0, "boden"), (0.97, 0.12, "stufe"), (0.87, 0.14, "stufe_oben"), (0.87, 0.22, "plinthe"),
          (0.78, 0.30, "kehle"), (0.76, 0.60, "wand"), (0.85, 0.69, "unterschnitt"), (0.85, 0.79, "rand"),
          (0.82, 0.81, "fase"), (0.67, 0.81, "rand_oben"), (0.64, 0.40, "innen"), (0, 0.36, "grund")]
PFEILER = [(0, 0.30, None), (0.27, 0.30, "boden"), (0.27, 0.46, "fuss"), (0.17, 0.54, "fuss_oben"), (0.155, 1.01, "schaft"),
           (0.35, 1.17, "schale_bauch"), (0.42, 1.27, "schale_lippe"), (0.42, 1.35, "schale_rand"), (0.35, 1.36, "schale_oben"),
           (0.32, 1.28, "schale_innen"), (0.14, 1.28, "schale_grund"), (0.13, 1.49, "hals"), (0.255, 1.575, "platte_unten"),
           (0.255, 1.655, "platte"), (0.200, 1.725, "sims_fase"), (0, 1.725, "platte_oben")]
SPIEGEL, SPIEGEL_SCHALE = 0.755, 1.325
HELM = [(0.166, 0.118, 1.73), (0.148, 0.104, 1.90), (0, 0, 2.30)]      # Spitze: halbe Breite, halbe Hauptseite, Hoehe
BAHN = [(0.386, 1.302, 0.040, 0.014, 0.010, 0), (0.480, 1.289, 0.044, 0.014, 0.010, 0.15), (0.553, 1.268, 0.056, 0.018, 0.012, 0.27),
        (0.566, 1.190, 0.070, 0.032, 0.028, 0.38), (0.555, 0.850, 0.088, 0.046, 0.054, 0.80),
        (0.550, 0.796, 0.108, 0.052, 0.068, 0.86), (0.545, 0.742, 0.165, 0.062, 0.110, 1)]     # Rinne, Kante, Fall, Schaumfuss
AUFSCHLAG = 0.525                     # Radius, um den der Schaum im Becken liegt

# ---------------------------------------------------------------- Aufteilung des Atlas (Pixel, y von unten)

WASSER = (0, 0, 32, 64)               # Bild 0; Bilder 1 bis 3 je 32 px weiter rechts
FALL = (0, 64, 16, 92)                # Bild 0; Bilder 1 bis 3 je 16 px weiter rechts
FIGUR = (49, 196, 77, 224)            # Speier (Blender-Abwicklung)
SPALTEN = {"becken0": (0, 92, 48), "becken1": (48, 92, 48), "pfeiler0": (77, 190, 26), "pfeiler1": (103, 188, 25)}
GRUND = (96, 92, 32, 40)
DUNKEL = (126, 168)                   # ein dunkler Texel fuer unsichtbare Unterseiten
MUENZ_FELD = (100, 160)
GRUPPEN = {"gross": (64, 64, 16, 28), "klein": (0, 234, 16, 22)}       # Muenzen unter Wasser: Bild 0; Bilder 1 bis 3 je 16 px weiter rechts
GRUPPEN_D = 80.0                      # Pixel je Meter in diesen Feldern
GRUPPEN_ORT = {"gross": (0.395, -0.165), "klein": (0.165, 0.395)}      # Mitte im halben Becken (m): nach aussen, laengs
HELM_FELD = {0: (0, 190, 16), 1: (16, 190, 8), 2: (24, 190, 16), 3: (40, 190, 8)}      # Haupt- und Fasenseite, zwei Varianten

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
    # passt nicht mehr in die Saeulenspalte, sonst laege sie auf der Schalenlippe
    FELD[("platte_oben", 0)] = (98, 138, 26, FELD[("platte_oben", 0)][3])
    felder = sorted(FELD.items())
    for i, (n0, (x0, y0, b0, l0)) in enumerate(felder):
        for n1, (x1, y1, b1, l1) in felder[i + 1:]:
            frei = x0 + b0 <= x1 or x1 + b1 <= x0 or y0 + l0 <= y1 + 1e-6 or y1 + l1 <= y0 + 1e-6
            assert frei, "Felder ueberlappen: %s %s" % (n0, n1)


bandlagen()


# ---------------------------------------------------------------- Modell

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

# Winkel, Radius, halbe Breite, Drehung: frei verstreut, abseits der Aufschlaege; dann die zwei auf dem Beckenrand
MUENZEN_RAND = ((56, 0.715, 0.033, 20), (205, 0.700, 0.031, 47))


def muenzen_legen(coll, mat):
    """Die zwei trockenen Muenzen auf dem Beckenrand. Die im Wasser sind gemalt (malen_gruppe)."""
    p = Part("muenzen", (0, 0, 0), {})
    fx, fy = MUENZ_FELD
    for grad, rad, gross, dreh in MUENZEN_RAND:
        muenze(p, grad, rad, 0.81, gross, dreh, ((fx + 4) / W, (fy + 4) / H), (3.9 / W, 3.9 / H), ((fx + 5.5) / W, (fy + 0.5) / H))
    ob = p.build(coll, mat, smooth=False)
    ob.data.uv_layers.active.name = "UVMap"
    return ob


def gruppen_legen(part):
    """Muenzgruppen unter Wasser: Ausschnitte des Wasserspiegels mit feinerem Bild, je Gruppe zweimal (gegenueber gedreht).
    Sie gehoeren zu falls, weil ihre Bilder wie dort 16 px auseinander liegen."""
    laengs, aussen = richtung(22.5)
    for name, (x, y, b, h) in GRUPPEN.items():
        ma, ml = GRUPPEN_ORT[name]
        for s in (1, -1):
            ecken, uvs = [], []
            for i, j in ((0, 0), (1, 0), (1, 1), (0, 1)):
                a, l = ma + (i - 0.5) * b / GRUPPEN_D, ml + (j - 0.5) * h / GRUPPEN_D
                ecken.append((aussen * a + laengs * l) * s + V(0, SPIEGEL + 0.003, 0))
                uvs.append(((x + 0.02 + i * (b - 0.04)) / W, (y + 0.02 + j * (h - 0.04)) / H))
            lauf = iter([uvs] + [[uvs[k], uvs[(k + 1) % 4], uvs[k]] for k in range(4)])
            wasser_flicken(part, ecken, 0.02, lambda ps: next(lauf))


def halb_uv(ecken):
    """Wasserspiegel in zwei Haelften (Schnitt durch zwei Ecken des Achtecks): v entlang des Schnitts, u nach aussen. Die zweite
    Haelfte ist die erste um 180 Grad gedreht, nicht gespiegelt; das Wasserbild ist am Schnitt punktsymmetrisch, also nahtlos."""
    x0, y0, x1, y1 = WASSER
    m = sum(ecken, V(0, 0, 0)) / len(ecken)
    laengs, aussen = richtung(22.5)
    if m.dot(aussen) < 0:
        laengs, aussen = -laengs, -aussen
    return [((x0 + 0.3 + max(0.0, p.dot(aussen)) / HALB_U * (x1 - x0 - 0.6)) / W,
             (y0 + 0.3 + (p.dot(laengs) / HALB_V + 1) / 2 * (y1 - y0 - 0.6)) / H) for p in ecken]


HALB_U, HALB_V = 0.665, 0.665                                            # Reichweite des Wasserfelds (m) nach aussen und laengs


def helm_uv(ecken, stufe, seite):
    """Spitze: Haupt- und Fasenseiten senkrecht abgewickelt, gegenueberliegende Seiten teilen sich ein Feld."""
    if stufe is None:
        return [((DUNKEL[0] + 0.5) / W, (DUNKEL[1] + 0.5) / H)] * len(ecken)
    x, y, b = HELM_FELD[seite % 4]
    quer = richtung(45 * seite)[1]
    return [((x + b / 2 + 0.5 + p.dot(quer) * D) / W, (y + (p.y - HELM[0][2]) * D * 1.03) / H) for p in ecken]


def ohne_uv(ecken):
    return [(0, 0)] * len(ecken)


def speier_abwickeln(coll, mat):
    """Ein Speier: automatische Abwicklung in das Quadrat FIGUR."""
    p = Part("ausguss", (0, 0, 0), {})
    p.bm.faces.layers.int.new("tag")                     # vor den Flaechen: eine neue Ebene macht sie ungueltig
    a, b = speier(p, 0, ohne_uv, ohne_uv)                # die UVs setzt gleich die Abwicklung
    tags_setzen(p, a, "speier")
    tags_setzen(p, b, "loch")
    ob = p.build(coll, mat, smooth=False)
    TB.uv_atlas([ob], gewichte={"ausguss": 1.0}, rand=0.016)
    x0, y0, x1, y1 = FIGUR
    d = ob.data.uv_layers.active.data
    a = np.empty(len(d) * 2)
    d.foreach_get("uv", a)
    a = a.reshape(-1, 2)
    a[:, 0] = (x0 + a[:, 0] * (x1 - x0)) / W
    a[:, 1] = (y0 + a[:, 1] * (y1 - y0)) / H
    d.foreach_set("uv", a.ravel())
    ob.data.uv_layers[ob.data.uv_layers.active.name].name = "UVMap"
    return ob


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
    kopf = speier_abwickeln(coll, mat)
    h = Part("helm", (0, 0, 0), {})
    h.bm.faces.layers.int.new("tag")
    flaechen = helm(h, HELM, helm_uv)
    tags_setzen(h, flaechen[:1], "boden")
    tags_setzen(h, flaechen[1:], "spitze")
    spitze = h.build(coll, mat, smooth=False)
    spitze.data.uv_layers.active.name = "UVMap"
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
    objs[1] = verbinden(objs[1], [spitze] + koepfe)
    if nass:
        wb, w1, f = Part("water_basin", (0, 0, 0), {}), Part("water_bowl1", (0, 0, 0), {}), Part("falls", (0, 0, 0), {})
        wasser_kegel(wb, 0.66, SPIEGEL, 0.45, halb_uv)
        wasser_kegel(w1, 0.342, SPIEGEL_SCHALE, 1.285, halb_uv)
        x0, y0, x1, y1 = FALL
        rect = ((x0 + 0.2) / W, (y0 + 0.2) / H, (x1 - 0.2) / W, (y1 - 0.2) / H)
        for k in range(4):
            strahl_bahn(f, 90 * k, BAHN, rect)
        gruppen_legen(f)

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
             "platte_unten": 8.6, "platte": 10.0, "platte_oben": 9.6,
             "speier": 10.0, "loch": 1.6, "spitze": 10.4, "sims_fase": 11.0, "boden": 2.0}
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
        return np.maximum(a, 8.4) - 1.0 * (Y == 0)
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

    malen_spitze(S, P, N, T, scharte)
    return S


def malen_spitze(S, P, N, T, scharte):
    """Quellstein-Spitze: Grate als helle Kanten, Spuren von Regen; Speier: nasse Rinne, dunkles Loch, helle Lippe."""
    sp = T == TAGS.index("spitze")
    for seite, (x, y, b) in HELM_FELD.items():
        hoch = slice(y, y + int(round((HELM[-1][2] - HELM[0][2]) * D * 1.03)))
        s = (hoch, slice(x, x + b))
        X, Y = np.meshgrid(np.arange(b) - b / 2, np.arange(hoch.stop - hoch.start) + 0.5)
        hoehe = HELM[0][2] + Y / D / 1.03
        halb = [c if seite % 2 == 0 else (a - c) / math.sqrt(2) for a, c, _ in HELM]
        w = np.interp(hoehe, [z[2] for z in HELM], halb) * D
        m = sp[s]
        if seite % 2 == 0:
            S[s] += m * (np.abs(X) > w - 1.2) * np.where(scharte[s] > 0.62, -1.2, 1.5)
            S[s] += m * ((np.abs(hoehe - HELM[1][2]) < 0.009) * 1.8 - (hoehe < HELM[1][2] - 0.009) * 1.0)      # Knick: helle Kante, Trommel darunter dunkler
        else:
            S[s] -= m * 2.2                                              # Fasen dunkler: die Kanten lesen sich aus der Ferne
        S[s] -= m * (hoehe < HELM[0][2] + 0.03) * 1.6                    # Fuge ueber dem Sims
    aus = T == TAGS.index("speier")
    gx, gy, gz = np.abs(P[..., 0]), P[..., 2], np.abs(P[..., 1])
    laengs, quer = np.maximum(gx, gz), np.minimum(gx, gz)
    S[aus & (N[..., 2] > 0.8) & (gy < 1.29) & (quer < 0.055)] = 5.0                       # Rinnengrund, nass
    S[aus & (N[..., 2] > 0.8) & (gy > 1.30)] += 1.6                      # Oberkante der Wangen
    S[aus & (laengs > 0.515) & (N[..., 2] < 0.8) & (quer > 0.03)] += 1.0        # Stirn
    S[aus & (quer < 0.012) & (N[..., 2] < 0)] += 1.8                      # Kielgrat


def moos_maske(P, N, T, ao):
    """Wenig Moos (Haut/Knochen 1 bis 3): am Fuss, in feuchten Fugen, am Wasserrand innen."""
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

MUENZE = """
..2222..
.223333.
22334433
22344333
23343334
23333344
.333344.
..4444..
""".split()                                                              # Muenze: 2 hell .. 4 dunkel, Licht von links oben, flache Praegung


def malen_wasser_frei(k):
    """Bild k des halben Beckens: ruhige, unregelmaessige Wellen (Hoehenlinien eines Rauschens wandern), Unruhe und Schaum nur
    um die zwei Aufschlaege. Liefert die Stufen der Reihe Stoff."""
    x0, y0, x1, y1 = WASSER
    X, Y = np.meshgrid(np.arange(x1 - x0) + 0.5, np.arange(y1 - y0) + 0.5)
    aussen, laengs = X / (x1 - x0) * HALB_U, (Y / (y1 - y0) * 2 - 1) * HALB_V

    def rau(f, seed):                                                    # punktsymmetrisch: am Schnitt der Haelften nahtlos
        a = np.stack([aussen, laengs, np.zeros_like(aussen)], -1).reshape(-1, 3)
        return (rauschen(a, f, seed, 2) + rauschen(-a, f, seed, 2)).reshape(X.shape) / 2
    d = np.full(X.shape, 9.0)
    for w in (90 - 22.5, 180 - 22.5):                                    # Aufschlaege der Strahlen in dieser Haelfte
        c, t = math.cos(math.radians(w)), math.sin(math.radians(w))
        d = np.minimum(d, np.hypot(aussen * t + laengs * c - AUFSCHLAG, (aussen * c - laengs * t) * 0.78))
    mitte = np.hypot(aussen, laengs)
    phase = rau(3.2, SEED + 60) * 3.5 + k / 4
    welle = np.sin(2 * math.pi * phase)
    s = 4.05 + 0.62 * welle + 1.3 * np.clip(1 - d / 0.30, 0, 1)
    s += 0.5 * np.sin(2 * math.pi * (d / 0.11 - k / 4 + rau(6.0, SEED + 61) * 1.2)) * np.clip(1.25 - d / 0.24, 0, 1)
    s -= 1.0 * (mitte < 0.22) + 0.5 * (mitte < 0.29)                     # Schatten am Pfeiler
    st = np.clip(np.round(s), 2, 6).astype(int)
    rng = np.random.default_rng(SEED + 70 + k)
    schaum = d + (np.repeat(np.repeat(rng.random((32, 16)), 2, 0), 2, 1) - 0.5) * 0.06
    st[schaum < 0.150] = 6
    st[schaum < 0.112] = 7
    return st


# Muenzen am Grund: linke obere Ecke im Feld; spaetere liegen oben. Feste Form statt Formel, damit sie rund bleibt
LAGEN = {"gross": ((2, 1), (7, 4), (9, 12), (1, 9), (5, 13), (8, 20), (1, 19)),
         "klein": ((8, 1), (3, 4), (8, 11), (1, 12), (4, 15))}
MUENZ_FORM = ("..333..", ".32223.", "3224222", "3242221", "3222221", ".22221.", "..111..")


def malen_gruppe(name, k):
    """Bild k einer Muenzgruppe am Beckengrund: darunter das Wasserbild an derselben Stelle (nahtlos), dann Schatten und
    Muenzen in fahlem Gold (das Blau nimmt ihm die Saettigung). Sie liegen still, helle Wellen laufen darueber hinweg."""
    _, _, b, h = GRUPPEN[name]
    ma, ml = GRUPPEN_ORT[name]
    x0, y0, x1, y1 = WASSER
    grob = malen_wasser_frei(k)
    X, Y = np.meshgrid(np.arange(b) + 0.5, np.arange(h) + 0.5)
    a, l = ma + (X - b / 2) / GRUPPEN_D, ml + (Y - h / 2) / GRUPPEN_D
    ix = np.floor(0.3 + a / HALB_U * (x1 - x0 - 0.6)).astype(int)
    iy = np.floor(0.3 + (l / HALB_V + 1) / 2 * (y1 - y0 - 0.6)).astype(int)
    wasser = grob[iy, ix]
    img = np.array(RAMPS["Stoff"], float)[wasser]
    stoff, holz, gold = (np.array(RAMPS[n], float) for n in ("Stoff", "Holz", "Messing/Gold"))
    unter = np.zeros(X.shape, bool)
    form = np.array([[0 if c == "." else int(c) for c in z] for z in MUENZ_FORM])
    for i, (mx, my) in enumerate(LAGEN[name]):
        blinkt = (i + k) % 4 == 0                                        # Schimmer: jede Muenze blinkt in einem der vier Bilder
        t = i % 2                                                        # jede zweite liegt tiefer im Dunkel
        ton = {1: holz[3], 2: holz[4 + t], 3: gold[6] if blinkt else holz[5 + 2 * t], 4: holz[3 + t]}
        for y, x in np.argwhere(form > 0):                               # duenner Schatten dicht an der Muenze: sie liegt auf
            if my + y + 1 < h and mx + x + 1 < b:
                img[my + y + 1, mx + x + 1] = stoff[2]
                unter[my + y + 1, mx + x + 1] = True
        for y, x in np.argwhere(form > 0):
            img[my + y, mx + x] = gold[5] if blinkt and form[y, x] == 2 and x + y < 8 else ton[form[y, x]]
            unter[my + y, mx + x] = True
    kamm = (l * 7.0 + 0.30 * np.sin(a * 19) + k / 4) % 1.0 < 0.10        # helle Wellenlinien liegen ueber den Muenzen
    rand = (X > 1) & (X < b - 1) & (Y > 1) & (Y < h - 1)
    img[kamm & rand & (unter | (wasser < 5))] = stoff[5]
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

def textur(objs, werte):
    stein = [o for o in objs if o.name.split(".")[0] in ("body", "column")]
    P, N, T, ao, sch = werte
    S = malen_stein(P, N, T)
    moos, moosstufe = moos_maske(P, N, T, ao)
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
        img[y0:y1, x0 + 32 * k:x1 + 32 * k] = np.array(RAMPS["Stoff"], float)[malen_wasser_frei(k)]
        x0, y0, x1, y1 = FALL
        img[y0:y1, x0 + 16 * k:x1 + 16 * k] = malen_fall(k)
    for name, (x, y, b, h) in GRUPPEN.items():
        assert not belegt[y:y + h, x:x + 4 * b].any(), "Muenzgruppe %s liegt auf Stein" % name
        for k in range(4):
            img[y:y + h, x + b * k:x + b * (k + 1)] = malen_gruppe(name, k)
    gold = np.array(RAMPS["Messing/Gold"], float)
    x, y = MUENZ_FELD
    img[y - 1:y + 9, x - 1:x + 9] = gold[2]
    img[y:y + 8, x:x + 8] = gold[np.array([[7 - int(c) if c != "." else 2 for c in z] for z in MUENZE[::-1]])]
    img[DUNKEL[1] - 1:DUNKEL[1] + 2, DUNKEL[0] - 1:DUNKEL[0] + 2] = RAMPS["Stein"][1]
    return img


def bauen(coll, pfad, nass=True):
    """Modell mit fertiger Textur in die Szene legen. Liefert (Objekte, Blender-Bild)."""
    leer = bpy.data.materials.new("leer")
    objs = modell(coll, leer, nass)
    stein = objs[:2]
    P, N, T = rastern(stein)
    ao, sch = verdeckung(stein, P, N, T)
    img = textur(objs, (P, N, T, ao, sch))
    if nass:                                                             # Muenzen nur im vollen Brunnen
        objs[1] = verbinden(objs[1], [muenzen_legen(coll, leer)])
    bild = psx.save_image("well_of_sirius", img, pfad)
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
    os.makedirs(OUT_DIR, exist_ok=True)
    for nass, name in ((True, "bereit"), (False, "verbraucht")):
        objs, _ = bauen(neue_szene(), os.path.join(OUT_DIR, "well_of_sirius.png"), nass)
        psx.export_glb(objs, os.path.join(OUT_DIR, "well_of_sirius_%s.glb" % name))
        psx.report_parts("well_of_sirius_%s" % name, objs)


if __name__ == "__main__":
    main()
