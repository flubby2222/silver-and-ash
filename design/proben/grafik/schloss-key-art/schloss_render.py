"""Szene, Nebel, Himmel, Bilder und glb-Export fuer das Key-Art-Schloss (Issue #939).

Die Bausteine und alle Entwuerfe (a bis g, auch die abgelehnten) liegen in tools/models/schloss/.
Aufruf (Blender 5.3):
  blender --background --python schloss_render.py -- <a|b> <modus> [aufloesung_breite]
Modus: test (nur ein schneller Held-Render), bilder (alle Bilder), export (nur glb + Dreiecke)
Alles per Skript; nichts heruntergeladen.
"""

import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Vector

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
sys.path.insert(0, os.path.join(HIER, "..", "..", "..", "..", "tools", "models", "schloss"))   # Bausteine, Entwuerfe a bis g
import schloss_bau as sb                                    # noqa: E402
import schloss_entwuerfe as se                              # noqa: E402

REPO = os.path.abspath(os.path.join(HIER, "..", "..", "..", ".."))

NEBEL = (54, 21, 38)
TAL = -92.0
MOND = (-12.0, 1000.0, 78.0)
MOND_R = 235.0

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
VAR = args[0] if args else "a"
MODUS = args[1] if len(args) > 1 else "test"
BREITE = int(args[2]) if len(args) > 2 else 960
R4 = VAR == "e"                                             # Runde 4: wie d, aber hoehere Tuerme, lesbare Bruecken, Luft
R6 = VAR == "g"                                             # Runde 6: wie f, aber kraeftige gotische Tuerme
R5 = VAR in ("f", "g")                                       # Runde 5: Mix aus d und e, Masse nimmt nach oben ab
R3 = VAR in ("d", "e", "f", "g")                               # Runde 3/4: gestaffelt, Himmelskugel, Huegel, Wald nach Dichte
R2 = VAR in ("c", "d", "e", "f", "g")                          # Runde 2/3/4: glatter Himmel, anderer Mond
BASIS = os.path.join(HIER, "runde-6" if R6 else "runde-5" if R5 else "runde-4" if R4 else "runde-3" if R3 else "runde-2") if R2 else HIER
MODELLE = os.path.join(BASIS, "modelle")
BILDER = os.path.join(BASIS, "bilder")
TEXTUREN = os.path.join(BASIS, "texturen")
if R2:
    import schloss_runde2 as sr2                            # noqa: E402
    import schloss_runde3 as sr3                            # noqa: E402
    sb.TEX_M["fels"] = 64.0                                 # grobere Felstextur gegen Moire
    if R5:
        import schloss_runde5 as sr5                        # noqa: E402
    if R6:
        import schloss_runde6 as sr6                        # noqa: E402
    if R4 or R5:
        import schloss_runde4 as sr4                        # noqa: E402
        sb.FELS_WARP = "rauschen" if R5 else True                               # Felstextur verzerrt, damit sich die Kacheln nicht wiederholen
    MOND = (-12.0, 1000.0, 170.0)
    MOND_R = 270.0


# --- Himmel ----------------------------------------------------------------------------------------------------------

def quant(idx_float, pal):
    i = np.clip(np.rint(idx_float), 0, len(pal) - 1).astype(int)
    return np.array(pal, np.uint8)[i]


def himmel_bild(w=2048, h=1024, mond_px=None):
    """Himmel mit Wolkenbaendern und Blutmond; Palette gestuft, Bayer-Raster gegen glatte Verlaeufe."""
    rr = np.random.default_rng(5)
    yy, xx = np.mgrid[0:h, 0:w]
    v = 1.0 - yy / h                                         # 1 oben ... 0 unten
    bay = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 - 0.5
    d = bay[yy % 4, xx % 4]
    # Horizont tief im Bild: der Mond sitzt etwas ueber der Mitte
    t = np.clip((v - 0.30) / 0.70, 0, 1)                    # 0 am Horizont -> 1 oben
    ramp = (1 - t) ** 1.4
    # Wolkenstreifen
    cloud = np.zeros((h, w))
    for f, a in ((0.012, 1.0), (0.031, 0.55), (0.07, 0.3)):
        px, py = rr.random(2) * 9
        cloud += a * np.sin(xx * f * 0.7 + py + 2.2 * np.sin(yy * f * 3.1 + px)) * np.sin(yy * f * 5.0 + px)
    cloud = cloud * 0.4
    # Mond
    mx, my, mr = mond_px
    dist = np.hypot(xx - mx, yy - my)
    halo = np.exp(-np.clip(dist - mr, 0, None) / (mr * 0.9))
    s = ramp * 4.2 + halo * 2.0 + cloud * 0.9 + d * 0.9
    sky = quant(s, [(10, 6, 14)] + sb.PAL_VIOLETT[:2] + sb.PAL_BLUT[1:6])
    # Scheibe
    ins = dist < mr
    nx = (xx - mx) / mr
    ny = (yy - my) / mr
    shade = 4.2 + 1.8 * (-nx * 0.4 + ny * 0.2 + 0.6) * -1 + d * 0.8
    cr = np.zeros((h, w))
    for _ in range(12):                                      # Krater und Meere
        cx_, cy_ = rr.uniform(-0.85, 0.85, 2)
        rad = rr.uniform(0.05, 0.13)
        dd = np.hypot(nx - cx_, ny - cy_)
        cr += np.where(dd < rad, -0.9 * (1 - dd / rad), 0) 
    for _ in range(5):
        cx_, cy_ = rr.uniform(-0.6, 0.6, 2)
        rad = rr.uniform(0.18, 0.34)
        dd = np.hypot(nx - cx_, ny - cy_)
        cr += np.where(dd < rad, -1.0, 0) * np.clip(1 - dd / rad, 0, 1) * 1.6
    limb = np.clip((nx ** 2 + ny ** 2), 0, 1) ** 2 * -1.6
    mi = 4.4 + cr + limb + d * 0.7 + 0.9 * np.sin(nx * 3) * 0.2
    disc = quant(mi, sb.PAL_BLUT)
    sky[ins] = disc[ins]
    return sky


