"""Runde 5 (Issue #1345): Stiefel B ueberarbeitet in zwei Fassungen. Grundform wie Runde 4 B (Jagdstiefel im Seitenprofil,
umgeschlagene Stulpe, Schnallenriemen), aber ohne Schnabelspitze und mit zwei Lederfarben.
  HuntersBootsB1  runde flache Kappe, Schaft mittelbraun, Stulpe und Riemen dunkel, Saum hell, Schnallen klein
  HuntersBootsB2  leicht eckige Kappe, Schaft dunkel, Stulpe hell abgesetzt, grosse Stahlschnallen, Stahlkappe
Aufruf:  blender --background --python tools/models/gegenstaende5.py -- <Ordner> [Name ...]
"""
import math, os, sys
import bmesh
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import gegenstaende3 as g3  # noqa: E402
import gegenstaende4 as g4  # noqa: E402
from gegenstaende4 import (bpy, Part, rects_from_pixels, save_image, export_material, export_glb, painter, ramp, make_atlas, grid_rects,
                           TEX, extent, V, ring_xz, prof, datei, STEEL, DARKLEATHER)  # noqa: E402


def atlas(var):
    names = ["sole", "heel", "main", "dark", "lip", "strap", "steel", "seam", "tip"]
    rects = grid_rects(names)
    mid = ramp("Holz", [2, 3, 4, 4]); dk = ramp("Holz", [0, 1, 1, 2, 3]); lt = ramp("Holz", [4, 5, 5, 5])
    if var == 2:
        mid, dk = dk, ramp("Holz", [2, 3, 4, 4])
    p = {"sole": painter(DARKLEATHER, base=.3, top=.12, foot=.0, light=.1),
         "heel": painter(DARKLEATHER, base=.3, top=.15, foot=.1, light=.1, stripes=(4, .12)),
         "main": painter(mid, base=.45, top=.25, foot=.2, light=.2, stripes=(3, .05)),
         "dark": painter(dk, base=.45, top=.2, foot=.15, light=.15),
         "lip": painter(lt, base=.6, top=.3, foot=.1, light=.2),
         "strap": painter(DARKLEATHER, base=.5, top=.1, foot=.0, light=.15),
         "steel": painter(ramp("Eisen", [2, 3, 4, 5, 6]), base=.6, top=.25, foot=.2, light=.25),
         "seam": painter(DARKLEATHER, base=.1, top=.0, foot=.0, light=.0),
         "tip": painter(ramp("Eisen", [1, 2, 3, 4]) if var == 2 else dk, base=.5, top=.2, foot=.2, light=.2)}
    return rects, make_atlas(rects, p)


def build(var):
    """Paar: zweiter Stiefel versetzt (B1 hinten daneben, parallel; B2 nach aussen gedreht, weiter vorn)."""
    p = Part("boots", (0, 0, 0), rects_from_pixels(atlas(var)[0], TEX))
    boot(p, var)
    before = set(p.bm.verts)
    boot(p, var)
    yaw, dx, dz = (0, -.2, -.2) if var == 1 else (-28, -.15, .06)
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    g3.moved(p, before, lambda q: V(dx + q.x * c + q.z * s, q.y, dz - q.x * s + q.z * c))
    return [p]


def flaeche(p, punkte, rect, aussen, uvs):
    """Eine Flaeche, deren Vorderseite in Richtung `aussen` zeigt."""
    normal = (punkte[1] - punkte[0]).cross(punkte[2] - punkte[0])
    if normal.dot(aussen) < 0:
        punkte, uvs = punkte[::-1], uvs[::-1]
    p._face([p.bm.verts.new(g3.G(q - p.pivot)) for q in punkte], uvs)


