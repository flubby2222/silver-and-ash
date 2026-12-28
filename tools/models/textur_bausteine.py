"""Textur-Bausteine fuer Figuren: UV-Atlas anlegen, Textur prozedural im 3D-Raum malen und in den Atlas backen.

Idee: Jede Teilflaeche des Atlas weiss nach dem Backen, welcher Punkt der Figur (Ort, Normale, Objekt, Flaeche) auf ihr
liegt. Gemalt wird dann mit Funktionen des Ortes (Naehte = Abstand zur Netzkante, Straehnen = Winkel um den Kopf,
Koernung = 3D-Rauschen). So haengt kein Pinselstrich an der UV-Lage, und dieselbe Malfunktion liefert den Spielatlas
(128 x 128) und eine hoeher aufgeloeste Fassung (Key-Art) aus einem Skript.

Farben: Gemalt wird ein Wert t (0 dunkel .. 1 hell) auf einer Farbreihe; quantisiert wird ohne Dithering auf die
erlaubten Stufen der Reihe (Spiel: wenige Stufen, Key-Art: die ganze Reihe). Akzente (Knoepfe, Augen) setzen feste Stufen.

Teile mit bpy (Blender noetig): uv_atlas, kugel_uv, backen, kanten, atlas_material, bild_speichern.
Reine NumPy-Teile: rauschen3, verlauf, abstand_zu_kanten, streifen, ring_winkel, reihe_quantisieren, uv_layout_zeichnen.
"""
import math
import os

import numpy as np