def himmel_glatt(w, h, mond_px):
    """Runde 2: Himmel ohne Punktraster und ohne Palettenstufen (ADR 0012: genau, nicht spielnah)."""
    rr = np.random.default_rng(5)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    v = 1.0 - yy / h
    t = np.clip((v - 0.30) / 0.70, 0, 1)
    ramp = (1 - t) ** 1.4
    cloud = np.zeros((h, w), np.float32)
    for f, a in ((0.006, 1.0), (0.0155, 0.55), (0.035, 0.3)):
        px, py = rr.random(2) * 9
        cloud += a * np.sin(xx * f * 0.7 + py + 2.2 * np.sin(yy * f * 3.1 + px)) * np.sin(yy * f * 5.0 + px)
    cloud = cloud * 0.4
    mx, my, mr = mond_px
    dist = np.hypot(xx - mx, yy - my)
    halo = np.exp(-np.clip(dist - mr, 0, None) / (mr * 0.9))
    s = np.clip(ramp * 3.0 + halo * 1.1 + cloud * 0.5, 0, 7)
    pal = np.array([(10, 6, 14)] + sb.PAL_VIOLETT[:2] + sb.PAL_BLUT[1:6], np.float32)
    idx = np.arange(len(pal))
    sky = np.stack([np.interp(s, idx, pal[:, c]) for c in range(3)], axis=-1)
    nx = (xx - mx) / mr
    ny = (yy - my) / mr
    cr = np.zeros((h, w), np.float32)
    for _ in range(12):
        cx_, cy_ = rr.uniform(-0.85, 0.85, 2)
        rad = rr.uniform(0.05, 0.13)
        dd = np.hypot(nx - cx_, ny - cy_)
        cr += np.where(dd < rad, -0.9 * (1 - dd / rad), 0)
    for _ in range(5):
        cx_, cy_ = rr.uniform(-0.6, 0.6, 2)
        rad = rr.uniform(0.18, 0.34)
        dd = np.hypot(nx - cx_, ny - cy_)
        cr += np.where(dd < rad, -1.0, 0) * np.clip(1 - dd / rad, 0, 1) * 1.6
    limb = np.clip(nx ** 2 + ny ** 2, 0, 1) ** 2 * -1.6
    mi = np.clip(5.3 + cr + limb, 0, 7)
    pb = np.array(sb.PAL_BLUT, np.float32)
    disc = np.stack([np.interp(mi, np.arange(len(pb)), pb[:, c]) for c in range(3)], axis=-1)
    alpha = np.clip((mr - dist) / 1.6 + 0.5, 0, 1)[..., None]
    return np.clip(sky * (1 - alpha) + disc * alpha, 0, 255).astype(np.uint8)


KAM0 = Vector((4.0, -540.0, 52.0))                          # Bezugspunkt der Himmelskugel (Standpunkt des Jaegers)


def _richtungen(w, h):
    u = (np.arange(w, dtype=np.float32) + 0.5) / w
    v = 1.0 - (np.arange(h, dtype=np.float32) + 0.5) / h
    lon = (u * 2 * np.pi)[None, :] + np.zeros((h, 1), np.float32)
    lat = ((v - 0.5) * np.pi)[:, None] + np.zeros((1, w), np.float32)
    return (np.cos(lat) * np.cos(lon), np.cos(lat) * np.sin(lon), np.sin(lat)), lon, lat


