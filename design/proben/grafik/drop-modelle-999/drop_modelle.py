"""Drop-Modelle fuer Issue #999: Keule (club_drop), Jaegeraxt (axe_drop), Peitsche (whip_drop).

Probestueck ausserhalb des Spiels. Erzeugt je Modell ein .glb und eine 64 x 64 Textur (nur Farben der Hauptpalette,
gebackene Schattierung) nach <Ausgabeordner>/modelle/. Ausgang sind die Ich-Sicht-Modelle (club.glb, hunters_axe.glb,
whip_rest.glb): Form und Farben bleiben erkennbar, nur ohne Hand, kraeftiger gebaut und mit mehr Kontrast, damit sie aus
5 m lesbar sind. Stil und Maler wie die angenommenen Beute-Stuecke (beute_modelle.py, Issue #1000).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python
        design/proben/grafik/drop-modelle-999/drop_modelle.py -- <absoluter Ausgabeordner>

Achsen der Datei wie bei allen Waffendateien des Spiels: Spitze nach +z (Laenge), y oben, die breite Seite zeigt nach
+-x. Das Spiel legt sie so wie die Handdatei (WeaponLoot.Frames: Spitze nach rechts, 35 Grad angehoben), ohne roll.
Gebaut wird zuerst liegend (x Laenge, y oben, z zum Betrachter) und am Ende in die Dateiachsen gedreht.
"""

import itertools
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


# Holz 3, Eisen 4, Messing 5 und Blutrot gehoeren den Kistenstufen: ausgelassen (wie bei den Beute-Stuecken).
LEATHER = ramp("Holz", [0, 1, 2, 4])
WOOD = ramp("Holz", [1, 2, 4, 5, 6])
ROPE = ramp("Holz", [1, 2, 4, 5, 6])
IRON = ramp("Eisen", [1, 2, 3, 5])
STEEL = ramp("Eisen", [1, 2, 3, 5, 6, 7])
BRASS = ramp("Messing/Gold", [1, 2, 3, 4, 6])


def P(colors, fn, frame=None):
    """Maler: fn(U, V) -> Helligkeit 0..1 (wird auf Stufen der Reihe gerastert); frame=(Breite, Index) Rand in fester Stufe."""
    n = len(colors)

    def f(U, V_):
        t = fn(U, V_)
        idx = np.clip(np.floor(t * n), 0, n - 1).astype(int)
        if frame:
            w, ci = frame
            idx = np.where((U < w) | (U > 1 - w) | (V_ < w) | (V_ > 1 - w), ci, idx)
        return colors[idx]
    return f