# =================================================================================================================================
# Kleine Mathe-Helfer
# =================================================================================================================================
def verlauf(x, a, b):
    """Glatter Uebergang 0 -> 1 zwischen a und b (auch fallend, wenn b < a)."""
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def _hash3(ix, iy, iz, seed):
    h = (ix * 374761393 + iy * 668265263 + iz * 2147483647 + seed * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def rauschen3(P, frequenz, seed=0, oktaven=1):
    """Wertrauschen im Raum, Ergebnis etwa -1..1. P (n x 3) in Metern, frequenz in 1/m."""
    P = np.asarray(P, float)
    out = np.zeros(len(P))
    amp, f, summe = 1.0, frequenz, 0.0
    for o in range(oktaven):
        Q = P * f
        i = np.floor(Q).astype(np.int64)
        t = Q - i
        t = t * t * (3 - 2 * t)
        acc = 0.0
        for dx in (0, 1):
            for dy in (0, 1):
                for dz in (0, 1):
                    w = (t[:, 0] if dx else 1 - t[:, 0]) * (t[:, 1] if dy else 1 - t[:, 1]) * (t[:, 2] if dz else 1 - t[:, 2])
                    acc = acc + w * _hash3(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed + 17 * o)
        out += amp * (acc * 2 - 1)
        summe += amp
        amp *= 0.5
        f *= 2.0
    return out / summe


def streifen(x, periode, breite):
    """1 auf einem Streifen der Breite `breite` je `periode`, weich ueber einen Bruchteil; x beliebig (Meter oder Winkel)."""
    q = np.mod(np.asarray(x, float) / periode, 1.0)
    d = np.minimum(q, 1 - q) * periode
    return verlauf(d, breite * 0.5, breite * 0.5 * 0.4)


def ring_winkel(P, mitte, achse):
    """Winkel eines Punktes um eine Achse (fuer Plissee an Rueschen, Straehnen um den Kopf)."""
    a = np.asarray(achse, float)
    a = a / np.linalg.norm(a)
    h = np.array((1.0, 0.0, 0.0)) if abs(a[0]) < 0.9 else np.array((0.0, 1.0, 0.0))
    u = np.cross(a, h)
    u /= np.linalg.norm(u)
    v = np.cross(a, u)
    d = np.asarray(P, float) - np.asarray(mitte, float)
    return np.arctan2(d @ v, d @ u)


def abstand_zu_kanten(P, kanten, block=4000):
    """Kleinster Abstand (Meter) jedes Punktes zu Strecken kanten (k x 2 x 3). Ohne Kanten: unendlich."""
    P = np.asarray(P, float)
    if len(kanten) == 0:
        return np.full(len(P), np.inf), np.zeros(len(P), int)
    A = kanten[:, 0][None]
    D = (kanten[:, 1] - kanten[:, 0])[None]
    L = np.maximum((D * D).sum(-1), 1e-12)
    out = np.empty(len(P))
    idx = np.empty(len(P), int)
    for s in range(0, len(P), block):
        X = P[s:s + block, None, :]
        t = np.clip(((X - A) * D).sum(-1) / L, 0, 1)
        d = np.sqrt((((A + D * t[..., None]) - X) ** 2).sum(-1))
        idx[s:s + block] = d.argmin(1)
        out[s:s + block] = d.min(1)
    return out, idx


# =================================================================================================================================
# Farben
# =================================================================================================================================
def reihe_farbe(reihe, t):
    """Farbe an Stelle t (0..1) entlang einer Farbreihe (Liste dunkel -> hell), linear zwischen den Stufen."""
    R = np.asarray(reihe, float)
    x = np.clip(np.asarray(t, float), 0, 1) * (len(R) - 1)
    i = np.minimum(np.floor(x).astype(int), len(R) - 2)
    f = (x - i)[..., None]
    return R[i] * (1 - f) + R[i + 1] * f


def stufe_waehlen(v, erlaubt):
    """Gemalter Wert v (in Stufen der Reihe, Kommazahl) -> naechste erlaubte Stufe (int). Ohne Dithering: harte Grenzen."""
    E = np.asarray(sorted(erlaubt))
    return E[np.abs(np.asarray(v, float)[..., None] - E).argmin(-1)]


def palette_laden(pfad):
    """Reihen einer Palette als {Name: [[r, g, b], ...]}: Hauptpalette (grund und akzent) oder Waffenpalette (reihen)."""
    import json
    d = json.load(open(pfad, encoding="utf-8"))
    return {r["name"]: r["farben"] for k in ("grund", "akzent", "reihen") for r in d.get(k, [])}


def reihe_quantisieren(rgb, erlaubt):
    """Jede Farbe auf die naechste erlaubte (gewichteter RGB-Abstand, kein Dithering)."""
    E = np.asarray(erlaubt, float)
    w = np.array((0.30, 0.59, 0.11)) ** 0.5
    d = (((np.asarray(rgb, float)[:, None, :] - E[None]) * w) ** 2).sum(-1)
    return E[d.argmin(1)]


# =================================================================================================================================
# Blender: UVs, Kanten, Backen, Material, Bilder
# =================================================================================================================================
def kugel_uv(ob, mitte, blick=0.0, vorn=0.0, band=None):
    """UV um einen Mittelpunkt: u = Winkel um die senkrechte Achse (Naht hinten), v = Hoehe. Fuer Kopf und Haarkappe.

    blick: Winkel der Blickrichtung (Blender, 0 = -Y). vorn (0..0.8) dehnt die Vorderseite: u = a + vorn * sin(a), vorn also
    1 + vorn mal so viele Texel, hinten 1 - vorn (dort liegt beim Kopf ohnehin Haar). band = (z_unten, z_oben, faktor): ausserhalb
    dieser Hoehen (Hals, Schaedeldecke) wird v um faktor gestaucht. So bekommt das Gesicht mehr Texel, ohne den Kopfanteil zu
    erhoehen."""
    me = ob.data
    uv = me.uv_layers.active or me.uv_layers.new(name="UVMap")
    mx, my, mz = mitte

    def hoehe(z):
        if band is None:
            return z
        lo, hi, f = band
        if z < lo:
            return lo + (z - lo) * f
        if z > hi:
            return hi + (z - hi) * f
        return z
    for p in me.polygons:
        us = []
        for li in p.loop_indices:
            co = ob.matrix_world @ me.vertices[me.loops[li].vertex_index].co
            a = math.atan2(co.x - mx, -(co.y - my)) - blick                  # 0 vorn, +-pi hinten
            us.append(math.atan2(math.sin(a), math.cos(a)))
        if max(us) - min(us) > math.pi:                                # Flaeche ueber der Naht: auf eine Seite holen
            us = [u + 2 * math.pi if u < 0 else u for u in us]
        for li, u in zip(p.loop_indices, us):
            co = ob.matrix_world @ me.vertices[me.loops[li].vertex_index].co
            r = math.hypot(co.x - mx, co.y - my)
            uv.data[li].uv = ((u + vorn * math.sin(u)) * max(r, 0.03), hoehe(co.z))


def uv_inseln(ob, genau=1e-5):
    """UV-Inseln eines Objekts: Liste von Flaechen-Index-Listen (Flaechen haengen zusammen, wenn eine Kante in beiden
    Flaechen dieselben UVs hat)."""
    me = ob.data
    uv = me.uv_layers.active.data
    eltern = list(range(len(me.polygons)))

    def wurzel(i):
        while eltern[i] != i:
            eltern[i] = eltern[eltern[i]]
            i = eltern[i]
        return i
    kante = {}
    for p in me.polygons:
        L = list(p.loop_indices)
        for k in range(len(L)):
            a, b = L[k], L[(k + 1) % len(L)]
            va, vb = me.loops[a].vertex_index, me.loops[b].vertex_index
            ua = (round(uv[a].uv.x / genau), round(uv[a].uv.y / genau))
            ub = (round(uv[b].uv.x / genau), round(uv[b].uv.y / genau))
            key = (va, ua, vb, ub) if va < vb else (vb, ub, va, ua)
            if key in kante:
                ra, rb = wurzel(kante[key]), wurzel(p.index)
                if ra != rb:
                    eltern[ra] = rb
            else:
                kante[key] = p.index
    gruppen = {}
    for i in range(len(me.polygons)):
        gruppen.setdefault(wurzel(i), []).append(i)
    return list(gruppen.values())


def kleine_inseln_einklappen(ob, min_flaeche=4e-4, min_breite=0.010):
    """Schmale oder kleine Inseln (Raender von Stoffdicke, Fasen) bekommen keinen eigenen Platz im Atlas: jede ihrer Flaechen
    nimmt die UV-Mitte der naechsten grossen Flaeche (3D). Sie tragen dann die Farbe der Kante daneben.
    Breite = 2 * Flaeche / Umfang (Meter). Liefert {Loop: Loops der Quellflaeche}; uv_atlas packt nur die grossen Inseln und setzt
    die eingeklappten Loops danach erneut."""
    me = ob.data
    M = ob.matrix_world
    co = np.array([tuple(M @ v.co) for v in me.vertices])
    uv = me.uv_layers.active.data
    inseln = uv_inseln(ob)
    klein, gross = [], []
    for ins in inseln:
        a = sum(me.polygons[i].area for i in ins) * M.median_scale ** 2
        rand = {}
        for i in ins:
            for ek in me.polygons[i].edge_keys:
                rand[ek] = rand.get(ek, 0) + 1
        umfang = sum(np.linalg.norm(co[a_] - co[b_]) for (a_, b_), n in rand.items() if n == 1)
        breite = 2 * a / max(umfang, 1e-9)
        (klein if (a < min_flaeche or breite < min_breite) else gross).append(ins)
    zuordnung = {}
    if not gross:                                   # nur kleine Inseln: die groesste bleibt, der Rest klappt auf sie ein
        gross = [max(klein, key=lambda ins: sum(me.polygons[i].area for i in ins))]
        klein = [ins for ins in klein if ins is not gross[0]]
    if os.environ.get("TB_DEBUG"):
        print("INSELN %s: %d gross, %d klein" % (ob.name, len(gross), len(klein)))
    if not gross or not klein:
        return zuordnung
    gf = [i for ins in gross for i in ins]
    zent = np.array([co[list(me.polygons[i].vertices)].mean(0) for i in gf])
    for ins in klein:
        for i in ins:
            p = me.polygons[i]
            c = co[list(p.vertices)].mean(0)
            q = me.polygons[gf[int(((zent - c) ** 2).sum(1).argmin())]]
            ql = tuple(q.loop_indices)
            for li in p.loop_indices:
                zuordnung[li] = ql
    uv_mitte_setzen(uv, zuordnung)
    return zuordnung


def uv_mitte_setzen(uv, zuordnung):
    """Jeder eingeklappte Loop bekommt die UV-Mitte seiner Quellflaeche: die ganze Flaeche liest dann einen Texel mitten in der
    Insel (an einer Inselecke laege er im Ausblut-Rand und koennte die Farbe einer Nachbarinsel ziehen)."""
    for li, ql in zuordnung.items():
        m = [uv[q].uv for q in ql]
        uv[li].uv = (sum(v.x for v in m) / len(m), sum(v.y for v in m) / len(m))


def uv_atlas(objs, gewichte=None, eigene=None, rand=0.008, winkel=80.0, einklappen=(2.5e-3, 0.02), form="CONCAVE"):
    """Ein gemeinsamer Atlas fuer alle objs ohne Ueberlappung.

    eigene: {name: funktion(ob)}, die UVs selbst setzt (z. B. kugel_uv); alle anderen bekommen Smart-Project.
    gewichte: {name: faktor} vergroessert die Inseln eines Teils linear (Kopf, Haende), nach gleicher Texeldichte.
    einklappen: (min. Flaeche m2, min. Breite m) fuer kleine_inseln_einklappen; None = aus.
    Liefert {name: Anteil der Atlasflaeche}.
    """
    import bpy
    import bmesh
    gewichte = gewichte or {}
    eigene = eigene or {}
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        if not ob.data.uv_layers:
            ob.data.uv_layers.new(name="UVMap")
        if ob.name in eigene:
            eigene[ob.name](ob)
    smart = [ob for ob in objs if ob.name not in eigene]
    for ob in smart:
        ob.select_set(True)
    if smart:
        # je Material getrennt abwickeln: eine Materialgrenze (Weste/Mantel) wird so zur Inselkante und bleibt auch bei
        # groben Texeln eine gerade Linie statt einer Treppe
        bpy.context.view_layer.objects.active = smart[0]
        n_mat = max(max(len(ob.data.materials), 1) for ob in smart)
        for mi in range(n_mat):
            bpy.ops.object.mode_set(mode="OBJECT")
            jemand = False
            for ob in smart:
                for p in ob.data.polygons:
                    p.select = p.material_index == mi
                    jemand |= p.select
            if not jemand:
                continue
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_mode(type="FACE")
            bpy.ops.uv.smart_project(angle_limit=math.radians(winkel), island_margin=0.0, area_weight=0.0, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    zuordnungen = {}
    if einklappen:
        for ob in smart:
            zuordnungen[ob.name] = kleine_inseln_einklappen(ob, *einklappen)
    weg_flaechen = {}
    for ob in objs:
        z = zuordnungen.get(ob.name, {})
        weg_flaechen[ob.name] = {p.index for p in ob.data.polygons if any(li in z for li in p.loop_indices)}

    def nur_grosse_waehlen():
        # eingeklappte Flaechen werden versteckt: sonst blaeht average_islands_scale ihre Null-Flaeche ins Unendliche auf
        for ob in objs:
            bm = bmesh.from_edit_mesh(ob.data)
            bm.faces.index_update()
            w = weg_flaechen[ob.name]
            for f in bm.faces:
                weg = f.index in w
                f.hide_set(weg)
                f.select_set(not weg)
            bm.select_flush_mode()
            bmesh.update_edit_mesh(ob.data)
        bpy.ops.uv.select_all(action="SELECT")

    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.context.scene.tool_settings.use_uv_select_sync = False
    bpy.ops.object.mode_set(mode="EDIT")
    nur_grosse_waehlen()
    bpy.ops.uv.average_islands_scale()
    bpy.ops.object.mode_set(mode="OBJECT")
    for ob in objs:
        k = gewichte.get(ob.name, 1.0)
        if k != 1.0:
            uv = ob.data.uv_layers.active.data
            a = np.empty(len(uv) * 2)
            uv.foreach_get("uv", a)
            uv.foreach_set("uv", a * k)
    bpy.ops.object.mode_set(mode="EDIT")
    nur_grosse_waehlen()
    bpy.ops.uv.pack_islands(rotate=True, rotate_method="CARDINAL", scale=True, margin_method="FRACTION", margin=rand, shape_method=form)
    bpy.ops.mesh.reveal(select=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for ob in objs:
        uv_mitte_setzen(ob.data.uv_layers.active.data, zuordnungen.get(ob.name, {}))
    anteil = {}
    if os.environ.get("TB_DEBUG"):
        for ob in objs:
            a = np.empty(len(ob.data.uv_layers.active.data) * 2)
            ob.data.uv_layers.active.data.foreach_get("uv", a)
            a = a.reshape(-1, 2)
            print("UVBOX %s %s %s" % (ob.name, a.min(0).round(4), a.max(0).round(4)))
    for ob in objs:
        me = ob.data
        uv = me.uv_layers.active.data
        s = 0.0
        for p in me.polygons:
            q = [uv[li].uv for li in p.loop_indices]
            for i in range(1, len(q) - 1):
                s += abs((q[i].x - q[0].x) * (q[i + 1].y - q[0].y) - (q[i + 1].x - q[0].x) * (q[i].y - q[0].y)) * 0.5
        anteil[ob.name] = s
    return anteil


def kanten(ob, material_wechsel=True, paar=None, offen=True):
    """Offene Netzkanten (nur eine Flaeche) und Kanten zwischen Flaechen verschiedenen Materials, als Strecken (k x 2 x 3,
    Weltkoordinaten). paar=(a, b): nur Kanten zwischen Material a und b (z. B. Mantel und Weste fuer die Knopfleiste)."""
    me = ob.data
    zahl, mats = {}, {}
    for p in me.polygons:
        for ek in p.edge_keys:
            zahl[ek] = zahl.get(ek, 0) + 1
            mats.setdefault(ek, set()).add(p.material_index)
    M = ob.matrix_world
    out = []
    for ek, n in zahl.items():
        if paar is not None:
            nimm = mats[ek] == set(paar)
        else:
            nimm = (offen and n == 1) or (material_wechsel and len(mats[ek]) > 1)
        if nimm:
            a, b = (M @ me.vertices[i].co for i in ek)
            out.append((tuple(a), tuple(b)))
    return np.array(out, float).reshape(-1, 2, 3)


def backen(objs, aufloesung, werte=None):
    """Rastert alle Dreiecke in den Atlas. Liefert dict mit Feldern je Texel (Zeile 0 = unten, wie Blender-Bilder):
    obj (-1 leer), flaeche, P (Ort, Welt), N (Normale), dazu px[obj] = Meter je Texel.
    werte: optional {Objektname: Array (Ecken x k)} – je Ecke gebackene Werte (etwa aus ao_ecken), werden baryzentrisch
    auf die Texel verteilt und kommen als Feld "werte" (res x res x k) zurueck."""
    res = aufloesung
    k = len(next(iter(werte.values()))[0]) if werte else 0
    WV = np.zeros((res, res, k))
    obj = np.full((res, res), -1, np.int32)
    fl = np.zeros((res, res), np.int32)
    P = np.zeros((res, res, 3))
    N = np.zeros((res, res, 3))
    px = {}
    for oi, ob in enumerate(objs):
        me = ob.data
        me.calc_loop_triangles()
        M = ob.matrix_world
        R = M.to_3x3()
        co = np.array([tuple(M @ v.co) for v in me.vertices])
        try:
            ln = np.array([tuple(R @ n.vector) for n in me.corner_normals])
        except AttributeError:
            me.calc_normals_split()
            ln = np.array([tuple(R @ l.normal) for l in me.loops])
        ln /= np.maximum(np.linalg.norm(ln, axis=1, keepdims=True), 1e-9)
        uva = np.empty(len(me.loops) * 2)
        me.uv_layers.active.data.foreach_get("uv", uva)
        uva = uva.reshape(-1, 2) * res - 0.5
        a3, auv = 0.0, 0.0
        for tri in me.loop_triangles:
            L = list(tri.loops)
            V = [me.loops[l].vertex_index for l in L]
            q = uva[L]
            p3 = co[V]
            a3 += np.linalg.norm(np.cross(p3[1] - p3[0], p3[2] - p3[0])) * 0.5
            den = (q[1, 1] - q[2, 1]) * (q[0, 0] - q[2, 0]) + (q[2, 0] - q[1, 0]) * (q[0, 1] - q[2, 1])
            auv += abs(den) * 0.5
            if abs(den) < 1e-12:
                continue
            x0, x1 = int(max(0, math.floor(q[:, 0].min()))), int(min(res - 1, math.ceil(q[:, 0].max())))
            y0, y1 = int(max(0, math.floor(q[:, 1].min()))), int(min(res - 1, math.ceil(q[:, 1].max())))
            if x1 < x0 or y1 < y0:
                continue
            X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
            w0 = ((q[1, 1] - q[2, 1]) * (X - q[2, 0]) + (q[2, 0] - q[1, 0]) * (Y - q[2, 1])) / den
            w1 = ((q[2, 1] - q[0, 1]) * (X - q[2, 0]) + (q[0, 0] - q[2, 0]) * (Y - q[2, 1])) / den
            w2 = 1 - w0 - w1
            m = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
            if m.any():
                xs, ys = X[m], Y[m]
                W = np.stack([w0[m], w1[m], w2[m]], 1)
            else:
                # Dreieck kleiner als ein Texel: es bekommt den Texel unter seinem Schwerpunkt, sofern der frei ist,
                # sonst bliebe ein winziges Teil ganz ohne Farbe (es laese die Leerfarbe)
                cx, cy = int(round(q[:, 0].mean())), int(round(q[:, 1].mean()))
                if not (0 <= cx < res and 0 <= cy < res) or obj[cy, cx] >= 0:
                    continue
                xs, ys = np.array([cx]), np.array([cy])
                W = np.full((1, 3), 1.0 / 3.0)
            obj[ys, xs] = oi
            fl[ys, xs] = tri.polygon_index
            P[ys, xs] = W @ p3
            n = W @ ln[L]
            N[ys, xs] = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
            if k and ob.name in werte:
                WV[ys, xs] = W @ werte[ob.name][V]
        px[oi] = math.sqrt(a3 / max(auv, 1e-9))
    return {"obj": obj, "flaeche": fl, "P": P, "N": N, "px": px, "res": res, "werte": WV}


def ausbluten(rgb, belegt, schritte=4):
    """Fuellt leere Texel am Inselrand mit dem Nachbarn, damit ungefilterte Kanten keine Fremdfarbe ziehen."""
    rgb = rgb.copy()
    b = belegt.copy()
    for _ in range(schritte):
        neu = b.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sb = np.roll(np.roll(b, dy, 0), dx, 1)
            sr = np.roll(np.roll(rgb, dy, 0), dx, 1)
            m = sb & ~neu
            rgb[m] = sr[m]
            neu |= m
        b = neu
    return rgb


def bild_speichern(rgb, pfad, name="atlas"):
    """rgb (res x res x 3, 0..255, Zeile 0 unten) als PNG; liefert das Blender-Bild (sRGB)."""
    import bpy
    h, w = rgb.shape[:2]
    im = bpy.data.images.get(name) or bpy.data.images.new(name, w, h, alpha=False)
    if tuple(im.size) != (w, h):
        im.scale(w, h)
    a = np.ones((h, w, 4))
    a[..., :3] = np.asarray(rgb, float) / 255.0
    im.pixels.foreach_set(a.astype(np.float32).ravel())
    im.filepath_raw = pfad
    im.file_format = "PNG"
    im.save()
    return im


def atlas_material(name, bild, rauheit=0.9):
    """Mattes Material mit ungefilterter Bildtextur (Closest, im glTF als NEAREST)."""
    import bpy
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bild
    t.interpolation = "Closest"
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rauheit
    b.inputs["Metallic"].default_value = 0.0
    return m


def material_setzen(objs, mat):
    for ob in objs:
        ob.data.materials.clear()
        ob.data.materials.append(mat)
        for p in ob.data.polygons:
            p.material_index = 0


# =================================================================================================================================
# UV-Layout als Bild
# =================================================================================================================================
def uv_layout_zeichnen(objs, atlas_rgb, skala=8, linie=(235, 225, 120)):
    """Atlas hart vergroessert, darueber jede UV-Kante als 1-px-Linie. Liefert rgb (Zeile 0 unten)."""
    res = atlas_rgb.shape[0]
    img = np.repeat(np.repeat(np.asarray(atlas_rgb, float), skala, 0), skala, 1) * 0.55
    R = res * skala
    for ob in objs:
        me = ob.data
        uv = np.empty(len(me.loops) * 2)
        me.uv_layers.active.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2) * R
        for p in me.polygons:
            L = list(p.loop_indices)
            for i in range(len(L)):
                a, b = uv[L[i]], uv[L[(i + 1) % len(L)]]
                n = int(max(2, np.abs(b - a).max() * 1.5))
                t = np.linspace(0, 1, n)[:, None]
                q = np.clip(np.round(a + (b - a) * t).astype(int), 0, R - 1)
                img[q[:, 1], q[:, 0]] = linie
    return img


# =================================================================================================================================
# Schattierung: Verdunkelung (Ambient Occlusion) und Schlagschatten je Ecke backen, fuer gemalte Schatten im PS1/PS2-Stil
# =================================================================================================================================
def bvh_aus(objs):
    """Ein BVH-Baum (Strahltest) ueber alle Objekte in Weltkoordinaten; liefert (baum, Liste Objektname je Dreieck)."""
    from mathutils.bvhtree import BVHTree
    verts, tris, wem = [], [], []
    for ob in objs:
        me = ob.data
        me.calc_loop_triangles()
        o = len(verts)
        M = ob.matrix_world
        verts.extend(tuple(M @ v.co) for v in me.vertices)
        for t in me.loop_triangles:
            tris.append(tuple(o + i for i in t.vertices))
            wem.append(ob.name)
    return BVHTree.FromPolygons(verts, tris), wem


def _halbkugel(n, seed=0):
    """n kosinusgewichtete Richtungen um +z (Fibonacci-Spirale, ohne Zufall: gleiche Werte bei jedem Lauf)."""
    i = np.arange(n) + 0.5
    r = np.sqrt(i / n)
    a = i * math.pi * (3 - math.sqrt(5)) + seed
    return np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r * r)], 1)


