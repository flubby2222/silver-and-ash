"""Runde 4 der Gegenstandsmodelle (Issue #1345, Teil 2): Stiefel und Parierschild NEU, je zwei Vorschlaege (A/B).
Von null gebaut, nichts aus Runde 3 uebernommen; Aufbau: Einzelstiefel im Seitenprofil, Schild von vorn.
  HuntersBootsA  hoher Reiterstiefel: Eimerstulpe, Block-Absatz, eckige Spitze, Sporn mit Radchen
  HuntersBootsB  Jagdstiefel: kurzer Schaft mit umgeschlagener Stulpe, spitze aufgebogene Kappe, drei Schnallenriemen
  ParryShieldA   Tartsche: Wappenform mit Spitze unten, Eisenreif, senkrechtes Eisenband, Buckel
  ParryShieldB   Sternschild: Achteck mit acht Zacken, Eisenplatte, hoher Dornbuckel, Messingnieten
Aufruf:  blender --background --python tools/models/gegenstaende4.py -- <Ordner> [Name ...]
"""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import gegenstaende3 as g3  # noqa: E402
from gegenstaende3 import (bpy, V, Part, rects_from_pixels, save_image, export_material, export_glb, painter, ramp, make_atlas,
                           grid_rects, TEX, extent, ring_xy, ring_xz, datei, BRASS, STEEL, DARKLEATHER, TAN, BOOT, WOOD)  # noqa: E402

DARK = ramp("Eisen", [0, 0, 1, 2, 3])


def boots_atlas():
    names = ["sole", "heel", "leather", "cuff", "lip", "strap", "steel", "seam"]
    rects = grid_rects(names)
    p = {"sole": painter(DARKLEATHER, base=.3, top=.12, foot=.0, light=.1),
         "heel": painter(DARKLEATHER, base=.3, top=.15, foot=.1, light=.1, stripes=(4, .12)),
         "leather": painter(BOOT, base=.42, top=.26, foot=.2, light=.18, stripes=(3, .05)),
         "cuff": painter(TAN, base=.55, top=.2, foot=.1, light=.2, frame=(.1, 1)),
         "lip": painter(ramp("Holz", [3, 4, 5, 5]), base=.6, top=.3, foot=.1, light=.2),
         "strap": painter(DARKLEATHER, base=.5, top=.1, foot=.0, light=.15),
         "steel": painter(STEEL, base=.55, top=.25, foot=.2, light=.2),
         "seam": painter(DARKLEATHER, base=.1, top=.0, foot=.0, light=.0)}
    return rects, make_atlas(rects, p)


def prof(p, w, pts, rect):
    """Seitenprofil (z, y) in Breite 2w entlang x ausziehen."""
    p.prism([(-w, y, z) for z, y in pts], (2 * w, 0, 0), rect)


def sole_heel(p, toe, heel_h, w):
    prof(p, w + .006, [(-.09, .035), (-.09, .06), (toe, .06), (toe + .004, .045), (toe - .02, .03)], "sole")
    prof(p, w + .002, [(-.09, .0), (-.09, .035), (-.02, .035), (-.02, .0)], "heel")
    if heel_h > .04:
        pass


