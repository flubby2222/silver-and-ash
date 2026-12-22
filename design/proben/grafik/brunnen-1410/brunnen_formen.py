"""Bauteile des ueberarbeiteten Brunnens (Issue #1410): Drehkoerper, Spitze, Speier, Hund, Hundekopf, Wasserstrahl, Wasserflaeche.

Spiel-Achsen: x seitlich, y oben, z vorn, Meter. Winkel 0 zeigt nach vorn (+z), 90 nach +x. Jede Bauteil-Funktion legt
geschlossene Koerper in ein psx.Part. UVs: Rechteckname (wie psx) oder eine Funktion (tag, Ecken) -> UV-Liste.
"""

import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bmesh  # noqa: E402
import bpy  # noqa: E402
import psx  # noqa: E402
from psx import G, V, Part  # noqa: E402,F401

_PAL = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
RAMPS = {r["name"]: r["farben"] for r in _PAL["grund"] + _PAL["akzent"]}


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


def ringe(part, ringe_, uv):
    """Koerper aus Ringen gleicher Eckenzahl mit ebenen Enden. uv: Rechteckname oder Funktion(tag, ecken)."""
    n = len(ringe_[0])
    polys = [[a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]] for a, b in zip(ringe_, ringe_[1:]) for k in range(n)]
    polys += [list(ringe_[0]), list(reversed(ringe_[-1]))]
    return koerper(part, polys, uv)


def koerper(part, polys, uv):
    """Geschlossener Koerper aus Vielecken (auch nicht konvex): Ecken je Koerper verschmolzen, Normalen nach aussen."""
    cache, neu = {}, []
    if isinstance(uv, str):
        u0, v0, u1, v1 = part.rects[uv]
        ys = [p.y for q in polys for p in q]
        lo, hi = min(ys), max(ys)
        fn = lambda ps: [(u0 + (u1 - u0) * (i % 2), v0 + (v1 - v0) * (p.y - lo) / (hi - lo)) for i, p in enumerate(ps)]
    else:
        fn = uv
    for q in polys:
        vs = []
        for p in q:
            key = tuple(round(c, 5) for c in p)
            if key not in cache:
                cache[key] = part.bm.verts.new(G(p - part.pivot))
            vs.append(cache[key])
        neu.append(part._face(vs, fn(q)))
    bmesh.ops.recalc_face_normals(part.bm, faces=neu)
    return neu


def kopf_ausguss(part, grad, r0, y0, uv, uv_innen, s=1.0):
    """Hundekopf als Ausguss: steckt bei Radius r0 im Stein, Schnauze nach aussen und leicht nach unten, Maul offen."""
    o, q = richtung(grad)
    ax = (o * 0.97 + V(0, -0.24, 0)).normalized()
    up = (V(0, 1, 0) - ax * ax.y).normalized()

    def ring(t, w, unten, oben, schmal=0.75):
        c = o * r0 + V(0, y0, 0) + ax * (t * s)
        return [c + q * (-w * s) + up * (unten * s), c + q * (w * s) + up * (unten * s),
                c + q * (w * schmal * s) + up * (oben * s), c + q * (-w * schmal * s) + up * (oben * s)]

    ringe(part, [ring(-0.06, 0.078, -0.03, 0.034), ring(0.075, 0.074, -0.02, 0.080), ring(0.115, 0.050, -0.012, 0.040),
                 ring(0.205, 0.036, -0.008, 0.026)], uv)                                   # Schaedel und Oberkiefer
    ringe(part, [ring(-0.05, 0.058, -0.075, -0.02, 1.0), ring(0.160, 0.030, -0.062, -0.036, 0.9)], uv_innen)   # Unterkiefer
    for sx in (-1, 1):                                                                     # Schlappohren
        c = o * r0 + V(0, y0, 0)

        def p(t, w, h):
            return c + ax * (t * s) + q * (sx * w * s) + up * (h * s)
        a, b, d, e = p(0.055, 0.050, 0.088), p(0.0, 0.055, 0.040), p(0.035, 0.108, -0.035), p(0.02, 0.060, 0.0)
        koerper(part, [[a, b, d], [a, d, e], [b, e, d], [a, e, b]], uv)


