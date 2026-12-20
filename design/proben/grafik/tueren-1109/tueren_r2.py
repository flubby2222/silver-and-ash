"""Tuerproben Runde 2 fuer Issue #1109: verschlossene Fassungen des Truhentors L1 (V1, V2) und drei schlichte Haendlertueren (N1 bis N3).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/tueren-1109/tueren_r2.py

Baut auf tueren.py (Runde 1: Masse, Maler, Bausteine) auf, aendert nichts daran. L1 selbst bleibt unveraendert (angenommen).
V1 Vorhaengeschloss und Riegel ueber der Mitte, V2 schwerer Querbalken mit Eisenschellen, Messingkette im Kreuz und dasselbe Schloss.
N1 kaum (nur eine Muenzscheibe), N2 klein (Waagen-Schildchen), N3 mittel (Laterne im Bogenfeld und Guckfenster mit Gitter).
Haendlertueren: gleiche Bauart wie L1 (Bretter, Querbaender, Bogenband), mittleres Holz, mattes Bronze statt hellem Messing.
Schlosskoerper und Kette liegen auf Rechtecken, die L1 nicht braucht (glass, stripe, blue, bone): kein neues Atlas-Layout.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bpy  # noqa: E402
import tueren as T  # noqa: E402
from tueren import (Part, bar, poly, disc, half_poly, arch_band, leaf, lvl, grain, blob, mix, planks_painter, metal_painter,  # noqa: E402
                    flat_painter, plate_painter, atlas, PX, SPRING, THICK, colours_of, save_image, export_material, export_glb,
                    report_parts, ROWS)

OUT = os.path.join(HERE, "modelle")
PF = lambda s, x0, x1: (s * x0, s * x1)   # noqa: E731  (Spanne auf der Seite s)


def seg_pts(a, b, w):
    """Rechteck um die Strecke a-b mit Breite w."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    L = math.hypot(dx, dy)
    nx, ny = -dy / L * w / 2, dx / L * w / 2
    return [(a[0] + nx, a[1] + ny), (b[0] + nx, b[1] + ny), (b[0] - nx, b[1] - ny), (a[0] - nx, a[1] - ny)]


def chain(p, s, a, b, rect="stripe", link=0.15, pitch=0.205, w=0.06, proud=0.04):
    """Kettenglieder (Rechtecke mit Luecke) von a nach b, an der Fuge geteilt; nur Vorderseite."""
    L = math.hypot(b[0] - a[0], b[1] - a[1])
    n = int(L / pitch)
    ux, uy = (b[0] - a[0]) / L, (b[1] - a[1]) / L
    for k in range(n + 1):
        t0 = k * pitch
        p0 = (a[0] + ux * t0, a[1] + uy * t0)
        p1 = (a[0] + ux * (t0 + link), a[1] + uy * (t0 + link))
        q = half_poly(seg_pts(p0, p1, w), s)
        if len(q) >= 3 and max(abs(x) for x, _ in q) > 0.02:
            poly(p, q, rect, proud, which=(1,))


# --- Maler ---------------------------------------------------------------------------------------------------------------------

def body_painter(row="Messing/Gold", base=4.9, seed=61):
    """Schlosskoerper: heller Rand oben, dunkler unten, Rahmenlinie (symmetrisch, an der Fuge geteilt)."""
    def paint(U, V_):
        h, w = U.shape
        x = base + grain(h, w, 4, 4, seed) * 0.5 + (V_ > 0.72) * 1.2 - (V_ < 0.22) * 1.6
        m = np.minimum(U, 1 - U)
        x = x - (m < 0.05) * 1.2 - ((V_ < 0.06) | (V_ > 0.95)) * 1.0
        return lvl(row, x)
    return paint


def beam_painter(seed=71):
    """Querbalken: dunkles Holz, waagerechte Maserung, Licht oben, Schatten unten."""
    def paint(U, V_):
        h, w = U.shape
        x = 1.9 + grain(h, w, 10, 2, seed) * 1.2 + (V_ > 0.8) * 0.9 - (V_ < 0.2) * 1.2
        return lvl("Holz", x)
    return paint


def sign_painter(half, seed=81):
    """Waagen-Schildchen: Bronzeplatte, Rand, darauf eine kleine Waage in hellem Bronze. half = +1 rechte, -1 linke Haelfte der Platte."""
    def paint(U, V_):
        h, w = U.shape
        X = (U if half > 0 else U - 1.0)            # -1..1 ueber die ganze Platte, 0 = Fuge
        Y = V_
        x = 2.4 + grain(h, w, 4, 4, seed) * 0.4
        edge = np.minimum(1 - np.abs(X), np.minimum(Y, 1 - Y) * 2)
        x = x + ((edge > 0.06) & (edge < 0.16)) * 1.0 - (edge < 0.06) * 1.6
        inner = np.zeros_like(X, bool)
        ax = np.abs(X)
        bal = (np.abs(Y - 0.74) < 0.055) & (ax < 0.72)                      # Balken
        col = (ax < 0.06) & (Y > 0.18) & (Y < 0.80)                         # Saeule
        foot = (np.abs(Y - 0.20) < 0.055) & (ax < 0.28)                     # Fuss
        pan = (Y > 0.36) & (Y < 0.48) & (np.abs(ax - 0.56) < 0.17 * (0.4 + (Y - 0.36) / 0.12 * 0.6))   # Schale
        rope = (np.abs(ax - 0.56) < 0.17 * (Y - 0.36) / 0.12 * 0.0 + 0.03) & (Y >= 0.48) & (Y < 0.74) # Haenger
        inner = bal | col | foot | pan | rope
        x = np.where(inner, 5.0, x)
        return lvl("Messing/Gold", x)
    return paint


