"""Runde 3 der Gegenstandsmodelle (Issue #1345, Teil 2): von null neu gebaut, die Geometrie der Runden 1 und 2 wird nicht
wiederverwendet. Neu: HuntersBoots (hoher Stiefel mit Eimerstulpe, Absatz, Gelenk, Zehenaufschwung), QuickdrawHolster
(Lederhuelle in Pistolenform, Griff ragt oben heraus), BladeParry (Parierschild: kleiner runder Faustschild), AshenHeart
(verkohltes anatomisches Herz mit pulsierenden Glutadern), Leech (dunkelgrau, dicker, windet sich langsam).

Aufruf:  blender --background --python tools/models/gegenstaende3.py -- <Ordner> [Name | Name#Bild ...]
`AshenHeart#3` und `Leech#3` bauen Einzelbild 3 der Schleife (N = FRAMES Bilder) nach <snake>_03.glb/.png.
Ohne Namen entstehen die fuenf Stuecke (Standbild). Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn), Meter.
"""

import math
import os
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
from psx import V, G, Part, rects_from_pixels, save_image, export_material, export_glb, to_game, tube  # noqa: E402
from beute_modelle import (painter, ramp, make_atlas, grid_rects, frustum, circle, TEX, PAL, flat, extent)  # noqa: E402

FRAMES = 12
PULSE = 0.0          # 0..1, Glutstaerke des Herzens im aktuellen Bild
PHASE = 0.0          # 0..1, Phase der Windung des Egels im aktuellen Bild

BRASS = ramp("Messing/Gold", [1, 2, 3, 4, 6])
IRON = ramp("Eisen", [0, 1, 2, 3, 5])
STEEL = ramp("Eisen", [1, 2, 4, 5, 6])
LEATHER = ramp("Holz", [0, 1, 2, 3, 4, 5])
DARKLEATHER = ramp("Holz", [0, 1, 1, 2, 3])
BOOT = ramp("Holz", [1, 2, 3, 4, 4])
TAN = ramp("Holz", [2, 3, 4, 5, 5])
WOOD = ramp("Holz", [1, 2, 3, 4, 5])
GRIP = ramp("Holz", [0, 0, 1, 2, 3])
CHAR = ramp("Stein", [0, 1, 1, 2, 3, 4])          # verkohlte Kruste
GREY = ramp("Stein", [1, 2, 3, 4, 5])             # Egelhaut


def rot_x(p, deg, cy=0.0, cz=0.0):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    y, z = p.y - cy, p.z - cz
    return V(p.x, cy + y * c + z * s, cz - y * s + z * c)


def moved(part, before, fn):
    for v in part.bm.verts:
        if v not in before:
            g = to_game(v.co)
            v.co = G(fn(V(g.x, g.y, g.z)))


def ring_xy(cx, cy, z, rx, ry, n=8, phase=22.5):
    return [V(cx + rx * math.cos(math.radians(phase) + 2 * math.pi * k / n),
              cy + ry * math.sin(math.radians(phase) + 2 * math.pi * k / n), z) for k in range(n)]


def ring_xz(cx, y, cz, rx, rz, n=8, phase=22.5):
    return [V(cx + rx * math.cos(math.radians(phase) + 2 * math.pi * k / n), y,
              cz + rz * math.sin(math.radians(phase) + 2 * math.pi * k / n)) for k in range(n)]


# --- 1. Jaegerstiefel: hoher Reitstiefel mit Eimerstulpe, Absatz, Gelenk, Zehenaufschwung --------------------------------

def boots_atlas():
    names = ["sole", "heel", "upper", "shaft", "cuff", "strap", "steel", "seam"]
    rects = grid_rects(names)
    p = {"sole": painter(DARKLEATHER, base=.3, top=.12, foot=.0, light=.1),
         "heel": painter(DARKLEATHER, base=.28, top=.15, foot=.1, light=.1, stripes=(4, .1)),
         "upper": painter(BOOT, base=.42, top=.26, foot=.2, light=.18),
         "shaft": painter(BOOT, base=.4, top=.3, foot=.14, light=.16, stripes=(3, .06)),
         "cuff": painter(TAN, base=.55, top=.2, foot=.1, light=.2, frame=(.1, 1)),
         "strap": painter(DARKLEATHER, base=.5, top=.1, foot=.0, light=.15),
         "steel": painter(STEEL, base=.55, top=.25, foot=.2, light=.2),
         "seam": painter(DARKLEATHER, base=.1, top=.0, foot=.0, light=.0)}
    return rects, make_atlas(rects, p)