def himmel_kugel_bild(w, h, md, mrad):
    """Himmel als Kugelbild (Laenge/Breite), ohne Punktraster: Verlauf nach Hoehe, Halo um den Mond, weiche Wolkenbaender."""
    rr = np.random.default_rng(5)
    (dx, dy, dz), lon, lat = _richtungen(w, h)
    ang = np.arccos(np.clip(dx * md.x + dy * md.y + dz * md.z, -1, 1))
    el = np.degrees(lat)
    t = np.clip(el / 38.0, 0, 1)
    ramp = (1 - t) ** 1.6
    xx = lon / (2 * np.pi) * 4096 / 2.6
    yy = (1 - (lat / np.pi + 0.5)) * 2048 * 2.6
    cloud = np.zeros((h, w), np.float32)
    for f, a in ((0.006, 1.0), (0.0155, 0.55), (0.035, 0.3)):
        px, py = rr.random(2) * 9
        cloud += a * np.sin(xx * f * 0.7 + py + 2.2 * np.sin(yy * f * 3.1 + px)) * np.sin(yy * f * 5.0 + px)
    cloud = cloud * 0.4
    halo = np.exp(-np.clip(ang - mrad, 0, None) / (mrad * 0.9))
    sv = np.clip(ramp * 3.0 + halo * 1.1 + cloud * 0.5, 0, 7)
    pal = np.array([(10, 6, 14)] + sb.PAL_VIOLETT[:2] + sb.PAL_BLUT[1:6], np.float32)
    idx = np.arange(len(pal))
    return np.stack([np.interp(sv, idx, pal[:, c]) for c in range(3)], axis=-1).clip(0, 255).astype(np.uint8)


def mond_bild(w, h):
    """Mondtextur als Kugelbild: Krater und Maria, die zur Kamera (Richtung -y) zeigen."""
    rr = np.random.default_rng(7)
    (dx, dy, dz), lon, lat = _richtungen(w, h)
    cr = np.zeros((h, w), np.float32)

    def richtung(a, b):
        lo, la = 3 * np.pi / 2 + a, b
        return np.array([math.cos(la) * math.cos(lo), math.cos(la) * math.sin(lo), math.sin(la)], np.float32)
    for _ in range(14):
        c = richtung(*rr.uniform(-0.95, 0.95, 2))
        rad = rr.uniform(0.04, 0.12)
        a = np.arccos(np.clip(dx * c[0] + dy * c[1] + dz * c[2], -1, 1))
        cr += np.where(a < rad, -0.9 * (1 - a / rad), 0)
    for _ in range(5):
        c = richtung(*rr.uniform(-0.7, 0.7, 2))
        rad = rr.uniform(0.18, 0.34)
        a = np.arccos(np.clip(dx * c[0] + dy * c[1] + dz * c[2], -1, 1))
        cr += -1.0 * np.clip(1 - a / rad, 0, 1) * 1.6
    mi = np.clip(5.5 + cr, 0, 6)
    pb = np.array(sb.PAL_BLUT, np.float32)
    return np.stack([np.interp(mi, np.arange(len(pb)), pb[:, c]) for c in range(3)], axis=-1).clip(0, 255).astype(np.uint8)


def _kugel(name, r, mitte, img, nlon=96, nlat=48, mond=False):
    import bmesh
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")

    def pt(i, j):
        lo, la = 2 * math.pi * i / nlon, math.pi * (j / nlat - 0.5)
        return Vector((math.cos(la) * math.cos(lo), math.cos(la) * math.sin(lo), math.sin(la))) * r + Vector(mitte)
    for j in range(nlat):
        for i in range(nlon):
            vs = [pt(i, j), pt(i + 1, j), pt(i + 1, j + 1), pt(i, j + 1)]
            uvs = [(i / nlon, j / nlat), ((i + 1) / nlon, j / nlat), ((i + 1) / nlon, (j + 1) / nlat), (i / nlon, (j + 1) / nlat)]
            bv = [bm.verts.new(v) for v in vs]
            f = bm.faces.new(bv)
            for lp, uv in zip(f.loops, uvs):
                lp[uvl].uv = uv
    bm.to_mesh(me)
    bm.free()
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation, t.extension = img, "Linear", "REPEAT"
    e.inputs["Strength"].default_value = 1.0
    if mond:
        lw = nt.nodes.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.5
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        mul.inputs[1].default_value = 0.7
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        mx.inputs["B"].default_value = (0.02, 0.003, 0.006, 1.0)
        nt.links.new(lw.outputs["Facing"], mul.inputs[0])
        nt.links.new(mul.outputs[0], mx.inputs["Factor"])
        nt.links.new(t.outputs["Color"], mx.inputs["A"])
        nt.links.new(mx.outputs["Result"], e.inputs["Color"])
    else:
        nt.links.new(t.outputs["Color"], e.inputs["Color"])
    nt.links.new(e.outputs[0], out.inputs["Surface"])
    me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.visible_shadow = False
    return ob


def himmel_kugel():
    md = (Vector(MOND) - KAM0)
    dist = md.length
    md.normalize()
    mrad = math.atan(MOND_R / dist)
    arr = himmel_kugel_bild(4096, 2048, md, mrad)[::-1]
    img = sb.bild("himmel", arr, os.path.join(TEXTUREN, "schloss_himmel.png"))
    img.pack()
    _kugel("himmel", 2600.0, KAM0, img)
    arr = mond_bild(2048, 1024)[::-1]
    img = sb.bild("mond", arr, os.path.join(TEXTUREN, "schloss_mond.png"))
    img.pack()
    _kugel("mond", MOND_R, MOND, img, mond=True)


