"""Blender -b -P probe.py -- vorher|nachher (aus dem Repository)."""
import math
import sys
from pathlib import Path
import bpy
import numpy as np

here = Path(__file__).resolve().parent
root = here.parents[3]
sys.path.insert(0, str(root / "tools/models"))
import durchdringung_pruefen as check
sys.path.insert(0, str(here.parent / "tuerrahmen-715"))
import fotos

stage = sys.argv[-1]
fotos.SIZE = (384, 216)
rows = []
opened = []
fov = math.degrees(2 * math.atan(math.tan(math.radians(35)) * 16 / 9))
for kind in ("normal", "locked", "boss"):
    fotos.scene(kind)
    leaves = check.objs(["leaf"])
    lock = check.objs(["lock"])
    dg = bpy.context.evaluated_depsgraph_get()
    frames = [check.tree(o, dg)[0] for o in check.objs(["portal"])]
    assert len(frames) == 2 and leaves
    limit = 80 if kind == "locked" else 90
    pictures = {8: [], 3: []}
    poses = [(a, 0) for a in range(-limit, limit + 1)]
    if stage == "nachher":
        travel = 1.29 if kind == "boss" else 1.14
        poses = [(0, i / 100) for i in range(-round(travel * 100), round(travel * 100) + 1)]
        poses += [(a, math.copysign(travel, a)) for a in range(-limit, limit + 1) if a]
    worst = 0
    target = 2.85 if kind == "boss" else 1.7
    for angle, shift in poses:
        for o in leaves:
            o.location.y = -shift
            o.rotation_mode = "XYZ"
            o.rotation_euler.z = math.radians(angle if o.name != "leaf_b" else -angle)
        for o in lock:
            o.hide_render = angle != 0
        bpy.context.view_layer.update()
        hits = 0
        for o in leaves + (lock if angle == 0 else []):
            mesh = check.tree(o, dg)[0]
            hits += sum(len(mesh.overlap(frame)) for frame in frames)
        worst = max(worst, hits)
        print("MESSUNG", kind, angle, hits, shift, flush=True)
        if (angle == 0 and shift == 0) or angle in (40, limit):
            for distance, images in pictures.items():
                images.append(fotos.shot((0, 1.6, distance), (0, target, 0), fov))
        if stage == "nachher" and angle == -limit:
            opened.append(np.hstack([fotos.shot((0, 1.6, d), (0, target, 0), fov) for d in (8, 3)]))
    print("MAXIMUM", kind, worst)
    if stage == "nachher" and worst:
        raise RuntimeError(f"{kind}: {worst} Schnittpaare")
    rows.extend(np.hstack(images) for images in pictures.values())
fotos.save_png(np.vstack(rows)[::-1], str(here / "bilder" / (stage + ".png")))
if stage == "nachher":
    fotos.save_png(np.vstack(opened)[::-1], str(here / "bilder/offen_nachher.png"))