def boot3(p, dx, dz):
    P = lambda pts, y0, y1, rect: p.prism([(dx + x, y0, dz + z) for x, z in pts], (0, y1 - y0, 0), rect)
    # Sohle mit Rand (Grundriss wie ein Fuss, Spitze schmal) und darunter Absatz und Ballen, dazwischen Gewoelbe
    sole = [(-.05, -.085), (.05, -.085), (.058, -.01), (.058, .09), (.046, .178), (.0, .232), (-.046, .178), (-.058, .09), (-.058, -.01)]
    P(sole, .05, .076, "sole")
    P([(-.044, -.08), (.044, -.08), (.05, -.012), (-.05, -.012)], .0, .05, "heel")                  # Absatz, vorn schraeg
    P([(-.05, .07), (.05, .07), (.044, .17), (.0, .22), (-.044, .17)], .016, .05, "sole")           # Ballen, Spitze steigt auf
    # Fuss: Ringe in der xy-Ebene, hinten hoch (Fersenkappe), zur Spitze flach
    rings = []
    for z, w, y1 in [(-.075, .046, .2), (-.01, .05, .215), (.07, .052, .17), (.14, .048, .12), (.19, .036, .098), (.222, .014, .088)]:
        rings.append(ring_xy(dx, (.076 + y1) / 2, dz + z, w, (y1 - .076) / 2 / .924))
    p.loft(rings, "upper")
    # Schaft: schmal ueber dem Gelenk, zum Knie weiter
    sh = []
    for y, cz, rx, rz in [(.19, -.01, .047, .058), (.25, -.014, .042, .05), (.33, -.02, .047, .054), (.42, -.024, .052, .058)]:
        sh.append(ring_xz(dx, y, dz + cz, rx, rz, 10, 18))
    p.loft(sh, "shaft", cap_start=False, cap_end=False)
    # Eimerstulpe: weit ausgestellt
    c0 = ring_xz(dx, .405, dz - .024, .058, .062, 10, 18)
    c1 = ring_xz(dx, .47, dz - .024, .092, .098, 10, 18)
    p.loft([c0, c1], "cuff", cap_start=False, cap_end=False)
    n = 10
    p.convex([[c0[k], c0[(k + 1) % n], c1[(k + 1) % n], c1[k]] for k in range(n)], "cuff") if False else None
    # Schlaufen an der Stulpe, Naht hinten, Riemen mit Stahlschnalle ueber dem Gelenk
    for sx in (-1, 1):
        p.box((dx + sx * .09 - .006, .42, dz - .035), (dx + sx * .09 + .006, .49, dz - .013), "strap")
    p.box((dx - .007, .1, dz - .084), (dx + .007, .41, dz - .074), "seam")
    ring = ring_xz(dx, .25, dz - .014, .049, .057, 10, 18), ring_xz(dx, .285, dz - .016, .05, .058, 10, 18)
    p.loft(list(ring), "strap", cap_start=False, cap_end=False)
    p.box((dx - .062, .252, dz - .026), (dx - .05, .283, dz - .002), "steel")
    p.spike((dx, .12, dz - .08), (dx, .13, dz - .125), .007, "steel", 4)                             # Sporn hinten


def build_boots():
    p = Part("boots", (0, 0, 0), rects_from_pixels(boots_atlas()[0], TEX))
    boot3(p, -.1, -.05)
    boot3(p, .1, .06)
    return [p]


# --- 4. Schnellziehholster: Lederhuelle in Pistolenform, Griff ragt oben heraus ---------------------------------------------

def holster_atlas():
    names = ["pouch", "rim", "grip", "brass", "iron", "strap", "belt"]
    rects = grid_rects(names)
    p = {"pouch": painter(ramp("Holz", [0, 1, 2, 3, 4]), base=.5, top=.3, foot=.2, light=.2, frame=(.05, 0)),
         "rim": painter(DARKLEATHER, base=.5, top=.2, foot=.1, light=.2),
         "grip": painter(ramp("Holz", [3, 4, 5, 6, 7]), base=.5, top=.25, foot=.2, light=.2, stripes=(6, .1)),
         "brass": painter(BRASS, base=.62, top=.25, foot=.2, light=.2),
         "iron": painter(IRON, base=.55, top=.25, foot=.2, light=.2),
         "strap": painter(DARKLEATHER, base=.55, top=.2, foot=.1, light=.2, frame=(.1, 2)),
         "belt": painter(DARKLEATHER, base=.45, top=.2, foot=.0, light=.15, frame=(.08, 0))}
    return rects, make_atlas(rects, p)


