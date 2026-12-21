"""Runde 5 (Issue #1345): Stiefel B ueberarbeitet in zwei Fassungen. Grundform wie Runde 4 B (Jagdstiefel im Seitenprofil,
umgeschlagene Stulpe, Schnallenriemen), aber ohne Schnabelspitze und mit zwei Lederfarben.
  HuntersBootsB1  runde flache Kappe, Schaft mittelbraun, Stulpe und Riemen dunkel, Saum hell, Schnallen klein
  HuntersBootsB2  leicht eckige Kappe, Schaft dunkel, Stulpe hell abgesetzt, grosse Stahlschnallen, Stahlkappe
Aufruf:  blender --background --python tools/models/gegenstaende5.py -- <Ordner> [Name ...]
"""
import math, os, sys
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


def boot(p, var):
    w = .052
    cuffc = "dark" if var == 1 else "lip"
    # Sohle lang, vorn rund (B1) oder leicht eckig (B2), kaum aufgebogen; Absatz niedrig mit Kante
    toe = .215 if var == 1 else .212
    sole = [(-.09, .02), (-.09, .048), (toe - .03, .048), (toe, .05), (toe + .004, .062), (toe - .01, .07), (toe - .05, .062), (.0, .03)]
    if var == 1:
        sole = [(-.09, .02), (-.09, .048), (.18, .048), (toe - .03, .054), (toe, .066), (toe - .03, .076), (.18, .066), (.0, .03)]
    prof(p, w + .006, [(-.09, .0), (-.09, .048), (toe - .03, .048), (toe, .06), (toe - .02, .072), (.0, .072)][:0] or
         ([(-.09, .02), (-.09, .048), (toe, .048), (toe + .004, .066), (toe - .02, .074), (.0, .074)]), "sole")
    prof(p, w + .002, [(-.09, .0), (-.09, .02), (-.03, .02), (-.03, .0)], "heel")
    # Fuss: B1 Zehenkappe rund (zwei Stufen), B2 eckig, dort mit Metallkappe
    prof(p, w, [(-.088, .048), (-.088, .17), (.05, .17), (.1, .15), (.15, .125), (toe - .02, .112), (toe - .005, .09), (toe - .005, .048)], "main")
    if var == 1:
        prof(p, w * .9, [(.15, .125), (toe + .0, .105), (toe + .008, .07), (toe - .01, .048), (.15, .048)], "dark")
        prof(p, w * .65, [(.185, .11), (toe + .012, .09), (toe + .012, .056), (.185, .048)], "dark")
    else:
        prof(p, w * 1.0, [(.15, .125), (toe + .006, .108), (toe + .008, .05), (.15, .048)], "tip")
    sh = [ring_xz(0, y, cz, rx, rz, 10, 18) for y, cz, rx, rz in [(.15, -.01, .05, .062), (.22, -.014, .046, .056), (.3, -.018, .052, .06)]]
    p.loft(sh, "main", cap_start=False, cap_end=False)
    p.loft([ring_xz(0, .29, -.018, .058, .066, 10, 18), ring_xz(0, .31, -.018, .07, .078, 10, 18), ring_xz(0, .37, -.018, .066, .074, 10, 18)],
           cuffc if var == 1 else "dark", cap_start=False, cap_end=False)
    p.loft([ring_xz(0, .37, -.018, .066, .074, 10, 18), ring_xz(0, .378, -.018, .07, .078, 10, 18)], "lip", cap_start=False, cap_end=False)
    p.box((-.006, .05, -.098), (.006, .3, -.086), "seam")
    big = var == 2
    for y, z1 in ((.1, .045), (.2, .02)):                                                    # Riemen aussen mit Stahlschnalle
        p.box((.044, y, -.05), (.058, y + .03, z1), "strap")
        d = .014 if big else .009
        p.box((.056, y - .003, z1 - d - .008), (.066, y + .033, z1 + .004), "steel")
        p.box((.06, y + .004, z1 - d - .002), (.07, y + .026, z1 - .002), "dark" if var == 1 else "strap")
    p.box((-.062, .1, -.05), (-.046, .13, .0), "strap")
    p.box((-.062, .2, -.05), (-.046, .23, -.01), "strap")
    # Riemen um die Stulpe mit Schnalle (ersetzt den blauen Fleck)
    p.loft([ring_xz(0, .318, -.018, .0725, .0805, 10, 18), ring_xz(0, .338, -.018, .0725, .0805, 10, 18)], "strap", cap_start=False, cap_end=False)
    p.box((.068, .316, -.034), (.08, .342, -.012), "steel")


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
