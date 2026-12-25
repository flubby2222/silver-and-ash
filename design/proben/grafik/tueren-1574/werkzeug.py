"""Werkzeug fuer die Tueren (Issue #1574): Koerper mit gemeinsamen Feldern, T-Ecken schliessen, Rahmen-Atlas mit
exakter Wandkachel, Schwenkraum der Fluegel. Blender noetig, baut auf tools/models/prop_bausteine.py auf.

Koordinaten wie im Spiel: x seitlich, y oben, z Durchgang, Meter; Tuerebene z = 0, Wandebenen z = +-1."""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
WURZEL = os.path.normpath(os.path.join(HIER, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(WURZEL, "tools", "models"))
sys.dont_write_bytecode = True

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import prop_bausteine as PB  # noqa: E402
import psx  # noqa: E402
import textur_bausteine as TB  # noqa: E402

PX = 1 / 64.0
RAND = 3 * PX
PB.LICHT = Vector((0.0, 1.0, 0.45)).normalized()          # symmetrisch: linke und rechte Haelfte teilen ihre Felder
GROESSEN = ((64, 64), (128, 64), (128, 128), (256, 128), (256, 256), (512, 256))
PB.ATLAS_GROESSEN = ((128, 128), (256, 128), (256, 256), (512, 256))
flach = PB.flach

H = TB.palette_laden(os.path.join(WURZEL, "assets", "palette", "hauptpalette.json"))
PALETTE = {
    "Stein": H["Stein"],
    # Portalstein des Bosstors: die Reihe Stein, oben um die hellen Stufen der Reihe Werkstein verlaengert
    "Portal": H["Stein"] + [c for c in H["Werkstein"] if sum(c) > sum(H["Stein"][-1])],
    "Altholz": [[22, 17, 16], [37, 29, 23], [53, 42, 31], [71, 57, 40], [91, 74, 51], [113, 94, 65], [134, 118, 90],
                [157, 143, 114]],
    "Rusteisen": [[20, 19, 22], [34, 32, 35], [50, 47, 49], [69, 64, 63], [92, 85, 80], [119, 111, 102], [148, 140, 128]],
    "Rost": [[49, 32, 26], [72, 46, 32], [94, 62, 40]],
    # Schloss: die Messing-Toene des bisherigen Vorhaengeschlosses (158, 126, 66), in Stufen
    "Messing": [[34, 26, 20], [62, 47, 30], [94, 74, 42], [126, 100, 54], [158, 126, 66], [190, 158, 92]],
    "Tiefe": [[16, 11, 20]],
}

# Fluegelfarben. "heute" (Vorgabe): nur Farben, die die Tuerfluegel heute schon tragen (Art Bible, Palettenregel 7; Reihen
# "Tuer ..." in EnvironmentPaletteTests), in dieselben Helligkeitsrampen sortiert. "altholz": die Reihen der Prop-Palette
# von oben; Regel 9 nimmt Tueren davon aus, diese Fassung braucht also eine Entscheidung des Menschen.
HEUTE = {
    "Altholz": [[16, 12, 16], [36, 30, 32], [65, 54, 45], [84, 70, 58], [93, 77, 64], [101, 84, 69], [110, 92, 76],
                [110, 92, 76]],
    "Rusteisen": [[25, 21, 27], [37, 34, 39], [48, 49, 58], [59, 61, 71], [73, 73, 81], [108, 111, 124], [136, 141, 157]],
    "Rost": [[65, 54, 45], [71, 57, 30], [131, 85, 50]],
    "Messing": [[25, 21, 27], [71, 57, 30], [143, 114, 60], [145, 115, 60], [166, 129, 68], [215, 172, 90]],
    "Tiefe": [[0, 0, 0]],                                # Leerfarbe der Tuer-Atlanten (UnusedField in EnvironmentPaletteTests)
}


def farben_setzen(name):
    assert name in ("heute", "altholz"), name
    if name == "heute":
        PALETTE.update(HEUTE)


# ============================================================================================ ebene Vielecke
def _ohr(P):
    """Einfaches Vieleck (2D, beliebiger Umlaufsinn, Ecken auf Geraden erlaubt) in Dreiecke ohne Flaeche null."""
    def kreuz(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    n = len(P)
    idx = list(range(n))
    if sum(P[i][0] * P[(i + 1) % n][1] - P[(i + 1) % n][0] * P[i][1] for i in range(n)) < 0:
        idx.reverse()
    tris = []
    while len(idx) > 3:
        beste = None
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = P[i0], P[i1], P[i2]
            f = kreuz(a, b, c)
            if f <= 1e-9:
                continue
            if any(kreuz(a, b, P[j]) >= -1e-9 and kreuz(b, c, P[j]) >= -1e-9 and kreuz(c, a, P[j]) >= -1e-9
                   for j in idx if j not in (i0, i1, i2)):
                continue
            seiten = [math.dist(a, b), math.dist(b, c), math.dist(c, a)]
            guete = f / max(seiten) ** 2                                  # moeglichst keine Nadeln
            if beste is None or guete > beste[0]:
                beste = (guete, k, (i0, i1, i2))
        if beste is None:
            raise ValueError("Vieleck nicht zerlegbar: %s" % [tuple(round(c, 4) for c in p) for p in P])
        tris.append(beste[2])
        idx.pop(beste[1])
    a, b, c = (P[i] for i in idx)
    if abs(kreuz(a, b, c)) > 1e-9:
        tris.append(tuple(idx))
    return tris


def _eben(pts):
    n = Vector((0, 0, 0))
    for i, p in enumerate(pts):
        n += Vector(p).cross(Vector(pts[(i + 1) % len(pts)]))
    ax = max(range(3), key=lambda i: abs(n[i]))
    u, v = [i for i in range(3) if i != ax]
    return [(p[u], p[v]) for p in pts]


def heilen(netz, k):
    """T-Ecken im Koerper k schliessen und alle Flaechen mit mehr als vier Ecken (oder eingefuegten) in Dreiecke zerlegen."""
    eigene = [f for f in netz.flaechen if f["k"] == k]
    ecken = {}
    for f in eigene:
        for p in f["pts"]:
            ecken.setdefault(tuple(round(c, 5) for c in p), p)
    Q = np.array([tuple(p) for p in ecken.values()])
    neu = []
    for f in netz.flaechen:
        if f["k"] != k:
            neu.append(f)
            continue
        pts, uv, ein = [], [], False
        n = len(f["pts"])
        for i in range(n):
            a, b = np.array(tuple(f["pts"][i])), np.array(tuple(f["pts"][(i + 1) % n]))
            ua, ub = np.array(f["uv"][i]), np.array(f["uv"][(i + 1) % n])
            if np.linalg.norm(b - a) < 1e-6:
                continue
            pts.append(Vector(a))
            uv.append(tuple(ua))
            ab = b - a
            t = ((Q - a) @ ab) / (ab @ ab)
            d = np.linalg.norm(Q - (a + np.outer(t, ab)), axis=1)
            for j in sorted(np.where((t > 1e-5) & (t < 1 - 1e-5) & (d < 2e-5))[0], key=lambda j: t[j]):
                pts.append(Vector(Q[j]))
                uv.append(tuple(ua + (ub - ua) * t[j]))
                ein = True
        if len(pts) < 3:
            continue
        if len(pts) > 4 or ein:
            for tri in _ohr(_eben(pts)):
                neu.append(dict(f, pts=[pts[i] for i in tri], uv=[uv[i] for i in tri]))
        else:
            neu.append(dict(f, pts=pts, uv=uv))
    netz.flaechen = neu


def profil(netz, umriss, z0, z1, tag, feld, seite, sx=1, daten=0, vorn=True, hinten=True, rund=None):
    """Umriss [(x, y)] (beliebiges einfaches Vieleck) von z0 bis z1. Vorder- und Rueckseite teilen ein Feld (uv = x, y);
    die Rueckseite wird zuerst eingetragen, gemalt wird mit dem Licht der Vorderseite. seite: Feld fuer die Kanten
    (flach(...) oder Name: dann eine gemeinsame Abwicklung). rund: Tag der Kanten, wenn seite ein Name ist."""
    k = netz.neu()
    P = [(sx * x, y) for x, y in umriss]
    for z, da in ((z0, hinten), (z1, vorn)):
        netz.flaeche(k, [(x, y, z) for x, y in P], tag, feld if da else flach("Rusteisen", 1), umriss, daten)
    for a, b in zip(P, P[1:] + P[:1]):                        # Kanten teilen einen Streifen (Laenge = Hoehe bzw. Breite)
        ax = 1 if abs(b[1] - a[1]) > abs(b[0] - a[0]) else 0
        u0, u1 = a[ax] * (1 if ax else sx), b[ax] * (1 if ax else sx)
        netz.flaeche(k, [(*a, z0), (*b, z0), (*b, z1), (*a, z1)], rund or tag, seite,
                     [(u0, 0), (u1, 0), (u1, z1 - z0), (u0, z1 - z0)], daten)
    heilen(netz, k)
    return k


def beide(netz, umriss, z0, z1, *a, **kw):
    """Beschlag auf beiden Seiten des Fluegels (z0 < z1 vor der +z-Seite, gespiegelt vor der -z-Seite)."""
    profil(netz, umriss, -z1, -z0, *a, vorn=False, **kw)
    profil(netz, umriss, z0, z1, *a, hinten=False, **kw)


def kasten(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


# ============================================================================================ Rahmen: Atlas mit exakter Wand
def wandkachel(variante):
    im = bpy.data.images.load(os.path.join(WURZEL, "assets", "textures", WANDDATEI[variante]))
    w, h = im.size
    a = np.round(np.array(im.pixels[:], float).reshape(h, w, 4)[..., :3] * 255.0).astype(int)[::-1]
    bpy.data.images.remove(im)
    d = ((a[:, :, None, :] - np.array(PALETTE["Stein"], int)[None, None]) ** 2).sum(-1)
    assert d.min(-1).max() <= 3, "Wandtextur %s: Farbe ausserhalb der Reihe Stein" % variante
    return d.argmin(-1)


WANDDATEI = {}


def wanddateien():
    import pillar_kit
    WANDDATEI.update(pillar_kit.WALL_FILES)
    return list(WANDDATEI)


def stapeln(info, ppm, W, Hh, rand=1):
    """Dichter als PB._packen: jedes Feld an die tiefste freie Stelle ueber den schon gelegten (Silhouette)."""
    boxen = []
    for key, b in info.items():
        w, h = (2, 2) if b is None else (max(1, int(round(b[2] * ppm))), max(1, int(round(b[3] * ppm))))
        boxen.append((max(w, h), min(w, h), key, b is not None and h > w))
    boxen.sort(key=lambda b: (-b[1], -b[0], str(b[2])))
    hoehe, lage = np.zeros(W, int), {}
    for w, h, key, rot in boxen:
        if w > W:
            return None
        y, x = min((int(hoehe[x:x + w + rand].max()), x) for x in range(W - w + 1))
        if y + h > Hh:
            return None
        lage[key] = (x, y, w, h, rot)
        hoehe[x:x + w + rand] = y + h + rand
    return lage


def rahmen_malen(netz, normalen, maler, reihe="Stein", schatten=True, ungeschattet=("kachel",), nahtfrei="front", halb=1.0,
                 hoch=3.5):
    """Wie kachel_bausteine.malen (#1517): 64 px/m ohne Verkleinern, die Wandflaeche bleibt am Rand der Zelle exakt."""
    felder, info = PB._felder(netz)
    for (W, Hh), packer in [(g, PB._packen) for g in GROESSEN] + [(GROESSEN[-1], stapeln)]:
        lage = packer(info, 64.0, W, Hh)
        if lage:
            break
    else:
        raise RuntimeError("Rahmen-Atlas passt nicht")
    d, tag, belegt, fest, uvpx = PB._raster(netz, felder, info, lage, W, Hh, normalen)
    ids = np.nonzero(belegt)[0]
    N = np.stack([d["nx"], d["ny"], d["nz"]], 1)
    P = np.stack([d["x"], d["y"], d["z"]], 1)
    ao, sch = PB.schattierung(P[ids], N[ids], netz, boden=True) if schatten else (np.full(len(ids), .09), np.zeros(len(ids)))
    stufen, reihen = np.zeros(W * Hh), np.full(W * Hh, "", dtype=object)
    dm = dict(d, x=d["mx"], y=d["my"], z=d["mz"])
    for t in sorted(set(tag[ids])):
        tid = ids[tag[ids] == t]
        tx = PB.Texel(tid, dm)
        maler[t](tx)
        reihen[tid], stufen[tid] = tx.reihe, tx.stufe
    s, ny, T = stufen[ids], d["ny"][ids], tag[ids]
    occ = np.clip((ao - 0.09) / 0.42, 0, 1)
    if schatten:
        frei = np.isin(T, ungeschattet)
        naht = (T == nahtfrei)
        am_rand = naht & ((np.abs(P[ids, 0]) > halb - RAND) | (P[ids, 1] > hoch - RAND))
        innen = naht & ~am_rand
        sonst = ~frei & ~naht
        s[sonst] += 0.6 * TB.verlauf(ny[sonst], 0.6, 0.95) - 1.0 * TB.verlauf(-ny[sonst], 0.4, 0.8)
        s[sonst] -= 2.6 * occ[sonst] + 1.2 * sch[sonst]
        s[innen] -= np.round(1.8 * occ[innen] + 1.2 * sch[innen])
        y = P[ids, 1]
        r = TB.rauschen3(P[ids] + 3.1, 14.0, 5)
        s[sonst] -= np.round((0.9 + 1.1 * np.clip(r[sonst], 0, 1)) * TB.verlauf(y[sonst], 0.16, 0.0))
    stufen[ids] = np.floor(s + 0.5)
    if schatten:                                              # einzelne Texel, die beim Runden umkippen, angleichen
        G, B = stufen.reshape(Hh, W), belegt.reshape(Hh, W)
        for _ in range(2):
            nachbarn = np.full((8, Hh, W), np.nan)
            for n_, (dy, dx) in enumerate(((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1))):
                nachbarn[n_] = np.where(np.roll(B, (dy, dx), (0, 1)), np.roll(G, (dy, dx), (0, 1)), np.nan)
            allein = (np.nansum(nachbarn == G, 0) <= 1) & B & (np.isfinite(nachbarn[:4]).sum(0) == 4)
            allein &= ~np.isin(tag.reshape(Hh, W), list(ungeschattet) + [nahtfrei])
            G[allein] = np.round(np.nanmedian(nachbarn[:, allein], 0))
        stufen = G.reshape(-1)
    rgb = np.zeros((W * Hh, 3))
    for j in ids:
        ramp = PALETTE[reihen[j]]
        rgb[j] = ramp[int(min(len(ramp) - 1, max(0, math.floor(stufen[j] + 0.5))))]
    for j, (r_, st) in fest.items():
        rgb[j] = PALETTE[r_][st]
        belegt[j] = True
    bild = TB.ausbluten(rgb.reshape(Hh, W, 3), belegt.reshape(Hh, W), schritte=2)
    bild[bild.sum(2) == 0] = H["Stein"][0]
    return bild, {i: [(x / W, y / Hh) for x, y in q] for i, q in uvpx.items()}, (W, Hh)


def ausgeben(netz, name, ordner, malen_fn):
    """Baut die Knoten, malt, schreibt <name>.png und <name>.glb. malen_fn(netz, normalen) -> (bild, uv, groesse)."""
    sammlung = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(sammlung)
    paare, normalen = PB.netz_objekte(netz, sammlung)
    bild, uv, groesse = malen_fn(netz, normalen)
    img = TB.bild_speichern(bild, os.path.join(ordner, name + ".png"), name)
    mat = TB.atlas_material(name, img)
    objs, tris = [], {}
    for ob, bm in paare:
        me = ob.data
        uvl = me.uv_layers.new(name="UVMap")
        bm.faces.ensure_lookup_table()
        fid = bm.faces.layers.int["fid"]
        dp = netz.drehpunkte.get(ob.name.split(".")[0], Vector((0, 0, 0)))
        for poly, fc in zip(me.polygons, bm.faces):
            i = fc[fid]
            welt = [psx.G(p - dp) for p in netz.flaechen[i]["pts"]]
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                uvl.data[li].uv = uv[i][min(range(len(welt)), key=lambda a: (welt[a] - co).length_squared)]
        bm.free()
        me.materials.append(mat)
        if not any(f["glatt"] for f in netz.flaechen):
            me.shade_flat()
        objs.append(ob)
        tris[ob.name] = sum(len(p.vertices) - 2 for p in me.polygons)
    eltern = getattr(netz, "eltern", {})
    for ob in objs:                                                  # lock haengt an leaf (wie bisher)
        if ob.name in eltern:
            mutter = next(o for o in objs if o.name == eltern[ob.name])
            ob.parent = mutter
            ob.location = ob.location - mutter.location
    bpy.context.view_layer.update()
    psx.export_glb(objs, os.path.join(ordner, name + ".glb"))
    farben = len(set(map(tuple, bild.reshape(-1, 3).astype(int).tolist())))
    print("MODELL %s Dreiecke %d %s Atlas %dx%d Farben %d" % (name, sum(tris.values()), tris, *groesse, farben))
    for ob in objs:                                                  # Namen fuer die naechste Datei freigeben
        bpy.data.objects.remove(ob, do_unlink=True)
    return {"name": name, "dreiecke": tris, "atlas": groesse, "farben": farben}


# ============================================================================================ Schwenkraum
def bogen_hoehe(xc, R, ansatz, fuss, n=6):
    """Hoehe der Oeffnung ueber |x|: Spitzbogen aus n geraden Stuecken wie im Modell, seitlich davon 0."""
    ende = np.arctan2(np.sqrt(R * R - xc * xc), -xc)
    w = np.linspace(ende, 0, n + 1)
    X, Y = xc + R * np.cos(w), ansatz + R * np.sin(w)

    def h(x):
        x = np.abs(x)
        return np.where(x <= fuss + 1e-9, np.interp(x, X, Y), 0.0)
    return h


def darunter(d, h, stellen):
    """Linienzug mit Knoten an den Stellen, der ueberall unter h(d) bleibt und dabei moeglichst hoch liegt."""
    s = np.array(stellen, float)
    y = np.interp(s, d, h)
    m = (d >= s[0]) & (d <= s[-1])
    d, h = d[m], h[m]
    for _ in range(4000):
        u = np.interp(d, s, y) - h
        i = int(u.argmax())
        if u[i] < 1e-5:
            break
        j = min(max(int(np.searchsorted(s, d[i], side="right")) - 1, 0), len(s) - 2)
        t = (d[i] - s[j]) / (s[j + 1] - s[j])
        q = (1 - t) ** 2 + t ** 2
        y[j] -= u[i] * (1 - t) / q
        y[j + 1] -= u[i] * t / q
    return y


def kopfkurve(px, laenge, stufen, dicke, winkel, luft=0.012, schritt=0.01):
    """Groesste Hoehe des Fluegels je Abstand d vom Drehpunkt, die beim ganzen Schwenk unter dem Stein bleibt.
    stufen: [(z0, z1, hoehe(x))]. Liefert (d, hoehe) als Felder."""
    ds = np.arange(0.0, laenge + 1e-6, schritt)
    A = np.radians(np.linspace(0, winkel, 721))
    hs = []
    for d in ds:
        h = 9.0
        for sg in np.linspace(-dicke, dicke, 11):
            x = px - d * np.cos(A) - sg * np.sin(A)
            z = np.abs(d * np.sin(A) - sg * np.cos(A))
            for z0, z1, fn in stufen:
                m = (z >= z0) & (z <= z1)
                if m.any():
                    h = min(h, float(fn(x[m]).min()))
        hs.append(h - luft)
    return ds, np.array(hs)
