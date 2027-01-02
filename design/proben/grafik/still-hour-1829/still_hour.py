"""Probestueck fuer Issue #1829 (erster Teil): der Legendary-Gegenstand "Still Hour", zwei Entwuerfe.

a "gepfaehlte Stunde"  Sanduhr mit Messingdeckeln und Eisenstaeben, durch die Enge ein silberner Nagel; der Sand haengt.
b "angehaltene Uhr"    offene Taschenuhr (Deckel nach links), Zeiger auf Viertel vor zwoelf, Sprung im Glas, Kette
                       hoch zur Seite geschwungen.

Ausserhalb des Spiels. Je Entwurf ein .glb und eine 64 x 64 Textur (nur Farben der Hauptpalette, gebackene
Schattierung) nach <Ordner>/modelle/. Mit dem Zusatz `flach` entstehen dieselben Modelle ohne gemalte Verdeckung und
Lichtkanten (Vergleichsbild, Regel 33) nach <Ordner>/flach/.

Aufruf:  python tools/blender-start.py --temp tmp/t design/proben/grafik/still-hour-1829/still_hour.py -- <Ordner> [flach]
Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn), Meter; Ursprung = Mitte des Fusses.
"""

import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(REPO, "tools", "models"))
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402
from psx import V, G, Part, rects_from_pixels, save_image, export_material, export_glb  # noqa: E402
from beute_modelle import PAL, ramp, extent, circle, TEX  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [HERE]
FLACH = "flach" in ARGS[1:]

BRASS = ramp("Messing/Gold", [0, 1, 2, 3, 4, 6])
SAND = ramp("Messing/Gold", [3, 4, 6, 7])
# Messing 5, Eisen 4 und Holz 3 gehoeren den Kistenstufen und fehlen hier (wie in beute_modelle.py).
IRON = ramp("Eisen", [0, 1, 2, 3])
SILVER = ramp("Eisen", [2, 3, 5, 6, 7])
GLASS = ramp("Eisen", [1, 2, 3, 5])
GLINT = ramp("Eisen", [5, 6, 7])
BONE = ramp("Haut/Knochen", [3, 4, 5, 6, 7])
INK = PAL["Stein"][0]


def steps(colors, t):
    """t = 0..1 (Feld) -> Stufe der Reihe."""
    n = len(colors)
    return colors[np.clip(np.floor(t * n), 0, n - 1).astype(int)]


def raster(rect):
    """(U, V) der Texelmitten eines Feldes, beide 0..1, V von unten."""
    x0, y0, x1, y1 = rect
    return np.meshgrid((np.arange(x1 - x0) + .5) / (x1 - x0), (np.arange(y1 - y0) + .5) / (y1 - y0))


def shaded(colors, rect, base, top=0.0, foot=0.0, light=0.0, dark=0.0, cols=None, rows=None):
    """Feld in Stufen: oben heller (top), Fuss dunkler (foot), Lichtkante oben (light), rechte Kante dunkel (dark).
    cols / rows: je Texel-Spalte bzw. -Zeile ein Zuschlag. Mit `flach` bleibt nur die Grundstufe."""
    U, Vv = raster(rect)
    t = np.full(U.shape, float(base))
    if not FLACH:
        t = t + top * (Vv - .5) * 2 - foot * np.clip((.3 - Vv) / .3, 0, 1) + light * (Vv > .86) - dark * (U > .86)
    if cols is not None:
        t = t + np.asarray(cols)[None, :]
    if rows is not None:
        t = t + np.asarray(rows)[:, None]
    return steps(colors, t)


def canvas():
    arr = np.zeros((TEX, TEX, 3))
    arr[:] = IRON[1]
    return arr


def put(arr, rect, img):
    x0, y0, x1, y1 = rect
    arr[y0:y1, x0:x1] = img


def disc_face(part, ring, y_normal, rect):
    """Ebene Deckflaeche auf einem Ring (Spiel-Achsen), UV planar von oben; y_normal = +1 oben, -1 unten."""
    u0, v0, u1, v1 = part.rects[rect]
    xs, zs = [p.x for p in ring], [p.z for p in ring]
    uvs = [(u0 + (u1 - u0) * (p.x - min(xs)) / (max(xs) - min(xs)),
            v0 + (v1 - v0) * (p.z - min(zs)) / (max(zs) - min(zs))) for p in ring]
    verts = [part.bm.verts.new(G(p - part.pivot)) for p in ring]
    order = list(range(len(ring)))
    # Spiel (x, y, z): die Ringfolge cos/sin in x/z laeuft von oben gesehen im Uhrzeigersinn -> Normale nach unten.
    if y_normal > 0:
        order.reverse()
    part._face([verts[i] for i in order], [uvs[i] for i in order])


