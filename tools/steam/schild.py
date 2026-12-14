"""Schild-Baustein fuer Silver & Ash: das Logo als echtes 3D-Modell in Blender, mit Licht gerendert (Cycles).

Ein Schild besteht aus einem Traeger (Eisentafel, Bronzeband, Steinplatte), erhabenen Silber-Buchstaben (Gerippe aus
`logo.py`, als Prismen mit Fase), Glut im "&" und gotischen Beschlaegen (Nieten, Dornen, Krabben, Kreuzblume, Maßwerk).
Alle Oberflaechen sind prozedural (Rost, Patina, Kratzer, Hammerdellen, Russ in den Tiefen, Asche auf den Oberseiten).

Als Bibliothek:   schild.logo_rgba(breite_px, entwurf="A", text="SILVER & ASH", verzierung=1.0)  -> (h, w, 4), 0..255
Als Skript:       blender -b --python tools/steam/schild.py -- <ordner> [A|B|C ...] [--text "..."] [--breite 1800]
                                                                [--verzierung 1.0] [--cache <ordner>]
Rendern dauert je Schild etwa eine Minute; Ergebnisse werden zwischengespeichert (Ordner --cache oder SCHILD_CACHE).
Kleine Formate (unter 700 px Breite) nehmen automatisch die vereinfachte Fassung (verzierung 0.3: kein Maßwerk, weniger
Nieten und Dornen, groebere Buchstaben).
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import logo as lg  # noqa: E402

try:
    import bpy
    import bmesh
    from mathutils import Vector
except ImportError:  # nur zum Lesen ausserhalb von Blender
    bpy = None


# ---------------------------------------------------------------------------------------------------------------
# Entwuerfe: Federform der Buchstaben, Traegerform, Material
# ---------------------------------------------------------------------------------------------------------------
def _rot(pts, deg):
    return lg._rot(pts, deg)


ENTWUERFE = {
    # A Eisentafel: spitzer Giebel, Eckdornen, Nieten, Kreuzblume; geschmiedetes Eisen mit Rost und Russ
    "A": dict(traeger="eisen", kiel=lg._raute(0.100, 0.145), klein=0.80, spur=0.07, serife=0.0, tiefe=0.075,
              rand=0.55, akzent="&"),
    # B Wappenband: Banner mit Schwalbenschwanz-Enden und Rosetten; alte Bronze mit Patina, schraege Breitfeder
    "B": dict(traeger="band", kiel=lg._rechteck(0.115, 0.030, -26), klein=0.92, spur=0.075, serife=0.0, tiefe=0.065,
              rand=0.50, akzent="&"),
    # C Steinplatte: Spitzbogenplatte mit Krabben, Maßwerk und Kreuzblume; dunkler Stein mit Asche, Antiqua mit Fusslinien
    # B mit eigener Schrift (Schriftrunde S1): gleiches Band, Buchstaben aus schrift.py
    "B_T": dict(traeger="band", schrift="textura", tiefe=0.07, rand=0.50, akzent="&", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1, serife=0.0),
    "B_S": dict(traeger="band", schrift="schwabach", tiefe=0.07, rand=0.50, akzent="&", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1, serife=0.0),
    "B_L": dict(traeger="band", schrift="lombarde", tiefe=0.07, rand=0.50, akzent="&", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1, serife=0.0),
    # S2: echte Fraktur; Buchstaben zu einem Koerper vereinigt (keine Nahtstreifen), plastische Fase, & im Metall des Textes
    "B_F": dict(traeger="band", schrift="fraktur", tiefe=0.11, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                serife=0.0, text="Silver & Ash", vereint=True, gross=1.16, fase=0.018, schrumpf=1.0),
    # S3: Fraktur nach Referenzstudie (schmal, dicht, gegabelte Oberlaengen); schmaler als S2, daher groessere Buchstaben
    "B_F3": dict(traeger="band", schrift="fraktur3", tiefe=0.11, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                 serife=0.0, text="Silver & Ash", vereint=True, gross=1.16, fase=0.018, schrumpf=1.0),
    # S4: Lombarde (runde Unzialformen), nur Versalien, vereinte Form ohne Nahtstreifen
    "B_L4": dict(traeger="band", schrift="lombarde4", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                 serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0),
    # Logo final: S1-Lombarde (Stil lombarde, unveraendert) als vereinte Form mit Fase, wie B_L4
    # Rost und Patina bleiben als Option: B_L1R (alte Fassung); B_L1V ist die edle Fassung (Gold, Emaille-Rot, Nachtblau)
    "B_L1R": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                  serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0),
    "B_L1B": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                  serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0, material="edel_blau"),
    "B_L1B2": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                   serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0, material="edel_blau2"),
    "B_L1B3": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                   serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0, material="edel_blau3", schlicht=True),
    "B_L1B4": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                   serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0, material="edel_blau3", schlicht=True,
                   gerade=True),
    "B_L1V": dict(traeger="band", schrift="lombarde", tiefe=0.10, rand=0.55, akzent="", kiel=lg._raute(0.1, 0.1), klein=1.0, spur=0.1,
                  serife=0.0, text="SILVER & ASH", vereint=True, gross=1.0, fase=0.014, schrumpf=1.0, material="edel"),
    "C": dict(traeger="stein", kiel=lg._rechteck(0.078, 0.078), klein=1.0, spur=0.15, serife=0.155, tiefe=0.07,
              rand=0.60, akzent="&"),
}


def buchstaben(text, st, grob=1.0):
    """Polygone (x, y in Versalhoehen, y nach unten) je Buchstabe: Liste (zeichen, [Polygone]), Gesamtbreite."""
    if st.get("schrift"):
        import schrift
        lay, br = schrift.text_umriss(text, st["schrift"])
        k = st.get("gross", 1.0)  # Schrift im Band vergroessern (um die Mitte der Versalhoehe)
        return [(ch, [[(x * k, 0.5 + (y - 0.5) * k) for x, y in q] for q in ps]) for ch, ps in lay], br * k
    st = dict(st)
    st["kiel"] = [(x * grob, y * grob) for x, y in st["kiel"]]
    lay, breite = lg._anordnen(text, st)
    out = []
    for ch, x, sc in lay:
        w, zuege = lg.SKELETT[ch]
        kiel = [(kx * sc, ky * sc) for kx, ky in st["kiel"]]
        oy = 1 - sc
        polys = []
        for zug in zuege:
            pts = [(x + px * sc, oy + py * sc) for px, py in zug]
            for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
                polys.append(lg._huelle([(ax + dx, ay + dy) for dx, dy in kiel] + [(bx + dx, by + dy) for dx, dy in kiel]))
            if st["serife"] > 0 and ch not in "S&" and len(pts) > 1:
                for (ex, ey), (fx, fy) in ((pts[0], pts[1]), (pts[-1], pts[-2])):
                    if abs(ex - fx) < 0.35 * abs(ey - fy):
                        a = st["serife"] * sc
                        polys.append(lg._huelle([(ex - a + dx, ey + dy) for dx, dy in kiel] +
                                                [(ex + a + dx, ey + dy) for dx, dy in kiel]))
        out.append((ch, polys))
    return out, breite


# ---------------------------------------------------------------------------------------------------------------
# Blender: Netze
# ---------------------------------------------------------------------------------------------------------------
def _objekt(name, verts, faces, mat=None, bevel=0.0, glatt=False):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if mat:
        ob.data.materials.append(mat)
    if bevel > 0:
        b = ob.modifiers.new("fase", "BEVEL")
        b.width = bevel
        b.segments = 2
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(35)
    if glatt:
        for p in me.polygons:
            p.use_smooth = True
    return ob


def _vereinigt(name, verts, faces, mat, bevel):
    """Alle Prismen zu EINEM Koerper vereinigen (Boolean, Selbstschnitt) und mit gleichmaessiger Fase versehen."""
    ob = _objekt(name, verts, faces, mat)
    me = bpy.data.meshes.new("dummy")
    me.from_pydata([(0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)], [], [[0, 2, 1], [0, 1, 3], [1, 2, 3], [0, 3, 2]])
    dummy = bpy.data.objects.new("dummy", me)
    bpy.context.scene.collection.objects.link(dummy)
    dummy.location = (500, 500, 500)
    mod = ob.modifiers.new("vereinen", "BOOLEAN")
    mod.operation, mod.solver, mod.operand_type, mod.object = "UNION", "EXACT", "OBJECT", dummy
    mod.use_self = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="vereinen")
    bpy.data.objects.remove(dummy)
    b = ob.modifiers.new("fase", "BEVEL")
    b.width, b.segments, b.limit_method, b.angle_limit = bevel, 3, "ANGLE", math.radians(30)
    return ob


def prisma(poly, y_front, y_back, schrumpf=1.0):
    """Eckpunkte und Flaechen eines geschlossenen Prismas aus Polygon (X, Z); Vorderseite bei y_front, Rueckseite y_back.
    schrumpf < 1 verkleinert die Vorderseite zur Mitte hin (Fase)."""
    n = len(poly)
    cx = sum(p[0] for p in poly) / n
    cz = sum(p[1] for p in poly) / n
    verts = [(x, y_back, z) for x, z in poly] + [(cx + (x - cx) * schrumpf, y_front, cz + (z - cz) * schrumpf) for x, z in poly]
    faces = [list(range(n)), list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    return verts, faces


def _vereinen(prismen):
    v, f = [], []
    for pv, pf in prismen:
        o = len(v)
        v += pv
        f += [[i + o for i in fc] for fc in pf]
    return v, f


# ---------------------------------------------------------------------------------------------------------------
# Materialien (prozedural)
# ---------------------------------------------------------------------------------------------------------------
def _mix(nt, fac, a, b):
    """Farbmischung: fac (Ausgang oder Zahl), a, b (Ausgang oder Farbe). Gibt Ausgang zurueck."""
    n = nt.nodes.new("ShaderNodeMix")
    n.data_type = "RGBA"
    for idx, v in ((0, fac), (6, a), (7, b)):
        if hasattr(v, "node"):
            nt.links.new(v, n.inputs[idx])
        else:
            n.inputs[idx].default_value = v
    return n.outputs[2]


def _ramp(nt, fac_out, stops):
    r = nt.nodes.new("ShaderNodeValToRGB")
    el = r.color_ramp.elements
    while len(el) < len(stops):
        el.new(1.0)
    for e, (p, c) in zip(el, stops):
        e.position = p
        e.color = c
    nt.links.new(fac_out, r.inputs[0])
    return r


def material(name, basis, metall, rauh, rost=None, rost_menge=0.5, kratzer=0.5, relief=0.25, russ=0.7, asche=0.0,
             patina=None, patina_menge=0.0, skala=3.0, glut=False, dellen=0.5, rost_metall=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    L = nt.links.new
    out, bsdf = N("ShaderNodeOutputMaterial"), N("ShaderNodeBsdfPrincipled")
    L(bsdf.outputs[0], out.inputs[0])
    tc = N("ShaderNodeTexCoord")
    mp = N("ShaderNodeMapping")
    L(tc.outputs["Object"], mp.inputs["Vector"])
    grob = N("ShaderNodeTexNoise")
    grob.inputs["Scale"].default_value = skala
    grob.inputs["Detail"].default_value = 7
    L(mp.outputs[0], grob.inputs["Vector"])
    fein = N("ShaderNodeTexNoise")
    fein.inputs["Scale"].default_value = 38
    fein.inputs["Detail"].default_value = 4
    L(mp.outputs[0], fein.inputs["Vector"])
    vo = N("ShaderNodeTexVoronoi")
    vo.inputs["Scale"].default_value = 9
    L(mp.outputs[0], vo.inputs["Vector"])
    # Kratzer: stark gestreckte Rauschen, zwei Richtungen
    ks = []
    for deg, seed in ((18, 3.0), (-52, 9.0)):
        k_map = N("ShaderNodeMapping")
        k_map.inputs["Rotation"].default_value = (0, 0, math.radians(deg))
        k_map.inputs["Scale"].default_value = (220, 5, 5)
        k_map.inputs["Location"].default_value = (seed, seed, seed)
        L(tc.outputs["Object"], k_map.inputs["Vector"])
        kn = N("ShaderNodeTexNoise")
        kn.inputs["Scale"].default_value = 1.0
        kn.inputs["Detail"].default_value = 1
        L(k_map.outputs[0], kn.inputs["Vector"])
        kr = _ramp(nt, kn.outputs["Fac"], [(0.60, (0, 0, 0, 1)), (0.66, (1, 1, 1, 1))])
        ks.append(kr.outputs[0])
    kmax = N("ShaderNodeMath")
    kmax.operation = "MAXIMUM"
    L(ks[0], kmax.inputs[0])
    L(ks[1], kmax.inputs[1])
    kratz = N("ShaderNodeMath")
    kratz.operation = "MULTIPLY"
    L(kmax.outputs[0], kratz.inputs[0])
    kratz.inputs[1].default_value = kratzer
    # Hoehe fuer das Relief
    h1 = N("ShaderNodeMath")
    h1.operation = "MULTIPLY_ADD"
    L(fein.outputs["Fac"], h1.inputs[0])
    h1.inputs[1].default_value = 0.5
    L(vo.outputs["Distance"], h1.inputs[2])
    h2 = N("ShaderNodeMath")
    h2.operation = "SUBTRACT"
    L(h1.outputs[0], h2.inputs[0])
    L(kratz.outputs[0], h2.inputs[1])
    bump = N("ShaderNodeBump")
    bump.inputs["Strength"].default_value = relief
    bump.inputs["Distance"].default_value = 0.02 + 0.02 * dellen
    L(h2.outputs[0], bump.inputs["Height"])
    L(bump.outputs[0], bsdf.inputs["Normal"])
    # Farbe: Basis -> Rost/Patina nach grobem Rauschen -> Kratzer hell -> Asche oben -> Russ in den Tiefen
    farbe = _mix(nt, 0.0, basis, basis)
    rost_mask = None
    if rost:
        rr = _ramp(nt, grob.outputs["Fac"], [(0.50 - 0.3 * rost_menge + 0.1, (0, 0, 0, 1)), (0.62 - 0.2 * rost_menge + 0.1, (1, 1, 1, 1))])
        rost_mask = rr.outputs[0]
        farbe = _mix(nt, rost_mask, farbe, rost)
    if patina:
        pr = _ramp(nt, fein.outputs["Fac"], [(0.55 - 0.3 * patina_menge, (0, 0, 0, 1)), (0.65, (1, 1, 1, 1))])
        pg = N("ShaderNodeMath")
        pg.operation = "MULTIPLY"
        L(pr.outputs[0], pg.inputs[0])
        gr = _ramp(nt, grob.outputs["Fac"], [(0.35, (0, 0, 0, 1)), (0.55, (1, 1, 1, 1))])
        L(gr.outputs[0], pg.inputs[1])
        farbe = _mix(nt, pg.outputs[0], farbe, patina)
    hell = (min(basis[0] * 2.4, 1), min(basis[1] * 2.4, 1), min(basis[2] * 2.4, 1), 1)
    farbe = _mix(nt, kratz.outputs[0], farbe, hell)
    if asche > 0:
        geo = N("ShaderNodeNewGeometry")
        dot = N("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        L(geo.outputs["Normal"], dot.inputs[0])
        dot.inputs[1].default_value = (0.0, 0.0, 1.0)
        ar = _ramp(nt, dot.outputs["Value"], [(0.15, (0, 0, 0, 1)), (0.7, (1, 1, 1, 1))])
        am = N("ShaderNodeMath")
        am.operation = "MULTIPLY"
        L(ar.outputs[0], am.inputs[0])
        L(fein.outputs["Fac"], am.inputs[1])
        am2 = N("ShaderNodeMath")
        am2.operation = "MULTIPLY"
        L(am.outputs[0], am2.inputs[0])
        am2.inputs[1].default_value = 2.0 * asche
        farbe = _mix(nt, am2.outputs[0], farbe, (0.46, 0.45, 0.47, 1))
    ao = N("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.22
    ao.samples = 8
    farbe = _mix(nt, ao.outputs["Color"] if False else ao.outputs["AO"], (0.008, 0.006, 0.006, 1), farbe) if russ > 0 else farbe
    L(farbe, bsdf.inputs["Base Color"])
    # Metall und Rauheit: Rost ist rauh und nichtmetallisch
    bsdf.inputs["Metallic"].default_value = metall
    rn = N("ShaderNodeMath")
    rn.operation = "MULTIPLY_ADD"
    L(fein.outputs["Fac"], rn.inputs[0])
    rn.inputs[1].default_value = 0.35
    rn.inputs[2].default_value = max(rauh - 0.12, 0.05)
    if rost_mask is not None:
        rm = N("ShaderNodeMix")
        rm.data_type = "FLOAT"
        L(rost_mask, rm.inputs[0])
        L(rn.outputs[0], rm.inputs[2])
        rm.inputs[3].default_value = 0.92
        L(rm.outputs[0], bsdf.inputs["Roughness"])
        mm = N("ShaderNodeMix")
        mm.data_type = "FLOAT"
        L(rost_mask, mm.inputs[0])
        mm.inputs[2].default_value = metall
        mm.inputs[3].default_value = rost_metall
        L(mm.outputs[0], bsdf.inputs["Metallic"])
    else:
        L(rn.outputs[0], bsdf.inputs["Roughness"])
    if glut:
        g = N("ShaderNodeTexNoise")
        g.inputs["Scale"].default_value = 14
        g.inputs["Detail"].default_value = 6
        L(mp.outputs[0], g.inputs["Vector"])
        gr = _ramp(nt, g.outputs["Fac"], [(0.30, (0.25, 0.02, 0.0, 1)), (0.50, (1.0, 0.28, 0.04, 1)),
                                           (0.72, (1.0, 0.62, 0.18, 1)), (0.9, (1.0, 0.9, 0.55, 1))])
        L(gr.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 5.0
    return m


def materialien():
    sil = material("silber", (0.80, 0.86, 0.97, 1), 1.0, 0.30, kratzer=0.25, relief=0.03, russ=0.0, dellen=0.0, skala=5)
    glut = material("glut", (0.05, 0.02, 0.01, 1), 0.6, 0.5, kratzer=0.2, relief=0.2, russ=0.0, glut=True)
    eisen = material("eisen", (0.035, 0.037, 0.045, 1), 1.0, 0.52, rost=(0.17, 0.06, 0.03, 1), rost_menge=0.3,
                     kratzer=0.7, relief=0.45, russ=0.9, asche=0.5, skala=2.2, dellen=1.0, rost_metall=0.1)
    bronze = material("bronze", (0.20, 0.11, 0.05, 1), 1.0, 0.45, patina=(0.06, 0.24, 0.20, 1), patina_menge=0.75,
                      kratzer=0.6, relief=0.25, russ=0.9, asche=0.15, skala=2.6, dellen=0.4)
    stein = material("stein", (0.055, 0.058, 0.075, 1), 0.0, 0.88, rost=(0.025, 0.025, 0.032, 1), rost_menge=0.5,
                     kratzer=0.4, relief=0.7, russ=0.8, asche=0.9, skala=3.4, dellen=1.0)
    eisen_d = material("eisen_dunkel", (0.02, 0.02, 0.026, 1), 1.0, 0.6, rost=(0.10, 0.04, 0.02, 1), rost_menge=0.3,
                       kratzer=0.5, relief=0.3, russ=1.0, skala=3, dellen=0.6)
    return dict(silber=sil, glut=glut, eisen=eisen, bronze=bronze, stein=stein, eisen_dunkel=eisen_d)


def material_glatt(name, farbe, metall, rauh, lack=0.0, lack_rauh=0.05, spiegel=0.5):
    """Glattes Material ohne Rost, Kratzer und Rauschen: polierte Metalle, Emaille, Lack (Fassung "edel")."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = farbe
    b.inputs["Metallic"].default_value = metall
    b.inputs["Roughness"].default_value = rauh
    b.inputs["Specular IOR Level"].default_value = spiegel
    if lack > 0:
        b.inputs["Coat Weight"].default_value = lack
        b.inputs["Coat Roughness"].default_value = lack_rauh
    return m