def build_a():
    p = Part("bootA", (0, 0, 0), rects_from_pixels(boots_atlas()[0], TEX))
    w = .05
    sole_heel(p, .235, .05, w)
    prof(p, w, [(-.085, .06), (-.085, .2), (.045, .2), (.1, .16), (.21, .115), (.232, .09), (.232, .06)], "leather")   # Fuss, eckige Spitze
    prof(p, w * .8, [(.215, .1), (.236, .085), (.236, .06), (.21, .06)], "sole")                                      # Kappe
    sh = [ring_xz(0, y, cz, rx, rz, 10, 18) for y, cz, rx, rz in [(.18, -.01, .048, .06), (.26, -.016, .043, .052), (.36, -.022, .05, .058), (.43, -.024, .054, .062)]]
    p.loft(sh, "leather", cap_start=False, cap_end=False)
    c0, c1 = ring_xz(0, .42, -.024, .06, .066, 10, 18), ring_xz(0, .5, -.02, .105, .115, 10, 18)
    c2 = ring_xz(0, .512, -.02, .1, .11, 10, 18)
    p.loft([c0, c1, c2], "cuff", cap_start=False, cap_end=False)
    p.loft([ring_xz(0, .5, -.02, .1, .11, 10, 18), ring_xz(0, .505, -.02, .102, .112, 10, 18)], "lip", cap_start=False, cap_end=False)
    p.box((-.006, .1, -.1), (.006, .43, -.085), "seam")
    for sx in (-1, 1):
        p.box((sx * .108 - .006, .46, -.04), (sx * .108 + .006, .54, -.012), "strap")
    p.loft([ring_xz(0, .215, -.012, .05, .06, 10, 18), ring_xz(0, .245, -.014, .05, .06, 10, 18)], "strap", cap_start=False, cap_end=False)
    p.box((.046, .218, -.03), (.056, .242, -.006), "steel")
    # Sporn: Hals vom Absatz nach hinten, Rad aus acht Zacken in der Seitenebene
    p.box((-.006, .07, -.13), (.006, .085, -.09), "steel")
    cy, cz = .078, -.152
    for k in range(8):
        a = math.radians(45 * k)
        p.spike((0, cy, cz), (0, cy + .026 * math.sin(a), cz + .026 * math.cos(a)), .006, "steel", 4)
    p.prism([(0, cy + .012 * math.sin(math.radians(22.5 + 45 * k)), cz + .012 * math.cos(math.radians(22.5 + 45 * k))) for k in range(8)], (.008, 0, 0), "steel")
    return [p]


def build_b():
    p = Part("bootB", (0, 0, 0), rects_from_pixels(boots_atlas()[0], TEX))
    w = .052
    # Absatz niedrig, Sohle lang, Spitze spitz und nach oben gebogen
    prof(p, w + .006, [(-.09, .02), (-.09, .045), (.2, .045), (.285, .1), (.28, .115), (.2, .06), (.0, .03)], "sole")
    prof(p, w + .002, [(-.09, .0), (-.09, .02), (-.03, .02), (-.03, .0)], "heel")
    prof(p, w, [(-.088, .045), (-.088, .17), (.05, .17), (.12, .12), (.2, .075), (.27, .095), (.272, .06), (.2, .045)], "leather")
    sh = [ring_xz(0, y, cz, rx, rz, 10, 18) for y, cz, rx, rz in [(.15, -.01, .05, .062), (.22, -.014, .046, .056), (.3, -.018, .052, .06)]]
    p.loft(sh, "leather", cap_start=False, cap_end=False)
    # umgeschlagene Stulpe: Wulst ausserhalb, heller Saum
    p.loft([ring_xz(0, .29, -.018, .058, .066, 10, 18), ring_xz(0, .31, -.018, .07, .078, 10, 18), ring_xz(0, .37, -.018, .066, .074, 10, 18)],
           "cuff", cap_start=False, cap_end=False)
    p.loft([ring_xz(0, .37, -.018, .066, .074, 10, 18), ring_xz(0, .376, -.018, .07, .078, 10, 18)], "lip", cap_start=False, cap_end=False)
    p.box((-.006, .05, -.098), (.006, .3, -.086), "seam")
    for y in (.1, .2):                                                                       # Schnallenriemen aussen
        p.box((.044, y, -.05), (.06, y + .028, .045 if y < .15 else .02), "strap")
        p.box((.058, y + .004, .0), (.066, y + .024, .016), "steel")
    p.box((-.062, .1, -.05), (-.046, .128, .0), "strap")
    p.box((-.062, .2, -.05), (-.046, .228, -.01), "strap")
    p.box((-.072, .3, -.04), (-.058, .34, .0), "steel")
    return [p]


