"""Modelle der Gegenstaende (ItemKind) fuer das Bildfenster der Gegenstandskarte (Issue #1345, Teil 2; die Garnspule
"Red Thread" kam mit #1830).

Probestueck ausserhalb des Spiels. Je Stueck ein .glb und eine 64 x 64 Textur (nur Farben der Hauptpalette, gebackene
Schattierung wie in beute_modelle.py: Lichtkante oben/links, dunkler Fuss, dunkle Kante rechts) nach <Ordner>/modelle/.
Die Stuecke sind fuer die Seitenansicht (Blick auf die -x-Seite, +z nach rechts) oder die Vorderansicht (x nach rechts)
gebaut, wie es kartenbild.py rendert; die Ansicht steht je Stueck in ANSICHT.

Schub 1: HuntersBoots, IronFlask, SilverRosary, QuickdrawHolster. Schub 2: BladeParry, HuntersEye, Leech, AshenHeart.
Dazu RedThread (#1830).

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
from psx import V, G, Part, rects_from_pixels, save_image, export_material, export_glb, to_game  # noqa: E402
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

BOOT = ramp("Holz", [1, 2, 3, 4, 4])          # Stiefelleder: nur die mittleren Stufen, kein Goldton


def boots_atlas():
    """Leder in drei Toenen (Schaft dunkel, Stulpe heller, Sohle am dunkelsten); Metall nur an der Schnalle."""
    names = ["sole", "upper", "cap", "cuff", "strap", "brass", "heel", "seam"]
    rects = grid_rects(names)
    p = {"sole": painter(DARKLEATHER, base=.3, top=.1, foot=.0, light=.1),
         "upper": painter(BOOT, base=.34, top=.28, foot=.22, light=.16, vfun=lambda v: v),
         "cap": painter(BOOT, base=.4, top=.2, foot=.2, light=.2),
         "cuff": painter(BOOT, base=.56, top=.2, foot=.1, light=.18, frame=(.1, 1)),
         "strap": painter(DARKLEATHER, base=.5, top=.1, foot=.0, light=.15),
         "brass": painter(STEEL, base=.5, top=.25, foot=.2, light=.2),
         "heel": painter(DARKLEATHER, base=.25, top=.15, foot=.1, light=.1, stripes=(4, .1)),
         "seam": painter(DARKLEATHER, base=.1, top=.0, foot=.0, light=.0)}
    return rects, make_atlas(rects, p)


def boot(p, dx, dz):
    """Hoher Reitstiefel: dicke Sohle mit Rand, hoher Blockabsatz, runde Spitze, gerader Schaft, umgeschlagene Stulpe, Rueckennaht."""
    p.prism([(dx - .052, 0, dz - .12), (dx + .052, 0, dz - .12), (dx + .06, 0, dz + .09), (dx + .044, 0, dz + .178),
             (dx - .044, 0, dz + .178), (dx - .06, 0, dz + .09)], (0, .022, 0), "sole")
    p.box((dx - .05, .022, dz - .118), (dx + .05, .072, dz - .035), "heel")           # Blockabsatz
    p.box((dx - .054, 0, dz - .122), (dx + .054, .012, dz - .03), "sole")             # untere Lage des Absatzes breiter
    y0 = .022
    rings = []
    for z, w, yt in [(-.11, .046, .11), (-.03, .05, .15), (.05, .054, .105), (.12, .05, .075), (.172, .036, .05)]:
        yc, hh = (y0 + yt) / 2, (yt - y0) / 2 / 0.924
        rings.append([V(dx + w * math.cos(math.radians(22.5) + 2 * math.pi * k / 8), yc + hh * math.sin(math.radians(22.5) + 2 * math.pi * k / 8), dz + z) for k in range(8)])
    p.loft(rings, "cap")                                                              # Fuss mit runder Kappe (etwas heller)
    shaft = []
    for y, rx, rz in [(.1, .05, .056), (.17, .047, .05), (.25, .048, .05), (.33, .052, .054)]:
        shaft.append(circ(dx, dz - .045 + (y - .11) * .03, y, rx, rz))
    p.loft(shaft, "upper")
    zc = dz - .045 + (.33 - .11) * .03
    frustum(p, dx, .32, zc, .056, .38, .074, 8, "cuff", 22.5)                         # ausgestellte, umgeschlagene Stulpe
    p.box((dx - .007, .1, dz - .102), (dx + .007, .35, dz - .092), "seam")             # Naht hinten
    p.box((dx - .048, .335, zc + .06), (dx + .048, .345, zc + .066), "seam")           # Stulpenkante vorn
    zr = dz - .045 + (.2 - .11) * .03                                                  # Riemen unter dem Knie, Schnalle aussen
    frustum(p, dx, .2, zr, .054, .222, .054, 8, "strap", 22.5)
    p.box((dx - .064, .198, zr - .012), (dx - .052, .226, zr + .012), "brass")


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


def abnutzen(arr, rect, seed, dichte=1.0):
    """Abgenutztes Metall: kurze dunkle Kratzer, helle Schrammen an Kanten, matte Dellen (nur Palettenstufen, ohne Koernung)."""
    x0, y0, x1, y1 = rect
    sub = arr[y0:y1, x0:x1]
    h, w = sub.shape[:2]
    rng = np.random.default_rng(seed)
    dunkel, hell, mat = IRON[0], STEEL[3], IRON[1]
    for _ in range(int(7 * dichte)):                                  # Kratzer: kurze Striche
        x, y = rng.integers(3, w - 3), rng.integers(3, h - 3)
        dx, dy = rng.choice([-1, 1]), rng.choice([0, 1])
        for k in range(rng.integers(3, 7)):
            if 0 <= x + dx * k < w and 0 <= y + dy * k < h:
                sub[y + dy * k, x + dx * k] = dunkel
    for _ in range(int(1 * dichte)):                                  # Dellen: kleine matte Flecken mit heller Kante
        cx, cy = rng.integers(5, w - 5), rng.integers(5, h - 5)
        r = rng.integers(2, 4)
        sub[cy - r:cy + r, cx - r:cx + r] = mat
        sub[cy - r, cx - r:cx + r] = hell
    for _ in range(int(4 * dichte)):                                  # Schrammen: helle Striche
        x, y = rng.integers(3, w - 5), rng.integers(3, h - 3)
        sub[y, x:x + rng.integers(2, 5)] = hell


def flask_atlas():
    names = ["face", "rim", "neck", "cap", "rivet"]
    rects = grid_rects(names)
    p = {"face": painter(IRON, base=.55, top=.3, foot=.3, light=.25, frame=(.09, 4)),
         "rim": painter(STEEL, base=.55, top=.2, foot=.1, light=.2),
         "neck": painter(STEEL, base=.5, top=.3, foot=.1, light=.2),
         "cap": painter(BRASS, base=.6, top=.3, foot=.2, light=.2),
         "rivet": painter(STEEL, base=.8, top=.1, foot=.0, light=.1)}
    rects_px = rects
    arr = make_atlas(rects_px, p)
    abnutzen(arr, rects_px["face"], seed=3)
    abnutzen(arr, rects_px["rim"], seed=5, dichte=.5)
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


def cross_box(p, x0, x1, top, y0, y1, rect, hz=.007, z=0.0):
    """Quader des haengenden Kreuzes: y0/y1 sind Abstaende unter der Oberkante `top` (positiv nach unten)."""
    p.box((x0, top - y1, z - hz), (x1, top - y0, z + hz), rect)


def build_rosary():
    """Rosenkranz aufrecht haengend (Issue #1588): Schlaufe oben (unten zum Medaillon spitzer als oben, wie eine haengende
    Kette), darunter drei Perlen, Medaillon und ein Kreuz mit dem Querbalken im oberen Drittel. Vorher lag er quer."""
    p = Part("rosary", (0, 0, 0), rects_from_pixels(rosary_atlas()[0], TEX))
    a, b, n = .115, .062, 22                                        # Schlaufe: halbe Hoehe, halbe Breite, Perlen
    tief = .016                                                      # Woelbung in z, damit er von der Seite kein Strich ist

    def loop_point(k):
        t = 2 * math.pi * k / n                                      # t = 0 unten (Medaillon), t = pi oben
        return V(b * math.sin(t) * (1 - .18 * math.cos(t)), a - a * math.cos(t), tief * math.cos(2 * t))

    pts = [loop_point(k) for k in range(n)]
    for k in range(1, n):
        bead(p, pts[k].x, pts[k].y, pts[k].z, .0105, "silver")
    rings = []                                                       # Kette: geschlossener Ring durch alle Perlen
    for k in range(n):
        along = (pts[(k + 1) % n] - pts[k - 1]).normalized()
        side = along.cross(V(0, 0, 1)).normalized()
        up = side.cross(along).normalized()
        rings.append([pts[k] + side * (.0035 * math.cos(math.pi / 4 + math.pi / 2 * i))
                      + up * (.0035 * math.sin(math.pi / 4 + math.pi / 2 * i)) for i in range(4)])
    p.loft(rings, "cord", closed=True)

    z = tief                                                         # der Anhaenger haengt am tiefsten Punkt
    bead(p, 0, 0, z, .0135, "bigbead")
    for i in range(3):
        bead(p, 0, -.026 - i * .021, z, .009, "silver")
    my = -.026 - 2 * .021 - .027
    p.prism([(.018 * math.cos(2 * math.pi * k / 8 + .39), my + .018 * math.sin(2 * math.pi * k / 8 + .39), z - .005)
             for k in range(8)], (0, 0, .01), "bigbead")
    p.box((-.004, my - .004, z - .0075), (.004, my + .004, z + .0075), "gem")
    p.box((-.0028, my, z - .0028), (.0028, 0, z + .0028), "cord")    # Kette von der grossen Perle ins Medaillon
    top = my - .015                                                  # das Kreuz beginnt im Medaillon
    cross_box(p, -.008, .008, top, 0, .098, "cross", z=z)            # Laengsbalken
    cross_box(p, -.038, .038, top, .030, .046, "cross", z=z)         # Querbalken im oberen Drittel
    for x0, x1 in ((-.042, -.030), (.030, .042)):                    # verbreiterte Enden
        cross_box(p, x0, x1, top, .024, .052, "cross", z=z)
    cross_box(p, -.014, .014, top, .086, .100, "cross", z=z)         # Fuss
    cross_box(p, -.004, .004, top, .032, .044, "gem", hz=.011, z=z)  # Stein in der Kreuzmitte, beidseitig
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
    p.box((-.024, -.034, .1), (-.02, .034, .108), "belt")                                  # Naht der Huelle
    p.prism(pl(-.024, [(-.05, .036), (.012, .04), (.012, -.04), (-.05, -.038)]), (.004, 0, 0), "strap")  # Klappenriemen ueber dem Rahmen
    p.box((-.026, -.012, -.03), (-.02, .012, -.014), "brass")                              # Druckknopf am Riemen
    moved(p, before, lambda q: rot_x(q, tilt, .0, .0))


def build_holster(tilt=0, name="holster"):
    """Guertelholster, Seitenansicht (+z rechts): Pistole liegt in Lederhuelle am Guertel (oben), Griff ragt nach hinten heraus."""
    p = Part(name, (0, 0, 0), rects_from_pixels(holster_atlas()[0], TEX))
    p.box((-.014, .1, -.12), (.024, .15, .25), "belt")                                     # Guertel
    p.box((-.019, .106, .2), (-.014, .144, .235), "brass")                                 # Schnalle
    p.box((-.026, .034, .02), (.032, .106, .15), "strap")                                  # breite Guertelschlaufe, auf die Huelle genaeht
    p.box((-.03, .034, .02), (-.026, .106, .15), "belt")                                   # Naht-/Randstreifen der Schlaufe
    holster_stueck(p, tilt)
    return [p]


# --- Schub 2 -------------------------------------------------------------------------------------------------------
# Alle vier in der Vorderansicht (x rechts, y oben), flach in z, Einzelheiten auf beiden Seiten (z = +-).

def rz(deg, cx, cy):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return lambda q: V(cx + (q.x - cx) * c - (q.y - cy) * s, cy + (q.x - cx) * s + (q.y - cy) * c, q.z)


def xy(z, pts):
    return [(x, y, z) for x, y in pts]


def both(fn):
    """Einzelheit vorn und hinten (z = -1, +1), damit sie in jeder Blickrichtung sichtbar ist."""
    for sg in (-1, 1):
        fn(sg)


# --- 5. Klingen-Parade: breite Parierklinge mit Fangzinken ---------------------------------------------------------

def parry_atlas():
    names = ["blade", "fuller", "guard", "grip", "gem", "pommel"]
    rects = grid_rects(names)
    p = {"blade": painter(STEEL, base=.62, top=.28, foot=.15, light=.25),
         "fuller": painter(IRON, base=.45, top=.2, foot=.0, light=.1),
         "guard": painter(ramp("Eisen", [0, 1, 2, 3, 4]), base=.6, top=.28, foot=.2, light=.22, frame=(.08, 0)),
         "grip": painter(GRIP, base=.45, top=.25, foot=.2, light=.2, stripes=(5, .14)),
         "gem": painter(BLOOD, base=.6, top=.3, foot=.1, light=.3),
         "pommel": painter(BRASS, base=.6, top=.25, foot=.2, light=.2)}
    return rects, make_atlas(rects, p)


def build_parry():
    p = Part("parry", (0, 0, 0), rects_from_pixels(parry_atlas()[0], TEX))
    t = .012
    blade = [(-.034, .0), (.034, .0), (.038, .17), (.0, .30), (-.038, .17)]            # breite Klinge mit Spitze
    p.prism(xy(-t, blade), (0, 0, 2 * t), "blade")
    both(lambda sg: p.box((-.007, .02, .0 + sg * t), (.007, .22, sg * (t + .004)) if sg > 0 else (.007, .22, sg * t), "fuller") if False else None)
    p.box((-.007, .03, t), (.007, .2, t + .004), "fuller")                              # Hohlkehle, beide Seiten
    p.box((-.007, .03, -t - .004), (.007, .2, -t), "fuller")
    p.box((-.115, -.018, -.016), (.115, .006, .016), "guard")                             # breite Parierstange
    for sx in (-1, 1):                                                                   # Fangzinken: zwei Zacken je Seite
        x0 = sx * .1
        p.box((min(x0, x0 + sx * .024), .004, -.012), (max(x0, x0 + sx * .024), .105, .012), "guard")
    p.box((-.012, -.012, .016), (.012, .0, .021), "gem")                                 # Blutstein im Griffstueck, beide Seiten
    p.box((-.012, -.012, -.021), (.012, .0, -.016), "gem")
    p.box((-.017, -.115, -.017), (.017, -.016, .017), "grip")                           # Griff
    p.prism(xy(-.02, [(-.026, -.115), (.026, -.115), (.03, -.14), (0, -.158), (-.03, -.14)]), (0, 0, .04), "pommel")
    moved_all = rz(52, 0, .05)
    for v in p.bm.verts:
        g = to_game(v.co)
        v.co = G(moved_all(V(g.x, g.y, g.z)))
    return [p]


# --- 6. Jaegerauge: Auge in Messingfassung mit Visierstrichen --------------------------------------------------------

def eye_atlas():
    names = ["ring", "ball", "iris", "pupil", "tick", "lid"]
    rects = grid_rects(names)
    p = {"ring": painter(BRASS, base=.6, top=.25, foot=.2, light=.2, frame=(.07, 1)),
         "ball": painter(ramp("Haut/Knochen", [2, 3, 4, 5, 6]), base=.6, top=.25, foot=.2, light=.2),
         "iris": painter(ramp("Violett", [1, 2, 3, 4, 5]), base=.55, top=.3, foot=.15, light=.25, frame=(.1, 0)),
         "pupil": painter(ramp("Eisen", [0, 0, 1]), base=.3, top=.1, foot=.0, light=.0),
         "tick": painter(BRASS, base=.7, top=.2, foot=.1, light=.2),
         "lid": painter(DARKLEATHER, base=.5, top=.25, foot=.2, light=.2)}
    return rects, make_atlas(rects, p)


def build_eye():
    p = Part("eye", (0, 0, 0), rects_from_pixels(eye_atlas()[0], TEX))
    lens = lambda sx, sy: [(-.13 * sx, 0), (-.07 * sx, .06 * sy), (.07 * sx, .06 * sy), (.13 * sx, 0), (.07 * sx, -.06 * sy), (-.07 * sx, -.06 * sy)]
    p.prism(xy(-.02, [(x * 1.0, y * 1.25) for x, y in lens(1, 1)]), (0, 0, .04), "ring")   # Messingfassung
    p.prism(xy(-.024, lens(.88, .8)), (0, 0, .048), "ball")                                  # Augapfel
    for sg in (-1, 1):
        z0 = .026 if sg > 0 else -.034
        p.prism(xy(z0, [(.048 * math.cos(math.radians(22.5 + 45 * k)), .048 * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]), (0, 0, .008), "iris")
        z1 = .034 if sg > 0 else -.042
        p.prism(xy(z1, [(.022 * math.cos(math.radians(22.5 + 45 * k)), .022 * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]), (0, 0, .008), "pupil")
    for sx, sy, w, h in ((0, 1, .01, .05), (0, -1, .01, .05)):                              # Visierstriche oben und unten
        y0 = sy * .078
        p.box((-w, min(y0, y0 + sy * h), -.014), (w, max(y0, y0 + sy * h), .014), "tick")
    for sx in (-1, 1):
        x0 = sx * .15
        p.box((min(x0, x0 + sx * .05), -.01, -.014), (max(x0, x0 + sx * .05), .01, .014), "tick")
    return [p]


# --- 7. Blutegel: gekruemmter, geringelter Koerper, Maul mit Zaehnen ---------------------------------------------------

def leech_atlas():
    names = ["body", "belly", "tooth", "mouth"]
    rects = grid_rects(names)
    soft = painter(ramp("Blutrot", [0, 1, 1, 2]), base=.45, top=.2, foot=.1, light=.1)
    HOLZ = ramp("Holz", [0, 1])

    def body(U, V_):                                                            # Segmentlinien quer zur Laenge, sonst glatt
        idx = np.where((np.floor(V_ * 16) % 2) == 0, 0, 1)
        belly = (U > .35) & (U < .65)                                           # Unterseite etwas heller
        return HOLZ[idx]

    p = {"body": body, "belly": soft,
         "tooth": painter(ramp("Haut/Knochen", [3, 4, 5, 6, 7]), base=.7, top=.2, foot=.1, light=.2),
         "mouth": painter(ramp("Blutrot", [0, 0, 1]), base=.4, top=.1, foot=.0, light=.0)}
    return rects, make_atlas(rects, p)


def build_leech():
    """Eingerollter Bogen wie das HUD-Zeichen (Vorderansicht, offen nach rechts unten), vorn schmal, hinten dick."""
    p = Part("leech", (0, 0, 0), rects_from_pixels(leech_atlas()[0], TEX))
    n, m, R, cy = 15, 8, .095, .105
    a0, a1 = 235.0, -40.0                                                   # Kopf oben links, Schwanz unten rechts
    rings, cs, ts = [], [], []
    for k in range(n):
        u = k / (n - 1)
        a = math.radians(a0 + (a1 - a0) * u)
        c = (R * math.cos(a), cy + R * math.sin(a))
        t = (math.sin(a) * (1 if a1 < a0 else -1), -math.cos(a) * (1 if a1 < a0 else -1))   # Laufrichtung (Kopf -> Schwanz)
        nx, ny = -t[1], t[0]
        w = u * u * (3 - 2 * u)
        r = .014 + .03 * w * (1 - .35 * u ** 6) + .004 * math.sin(math.pi * u)
        ring = []
        for q in range(m):
            f = 2 * math.pi * q / m + math.radians(22.5)
            ring.append(V(c[0] + r * math.cos(f) * nx, c[1] + r * math.cos(f) * ny, r * .92 * math.sin(f)))
        rings.append(ring)
        cs.append((c, r)); ts.append(t)
    p.loft(rings, "body", cap_start=False, cap_end=True)
    (hx, hy), hr = cs[0]
    tx, ty = -ts[0][0], -ts[0][1]                                           # nach vorn, ueber den Kopf hinaus
    nx, ny = -ty, tx
    def ring_at(d, r):
        return [V(hx + tx * d + r * math.cos(f) * nx, hy + ty * d + r * math.cos(f) * ny, r * math.sin(f))
                for f in (2 * math.pi * q / m + math.radians(22.5) for q in range(m))]
    p.loft([ring_at(0, hr * 1.1), ring_at(.012, hr * 1.2), ring_at(.02, hr * .9)], "mouth", cap_start=True, cap_end=True)  # rundes Saugmaul
    for q in range(m):                                                      # Zahnkranz am Mundrand
        f = 2 * math.pi * q / m
        bx, by, bz = hx + tx * .012 + hr * 1.1 * math.cos(f) * nx, hy + ty * .012 + hr * 1.1 * math.cos(f) * ny, hr * 1.1 * math.sin(f)
        p.spike((bx, by, bz), (bx + tx * .022, by + ty * .022, bz), .004, "tooth", 4)
    return [p]


# --- 8. Aschenherz: rissiges graues Herz mit glimmendem Kern ---------------------------------------------------------

def heart_atlas():
    names = ["ash", "ashlit", "crack", "ember"]
    rects = grid_rects(names)
    p = {"ash": painter(ramp("Stein", [1, 2, 3, 4, 5, 6]), base=.5, top=.3, foot=.25, light=.22),
         "ashlit": painter(ramp("Stein", [3, 4, 5, 6, 7, 8]), base=.55, top=.3, foot=.2, light=.2),
         "crack": painter(ramp("Blutrot", [3, 5, 6, 7]), base=.7, top=.1, foot=.0, light=.0),
         "ember": painter(ramp("Messing/Gold", [2, 3, 4, 5, 6]), base=.7, top=.2, foot=.1, light=.2)}
    return rects, make_atlas(rects, p)


def build_heart():
    p = Part("heart", (0, 0, 0), rects_from_pixels(heart_atlas()[0], TEX))
    def oct_(cx, cy, r):
        return [(cx + r * math.cos(math.radians(22.5 + 45 * k)), cy + r * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]
    for s, z0, rect in ((1.0, -.03, "ash"), (.8, -.037, "ashlit")):
        h = .06 if rect == "ash" else .074
        p.prism(xy(z0, oct_(-.05 * s, .06 * s, .06 * s)), (0, 0, h), rect)                # linker Lappen
        p.prism(xy(z0, oct_(.05 * s, .06 * s, .06 * s)), (0, 0, h), rect)                 # rechter Lappen
        p.prism(xy(z0, [(-.108 * s, .04 * s), (.108 * s, .04 * s), (.0, -.1 * s)]), (0, 0, h), rect)  # Spitze
    paths = [[(0, .1), (-.02, .065), (.016, .03), (-.014, -.01), (.01, -.05), (0, -.085)],
             [(.016, .03), (.05, .045), (.068, .075)], [(-.014, -.01), (-.05, .0), (-.075, .03)]]
    for zo in (.037, -.045):
        for path in paths:
            for (x0, y0), (x1, y1) in zip(path, path[1:]):
                dx, dy = x1 - x0, y1 - y0
                l = math.hypot(dx, dy)
                nx, ny = -dy / l * .0045, dx / l * .0045
                p.prism(xy(zo, [(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)]), (0, 0, .008), "crack")
        p.box((-.012, .0, zo), (.012, .026, zo + .008), "ember")                              # Glut im Riss
    return [p]


# --- 9. Red Thread: Garnspule mit rotem Faden, loses Ende und Nadel (Vorderansicht, x nach rechts; Issue #1830) -------

THREAD = ramp("Blutrot", [1, 2, 3, 4, 5, 6])     # der Faden selbst; die Stufe zeigt das Spiel (Orange), nicht das Stueck
SPOOL = ramp("Holz", [1, 2, 3, 4, 5])


def wicklung(U, V_):
    """Gewickelter Faden: schraege Lagen (je 2 Texel und mehr), oben heller, unter den Flanschen im Schatten (AO)."""
    t = .42 + .22 * (V_ - .5) * 2
    lage = (V_ * 7 + U * 2) % 1.0
    t = t + np.where(lage < .32, -.24, 0.0) + np.where((lage >= .32) & (lage < .64), .16, 0.0)
    t = t - .3 * ((V_ < .1) | (V_ > .9))
    return THREAD[np.clip(np.floor(t * len(THREAD)), 0, len(THREAD) - 1).astype(int)]


def thread_atlas():
    rects = {"wound": (0, 0, 32, 32), "wood": (32, 0, 48, 16), "lid": (48, 0, 64, 16), "tail": (32, 16, 48, 32),
             "hole": (48, 16, 64, 32), "needle": (0, 32, 16, 48)}
    rund = lambda U, V_: np.hypot(U - .5, V_ - .5)
    p = {"wound": wicklung,
         "wood": painter(SPOOL, base=.52, top=.3, foot=.2, light=.22),
         "lid": painter(SPOOL, base=.66, top=.12, foot=.0, light=.18, motif=(lambda U, V_: (rund(U, V_) > .24) & (rund(U, V_) < .34), 1)),
         "tail": painter(THREAD, base=.62, top=.1, foot=.0, light=.2),
         "hole": painter(DARKLEATHER, base=.15, top=.0, foot=.0, light=.0),
         "needle": painter(SILVER, base=.75, top=.2, foot=.1, light=.25)}
    return rects, make_atlas(rects, p)


def schlauch(p, pts, r, rect):
    """Faden als vierkantiger Schlauch durch die Punkte, an beiden Enden geschlossen."""
    rings = []
    for k, here in enumerate(pts):
        along = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        side = along.cross(V(0, 0, 1)).normalized()
        up = side.cross(along).normalized()
        rings.append([here + side * (r * math.cos(math.pi / 4 + math.pi / 2 * i))
                      + up * (r * math.sin(math.pi / 4 + math.pi / 2 * i)) for i in range(4)])
    p.loft(rings, rect)


def build_thread():
    p = Part("spool", (0, 0, 0), rects_from_pixels(thread_atlas()[0], TEX))
    phase = math.radians(22.5)
    for y0, y1, y2 in ((0.0, .012, .032), (.198, .186, .166)):                        # zwei Flansche mit Fase
        frustum(p, 0, y0, 0, .072, y1, .088, 8, "wood" if y0 < .1 else "lid", phase)
        frustum(p, 0, y1, 0, .088, y2, .082, 8, "wood", phase)
    rings = [circle(0, y, 0, r, 10, math.radians(18)) for y, r in
             ((.026, .052), (.045, .067), (.072, .072), (.1, .069), (.128, .073), (.153, .067), (.172, .052))]
    p.loft(rings, "wound")                                                            # der gewickelte Faden, leicht bauchig
    frustum(p, 0, .196, 0, .024, .204, .022, 8, "hole", phase)                        # Bohrung der Spule
    schlauch(p, [V(x, y, z) for x, y, z in (                                          # loses Ende: haengt und ringelt sich
        (.045, .104, .045), (.084, .09, .042), (.104, .056, .036), (.102, .012, .034), (.084, -.018, .034),
        (.058, -.026, .034), (.044, -.006, .034), (.06, .008, .034), (.082, -.008, .034), (.106, -.048, .034),
        (.118, -.068, .034))], .007, "tail")
    p.spike((-.104, .216, .05), (-.012, .086, .058), .0075, "needle")                 # Nadel, schraeg eingesteckt
    p.box((-.114, .206, .043), (-.094, .228, .057), "needle")                         # Nadelkopf mit Oehr
    p.box((-.108, .213, .0425), (-.1, .221, .0575), "hole")
    return [p]


BUILD = {
    "HuntersBoots": (build_boots, boots_atlas),
    "IronFlask": (build_flask, flask_atlas),
    "SilverRosary": (build_rosary, rosary_atlas),
    "QuickdrawHolster": (build_holster, holster_atlas),
    "BladeParry": (build_parry, parry_atlas),
    "HuntersEye": (build_eye, eye_atlas),
    "Leech": (build_leech, leech_atlas),
    "AshenHeart": (build_heart, heart_atlas),
    "RedThread": (build_thread, thread_atlas),
}
ANSICHT = {"HuntersBoots": "seite", "IronFlask": "seite", "SilverRosary": "front", "QuickdrawHolster": "seite", "BladeParry": "front", "HuntersEye": "front", "Leech": "front", "AshenHeart": "front", "RedThread": "front"}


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