def _normale_kippen(m, kz, kx):
    """Kippt die Normale mit der Hoehe (kz) und der Breite (kx): flache Buchstabenflaechen spiegeln dann einen Verlauf der Welt
    statt einer einzigen Farbe (der Fotograf wuerde eine leicht gewoelbte Flaeche sehen)."""
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sp = nt.nodes.new("ShaderNodeSeparateXYZ")
    cb = nt.nodes.new("ShaderNodeCombineXYZ")
    ad = nt.nodes.new("ShaderNodeVectorMath")
    ad.operation = "ADD"
    nm = nt.nodes.new("ShaderNodeVectorMath")
    nm.operation = "NORMALIZE"
    mx = nt.nodes.new("ShaderNodeMath")
    mx.operation = "MULTIPLY"
    mx.inputs[1].default_value = kx
    mz = nt.nodes.new("ShaderNodeMath")
    mz.operation = "MULTIPLY"
    mz.inputs[1].default_value = kz
    nt.links.new(geo.outputs["Position"], sp.inputs[0])
    nt.links.new(sp.outputs["X"], mx.inputs[0])
    kl = nt.nodes.new("ShaderNodeMath")   # nach unten begrenzt: sonst spiegelt die untere Haelfte das Kantenlicht und brennt aus
    kl.operation = "MAXIMUM"
    kl.inputs[1].default_value = -0.12
    nt.links.new(sp.outputs["Z"], kl.inputs[0])
    nt.links.new(kl.outputs[0], mz.inputs[0])
    nt.links.new(mx.outputs[0], cb.inputs["X"])
    nt.links.new(mz.outputs[0], cb.inputs["Z"])
    nt.links.new(geo.outputs["Normal"], ad.inputs[0])
    nt.links.new(cb.outputs[0], ad.inputs[1])
    nt.links.new(ad.outputs[0], nm.inputs[0])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    nt.links.new(nm.outputs[0], b.inputs["Coat Normal"])


