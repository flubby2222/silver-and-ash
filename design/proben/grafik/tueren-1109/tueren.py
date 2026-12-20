"""Tuerproben fuer Issue #1109: vier Entwuerfe (zwei fuer den Lootraum, zwei fuer den Haendler).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/tueren-1109/tueren.py

Erzeugt nur nach design/proben/grafik/tueren-1109/modelle/ (door_<name>.glb und .png), nichts in assets/.
Gleiche Masse wie door.py (tools/models): Durchgang 1,75 m, Fluegel 0,14 dick, Scharnier bei +-0,895, Bogenansatz 2,0 m,
Kopffeld je Fluegel eine Haelfte. Drehpunkt = Ursprung des Knotens leaf_a / leaf_b (senkrechte Achse durch das Scharnier).
Texturen: Palette-Reihen aus assets/palette/hauptpalette.json (Holz, Messing/Gold, Eisen, Stoff, Haut/Knochen), 4fach gemalt,
verkleinert, Pixel fuer Pixel auf die Palette gesetzt, hoechstens 32 Farben, Schatten (Fugen, Schmutz unten, Schlagschatten
unter Baendern) in die Textur gebacken (Regel 33).
Entwuerfe: L1 Truhentor, L2 Sonnentor (Lootraum); M1 Ladentuer, M2 Waagentuer (Haendler).
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(ROOT, "tools", "palette"))
import bpy  # noqa: E402
from psx import Part, rects_from_pixels, vnoise, blob, mix, save_image, export_material, export_glb, report_parts  # noqa: E402
import snap as palette_snap  # noqa: E402

OUT = os.path.join(HERE, "modelle")
TEX = 128
SPRING = 2.0
HW = 0.875
APEX = SPRING + math.sqrt(1.4375 ** 2 - 0.5625 ** 2)
X_J, THICK = 1.0, 0.14
PX = X_J - THICK / 2 - 0.03 - 0.005          # 0,895: Scharnierkante wie bei door_normal

RECTS = {
    "planks": (0, 0, 40, 128), "edge": (40, 0, 64, 16), "iron": (64, 0, 96, 16), "brass": (96, 0, 128, 16),
    "dark": (40, 16, 64, 32), "glass": (64, 16, 96, 32), "stripe": (96, 16, 128, 32),
    "blue": (104, 32, 128, 64), "bone": (88, 64, 128, 96), "plate": (40, 64, 88, 112),
}
UV = rects_from_pixels(RECTS, TEX)
ROWS = palette_snap.rows()


# --- Farbe: Stufen der Palette-Reihen, gleitend gemischt, am Ende Pixel fuer Pixel gesetzt -------------------------------

def lvl(row, x):
    """Farbe bei der (gebrochenen) Stufe x der Reihe; x darf ein Feld sein."""
    r = ROWS[row].astype(float)
    x = np.clip(x, 0, len(r) - 1)
    i = np.minimum(np.floor(x).astype(int), len(r) - 2)
    f = (x - i)[..., None]
    return r[i] * (1 - f) + r[i + 1] * f


def grain(h, w, cy, cx, seed):
    return vnoise(h, w, cy, cx, seed) - 0.5


def planks_painter(row, base, n=3, seed=1, shadows=(), knots=4, dirt=0.10):
    """Bretter, n nebeneinander; Fugen dunkel, Kante hell, Schmutz unten, Schlagschatten in den v-Bereichen shadows."""
    def paint(U, V_):
        h, w = U.shape
        rng = np.random.default_rng(seed)
        idx = np.minimum(np.floor(U * n), n - 1).astype(int)
        f = (U * n) % 1.0
        x = base + (rng.random(n) - 0.5)[idx] * 0.9 + grain(h, w, 3, 14, seed + 10) * 1.0 + grain(h, w, 24, 3, seed + 20) * 0.5
        for _ in range(knots):
            cu, cv = 0.1 + 0.8 * rng.random(), 0.1 + 0.8 * rng.random()
            x = x - (blob(U, V_, cu, cv, 0.06, 0.025) > 0.3) * 1.3
        x = x - ((f < 0.06) | (f > 0.95)) * 2.6 + ((f > 0.07) & (f < 0.13)) * 0.7
        x = x - np.clip((dirt - V_) / dirt, 0, 1) * 1.6                       # Schmutz am Fuss
        for lo, hi in shadows:
            x = x - ((V_ > lo) & (V_ < hi)) * 1.1
        return lvl(row, x)
    return paint


def metal_painter(row, base, rivets=4, seed=2):
    """Band oder Platte: heller Rand oben, dunkler unten, Nieten."""
    def paint(U, V_):
        h, w = U.shape
        x = base + grain(h, w, 4, 6, seed) * 0.8
        x = x + (V_ > 0.72) * 1.4 - (V_ < 0.2) * 1.6
        x = x - ((U < 0.03) | (U > 0.97)) * 1.0
        for k in range(rivets):
            d = blob(U, V_, (k + 0.5) / rivets, 0.5, 0.07, 0.28)
            x = x + (d > 0.4) * 1.8 - ((d > 0.05) & (d <= 0.4)) * 1.4
        return lvl(row, x)
    return paint


def flat_painter(row, base, noise=0.4, seed=3):
    def paint(U, V_):
        h, w = U.shape
        return lvl(row, base + grain(h, w, 3, 3, seed) * noise + np.zeros((h, w)))
    return paint


def plate_painter(row="Messing/Gold", base=4.8, seed=5):
    """Schlossplatte: heller Rand, dunkle Fuge innen, Nieten in den Ecken."""
    def paint(U, V_):
        h, w = U.shape
        x = base + grain(h, w, 4, 4, seed) * 0.7
        m = np.minimum(np.minimum(U, 1 - U), np.minimum(V_, 1 - V_))
        x = x + ((m > 0.04) & (m < 0.10)) * 1.2 - ((m > 0.10) & (m < 0.16)) * 1.8 - (m < 0.03) * 2.0
        for cu in (0.2, 0.8):
            for cv in (0.2, 0.8):
                d = blob(U, V_, cu, cv, 0.07, 0.07)
                x = x + (d > 0.4) * 2.0 - ((d > 0.05) & (d <= 0.4)) * 1.5
        return lvl(row, x)
    return paint


def glass_painter(seed=4):
    """Warmes Licht hinter Bleiglas: Messing-Stufen, Bleiruten (Eisen dunkel), Kern heller."""
    def paint(U, V_):
        h, w = U.shape
        x = 4.8 + blob(U, V_, 0.5, 0.5, 0.7, 0.8) * 1.6 + grain(h, w, 3, 3, seed) * 0.5
        col = lvl("Messing/Gold", x)
        lead = ((U * 4) % 1.0 < 0.09) | ((V_ * 3) % 1.0 < 0.1)
        return mix(col, ROWS["Eisen"][1].astype(float), lead.astype(float))
    return paint


def stripe_painter(n=4):
    def paint(U, V_):
        blue = ((np.floor(U * n).astype(int) % 2) == 0)
        col = np.where(blue[..., None], lvl("Stoff", 3.6 + 0 * U), lvl("Haut/Knochen", 6.0 + 0 * U))
        edge = ((U * n) % 1.0 < 0.06) | (V_ < 0.12)
        col = mix(col, lvl("Stoff", 1.0 + 0 * U), edge.astype(float) * blue.astype(float) * 0.6)
        return mix(col, lvl("Haut/Knochen", 4.0 + 0 * U), (V_ < 0.12).astype(float) * (1 - blue) * 0.7)
    return paint


def finish(img, rows):
    """Auf die Reihen setzen, dann auf die 32 haeufigsten Farben (die anderen auf die naechste davon)."""
    allowed = palette_snap.colours(*rows)
    out = palette_snap.snap(np.clip(img, 0, 255), allowed)
    for _ in range(4):
        cols, counts = np.unique(out.reshape(-1, 3), axis=0, return_counts=True)
        if len(cols) <= 32:
            break
        keep = cols[np.argsort(-counts)[:32]]
        out = palette_snap.snap(out, keep)
    return out


def atlas(painters, rows):
    paint = 4
    big = np.zeros((TEX * paint, TEX * paint, 3))
    big[:] = lvl("Holz", 0.0)
    painters = dict(painters)
    painters.setdefault("plate", flat_painter("Holz", 0.0))
    for name, (x0, y0, x1, y1) in RECTS.items():
        ph, pw = (y1 - y0) * paint, (x1 - x0) * paint
        U, V_ = np.meshgrid((np.arange(pw) + 0.5) / pw, (np.arange(ph) + 0.5) / ph)
        big[y0 * paint:y1 * paint, x0 * paint:x1 * paint] = painters[name](U, V_)
    small = big.reshape(TEX, paint, TEX, paint, 3).mean(axis=(1, 3))
    return finish(small, rows)


# --- Bausteine -----------------------------------------------------------------------------------------------------------

def faces(proud, t=THICK):
    return [tuple(sorted((f * (t / 2 - 0.005), f * (t / 2 + proud)))) for f in (-1, 1)]


def arc(hw, spring, apex, n=6):
    rise = apex - spring
    R = (rise * rise + hw * hw) / (2 * hw)
    cx = hw - R
    a_end = math.atan2(rise, R - hw)
    return [(cx + R * math.cos(a_end * k / n), spring + R * math.sin(a_end * k / n)) for k in range(n + 1)]


def leaf(name, side, rect="planks"):
    part = Part(name, (side * PX, 0, 0), UV)
    lo, hi = sorted((side * PX, side * 0.005))
    part.box((lo, 0, -THICK / 2), (hi, SPRING, THICK / 2), lambda n: rect if abs(n.z) > 0.9 else "edge")
    right = arc(HW, SPRING, APEX)
    part.prism([(0, SPRING, -0.07)] + [(side * x, y, -0.07) for x, y in right], (0, 0, 0.14), rect)   # Kopffeld, eine Haelfte
    return part


def bar(part, x0, x1, y0, y1, rect, proud=0.03, which=(0, 1)):
    """Platte auf beiden Seiten des Fluegels (which: 0 hinten, 1 vorn)."""
    lo, hi = min(x0, x1), max(x0, x1)
    for i, (z0, z1) in enumerate(faces(proud)):
        if i in which:
            part.box((lo, y0, z0), (hi, y1, z1), rect)


def poly(part, pts, rect, proud=0.03, which=(0, 1)):
    for i, (z0, z1) in enumerate(faces(proud)):
        if i in which:
            part.prism([(x, y, z0) for x, y in pts], (0, 0, z1 - z0), rect)


def disc(cx, cy, r, n=12, a0=0.0):
    return [(cx + r * math.cos(a0 + 2 * math.pi * k / n), cy + r * math.sin(a0 + 2 * math.pi * k / n)) for k in range(n)]


def half_poly(pts, side):
    out = []
    for i, b in enumerate(pts):
        a = pts[i - 1]
        a_in, b_in = side * a[0] >= 0, side * b[0] >= 0
        if a_in != b_in:
            t = a[0] / (a[0] - b[0])
            out.append((0.0, a[1] + t * (b[1] - a[1])))
        if b_in:
            out.append(b)
    return out


def arch_band(part, side, inset, width, rect, proud=0.03, which=(0, 1)):
    """Band im Kopffeld, dem Bogen folgend: Stuecke zwischen zwei Bogen mit `inset` und `inset + width` Abstand."""
    a = arc(HW - inset, SPRING, APEX - inset * 1.7)
    b = arc(HW - inset - width, SPRING, APEX - (inset + width) * 1.7)
    for k in range(len(a) - 1):
        q = [(side * a[k][0], a[k][1]), (side * a[k + 1][0], a[k + 1][1]), (side * b[k + 1][0], b[k + 1][1]), (side * b[k][0], b[k][1])]
        poly(part, q, rect, proud, which)


# --- L1 Truhentor: helles rohes Holz, Messingbaender, grosse Schlossplatte -------------------------------------------------

def l1():
    ys = (0.30, 0.98, 1.66)
    shadows = [((y - 0.14) / SPRING, (y - 0.065) / SPRING) for y in ys]
    pain = {"planks": planks_painter("Holz", 5.0, shadows=shadows, seed=11), "edge": flat_painter("Holz", 3.0, seed=12),
            "iron": metal_painter("Eisen", 2.5), "brass": metal_painter("Messing/Gold", 4.6, rivets=5, seed=13),
            "dark": flat_painter("Holz", 0.0), "glass": flat_painter("Holz", 0.0), "stripe": flat_painter("Holz", 0.0),
            "blue": flat_painter("Holz", 0.0), "bone": flat_painter("Holz", 0.0), "plate": plate_painter()}
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        for y in ys:                                                         # waagerechte Baender wie an einer Truhe
            bar(p, s * PX, s * 0.012, y - 0.07, y + 0.07, "brass", 0.03)
        for y0, y1 in ((0.0, 0.2), (1.8, SPRING)):                           # Eckbeschlaege am Scharnierrand
            bar(p, s * PX, s * (PX - 0.075), y0, y1, "brass", 0.035)
        bar(p, s * 0.012, s * 0.4, 0.78, 1.32, "plate", 0.045)               # Schlossplatte, in der Mitte geteilt
        for sx in (0.03, 0.0):
            pass
        bar(p, s * 0.012, s * 0.045, 0.99, 1.07, "dark", 0.06)               # Schluesselloch: Kopf und Schlitz
        bar(p, s * 0.012, s * 0.028, 0.84, 0.99, "dark", 0.06)
        arch_band(p, s, 0.10, 0.07, "brass")
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


# --- L2 Sonnentor: dunkles Holz, grosse goldene Sonne ---------------------------------------------------------------------

def l2():
    pain = {"planks": planks_painter("Holz", 2.2, seed=21, knots=3, shadows=[(0.0, 0.0)]), "edge": flat_painter("Holz", 1.2, seed=22),
            "iron": metal_painter("Eisen", 2.5), "brass": metal_painter("Messing/Gold", 5.0, rivets=3, seed=23),
            "dark": flat_painter("Holz", 0.0), "glass": flat_painter("Holz", 0.0), "stripe": flat_painter("Holz", 0.0),
            "blue": flat_painter("Holz", 0.0), "bone": flat_painter("Holz", 0.0)}
    parts = []
    cy = 1.2
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        bar(p, s * PX, s * 0.012, 0.0, 0.12, "brass", 0.03)                  # Sockel- und Kopfleiste
        bar(p, s * PX, s * 0.012, 1.88, SPRING, "brass", 0.03)
        bar(p, s * PX, s * (PX - 0.07), 0.12, 1.88, "brass", 0.03)           # Scharnierleiste
        for r, pr in ((0.40, 0.04), (0.26, 0.06), (0.14, 0.08)):             # Sonnenscheibe: drei Stufen
            poly(p, half_poly(disc(0, cy, r, 12, math.radians(15)), s), "brass" if r != 0.26 else "dark", pr)
        for k in range(16):                                                  # Strahlen, keiner auf der Fuge
            a = math.radians((k + 0.5) * 22.5)
            if math.cos(a) * s <= 0:
                continue
            r1 = 0.66 if k % 2 == 0 else 0.55
            d = math.radians(9)
            pts = [(0.37 * math.cos(a - d), cy + 0.37 * math.sin(a - d)), (r1 * math.cos(a), cy + r1 * math.sin(a)),
                   (0.37 * math.cos(a + d), cy + 0.37 * math.sin(a + d))]
            poly(p, pts, "brass", 0.025, which=(1,))
        arch_band(p, s, 0.12, 0.06, "brass")
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


# --- M1 Ladentuer: warmes Holz, leuchtende Scheiben, blau-weisse Markise (flaches Relief) ---------------------------------

def m1():
    pain = {"planks": planks_painter("Holz", 3.7, seed=31, shadows=[(0.28, 0.33)]), "edge": flat_painter("Holz", 2.8, seed=32),
            "iron": metal_painter("Eisen", 2.2, rivets=0), "brass": metal_painter("Messing/Gold", 4.6, rivets=3, seed=33),
            "dark": flat_painter("Holz", 0.2), "glass": glass_painter(), "stripe": stripe_painter(4),
            "blue": flat_painter("Stoff", 3.6, 0.3), "bone": flat_painter("Haut/Knochen", 6.0, 0.3)}
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        wx0, wx1, wy0, wy1 = 0.13, 0.80, 0.98, 1.56
        bar(p, s * wx0, s * wx1, wy0, wy1, "glass", 0.012)                   # Scheibe
        t = 0.045
        bar(p, s * (wx0 - t), s * wx1 + s * t, wy0 - t, wy0, "iron", 0.035)  # Eisenrahmen mit Sprosse
        bar(p, s * (wx0 - t), s * wx1 + s * t, wy1, wy1 + t, "iron", 0.035)
        bar(p, s * (wx0 - t), s * wx0, wy0, wy1, "iron", 0.035)
        bar(p, s * wx1, s * wx1 + s * t, wy0, wy1, "iron", 0.035)
        bar(p, s * (wx0 + wx1) / 2 - 0.015 * s, s * (wx0 + wx1) / 2 + 0.015 * s, wy0, wy1, "iron", 0.03)
        bar(p, s * 0.13, s * 0.80, 0.14, 0.80, "edge", 0.02)                 # unteres Fuellungsfeld
        bar(p, s * PX, s * 0.012, 0.0, 0.09, "dark", 0.03)                   # Trittleiste
        # Markise: blau-weisse Streifen ueber dem Fenster, unten gezackt
        lo, hi = sorted((s * 0.012, s * PX))
        bar(p, lo, hi, 1.78, 2.12, "stripe", 0.045)
        w = (hi - lo) / 4
        for k in range(4):
            x0 = lo + k * w
            blue = (k % 2 == 0)
            poly(p, [(x0, 1.78), (x0 + w, 1.78), (x0 + w / 2, 1.66)], "blue" if blue else "bone", 0.045)
        bar(p, lo, hi, 2.12, 2.17, "brass", 0.05)                            # Messingleiste obendrauf
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen", "Stoff", "Haut/Knochen"]


# --- M2 Waagentuer: blaue Bretter, grosse Messingwaage ------------------------------------------------------------------

def m2():
    pain = {"planks": planks_painter("Stoff", 3.5, seed=41, knots=2, shadows=[(0.45, 0.5), (0.59, 0.64)]),
            "edge": flat_painter("Stoff", 1.5, seed=42), "iron": metal_painter("Eisen", 2.5),
            "brass": metal_painter("Messing/Gold", 5.0, rivets=3, seed=43), "dark": flat_painter("Stoff", 0.3),
            "glass": flat_painter("Stoff", 0.3), "stripe": flat_painter("Stoff", 0.3), "blue": flat_painter("Stoff", 3.6),
            "bone": flat_painter("Haut/Knochen", 6.0, 0.3)}
    parts = []
    by = 1.62
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        bar(p, s * 0.0, s * 0.72, by - 0.04, by + 0.04, "brass", 0.05)       # Waagbalken
        bar(p, s * 0.0, s * 0.06, 0.60, by + 0.14, "brass", 0.05)            # Saeule, in der Mitte geteilt
        bar(p, s * 0.0, s * 0.34, 0.60, 0.70, "brass", 0.05)                 # Fuss
        poly(p, [(s * 0.0, by + 0.14), (s * 0.0, by + 0.30), (s * 0.05, by + 0.14)], "brass", 0.04)   # Spitze
        for px_ in (0.52,):
            pass
        cx = s * 0.55
        for dx in (-0.18, 0.18):                                             # Ketten: zwei Schenkel
            poly(p, [(cx, by - 0.04), (cx + dx, 1.07), (cx + dx + 0.026, 1.07), (cx + 0.026, by - 0.04)], "brass", 0.035)
        poly(p, [(cx - 0.24, 1.04), (cx + 0.24, 1.04), (cx + 0.15, 0.92), (cx - 0.15, 0.92)], "brass", 0.045)   # Schale
        poly(p, [(cx - 0.24, 1.04), (cx + 0.24, 1.04), (cx + 0.24, 1.07), (cx - 0.24, 1.07)], "brass", 0.05)  # Rand
        bar(p, s * PX, s * 0.012, 0.0, 0.10, "iron", 0.03)                   # Fuss- und Kopfband
        bar(p, s * PX, s * 0.012, 1.86, 1.96, "iron", 0.03)
        arch_band(p, s, 0.12, 0.05, "brass")
        parts.append(p)
    return parts, pain, ["Stoff", "Messing/Gold", "Eisen", "Haut/Knochen"]


DESIGNS = {"L1_truhentor": l1, "L2_sonnentor": l2, "M1_ladentuer": m1, "M2_waagentuer": m2}


def colours_of(tex):
    return len({tuple(p) for p in np.round(tex).reshape(-1, 3).astype(int)})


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