def shield_atlas():
    names = ["leather", "plate", "rim", "boss", "rivet", "band", "cut", "strap", "wrap"]   # strap, wrap: Rueckseite Schild B (#1355), hinten angehaengt, damit die Felder davor an ihrem Platz bleiben
    rects = grid_rects(names)
    p = {"leather": painter(DARKLEATHER, base=.45, top=.2, foot=.15, light=.15, stripes=(6, .08)),
         "plate": painter(DARK, base=.5, top=.25, foot=.2, light=.2),
         "rim": painter(ramp("Eisen", [1, 2, 3, 4, 5]), base=.55, top=.25, foot=.2, light=.2, frame=(.08, 0)),
         "boss": painter(ramp("Eisen", [2, 3, 4, 5, 6]), base=.55, top=.3, foot=.1, light=.25),
         "rivet": painter(BRASS, base=.7, top=.2, foot=.1, light=.25),
         "band": painter(ramp("Eisen", [1, 2, 3, 4]), base=.5, top=.2, foot=.2, light=.2),
         "cut": painter(ramp("Eisen", [0, 0, 1]), base=.3, top=.1, foot=.0, light=.0),
         "strap": painter(TAN, base=.6, top=.3, foot=.15, light=.25, stripes=(5, .06)),                 # heller Riemen, hebt sich von der Eisenplatte ab
         "wrap": painter(BOOT, base=.5, top=.25, foot=.2, light=.2, stripes=(4, .14))}                 # Griffwicklung
    arr = make_atlas(rects, p)
    from gegenstaende import abnutzen
    abnutzen(arr, rects["rim"], 7, .7); abnutzen(arr, rects["plate"], 4, .6)
    return rects, arr


def rim_poly(p, pts, w, t, z0, rect):
    """Reif als Kette von Vierecken um das konvexe Vieleck pts (x, y), Breite w, Dicke t."""
    n = len(pts)
    cx = sum(x for x, y in pts) / n; cy = sum(y for x, y in pts) / n
    for k in range(n):
        (x0, y0), (x1, y1) = pts[k], pts[(k + 1) % n]
        f = lambda x, y, s: (x + (x - cx) / math.hypot(x - cx, y - cy) * s, y + (y - cy) / math.hypot(x - cx, y - cy) * s)
        a, b = f(x0, y0, w * .3), f(x1, y1, w * .3)
        c, d = f(x1, y1, -w * .7), f(x0, y0, -w * .7)
        p.prism([(a[0], a[1], z0), (b[0], b[1], z0), (c[0], c[1], z0), (d[0], d[1], z0)], (0, 0, t), rect)


def boss(p, cx, cy, zs, radii, spike, sg):
    rings = [ring_xy(cx, cy, sg * z, r, r, 10, 18) for z, r in radii]
    p.loft(rings, "boss", cap_start=False, cap_end=True)
    p.spike((cx, cy, sg * radii[-1][0]), (cx, cy, sg * (radii[-1][0] + spike)), .009, "boss", 4)


def build_sa():
    p = Part("shieldA", (0, 0, 0), rects_from_pixels(shield_atlas()[0], TEX))
    pts = [(-.105, .13), (.105, .13), (.112, .03), (.075, -.085), (0, -.17), (-.075, -.085), (-.112, .03)]
    p.prism([(x, y, -.02) for x, y in pts], (0, 0, .04), "leather")
    for sg, z0 in ((1, .02), (-1, -.028)):
        rim_poly(p, pts, .026, .008, z0, "rim")
        p.box((-.014, -.15 if False else -.14, z0), (.014, .13, z0 + .008), "band")                      # senkrechtes Eisenband
        p.box((-.1, .08, z0), (.1, .105, z0 + .008), "band")                                               # Querband oben
        boss(p, 0, .01, 0, [(.02, .062), (.032, .052), (.046, .03), (.052, .014)] if sg > 0 else [(.02, .062), (.032, .052), (.046, .03), (.052, .014)], .035, sg)
        for q in range(6):
            a = 2 * math.pi * q / 6
            cx, cy = .052 * math.cos(a), .01 + .052 * math.sin(a)
        for x, y in [(-.085, .117), (.085, .117), (-.085, .092), (.085, .092), (0, -.1), (0, -.13), (0, .06)]:
            p.box((x - .007, y - .007, z0 + .004), (x + .007, y + .007, z0 + .012), "rivet")
    p.prism([(-.09, -.02, .018), (-.07, -.005, .018), (.05, -.1, .018), (.035, -.115, .018)], (0, 0, .003), "cut")
    return [p]