def materialien_edel(blau_flaeche=False, metall="gold"):
    """Gold, tiefes Rot (Emaille) und Nachtblau; Schluessel wie in materialien(), dazu "gold"."""
    if blau_flaeche == "ruhig":   # Fassung "edel_blau3": ruhiges Gold fuer Rand und Linie, stark glaenzendes Gold nur auf der Schrift
        gold = material_glatt("gold", (1.0, 0.72, 0.26, 1), 1.0, 0.14)
        gold_s = material_glatt("gold_schrift", (1.0, 0.70, 0.22, 1), 1.0, 0.035, lack=0.5, lack_rauh=0.02, spiegel=1.0)
        _normale_kippen(gold_s, 0.55, 0.03)
    elif blau_flaeche == "heller":   # Fassung "edel_blau2": glaenzenderes Gold (geringere Rauheit, Klarlack fuer Glanzlichter)
        gold = material_glatt("gold_glanz", (1.0, 0.70, 0.22, 1), 1.0, 0.06, lack=0.35, lack_rauh=0.03, spiegel=0.9)
    else:
        gold = material_glatt("gold", (1.0, 0.72, 0.26, 1), 1.0, 0.14)
    if blau_flaeche != "ruhig":
        gold_s = gold
    if metall == "silber":   # Runde 9p: polierte Silberschrift, kuehler Glanz (Basisfarbe leicht bläulich), gleicher Lack und gleiche Kippung wie das Gold der Schrift
        gold_s = material_glatt("silber_schrift", (0.90, 0.93, 1.0, 1), 1.0, 0.04, lack=0.5, lack_rauh=0.02, spiegel=1.0)
        _normale_kippen(gold_s, 0.55, 0.03)
        gold = material_glatt("silber", (0.88, 0.91, 0.97, 1), 1.0, 0.14)
    rot = material_glatt("emaille_rot", (0.10, 0.002, 0.008, 1), 0.0, 0.30, lack=0.18, lack_rauh=0.05, spiegel=0.12)
    blau = material_glatt("nachtblau", (0.003, 0.008, 0.050, 1), 0.0, 0.30, lack=0.18, lack_rauh=0.05, spiegel=0.12)
    if blau_flaeche:   # Fassung "edel_blau": satt blaue Flaeche, rote Akzente (Rahmen, Medaillons)
        blau = material_glatt("nachtblau", (0.002, 0.008, 0.066, 1) if blau_flaeche in ("heller", "ruhig") else (0.001, 0.004, 0.038, 1),
                              0.0, 0.30, lack=0.18, lack_rauh=0.05, spiegel=0.12)
        rot = material_glatt("akzent_rot", (0.24, 0.004, 0.014, 1), 0.0, 0.30, lack=0.18, lack_rauh=0.05, spiegel=0.12)
        return dict(silber=gold_s, gold=gold, glut=gold_s, eisen=rot, bronze=blau, stein=blau, eisen_dunkel=rot)
    return dict(silber=gold, gold=gold, glut=gold, eisen=blau, bronze=rot, stein=rot, eisen_dunkel=blau)