def deckel(p, ring, rect, hoch):
    """Verschliesst einen offenen Ring eben (Issue #1783); `hoch`: nach oben oder unten sichtbar."""
    u0, v0, u1, v1 = p.rects[rect]
    x0, x1 = min(q.x for q in ring), max(q.x for q in ring)
    z0, z1 = min(q.z for q in ring), max(q.z for q in ring)
    uvs = [(u0 + (u1 - u0) * (q.x - x0) / (x1 - x0), v0 + (v1 - v0) * (q.z - z0) / (z1 - z0)) for q in ring]
    flaeche(p, list(ring), rect, V(0, 1 if hoch else -1, 0), uvs)


def schlund(p, ring, grund, rect):
    """Das Innere des Schafts (Issue #1783): vom Stulpenrand in eine dunkle Mulde bis zum Punkt `grund`.
    Die Abwicklung reicht vom Feld `rect` 2 Texel weit ins Feld darunter: So steht am Rand ohne weitere Dreiecke ein
    schmaler brauner Saum, und die Oeffnung liest sich als Oeffnung statt als Deckel."""
    u0, v0, u1, v1 = p.rects[rect]
    texel = (v1 - v0) / 16
    aussen, innen = v0 - 2 * texel, v1 - 2 * texel
    n = len(ring)
    for k in range(n):
        uvs = [(u0 + (u1 - u0) * k / n, aussen), (u0 + (u1 - u0) * (k + 1) / n, aussen), (u0 + (u1 - u0) * (k + .5) / n, innen)]
        flaeche(p, [ring[k], ring[(k + 1) % n], grund], rect, V(0, 1, 0), uvs)


def dorn(p, lo, hi, rect):
    """Der Schnallendorn: ein Quader (lo, hi), dessen Rueckseite zu einem Punkt tief im Stiefel (x = 0) gezogen ist, also
    6 statt 12 Dreiecke (Issue #1783). Vorn bleibt er, wie er war, und die Seiten laufen so flach zu, dass er vor der
    Schnalle weiter wie ein Quader steht (unter 0,7 mm Unterschied)."""
    faces = p.box(lo, hi, rect)
    # dict statt set: Die Reihenfolge entscheidet, welcher Punkt bleibt, und muss in jedem Lauf dieselbe sein.
    hinten = list(dict.fromkeys(v for f in faces for v in f.verts if abs(v.co.x - (lo[0] - p.pivot.x)) < 1e-6))
    spitze = V(0, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2)
    bmesh.ops.pointmerge(p.bm, verts=hinten, merge_co=g3.G(spitze - p.pivot))


def prof_wie(p, w, pts, rect, wie):
    """Seitenprofil `pts` wie g4.prof, aber mit der Abwicklung des Profils `wie` (Issue #1792): So kann ein Profil da
    gekuerzt werden, wo es in einem anderen Koerper steckt, ohne dass sich auf den sichtbaren Flaechen ein Texel
    verschiebt."""
    u0, v0, u1, v1 = p.rects[rect]
    lo = (-w, min(y for _, y in wie), min(z for z, _ in wie))
    hi = (w, max(y for _, y in wie), max(z for z, _ in wie))
    for f in p.prism([(-w, y, z) for z, y in pts], (2 * w, 0, 0), rect):
        f.normal_update()
        n = g3.to_game(f.normal)
        ax = max(range(3), key=lambda i: abs(n[i]))
        ua, va = {0: (2, 1), 1: (0, 2), 2: (0, 1)}[ax]
        for loop in f.loops:
            q = g3.to_game(loop.vert.co) + p.pivot
            loop[p.uv].uv = (u0 + (u1 - u0) * (q[ua] - lo[ua]) / (hi[ua] - lo[ua]),
                             v0 + (v1 - v0) * (q[va] - lo[va]) / (hi[va] - lo[va]))


def profile(p, w, lappen, rect):
    """Mehrere konvexe Seitenprofile (z, y) in Breite 2w als getrennte Koerper, mit gemeinsamer Abwicklung (Issue #1783)."""
    flaechen = []
    for pts in lappen:
        a = [V(-w, y, z) for z, y in pts]
        b = [q + V(2 * w, 0, 0) for q in a]
        n = len(a)
        flaechen += [[a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]] for k in range(n)] + [list(a), list(reversed(b))]
    p.convex(flaechen, rect)