def build_holster(tilt=-100.0):
    p = Part("holster", (0, 0, 0), rects_from_pixels(holster_atlas()[0], TEX))
    before = set(p.bm.verts)
    zy = lambda x, pts: [(x, y, z) for z, y in pts]
    grip = [(-.03, .034), (-.062, .036), (-.1, .02), (-.128, -.03), (-.122, -.092), (-.09, -.095), (-.062, -.042), (-.03, -.034)]
    p.prism(zy(-.014, grip), (.028, 0, 0), "grip")                                   # Griff mit Rueckenbogen
    p.box((-.016, -.1, -.13), (.016, -.088, -.086), "brass")                         # Griffkappe
    p.box((-.006, .03, -.082), (.006, .062, -.05), "iron")                           # Hahn
    hood = [ring_xy(0, 0, z, rx, ry) for z, rx, ry in [(-.034, .037, .052), (.0, .038, .054), (.06, .036, .05), (.105, .032, .042)]]
    # Haube ueber Rahmen und Abzug. Vorn offen: Die Oeffnung steckt im geschlossenen Mundsaum (Issue #1792).
    p.loft(hood, "pouch", cap_start=False)
    sleeve = [ring_xy(0, 0, z, rx, ry) for z, rx, ry in [(.1, .025, .03), (.17, .023, .027), (.235, .02, .022)]]
    p.loft(sleeve, "pouch")                                                          # schmaler Laufkoecher
    p.loft([ring_xy(0, 0, -.04, .041, .057), ring_xy(0, 0, -.026, .041, .057), ring_xy(0, 0, -.012, .039, .055)],
           "rim")                                                                    # Mundsaum
    # Der Saum ist auch hinten zu (Issue #1792): Offen blieb zwischen ihm und der Haube ein Spalt von 1 bis 1,5 mm. Der
    # Deckel kostet die acht Dreiecke, die der vordere Deckel der Haube spart.
    p.box((-.024, -.026, .232), (.024, .026, .256), "iron")                           # Ortband
    for sx in (-1, 1):                                                               # Klappenriemen ueber dem Rahmen
        p.box((sx * .039 - .004, -.055, -.05), (sx * .039 + .004, .055, -.01), "strap")
    p.box((-.039, .052, -.05), (.039, .06, -.01), "strap")
    p.box((-.047, -.01, -.038), (-.038, .012, -.022), "brass")                       # Druckknopf
    p.box((.038, -.01, -.038), (.047, .012, -.022), "brass")
    for z in (.14, .2):                                                              # Naehte
        p.box((-.026, -.004, z), (-.021, .004, z + .006), "rim")
    moved(p, before, lambda q: rot_x(q, tilt))
    p.box((.037, -.06, -.04), (.046, .12, .04), "strap")                             # Schlaufe auf dem Ruecken der Huelle (Huefte)
    p.box((.046, .06, -.08), (.058, .1, .06), "belt")                                 # kurzes Guertelstueck, hinter der Huelle
    p.box((.058, .066, -.012), (.062, .094, .02), "brass")
    return [p]


# --- 5. Parierschild: kleiner runder Faustschild ---------------------------------------------------------------------------------

def parry_atlas():
    names = ["wood", "rim", "boss", "rivet", "cut"]
    rects = grid_rects(names)
    from gegenstaende import abnutzen
    rim = painter(ramp("Eisen", [0, 1, 2, 3, 4]), base=.55, top=.25, foot=.2, light=.2, frame=(.07, 0))
    boss = painter(ramp("Eisen", [1, 2, 3, 4, 5]), base=.55, top=.3, foot=.15, light=.25)
    arr_p = {"wood": painter(WOOD, base=.45, top=.2, foot=.15, light=.15, stripes=(5, .16)),
             "rim": rim, "boss": boss,
             "rivet": painter(BRASS, base=.7, top=.2, foot=.1, light=.25),
             "cut": painter(ramp("Holz", [0, 0, 1]), base=.3, top=.1, foot=.0, light=.0)}
    arr = make_atlas(rects, arr_p)
    abnutzen(arr, rects["rim"], 7, .7)
    abnutzen(arr, rects["boss"], 3, .6)
    return rects, arr