def ecken_normalen(ob):
    M = ob.matrix_world.to_3x3()
    n = np.array([tuple(M @ v.normal) for v in ob.data.vertices])
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def ao_ecken(objs, strahlen=48, weite=0.15, versatz=0.002, baum=None, nur=None):
    """Verdunkelung je Ecke: Anteil der Strahlen aus der Halbkugel ueber der Ecke, die innerhalb `weite` (m) irgendein Teil
    treffen, gewichtet nach Naehe (nahe Treffer zaehlen voll). Liefert {Objektname: Array (Ecken,)} mit 0 = frei, 1 = zu.
    Je Ecke statt je Texel: wenige tausend Ecken statt hunderttausend Texel, und der Verlauf wird glatt, so dass er sich
    beim Runden auf Palettenstufen zu sauberen Baendern ordnet. nur: Objektnamen, fuer die gerechnet wird (Rest 0)."""
    from mathutils import Vector
    if baum is None:
        baum, _ = bvh_aus(objs)
    H = _halbkugel(strahlen)
    aus = {}
    for ob in objs:
        if nur is not None and ob.name not in nur:
            aus[ob.name] = np.zeros(len(ob.data.vertices))
            continue
        M = ob.matrix_world
        co = np.array([tuple(M @ v.co) for v in ob.data.vertices])
        nv = ecken_normalen(ob)
        occ = np.zeros(len(co))
        for i, (p, n) in enumerate(zip(co, nv)):
            t = np.cross(n, (1.0, 0.0, 0.0) if abs(n[0]) < 0.9 else (0.0, 1.0, 0.0))
            t /= np.linalg.norm(t)
            b = np.cross(n, t)
            D = H[:, :1] * t + H[:, 1:2] * b + H[:, 2:] * n
            o = Vector(p + n * versatz)
            s = 0.0
            for d in D:
                hit = baum.ray_cast(o, Vector(d), weite)
                if hit[0] is not None:
                    s += 1.0 - 0.5 * hit[3] / weite
            occ[i] = s / len(D)
        aus[ob.name] = occ
    return aus