# Fuss der Stacheln (#1355): Der Fuss lag bei .15 und damit .012 ausserhalb des Reifs (Ecke des Reifs bei .1384), die Stacheln
# schwebten. Jetzt liegt der Fussring im Eisen (Plattenecke bei .13, Plattenhalbdicke .015); Spitze bleibt bei .21.
STACHEL_FUSS = .118
STACHEL_HALB = .02


def stachel_fuesse(fuss=None, halb=None):
    """Rechnerische Probe: Ueberstand der Fussring-Ecken (Spiel-Achsen) ueber die Platte, je Stachel; <= 0 heisst innen.
    Gleiche Formel wie Part.spike; Platte = Achteck Eckenradius .13 (Phase 22.5 Grad), z +-.015."""
    fuss = STACHEL_FUSS if fuss is None else fuss
    halb = STACHEL_HALB if halb is None else halb
    ap = .13 * math.cos(math.radians(22.5))                                                       # Kanten-Abstand des Achtecks
    out = []
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        axis = (math.cos(a), math.sin(a), 0.0)
        side = (-axis[2], 0.0, axis[0]); sl = math.hypot(side[0], side[2]); side = tuple(c / sl for c in side)
        up = (side[1] * axis[2] - side[2] * axis[1], side[2] * axis[0] - side[0] * axis[2], side[0] * axis[1] - side[1] * axis[0])
        worst = -9.0
        for j in range(4):
            t = math.pi / 4 + 2 * math.pi * j / 4
            q = [fuss * axis[i] + side[i] * halb * math.cos(t) + up[i] * halb * math.sin(t) for i in range(3)]
            over = abs(q[2]) - .015                                                                # Platte z +-.015
            for m in range(8):                                                                     # acht Kanten des Achtecks
                nrm = math.radians(45 * m)
                over = max(over, q[0] * math.cos(nrm) + q[1] * math.sin(nrm) - ap)
            worst = max(worst, over)
        out.append(worst)
    return out


def back_straps(p):
    """Rueckseite von Schild B (#1355): Unterarmriemen als Bogen mit Laschen und Nieten, Schnalle, Handgriff auf zwei Boecken."""
    zp = -.015                                                                                   # Rueckseite der Platte
    t, y0, y1 = .007, .015, .05
    xs = [-.07 + .0175 * i for i in range(9)]
    zin = lambda x: zp - .045 * (1 - (x / .07) ** 2)
    for xa, xb in zip(xs, xs[1:]):                                                               # Bogen aus acht Stuecken
        p.prism([(xa, y0, zin(xa)), (xb, y0, zin(xb)), (xb, y0, zin(xb) - t), (xa, y0, zin(xa) - t)], (0, y1 - y0, 0), "strap")
    for xa, xb in ((-.088, -.07), (.07, .088)):                                                  # Laschen flach auf der Platte
        p.prism([(xa, y0, zp), (xb, y0, zp), (xb, y0, zp - t), (xa, y0, zp - t)], (0, y1 - y0, 0), "strap")
    for y in (.022, .043):                                                                       # Nieten links
        p.box((-.085, y - .005, zp - t), (-.073, y + .005, zp - t - .004), "rivet")
    x0, x1, zb = .074, .088, zp - t                                                              # Schnalle rechts: Rahmen und Dorn
    p.box((x0, y0 - .002, zb), (x1, y0 + .003, zb - .005), "rivet")
    p.box((x0, y1 - .003, zb), (x1, y1 + .002, zb - .005), "rivet")
    p.box((x0, y0 + .003, zb), (x0 + .004, y1 - .003, zb - .005), "rivet")
    p.box((x1 - .004, y0 + .003, zb), (x1, y1 - .003, zb - .005), "rivet")
    p.box((x0 + .004, (y0 + y1) / 2 - .002, zb), (x1 - .004, (y0 + y1) / 2 + .002, zb - .008), "rivet")
    gy, gz, r = -.055, -.04, .012                                                                # Handgriff: Wicklung zwischen zwei Boecken
    p.prism([(-.046, gy + r * math.cos(math.radians(22.5 + 45 * k)), gz + r * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)], (.092, 0, 0), "wrap")
    for sx in (-1, 1):
        xa, xb = sorted((sx * .046, sx * .058))
        p.box((xa, gy - .015, zp), (xb, gy + .015, gz - r - .004), "band")