def build_parry():
    p = Part("parry", (0, 0, 0), rects_from_pixels(parry_atlas()[0], TEX))
    n = 12
    disc = lambda r, ph=15: [(r * math.cos(math.radians(ph + 360 * k / n)), r * math.sin(math.radians(ph + 360 * k / n))) for k in range(n)]
    p.prism([(x, y, -.02) for x, y in disc(.138)], (0, 0, .04), "wood")                    # Holzscheibe
    ro, ri = .162, .128                                                                    # Eisenreif aus zwoelf Stuecken
    for k in range(n):
        a0, a1 = math.radians(15 + 360 * k / n), math.radians(15 + 360 * (k + 1) / n)
        quad = [(ri * math.cos(a0), ri * math.sin(a0), -.027), (ro * math.cos(a0), ro * math.sin(a0), -.027),
                (ro * math.cos(a1), ro * math.sin(a1), -.027), (ri * math.cos(a1), ri * math.sin(a1), -.027)]
        p.prism(quad, (0, 0, .054), "rim")
    for sg in (-1, 1):                                                                     # Buckel mit Dorn, Nieten, Schramme
        rings = [ring_xy(0, 0, sg * z, r, r, 10, 18) for z, r in [(.02, .068), (.034, .058), (.05, .036), (.058, .016)]]
        p.loft(rings, "boss", cap_start=False, cap_end=True)
        p.spike((0, 0, sg * .056), (0, 0, sg * .092), .008, "boss", 4)
        for k in range(8):
            a = math.radians(22.5 + 45 * k)
            cx, cy = .108 * math.cos(a), .108 * math.sin(a)
            z0 = .02 if sg > 0 else -.028
            p.box((cx - .008, cy - .008, z0), (cx + .008, cy + .008, z0 + .008), "rivet")
        z0 = .02 if sg > 0 else -.022
        p.prism([(-.115, .07, z0), (-.1, .085, z0), (.03, -.05, z0), (.015, -.065, z0)], (0, 0, .002 if sg > 0 else .002), "cut")
    return [p]


# --- 8. Aschenherz: verkohltes anatomisches Herz mit pulsierenden Glutadern ---------------------------------------------

def heat(lv):
    """Glutfarbe nach PULSE 0..1 in sechs Stufen: dunkelrot -> rot -> orange -> gold."""
    st = [(105, 20, 34), (175, 25, 35), (225, 58, 48), (188, 135, 45), (214, 170, 64), (227, 202, 111)]
    return st[int(round(min(1, max(0, lv)) * 5))]


def heart_atlas():
    names = ["crust", "stump", "ember", "glow"]
    rects = grid_rects(names)
    base = painter(CHAR, base=.5, top=.3, foot=.22, light=.2)
    ck = heat(PULSE * .75)
    ck2 = heat(PULSE * .55)

    def crust(U, V_):
        c = base(U, V_)
        f = np.sin(U * 31 + np.sin(V_ * 13) * 2.2) * np.sin(V_ * 27 + np.sin(U * 9) * 2.0)
        g = np.sin(U * 17 - V_ * 23 + np.sin(V_ * 7 + U * 5) * 2.0)
        c = np.where((np.abs(f) < .028)[..., None], np.array(ck2, float), c)
        c = np.where((np.abs(g) < .022)[..., None], np.array(ck, float), c)
        return c
    p = {"crust": crust,
         "stump": painter(ramp("Stein", [0, 1, 1, 2, 3]), base=.4, top=.3, foot=.2, light=.2),
         "ember": flat(heat(PULSE)),
         "glow": flat(heat(PULSE * .8))}
    return rects, make_atlas(rects, p)


BODY = [(.085, -.008, .058, .046), (.06, -.004, .083, .058), (.02, .008, .09, .063), (-.03, .024, .072, .054),
        (-.07, .046, .042, .036), (-.1, .06, .014, .014)]


def body_at(y):
    ys = [b[0] for b in BODY][::-1]
    return [float(np.interp(y, ys, [b[i] for b in BODY][::-1])) for i in (1, 2, 3)]