def coin_painter(seed=91):
    def paint(U, V_):
        h, w = U.shape
        r = np.hypot(U - 0.5, V_ - 0.5) * 2
        x = 3.6 + grain(h, w, 3, 3, seed) * 0.4 + (V_ > 0.6) * 0.9 - (V_ < 0.3) * 1.0
        x = x - ((r > 0.62) & (r < 0.76)) * 1.5
        return lvl("Messing/Gold", x)
    return paint


def lamp_painter(seed=95):
    """Laterne: warmes Licht, Sprossenkreuz dunkel."""
    def paint(U, V_):
        h, w = U.shape
        x = 4.9 + blob(U, V_, 0.5, 0.5, 0.6, 0.6) * 1.0 + grain(h, w, 3, 3, seed) * 0.3
        col = lvl("Messing/Gold", x)
        lead = (np.abs(U - 0.5) < 0.07) | (np.abs(V_ - 0.5) < 0.07)
        return mix(col, ROWS["Eisen"][1].astype(float), lead.astype(float))
    return paint


def grille_painter():
    def paint(U, V_):
        h, w = U.shape
        return lvl("Holz", 0.2 + grain(h, w, 3, 3, 99) * 0.4 + 0 * U)
    return paint


# --- verschlossene Fassungen von L1 --------------------------------------------------------------------------------------------

def l1_basis(extra_painters):
    ys = (0.30, 0.98, 1.66)
    shadows = [((y - 0.14) / SPRING, (y - 0.065) / SPRING) for y in ys]
    pain = {"planks": planks_painter("Holz", 5.0, shadows=shadows, seed=11), "edge": flat_painter("Holz", 3.0, seed=12),
            "iron": metal_painter("Eisen", 2.2, rivets=0), "brass": metal_painter("Messing/Gold", 4.6, rivets=5, seed=13),
            "dark": flat_painter("Holz", 0.0), "glass": metal_painter("Eisen", 2.6, rivets=3, seed=62),
            "stripe": metal_painter("Messing/Gold", 3.6, rivets=0, seed=63), "blue": flat_painter("Holz", 0.0),
            "bone": body_painter(), "plate": plate_painter()}
    pain.update(extra_painters)
    return ys, pain


def schloss(p, s):
    """Vorhaengeschloss an der Fuge: Hasp-Platte, Koerper (Messing), Buegel (Eisen), Schluesselloch."""
    bar(p, s * 0.012, s * 0.20, 0.96, 1.46, "glass", 0.05)                  # Platte hinter dem Schloss
    bar(p, s * 0.012, s * 0.18, 0.80, 1.10, "bone", 0.10)                   # Koerper
    bar(p, s * 0.012, s * 0.045, 0.90, 1.02, "dark", 0.105)                 # Schluesselloch (Schlitz)
    for x0, x1 in ((0.075, 0.115),):                                        # Buegel: ein Schenkel je Seite, Joch ueber die Fuge
        bar(p, s * x0, s * x1, 1.10, 1.34, "iron", 0.11)
    bar(p, s * 0.012, s * 0.115, 1.30, 1.35, "iron", 0.11)


def v1():
    ys, pain = l1_basis({})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        for y in ys:
            bar(p, s * PX, s * 0.012, y - 0.07, y + 0.07, "brass", 0.03)
        for y0, y1 in ((0.0, 0.2), (1.8, SPRING)):
            bar(p, s * PX, s * (PX - 0.075), y0, y1, "brass", 0.035)
        arch_band(p, s, 0.10, 0.07, "brass")
        bar(p, s * 0.012, s * 0.64, 1.16, 1.32, "iron", 0.075)              # Riegel ueber der Mitte
        bar(p, s * 0.56, s * 0.68, 1.06, 1.42, "iron", 0.09)                # Halter
        schloss(p, s)
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