def grid_rects(names):
    return {nm: ((i % 4) * 16, (i // 4) * 16, (i % 4) * 16 + 16, (i // 4) * 16 + 16) for i, nm in enumerate(names)}


def make_atlas(rects, painters):
    arr = np.zeros((TEX, TEX, 3))
    arr[:] = PAL["Stein"][0]
    for nm, (x0, y0, x1, y1) in rects.items():
        h, w = y1 - y0, x1 - x0
        U, V_ = np.meshgrid((np.arange(w) + .5) / w, (np.arange(h) + .5) / h)
        arr[y0:y1, x0:x1] = painters[nm](U, V_)
    return arr


# --- Geometrie (liegend: x Laenge, y oben, z zum Betrachter) -------------------------------------------------------

def ring_x(x, r, n, cy=0.0, cz=0.0):
    """Ring um die x-Achse; Ecke k=n/4 liegt oben (u = 0,25 ist oben)."""
    return [V(x, cy + r * math.sin(2 * math.pi * k / n), cz + r * math.cos(2 * math.pi * k / n)) for k in range(n)]


def lathe_x(part, profile, n, rect, cy=0.0, cz=0.0):
    return part.loft([ring_x(x, r, n, cy, cz) for x, r in profile], rect)


def wood_r(profile, x):
    for (x0, r0), (x1, r1) in zip(profile, profile[1:]):
        if x0 <= x <= x1:
            return r0 + (r1 - r0) * (x - x0) / (x1 - x0)
    return profile[-1][1]


def torus_xy(part, cx, cy, cz, R, r, nseg, nsides, rect):
    """Ring (Seil) in der xy-Ebene: u um den Querschnitt (0 = aussen, 0,25 = zum Betrachter), v um den Ring (0,25 = oben)."""
    rings = []
    for k in range(nseg):
        a = 2 * math.pi * k / nseg
        d = V(math.cos(a), math.sin(a), 0)
        c = V(cx, cy, cz) + d * R
        rings.append([c + d * (r * math.cos(2 * math.pi * j / nsides)) + V(0, 0, r * math.sin(2 * math.pi * j / nsides))
                      for j in range(nsides)])
    return part.loft(rings, rect, closed=True)


def tube_path(part, pts, radii, n, rect):
    rings = []
    for i, (p, r) in enumerate(zip(pts, radii)):
        a, b = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
        t = (V(*b) - V(*a)).normalized()
        nrm = V(0, 0, 1).cross(t).normalized()
        rings.append([V(*p) + nrm * (r * math.cos(2 * math.pi * k / n)) + V(0, 0, r * math.sin(2 * math.pi * k / n))
                      for k in range(n)])
    return part.loft(rings, rect)


def hull(part, pts, rect):
    """Konvexe Huelle aus Punkten (Spiel-Achsen), je Ebene ein Vieleck. rect: Name oder Funktion(Normale)."""
    P_ = [V(*p) for p in pts]
    seen, polys = set(), []
    for i, j, k in itertools.combinations(range(len(P_)), 3):
        nrm = (P_[j] - P_[i]).cross(P_[k] - P_[i])
        if nrm.length < 1e-9:
            continue
        nrm = nrm.normalized()
        d = [nrm.dot(p - P_[i]) for p in P_]
        if not (all(v <= 1e-7 for v in d) or all(v >= -1e-7 for v in d)):
            continue
        on = tuple(m for m in range(len(P_)) if abs(d[m]) < 1e-7)
        if on in seen:
            continue
        seen.add(on)
        c = sum((P_[m] for m in on), V(0, 0, 0)) / len(on)
        e1 = (P_[on[0]] - c).normalized()
        e2 = nrm.cross(e1)
        on = sorted(on, key=lambda m: math.atan2((P_[m] - c).dot(e2), (P_[m] - c).dot(e1)))
        polys.append([P_[m] for m in on])
    return part.convex(polys, rect)


def to_file_axes(part):
    """liegend (x Laenge, y oben, z Betrachter) -> Datei (Laenge +z, y oben, breite Seite nach +-x)."""
    for v in part.bm.verts:
        g = to_game(v.co)
        v.co = G(V(-g.z, g.y, g.x))
    # Seitenwechsel dreht die Reihenfolge der Ecken nicht (Drehung um y um 90 Grad), Normalen bleiben richtig.


def recentre(part):
    pts = [to_game(v.co) for v in part.bm.verts]
    lo = V(min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))
    hi = V(max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))
    d = V(-(lo.x + hi.x) / 2, -lo.y, -(lo.z + hi.z) / 2)
    for v in part.bm.verts:
        g = to_game(v.co)
        v.co = G(V(g.x, g.y, g.z) + d)


# --- Keule ----------------------------------------------------------------------------------------------------------

CLUB_HEAD = [(-0.12, 0.036), (0.02, 0.064), (0.18, 0.098), (0.32, 0.118), (0.40, 0.092), (0.43, 0.04)]


def club_atlas():
    rects = grid_rects(["wood", "band", "grip", "pommel"])
    # Holzkopf: u Umfang (0,25 oben), v entlang. Oben hell, unten dunkel; zum Griff hin dunkler (Verdeckung), Maserung in u.
    wood = lambda U, V_: 0.5 + 0.34 * np.sin(2 * np.pi * U) - 0.2 * np.clip((0.25 - V_) / 0.25, 0, 1) \
        + 0.12 * (((U * 8) % 1.0) < 0.35) + 0.1 * (V_ > 0.9)
    band = lambda U, V_: 0.48 + 0.36 * np.sin(2 * np.pi * U) + 0.14 * (V_ > 0.8) - 0.16 * (V_ < 0.2)
    grip = lambda U, V_: 0.45 + 0.28 * np.sin(2 * np.pi * U) + 0.22 * (((V_ * 7 + U * 1.0) % 1.0) < 0.45) \
        - 0.2 * (V_ < 0.12)
    pommel = lambda U, V_: 0.5 + 0.3 * np.sin(2 * np.pi * U) + 0.2 * (V_ > 0.5) - 0.2 * (V_ < 0.15)
    p = {"wood": P(WOOD, wood), "band": P(IRON, band), "grip": P(LEATHER, grip), "pommel": P(BRASS, pommel)}
    return rects, make_atlas(rects, p)


def build_club():
    part = Part("club_drop", (0, 0, 0), rects_from_pixels(club_atlas()[0], TEX))
    lathe_x(part, [(-0.42, 0.03), (-0.40, 0.05), (-0.35, 0.054), (-0.31, 0.038)], 8, "pommel")
    lathe_x(part, [(-0.32, 0.034), (-0.12, 0.034)], 8, "grip")
    lathe_x(part, CLUB_HEAD, 8, "wood")
    for x0, x1 in ((0.0, 0.06), (0.15, 0.21), (0.29, 0.35)):
        for x in (x0,):
            r = max(wood_r(CLUB_HEAD, x0), wood_r(CLUB_HEAD, x1)) + 0.012
            lathe_x(part, [(x0, r), (x1, r)], 8, "band")
    to_file_axes(part)
    recentre(part)
    return [part]


# --- Axt ------------------------------------------------------------------------------------------------------------

def axe_atlas():
    rects = grid_rects(["haft", "grip", "brass", "face", "edge", "side", "steel"])
    haft = lambda U, V_: 0.5 + 0.3 * np.sin(2 * np.pi * U) + 0.12 * (((U * 6) % 1.0) < 0.35) - 0.12 * (V_ < 0.1)
    grip = lambda U, V_: 0.45 + 0.28 * np.sin(2 * np.pi * U) + 0.22 * (((V_ * 7 + U) % 1.0) < 0.45) - 0.2 * (V_ < 0.12)
    brass = lambda U, V_: 0.5 + 0.3 * np.sin(2 * np.pi * U) + 0.2 * (V_ > 0.5) - 0.2 * (V_ < 0.15)
    # Blattflaeche (planar x -> u, y -> v): zur Schneide (oben) heller, zum Stiel dunkel, Rand dunkel, Schneide fast weiss
    face = lambda U, V_: 0.28 + 0.62 * V_ ** 1.3 + 0.12 * (U < 0.3) * V_ - 0.14 * (U > 0.8)
    edge = lambda U, V_: np.full(U.shape, 0.97)
    side = lambda U, V_: 0.35 + 0.3 * V_
    steel = lambda U, V_: 0.3 + 0.3 * V_ + 0.15 * (U < 0.12) - 0.1 * (U > 0.88)
    p = {"haft": P(WOOD, haft), "grip": P(LEATHER, grip), "brass": P(BRASS, brass),
         "face": P(STEEL, face, frame=(0.05, 0)), "edge": P(STEEL, edge), "side": P(STEEL, side),
         "steel": P(STEEL, steel)}
    return rects, make_atlas(rects, p)


def build_axe():
    part = Part("axe_drop", (0, 0, 0), rects_from_pixels(axe_atlas()[0], TEX))
    lathe_x(part, [(-0.43, 0.034), (-0.41, 0.05), (-0.37, 0.05), (-0.35, 0.034)], 6, "brass")
    lathe_x(part, [(-0.36, 0.031), (-0.12, 0.031)], 6, "grip")
    lathe_x(part, [(-0.13, 0.027), (0.25, 0.027)], 6, "haft")
    for x0, x1 in ((-0.12, -0.08), (0.10, 0.14)):
        lathe_x(part, [(x0, 0.038), (x1, 0.038)], 6, "brass")
    # Kopf: Huelse (Quader um den Stiel), Blatt (breit zur Schneide hin), Rueckendorn, Kappspitze am Stielende
    sel = lambda n: "face" if abs(n.z) > 0.6 else ("edge" if n.y > 0.6 else "side")
    hull(part, [(x, y, z) for x in (0.18, 0.32) for y in (-0.055, 0.055) for z in (-0.05, 0.05)], lambda n: "steel")
    hull(part, [(0.18, 0.03, -0.05), (0.18, 0.03, 0.05), (0.32, 0.03, -0.05), (0.32, 0.03, 0.05),
                (0.05, 0.32, -0.014), (0.05, 0.32, 0.014), (0.45, 0.32, -0.014), (0.45, 0.32, 0.014)], sel)
    part.spike((0.25, -0.05, 0), (0.25, -0.20, 0), 0.04, "steel")
    lathe_x(part, [(0.31, 0.024), (0.46, 0.0)], 6, "steel") if False else part.spike((0.32, 0, 0), (0.47, 0, 0), 0.032, "steel")
    to_file_axes(part)
    recentre(part)
    return [part]


# --- Peitsche -------------------------------------------------------------------------------------------------------

def whip_atlas():
    rects = grid_rects(["rope", "rope2", "grip", "pommel", "ferrule", "tail"])
    # Seil: v um den Ring (0,25 oben), u um den Querschnitt (0 aussen, 0,25 zum Betrachter); geflochten (schraege Streifen)
    def rope(U, V_):
        return 0.55 + 0.3 * np.sin(2 * np.pi * V_) * 0.8 + 0.18 * np.sin(2 * np.pi * U) \
            + 0.2 * (((U * 2 + V_ * 6) % 1.0) < 0.5) - 0.08
    ferrule = lambda U, V_: 0.45 + 0.3 * np.sin(2 * np.pi * U) + 0.2 * (V_ > 0.5) - 0.2 * (V_ < 0.15)
    grip = lambda U, V_: 0.45 + 0.28 * np.sin(2 * np.pi * U) + 0.22 * (((V_ * 7 + U) % 1.0) < 0.45) - 0.2 * (V_ < 0.12)
    pommel = lambda U, V_: 0.5 + 0.3 * np.sin(2 * np.pi * U) + 0.2 * (V_ > 0.5) - 0.2 * (V_ < 0.15)
    tail = lambda U, V_: 0.4 + 0.25 * np.sin(2 * np.pi * U) + 0.2 * (((U * 2 + V_ * 3) % 1.0) < 0.5)
    p = {"rope": P(ROPE, rope), "rope2": P(ROPE, lambda U, V_: rope(U, V_) - 0.08),
         "grip": P(LEATHER, grip), "pommel": P(BRASS, pommel), "ferrule": P(IRON, ferrule), "tail": P(ROPE, tail)}
    return rects, make_atlas(rects, p)


def build_whip():
    part = Part("whip_drop", (0, 0, 0), rects_from_pixels(whip_atlas()[0], TEX))
    lathe_x(part, [(-0.44, 0.028), (-0.42, 0.048), (-0.38, 0.05), (-0.36, 0.034)], 8, "pommel")
    lathe_x(part, [(-0.37, 0.034), (-0.14, 0.034)], 8, "grip")
    lathe_x(part, [(-0.15, 0.04), (-0.06, 0.028)], 8, "ferrule")
    torus_xy(part, 0.14, 0.0, -0.03, 0.20, 0.042, 14, 6, "rope")
    torus_xy(part, 0.14, 0.0, 0.045, 0.125, 0.04, 12, 6, "rope2")
    tube_path(part, [(0.14, -0.20, -0.03), (0.26, -0.235, 0.0), (0.38, -0.22, 0.02), (0.47, -0.16, 0.03)],
              [0.04, 0.032, 0.022, 0.01], 6, "tail")
    to_file_axes(part)
    recentre(part)
    return [part]


MODELLE = {"club_drop": (build_club, club_atlas), "axe_drop": (build_axe, axe_atlas), "whip_drop": (build_whip, whip_atlas)}


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    mdir = os.path.join(out, "modelle")
    os.makedirs(mdir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, (maker, atlas) in MODELLE.items():
        rects, arr = atlas()
        img = save_image(name, arr, os.path.join(mdir, name + ".png"))
        mat = export_material(name, img)
        coll = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(coll)
        parts = maker()
        objs = [p.build(coll, mat, smooth=False) for p in parts]
        bpy.context.view_layer.update()
        export_glb(objs, os.path.join(mdir, name + ".glb"))
        pts = [to_game(o.matrix_world @ v.co) for o in objs for v in o.data.vertices]
        lo = [min(getattr(p, a) for p in pts) for a in "xyz"]
        hi = [max(getattr(p, a) for p in pts) for a in "xyz"]
        tris = sum(len(o.data.polygons) for o in objs)
        used = {tuple(c) for c in arr.reshape(-1, 3).astype(int)}
        print(f"MODELL {name} Dreiecke {tris} Masse x {hi[0]-lo[0]:.3f} y {hi[1]-lo[1]:.3f} z {hi[2]-lo[2]:.3f} Farben {len(used)}")
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)


if __name__ == "__main__":
    main()