# ---------------------------------------------------------------------------------------------------------------
# Zierwerk
# ---------------------------------------------------------------------------------------------------------------
def kegel(pos, rich, r, h, mat, ecken=4):
    """Dorn/Krabbe: Kegel, Spitze zeigt in Richtung rich (Vektor)."""
    bpy.ops.mesh.primitive_cone_add(vertices=ecken, radius1=r, radius2=0.0, depth=h, location=(0, 0, 0))
    ob = bpy.context.active_object
    ob.data.materials.append(mat)
    d = Vector(rich).normalized()
    q = d.to_track_quat("Z", "Y")
    ob.rotation_euler = q.to_euler()
    ob.location = Vector(pos) + d * (h / 2)
    return ob


def niete(pos, r, mat):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r, location=pos)
    ob = bpy.context.active_object
    ob.scale = (1, 0.7, 1)
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


def ring(pos, R, r, mat, rot=(math.pi / 2, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=24, minor_segments=8,
                                     location=pos, rotation=rot)
    ob = bpy.context.active_object
    ob.data.materials.append(mat)
    return ob


def kreuzblume(pos, groesse, mat):
    """Kreuzblume: Mittelstein mit vier Blattspitzen und Spitzhelm."""
    x, y, z = pos
    s = groesse
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.5 * s, location=(x, y, z))
    kern = bpy.context.active_object
    kern.data.materials.append(mat)
    for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        kegel((x + dx * 0.4 * s, y, z + dz * 0.4 * s), (dx, 0, dz), 0.26 * s, 0.9 * s, mat)
    kegel((x, y, z + 0.4 * s), (0, 0, 1), 0.22 * s, 0.9 * s, mat)