def himmel_plane(zentrum_y=1100.0, breite=3800.0, hoehe=1900.0):
    w, h = (4096, 2048) if R2 else (2048, 1024)
    # Mond in Bildpunkten: Weltposition auf der Ebene -> Pixel
    cx_w, cz_w = MOND[0], MOND[2]
    z0 = cz_w - hoehe * 0.30                                  # Horizont (Ebenenunterkante liegt bei 30 % Hoehe)
    ymin = z0 - hoehe * 0.0
    # Ebene: z von zmin bis zmin+hoehe; Pixel (v=0 oben)
    zmin = -330.0
    mx = (cx_w + breite / 2) / breite * w
    my = (1 - (cz_w - zmin) / hoehe) * h
    mr = MOND_R / breite * w
    arr = (himmel_glatt if R2 else himmel_bild)(w, h, (mx, my, mr))[::-1]
    img = sb.bild("himmel", arr, os.path.join(TEXTUREN, "schloss_himmel.png"))
    img.pack()
    m = bpy.data.materials.new("himmel")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    e = nt.nodes.new("ShaderNodeEmission")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation, t.extension = img, ("Linear" if R2 else "Closest"), "EXTEND"
    e.inputs["Strength"].default_value = 1.0
    nt.links.new(t.outputs["Color"], e.inputs["Color"])
    nt.links.new(e.outputs[0], out.inputs["Surface"])
    me = bpy.data.meshes.new("himmel")
    x0, x1, z0, z1 = -breite / 2, breite / 2, zmin, zmin + hoehe
    me.from_pydata([(x0, zentrum_y, z0), (x1, zentrum_y, z0), (x1, zentrum_y, z1), (x0, zentrum_y, z1)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for li, uvv in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]):
        uv.data[li].uv = uvv
    me.materials.append(m)
    ob = bpy.data.objects.new("himmel", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


# --- Gelaende und Wald -----------------------------------------------------------------------------------------------

def welt_hoehe(X, Y, kamera_y):
    r = np.hypot(X, Y - 10)
    ramp = np.clip((r - 300) / 220, 0, 1) ** 1.2
    nah = np.clip(np.hypot(X - 5, Y - kamera_y) / 230.0, 0, 1) ** 1.5
    hills = ramp * nah * np.clip(44 + 15 * sb._noise(X, Y, 5, ((0.011, 1.0), (0.028, 0.5), (0.07, 0.2))), 0, None)
    bump = 128 * np.exp(-(((X - 5) / 150) ** 2 + ((Y - kamera_y) / 105) ** 2))
    rise = np.clip((Y - 240) / 500, 0, 1) * 38
    fade = np.clip(np.minimum.reduce([X + 150, 150 - X, Y + 150, 110 - Y]) / 20.0, -1, 1)
    inner = np.where(fade > 0, 0, 0)
    drop = 0.0 if R2 else -9.0 * np.clip(np.minimum.reduce([X + 150, 150 - X, Y + 150, 110 - Y]) / 20.0, 0, 1)
    if R3:
        rc = np.hypot(X - 5, Y - 60)
        wave = 15.0 * sb._noise(X, Y, 21, ((0.006, 1.0), (0.015, 0.55), (0.04, 0.2))) * np.clip((rc - 190) / 140, 0, 1)
        wave2 = 6.0 * sb._noise(X, Y, 33, ((0.02, 1.0), (0.05, 0.4))) * np.clip((rc - 150) / 120, 0, 1)
        return TAL + hills + bump + rise + drop + inner + wave + wave2
    return TAL + hills + bump + rise + drop + inner


def gelaende_flaeche(b, kamera_y, step=12.0):
    xs = np.arange(-900, 900 + 0.1, step)
    ys = np.arange(kamera_y - 250, 800 + 0.1, step)
    X, Y = np.meshgrid(xs, ys)
    Z = welt_hoehe(X, Y, kamera_y)
    ny_, nx_ = X.shape
    for j in range(ny_ - 1):
        for i in range(nx_ - 1):
            p = [(X[j, i], Y[j, i], Z[j, i]), (X[j, i + 1], Y[j, i + 1], Z[j, i + 1]),
                 (X[j + 1, i + 1], Y[j + 1, i + 1], Z[j + 1, i + 1]), (X[j + 1, i], Y[j + 1, i], Z[j + 1, i])]
            for t in ((0, 1, 2), (0, 2, 3)):
                pts = [Vector(p[k]) for k in t]
                n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
                if n.z < 0:
                    pts = [pts[0], pts[2], pts[1]]
                b.face("boden", pts, uv=[(q.x / 30, q.y / 30) for q in pts])


def wald3(b, kamera_y, g, seed=4):
    """Runde 3: unregelmaessig verteilt (Lichtungen und Dickichte), zum Schloss hin dichter, Baumgroessen verschieden."""
    rr = random.Random(seed)
    step = 13.0
    for x in np.arange(-880, 880, step):
        for y in np.arange(kamera_y - 230, 760, step):
            px, py = x + rr.uniform(-6.5, 6.5), y + rr.uniform(-6.5, 6.5)
            if float(g.z(px, py)) > TAL + 1.2 or math.hypot(px - 4, py - kamera_y) < (135 if R5 else 200):
                continue
            dc = math.hypot(px - 5, py - 60)
            clump = float(sb._noise(np.array(px), np.array(py), 51, ((0.012, 1.0), (0.03, 0.6))))
            dens = (1.3 if R5 else 1.05 if R4 else 0.75) + 0.9 * clump + 0.8 * math.exp(-max(dc - 120, 0) / 140.0)
            if rr.random() > dens:
                continue
            z = float(welt_hoehe(np.array(px), np.array(py), kamera_y))
            if z < TAL + 1.5 and rr.random() < 0.3:
                continue
            gr = math.exp(rr.gauss(0.0, 0.38))
            h = 21.0 * gr * (1.15 if z > TAL + 40 else 1.0)
            h = max(7.0, min(h, 48.0))
            if math.hypot(px - 4, py - kamera_y) < 470:
                baum(b, px, py, z - 1.0, h * 1.35, rr, mat="baum_nah")
            else:
                baum(b, px, py, z - 1.0, h, rr)


def wald(b, kamera_y, seed=4, g=None):
    if R3:
        return wald3(b, kamera_y, g, seed)
    rr = random.Random(seed)
    step = 17.0
    for x in np.arange(-880, 880, step):
        for y in np.arange(kamera_y - 230, 760, step):
            px, py = x + rr.uniform(-8, 8), y + rr.uniform(-8, 8)
            if R2:
                if float(g.z(px, py)) > TAL + 1.2:                          # nicht auf dem Felsen (Fuss bleibt frei)
                    continue
            elif min(px + 175, 175 - px, py + 175, 135 - py) > -12:          # nicht auf dem Schlossfelsen
                continue
            if math.hypot(px - 5, py - kamera_y) < 130:                    # Kuppe des Jaegers frei
                continue
            z = float(welt_hoehe(np.array(px), np.array(py), kamera_y))
            if z < TAL + 1.5 and rr.random() < 0.25:
                continue
            if rr.random() < 0.2:
                continue
            h = rr.uniform(15, 27) * (1.2 if z > TAL + 40 else 1.0)
            if R2 and math.hypot(px - 4, py - kamera_y) < 470:               # vordere Staffel: dunkler, hoeher
                baum(b, px, py, z - 1.0, h * 1.5, rr, mat="baum_nah")
            else:
                baum(b, px, py, z - 1.0, h, rr)


def baum(b, x, y, z, h, rr, mat="baum"):
    """Tanne: zwei Kegelstufen, sechs Seiten."""
    n = 6
    rot = rr.random()
    for (z0, hh, r) in ((0.18, 0.62, 0.20), (0.5, 0.5, 0.15)):
        a = [Vector((x + h * r * math.cos(rot + 2 * math.pi * i / n), y + h * r * math.sin(rot + 2 * math.pi * i / n),
                     z + h * z0)) for i in range(n)]
        tip = Vector((x, y, z + h * (z0 + hh)))
        for i in range(n):
            j = (i + 1) % n
            b.face(mat, [a[i], a[j], tip], ctr=(x, y, None), scale=10.0)


# --- Materialien mit Nebel ------------------------------------------------------------------------------------------

KAM_KNOTEN = []


def nebel_einbauen(m, dichte=0.00040, hoehen=True):
    if not m.use_nodes:
        return
    nt = m.node_tree
    out = [n for n in nt.nodes if n.bl_idname == "ShaderNodeOutputMaterial"][0]
    src = out.inputs["Surface"].links[0].from_node
    srcsock = out.inputs["Surface"].links[0].from_socket
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    dist = nt.nodes.new("ShaderNodeVectorMath")
    dist.operation = "DISTANCE"
    KAM_KNOTEN.append(dist)
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = -dichte
    ex = nt.nodes.new("ShaderNodeMath")
    ex.operation = "EXPONENT"
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(geo.outputs["Position"], dist.inputs[0])
    nt.links.new(dist.outputs["Value"], mul.inputs[0])
    nt.links.new(mul.outputs[0], ex.inputs[0])
    nt.links.new(ex.outputs[0], inv.inputs[1])
    fac = inv
    if hoehen:                                         # Talnebel: tiefe Lagen dichter
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Position"], sep.inputs[0])
        h1 = nt.nodes.new("ShaderNodeMapRange")
        h1.inputs["From Min"].default_value = -45.0
        h1.inputs["From Max"].default_value = -95.0
        h1.inputs["To Min"].default_value = 0.0
        h1.inputs["To Max"].default_value = 0.12 if R2 else 0.3
        h1.clamp = True
        nt.links.new(sep.outputs["Z"], h1.inputs["Value"])
        mx = nt.nodes.new("ShaderNodeMath")
        mx.operation = "MAXIMUM"
        nt.links.new(inv.outputs[0], mx.inputs[0])
        nt.links.new(h1.outputs["Result"], mx.inputs[1])
        fac = mx
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (NEBEL[0] / 255, NEBEL[1] / 255, NEBEL[2] / 255, 1)
    em.inputs["Strength"].default_value = 1.0
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(fac.outputs[0], mix.inputs["Fac"])
    nt.links.new(srcsock, mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs["Surface"])


def kamera_nebel(pos):
    for k in KAM_KNOTEN:
        k.inputs[1].default_value = tuple(pos)


# --- Szene -----------------------------------------------------------------------------------------------------------

def szene_leeren():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def licht(schloss_objekte):
    sc = bpy.context.scene
    extra = ()
    if R2:                                                 # Randlicht von rechts und von unten (Unterbau, Haengekegel)
        extra = (("rand_rechts", (1.0, 0.42, 0.28), 2.2, Vector((-1.0, 0.15, -0.12))),
                 ("rand_unten", (0.85, 0.38, 0.55), 1.8, Vector((0.25, 0.6, 0.55))))
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.26, 0.05, 0.08, 1)
    bg.inputs["Strength"].default_value = 0.6
    d = Vector((0, 0, 0)) - Vector(MOND)
    # Mondlicht von hinten (rot), schwacher kuehler Fuellstrahl von vorn-links (violett)
    for name, farbe, st, richtung in (("mond", (1.0, 0.28, 0.20), 4.2, Vector((0.02, -1.0, -0.06))),
                                      ("fuell", (0.50, 0.40, 0.92), 2.3, Vector((0.55, 0.75, -0.42)))) + extra:
        ld = bpy.data.lights.new(name, "SUN")
        ld.color, ld.energy = farbe, st
        ld.angle = math.radians(2.0)
        ob = bpy.data.objects.new(name, ld)
        ob.rotation_euler = richtung.to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(ob)
        if name != "mond":
            col = bpy.data.collections.new("nur_schloss_" + name)
            for o in schloss_objekte:
                col.objects.link(o)
            ob.light_linking.receiver_collection = col