def v2():
    ys, pain = l1_basis({"dark": beam_painter()})
    pain["iron"] = metal_painter("Eisen", 2.0, rivets=0)
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        for y in ys:
            bar(p, s * PX, s * 0.012, y - 0.07, y + 0.07, "brass", 0.03)
        for y0, y1 in ((0.0, 0.2), (1.8, SPRING)):
            bar(p, s * PX, s * (PX - 0.075), y0, y1, "brass", 0.035)
        arch_band(p, s, 0.10, 0.07, "brass")
        chain(p, s, (-0.86, 0.26), (0.86, 1.70))                            # Kette im Kreuz, unter Balken und Schloss
        chain(p, s, (-0.86, 1.70), (0.86, 0.26))
        bar(p, s * PX, s * 0.012, 1.12, 1.36, "dark", 0.10)                 # Querbalken
        for x0, x1 in ((0.20, 0.32), (0.74, 0.86)):                         # Eisenschellen
            bar(p, s * x0, s * x1, 1.06, 1.42, "iron", 0.12)
        schloss(p, s)
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


# --- Haendlertueren ---------------------------------------------------------------------------------------------------------------

WOOD, BRONZE = 3.2, 2.9


def haendler_basis(extra):
    shadows = [((y - 0.10) / SPRING, (y - 0.05) / SPRING) for y in (0.40, 1.60)]
    pain = {"planks": planks_painter("Holz", WOOD, shadows=shadows, seed=31, knots=3), "edge": flat_painter("Holz", WOOD - 1.4, seed=32),
            "iron": metal_painter("Eisen", 2.0, rivets=0), "brass": metal_painter("Messing/Gold", BRONZE, rivets=4, seed=33),
            "dark": flat_painter("Holz", 0.0), "glass": flat_painter("Holz", 0.0), "stripe": flat_painter("Holz", 0.0),
            "blue": flat_painter("Holz", 0.0), "bone": flat_painter("Holz", 0.0), "plate": flat_painter("Holz", 0.0)}
    pain.update(extra)
    return pain


def haendler_leaf(name, s):
    p = leaf(name, s)
    for y in (0.42, 1.58):                                                 # zwei Querbaender
        bar(p, s * PX, s * 0.012, y - 0.07, y + 0.07, "brass", 0.03)
    bar(p, s * PX, s * 0.012, 0.0, 0.10, "brass", 0.03)                    # Fussleiste
    for y0, y1 in ((0.0, 0.18), (1.82, SPRING)):                           # Eckbeschlaege am Scharnierrand
        bar(p, s * PX, s * (PX - 0.075), y0, y1, "brass", 0.035)
    arch_band(p, s, 0.10, 0.05, "brass")
    return p


def n1():
    pain = haendler_basis({"blue": coin_painter()})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = haendler_leaf(name, s)
        poly(p, half_poly(disc(0, 1.12, 0.12, 12, math.radians(15)), s), "blue", 0.05)   # Muenzscheibe an der Fuge
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


def n2():
    pain = haendler_basis({"bone": sign_painter(+1), "stripe": sign_painter(-1)})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = haendler_leaf(name, s)
        bar(p, s * 0.012, s * 0.21, 0.98, 1.42, "bone" if s > 0 else "stripe", 0.045, which=(1,))   # Schildchen vorn
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


def n3():
    pain = haendler_basis({"glass": lamp_painter(), "dark": grille_painter()})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = haendler_leaf(name, s)
        bar(p, s * 0.012, s * 0.14, 2.38, 2.76, "glass", 0.06)             # Laterne im Bogenfeld
        bar(p, s * 0.012, s * 0.17, 2.76, 2.84, "brass", 0.08)
        bar(p, s * 0.012, s * 0.17, 2.30, 2.38, "brass", 0.08)
        bar(p, s * 0.012, s * 0.035, 2.84, 3.08, "iron", 0.045)             # Haken
        if s > 0:                                                            # Guckfenster mit Gitter, nur im rechten Fluegel
            x0, x1, y0, y1, t = 0.26, 0.54, 1.40, 1.72, 0.045
            bar(p, x0, x1, y0, y1, "dark", 0.012)
            for xa, xb, ya, yb in ((x0 - t, x1 + t, y0 - t, y0), (x0 - t, x1 + t, y1, y1 + t), (x0 - t, x0, y0, y1), (x1, x1 + t, y0, y1)):
                bar(p, xa, xb, ya, yb, "brass", 0.04)
            for xc in (0.35, 0.45):
                bar(p, xc - 0.014, xc + 0.014, y0, y1, "iron", 0.03)
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


DESIGNS = {"V1_vorhaengeschloss": v1, "V2_querbalken_kette": v2, "N1_muenze": n1, "N2_waagenschild": n2, "N3_laterne_guckfenster": n3}


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, fn in DESIGNS.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        coll = bpy.data.collections.new("Tuer")
        bpy.context.scene.collection.children.link(coll)
        parts, pain, rows = fn()
        tex = atlas(pain, rows)
        image = save_image("door_" + name, tex, os.path.join(OUT, f"door_{name}.png"))
        mat = export_material("door_" + name, image)
        objs = [p.build(coll, mat, smooth=False) for p in parts]
        export_glb(objs, os.path.join(OUT, f"door_{name}.glb"))
        tris = sum(sum(len(f.vertices) - 2 for f in o.data.polygons) for o in objs)
        report_parts(name, objs)
        print(f"ZAHL {name} Dreiecke {tris} Farben {colours_of(tex)}")


if __name__ == "__main__":
    main()