def kleeblatt(pos, R, mat, y=0.0):
    """Dreipass aus drei Ringen und einem Mittelring (Maßwerk)."""
    x, _, z = pos
    for k in range(3):
        a = math.radians(90 + 120 * k)
        ring((x + math.cos(a) * R * 0.62, y, z + math.sin(a) * R * 0.62), R * 0.42, R * 0.07, mat)
    ring((x, y, z), R, R * 0.06, mat)


def umfang(poly, abstand):
    """Punkte (x, z) in gleichen Abstaenden auf dem Umfang eines Polygons."""
    pts, rest = [], 0.0
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        l = math.hypot(b[0] - a[0], b[1] - a[1])
        t = rest
        while t < l:
            pts.append((a[0] + (b[0] - a[0]) * t / l, a[1] + (b[1] - a[1]) * t / l))
            t += abstand
        rest = t - l
    return pts


def skaliert(poly, sx, sz, cx=0.0, cz=0.0):
    return [(cx + (x - cx) * sx, cz + (z - cz) * sz) for x, z in poly]


# ---------------------------------------------------------------------------------------------------------------
# Traeger
# ---------------------------------------------------------------------------------------------------------------
def traeger_eisen(w2, h2, mat, mat_d, vz):
    """Eisentafel mit Spitzgiebel und Eckdornen. Rueckgabe: (Umriss, Hoehe ueber der Mitte, Innenflaeche)."""
    ch = 0.34
    pk = 0.85
    gb = min(w2 * 0.30, 1.3)
    umriss = [(-w2 + ch, -h2), (w2 - ch, -h2), (w2, -h2 + ch), (w2, h2 - ch), (w2 - ch, h2), (gb, h2), (0, h2 + pk), (-gb, h2),
              (-w2 + ch, h2), (-w2, h2 - ch), (-w2, -h2 + ch)]
    innen = skaliert(umriss, (w2 - 0.30) / w2, (h2 - 0.30) / h2)
    v, f = prisma(umriss, 0.0, 0.20, 1.0)
    _objekt("tafel", v, f, mat_d, bevel=0.035)
    v, f = prisma(innen, -0.05, 0.05, 1.0)
    _objekt("feld", v, f, mat, bevel=0.025)
    mitte = skaliert(umriss, (w2 - 0.15) / w2, (h2 - 0.15) / h2)
    for (x, z) in umfang(mitte, 0.62 if vz > 0.5 else 1.1):
        niete((x, -0.01, z), 0.055, mat_d)
    if vz > 0.5:
        for (x, z), d in (((-w2, -h2 + ch), (-1, 0, -1)), ((w2, -h2 + ch), (1, 0, -1)), ((-w2, h2 - ch), (-1, 0, 1)),
                          ((w2, h2 - ch), (1, 0, 1))):
            kegel((x, 0.05, z), d, 0.13, 0.55, mat_d)
        kreuzblume((0, 0.05, h2 + pk + 0.22), 0.30, mat_d)
        kegel((-gb * 0.55, 0.05, h2 + pk * 0.45), (-0.5, 0, 1), 0.08, 0.35, mat_d)
        kegel((gb * 0.55, 0.05, h2 + pk * 0.45), (0.5, 0, 1), 0.08, 0.35, mat_d)
    return umriss, h2 + pk


def traeger_band(w2, h2, mat, mat_d, vz, mat_g=None):
    """Wappenband: Banner mit Schwalbenschwanz-Enden und leicht gespitzter Oberkante, Rosetten an den Enden.
    Mit mat_g (Gold, Fassung "edel"): Goldkanten an Rahmen und Innenlinie, Medaillons ohne Dornen, wenige Nieten."""
    if mat_g is not None:
        return _traeger_band_edel(w2, h2, mat, mat_d, vz, mat_g)
    e = 0.75
    sp = 0.30
    umriss = [(-w2 - e, -h2), (-w2 - e * 0.35, 0.0), (-w2 - e, h2), (-w2 * 0.5, h2 + sp * 0.4), (0, h2 + sp), (w2 * 0.5, h2 + sp * 0.4),
              (w2 + e, h2), (w2 + e * 0.35, 0.0), (w2 + e, -h2), (w2 * 0.5, -h2 - sp * 0.4), (0, -h2 - sp), (-w2 * 0.5, -h2 - sp * 0.4)]
    v, f = prisma(umriss, 0.0, 0.16, 1.0)
    _objekt("band", v, f, mat, bevel=0.03)
    kx, kz = (w2 + e * 0.25) / (w2 + e), (h2 - 0.20) / (h2 + sp)
    rahmen = skaliert(umriss, kx, kz)
    v, f = prisma(rahmen, -0.045, 0.05, 1.0)
    _objekt("feld", v, f, mat_d, bevel=0.02)
    innen = skaliert(umriss, kx * 0.985 - 0.012, kz * 0.9 - 0.02)
    v, f = prisma(innen, -0.07, 0.05, 1.0)
    _objekt("feld2", v, f, mat, bevel=0.02)
    if vz > 0.5:
        for sgn in (-1, 1):
            x = sgn * (w2 + e * 0.55)
            ring((x, -0.06, 0.0), 0.34, 0.05, mat_d)
            ring((x, -0.06, 0.0), 0.20, 0.04, mat_d)
            niete((x, -0.09, 0.0), 0.09, mat_d)
            for k in range(8):
                a = math.radians(45 * k)
                kegel((x + math.cos(a) * 0.34, -0.06, math.sin(a) * 0.34), (math.cos(a), 0, math.sin(a)), 0.06, 0.20, mat_d)
        for (x, z) in umfang(rahmen, 0.9):
            niete((x, -0.075, z), 0.04, mat_d)
        kleeblatt((0, 0, h2 + sp * 0.55), 0.20, mat_d, y=-0.08)
    return umriss, h2 + sp


