"""Modelle der acht Gegenstaende (ItemKind) fuer das Bildfenster der Gegenstandskarte (Issue #1345, Teil 2).

Probestueck ausserhalb des Spiels. Je Stueck ein .glb und eine 64 x 64 Textur (nur Farben der Hauptpalette, gebackene
Schattierung wie in beute_modelle.py: Lichtkante oben/links, dunkler Fuss, dunkle Kante rechts) nach <Ordner>/modelle/.
Die Stuecke sind fuer die Seitenansicht (Blick auf die -x-Seite, +z nach rechts) oder die Vorderansicht (x nach rechts)
gebaut, wie es kartenbild.py rendert; die Ansicht steht je Stueck in ANSICHT.

Schub 1: HuntersBoots, IronFlask, SilverRosary, QuickdrawHolster. Schub 2: BladeParry, HuntersEye, Leech, AshenHeart.

Aufruf:  blender --background --python tools/models/gegenstaende.py -- <Ordner> [Name ...]
Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn), Meter.
"""

import math
import os
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from psx import V, Part, rects_from_pixels, save_image, export_material, export_glb, to_game  # noqa: E402
from beute_modelle import (painter, ramp, make_atlas, grid_rects, frustum, circle, TEX, PAL, flat, extent)  # noqa: E402

BRASS = ramp("Messing/Gold", [1, 2, 3, 4, 6])
IRON = ramp("Eisen", [0, 1, 2, 3, 5])
STEEL = ramp("Eisen", [1, 2, 4, 5, 6])
SILVER = ramp("Eisen", [2, 3, 5, 6, 7])
LEATHER = ramp("Holz", [0, 1, 2, 3, 4, 5])
DARKLEATHER = ramp("Holz", [0, 1, 1, 2, 3])
GRIP = ramp("Holz", [0, 0, 1, 2, 3])
BLOOD = ramp("Blutrot", [1, 2, 3, 4, 5])


def circ(cx, cz, y, rx, rz, n=8, phase=22.5):
    return [V(cx + rx * math.cos(math.radians(phase) + 2 * math.pi * k / n), y,
              cz + rz * math.sin(math.radians(phase) + 2 * math.pi * k / n)) for k in range(n)]


def rot_x(p, deg, cy, cz):
    """Drehung um die x-Achse durch (y=cy, z=cz): positive Grad kippen die Oberseite nach hinten (-z)."""
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    y, z = p.y - cy, p.z - cz
    return V(p.x, cy + y * c + z * s, cz - y * s + z * c)


def moved(part, before, fn):
    from psx import G
    for v in part.bm.verts:
        if v not in before:
            g = to_game(v.co)
            v.co = G(fn(V(g.x, g.y, g.z)))


# --- 1. Jaegerstiefel: ein Paar, Spitze nach +z -------------------------------------------------------------------

def boots_atlas():
    names = ["sole", "upper", "cap", "cuff", "strap", "brass", "heel"]
    rects = grid_rects(names)
    p = {"sole": painter(DARKLEATHER, base=.45, top=.1, foot=.0, light=.12),
         "upper": painter(LEATHER, base=.36, top=.3, foot=.25, light=.18, vfun=lambda v: v),
         "cap": painter(LEATHER, base=.5, top=.2, foot=.2, light=.2),
         "cuff": painter(LEATHER, base=.55, top=.2, foot=.1, light=.2, frame=(.1, 1)),
         "strap": painter(DARKLEATHER, base=.6, top=.1, foot=.0, light=.2),
         "brass": painter(BRASS, base=.62, top=.25, foot=.2, light=.2),
         "heel": painter(DARKLEATHER, base=.3, top=.15, foot=.1, light=.1)}
    return rects, make_atlas(rects, p)