def kamera(name, pos, ziel, brennweite, breite, hoehe):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new(name)
    cd.lens, cd.sensor_width = brennweite, 36
    cd.clip_end = 6000
    ob = bpy.data.objects.new(name, cd)
    ob.location = pos
    ob.rotation_euler = (Vector(ziel) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(ob)
    return ob


def render(cam, pfad, breite, hoehe, samples=40):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.render.resolution_x, sc.render.resolution_y = breite, hoehe
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = pfad
    kamera_nebel(cam.location)
    bpy.ops.render.render(write_still=True)


# --- Nachbearbeitung -------------------------------------------------------------------------------------------------

def laden(pfad):
    img = bpy.data.images.load(pfad)
    w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[:, :, :3]
    bpy.data.images.remove(img)
    return a


def speichern(arr, pfad):
    h, w = arr.shape[:2]
    img = bpy.data.images.new("tmp", w, h)
    rgba = np.concatenate([np.clip(arr, 0, 1), np.ones((h, w, 1), np.float32)], axis=2)
    img.pixels = rgba.ravel()
    img.filepath_raw = pfad
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def boxblur(a, r):
    out = a
    for axis in (0, 1):
        c = np.cumsum(np.pad(out, [(r + 1, r) if k == axis else (0, 0) for k in range(3)], mode="edge"), axis=axis)
        n = 2 * r + 1
        sl_hi = [slice(None)] * 3
        sl_lo = [slice(None)] * 3
        sl_hi[axis] = slice(n, None)
        sl_lo[axis] = slice(0, -n)
        out = (c[tuple(sl_hi)] - c[tuple(sl_lo)]) / n
    return out


def nachbild(a, bloom=0.5):
    """Weiche Lichtglut um helle Stellen (Mond, Fenster) und leichte Vignette."""
    hell = np.clip(a - 0.55, 0, None)
    g = hell
    for r in (3, 9, 24):
        g = g + boxblur(boxblur(hell, r), max(1, r // 2)) * 0.9
    out = a + g * bloom
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    v = 1 - 0.28 * (((xx / w - 0.5) * 1.6) ** 2 + ((yy / h - 0.5) * 1.6) ** 2)
    return np.clip(out * v[..., None], 0, 1)


def ausschnitt(a, ar, cx=0.5, cy=0.5, breite_anteil=1.0):
    h, w = a.shape[:2]
    cw = int(w * breite_anteil)
    ch = int(cw / ar)
    if ch > h:
        ch = h
        cw = int(ch * ar)
    x0 = int(np.clip(cx * w - cw / 2, 0, w - cw))
    y0 = int(np.clip(cy * h - ch / 2, 0, h - ch))
    return a[y0:y0 + ch, x0:x0 + cw]


def verkleinern(a, w, h):
    H, W = a.shape[:2]
    fy, fx = H / h, W / w
    ys = np.linspace(0, H, h + 1).astype(int)
    xs = np.linspace(0, W, w + 1).astype(int)
    out = np.zeros((h, w, 3), np.float32)
    cs = np.cumsum(np.cumsum(np.pad(a, ((1, 0), (1, 0), (0, 0))), axis=0), axis=1)
    for j in range(h):
        y0, y1 = ys[j], max(ys[j + 1], ys[j] + 1)
        row = cs[y1, :, :] - cs[y0, :, :]
        out[j] = (row[xs[1:]] - row[xs[:-1]]) / ((y1 - y0) * np.maximum(xs[1:] - xs[:-1], 1))[:, None]
    return out


# --- Aufbau ----------------------------------------------------------------------------------------------------------

def bauen():
    szene_leeren()
    os.makedirs(MODELLE, exist_ok=True)
    os.makedirs(BILDER, exist_ok=True)
    os.makedirs(TEXTUREN, exist_ok=True)
    lr = random.Random(5)
    g = sr6.GelaendeG() if R6 else sr3.GelaendeD() if R3 else sr2.GelaendeC() if R2 else se.gelaende(VAR)
    b = sb.Bau()
    (sr6.entwurf_g if R6 else sr5.entwurf_f if R5 else sr4.entwurf_e if R4 else sr3.entwurf_d if R3 else sr2.entwurf_c if R2 else se.entwurf_a if VAR == "a" else se.entwurf_b)(b, g, lr)
    schloss_dreiecke = b.tris()
    fb = sb.Bau()
    if R3:
        sb.felsen(fb, g, -320, 330, -260, 330, step=7.0)
    elif R2:
        sb.felsen(fb, g, -300, 300, -260, 200, step=6.0)
    else:
        sb.felsen(fb, g)
    fels_dreiecke = fb.tris()
    for m, fl in fb.f.items():
        b.f.setdefault(m, []).extend(fl)
    mats = sb.materialien(TEXTUREN)
    obs = sb.objekte(b, mats, name="schloss_" + VAR)
    return b, g, obs, mats, schloss_dreiecke, fels_dreiecke


def umwelt(kamera_y, mats, g=None):
    ub = sb.Bau()
    gelaende_flaeche(ub, kamera_y)
    wald(ub, kamera_y, g=g)
    mats["baum_nah"] = sb.material("baum_nah", farbe=(2, 1, 5))
    mats["vorn"] = sb.material("vorn", farbe=(2, 2, 5))
    mats["boden"] = sb.material("boden", farbe=(6, 5, 10) if R2 else (10, 8, 14))
    mats["baum"] = sb.material("baum", farbe=(6, 5, 12))
    return sb.objekte(ub, mats, name="umwelt")


def main_silhouette(obs, kam_y, ziel, lens, hoehe):
    schwarz = sb.material("schwarz", licht=(0, 0, 0), staerke=1.0)
    for o in obs:
        o.data.materials.clear()
        o.data.materials.append(schwarz)
    cam = kamera("silhouette", (4.0, kam_y, 52.0), ziel, lens, 1, 1)
    pf = os.path.join(BILDER, f"{VAR}_silhouette.png")
    render(cam, pf, BREITE, hoehe, samples=16)
    sv = nachbild(laden(pf))
    speichern(sv, pf)
    speichern(verkleinern(ausschnitt(sv, 462 / 174, 0.5, 0.34 if R5 else 0.45, 1.0), 462, 174),
              os.path.join(BILDER, f"{VAR}_silhouette_kapsel_462x174.png"))


def main():
    b, g, obs, mats, tri_s, tri_f = bauen()
    print("DREIECKE schloss", tri_s, "fels", tri_f, "gesamt", tri_s + tri_f, flush=True)

    # glb: nur Schloss und Fels
    if MODUS in ("export", "bilder"):
        for o in bpy.context.scene.objects:
            o.select_set(False)
        for o in obs:
            o.select_set(True)
        bpy.ops.export_scene.gltf(filepath=os.path.join(MODELLE, f"schloss_{VAR}.glb"), export_format="GLB",
                                  use_selection=True, export_apply=True)
        for o in bpy.context.scene.objects:
            o.select_set(False)
    if MODUS == "export":
        return

    kam_y = -540.0
    umwelt_obs = umwelt(kam_y, mats, g)
    if R3:
        himmel_kugel()
    else:
        himmel_plane()
    for k, m in mats.items():
        if k not in ("licht", "licht2", "himmel"):
            if R2 and k not in ("boden", "baum", "baum_nah", "vorn"):
                nebel_einbauen(m, dichte=0.00030)
            else:
                nebel_einbauen(m, dichte=(0.00016 if k in ('baum', 'baum_nah') else 0.00034)) if R2 else nebel_einbauen(m)
        elif k in ("licht", "licht2"):
            nebel_einbauen(m, dichte=0.0006, hoehen=False)
    licht(obs)
    sc = bpy.context.scene

    ziel = (-2.0, 50.0, 92.0) if (R4 or R5) else (-2.0, 50.0, 78.0) if R3 else (-2.0, 20.0, 70.0) if R2 else (-2.0, 20.0, 34.0)
    LENS = 34.0 if R2 else 52.0
    tx = 14.0 if VAR == "a" else -14.0
    held = kamera("held", (4.0, kam_y, 52.0), ziel, LENS, 1, 1)
    hoehe = int(BREITE * 9 / 16)
    pfad_held = os.path.join(BILDER, f"{VAR}_held.png")
    render(held, pfad_held, BREITE, hoehe)
    a = nachbild(laden(pfad_held))
    speichern(a, pfad_held)
    if MODUS == "test":
        return

    def bild_von(name, pos, ziel_, lens, w=1280, samples=36):
        cam = kamera(name, pos, ziel_, lens, 1, 1)
        pf = os.path.join(BILDER, f"{VAR}_{name}.png")
        render(cam, pf, w, int(w * 9 / 16), samples=samples)
        speichern(nachbild(laden(pf)), pf)
        return pf

    if R3:
        bild_von("vorn", (tx, -420.0, 30.0), (0.0, 40.0, 80.0), 36.0)
        bild_von("seite", (620.0, -60.0, 60.0), (0.0, 50.0, 85.0), 36.0)
        bild_von("hinten", (-20.0, 640.0, 60.0), (0.0, 50.0, 85.0), 36.0)
        bild_von("oben", (190.0, -330.0, 330.0), (0.0, 55.0, 70.0), 38.0)
        bild_von("spielaufloesung", (4.0, kam_y, 52.0), ziel, LENS, w=854)
    elif R2:
        bild_von("vorn", (tx, -420.0, 30.0), (0.0, 20.0, 80.0), 36.0)
        bild_von("seite", (560.0, -40.0, 40.0), (0.0, 10.0, 80.0), 36.0)
        bild_von("hinten", (-20.0, 520.0, 50.0), (0.0, 10.0, 80.0), 36.0)
        bild_von("oben", (120.0, -380.0, 300.0), (0.0, 20.0, 60.0), 38.0)
        bild_von("spielaufloesung", (4.0, kam_y, 52.0), ziel, LENS, w=854)
    else:
        bild_von("vorn", (tx, -330.0, 16.0), (0.0, 20.0, 42.0), 38.0)
        bild_von("seite", (420.0, -40.0, 24.0), (0.0, 10.0, 40.0), 38.0)
        bild_von("hinten", (-20.0, 400.0, 30.0), (0.0, 10.0, 36.0), 40.0)
        bild_von("oben", (90.0, -300.0, 210.0), (0.0, 20.0, 30.0), 38.0)
        bild_von("spielaufloesung", (4.0, kam_y, 52.0), ziel, 52.0, w=854)
        bild_von("ferne", (4.0, kam_y, 52.0), ziel, 26.0)

    # Kapsel 462 x 174 aus dem hochaufgeloesten Held
    cap = verkleinern(ausschnitt(a, 462 / 174, 0.5, 0.34 if R5 else 0.45 if R2 else 0.40, 1.0), 462, 174)
    speichern(cap, os.path.join(BILDER, f"{VAR}_kapsel_462x174.png"))

    if R2:
        main_silhouette(obs, kam_y, ziel, LENS, hoehe)
        return

    # Vergleich im selben Massstab: Spielmodelle am Tor
    gast = []
    vx_, vy_ = (-50.0, -140.0) if VAR == "a" else (52.0, -140.0)
    d0 = Vector((vx_ - tx, vy_ + 39.5, 0)).normalized()
    q0 = Vector((-d0.y, d0.x, 0))
    for name, s_, off in (("ghoul", 9.0, -1.2), ("door_frame_normal_a", 12.5, 1.0), ("column_intact", 16.0, -1.5)):
        vor = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=os.path.join(REPO, "assets", "models", name + ".glb"))
        neu_ = [o for o in bpy.data.objects if o not in vor]
        px, py = tx + d0.x * s_ + q0.x * off, -39.5 + d0.y * s_ + q0.y * off
        dg = bpy.context.evaluated_depsgraph_get()
        ok, ort, _, _, _, _ = sc.ray_cast(dg, Vector((px, py, 60.0)), Vector((0, 0, -1)), distance=200.0)
        zz = ort.z if ok else 2.0
        print("PLATZ", name, ok, zz)
        for o in neu_:
            if o.parent is None:
                o.location = (px, py, zz)
                o.rotation_euler[2] = math.atan2(d0.y, d0.x) + math.pi
        gast += neu_
    cx_, cy_ = tx + d0.x * 12.0, -39.5 + d0.y * 12.0
    bild_von("vergleich_tor", (cx_ + d0.x * 20 + q0.x * 5, cy_ + d0.y * 20 + q0.y * 5, 8.0), (tx, -39.5, 9.0), 45.0, w=1280, samples=48)
    for o in gast:
        bpy.data.objects.remove(o)

    # Silhouette: Schloss schwarz vor dem Himmel, Rest Nebel
    schwarz = sb.material("schwarz", licht=(0, 0, 0), staerke=1.0)
    for o in obs:
        o.data.materials.clear()
        o.data.materials.append(schwarz)
    for nm, lens in (("silhouette", 52.0), ("silhouette_ferne", 26.0)):
        cam = kamera(nm, (4.0, kam_y, 52.0), ziel, lens, 1, 1)
        pf = os.path.join(BILDER, f"{VAR}_{nm}.png")
        render(cam, pf, BREITE, hoehe, samples=16)
        sv = nachbild(laden(pf))
        speichern(sv, pf)
        if nm == "silhouette":
            cs = verkleinern(ausschnitt(sv, 462 / 174, 0.5, 0.40, 1.0), 462, 174)
            speichern(cs, os.path.join(BILDER, f"{VAR}_silhouette_kapsel_462x174.png"))


if __name__ == "__main__":
    main()



