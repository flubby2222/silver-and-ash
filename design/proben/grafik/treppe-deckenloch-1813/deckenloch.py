"""Probe zu Issue #1813: die Wendeltreppe faehrt durch ein gemauertes Loch in der Decke von Gorms Halle.

Erzeugt (nur in diesen Ordner, nichts in assets/):
  modelle/deckenloch.glb            Ring aus Keilsteinen und Schacht bis 9,6 m, ein geschlossener Koerper (neu)
  modelle/stairs_spiral_d.glb       die Treppe aus dem Spiel, ohne Kapitell und oberen Wulst, mit sieben Stufen mehr und Handlauf bis in die Muendung
  modelle/gewoelbe_loch_<a|b>_<n>.glb  die angeschnittenen Gewoelbeviertel (ein Achteck herausgeschnitten, das der Ring verdeckt; die Schnitte sind geschlossen)
  a.fittings, b.fittings            great-hall.fittings mit Loch: A ueber der heutigen Stelle, B unter dem Schlussstein
Koordinaten sind die der Vorlage great-hall.txt (Meter ab der Ecke); die heutige Treppenstelle ist die des Foto-Levels
(Seed 1, Halle gedreht), in Vorlagen-Koordinaten (15, 17).

Aufruf: python tools/blender-start.py design/proben/grafik/treppe-deckenloch-1813/deckenloch.py
"""
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HIER, "..", "..", "..", ".."))
TOOLS = os.path.join(ROOT, "tools", "models")
sys.path.insert(0, TOOLS)
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import V, G, Part, save_image, export_material, export_glb  # noqa: E402

OUT = os.path.join(HIER, "modelle")
PLAN = os.path.join(ROOT, "assets", "rooms", "boss", "great-hall.fittings")

LOECHER = {"a": (15.0, 17.0), "b": (16.0, 12.0)}
SEITEN = 16
R_INNEN, R_AUSSEN = 1.40, 1.92          # lichte Weite 2,80 m (die Stufen reichen bis 1,06 m), Ring 0,52 m breit
R_SCHNITT, ECKEN = 1.66, 8              # hier endet das Gewoelbe: ein Achteck, ganz im Ring versteckt (weniger Splitter)
UNTEN, SCHEITEL, OBEN = 5.32, 9.40, 9.60  # Unterkante des Rings, Deckel im Schacht, Aussenkante
Y_GEWOELBE = 4.25


def stein():
    import json
    with open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8") as f:
        data = json.load(f)
    return np.array(next(r["farben"] for r in data["grund"] if r["name"] == "Stein"), float)


# --- Textur des Rings und des Schachts: 128 x 128, nur Stufen der Reihe Stein ------------------------------------------------

W, H = 128, 128                          # rund 64 px je Meter am Ring (Regel 36 a: 56 bis 72)
BLOCK = 40                               # zwei Keilsteine nebeneinander (0..39, 40..79), hell wie die Rippen
KH = 84                                  # 1,3 m sichtbarer Weg ueber das Profil des Rings
SCHACHT = (80, 112)                      # Schachtmauer, ein Feld je Ringteil, oben dunkel
SCHWARZ = (112, 128)
# Hoehe im Schacht -> Zeile: der untere Meter hat volle Dichte, darueber ist es ohnehin finster
ZEILEN = ((6.0, 0), (6.7, 45), (7.7, 100), (SCHEITEL, 128))


