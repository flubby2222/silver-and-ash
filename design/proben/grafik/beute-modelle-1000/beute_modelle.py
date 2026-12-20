"""Beute-Modelle fuer Issue #1000: geweihte Munition, Schluessel, Silber, je zwei Varianten (a, b).

Probestueck ausserhalb des Spiels. Erzeugt je Variante ein .glb und eine 64 x 64 Textur (nur Farben der Hauptpalette,
gebackene Schattierung: Lichtkante oben/links, dunkler Fuss, dunkle Kante rechts) nach <Ausgabeordner>/modelle/.
Dazu die Blutphiole als Vergleichsstueck (nur zum Rendern, so wie PickupView sie aus Kaesten zeichnet).

Runde 2 (Standard) erzeugt munition_c/d/e und phiole_a/b; mit Zusatz `r1` hinter dem Ausgabeordner die Stuecke der
Runde 1 (schluessel_a und silber_a sind angenommen, die b-Varianten und munition_a/b bleiben als Option im Skript).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python
        design/proben/grafik/beute-modelle-1000/beute_modelle.py -- <Ausgabeordner>

Koordinaten: Spiel-Achsen (x seitlich, y oben, z vorn), Meter. Ursprung = Mitte des Fusses am Boden; das Spiel hebt
Verbrauchsgueter um 0,12 m und Schluessel um 0,18 m ueber den Boden und dreht sie um y.
"""

import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import bpy  # noqa: E402
from psx import (V, G, Part, rects_from_pixels, save_image, export_material, export_glb, to_game)  # noqa: E402

TEX = 64
_pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf-8"))
PAL = {r["name"]: np.array(r["farben"], float) for k in ("grund", "akzent") for r in _pal[k]}


def ramp(row, idx):
    return np.array([PAL[row][i] for i in idx], float)


# Messing 5 (Royal), Eisen 4 (Forged), Holz 3 (Worn), Blutrot (Vampiric) gehoeren den Kistenstufen: nicht benutzt.
BRASS = ramp("Messing/Gold", [1, 2, 3, 4, 6])
IRON = ramp("Eisen", [0, 1, 2, 3, 6])                 # dunkles Eisen
SILVER = ramp("Eisen", [2, 3, 5, 6, 7])               # kuehl, hell, fast weiss
LEATHER = ramp("Holz", [0, 1, 2, 4])


# --- Malen: Stufen aus der Palette, kein Dithering -----------------------------------------------------------------

def painter(colors, base=0.55, top=0.22, foot=0.30, light=0.22, dark=0.18, frame=None, motif=None, vfun=None,
            stripes=None):
    """Maler fuer ein Feld. t = Helligkeit 0..1 auf der Reihe: oben heller, Fuss dunkler (Verdeckung), Lichtkante
    oben und links, dunkle Kante rechts. frame=(Breite, Farbindex): Rand in fester Stufe. motif=(Funktion, Farbindex).
    vfun: V vorher umrechnen (z. B. fuer Ringe: oben hell, unten dunkel). stripes: (Anzahl, Staerke) Riffelung in u."""
    n = len(colors)

    def f(U, V_):
        Vv = vfun(V_) if vfun else V_
        t = base + top * (Vv - 0.5) * 2 - foot * np.clip((0.3 - Vv) / 0.3, 0, 1)
        t = t + light * ((Vv > 0.88) | (U < 0.1)) - dark * (U > 0.9)
        if stripes:
            t = t + stripes[1] * (((U * stripes[0]) % 1.0) < 0.5)
        idx = np.clip(np.floor(t * n), 0, n - 1).astype(int)
        if frame:
            w, ci = frame
            edge = (U < w) | (U > 1 - w) | (V_ < w) | (V_ > 1 - w)
            idx = np.where(edge, ci, idx)
        if motif:
            idx = np.where(motif[0](U, V_), motif[1], idx)
        return colors[idx]
    return f


def cross(U, V_):
    return ((abs(U - .5) < .1) & (abs(V_ - .5) < .34)) | ((abs(V_ - .56) < .1) & (abs(U - .5) < .26))


