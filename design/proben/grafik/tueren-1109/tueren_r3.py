"""Tuerproben Runde 3 fuer Issue #1109: V1 einbaufertig und Haendlertuer N1 (Muenze) mit Schiebefenster (S1 bis S3).

Aufruf (aus dem Repository-Wurzelverzeichnis):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python design/proben/grafik/tueren-1109/tueren_r3.py

Regel dieser Runde: Nichts sitzt auf der Fuge, nichts wird beim Oeffnen geteilt. Jedes Beschlagteil gehoert genau einem Fluegel;
was ueber die Fuge greift (Riegel, Schloss), ragt als Ganzes ueber den anderen Fluegel und liegt dort vor dessen Flaeche.
V1: Riegel und Schloss an leaf_a, die Zinken des Halters an leaf_b.
N1: Muenze ganz auf leaf_b; Luke auf leaf_a. S1 Luke zu, S2 waagerechter Schieber halb offen, S3 senkrechter Schieber halb hoch (auf leaf_b, Muenze dann auf leaf_a).
Beschlagteile der Luke nur vorn (spart Dreiecke).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy  # noqa: E402
import tueren_r2 as R  # noqa: E402
from tueren import (bar, poly, disc, arch_band, leaf, atlas, PX, SPRING, colours_of,  # noqa: E402
                    save_image, export_material, export_glb, report_parts)

OUT = os.path.join(HERE, "modelle")
F = (1,)       # nur Vorderseite


def v1():
    ys, pain = R.l1_basis({})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = leaf(name, s)
        for y in ys:
            bar(p, s * PX, s * 0.012, y - 0.07, y + 0.07, "brass", 0.03)
        for y0, y1 in ((0.0, 0.2), (1.8, SPRING)):
            bar(p, s * PX, s * (PX - 0.075), y0, y1, "brass", 0.035)
        arch_band(p, s, 0.10, 0.07, "brass")
        if s > 0:        # Riegel, Platte, Schloss: alles an leaf_a, der Riegel reicht ueber die Fuge bis -0,64
            bar(p, -0.64, 0.64, 1.16, 1.32, "iron", 0.075, F)
            bar(p, 0.56, 0.68, 1.06, 1.42, "iron", 0.09, F)
            bar(p, -0.20, 0.20, 0.96, 1.46, "glass", 0.05, F)
            bar(p, -0.18, 0.18, 0.80, 1.10, "bone", 0.10, F)
            bar(p, -0.02, 0.02, 0.90, 1.02, "dark", 0.105, F)
            bar(p, -0.115, -0.075, 1.10, 1.34, "iron", 0.11, F)
            bar(p, 0.075, 0.115, 1.10, 1.34, "iron", 0.11, F)
            bar(p, -0.115, 0.115, 1.30, 1.35, "iron", 0.11, F)
        else:            # Zinken auf leaf_b, der Riegel liegt dazwischen
            bar(p, -0.68, -0.56, 1.06, 1.15, "iron", 0.09, F)
            bar(p, -0.68, -0.56, 1.33, 1.42, "iron", 0.09, F)
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


def muenze(p, cx, cy):
    poly(p, disc(cx, cy, 0.13, 12, math.radians(15)), "blue", 0.05, F)


def luke_waagerecht(p, x0, x1, y0, y1, versatz):
    """Schiebeluke mit Schienen oben und unten (nach aussen verlaengert) und Schieber, um `versatz` zum Scharnier verschoben."""
    t, ext = 0.04, 0.20
    bar(p, x0 - t, x1 + ext, y0 - t, y0, "brass", 0.045, F)
    bar(p, x0 - t, x1 + ext, y1, y1 + t, "brass", 0.045, F)
    bar(p, x0 - t, x0, y0, y1, "brass", 0.045, F)
    bar(p, x0, x1, y0, y1, "dark", 0.012, F)
    bar(p, x0 + versatz, x1 + versatz, y0, y1, "stripe", 0.028, F)
    kx = x0 + versatz + 0.04
    bar(p, kx - 0.025, kx + 0.025, (y0 + y1) / 2 - 0.035, (y0 + y1) / 2 + 0.035, "brass", 0.055, F)


def luke_senkrecht(p, x0, x1, y0, y1, versatz):
    t, ext = 0.04, 0.22
    bar(p, x0 - t, x1 + t, y0 - t, y0, "brass", 0.045, F)
    bar(p, x0 - t, x0, y0, y1 + ext, "brass", 0.045, F)
    bar(p, x1, x1 + t, y0, y1 + ext, "brass", 0.045, F)
    bar(p, x0 - t, x1 + t, y1 + ext, y1 + ext + t, "brass", 0.045, F)
    bar(p, x0, x1, y0, y1, "dark", 0.012, F)
    bar(p, x0, x1, y0 + versatz, y1 + versatz, "stripe", 0.028, F)
    kx, ky = (x0 + x1) / 2, y0 + versatz + 0.05
    bar(p, kx - 0.04, kx + 0.04, ky - 0.02, ky + 0.02, "brass", 0.055, F)


def n_tuer(variant):
    pain = R.haendler_basis({"blue": R.coin_painter()})
    parts = []
    for name, s in (("leaf_a", 1), ("leaf_b", -1)):
        p = R.haendler_leaf(name, s)
        if variant == "S1":
            if s > 0:
                luke_waagerecht(p, 0.26, 0.60, 1.46, 1.72, 0.0)
            else:
                muenze(p, -0.45, 1.10)
        elif variant == "S2":
            if s > 0:
                luke_waagerecht(p, 0.26, 0.60, 1.46, 1.72, 0.17)
            else:
                muenze(p, -0.45, 1.10)
        else:
            if s > 0:
                muenze(p, 0.45, 1.10)
            else:
                luke_senkrecht(p, -0.58, -0.32, 1.44, 1.74, 0.15)
        parts.append(p)
    return parts, pain, ["Holz", "Messing/Gold", "Eisen"]


DESIGNS = {"V1_einbau": v1, "S1_luke_zu": lambda: n_tuer("S1"), "S2_luke_halb": lambda: n_tuer("S2"), "S3_luke_senkrecht": lambda: n_tuer("S3")}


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