def boot(p, dx, dz):
    p.prism([(dx - .05, 0, dz - .12), (dx + .05, 0, dz - .12), (dx + .058, 0, dz + .09), (dx + .042, 0, dz + .172),
             (dx - .042, 0, dz + .172), (dx - .058, 0, dz + .09)], (0, .024, 0), "sole")
    p.box((dx - .048, 0, dz - .12), (dx + .048, .05, dz - .035), "heel")
    y0 = .024
    for ring_set, rect in (([(-.115, .044, .12), (-.03, .05, .15), (.05, .052, .105), (.12, .048, .072), (.165, .036, .05)], "upper"),):
        rings = []
        for z, w, yt in ring_set:
            yc, hh = (y0 + yt) / 2, (yt - y0) / 2 / 0.924
            rings.append([V(dx + w * math.cos(math.radians(22.5) + 2 * math.pi * k / 8), yc + hh * math.sin(math.radians(22.5) + 2 * math.pi * k / 8), dz + z) for k in range(8)])
        p.loft(rings, rect)
    rings = []                                                      # Kappe ueber den Zehen, heller
    for z, w, yt in [(.085, .0535, .09), (.125, .05, .078), (.172, .038, .052)]:
        yc, hh = (y0 - .002 + yt) / 2, (yt - y0 + .002) / 2 / 0.924
        rings.append([V(dx + w * math.cos(math.radians(22.5) + 2 * math.pi * k / 8), yc + hh * math.sin(math.radians(22.5) + 2 * math.pi * k / 8), dz + z) for k in range(8)])
    p.loft(rings, "cap")
    shaft = []                                                      # Schaft: leicht nach vorn geneigt, oben weiter
    for y, rx, rz in [(.11, .050, .054), (.17, .047, .050), (.24, .048, .052), (.30, .054, .058)]:
        shaft.append(circ(dx, dz - .045 + (y - .11) * .06, y, rx, rz))
    p.loft(shaft, "upper")
    zc = dz - .045 + (.30 - .11) * .06
    frustum(p, dx, .295, zc, .066, .335, .072, 8, "cuff", 22.5)    # umgeschlagener Rand
    for y in (.16, .225):                                           # zwei Riemen mit Schnalle
        zr = dz - .045 + (y - .11) * .06
        frustum(p, dx, y, zr, .054, y + .022, .054, 8, "strap", 22.5)
        p.box((dx - .062, y - .004, zr - .014), (dx - .046, y + .026, zr + .014), "brass")


def build_boots():
    p = Part("boots", (0, 0, 0), rects_from_pixels(boots_atlas()[0], TEX))
    boot(p, -.09, -.03)
    boot(p, .10, .035)
    return [p]


# --- 2. Eisenflasche: flache Taschenflasche mit Blutstropfen -------------------------------------------------------

def drop(U, V_):
    d = np.hypot((U - .5) * 1.0, (V_ - .40) * 1.0)
    body = d < .2
    tip = (V_ > .40) & (abs(U - .5) < (.78 - V_) * .5) & (V_ < .78)
    return body | tip


def flask_atlas():
    names = ["face", "rim", "neck", "cap", "rivet"]
    rects = grid_rects(names)
    p = {"face": painter(IRON, base=.55, top=.3, foot=.3, light=.25, frame=(.09, 4), motif=(drop, 3)),
         "rim": painter(STEEL, base=.55, top=.2, foot=.1, light=.2),
         "neck": painter(STEEL, base=.5, top=.3, foot=.1, light=.2),
         "cap": painter(BRASS, base=.6, top=.3, foot=.2, light=.2),
         "rivet": painter(STEEL, base=.8, top=.1, foot=.0, light=.1)}
    rects_px = rects
    arr = make_atlas(rects_px, p)
    # Blutstropfen in Blutrot: motif nutzt Eisenindex, hier nachtraeglich in der Flaeche der Vorderseite ersetzen
    x0, y0, x1, y1 = rects_px["face"]
    U, V_ = np.meshgrid((np.arange(x1 - x0) + .5) / (x1 - x0), (np.arange(y1 - y0) + .5) / (y1 - y0))
    m = drop(U, V_)
    blood = BLOOD[np.clip(np.floor(1 + 3.2 * (1 - np.abs(U - .5) * 2.2) * (V_ * .6 + .4)), 0, 4).astype(int)]
    blood = np.where(((U < .45) & (V_ > .28) & (V_ < .55) & (U > .38))[..., None], BLOOD[4], blood)   # Glanzstreifen
    sub = arr[y0:y1, x0:x1]
    sub[m] = blood[m]
    return rects_px, arr