def schlagschatten_ecken(objs, werfer, richtung, weite=0.4, versatz=0.002, kegel=8, streuung=0.12, nur=None):
    """Schlagschatten je Ecke: Anteil der Strahlen (ein kleiner Kegel um `richtung`, Weltachsen), die ein Objekt aus `werfer`
    treffen, etwa die Hutkrempe ueber dem Gesicht. Liefert {Objektname: Array (Ecken,)} mit 0 = Licht, 1 = Schatten."""
    from mathutils import Vector
    baum, wem = bvh_aus(werfer)
    r = np.asarray(richtung, float)
    r /= np.linalg.norm(r)
    t = np.cross(r, (1.0, 0.0, 0.0) if abs(r[0]) < 0.9 else (0.0, 1.0, 0.0))
    t /= np.linalg.norm(t)
    b = np.cross(r, t)
    D = [r] + [r + streuung * (math.cos(a) * t + math.sin(a) * b) for a in np.linspace(0, 2 * math.pi, kegel, endpoint=False)]
    aus = {}
    for ob in objs:
        if nur is not None and ob.name not in nur:
            aus[ob.name] = np.zeros(len(ob.data.vertices))
            continue
        M = ob.matrix_world
        co = np.array([tuple(M @ v.co) for v in ob.data.vertices])
        nv = ecken_normalen(ob)
        sch = np.zeros(len(co))
        for i, (p, n) in enumerate(zip(co, nv)):
            o = Vector(p + n * versatz)
            sch[i] = sum(baum.ray_cast(o, Vector(d / np.linalg.norm(d)), weite)[0] is not None for d in D) / len(D)
        aus[ob.name] = sch
    return aus


def schattieren(v, verdunkelung, licht, tief=1.6, hell=0.9, schwelle=0.12, spanne=0.45):
    """Gemalte Schattierung in Palettenstufen: v (Stufe, Kommazahl) wird um bis zu `tief` Stufen dunkler, wo die gebackene
    Verdunkelung ueber `schwelle` liegt (offene Flaechen bleiben unberuehrt, damit sich echtes Licht und Textur nicht doppelt
    abdunkeln), und um bis zu `hell` Stufen heller an Lichtkanten (licht 0..1, etwa TB.verlauf(N_y, 0.5, 0.85))."""
    d = np.clip((np.asarray(verdunkelung) - schwelle) / spanne, 0, 1)
    return v - tief * d + hell * np.asarray(licht) * (1 - d)
