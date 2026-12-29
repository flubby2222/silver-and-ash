"""Looks at a .glb from many directions and counts rays that see into the model (Issue #1783).

The game culls back faces. A ray that meets a back face first looks through the model there: a part is open or a face
is turned inside out. On solids that are closed and face outwards this cannot happen, even where parts interpenetrate,
so the expected count is 0. check_closed.py finds open edges; this says whether one of them can be seen.

Usage (Blender, for mathutils; started through blender-start.py, because plain `blender --background --python` ends
with exit code 0 even after a Python error):
    python -X utf8 tools/blender-start.py tools/models/durchblick_pruefen.py -- <model.glb> [...]
            [--richtungen 600] [--raster 0.003]
Directions are spread evenly over the whole sphere; --raster is the distance between two rays in metres. Exit code 1
if any ray of any model sees a back face, or if no ray hits a model at all (then nothing was checked).
"""
import math
import os
import sys

EDGE = 2e-5  # metres; an opening narrower than twice this is no opening
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import check_closed  # noqa: E402
from mathutils import Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402


def triangles(path):
    """Corners and triangles of every mesh, moved to where its node stands (translation only, docs/modelle.md)."""
    js, blob = check_closed.read_glb(path)
    corners, tris = [], []
    for node in js.get("nodes", []):
        if "mesh" not in node:
            continue
        offset = Vector(node.get("translation", (0, 0, 0)))
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            first = len(corners)
            corners += [Vector(p) + offset for p in check_closed.accessor(js, blob, prim["attributes"]["POSITION"])]
            idx = [r[0] for r in check_closed.accessor(js, blob, prim["indices"])]
            tris += [[first + i for i in idx[k:k + 3]] for k in range(0, len(idx), 3)]
    return corners, tris


def directions(count):
    """Evenly spread unit vectors (Fibonacci sphere)."""
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        r = math.sqrt(1 - y * y)
        yield Vector((r * math.cos(golden * i), y, r * math.sin(golden * i)))


def back_face(tree, origin, direction):
    """True if the first face the ray meets shows its back."""
    _, normal, _, _ = tree.ray_cast(origin, direction)
    return normal is not None and normal.dot(direction) > 1e-6


def look(tree, corners, direction, step):
    """(rays that hit, rays that hit a back face first) of an orthographic view along direction."""
    side = direction.orthogonal().normalized()
    up = direction.cross(side)
    us = [c.dot(side) for c in corners]
    vs = [c.dot(up) for c in corners]
    back_off = min(c.dot(direction) for c in corners) - 1.0
    hits = bad = 0
    v = min(vs) + step * 0.5137  # an odd offset, so rays do not run exactly along edges
    while v < max(vs):
        u = min(us) + step * 0.4871
        while u < max(us):
            origin = side * u + up * v + direction * back_off
            _, normal, _, _ = tree.ray_cast(origin, direction)
            if normal is not None:
                hits += 1
                # A ray exactly through an edge can return the back face of the neighbour: it counts only if the four
                # rays EDGE beside it see a back face too.
                bad += normal.dot(direction) > 1e-6 and all(
                    back_face(tree, origin + shift * EDGE, direction) for shift in (side, -side, up, -up))
            u += step
        v += step
    return hits, bad


def check(path, count, step):
    """(directions that see in, worst share of a view, bad rays, rays that hit)."""
    corners, tris = triangles(path)
    tree = BVHTree.FromPolygons(corners, tris)
    seen, worst, bad_total, hit_total = 0, 0.0, 0, 0
    for direction in directions(count):
        hits, bad = look(tree, corners, direction, step)
        seen += bad > 0
        worst = max(worst, bad / max(hits, 1))
        bad_total += bad
        hit_total += hits
    return seen, worst, bad_total, hit_total


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    options = {"--richtungen": "600", "--raster": "0.003"}
    paths = []
    while args:
        arg = args.pop(0)
        if arg in options:
            options[arg] = args.pop(0)
        else:
            paths.append(arg)
    count, step = int(options["--richtungen"]), float(options["--raster"])
    failed = 0
    for path in paths:
        seen, worst, bad, hits = check(path, count, step)
        failed += seen > 0 or hits == 0
        if hits == 0:
            print(f"DURCHBLICK {os.path.basename(path)}: FEHLER, kein Strahl trifft das Modell - nichts geprueft "
                  f"(--richtungen und --raster ansehen)")
            continue
        print(f"DURCHBLICK {os.path.basename(path)}: {seen} von {count} Richtungen, schlimmste Ansicht "
              f"{100 * worst:.1f} % der Modellflaeche, {bad} von {hits} Strahlen")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