def build_flask():
    p = Part("flask", (0, 0, 0), rects_from_pixels(flask_atlas()[0], TEX))
    face = lambda n: "face" if n.x < -.5 or n.x > .5 else "rim"
    poly = lambda x, s=0: [(x, y, z) for z, y in
                           [(-.05 + s, 0 + s), (.05 - s, 0 + s), (.075 - s, .03 + s), (.075 - s, .13 - s), (.05 - s, .165 - s),
                            (-.05 + s, .165 - s), (-.075 + s, .13 - s), (-.075 + s, .03 + s)]]
    p.prism(poly(-.026), (.052, 0, 0), "rim")
    p.prism(poly(-.034, .012), (.008, 0, 0), face)                  # aufgesetzte Platten vorn und hinten
    p.prism(poly(.026, .012), (.008, 0, 0), face)
    frustum(p, 0, .165, 0, .03, .19, .028, 8, "neck", 22.5)         # Hals
    frustum(p, 0, .19, 0, .037, .205, .037, 8, "rim", 22.5)         # Wulst
    frustum(p, 0, .205, 0, .033, .245, .029, 8, "cap", 22.5)        # Messingkappe
    for z in (-.062, .062):
        for y in (.045, .125):
            p.box((-.036, y - .006, z - .006), (-.026, y + .006, z + .006), "rivet")
    return [p]


# --- 3. Silberner Rosenkranz: flache Kette mit Perlen, Anhaenger nach rechts (Vorderansicht, x nach rechts) -------------

def rosary_atlas():
    names = ["silver", "cross", "bigbead", "gem", "cord"]
    rects = grid_rects(names)
    p = {"silver": painter(SILVER, base=.62, top=.3, foot=.25, light=.2),
         "bigbead": painter(SILVER, base=.7, top=.3, foot=.2, light=.25),
         "cross": painter(SILVER, base=.72, top=.25, foot=.2, light=.25, frame=(.12, 3)),
         "gem": painter(BLOOD, base=.6, top=.3, foot=.1, light=.3),
         "cord": painter(IRON, base=.4, top=.1, foot=.0, light=.1)}
    return rects, make_atlas(rects, p)


def bead(p, cx, cy, cz, r, rect, n=6):
    frustum(p, cx, cy, cz, r, cy + r * .9, 0, n, rect)
    frustum(p, cx, cy, cz, r, cy - r * .9, 0, n, rect)


def build_rosary():
    p = Part("rosary", (0, 0, 0), rects_from_pixels(rosary_atlas()[0], TEX))
    a, b, cx, cy, n = .115, .062, -.07, .07, 22                     # Schlaufe: Ellipse in der x-y-Ebene
    for k in range(n):
        t = 2 * math.pi * k / n
        x, y = cx + a * math.cos(t), cy + b * math.sin(t)
        if k == 0:
            continue                                                 # dort setzt der Anhaenger an
        bead(p, x, y, 0, .0105, "silver")
    ex = cx + a                                                      # Anhaenger: grosse Perle, drei kleine, Medaillon, Kreuz
    bead(p, ex, cy, 0, .0135, "bigbead")
    for i in range(3):
        bead(p, ex + .026 + i * .021, cy, 0, .009, "silver")
    mx = ex + .026 + 2 * .021 + .027
    p.prism([(mx + .018 * math.cos(2 * math.pi * k / 8 + .39), cy + .018 * math.sin(2 * math.pi * k / 8 + .39), -.005)
             for k in range(8)], (0, 0, .01), "bigbead")
    p.box((mx - .004, cy - .004, -.0075), (mx + .004, cy + .004, .0075), "gem")
    kx = mx + .022                                                   # Kreuz, liegend in der Ebene (Laengsbalken nach rechts)
    p.box((kx, cy - .008, -.007), (kx + .09, cy + .008, .007), "cross")
    p.box((kx + .052, cy - .038, -.007), (kx + .068, cy + .038, .007), "cross")      # Querbalken
    for y0, y1 in ((cy - .042, cy - .03), (cy + .03, cy + .042)):                    # verbreiterte Enden
        p.box((kx + .046, y0, -.007), (kx + .074, y1, .007), "cross")
    p.box((kx + .084, cy - .018, -.007), (kx + .098, cy + .018, .007), "cross")
    p.box((kx + .056, cy - .006, .007), (kx + .064, cy + .006, .011), "gem")
    return [p]


# --- 4. Schnellzieh-Holster: Guertelstueck, Tasche, Pistolengriff (Seitenansicht, +z nach rechts) ---------------------

def holster_atlas():
    names = ["belt", "pouch", "grip", "brass", "iron", "strap"]
    rects = grid_rects(names)
    p = {"belt": painter(DARKLEATHER, base=.6, top=.2, foot=.1, light=.2, frame=(.07, 0)),
         "pouch": painter(LEATHER, base=.5, top=.25, foot=.2, light=.2, frame=(.06, 1)),
         "grip": painter(GRIP, base=.45, top=.25, foot=.2, light=.2, stripes=(6, .12)),
         "brass": painter(BRASS, base=.62, top=.25, foot=.2, light=.2),
         "iron": painter(IRON, base=.6, top=.25, foot=.2, light=.2),
         "strap": painter(DARKLEATHER, base=.6, top=.2, foot=.1, light=.2, frame=(.1, 2))}
    return rects, make_atlas(rects, p)