def build_sb():
    p = Part("shieldB", (0, 0, 0), rects_from_pixels(shield_atlas()[0], TEX))
    n = 8
    oct_ = lambda r, ph=22.5: [(r * math.cos(math.radians(ph + 45 * k)), r * math.sin(math.radians(ph + 45 * k))) for k in range(n)]
    p.prism([(x, y, -.015) for x, y in oct_(.13)], (0, 0, .03), "plate")
    for k in range(n):                                                                             # Zacken an den Ecken (einmal, frueher doppelt)
        a = math.radians(22.5 + 45 * k)
        bx, by = STACHEL_FUSS * math.cos(a), STACHEL_FUSS * math.sin(a)
        p.spike((bx, by, 0), (.21 * math.cos(a), .21 * math.sin(a), 0), STACHEL_HALB, "rim", 4)
    rim_poly(p, oct_(.13), .028, .008, -.023, "rim")                                               # Reif auch hinten
    back_straps(p)
    z0 = .015
    rim_poly(p, oct_(.13), .028, .008, z0, "rim")
    for k in range(n):
        a = math.radians(45 * k)
        x, y = .088 * math.cos(a), .088 * math.sin(a)
        p.box((x - .008, y - .008, z0 + .002), (x + .008, y + .008, z0 + .011), "rivet")
    boss(p, 0, 0, 0, [(.015, .07), (.03, .056), (.052, .034), (.075, .018)], .06, 1)
    for k in range(4):                                                                             # vier Speichen vom Buckel
        a = math.radians(45 + 90 * k)
        p.prism([(.07 * math.cos(a) - .008 * math.sin(a), .07 * math.sin(a) + .008 * math.cos(a), z0), (.07 * math.cos(a) + .008 * math.sin(a), .07 * math.sin(a) - .008 * math.cos(a), z0),
                 (.118 * math.cos(a) + .008 * math.sin(a), .118 * math.sin(a) - .008 * math.cos(a), z0), (.118 * math.cos(a) - .008 * math.sin(a), .118 * math.sin(a) + .008 * math.cos(a), z0)], (0, 0, .006), "band")
    return [p]


BUILD = {"HuntersBootsA": (build_a, boots_atlas), "HuntersBootsB": (build_b, boots_atlas),
         "ParryShieldA": (build_sa, shield_atlas), "ParryShieldB": (build_sb, shield_atlas)}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, nur = args[0], args[1:] or list(BUILD)
    mdir = os.path.join(out, "modelle"); os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in nur:
        maker, atlas = BUILD[name]
        rects, arr = atlas()
        img = save_image(name, arr, os.path.join(mdir, datei(name) + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in maker()]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, datei(name) + ".glb"))
        lo, hi = extent(objs)
        print(f"MODELL {name} Dreiecke {sum(len(o.data.polygons) for o in objs)} Masse x {hi[0]-lo[0]:.3f} y {hi[1]-lo[1]:.3f} z {hi[2]-lo[2]:.3f}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
