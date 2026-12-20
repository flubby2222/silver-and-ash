"""Blender -b -P probe.py -- boss_vorher | boss_runde3 | messen | bilder | film."""
import math
import sys
from pathlib import Path
import bpy
import numpy as np

here = Path(__file__).resolve().parent
root = here.parents[3]
sys.path.insert(0, str(root / "tools/models"))
sys.path.insert(0, str(here.parent / "tuerrahmen-715"))
import durchdringung_pruefen as check
import fotos
import psx

work = root / ".runde2"
psx.TMP = str(work / "psx_passes")

mode = sys.argv[-1]
output = here / "bilder"
fov = math.degrees(2 * math.atan(math.tan(math.radians(35)) * 16 / 9))


def pose(angle):
    for o in leaves:
        o.rotation_mode = "XYZ"
        o.rotation_euler.z = math.radians(angle if o.name != "leaf_b" else -angle)
    for o in lock:
        o.hide_render = angle != 0
    bpy.context.view_layer.update()


def shot(distance, side=1):
    for obj in leaves:
        fotos.write_light(obj)
    return fotos.shot((0, 1.6, side * distance), (0, target, 0), fov)


def boss_detail(label):
    for obj in leaves:
        obj.hide_render = True
    fotos.SIZE = (560, 560)
    images = [fotos.shot(eye, (0, 2.75, 0), 112) for eye in ((0, 1.6, 3), (1.8, 1.6, 2.4))]
    fotos.save_png(np.hstack(images)[::-1], str(output / (label + ".png")))


def swing(tick):
    t = tick / ticks
    return limit * t * t * (3 - 2 * t)


def measure():
    dg = bpy.context.evaluated_depsgraph_get()
    frames = [check.tree(o, dg)[0] for o in check.objs(["portal"])]
    assert len(frames) == 2 and leaves
    worst = 0
    # Auch Zwischenwinkel und die tatsaechlichen Oeffnungsticks beider Seiten.
    angles = {i / 10 for i in range(-10 * limit, 10 * limit + 1)}
    for tick in range(ticks + 1):
        angle = swing(tick)
        angles.update((angle, -angle))
    for angle in sorted(angles):
        pose(angle)
        hits = 0
        for o in leaves + (lock if angle == 0 else []):
            mesh = check.tree(o, dg)[0]
            hits += sum(len(mesh.overlap(frame)) for frame in frames)
        worst = max(worst, hits)
        if hits or angle in (0, 40, limit):
            print("MESSUNG", kind, angle, hits)
    print("MAXIMUM", kind, worst, "STELLUNGEN", len(angles))
    return worst


rows = {1: [], -1: []}
failures = []
for kind, ticks in (("normal", 54), ("locked", 78), ("boss", 132)):
    if (mode in ("boss_vorher", "boss_runde3") or "--nur-boss" in sys.argv) and kind != "boss":
        continue
    fotos.scene(kind)
    leaves = check.objs(["leaf"])
    lock = check.objs(["lock"])
    limit = 80 if kind == "locked" else 90
    target = 2.85 if kind == "boss" else 1.7
    if mode in ("boss_vorher", "boss_runde3"):
        boss_detail(mode)
    elif mode == "messen":
        if measure():
            failures.append(kind)
    elif mode == "bilder":
        fotos.SIZE = (512, 288)
        for side in rows:
            for distance in (8, 3):
                images = []
                for angle in (0, 40, limit):
                    pose(angle)
                    images.append(shot(distance, side))
                rows[side].append(np.hstack(images))
        if kind == "boss":
            boss_detail("boss_nachher")
    elif mode == "film":
        fotos.SIZE = (768, 432)
        path = work / kind
        path.mkdir(parents=True, exist_ok=True)
        for tick in range(ticks + 1):
            frame = path / f"{tick:03d}.png"
            if frame.is_file() and "--fortsetzen" in sys.argv:
                continue
            psx.TMP = str(path / f"passes_{tick:03d}")
            pose(-swing(tick))
            fotos.save_png(shot(3)[::-1], str(frame))
    else:
        raise ValueError(mode)

if failures:
    raise RuntimeError(f"Schnitte bei {failures}")
if mode == "bilder":
    for side, name in ((1, "nachher"), (-1, "offen_nachher")):
        fotos.save_png(np.vstack(rows[side])[::-1], str(output / (name + ".png")))