def diamond(U, V_):
    d = abs(U - .5) + abs(V_ - .5)
    return (d < .34) & (d > .18) | (d < .08)


def stamp(U, V_):
    return (abs(U - .5) < .09) & (abs(V_ - .5) < .3) | (abs(V_ - .5) < .09) & (abs(U - .5) < .3)


def flat(rgb):
    c = np.array(rgb, float)
    return lambda U, V_: np.broadcast_to(c, U.shape + (3,)).copy()


def grid_rects(names):
    """16 x 16 Felder, vier je Zeile, von links unten."""
    return {nm: ((i % 4) * 16, (i // 4) * 16, (i % 4) * 16 + 16, (i // 4) * 16 + 16) for i, nm in enumerate(names)}


def make_atlas(rects, painters):
    arr = np.zeros((TEX, TEX, 3))
    arr[:] = PAL["Stein"][0]
    for nm, (x0, y0, x1, y1) in rects.items():
        h, w = y1 - y0, x1 - x0
        U, V_ = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
        arr[y0:y1, x0:x1] = painters[nm](U, V_)
    return arr


# --- Geometrie-Helfer ---------------------------------------------------------------------------------------------

def circle(cx, y, cz, r, n, phase=0.0):
    return [V(cx + r * math.cos(phase + 2 * math.pi * k / n), y, cz + r * math.sin(phase + 2 * math.pi * k / n))
            for k in range(n)]


def frustum(part, cx, y0, cz, r0, y1, r1, n, rect, phase=0.0):
    """Konvexer Stumpf (r1 = 0: Spitze), Achse senkrecht."""
    a = circle(cx, y0, cz, r0, n, phase)
    if r1 <= 0:
        t = V(cx, y1, cz)
        polys = [[a[k], a[(k + 1) % n], t] for k in range(n)] + [list(reversed(a))]
    else:
        b = circle(cx, y1, cz, r1, n, phase)
        polys = [[a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]] for k in range(n)] + [list(a), list(reversed(b))]
    return part.convex(polys, rect)


def rot_y(p, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return V(c * p.x + s * p.z, p.y, -s * p.x + c * p.z)


def box_rot(part, cx, y0, cz, hx, h, hz, yaw, rect):
    """Quader um die senkrechte Achse gedreht."""
    pts = [rot_y(V(x, 0, z), yaw) + V(cx, y0, cz) for x, z in ((-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz))]
    return part.prism([(p.x, p.y, p.z) for p in pts], (0, h, 0), rect)


# --- 1. Geweihte Munition -----------------------------------------------------------------------------------------

def ammo_a_atlas():
    names = ["rim", "case", "bullet", "tip", "band"]
    rects = grid_rects(names)
    p = {"rim": painter(BRASS, base=.5, frame=(.1, 0)),
         "case": painter(BRASS, base=.62, top=.25, foot=.34, light=.2),
         "bullet": painter(SILVER, base=.55, top=.25, foot=.3),
         "tip": painter(SILVER, base=.85, top=.12, foot=.1, light=.1),
         "band": painter(LEATHER, base=.5, top=.2, foot=.25, frame=(.07, 0), motif=(cross, 3))}
    return rects, make_atlas(rects, p)


def cartridge(part, cx, cz, case_top, n=6):
    """Rand, Huelse, Geschoss, Spitze: vier Koerper, jeder geschlossen."""
    frustum(part, cx, 0.0, cz, 0.043, 0.022, 0.043, n, "rim")
    frustum(part, cx, 0.022, cz, 0.036, case_top, 0.032, n, "case")
    frustum(part, cx, case_top, cz, 0.030, case_top + 0.085, 0.024, n, "bullet")
    frustum(part, cx, case_top + 0.085, cz, 0.024, case_top + 0.15, 0.0, n, "tip")


def build_ammo_a():
    part = Part("ammo", (0, 0, 0), rects_from_pixels(ammo_a_atlas()[0], TEX))
    # Drei Huelsen im Dreieck, die mittlere hoeher: Silhouette wie eine Flamme.
    cartridge(part, 0.0, 0.045, 0.19)
    cartridge(part, -0.058, -0.04, 0.14)
    cartridge(part, 0.058, -0.04, 0.14)
    # Lederband mit Kreuz um die Huelsen (ein Sechseck, die Huelsen ragen durch).
    ring = [(0.0, 0.10, 0.12), (0.105, 0.10, 0.045), (0.105, 0.10, -0.095), (0.0, 0.10, -0.125),
            (-0.105, 0.10, -0.095), (-0.105, 0.10, 0.045)]
    part.prism(ring, (0, 0.045, 0), "band")
    return [part]


def ammo_b_atlas():
    names = ["boxside", "boxtop", "strap", "bullet", "tip"]
    rects = grid_rects(names)
    p = {"boxside": painter(IRON, base=.5, frame=(.1, 0), motif=(cross, 4)),
         "boxtop": painter(IRON, base=.12, top=.05, foot=0, light=0, dark=0),
         "strap": painter(BRASS, base=.55, top=.2, foot=.3),
         "bullet": painter(SILVER, base=.55, top=.25, foot=.3),
         "tip": painter(SILVER, base=.85, top=.12, foot=.1, light=.1)}
    return rects, make_atlas(rects, p)


def build_ammo_b():
    part = Part("ammo", (0, 0, 0), rects_from_pixels(ammo_b_atlas()[0], TEX))
    hx, hz, h = 0.135, 0.075, 0.085
    part.box((-hx, 0, -hz), (hx, h, hz), lambda n: "boxtop" if n.y > 0.9 else "boxside")
    for x in (-0.095, 0.095):                                      # Messingbaender ueber die Kiste
        part.box((x - 0.016, 0, -hz - 0.008), (x + 0.016, h + 0.004, hz + 0.008), "strap")
    for x in (-0.075, 0.0, 0.075):                                 # zwei Reihen Geschosse, Spitzen nach oben
        for z in (-0.036, 0.036):
            frustum(part, x, h, z, 0.029, h + 0.07, 0.026, 6, "bullet")
            frustum(part, x, h + 0.07, z, 0.026, h + 0.14, 0.0, 6, "tip")
    return [part]


# --- 2. Schluessel ------------------------------------------------------------------------------------------------

def key_a_atlas():
    names = ["brass", "ring"]
    rects = grid_rects(names)
    p = {"brass": painter(BRASS, base=.6, top=.25, foot=.3, light=.2),
         "ring": painter(BRASS, base=.62, top=.5, foot=.0, light=.15, vfun=lambda v: 2 * abs(v - .5))}
    return rects, make_atlas(rects, p)


def torus(part, cx, cy, big, small, nu, nv, rect):
    rings = []
    for i in range(nu):
        phi = 2 * math.pi * i / nu                                 # von oben aus herum
        radial = V(math.sin(phi), math.cos(phi), 0)
        centre = V(cx, cy, 0) + radial * big
        rings.append([centre + radial * small * math.cos(2 * math.pi * k / nv) + V(0, 0, 1) * small * math.sin(2 * math.pi * k / nv)
                      for k in range(nv)])
    return part.loft(rings, rect, closed=True)


def build_key_a():
    part = Part("key", (0, 0, 0), rects_from_pixels(key_a_atlas()[0], TEX))
    torus(part, 0.0, 0.31, 0.058, 0.018, 10, 5, "ring")
    frustum(part, 0.0, 0.0, 0.0, 0.021, 0.24, 0.021, 6, "brass")            # Schaft
    frustum(part, 0.0, 0.165, 0.0, 0.034, 0.185, 0.034, 6, "brass")          # zwei Wulstringe
    frustum(part, 0.0, 0.200, 0.0, 0.034, 0.220, 0.034, 6, "brass")
    part.box((0.0, 0.012, -0.017), (0.095, 0.052, 0.017), "brass")           # Bart: zwei Zaehne
    part.box((0.0, 0.080, -0.017), (0.068, 0.112, 0.017), "brass")
    return [part]


def key_b_atlas():
    names = ["iron", "spike", "gem", "brass"]
    rects = grid_rects(names)
    p = {"iron": painter(IRON, base=.55, top=.25, foot=.3, light=.2),
         "spike": painter(IRON, base=.8, top=.15, foot=.1, light=.1),
         "gem": painter(BRASS, base=.7, top=.3, foot=.2, frame=(.12, 0)),
         "brass": painter(BRASS, base=.6, top=.25, foot=.3)}
    return rects, make_atlas(rects, p)


def build_key_b():
    part = Part("key", (0, 0, 0), rects_from_pixels(key_b_atlas()[0], TEX))
    frustum(part, 0.0, 0.0, 0.0, 0.021, 0.27, 0.021, 6, "iron")              # Schaft
    frustum(part, 0.0, 0.15, 0.0, 0.034, 0.175, 0.034, 6, "brass")           # Messingwulst
    y0, y1, hw = 0.265, 0.31, 0.022
    part.box((-0.10, y0, -hw), (0.10, y1, hw), "iron")                       # Kreuz in zwei Ebenen
    part.box((-hw, y0, -0.10), (hw, y1, 0.10), "iron")
    for sx, sz in ((1, 0), (-1, 0), (0, 1), (0, -1)):                        # gotische Spitzen an den Armen
        base = (sx * 0.10, (y0 + y1) / 2, sz * 0.10)
        tip = (sx * 0.145, (y0 + y1) / 2, sz * 0.145)
        part.spike(base, tip, 0.032, "spike")
    part.box((-0.032, y1, -0.032), (0.032, y1 + 0.05, 0.032), "gem")         # Knauf ueber der Kreuzung
    part.box((0.0, 0.012, -0.020), (0.09, 0.048, 0.020), "iron")             # Bart: drei Zaehne
    part.box((0.0, 0.078, -0.020), (0.065, 0.110, 0.020), "iron")
    part.box((0.0, 0.140, -0.020), (0.09, 0.168, 0.020), "iron")
    return [part]


# --- 3. Silber ----------------------------------------------------------------------------------------------------

def silver_a_atlas():
    names = ["face", "rim"]
    rects = grid_rects(names)
    p = {"face": painter(SILVER, base=.62, top=.2, foot=.15, light=.2, frame=(.07, 1), motif=(diamond, 0)),
         "rim": painter(SILVER, base=.4, top=.2, foot=.3, light=.15, stripes=(8, .3))}
    return rects, make_atlas(rects, p)


def coin(part, centre, normal, up_axis, r, thick, n, face_n):
    """Muenze: Scheibe in der Ebene senkrecht zu normal (Einheitsvektor), Dicke entgegen normal."""
    side = normal.cross(up_axis).normalized()
    up = side.cross(normal).normalized()
    pts = [centre + side * r * math.cos(2 * math.pi * k / n) + up * r * math.sin(2 * math.pi * k / n) for k in range(n)]
    off = -normal * thick
    return part.prism([(p.x, p.y, p.z) for p in pts], (off.x, off.y, off.z),
                      lambda nn: "face" if abs(nn.dot(face_n)) > 0.9 else "rim")


def build_silver_a():
    part = Part("silver", (0, 0, 0), rects_from_pixels(silver_a_atlas()[0], TEX))
    up = V(0, 1, 0)
    r, th = 0.09, 0.024
    for i, (dx, dz) in enumerate(((0, 0), (0.008, -0.006), (-0.006, 0.008), (0.004, 0.004))):   # liederlicher Stapel
        coin(part, V(dx, th * (i + 1), dz), up, V(1, 0, 0), r, th, 10, up)
    # eine Muenze lehnt aufrecht am Stapel, Vorderseite nach aussen
    a = math.radians(68)
    nrm = V(math.sin(a), math.cos(a), 0)
    d = V(-math.cos(a), math.sin(a), 0)
    contact_x = 0.092 + 0.1 * 0 + 0.0
    centre = V(contact_x, 0.0, 0.0) + d * r + nrm * 0.004
    centre = V(0.125 - math.cos(a) * r, math.sin(a) * r + 0.002, 0.0) + nrm * 0.0
    coin(part, centre + nrm * th, nrm, V(0, 0, 1), r, th, 10, nrm)
    return [part]


def silver_b_atlas():
    names = ["top", "side", "end"]
    rects = grid_rects(names)
    p = {"top": painter(SILVER, base=.72, top=.15, foot=.1, light=.2, frame=(.09, 1), motif=(stamp, 0)),
         "side": painter(SILVER, base=.5, top=.3, foot=.3, light=.2),
         "end": painter(SILVER, base=.3, top=.25, foot=.3, light=.1, dark=.1)}
    return rects, make_atlas(rects, p)


def ingot(part, cx, y0, cz, length, depth, h, yaw):
    """Barren: Trapez im Querschnitt (unten breiter), Laenge entlang x, um y gedreht."""
    hl, hb, ht = length / 2, depth / 2, depth / 2 - 0.016
    prof = [(-hl, y0, -hb), (-hl, y0, hb), (-hl, y0 + h, ht), (-hl, y0 + h, -ht)]     # Endflaeche bei -x
    pts = [rot_y(V(*p), yaw) + V(cx, 0, cz) for p in prof]
    off = rot_y(V(length, 0, 0), yaw)

    def which(n):
        if n.y > 0.9:
            return "top"
        return "end" if abs(n.y) < 0.5 and abs(n.dot(off.normalized())) > 0.9 else "side"
    return part.prism([(p.x, p.y, p.z) for p in pts], (off.x, 0, off.z), which)


def build_silver_b():
    part = Part("silver", (0, 0, 0), rects_from_pixels(silver_b_atlas()[0], TEX))
    L, D, H = 0.19, 0.092, 0.055
    ingot(part, 0.0, 0.0, -0.049, L, D, H, 3)                       # zwei nebeneinander
    ingot(part, 0.004, 0.0, 0.049, L, D, H, -4)
    ingot(part, 0.0, H + 0.001, 0.0, L, D, H, 92)                   # einer quer obenauf
    return [part]


# --- Vergleich: Blutphiole, wie PickupView sie aus Kaesten zeichnet ---------------------------------------------------

def vial_atlas():
    names = ["glass", "blood", "neck", "cork"]
    rects = grid_rects(names)
    cols = {"glass": (120, 14, 26), "blood": (230, 40, 50), "neck": (180, 170, 175), "cork": (110, 74, 46)}
    return rects, make_atlas(rects, {k: flat(v) for k, v in cols.items()})


def build_vial():
    part = Part("vial", (0, 0, 0), rects_from_pixels(vial_atlas()[0], TEX))
    part.box((-0.07, 0.0, -0.07), (0.07, 0.16, 0.07), "glass")
    part.box((-0.05, 0.01, -0.075), (0.05, 0.13, 0.075), "blood")
    part.box((-0.03, 0.16, -0.03), (0.03, 0.22, 0.03), "neck")
    part.box((-0.0375, 0.2175, -0.0375), (0.0375, 0.2525, 0.0375), "cork")
    return [part]


# --- Runde 2: einzelne Patronen und Blutphiole als richtiges Modell ------------------------------------------------

def rotz(p, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return V(p.x * c - p.y * s, p.x * s + p.y * c, p.z)


def moved(part, before, fn):
    """Alle seit before neu angelegten Ecken (Spiel-Achsen) durch fn schicken."""
    for v in part.bm.verts:
        if v not in before:
            g = to_game(v.co)
            v.co = G(fn(V(g.x, g.y, g.z)))


def recentre(part):
    """Fussmitte = Mitte der Grundflaeche der Huellbox, tiefster Punkt auf y = 0 (Spiel-Achsen)."""
    pts = [to_game(v.co) for v in part.bm.verts]
    lo = V(min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))
    hi = V(max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))
    d = V(-(lo.x + hi.x) / 2, -lo.y, -(lo.z + hi.z) / 2)
    for v in part.bm.verts:
        g = to_game(v.co)
        v.co = G(V(g.x, g.y, g.z) + d)


def ammo2_atlas():
    names = ["rim", "case", "bullet", "tip"]
    rects = grid_rects(names)
    mouth = lambda U, V_: (V_ > 0.88) & (V_ < 0.95)
    groove = lambda U, V_: (V_ > 0.06) & (V_ < 0.16)
    p = {"rim": painter(BRASS, base=.5, frame=(.1, 0)),
         "case": painter(BRASS, base=.62, top=.25, foot=.34, light=.2,
                         motif=(lambda U, V_: groove(U, V_) | mouth(U, V_), 0)),
         "bullet": painter(SILVER, base=.62, top=.25, foot=.2),
         "tip": painter(SILVER, base=.9, top=.1, foot=.05, light=.1)}
    return rects, make_atlas(rects, p)


def cartridge2(part, n, shoulder, tf):
    """Eine Patrone senkrecht (Fussmitte = Ursprung), danach durch tf (Spiel-Achsen) gelegt. Rand, Huelse
    (mit dunkler Rille und hellem Mundsaum), Geschoss aus Silber, Spitze fast weiss."""
    before = set(part.bm.verts)
    frustum(part, 0.0, 0.0, 0.0, 0.042, 0.018, 0.042, n, "rim")
    if shoulder:
        frustum(part, 0.0, 0.018, 0.0, 0.036, 0.15, 0.033, n, "case")
        frustum(part, 0.0, 0.15, 0.0, 0.033, 0.185, 0.025, n, "case")
        frustum(part, 0.0, 0.185, 0.0, 0.025, 0.245, 0.023, n, "bullet")
        frustum(part, 0.0, 0.245, 0.0, 0.023, 0.275, 0.013, n, "tip")
        frustum(part, 0.0, 0.275, 0.0, 0.013, 0.30, 0.0, n, "tip")
    else:
        frustum(part, 0.0, 0.018, 0.0, 0.036, 0.17, 0.032, n, "case")
        frustum(part, 0.0, 0.17, 0.0, 0.026, 0.235, 0.024, n, "bullet")
        frustum(part, 0.0, 0.235, 0.0, 0.024, 0.295, 0.0, n, "tip")
    moved(part, before, tf)


def build_ammo_c():
    """Eine grosse Patrone, 28 Grad geneigt, schwebend."""
    part = Part("ammo", (0, 0, 0), rects_from_pixels(ammo2_atlas()[0], TEX))
    cartridge2(part, 10, True, lambda p: rotz(p - V(0, 0.15, 0), -28))
    recentre(part)
    return [part]


def lying(x, y, z, yaw, nose_up=18):
    """Patrone liegend, Spitze nach +x, um y gedreht, Mitte der Patrone bei (x, y, z)."""
    return lambda p: rot_y(rotz(p - V(0, 0.15, 0), -(90 - nose_up)), yaw) + V(x, y, z)


def build_ammo_d():
    """Drei lose Patronen, hingeworfen: zwei gekreuzt, die dritte daneben in Gegenrichtung."""
    part = Part("ammo", (0, 0, 0), rects_from_pixels(ammo2_atlas()[0], TEX))
    cartridge2(part, 6, False, lying(0.0, 0.055, 0.0, 12))
    cartridge2(part, 6, False, lying(0.0, 0.145, 0.0, -38))
    cartridge2(part, 6, False, lying(-0.015, 0.05, 0.14, 190, 10))
    recentre(part)
    return [part]


def build_ammo_e():
    """Drei Patronen aufgefaechert, Spitzen nach oben, die mittlere hoeher."""
    part = Part("ammo", (0, 0, 0), rects_from_pixels(ammo2_atlas()[0], TEX))
    cartridge2(part, 6, False, lambda p: rotz(p, 17) + V(-0.07, 0.0, 0.0))
    cartridge2(part, 6, False, lambda p: p + V(0.0, 0.045, 0.0))
    cartridge2(part, 6, False, lambda p: rotz(p, -17) + V(0.07, 0.0, 0.0))
    recentre(part)
    return [part]


# Blutphiole. Rot nur aus Blutrot 1, 2, 6 und 7: Stufen 3 bis 5 (150,20,30 bis 200,30,40) gehoeren Vampiric.
BLOOD = ramp("Blutrot", [1, 2, 6, 7])
GLASS = ramp("Eisen", [1, 2, 3, 5])                    # Glas ueber dem Fuellstand: kuehl, dunkel (nicht Eisen 4)
GLINT = PAL["Eisen"][6]
CORK = ramp("Holz", [0, 1, 2, 4, 5])                   # nicht Holz 3


def glass_painter(n, segs, fill, glint_faces):
    """Glaskoerper als Loft: u = n Seiten, v = segs Abschnitte. Unter fill: Blut, mit hellem Spiegel in der oberen
    Haelfte des letzten Blutabschnitts; darueber leeres Glas. Je Seite: linke Spalte hell, rechte dunkel, auf
    glint_faces ein Lichtstreifen (Glas ueber Lichtkante)."""
    def f(U, V_):
        pos, sv = U * n, V_ * segs
        k = np.clip(np.floor(pos).astype(int), 0, n - 1)
        fu = pos - k
        s = np.clip(np.floor(sv).astype(int), 0, segs - 1)
        fv = sv - s
        left, right = fu < 0.25, (fu > 0.75) & (k % 2 == 0)
        liquid = s < fill
        bi = np.where(right, 1, 2)
        bi = np.where(left & np.isin(k, glint_faces), 3, bi)
        bi = np.where((s == 0) & (fv < 0.5), 0, bi)                    # dicker Glasboden: dunkelstes Blut
        bi = np.where((s == fill - 1) & (fv >= 0.5), np.where(right, 2, 3), bi)   # Spiegel
        gi = np.where(right, 0, np.where(left, 2, 1))
        gi = np.where(s == segs - 1, np.where(right, 1, 3), gi)          # Mundstueck heller
        out = np.where(liquid[..., None], BLOOD[bi], GLASS[gi])
        glint = left & np.isin(k, glint_faces) & (s > 0) & (s < segs - 1)
        return np.where(glint[..., None], GLINT, out)
    return f


def vial_new_atlas():
    rects = {"body_a": (0, 0, 32, 24), "body_b": (0, 24, 32, 40), "cork": (40, 0, 56, 16), "metal": (40, 16, 56, 32),
             "metal2": (40, 32, 56, 48)}
    p = {"body_a": glass_painter(8, 6, 4, [1, 5]),
         "body_b": glass_painter(8, 4, 2, [1, 5]),
         "cork": painter(CORK, base=.55, top=.25, foot=.2, light=.2),
         "metal": painter(BRASS, base=.6, top=.25, foot=.3, light=.2),
         "metal2": painter(BRASS, base=.45, top=.2, foot=.25, light=.15, frame=(.12, 0))}
    return rects, make_atlas(rects, p)


def revolve(part, prof, n, rect):
    return part.loft([circle(0.0, y, 0.0, r, n) for r, y in prof], rect)


def build_vial_a():
    """Bauchiges Flaeschchen: Glaskoerper mit Blut bis zur Schulter, Messingkragen, Korken."""
    part = Part("vial", (0, 0, 0), rects_from_pixels(vial_new_atlas()[0], TEX))
    revolve(part, [(0.040, 0.0), (0.070, 0.022), (0.083, 0.07), (0.074, 0.115), (0.040, 0.15), (0.027, 0.185),
                   (0.027, 0.218)], 8, "body_a")
    frustum(part, 0.0, 0.190, 0.0, 0.033, 0.215, 0.033, 8, "metal")
    frustum(part, 0.0, 0.212, 0.0, 0.030, 0.265, 0.037, 8, "cork")
    return [part]


def build_vial_b():
    """Schlanke Phiole in Messingfassung: Fusskappe, vier Streben, Kragen, Stopfen."""
    part = Part("vial", (0, 0, 0), rects_from_pixels(vial_new_atlas()[0], TEX))
    revolve(part, [(0.046, 0.035), (0.046, 0.06), (0.046, 0.17), (0.038, 0.20), (0.026, 0.225)], 8, "body_b")
    frustum(part, 0.0, 0.0, 0.0, 0.052, 0.04, 0.052, 8, "metal2")
    for deg in (0, 90, 180, 270):
        a = math.radians(deg)
        box_rot(part, 0.047 * math.cos(a), 0.035, 0.047 * math.sin(a), 0.005, 0.18, 0.007, -deg, "metal2")
    frustum(part, 0.0, 0.205, 0.0, 0.034, 0.235, 0.034, 8, "metal2")
    frustum(part, 0.0, 0.235, 0.0, 0.032, 0.250, 0.032, 8, "metal")                 # runder Deckel
    frustum(part, 0.0, 0.250, 0.0, 0.016, 0.275, 0.016, 8, "metal2")                # Knauf, oben flach
    return [part]


NEU = {
    "munition_c": (build_ammo_c, ammo2_atlas),
    "munition_d": (build_ammo_d, ammo2_atlas),
    "munition_e": (build_ammo_e, ammo2_atlas),
    "phiole_a": (build_vial_a, vial_new_atlas),
    "phiole_b": (build_vial_b, vial_new_atlas),
}


MODELLE = {
    "munition_a": (build_ammo_a, ammo_a_atlas),
    "munition_b": (build_ammo_b, ammo_b_atlas),
    "schluessel_a": (build_key_a, key_a_atlas),
    "schluessel_b": (build_key_b, key_b_atlas),
    "silber_a": (build_silver_a, silver_a_atlas),
    "silber_b": (build_silver_b, silver_b_atlas),
}
REFERENZ = {"blutphiole": (build_vial, vial_atlas)}
LIFT = {"munition": 0.12, "schluessel": 0.18, "silber": 0.0, "blutphiole": 0.12, "phiole": 0.12}      # Schwebehoehe im Spiel


def alle():
    return {**MODELLE, **REFERENZ, **NEU}


def extent(objs):
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for o in objs:
        for c in o.bound_box:
            g = to_game(o.matrix_world @ V(*c))
            lo, hi = np.minimum(lo, (g.x, g.y, g.z)), np.maximum(hi, (g.x, g.y, g.z))
    return lo, hi


# Beute muss aus 5 m lesbar sein (1 m = 68 Pixel): Silber und Munition sind gegenueber der echten Groesse vergroessert.
SCALE = {"munition_a": 1.2, "munition_b": 1.2, "silber_a": 1.45, "silber_b": 1.5,
         "munition_c": 1.4, "munition_d": 1.3, "munition_e": 1.3, "phiole_a": 1.3, "phiole_b": 1.3}


def build(name, mat, coll):
    """Teile von name in Sammlung coll bauen (Material mat), Massstab aus SCALE (Ursprung = Fussmitte)."""
    from mathutils import Matrix
    maker, _ = alle()[name]
    objs = [p.build(coll, mat, smooth=False) for p in maker()]
    if name in SCALE:
        for o in objs:
            o.data.transform(Matrix.Scale(SCALE[name], 4))
            o.data.update()
    return objs


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out = args[0]
    # Runde 2 (Standard): nur die neuen Stuecke. Zusatz "r1": die sechs Stuecke der Runde 1 (schluessel_a, silber_a gelten).
    todo = MODELLE if "r1" in args[1:] else NEU
    mdir = os.path.join(out, "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, (maker, atlas) in todo.items():
        rects, arr = atlas()
        img = save_image(name, arr, os.path.join(mdir, name + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(coll)
        objs = build(name, mat, coll)
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, name + ".glb"))
        lo, hi = extent(objs)
        tris = sum(len(o.data.polygons) for o in objs)
        used = {tuple(c) for c in arr.reshape(-1, 3).astype(int)}
        print(f"MODELL {name} Dreiecke {tris} Masse x {hi[0] - lo[0]:.3f} y {hi[1] - lo[1]:.3f} z {hi[2] - lo[2]:.3f} "
              f"Farben {len(used)}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