def nach_aussen(p, faces, achse_z):
    """Dreht die Flaechen eines Rohrstuecks um die senkrechte Achse (x = 0, z = achse_z) nach aussen (Issue #1783):
    Fuer ein flaches, offenes Stueck raet Blender die Richtung falsch, der Saum stand verkehrt herum."""
    achse = g3.G(V(0, 0, achse_z) - p.pivot)
    for f in faces:
        f.normal_update()
        radial = f.calc_center_median() - achse
        radial.z = 0                                        # Blender: z ist oben
        if f.normal.dot(radial) < 0:
            f.normal_flip()


def umfaerben(p, faces, von, nach):
    """Legt die Abwicklung eines Bands rundum vom Feld `von` ins Feld `nach` (dort in voller Hoehe)."""
    a0, _, a1, _ = p.rects[von]
    b0, c0, b1, c1 = p.rects[nach]
    for f in faces:
        unten = min(loop[p.uv].uv.y for loop in f.loops)
        for loop in f.loops:
            u, v = loop[p.uv].uv
            loop[p.uv].uv = (b0 + (b1 - b0) * (u - a0) / (a1 - a0), c0 if v - unten < 1e-6 else c1)


def boot(p, var):
    w = .052
    # Sohle lang, vorn rund (B1) oder leicht eckig (B2), kaum aufgebogen; Absatz niedrig mit Kante
    toe = .215 if var == 1 else .212
    # Sohle in zwei Koerpern: Als ein Umriss kreuzte sie sich selbst, und der Keil ueber dem Absatz stand verkehrt herum
    # (Issue #1783). Der Umriss ist derselbe: die Schraege von (.0, .074) nach (-.09, .02) kreuzt y = .048 bei z = -.0433.
    # Die Unterseite vorn liegt bei .047, 1 mm unter dem Fuss: Auf gleicher Hoehe flimmerten Fuss und Sohle (Issue #1792).
    profile(p, w + .006, [[(-.045, .047), (toe, .047), (toe + .004, .066), (toe - .02, .074), (.0, .074)],
                          [(-.09, .02), (-.0436, .048), (-.09, .048)]], "sole")
    # Absatz: oben entlang der Schraege der Sohle (Issue #1792), etwas steiler als sie: Hinten liegen beide Kanten
    # aufeinander, nach vorn steckt er bis .6 mm in ihr, und er fuellt den Keil, der mit ebener Oberseite bei .02
    # unter der Sohle klaffte. Die Hinterkante bleibt bei .02: Hoeher laege sie in einer Flaeche mit der der Sohle.
    prof(p, w + .002, [(-.09, .0), (-.09, .02), (-.046, .0472), (-.03, .0472), (-.03, .0)], "heel")
    # Fuss: B1 Zehenkappe rund (zwei Stufen), B2 eckig, dort mit Metallkappe
    fuss = [(-.088, .048), (-.088, .17), (.05, .17), (.1, .15), (.15, .125), (toe - .02, .112), (toe - .005, .09), (toe - .005, .048)]
    if var == 1:
        prof(p, w, fuss, "main")
    else:
        # In B2 steckt alles vor z = .155 in der Stahlkappe: Der Fuss endet dort (8 Dreiecke weniger, die der Absatz
        # zum Teil braucht), die Abwicklung bleibt die des langen Profils.
        prof_wie(p, w, [(-.088, .048), (-.088, .17), (.05, .17), (.1, .15), (.155, .1225), (.155, .048)], "main", fuss)
    if var == 1:
        prof(p, w * .9, [(.15, .125), (toe + .0, .105), (toe + .008, .07), (toe - .01, .048), (.15, .048)], "dark")
        prof(p, w * .65, [(.185, .11), (toe + .012, .09), (toe + .012, .056), (.185, .048)], "dark")
    else:
        # 1 mm breiter und hoeher als der Fuss, unten 1 mm ueber der Sohle: In gemeinsamen Ebenen flimmerten die
        # Seiten von Kappe und Fuss in zwei Farben (Issue #1792).
        prof(p, w + .001, [(.15, .126), (toe + .006, .108), (toe + .008, .05), (.15, .049)], "tip")
    sh = [ring_xz(0, y, cz, rx, rz, 10, 18) for y, cz, rx, rz in [(.15, -.01, .05, .062), (.22, -.014, .046, .056), (.3, -.018, .052, .06)]]
    p.loft(sh, "main", cap_start=False, cap_end=False)
    # Stulpe und Riemen um die Stulpe als ein Rohr, das mittlere Band traegt die Riemenfarbe (Issue #1783). Als eigener
    # Ring haette der Riemen zwei Deckel gebraucht, die quer durch das Schaftinnere gingen.
    stulpe = [ring_xz(0, y, -.018, rx, rz, 10, 18) for y, rx, rz in [(.29, .058, .066), (.318, .0725, .0805),
                                                                     (.338, .0725, .0805), (.37, .066, .074)]]
    abschnitte = p.loft(stulpe, "dark", cap_start=False, cap_end=False)
    umfaerben(p, abschnitte[10:20], "dark", "strap")
    rand = [ring_xz(0, .37, -.018, .066, .074, 10, 18), ring_xz(0, .378, -.018, .07, .078, 10, 18)]
    nach_aussen(p, p.loft(rand, "lip", cap_start=False, cap_end=False), -.018)
    # Alle offenen Ringe verschliessen (Issue #1783): Man schaute durch den Stiefel hindurch.
    deckel(p, sh[0], "main", hoch=False)                    # im Fuss verborgen
    deckel(p, sh[-1], "main", hoch=True)                    # in der Stulpe verborgen
    deckel(p, stulpe[0], "dark", hoch=False)                # Unterseite der Stulpe
    schlund(p, rand[1], V(0, .305, -.018), "seam")          # dunkles Schaftinneres
    # Naht an der Ferse: dreikantig statt Quader (8 statt 12 Dreiecke, die vierte Seite zeigt in den Stiefel)
    p.prism([(-.006, .05, -.098), (.006, .05, -.098), (0, .05, -.086)], (0, .25, 0), "seam")
    big = var == 2
    d = .014 if big else .009
    for y, z1, zi in ((.1, .045, .0), (.2, .02, -.01)):
        # Riemen aussen (+x, bis z1) und innen (-x, bis zi) als ein Koerper quer durch den Stiefel (Issue #1783):
        # 12 statt 24 Dreiecke, die sichtbaren Flaechen liegen wie vorher.
        p.prism([(-.062, y, -.05), (.058, y, -.05), (.058, y, z1), (-.062, y, zi)], (0, .03, 0), "strap")
        p.box((.056, y - .003, z1 - d - .008), (.066, y + .033, z1 + .004), "steel")    # Stahlschnalle
        dorn(p, (.06, y + .004, z1 - d - .002), (.07, y + .026, z1 - .002), "dark" if var == 1 else "strap")
    p.box((.068, .316, -.034), (.08, .342, -.012), "steel")  # Schnalle am Riemen um die Stulpe


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, nur = args[0], args[1:] or ["HuntersBootsB1", "HuntersBootsB2"]
    mdir = os.path.join(out, "modelle"); os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in nur:
        var = int(name[-1])
        rects, arr = atlas(var)
        img = save_image(name, arr, os.path.join(mdir, datei(name) + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in build(var)]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, datei(name) + ".glb"))
        lo, hi = extent(objs)
        print(f"MODELL {name} Dreiecke {sum(len(o.data.polygons) for o in objs)} Masse x {hi[0]-lo[0]:.3f} y {hi[1]-lo[1]:.3f} z {hi[2]-lo[2]:.3f}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