def surf(y, phi_deg, k=1.03):
    cx, rx, rz = body_at(y)
    f = 1 + .05 * math.sin(3 * math.radians(phi_deg) + y * 90)
    a = math.radians(phi_deg)
    return V(cx + rx * f * k * math.cos(a), y, rz * f * k * math.sin(a))


def build_heart():
    p = Part("heart", (0, 0, 0), rects_from_pixels(heart_atlas()[0], TEX))
    rings = []
    for y, cx, rx, rz in BODY:
        r = []
        for k in range(10):
            a = 2 * math.pi * k / 10 + math.radians(18)
            f = 1 + .05 * math.sin(3 * a + y * 90)
            r.append(V(cx + rx * f * math.cos(a), y, rz * f * math.sin(a)))
        rings.append(r)
    p.loft(rings, "crust", cap_start=True, cap_end=True)
    # rechter Vorhof (links im Bild) und linkes Herzohr
    p.loft([ring_xz(-.066, y, -.004, rx, rz, 8) for y, rx, rz in [(.108, .016, .014), (.092, .038, .03), (.066, .046, .036), (.04, .03, .026)]], "crust")
    p.loft([ring_xz(.07, y, .03, rx, rz, 8) for y, rx, rz in [(.1, .01, .008), (.088, .024, .016), (.066, .03, .018), (.05, .014, .01)]], "crust")
    # grosse Gefaesse: Aorta im Bogen, Lungenarterie, obere Hohlvene, Lungenvene
    def gefaess(pts, w, rect="stump"):
        cs = [V(*q) for q in pts]
        rr = tube(cs, [(w, w, w)] * len(cs), 8, V(0, 0, 1))
        p.loft(rr, rect, cap_start=False, cap_end=True, flat_end=True)
    gefaess([(.0, .07, -.014), (-.004, .12, -.016), (.012, .15, -.014), (.048, .168, -.012), (.082, .148, -.012), (.088, .118, -.014)], .024)
    gefaess([(-.016, .07, .03), (-.02, .12, .034), (.0, .15, .04), (.03, .158, .044)], .02)
    gefaess([(-.07, .09, -.012), (-.074, .15, -.012), (-.07, .18, -.01)], .016)
    gefaess([(.01, .06, -.05), (.016, .09, -.08), (.03, .1, -.1)], .013)
    # Glutadern: duenne Roehren knapp ueber der Kruste, vorn und hinten
    adern = [[(.075, 106), (.045, 98), (.01, 92), (-.03, 86), (-.06, 80), (-.09, 76)],
             [(.03, 97), (.022, 116), (.0, 130), (-.022, 140), (-.04, 150)],
             [(.01, 92), (.0, 72), (.012, 50), (-.008, 36), (-.03, 24)],
             [(-.03, 86), (-.042, 100), (-.062, 112)],
             [(.046, 98), (.05, 72), (.056, 44), (.05, 20)],
             [(.064, 150), (.052, 130), (.04, 114)]]
    for sg in (1, -1):
        for path in adern:
            cs = [surf(y, sg * ph, 1.035) for y, ph in path]
            rr = tube(cs, [(.0048, .0048, .0048)] * len(cs), 4, V(0, 1, 0))
            p.loft(rr, "ember", cap_start=True, cap_end=True)
        for q in (adern[0][2], adern[1][3], adern[4][2]):                              # Glutknoten
            c = surf(q[0], sg * q[1], 1.04)
            p.box((c.x - .007, c.y - .007, c.z - .005), (c.x + .007, c.y + .007, c.z + .005), "glow")
    return [p]


# --- 7. Blutegel: dunkelgrau, dick, traege ---------------------------------------------------------------------------------------

def leech_atlas():
    names = ["body", "tooth", "mouth", "belly"]
    rects = grid_rects(names)
    soft = painter(GREY, base=.5, top=.3, foot=.2, light=.2)

    def body(U, V_):
        c = soft(U, V_)
        band = (np.floor(V_ * 16) % 2) == 0
        return np.where(band[..., None], np.array(GREY[0], float), c)
    p = {"body": body, "belly": painter(ramp("Stein", [0, 1, 2]), base=.45, top=.2, foot=.1, light=.1),
         "tooth": painter(ramp("Haut/Knochen", [3, 4, 5, 6, 7]), base=.7, top=.2, foot=.1, light=.2),
         "mouth": painter(ramp("Blutrot", [0, 0, 1]), base=.4, top=.1, foot=.0, light=.0)}
    return rects, make_atlas(rects, p)