def _traeger_band_edel(w2, h2, mat, mat_d, vz, mat_g):
    """Edle Fassung des Bandes: rote Emaille-Flaeche (mat), nachtblauer Rahmen (mat_d), Goldkanten (mat_g)."""
    e = 0.75
    sp = 0.30
    umriss = [(-w2 - e, -h2), (-w2 - e * 0.35, 0.0), (-w2 - e, h2), (-w2 * 0.5, h2 + sp * 0.4), (0, h2 + sp), (w2 * 0.5, h2 + sp * 0.4),
              (w2 + e, h2), (w2 + e * 0.35, 0.0), (w2 + e, -h2), (w2 * 0.5, -h2 - sp * 0.4), (0, -h2 - sp), (-w2 * 0.5, -h2 - sp * 0.4)]
    # Aussenkante: schmaler Goldrand ueber dem roten Band
    v, f = prisma(umriss, 0.0, 0.16, 1.0)
    _objekt("band", v, f, mat_g, bevel=0.03)
    v, f = prisma(skaliert(umriss, 0.992, 0.985), -0.012, 0.15, 1.0)
    _objekt("band_rot", v, f, mat, bevel=0.02)
    kx, kz = (w2 + e * 0.25) / (w2 + e), (h2 - 0.20) / (h2 + sp)
    rahmen = skaliert(umriss, kx, kz)
    v, f = prisma(skaliert(rahmen, 1.004, 1.012), -0.040, 0.05, 1.0)
    _objekt("gold_aussen", v, f, mat_g, bevel=0.006)
    v, f = prisma(rahmen, -0.045, 0.05, 1.0)
    _objekt("feld", v, f, mat_d, bevel=0.02)
    innen = skaliert(umriss, kx * 0.985 - 0.012, kz * 0.9 - 0.02)
    v, f = prisma(skaliert(innen, 1.006, 1.016), -0.060, 0.05, 1.0)
    _objekt("gold_innen", v, f, mat_g, bevel=0.006)
    v, f = prisma(innen, -0.07, 0.05, 1.0)
    _objekt("feld2", v, f, mat, bevel=0.02)
    if vz > 0.5:
        for sgn in (-1, 1):
            x = sgn * (w2 + e * 0.55)
            ring((x, -0.06, 0.0), 0.34, 0.05, mat_d)
            ring((x, -0.06, 0.0), 0.20, 0.04, mat_g)
            niete((x, -0.09, 0.0), 0.09, mat_g)
        for (x, z) in umfang(rahmen, 1.8):
            niete((x, -0.075, z), 0.04, mat_g)
        kleeblatt((0, 0, h2 + sp * 0.55), 0.20, mat_d, y=-0.08)
    return umriss, h2 + sp


def traeger_stein(w2, h2, mat, mat_d, vz):
    """Steinplatte mit Spitzbogen-Giebel, Krabben, Kreuzblume und Dreipass-Maßwerk."""
    pk = min(w2 * 0.55, 1.8)
    umriss = [(-w2, -h2), (w2, -h2), (w2, h2), (0, h2 + pk), (-w2, h2)]
    v, f = prisma(umriss, 0.0, 0.30, 1.0)
    _objekt("platte", v, f, mat, bevel=0.05)
    innen = skaliert(umriss, (w2 - 0.28) / w2, (h2 - 0.25) / h2, 0, 0.0)
    innen = [(x, z + (0.0)) for x, z in innen]
    v, f = prisma(innen, -0.06, 0.10, 1.0)
    _objekt("feld", v, f, mat_d, bevel=0.03)
    kern = skaliert(innen, 0.965, 0.93)
    v, f = prisma(kern, -0.09, 0.10, 1.0)
    _objekt("feld2", v, f, mat, bevel=0.03)
    if vz > 0.5:
        for a, b in ((umriss[2], umriss[3]), (umriss[3], umriss[4])):
            dx, dz = b[0] - a[0], b[1] - a[1]
            l = math.hypot(dx, dz)
            nx, nz = -dz / l, dx / l
            if nz < 0:
                nx, nz = -nx, -nz
            k = 0.45
            while k < l - 0.2:
                px, pz = a[0] + dx * k / l, a[1] + dz * k / l
                kegel((px, 0.05, pz), (nx + 0.1 * (dx / l), 0, nz + 0.1 * (dz / l)), 0.10, 0.34, mat_d)
                k += 0.55
        kreuzblume((0, 0.1, h2 + pk + 0.15), 0.30, mat_d)
        kleeblatt((0, 0, h2 + pk * 0.30), 0.32, mat_d, y=-0.1)
        for sgn in (-1, 1):
            kegel((sgn * w2, 0.1, h2 - 0.1), (0, 0, 1), 0.13, 0.7, mat_d, ecken=4)
        for (x, z) in ((-w2 + 0.14, -h2 + 0.14), (w2 - 0.14, -h2 + 0.14)):
            niete((x, -0.07, z), 0.05, mat_d)
    return umriss, h2 + pk


TRAEGER = dict(eisen=traeger_eisen, band=traeger_band, stein=traeger_stein)