def textur():
    """Zeile 0 unten. Keilstein: v = Weg ueber das Profil von aussen oben (0) ueber die Unterkante nach innen oben (KH)."""
    rng = np.random.RandomState(1813)
    stufen = np.zeros((H, W), int)
    for feld, grund in ((0, 10), (BLOCK, 9)):
        b = stufen[:, feld:feld + BLOCK]
        b[:] = grund
        for _ in range(14):                                                    # ruhige Flecken, keine Koernung
            y, x = rng.randint(0, KH - 8), rng.randint(3, BLOCK - 14)
            b[y:y + rng.randint(3, 7), x:x + rng.randint(5, 11)] = grund + rng.choice((-1, 1))
        b[:, :1] = 3                                                           # Fuge links (die rechte ist die des Nachbarn)
        b[:, 1:3] = grund + 2                                                  # Lichtkante an der Fuge
        b[:, -1:] = grund - 3
    for lo, hi, wert in ((0.00, 0.07, -5), (0.07, 0.20, -2), (0.36, 0.40, 3), (0.40, 0.56, 1), (0.56, 0.60, 3),
                         (0.60, 0.68, -4), (0.68, 0.84, -6), (0.84, 1.00, -8)):   # innen: ins Dunkle
        y0, y1 = int(lo * KH), int(hi * KH)
        stufen[y0:y1, :SCHACHT[0]] = np.clip(stufen[y0:y1, :SCHACHT[0]] + wert, 2, 14)
    # Schacht: Steinlagen 0,25 m, nach oben dunkler
    for y in range(H):
        hoehe = float(np.interp(y + 0.5, [z for _, z in ZEILEN], [h for h, _ in ZEILEN])) - 6.0
        grund = max(0.0, 3.0 - hoehe * 1.5)
        lage = int(hoehe / 0.25)
        fuge = hoehe % 0.25 < 0.035
        for x in range(SCHACHT[0], SCHACHT[1]):
            stoss = (x - SCHACHT[0] + 8 * (lage % 2)) % 16 == 0
            wechsel = ((x - SCHACHT[0] + 8 * (lage % 2)) // 16 + lage * 3) % 3 - 1
            s = grund + wechsel * 0.6
            if fuge or stoss:
                s = grund - 3
            elif (hoehe % 0.25) > 0.21:
                s = grund + 1.4
            stufen[y, x] = int(np.clip(round(s), 0, 14))
    stufen[:, SCHWARZ[0]:SCHWARZ[1]] = 0
    return stein()[stufen]


# --- Ring und Schacht als ein Drehkoerper ------------------------------------------------------------------------------------

# (Radius, Hoehe) von der Mitte des Deckels innen hinab, um die Unterkante, aussen hinauf; die Achse schliesst beide Enden.
PROFIL = [(R_INNEN, SCHEITEL), (R_INNEN, 7.70), (R_INNEN, 6.70), (R_INNEN, 6.00), (R_INNEN, 5.44),
          (1.50, UNTEN), (1.72, UNTEN), (1.84, 5.44), (R_AUSSEN, 5.62), (R_AUSSEN, OBEN)]


def punkt(k, r, y):
    a = 2 * math.pi * k / SEITEN
    return (r * math.cos(a), y, r * math.sin(a))


def flaeche(part, pts, uvs, hin):
    """Ebene Flaeche, deren Normale nach `hin` zeigt."""
    P = [V(*p) for p in pts]
    n = (P[1] - P[0]).cross(P[2] - P[0])
    if n.length < 1e-9:
        n = (P[2] - P[0]).cross(P[3] - P[0])
    if n.dot(V(*hin)) < 0:
        P, uvs = P[::-1], uvs[::-1]
    part._face([part.bm.verts.new(G(p)) for p in P], uvs)


def uv(x, y):
    return (x / W, y / H)


def ring():
    part = Part("deckenloch", (0, 0, 0), {})
    ring_teil = PROFIL[3:]                                                     # ab 6,0 m: die Keilsteine
    wege = [0.0]
    for (r0, y0), (r1, y1) in zip(ring_teil, ring_teil[1:]):
        wege.append(wege[-1] + math.hypot(r1 - r0, y1 - y0))
    # sichtbar ist der Weg von 6,0 innen bis 5,62 aussen; darueber aussen steckt alles im Gewoelbe
    sicht = wege[-2]
    for k in range(SEITEN):
        feld = BLOCK * (k % 2)
        for i in range(len(PROFIL) - 1):
            (r0, y0), (r1, y1) = PROFIL[i], PROFIL[i + 1]
            pts = [punkt(k, r0, y0), punkt(k + 1, r0, y0), punkt(k + 1, r1, y1), punkt(k, r1, y1)]
            mitte = 2 * math.pi * (k + 0.5) / SEITEN
            aus = (math.cos(mitte), 0, math.sin(mitte))
            dr, dy = r1 - r0, y1 - y0
            # Normale im Profil (nach aussen aus dem Koerper): Lauf erst hinab (innen), dann hinaus, dann hinauf
            nr, ny = dy, -dr
            hin = (aus[0] * nr, ny, aus[2] * nr)
            if i < 3:                                                          # Schachtmauer
                v0, v1 = (float(np.interp(y, [h for h, _ in ZEILEN], [z for _, z in ZEILEN])) for y in (y0, y1))
                uvs = [uv(SCHACHT[0] + 0.3, v0), uv(SCHACHT[1] - 0.3, v0), uv(SCHACHT[1] - 0.3, v1), uv(SCHACHT[0] + 0.3, v1)]
            else:                                                              # Keilsteine: v = KH innen oben, 0 aussen
                j = i - 3
                v0, v1 = (1 - min(wege[j] / sicht, 1)) * (KH - 0.4), (1 - min(wege[j + 1] / sicht, 1)) * (KH - 0.4)
                if i == len(PROFIL) - 2:                                       # aussen bis ins Gewoelbe: ruhige Schattenfuge
                    v0, v1 = 4.5, 1.5                                          # (auf der Kante v = 0 flimmerte es)
                uvs = [uv(feld + 0.3, v0), uv(feld + BLOCK - 0.3, v0), uv(feld + BLOCK - 0.3, v1), uv(feld + 0.3, v1)]
            flaeche(part, pts, uvs, hin)
        schwarz = [uv(SCHWARZ[0] + 2, 2), uv(SCHWARZ[0] + 14, 2), uv(SCHWARZ[0] + 8, 14)]
        flaeche(part, [(0, SCHEITEL, 0), punkt(k, R_INNEN, SCHEITEL), punkt(k + 1, R_INNEN, SCHEITEL)], schwarz, (0, -1, 0))
        flaeche(part, [(0, OBEN, 0), punkt(k, R_AUSSEN, OBEN), punkt(k + 1, R_AUSSEN, OBEN)], schwarz, (0, 1, 0))
    return part


def frisch(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    coll = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(coll)
    return coll


def baue_ring():
    coll = frisch("Ring")
    image = save_image("deckenloch", textur(), os.path.join(OUT, "deckenloch.png"))
    obj = ring().build(coll, export_material("deckenloch", image), smooth=False)
    export_glb([obj], os.path.join(OUT, "deckenloch.glb"))
    print("DREIECKE deckenloch", sum(len(p.vertices) - 2 for p in obj.data.polygons))


# --- Die Treppe, hoeher ------------------------------------------------------------------------------------------------------

def baue_treppe():
    """Laedt tools/models/stairs.py ohne seinen Schlussaufruf und ersetzt Spindel, Stufenzahl, Handlauf-Ende und Lampe."""
    pfad = os.path.join(TOOLS, "stairs.py")
    quelle = open(pfad, encoding="utf-8").read()
    assert quelle.rstrip().endswith("main()")
    T = {"__file__": pfad, "__name__": "stairs_probe"}
    exec(compile(quelle.rstrip()[:-len("main()")], pfad, "exec"), T)
    oben_stufen = 27                                                           # bisher 20; die letzte liegt jetzt 7,00 m hoch

    # Was in den Schacht faehrt, ist dunkler gebacken: die Wandkachel um zwei (Feld "werk", das ohne Kapitell frei ist) und
    # um fuenf Stufen der Reihe Stein dunkler (Feld "dunkel").
    T["REGIONS"]["dunkel"], T["TILES"]["dunkel"] = (128, 384, 256, 512), (64, 64)
    atlas_alt = T["atlas"]

    def atlas(variant, werkstein, messing, eisen):
        bild, _ = atlas_alt(variant, werkstein, messing, eisen)
        rampe = stein()
        kachel = bild[128:192, 0:64]                                           # eine Wandkachel aus dem Steinfeld
        stufe = np.argmin(((kachel[..., None, :] - rampe) ** 2).sum(-1), -1)
        for feld, runter in (("werk", 2), ("dunkel", 5)):
            x0, y0, x1, y1 = T["REGIONS"][feld]
            bild[y0:y1, x0:x1] = np.tile(rampe[np.clip(stufe - runter, 0, 14)], ((y1 - y0) // 64, (x1 - x0) // 64, 1))
        return bild, len({tuple(p) for p in bild.reshape(-1, 3).astype(int)})

    def spindle(part):
        prof = [(0.0, 1.1875), (0.09, 1.1875), (0.125, 1.15), (0.125, 1.0625), (0.21, 1.0625), (0.25, 1.02),
                (0.25, 0.44), (0.31, 0.36), (0.40, 0.3125)]
        for yc in (1.30, 2.55, 3.80):                                          # der vierte Wulst sass im Muendungsring
            prof += [(yc - 0.06, 0.3125), (yc, 0.355), (yc + 0.07, 0.355), (yc + 0.13, 0.3125)]
        prof += [(6.0, 0.3125), (8.0, 0.3125)]
        T["tube"](part, [T["oct_ring"](r, y) for y, r in prof], "stone",
                  fields=lambda y: "dunkel" if y > 6.0 else "stone", top_field="dunkel", fit_bottom=True)

    def kurze_stufe(part, i):
        a0, a1, t = 45.0 * i, 45.0 * (i + 1), 0.5 + 0.25 * i
        ecken = lambda y: [T["P3"](0.2, a0, y), T["P3"](1.0625, a0, y), T["P3"](1.0625, a1, y), T["P3"](0.2, a1, y)]
        feld = "werk" if i < 22 else "dunkel"
        T["tube"](part, [ecken(t - T["PLATE"]), ecken(t)], feld, fit_bottom=True)

    def spiral():
        st, gl = Part("stairs", (0, 0, 0), {}), Part("glow", (0, 0, 0), {})
        spindle(st)
        for i in range(oben_stufen):
            (T["tread"] if i < 20 else kurze_stufe)(st, i)
        T["rail_iron"](st, last=19, end="return")                              # der Handlauf laeuft mit in die Muendung
        # Die Lampe sass im Gewoelbe und war nie zu sehen; der Teil bleibt als winziger Koerper in der Spindel, weil das
        # Spiel ihn beim Laden verlangt.
        ecken = [(0.08, 7.8, 0.0), (-0.04, 7.8, 0.07), (-0.04, 7.8, -0.07), (0.0, 7.9, 0.0)]
        for f in ((0, 1, 2), (0, 3, 1), (1, 3, 2), (2, 3, 0)):
            mitte = [sum(ecken[i][k] for i in f) / 3 - sum(e[k] for e in ecken) / 4 for k in range(3)]
            T["emit"](gl, [ecken[i] for i in f], mitte, "glow", fit=True)
        return [st, gl]

    T["atlas"] = atlas
    T["spiral"] = spiral
    T["OUT_DIR"] = OUT
    werkstein, messing, eisen = T["palette_rows"]()
    T["build"]("d", werkstein, messing, eisen)
    print("DREIECKE treppe", sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons))


# --- Gewoelbeviertel anschneiden ----------------------------------------------------------------------------------------------

def lies(name):
    """Dreiecke [(x, y, z, u, v) x 3] in Spiel-Achsen und das Bild des Modells."""
    frisch(name)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", name + ".glb"))
    tris, bild = [], None
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        me = o.data
        me.calc_loop_triangles()
        uvs = me.uv_layers.active.data
        for t in me.loop_triangles:
            ecken = []
            for vi, li in zip(t.vertices, t.loops):
                p = o.matrix_world @ me.vertices[vi].co
                ecken.append((p.x, p.z, -p.y, uvs[li].uv.x, uvs[li].uv.y))
            tris.append(ecken)
        for n in me.materials[0].node_tree.nodes:
            if n.type == "TEX_IMAGE":
                bild = n.image
    pixel = np.array(bild.pixels[:]).reshape(bild.size[1], bild.size[0], 4)[..., :3]
    return tris, np.round(pixel * 255)


def stelle(tris, x, y, z, grad):
    """Wie FittedModel.Placement: um die Hochachse drehen, dann verschieben."""
    c, s = math.cos(math.radians(grad)), math.sin(math.radians(grad))
    return [[(p[0] * c + p[2] * s + x, p[1] + y, -p[0] * s + p[2] * c + z, p[3], p[4]) for p in t] for t in tris]


def teile(poly, nx, nz, d):
    """Vieleck an der Ebene nx*x + nz*z = d teilen: (diesseits (<= d), jenseits (> d))."""
    innen, aussen = [], []
    for i, a in enumerate(poly):
        b = poly[(i + 1) % len(poly)]
        fa, fb = nx * a[0] + nz * a[2] - d, nx * b[0] + nz * b[2] - d
        (innen if fa <= 0 else aussen).append(a)
        if fa * fb < 0:
            t = fa / (fa - fb)
            s = tuple(a[k] + (b[k] - a[k]) * t for k in range(5))
            innen.append(s)
            aussen.append(s)
    return innen, aussen


def trifft(tris, mx, mz):
    """Liegt ein Teil eines der Dreiecke im Achteck um (mx, mz)?"""
    for tri in tris:
        rest = list(tri)
        for k in range(ECKEN):
            a = 2 * math.pi * (k + 0.5) / ECKEN
            nx, nz = math.cos(a), math.sin(a)
            rest = teile(rest, nx, nz, nx * mx + nz * mz + R_SCHNITT * math.cos(math.pi / ECKEN))[0]
            if len(rest) < 3:
                break
        if len(rest) >= 3:
            return True
    return False


def dreiecke_von(obj):
    obj.data.calc_loop_triangles()
    return obj.data.loop_triangles


def schreibe(quelle, lage, mitte, name, bild):
    """Schneidet aus dem gestellten Viertel ein achteckiges Prisma heraus (exakter Boolean, die Schnittflaechen schliessen die
    Koerper) und schreibt es um die Stelle des Viertels zentriert, ungedreht."""
    x, y, z, grad = lage
    frisch(name)
    bpy.ops.import_scene.gltf(filepath=os.path.join(ROOT, "assets", "models", quelle + ".glb"))
    obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
    welt = obj.matrix_world.copy()
    obj.parent = None
    obj.data.transform(welt)
    obj.data.transform(Matrix.Translation(G(V(x, y, z))) @ Matrix.Rotation(math.radians(grad), 4, "Z"))
    obj.matrix_world = Matrix.Identity(4)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)                 # der Import trennt jede Flaeche auf
    bm.to_mesh(obj.data)
    bm.free()
    image = save_image(name, bild, os.path.join(OUT, name + ".png"))
    obj.data.materials.clear()
    obj.data.materials.append(export_material(name, image))
    mx, mz = mitte
    ecken = [(mx + R_SCHNITT * math.cos(2 * math.pi * k / ECKEN), mz + R_SCHNITT * math.sin(2 * math.pi * k / ECKEN))
             for k in range(ECKEN)]
    prisma = bmesh.new()
    unten = [prisma.verts.new(G(V(ex, 0.0, ez))) for ex, ez in ecken]
    oben = [prisma.verts.new(G(V(ex, 12.0, ez))) for ex, ez in ecken]
    for k in range(ECKEN):
        n = (k + 1) % ECKEN
        prisma.faces.new((unten[k], unten[n], oben[n], oben[k]))
    prisma.faces.new(unten[::-1])
    prisma.faces.new(oben)
    bmesh.ops.recalc_face_normals(prisma, faces=prisma.faces[:])
    netz = bpy.data.meshes.new("prisma")
    prisma.to_mesh(netz)
    prisma.free()
    netz.uv_layers.new(name=obj.data.uv_layers.active.name)
    netz.materials.append(obj.data.materials[0])
    messer = bpy.data.objects.new("prisma", netz)
    bpy.context.scene.collection.objects.link(messer)
    # Jeden Koerper einzeln schneiden: auf dem ganzen Netz zerteilt der Boolean auch alle Durchdringungen (doppelt so viele
    # Dreiecke).
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")
    koerper = [o for o in bpy.context.scene.objects if o.type == "MESH" and o is not messer]
    for o in koerper:
        if not trifft([[(v.x, v.z, -v.y, 0.0, 0.0) for v in (o.data.vertices[i].co for i in t.vertices)]
                       for t in dreiecke_von(o)], mx, mz):
            continue
        mod = o.modifiers.new("loch", "BOOLEAN")
        mod.operation, mod.solver, mod.object = "DIFFERENCE", "EXACT", messer
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(messer)
    bpy.ops.object.select_all(action="DESELECT")
    for o in koerper:
        o.select_set(True)
    bpy.context.view_layer.objects.active = koerper[0]
    bpy.ops.object.join()
    obj = koerper[0]
    obj.data.transform(Matrix.Translation(-G(V(x, Y_GEWOELBE, z))))
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(obj.data)
    bm.free()
    for poly in obj.data.polygons:
        poly.use_smooth = False
    obj.name = "teil"
    export_glb([obj], os.path.join(OUT, name + ".glb"))
    os.remove(os.path.join(OUT, name + ".png"))
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def baue_plan(fassung):
    mx, mz = LOECHER[fassung]
    zeilen = open(PLAN, encoding="utf-8").read().splitlines()
    neu, n = [], 0
    for zeile in zeilen:
        f = zeile.split()
        gewoelbe = len(f) >= 6 and f[0] == "model" and f[1].startswith(("gewoelbe", "schlussstein"))
        if not gewoelbe:
            neu.append(zeile)
            continue
        x, y, z, grad = (float(v) for v in f[2:6])
        if f[1].startswith("schlussstein"):
            if math.hypot(x - mx, z - mz) < R_AUSSEN:                          # das Loch ersetzt den Schlussstein
                print(f"PLAN {fassung}: entfaellt {zeile}")
                continue
            neu.append(zeile)
            continue
        if abs(x - mx) > 12 or abs(z - mz) > 12:
            neu.append(zeile)
            continue
        tris, bild = lies(f[1])
        if not trifft(stelle(tris, x, y, z, grad), mx, mz):
            neu.append(zeile)
            continue
        n += 1
        name = f"gewoelbe_loch_{fassung}_{n}"
        dreiecke = schreibe(f[1], (x, y, z, grad), (mx, mz), name, bild)
        print(f"PLAN {fassung}: {name} aus {f[1]} @ {x},{z},{grad}: {len(tris)} -> {dreiecke} Dreiecke")
        neu.append(f"model {name} {x:g} {y:g} {z:g} 0")
    neu += ["", "# ---- Probe #1813: the opening the staircase rises into", f"model deckenloch {mx:g} 0 {mz:g} 0"]
    with open(os.path.join(HIER, fassung + ".fittings"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(neu) + "\n")


def main():
    os.makedirs(OUT, exist_ok=True)
    baue_ring()
    baue_treppe()
    for fassung in "ab":
        baue_plan(fassung)


main()