def build_leech():
    """Eingerollter Bogen (Vorderansicht, offen nach rechts unten), vorn schmal, hinten dick; PHASE laesst ihn wellen."""
    p = Part("leech", (0, 0, 0), rects_from_pixels(leech_atlas()[0], TEX))
    n, m, cy = 17, 8, .108
    ph = 2 * math.pi * PHASE
    R = .1 * (1 + .05 * math.sin(ph))
    a0, a1 = 235.0, -40.0
    rings, cs, ts = [], [], []
    for k in range(n):
        u = k / (n - 1)
        a = math.radians(a0 + (a1 - a0) * u)
        t = (math.sin(a), -math.cos(a))                                      # Laufrichtung Kopf -> Schwanz
        nx, ny = -t[1], t[0]
        d = .011 * math.sin(2 * math.pi * 1.0 * u - ph) * math.sin(math.pi * u) ** .7
        c = ((R) * math.cos(a) + nx * d, cy + R * math.sin(a) + ny * d)
        w = u * u * (3 - 2 * u)
        r = (.015 + .029 * w * (1 - .3 * u ** 6) + .004 * math.sin(math.pi * u)) * (1 + .09 * math.sin(2 * math.pi * 2 * u - ph))
        ring = []
        for q in range(m):
            f = 2 * math.pi * q / m + math.radians(22.5)
            ring.append(V(c[0] + r * math.cos(f) * nx, c[1] + r * math.cos(f) * ny, r * .95 * math.sin(f)))
        rings.append(ring)
        cs.append((c, r)); ts.append(t)
    p.loft(rings, "body", cap_start=False, cap_end=True)
    (hx, hy), hr = cs[0]
    tx, ty = -ts[0][0], -ts[0][1]
    nx, ny = -ty, tx
    def ring_at(d, r):
        return [V(hx + tx * d + r * math.cos(f) * nx, hy + ty * d + r * math.cos(f) * ny, r * math.sin(f))
                for f in (2 * math.pi * q / m + math.radians(22.5) for q in range(m))]
    p.loft([ring_at(0, hr * 1.1), ring_at(.012, hr * 1.2), ring_at(.02, hr * .9)], "mouth", cap_start=True, cap_end=True)
    for q in range(m):
        f = 2 * math.pi * q / m
        bx, by, bz = hx + tx * .012 + hr * 1.1 * math.cos(f) * nx, hy + ty * .012 + hr * 1.1 * math.cos(f) * ny, hr * 1.1 * math.sin(f)
        p.spike((bx, by, bz), (bx + tx * .03, by + ty * .03, bz), .0055, "tooth", 4)
    return [p]


BUILD = {"HuntersBoots": (build_boots, boots_atlas), "QuickdrawHolster": (build_holster, holster_atlas),
         "BladeParry": (build_parry, parry_atlas), "AshenHeart": (build_heart, heart_atlas), "Leech": (build_leech, leech_atlas)}


def datei(name):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def pulse(k, n=FRAMES):
    t = k / n
    return max(.06, math.exp(-((t - .1) / .07) ** 2), .62 * math.exp(-((t - .33) / .07) ** 2),
               math.exp(-((t - 1.1) / .07) ** 2))


def main():
    global PULSE, PHASE
    args = sys.argv[sys.argv.index("--") + 1:]
    out, nur = args[0], args[1:] or list(BUILD)
    mdir = os.path.join(out, "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for spec in nur:
        name, _, bild = spec.partition("#")
        maker, atlas = BUILD[name]
        suffix = ""
        if bild:
            k = int(bild)
            PULSE, PHASE = pulse(k), k / FRAMES
            suffix = "_%02d" % k
        else:
            PULSE, PHASE = .8, 0.0
        rects, arr = atlas()
        img = save_image(name + suffix, arr, os.path.join(mdir, datei(name) + suffix + ".png"))
        mat = export_material(name + suffix, img)
        coll = bpy.data.collections.new(name + suffix)
        bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in maker()]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, datei(name) + suffix + ".glb"))
        lo, hi = extent(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        used = {tuple(c) for c in arr.reshape(-1, 3).astype(int)}
        print(f"MODELL {name}{suffix} Dreiecke {tris} Masse x {hi[0] - lo[0]:.3f} y {hi[1] - lo[1]:.3f} z {hi[2] - lo[2]:.3f} Farben {len(used)}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
