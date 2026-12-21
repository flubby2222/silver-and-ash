"""Runde 6 (Issue #1345): Aschenherz nach der Anatomie des menschlichen Herzens als NEUE FORM (Variante `AshenHeartAnat`,
das angenommene Herz aus gegenstaende3.py bleibt unveraendert). Anders als dort: Kammern mit Laengsfurche vorn und hinten
(rechte Kammer flacher, linke Kammer rund bis zur Spitze), Kranzfurche, rechter Vorhof mit Herzohr, linkes Herzohr,
linker Vorhof hinten mit vier Lungenvenen, Aorta mit Bogen und drei Abgaengen, Lungenarterie mit Teilung, obere und
untere Hohlvene; die Glutadern sind die Herzkranzgefaesse (RCA, LAD, Ramus circumflexus, Randaeste, hintere
Absteigende) und folgen den Furchen.

Aufruf:  blender --background --python tools/models/gegenstaende6.py -- <Ordner> [AshenHeartAnat#Bild]
Koordinaten: Spiel-Achsen (x seitlich, +x = linke Seite des Patienten = rechts im Bild von vorn, y oben, z vorn), Meter.
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
import gegenstaende3 as g3  # noqa: E402
from psx import V, Part, rects_from_pixels, save_image, export_material, export_glb, tube  # noqa: E402
from beute_modelle import TEX, extent  # noqa: E402

L = 0.17                      # Laenge der Kammern (Basis bis Spitze)
BASE = np.array([0.0, 0.092, 0.0])
TILT, FWD = math.radians(31), math.radians(14)
AX = np.array([math.sin(TILT), -math.cos(TILT) * math.cos(FWD), math.sin(FWD)])
AX /= np.linalg.norm(AX)
E_ANT = np.array([0, 0, 1.0]) - AX * AX[2]
E_ANT /= np.linalg.norm(E_ANT)
E_LEFT = np.cross(E_ANT, AX)
N = 18
PHASE0 = 15.0
PROFILE_H = [0, .1, .3, .5, .7, .85, .95, 1.0]
PROFILE_S = [.9, 1.0, .98, .87, .67, .42, .19, .03]
W, D = .056, .045


def mult(phi):
    """Furchen: vorn bei 75 Grad, hinten bei 235 Grad; rechte Kammer (75..235) etwas flacher."""
    def dip(c, s=17):
        d = (phi - c + 180) % 360 - 180
        return math.exp(-(d / s) ** 2)
    rv = .5 * (1 + math.tanh((((phi - 75) % 360) - 8) / 10)) * .5 * (1 + math.tanh((160 - 8 - ((phi - 75) % 360)) / 10))
    return 1 - .17 * dip(75) - .17 * dip(235) - .1 * rv


def vs(hf, phi, k=1.0):
    """Punkt auf der Kammerflaeche: hf 0..1 (Basis..Spitze), phi in Grad (0 = links, 90 = vorn)."""
    s = float(np.interp(hf, PROFILE_H, PROFILE_S))
    sh = .012 * math.sin(math.pi * min(1, hf * 1.1)) + .018 * hf ** 2          # Spitze nach links verschoben
    c = BASE + AX * (L * hf) + E_LEFT * sh
    m = mult(phi) * s * k
    a = math.radians(phi)
    return c + E_LEFT * (W * m * math.cos(a)) + E_ANT * (D * m * math.sin(a))


def v3(a):
    return V(float(a[0]), float(a[1]), float(a[2]))


def ring_around(c, ax, r, n=8, up=(0, 0, 1)):
    ax = np.array(ax, float); ax /= np.linalg.norm(ax)
    e1 = np.cross(ax, up); e1 /= np.linalg.norm(e1)
    e2 = np.cross(ax, e1)
    return [v3(np.array(c) + r * (math.cos(2 * math.pi * k / n + .4) * e1 + math.sin(2 * math.pi * k / n + .4) * e2)) for k in range(n)]


def blob(p, rect, pts, radii, n=8, cap=True):
    """Gerundeter Koerper entlang einer Mittellinie (Punkte, Radien), gewoelbt an beiden Enden."""
    rings = []
    for i, (c, r) in enumerate(zip(pts, radii)):
        a = np.array(pts[min(i + 1, len(pts) - 1)]) - np.array(pts[max(i - 1, 0)])
        rings.append(ring_around(c, a, r, n))
    p.loft(rings, rect, cap_start=cap, cap_end=cap)


def vessel(p, pts, w, rect="stump", end_flat=True, w_end=None):
    cs = [V(*q) for q in pts]
    ws = np.linspace(w, w_end if w_end else w, len(cs))
    rr = tube(cs, [(float(x), float(x), float(x)) for x in ws], 8, V(0, 0, 1))
    p.loft(rr, rect, cap_start=False, cap_end=True, flat_end=end_flat)


def build_heart_anat():
    p = Part("heart", (0, 0, 0), rects_from_pixels(g3.heart_atlas()[0], TEX))
    # Kammern
    rings = []
    for hf in [0, .06, .14, .26, .4, .55, .7, .83, .93, 1.0]:
        ring = []
        for k in range(N):
            phi = PHASE0 + 360.0 * k / N
            ring.append(v3(vs(hf, phi)))
        rings.append(ring)
    p.loft(rings, "crust", cap_start=True, cap_end=True)
    # rechter Vorhof (links im Bild) mit Herzohr, linkes Herzohr, linker Vorhof hinten
    blob(p, "crust", [(-.052, .146, -.004), (-.052, .118, -.004), (-.05, .086, -.002), (-.048, .056, .0)], [.014, .028, .033, .022])
    blob(p, "crust", [(-.046, .112, .03), (-.03, .122, .05), (-.01, .124, .058)], [.017, .015, .006])       # rechtes Herzohr
    blob(p, "crust", [(.03, .105, .048), (.054, .098, .06), (.072, .08, .056), (.076, .062, .04)], [.009, .012, .01, .004])  # linkes Herzohr
    blob(p, "crust", [(.012, .13, -.044), (.012, .108, -.046), (.012, .082, -.04)], [.026, .036, .03], n=10)  # linker Vorhof
    # Lungenvenen (hinten, je zwei je Seite)
    for (a, b) in [((-.03, .112, -.054), (-.085, .122, -.06)), ((-.03, .088, -.05), (-.086, .09, -.058)),
                   ((.052, .112, -.054), (.098, .12, -.06)), ((.052, .088, -.05), (.1, .088, -.058))]:
        vessel(p, [a, tuple((np.array(a) + np.array(b)) / 2), b], .009)
    # Aorta: Wurzel, Aufsteigende, Bogen nach hinten links, Absteigende; drei Abgaenge
    ao = [(-.014, .092, .006), (-.016, .124, .004), (-.012, .156, -.004), (.008, .182, -.014), (.046, .184, -.024), (.082, .162, -.03), (.092, .128, -.032), (.092, .098, -.032)]
    vessel(p, ao, .0215)
    for x, z, h in [(-.002, -.008, .03), (.02, -.012, .028), (.044, -.018, .026)]:
        y = .192 if x < .03 else .192
        vessel(p, [(x, y - .008, z), (x - .004, y + h * .5, z), (x - .008, y + h, z)], .0075, w_end=.0065)
    # Lungenarterie (vor der Aorta, links davon) mit Teilung
    vessel(p, [(.014, .092, .042), (.024, .122, .04), (.034, .148, .026), (.04, .16, .006)], .0178)
    vessel(p, [(.04, .16, .006), (.07, .156, -.02), (.094, .146, -.044)], .0135)                          # linke Lungenarterie
    vessel(p, [(.036, .158, .004), (.0, .15, -.03), (-.04, .146, -.05), (-.07, .142, -.054)], .0135)       # rechte Lungenarterie
    vessel(p, [(.052, .17, -.01), (.054, .176, -.022)], .0042, w_end=.004)                                 # Lig. arteriosum
    # Hohlvenen
    vessel(p, [(-.056, .13, -.004), (-.06, .17, -.008), (-.062, .206, -.01)], .0145)
    vessel(p, [(-.05, .056, -.012), (-.056, .026, -.026), (-.06, .0, -.034)], .017)
    # Glutadern = Herzkranzgefaesse, folgen den Furchen
    def ader(pts, w=.0046):
        cs = [v3(q) for q in pts]
        rr = tube(cs, [(w, w, w)] * len(cs), 4, V(0, 1, 0))
        p.loft(rr, "ember", cap_start=True, cap_end=True)

    def lauf(hs, phis, k=1.04, w=.0046):
        ader([vs(h, ph, k) for h, ph in zip(hs, phis)], w)
    lauf([.06, .16, .3, .45, .6, .75, .88, .96], [74, 74, 75, 75, 75, 75, 75, 80], w=.0052)                  # LAD, vordere Furche
    lauf([.1, .11, .12, .12, .12], [62, 30, -5, -40, -75], w=.0044)                                         # Ramus circumflexus
    lauf([.1, .12, .13, .13, .13, .14, .14], [100, 135, 165, 195, 220, 238, 240], w=.0048)                   # RCA, rechte Kranzfurche
    lauf([.14, .3, .5, .7, .86, .94], [237, 236, 235, 235, 235, 236], w=.0044)                              # hintere Absteigende
    lauf([.12, .24, .38, .52, .64], [-6, -4, -2, 0, 2], w=.0036)                                            # Randast links
    lauf([.14, .3, .46, .62], [162, 158, 154, 150], w=.0036)                                                # Randast rechts
    lauf([.2, .3, .38], [75, 100, 122], w=.0028)                                                            # Diagonalast
    lauf([.2, .3, .4], [75, 52, 36], w=.0028)
    # Aortenwurzel: Kranzgefaess-Ursprung rechts (RCA) und links (Hauptstamm)
    ader([(-.026, .1, .012), vs(.1, 100, 1.04)], .0048)
    ader([(.004, .104, .024), vs(.06, 74, 1.04)], .0048)
    for q in [(.2, 75), (.5, 75), (.13, 195)]:
        c = vs(q[0], q[1], 1.07)
        p.box((c[0] - .0045, c[1] - .0045, c[2] - .004), (c[0] + .0045, c[1] + .0045, c[2] + .004), "glow")
    return [p]


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, nur = args[0], args[1:] or ["AshenHeartAnat"]
    mdir = os.path.join(out, "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for spec in nur:
        name, _, bild = spec.partition("#")
        suffix = ""
        if bild:
            k = int(bild)
            g3.PULSE = g3.pulse(k)
            suffix = "_%02d" % k
        else:
            g3.PULSE = .8
        rects, arr = g3.heart_atlas()
        fn = "ashen_heart_anat" + suffix
        img = save_image(name + suffix, arr, os.path.join(mdir, fn + ".png"))
        mat = export_material(name + suffix, img)
        coll = bpy.data.collections.new(name + suffix)
        bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in build_heart_anat()]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, fn + ".glb"))
        lo, hi = extent(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        print(f"MODELL {name}{suffix} Dreiecke {tris} Masse x {hi[0] - lo[0]:.3f} y {hi[1] - lo[1]:.3f} z {hi[2] - lo[2]:.3f}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