# ---------------------------------------------------------------------------------------------------------------
# Szene und Aufnahme
# ---------------------------------------------------------------------------------------------------------------
def szene_aufbauen(entwurf, text, verzierung, nur_schrift=False, metall="gold"):
    e = ENTWUERFE[entwurf]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    edel = e.get("material") in ("edel", "edel_blau", "edel_blau2", "edel_blau3")   # Gold, Emaille-Rot, Nachtblau statt Rost und Patina
    mats = materialien_edel({"edel_blau": True, "edel_blau2": "heller", "edel_blau3": "ruhig"}.get(e.get("material"), False), metall) if edel else materialien()
    grob = 1.0 if verzierung > 0.5 else 1.22
    st = dict(e)
    text = e.get("text", text)  # Fraktur: gemischte Schreibung ist fest
    glyphen, breite = buchstaben(text, st, grob)
    w2 = breite / 2 + e["rand"]
    h2 = 0.5 + 0.15 + 0.30
    traeger = TRAEGER[e["traeger"]]
    mt = {"eisen": mats["eisen"], "band": mats["bronze"], "stein": mats["stein"]}[e["traeger"]]
    mt_d = {"eisen": mats["eisen_dunkel"], "band": mats["eisen_dunkel"], "stein": mats["eisen_dunkel"]}[e["traeger"]]
    if nur_schrift:                                  # Runde 9o: nur der Schriftzug, kein Traeger (Schild)
        hoch = h2 * 0.6
    elif edel and e["traeger"] == "band":
        umriss, hoch = traeger(w2, h2, mt, mt_d, 0.0 if e.get("schlicht") else verzierung, mats["gold"])
    else:
        umriss, hoch = traeger(w2, h2, mt, mt_d, verzierung)
    y_buch = {"eisen": -0.05, "band": -0.07, "stein": -0.09}[e["traeger"]]
    tiefe = e["tiefe"] * (1.0 if verzierung > 0.5 else 1.5)
    prisma_s, prisma_g = [], []
    for ch, polys in glyphen:
        for p in polys:
            pp = [(x - breite / 2, 0.5 - y) for x, y in p]
            ruck = 0.0 if e.get("vereint") else 0.0004 * len(prisma_s)
            (prisma_g if ch in e["akzent"] else prisma_s).append(prisma(pp, y_buch - tiefe - ruck, y_buch + 0.02, e.get("schrumpf", 0.72)))
    v, f = _vereinen(prisma_s)
    if e.get("vereint"):
        _vereinigt("schrift", v, f, mats["silber"], e["fase"])
    else:
        _objekt("schrift", v, f, mats["silber"], bevel=0.008)
    if prisma_g:
        v, f = _vereinen(prisma_g)
        _objekt("und", v, f, mats["glut"], bevel=0.008)
    # Licht: kuehles Hauptlicht links oben, rotes Randlicht (Mond) rechts, schwacher Himmel
    welt = bpy.data.worlds.new("welt")
    sc.world = welt
    welt.use_nodes = True
    bg = welt.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.10, 0.07, 0.10, 1)
    bg.inputs[1].default_value = 0.8
    if edel:   # poliertes Gold braucht helle Umgebung zum Spiegeln, sonst wird es braun
        bg.inputs[0].default_value = (0.62, 0.50, 0.42, 1)
        bg.inputs[1].default_value = 1.3
        if e.get("material") in ("edel_blau2", "edel_blau3"):   # Hoehenverlauf in der Welt: Gold spiegelt hell oben, dunkel unten (deutlichere Glanzlichter)
            nt = welt.node_tree
            tc = nt.nodes.new("ShaderNodeTexCoord")
            sp = nt.nodes.new("ShaderNodeSeparateXYZ")
            rp = nt.nodes.new("ShaderNodeValToRGB")
            nt.links.new(tc.outputs["Object"], sp.inputs[0])
            nt.links.new(sp.outputs["Z"], rp.inputs[0])
            rp.color_ramp.elements[0].position = -0.5
            kuehl = metall == "silber"   # Silber spiegelt einen kuehlen Himmel (blaulich hell oben, dunkles Blaugrau unten)
            rp.color_ramp.elements[0].color = (0.20, 0.23, 0.32, 1) if kuehl else (0.48, 0.34, 0.22, 1)
            rp.color_ramp.elements[1].position = 0.4
            rp.color_ramp.elements[1].color = (1.15, 1.22, 1.40, 1) if kuehl else (1.3, 1.05, 0.78, 1)
            nt.links.new(rp.outputs["Color"], bg.inputs[0])
            bg.inputs[1].default_value = 1.5

    def flaeche(name, loc, farbe, leistung, groesse):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy, ld.color, ld.size = leistung, farbe, groesse
        ob = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(ob)
        ob.location = loc
        d = Vector((0, 0, 0)) - Vector(loc)
        ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    flaeche("haupt", (-4.5, -7.0, 5.5), (0.82, 0.90, 1.0), 900, 4.0)
    flaeche("rand", (8.0, -2.0, 3.0), (1.0, 0.22, 0.12), 800, 3.0)
    flaeche("kante", (3.0, -6.0, -3.5), (1.0, 0.45, 0.3), 260, 3.0)
    flaeche("fuell", (-8.0, -3.0, -2.0), (0.5, 0.6, 1.0), 120, 6.0)
    # Kamera (parallel, leicht von links oben)
    breit = 2 * (w2 + 1.0)
    hoeh = 2 * (hoch + 0.6)
    cd = bpy.data.cameras.new("kamera")
    cd.type = "ORTHO"
    cd.ortho_scale = max(breit, hoeh * 1.0)
    cam = bpy.data.objects.new("kamera", cd)
    sc.collection.objects.link(cam)
    az, el, dist = math.radians(-9), math.radians(7), 30.0
    if e.get("gerade"):   # Kamera genau von vorn (kein Seitenwinkel): Waagerechte bleiben waagerecht, Kontur bleibt spiegelsymmetrisch
        az = 0.0
    cam.location = (dist * math.sin(az) * math.cos(el), -dist * math.cos(az) * math.cos(el), dist * math.sin(el))
    cam.rotation_euler = (Vector((0, 0, h2 * 0.0)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    return sc, breit, hoeh


def rendern(entwurf, text, verzierung, breite_px, pfad, samples=64, nur_schrift=False, metall="gold"):
    sc, breit, hoeh = szene_aufbauen(entwurf, text, verzierung, nur_schrift, metall)
    sc.render.resolution_x = breite_px
    sc.render.resolution_y = int(breite_px * hoeh / breit) + 8
    sc.cycles.samples = samples
    sc.render.filepath = pfad
    bpy.ops.render.render(write_still=True)


def _zuschneiden(arr, rand=6):
    a = arr[..., 3] > 4
    ys, xs = np.where(a)
    y0, y1, x0, x1 = max(ys.min() - rand, 0), min(ys.max() + rand + 1, arr.shape[0]), max(xs.min() - rand, 0), min(xs.max() + rand + 1, arr.shape[1])
    return arr[y0:y1, x0:x1]


def cache_ordner():
    return os.environ.get("SCHILD_CACHE") or os.path.join(os.path.abspath(os.path.join(HERE, "..", "..")), "design", "proben", "steam", "logo-2", "cache")


def schild_gross(entwurf, text, verzierung, breite_px, cache=None, samples=64, nur_schrift=False, metall="gold"):
    """Das gerenderte, zugeschnittene Schild (h, w, 4), mit Zwischenspeicher."""
    import bildhilfe as bh
    cache = cache or cache_ordner()
    os.makedirs(cache, exist_ok=True)
    name = "%s_%s_%d_%d.png" % (entwurf, "".join(c if c.isalnum() else "-" for c in text), int(verzierung * 100), breite_px)
    if nur_schrift:
        name = "schrift_" + name
    if metall != "gold":
        name = metall + "_" + name
    pfad = os.path.join(cache, name)
    if not os.path.exists(pfad):
        rendern(entwurf, text, verzierung, breite_px, pfad + ".roh.png", samples, nur_schrift, metall)
        bh.save_png(_zuschneiden(bh.load_png(pfad + ".roh.png")), pfad)
        os.remove(pfad + ".roh.png")
    return bh.load_png(pfad)


def schrift_halo(rgba, sigma, staerke=0.9):
    """Dunkler Schatten/Halo hinter dem Schriftzug (keine neue Flaeche, keine Verzierung): weich aufgeweitete Deckkraft, leicht nach unten versetzt.
    Das Bild bekommt dafuer ringsum Rand (3 sigma), die Mitte bleibt gleich."""
    import bildhilfe as bh
    pad = int(math.ceil(3 * sigma)) + 2
    h, w = rgba.shape[:2]
    g = np.zeros((h + 2 * pad, w + 2 * pad, 4), np.float32)
    g[pad:pad + h, pad:pad + w] = rgba
    a = g[..., 3:4] / 255.0
    halo = bh.gaussian_blur(np.roll(a, max(int(round(sigma * 0.5)), 1), axis=0), sigma)
    halo = np.clip(halo * 2.6, 0, 1) * staerke
    dunkel = np.array((8, 6, 12), np.float32)
    ah = a + halo * (1 - a)                                          # Deckkraft insgesamt
    farbe = (g[..., :3] * a + dunkel * halo * (1 - a)) / np.maximum(ah, 1e-4)
    out = np.concatenate([farbe, ah * 255.0], axis=2)
    return np.clip(out, 0, 255)


def logo_rgba(width_px, entwurf="A", text="SILVER & ASH", verzierung=None, cache=None, nur_schrift=False, metall="gold"):
    """Schild in der Breite width_px; unter 700 px die vereinfachte Fassung. Gerade Deckkraft, 0..255.
    nur_schrift: nur der Schriftzug (gleiche Buchstabengroesse wie im Schild der Breite width_px) mit dunklem Halo, freigestellt."""
    import bildhilfe as bh
    if verzierung is None:
        verzierung = 1.0 if width_px >= 700 else 0.3
    if nur_schrift:
        e = ENTWUERFE[entwurf]
        glyphen, tb = buchstaben(e.get("text", text), dict(e), 1.0 if verzierung > 0.5 else 1.22)
        tx = int(round(width_px * tb / (tb + 2 * e["rand"] + 1.5)))      # Textbreite im Schild: Breite + 2 * Rand + Schwalbenschwanz-Enden
        gross = schild_gross(entwurf, text, verzierung, 1800, cache, nur_schrift=True, metall=metall)
        h, w = gross.shape[:2]
        ho = max(int(round(tx * h / w)), 1)
        prem = np.concatenate([gross[..., :3] * gross[..., 3:4] / 255.0, gross[..., 3:4]], axis=2)
        kl = bh.resize(prem, tx, ho)
        a = kl[..., 3:4]
        out = np.zeros_like(kl)
        out[..., :3] = np.where(a > 1e-3, kl[..., :3] / np.maximum(a / 255.0, 1e-3), 0)
        out[..., 3:4] = a
        return schrift_halo(np.clip(out, 0, 255), max(tx * 0.006, 1.2))
    gross = schild_gross(entwurf, text, verzierung, 1800 if verzierung > 0.5 else 1100, cache)
    h, w = gross.shape[:2]
    ho = max(int(round(width_px * h / w)), 1)
    prem = np.concatenate([gross[..., :3] * gross[..., 3:4] / 255.0, gross[..., 3:4]], axis=2)
    kl = bh.resize(prem, width_px, ho)
    a = kl[..., 3:4]
    out = np.zeros_like(kl)
    out[..., :3] = np.where(a > 1e-3, kl[..., :3] / np.maximum(a / 255.0, 1e-3), 0)
    out[..., 3:4] = a
    return np.clip(out, 0, 255)


def _hauptprogramm(argv):
    import bildhilfe as bh
    ordner = os.path.abspath(argv[0])
    wahl = [a for a in argv[1:] if a in ENTWUERFE] or sorted(ENTWUERFE)
    text, breite, vz, cache = "SILVER & ASH", 1800, 1.0, None
    for k, v in (("--text", None), ("--breite", int), ("--verzierung", float), ("--cache", None)):
        if k in argv:
            val = argv[argv.index(k) + 1]
            if k == "--text":
                text = val
            elif k == "--breite":
                breite = int(val)
            elif k == "--verzierung":
                vz = float(val)
            else:
                cache = val
    for s in wahl:
        im = schild_gross(s, text, vz, breite, cache or os.path.join(ordner, "cache"))
        bh.save_png(im, os.path.join(ordner, "schild-%s.png" % s.lower()))
        for name, bgc in (("dunkel", (14, 12, 20)), ("rot", (150, 36, 30))):
            g = np.zeros((im.shape[0] + 80, im.shape[1] + 80, 3), np.float32) + np.array(bgc, np.float32)
            bh.save_png(bh.paste(g, im, 40, 40), os.path.join(ordner, "schild-%s-%s.png" % (s.lower(), name)))
        print("OK", s)


if __name__ == "__main__":
    _hauptprogramm(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:])