def figur_hund(part, y0, h, uv):
    """Sitzender Hund mit aufgestellten Ohren, Kopf leicht gehoben (zum Hundsstern). h: Gesamthoehe mit Ohren (Grundmass 0,67).
    uv: Rechteckname oder Funktion je Glied: uv(glied) -> UV-Funktion; Glieder rumpf, kopf, ohr, lauf, keule."""
    s = h / 0.67
    fuer = uv if callable(uv) else (lambda glied: uv)

    def P(x, y, z):
        return V(x * s, y0 + y * s, z * s)

    def quer(y, z, w, tv, th, kipp=0.0):
        """Sechseck um (y, z): w halbe Breite, tv/th Tiefe vorn/hinten, kipp hebt die Vorderkante."""
        return [P(0, y + kipp, z + tv), P(w, y + kipp * 0.5, z + tv * 0.3), P(w * 0.85, y - kipp * 0.5, z - th * 0.6),
                P(0, y - kipp, z - th), P(-w * 0.85, y - kipp * 0.5, z - th * 0.6), P(-w, y + kipp * 0.5, z + tv * 0.3)]

    ringe(part, [quer(-0.02, -0.09, 0.085, 0.09, 0.10), quer(0.13, -0.085, 0.090, 0.11, 0.11), quer(0.27, -0.015, 0.088, 0.115, 0.095, 0.02),
                 quer(0.37, 0.015, 0.072, 0.080, 0.080, 0.02), quer(0.475, 0.020, 0.052, 0.055, 0.060, 0.01)], fuer("rumpf"))
    steig = math.radians(16)
    ax, up, x = V(0, math.sin(steig), math.cos(steig)), V(0, math.cos(steig), -math.sin(steig)), V(1, 0, 0)
    c0 = V(0, y0 + 0.500 * s, 0.015 * s)

    def K(t, q, u):
        return c0 + ax * (t * s) + x * (q * s) + up * (u * s)

    def kopf(t, w, u, ob, oben=0.6):
        return [K(t, -w * 0.65, -u), K(t, w * 0.65, -u), K(t, w, ob * 0.1), K(t, w * oben, ob), K(t, -w * oben, ob), K(t, -w, ob * 0.1)]

    ringe(part, [kopf(-0.075, 0.050, 0.045, 0.035), kopf(0.045, 0.076, 0.055, 0.060), kopf(0.092, 0.044, 0.052, 0.022),
                 kopf(0.205, 0.031, 0.034, 0.014)], fuer("kopf"))
    for sx in (-1, 1):
        a, b, d, e = K(0.030, sx * 0.018, 0.045), K(0.020, sx * 0.076, 0.022), K(-0.050, sx * 0.050, 0.025), K(-0.045, sx * 0.090, 0.140)
        koerper(part, [[a, b, e], [b, d, e], [d, a, e], [a, d, b]], fuer("ohr"))                      # aufgestelltes Ohr

        def bein(y, z, w, t, xm):
            return [P(sx * xm - w, y, z - t), P(sx * xm + w, y, z - t), P(sx * xm + w, y, z + t), P(sx * xm - w, y, z + t)]
        ringe(part, [bein(-0.02, 0.120, 0.034, 0.055, 0.056), bein(0.050, 0.105, 0.025, 0.030, 0.056), bein(0.29, 0.050, 0.034, 0.045, 0.050)],
              fuer("lauf"))                                                                            # Vorderlauf mit Pfote

        def keule(xq, g):
            pts = ((-0.02, 0.055), (0.060, 0.050), (0.175, -0.04), (0.130, -0.165), (-0.02, -0.185))
            my, mz = 0.05, -0.07
            return [P(sx * xq, my + (y - my) * g, mz + (z - mz) * g) for y, z in pts]
        ringe(part, [keule(0.06, 1.0), keule(0.128, 0.84)], fuer("keule"))                             # Hinterlauf


def strahl(part, grad, r0, y0, y1, breite, rect, weit=0.10, glieder=4, fuss=1.75, tiefe=0.03):
    """Wasserstrahl aus einem Maul: fallender Bogen, dreieckiger Querschnitt, wird nach unten breiter, Schaumfuss.
    Laeuft von (r0, y0) nach (r0 + weit, y1). rect: UV-Rechteck, u quer ueber die Vorderseite, v einmal ueber die Laenge."""
    o, q = richtung(grad)
    u0, v0, u1, v1 = rect
    rr, vs = [], []
    for i in range(glieder + 1):
        t = i / glieder
        t = t ** 0.8
        c = o * (r0 + weit * t ** 0.6) + V(0, y0 + (y1 - y0) * t ** 1.5, 0)
        w = breite * 0.5 * (0.8 + 0.5 * t)
        if i == glieder:
            w *= fuss
        d = tiefe if i < glieder else max(tiefe, 0.055)
        rr.append([c - q * w, c + o * d, c + q * w, c - o * (0.012)])
        vs.append(v1 + (v0 - v1) * i / glieder)
    um = (u0, (u0 + u1) / 2, u1, (u0 + u1) / 2)
    cache, neu = {}, []

    def vert(p):
        key = tuple(round(c, 5) for c in p)
        if key not in cache:
            cache[key] = part.bm.verts.new(G(p - part.pivot))
        return cache[key]

    for i in range(glieder):
        for k in range(4):
            k2 = (k + 1) % 4
            neu.append(part._face([vert(rr[i][k]), vert(rr[i][k2]), vert(rr[i + 1][k2]), vert(rr[i + 1][k])],
                                  [(um[k], vs[i]), (um[k2], vs[i]), (um[k2], vs[i + 1]), (um[k], vs[i + 1])]))
    for i in (0, glieder):
        neu.append(part._face([vert(p) for p in rr[i]], [(um[k], vs[i]) for k in range(4)]))
    bmesh.ops.recalc_face_normals(part.bm, faces=neu)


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


def wasser_kegel(part, r, y, y_tief, uv, n=8, rot=22.5, halbe=True):
    """Wasserspiegel als flacher Kegel nach unten (der Kegel steckt unsichtbar im Stein, spart Seiten und Boden).
    halbe=True teilt jede Seite in der Mitte: Sektoren von einer Strahlachse bis zur naechsten Diagonale."""
    rand = []
    for k in range(n):
        a, b = eck(r, y, k, n, rot), eck(r, y, k + 1, n, rot)
        rand += [a, (a + b) / 2] if halbe else [a]
    m = len(rand)
    oben, unten = V(0, y, 0), V(0, y_tief, 0)
    polys = [[oben, rand[i], rand[(i + 1) % m]] for i in range(m)] + [[unten, rand[(i + 1) % m], rand[i]] for i in range(m)]
    return koerper(part, polys, uv)