def holster_stueck(p, tilt):
    """Pistole (Form wie assets/models/pistol: langer Lauf, nach hinten abfallender Griff) in Lederhuelle, Lauf nach +z.
    tilt: Grad, mit denen Pistole samt Huelle um den Aufhaenger gekippt wird (negativ = Muendung nach unten)."""
    pl = lambda x, pts: [(x, y, z) for z, y in pts]
    before = set(p.bm.verts)
    p.box((-.011, -.011, .0), (.011, .011, .19), "iron")                                   # Lauf (steckt in der Huelle)
    grip = [(.03, .03), (-.03, .032), (-.075, .02), (-.108, -.02), (-.104, -.082), (-.078, -.086), (-.046, -.03), (.03, -.012)]
    p.prism(pl(-.012, grip), (.024, 0, 0), "grip")                                         # Schaft mit Griff
    p.box((-.014, -.092, -.11), (.014, -.076, -.072), "brass")                             # Griffkappe
    p.box((-.006, .03, -.058), (.006, .062, -.03), "iron")                                 # Hahn
    p.box((-.006, -.03, -.02), (.006, -.018, .02), "iron")                                 # Abzugsbuegel
    sheath = [(-.012, .036), (.2, .03), (.22, .0), (.2, -.03), (-.012, -.034)]
    p.prism(pl(-.02, sheath), (.04, 0, 0), "pouch")                                        # Huelle folgt Lauf und Rahmen
    p.prism(pl(-.024, [(-.012, .036), (.03, .035), (.03, -.033), (-.012, -.034)]), (.004, 0, 0), "belt")  # Mundstueck, dunkler
    p.box((-.024, -.034, .2), (.02, .034, .23), "iron")                                    # Ortband
    p.box((-.024, -.006, .09), (-.02, .006, .12), "brass")                                 # Niete
    moved(p, before, lambda q: rot_x(q, tilt, .0, .0))


def build_holster(tilt=0, name="holster"):
    """Guertelholster, Seitenansicht (+z rechts): Pistole liegt in Lederhuelle am Guertel (oben), Griff ragt nach hinten heraus."""
    p = Part(name, (0, 0, 0), rects_from_pixels(holster_atlas()[0], TEX))
    p.box((-.014, .1, -.12), (.024, .15, .25), "belt")                                     # Guertel
    p.box((-.019, .106, .2), (-.014, .144, .235), "brass")                                 # Schnalle
    if tilt == 0:
        for z in (.02, .16):                                                               # zwei Schlaufen
            p.box((-.026, .036, z - .014), (.032, .106, z + .014), "strap")
    else:
        p.box((-.026, .0, -.03), (.032, .106, -.002), "strap")                             # eine Schlaufe zur drehenden Huelle
    holster_stueck(p, tilt)
    return [p]


BUILD = {
    "HuntersBoots": (build_boots, boots_atlas),
    "IronFlask": (build_flask, flask_atlas),
    "SilverRosary": (build_rosary, rosary_atlas),
    "QuickdrawHolster": (build_holster, holster_atlas),
    "QuickdrawHolsterB": (lambda: build_holster(-40, "holsterb"), holster_atlas),
}
ANSICHT = {"HuntersBoots": "seite", "IronFlask": "seite", "SilverRosary": "front", "QuickdrawHolster": "seite"}


def datei(name):
    """ItemKind-Name -> Dateiname wie unter assets/models (HuntersBoots -> hunters_boots)."""
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, nur = args[0], args[1:]
    mdir = os.path.join(out, "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, (maker, atlas) in BUILD.items():
        if nur and name not in nur:
            continue
        rects, arr = atlas()
        img = save_image(name, arr, os.path.join(mdir, datei(name) + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in maker()]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, datei(name) + ".glb"))
        lo, hi = extent(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        used = {tuple(c) for c in arr.reshape(-1, 3).astype(int)}
        print(f"MODELL {name} Dreiecke {tris} Masse x {hi[0] - lo[0]:.3f} y {hi[1] - lo[1]:.3f} z {hi[2] - lo[2]:.3f} Farben {len(used)}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