def bar(part, a, b, half, rect, roll=0.0):
    """Vierkantstab von a nach b (geschlossen)."""
    axis = (b - a).normalized()
    ref = V(0, 1, 0) if abs(axis.y) < .9 else V(0, 0, 1)
    side = axis.cross(ref).normalized()
    up = side.cross(axis).normalized()

    def ring(c):
        return [c + side * (half * math.cos(roll + math.pi / 4 + math.pi / 2 * k) * math.sqrt(2))
                + up * (half * math.sin(roll + math.pi / 4 + math.pi / 2 * k) * math.sqrt(2)) for k in range(4)]

    part.loft([ring(a), ring(b)], rect, flat_end=True)


def flat_box(part, centre, along, across, normal, rect):
    """Quader aus drei halben Achsen (beliebig gekippt)."""
    c = centre
    pts = [c + along * sx + across * sy for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    part.prism([tuple(p - normal) for p in pts], tuple(normal * 2), rect)


# ------------------------------------------------------------------------------------------------ a: Sanduhr

# (Hoehe, Halbmesser) des Glases: zwei Kolben mit enger Mitte.
GLASS_RINGS = [(.036, .050), (.064, .063), (.098, .058), (.146, .022), (.170, .012), (.194, .022), (.242, .058),
               (.276, .063), (.304, .050)]
POST_X = .081
HOURGLASS_RECTS = {"glass": (0, 16, 32, 64), "cap": (32, 48, 64, 64), "lid": (32, 24, 56, 48), "post": (56, 24, 64, 48),
                   "nail": (32, 8, 48, 24), "head": (48, 8, 64, 24), "under": (0, 0, 16, 16)}


def glass_paint():
    """Das Glas in Welthoehe gemalt: v laeuft in Part.loft gleichmaessig je Ring."""
    rect = HOURGLASS_RECTS["glass"]
    U, Vv = raster(rect)
    ys = np.interp(Vv * (len(GLASS_RINGS) - 1), np.arange(len(GLASS_RINGS)), [y for y, _ in GLASS_RINGS])
    front, back, posts = .1875, .6875, (.4375, .9375)         # Ecke 0 bei 22,5 Grad: vorn (+z), hinten, Staebe
    face = np.minimum(np.abs(U - front), np.abs(U - back))     # Abstand zur Vorder-/Rueckseite in Umfangsanteilen

    # Leeres Glas: dunkel und kuehl, unter den Deckeln im Schatten; ein harter Glanzstreifen links vorn und hinten.
    t = np.full(U.shape, .50)
    if not FLACH:
        t = t - .3 * ((ys > .282) | (ys < .048)) + .18 * ((ys > .244) & (ys < .282)) + .18 * ((ys > .10) & (ys < .146))
    out = steps(GLASS, t)
    glint = ((np.abs(U - .31) < .035) | (np.abs(U - .81) < .035)) & (((ys > .212) & (ys < .286)) | ((ys > .098) & (ys < .134)))
    out = np.where(glint[..., None], steps(GLINT, np.where(ys > .25, .8, .4)), out)

    # Sand: oben steht er noch bis .232, unten liegt der Haufen bis .092; die Oberkante ist hell.
    sand = ((ys >= .176) & (ys < .244)) | (ys < .098)
    st = np.full(U.shape, .62)
    if not FLACH:
        st = st + .25 * (((ys > .228) & (ys < .244)) | ((ys > .083) & (ys < .098)))
        st = st - .3 * ((ys < .05) | ((ys >= .176) & (ys < .186)))
        st = st - .22 * ((np.abs(U - posts[0]) < .06) | (np.abs(U - posts[1]) < .06))                 # Schatten der Staebe
    out = np.where(sand[..., None], steps(SAND, st), out)

    # Der haengende Strahl: ein schmaler Faden aus Sand, mitten im Fall unterbrochen - die Koerner stehen in der Luft.
    stream = (face < .035) & (((ys >= .098) & (ys < .110)) | ((ys >= .121) & (ys < .132)) | ((ys >= .143) & (ys < .165)))
    out = np.where(stream[..., None], SAND[3], out)

    # Die Enge ist gesprungen, wo der Nagel sitzt.
    crack = (ys > .158) & (ys < .184) & ((np.floor(U * 32).astype(int) + np.floor(Vv * 48).astype(int) // 2) % 5 == 0)
    out = np.where(crack[..., None], GLINT[2], out)
    return out


def hourglass_atlas():
    arr = canvas()
    put(arr, HOURGLASS_RECTS["glass"], glass_paint())
    rect = HOURGLASS_RECTS["cap"]                               # Deckelrand: Messing, dunkle Rille, je Seite eine Niete
    U, Vv = raster(rect)
    t = np.full(U.shape, .56)
    if not FLACH:
        t = t + .24 * (Vv > .78) - .24 * (Vv < .2) - .14 * ((np.floor(U * 8).astype(int) % 2) == 1)
    t = t - .34 * ((Vv > .42) & (Vv < .56))
    cap = steps(BRASS, t)
    rivet = (np.abs((U * 8) % 1.0 - .5) < .2) & (Vv > .6) & (Vv < .78)
    cap = np.where(rivet[..., None], BRASS[5], cap)
    put(arr, rect, cap)
    rect = HOURGLASS_RECTS["lid"]                               # Deckflaeche: Ring und Scheibe in der Mitte
    U, Vv = raster(rect)
    r = np.hypot(U - .5, Vv - .5)
    t = np.full(U.shape, .62)
    if not FLACH:
        t = t + .16 * ((U + (1 - Vv)) < .8) - .14 * ((U + (1 - Vv)) > 1.25)
    t = t - .34 * ((r > .27) & (r < .35)) + .2 * (r < .11)
    put(arr, rect, steps(BRASS, t))
    put(arr, HOURGLASS_RECTS["post"], shaded(BRASS, HOURGLASS_RECTS["post"], .52, top=.06,
                                             cols=[.2, .2, 0, 0, -.24, -.24, 0, 0] if not FLACH else None))
    put(arr, HOURGLASS_RECTS["nail"], shaded(SILVER, HOURGLASS_RECTS["nail"], .72, dark=.18,
                                             rows=None if FLACH else [-.18] * 5 + [0] * 6 + [.22] * 5))
    put(arr, HOURGLASS_RECTS["head"], shaded(SILVER, HOURGLASS_RECTS["head"], .66, top=.2, light=.2, dark=.2))
    put(arr, HOURGLASS_RECTS["under"], shaded(BRASS, HOURGLASS_RECTS["under"], .3))
    return HOURGLASS_RECTS, arr


def octagon(y, r):
    return circle(0, y, 0, r, 8, math.radians(22.5))


def build_hourglass():
    p = Part("hour", (0, 0, 0), rects_from_pixels(HOURGLASS_RECTS, TEX))
    # Fuss- und Kopfdeckel: achteckig, nach aussen gefast.
    bottom = [(0.0, .086), (.012, .100), (.040, .094)]
    top = [(.300, .094), (.328, .100), (.340, .086)]
    for rings, under, over in ((bottom, "under", "lid"), (top, "under", "lid")):
        p.loft([octagon(y, r) for y, r in rings], "cap", cap_start=False, cap_end=False)
        disc_face(p, octagon(*rings[0]), -1, under)
        disc_face(p, octagon(*rings[-1]), 1, over)
    p.loft([octagon(y, r) for y, r in GLASS_RINGS], "glass", flat_end=True)
    # Zwei gedrechselte Staebe links und rechts.
    for x in (-POST_X, POST_X):
        p.loft([circle(x, y, 0, r, 6) for y, r in ((.034, .016), (.064, .0105), (.276, .0105), (.306, .016))], "post", flat_end=True)
    # Der Nagel: von links unten hinten durch die Enge nach rechts oben vorn.
    tip, head = V(-.142, .110, -.055), V(.120, .220, .048)
    axis = (head - tip).normalized()
    neck = tip + axis * .055
    neck = tip + axis * .038
    p.spike(tuple(neck), tuple(tip), .0125, "nail")
    bar(p, neck - axis * .004, head, .0095, "nail")
    # Geschmiedeter Kopf: breit und flach, obenauf eine stumpfe Pyramide (kein Wuerfel, kein Knauf).
    bar(p, head - axis * .003, head + axis * .008, .028, "head")
    p.spike(tuple(head + axis * .006), tuple(head + axis * .022), .022, "head")
    return [p]


# ------------------------------------------------------------------------------------------------ b: Taschenuhr

CY, CR = .112, .108                                              # Mitte und Halbmesser des Gehaeuses
WATCH_RECTS = {"dial": (0, 32, 32, 64), "case": (32, 48, 64, 64), "lid": (32, 16, 64, 48), "chain": (0, 16, 16, 32),
               "hand": (16, 16, 32, 32), "crown": (0, 0, 16, 16), "hub": (16, 0, 32, 16), "back": (32, 0, 48, 16),
               "link": (48, 0, 64, 16)}


def watch_atlas():
    arr = canvas()
    rect = WATCH_RECTS["dial"]                                   # Zifferblatt: Knochen, zwoelf Striche, Sprung
    U, Vv = raster(rect)
    dx, dy = U - .5, Vv - .5
    r = np.hypot(dx, dy)
    t = np.full(U.shape, .75)
    if not FLACH:
        t = t - .22 * (r > .44) - .18 * ((r > .30) & (dy > .22)) + .2 * ((dx + dy < -.1) & (r < .4))
    face = steps(BONE, t)
    ang = np.degrees(np.arctan2(dx, dy)) % 360
    for hour in range(12):
        off = np.abs((ang - hour * 30 + 180) % 360 - 180)
        long = hour % 3 == 0
        tick = (off * np.pi / 180 * r < (.04 if long else .022)) & (r > (.30 if long else .36)) & (r < .45)
        face = np.where(tick[..., None], INK, face)
    # Sprung im Glas: ein Einschlag unten rechts, Risse sternfoermig bis zum Rand.
    def seg(a, b, w):
        ax, ay = a
        bx, by = b
        k = np.clip(((U - ax) * (bx - ax) + (Vv - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
        return np.hypot(U - ax - k * (bx - ax), Vv - ay - k * (by - ay)) < w
    hit = (.64, .34)
    crack = (seg(hit, (.52, .22), .018) | seg((.52, .22), (.50, .03), .018) | seg(hit, (.95, .30), .018)
             | seg(hit, (.74, .52), .018) | seg((.74, .52), (.90, .74), .018) | seg(hit, (.40, .36), .018)
             | seg((.40, .36), (.08, .24), .018) | seg(hit, (.76, .18), .018))
    face = np.where(crack[..., None], IRON[3], face)
    face = np.where((np.hypot(U - hit[0], Vv - hit[1]) < .05)[..., None], IRON[1], face)
    face = np.where((r > .47)[..., None], IRON[1], face)
    put(arr, rect, face)
    # Gehaeuse: u laeuft um den Rand, v von hinten nach vorn; oben links heller.
    rect = WATCH_RECTS["case"]
    U, Vv = raster(rect)
    ang = 2 * np.pi * U
    t = np.full(U.shape, .56)
    if not FLACH:
        t = t + .2 * np.clip((-np.cos(ang) + np.sin(ang)) / 1.4, -1, 1) + .18 * ((Vv > .55) & (Vv < .8))
        t = t - .2 * (Vv > .88)
    t = t - .26 * ((Vv > .36) & (Vv < .46))
    put(arr, rect, steps(SILVER, t))
    # Deckel innen: vergoldet, zwei Ringe, in der Mitte eine gravierte kleine Sanduhr (das Zeichen des Stuecks).
    rect = WATCH_RECTS["lid"]
    U, Vv = raster(rect)
    dx, dy = U - .5, Vv - .5
    r = np.hypot(dx, dy)
    t = np.full(U.shape, .60)
    if not FLACH:
        t = t + .2 * ((dx - dy < -.15) & (r < .42)) - .18 * ((dx - dy > .25))
    t = t - .34 * ((r > .34) & (r < .40))
    sign = ((np.abs(dx) < np.abs(dy) * .8 + .02) & (np.abs(dy) < .20)) | ((np.abs(np.abs(dy) - .21) < .035) & (np.abs(dx) < .19))
    img = steps(BRASS, t)
    img = np.where(sign[..., None], BRASS[1], img)
    img = np.where((r > .45)[..., None], steps(SILVER, np.where(dy - dx > 0, .8, .35)), img)
    put(arr, rect, img)
    put(arr, WATCH_RECTS["chain"], shaded(SILVER, WATCH_RECTS["chain"], .66, top=.22, light=.16, dark=.2))
    put(arr, WATCH_RECTS["crown"], shaded(SILVER, WATCH_RECTS["crown"], .6, top=.2, light=.2,
                                          cols=[-.12 if (i // 2) % 2 else .08 for i in range(16)]))
    put(arr, WATCH_RECTS["hand"], shaded(ramp("Holz", [0]), WATCH_RECTS["hand"], .5))
    put(arr, WATCH_RECTS["hub"], shaded(BRASS, WATCH_RECTS["hub"], .6, top=.3, light=.2))
    # Rueckseiten (Gehaeuse und Deckel): Silber mit demselben Zeichen, dunkel graviert.
    rect = WATCH_RECTS["back"]
    U, Vv = raster(rect)
    dx, dy = U - .5, Vv - .5
    r = np.hypot(dx, dy)
    t = np.full(U.shape, .56)
    if not FLACH:
        t = t + .18 * (dy - dx > .15) - .16 * (dx - dy > .2)
    t = t - .22 * ((r > .34) & (r < .43))
    back = steps(SILVER, t)
    sign = ((np.abs(dx) < np.abs(dy) * .8 + .04) & (np.abs(dy) < .22))
    put(arr, rect, np.where(sign[..., None], SILVER[1], back))
    put(arr, WATCH_RECTS["link"], shaded(SILVER, WATCH_RECTS["link"], .34, top=.2, light=.2))
    return WATCH_RECTS, arr


def disc_xy(part, ring, rect):
    """Aeussere Deckflaeche auf einem Ring als Faecher (Mitte leicht nach aussen gewoelbt), UV planar quer zur Flaeche."""
    u0, v0, u1, v1 = part.rects[rect]
    n = len(ring)
    mid = sum(ring, V(0, 0, 0)) / n
    right = (ring[0] - mid).normalized()
    if right.x < 0:
        right = -right
    radius = (ring[0] - mid).length

    def uv(q):
        d = q - mid
        return (u0 + (u1 - u0) * (.5 - d.dot(right) / (2 * radius)), v0 + (v1 - v0) * (.5 + d.y / (2 * radius)))

    for k in range(n):
        tri = [ring[k], ring[(k + 1) % n], mid]
        verts = [part.bm.verts.new(G(q - part.pivot)) for q in tri]
        face = part._face(verts, [uv(q) for q in tri])
        face.normal_update()
        if face.normal.dot(G(mid - V(0, CY, 0))) < 0:       # Normale zeigt nach innen: umdrehen
            face.normal_flip()


def ring_z(z, r, n=12):
    """Ring um die z-Achse, Mitte (0, CY); Ecke 0 rechts, gegen den Uhrzeiger."""
    return [V(r * math.cos(2 * math.pi * (k + .5) / n), CY + r * math.sin(2 * math.pi * (k + .5) / n), z) for k in range(n)]


def build_watch():
    p = Part("watch", (0, 0, 0), rects_from_pixels(WATCH_RECTS, TEX))
    rings = [ring_z(-.030, .084), ring_z(-.018, CR), ring_z(.008, CR), ring_z(.024, .097), ring_z(.016, .087)]
    p.loft(rings, "case", cap_start=False, cap_end=False)
    disc_xy(p, rings[0], "back")
    # Zifferblatt: Faecher auf dem innersten Ring, UV planar.
    u0, v0, u1, v1 = p.rects["dial"]

    def uv(q):
        return (u0 + (u1 - u0) * (q.x + .087) / .174, v0 + (v1 - v0) * (q.y - CY + .087) / .174)

    inner, mid = rings[-1], V(0, CY, .016)
    for k in range(12):
        tri = [inner[k], inner[(k + 1) % 12], mid]
        verts = [p.bm.verts.new(G(q)) for q in tri]
        p._face(verts, [uv(q) for q in tri])
    # Zeiger: Viertel vor zwoelf (Minute nach links, Stunde kurz vor oben).
    for deg, length, half in ((-90.0, .074, .0075), (-8.0, .058, .010)):
        a = math.radians(deg)
        along = V(math.sin(a), math.cos(a), 0)
        across = V(math.cos(a), -math.sin(a), 0)
        flat_box(p, V(0, CY, .021) + along * (length / 2 - .008), along * (length / 2 + .004), across * half, V(0, 0, .004), "hand")
    p.prism([(q.x, q.y, .018) for q in ring_z(0, .014, 6)], (0, 0, .012), "hub")
    # Deckel: an der linken Seite angeschlagen, nach vorn weit aufgeklappt.
    hinge = V(-CR + .002, CY, .008)
    theta = math.radians(142.0)
    out = V(math.cos(theta), 0, math.sin(theta))                  # von der Angel zur Deckelmitte
    inner_n = V(math.sin(theta), 0, -math.cos(theta))             # Innenseite (bei geschlossenem Deckel nach hinten)
    centre = hinge + out * (CR - .002)

    def lid_ring(depth, r):
        return [centre + out * (r * math.cos(2 * math.pi * (k + .5) / 12)) + V(0, r * math.sin(2 * math.pi * (k + .5) / 12), 0)
                - inner_n * depth for k in range(12)]

    lr = [lid_ring(0.0, .102), lid_ring(.010, .100), lid_ring(.018, .070)]
    p.loft(lr, "case", cap_start=False, cap_end=False)
    disc_xy(p, lr[-1], "back")
    u0, v0, u1, v1 = p.rects["lid"]

    def lid_uv(k):
        a = 2 * math.pi * (k + .5) / 12
        return (u0 + (u1 - u0) * (.5 - .5 * math.cos(a)), v0 + (v1 - v0) * (.5 + .5 * math.sin(a)))

    for k in range(12):
        tri = [lr[0][(k + 1) % 12], lr[0][k], centre]
        verts = [p.bm.verts.new(G(q)) for q in tri]
        p._face(verts, [lid_uv(k + 1), lid_uv(k), ((u0 + u1) / 2, (v0 + v1) / 2)])
    bar(p, hinge + V(0, -.026, 0), hinge + V(0, .026, 0), .009, "crown")
    # Krone und Buegel oben.
    top = CY + CR
    p.loft([circle(0, top - .006, 0, .017, 6), circle(0, top + .022, 0, .022, 6)], "crown", flat_end=True)
    bow_y = top + .042

    def bow(k):
        a = 2 * math.pi * k / 6
        c = V(.025 * math.cos(a), bow_y + .025 * math.sin(a), 0)
        d = V(math.cos(a), math.sin(a), 0)
        return [c + d * .0085, c + V(0, 0, .0085), c - d * .0085, c - V(0, 0, .0085)]

    p.loft([bow(k) for k in range(6)], "chain", closed=True)
    # Die Kette: im Schwung nach rechts oben stehen geblieben; Glieder abwechselnd flach und hochkant.
    path = [V(.012, bow_y + .018, 0), V(.056, bow_y + .040, .004), V(.104, bow_y + .038, .008),
            V(.144, bow_y + .012, .012), V(.168, bow_y - .030, .016), V(.174, bow_y - .078, .018)]
    for i in range(len(path) - 1):
        a, b = path[i], path[i + 1]
        along = (b - a) / 2
        axis = along.normalized()
        side = V(-axis.y, axis.x, 0).normalized()
        wide, thin = (.017, .0045) if i % 2 == 0 else (.0055, .012)
        flat_box(p, a + along, axis * (along.length + .007), side * wide, V(0, 0, thin), "chain" if i % 2 == 0 else "link")
    end = path[-1]
    bar(p, end + V(-.028, -.012, 0), end + V(.028, -.004, 0), .0085, "chain")
    return [p]


SCALE = {"still_hour_b": .87}                                     # die Uhr bleibt in der Breite beim groessten Bestand
BUILD = {"still_hour_a": (build_hourglass, hourglass_atlas), "still_hour_b": (build_watch, watch_atlas)}


def main():
    out = ARGS[0]
    mdir = os.path.join(out, "flach" if FLACH else "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, (maker, atlas) in BUILD.items():
        rects, arr = atlas()
        img = save_image(name, arr, os.path.join(mdir, name + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(coll)
        objs = [q.build(coll, mat, smooth=False) for q in maker()]
        for o in objs:
            o.data.transform(Matrix.Scale(SCALE.get(name, 1.0), 4))
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, name + ".glb"))
        lo, hi = extent(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        used = {tuple(c) for c in arr.reshape(-1, 3).astype(int)}
        print(f"MODELL {name} Dreiecke {tris} Masse x {hi[0] - lo[0]:.3f} y {hi[1] - lo[1]:.3f} z {hi[2] - lo[2]:.3f} Farben {len(used)}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


main()
