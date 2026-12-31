"""Finds faces of a .glb that flicker: two faces in the same plane, facing the same way, in different colours (Issue #1792).

When such a piece turns (loot on the floor), the depth test picks one face for one pixel and the other for the next, and
the choice changes with every frame. Parts that only touch (opposite normals) do not flicker and are not counted, nor is
an overlap of one colour, nor one that lies inside another part (no ray from it leaves the model).

Usage (Blender, for mathutils; started through blender-start.py, as for durchblick_pruefen.py):
    python -X utf8 tools/blender-start.py tools/models/ebenen_pruefen.py -- <model.glb> [...]
            [--abstand 0.0005] [--winkel 2] [--farbe 8] [--grenze 1] [--zeilen 12]
--abstand: metres two faces may be apart and still count as one plane; --winkel: degrees between their normals;
--farbe: smallest difference of one colour channel (0..255) that counts; --grenze: visible mm2 allowed per model;
--zeilen: places listed per model. Exit code 1 if a model is over the limit or has no triangles.
"""
import math
import os
import struct
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import check_closed  # noqa: E402
from mathutils import Vector  # noqa: E402
from mathutils.bvhtree import BVHTree  # noqa: E402

GRID = 8        # samples along one side of each piece of an overlap
RAYS = 96       # directions tried to see whether a place can be looked at from outside


def png_pixels(data):
    """(width, height, rows of (r, g, b)) of an 8 bit PNG without interlace (what the generators write)."""
    pos, idat, palette = 8, b"", None
    while pos < len(data):
        length, kind = struct.unpack_from(">I4s", data, pos)
        body = data[pos + 8:pos + 8 + length]
        pos += 12 + length
        if kind == b"IHDR":
            width, height, depth, ctype, _, _, interlace = struct.unpack(">IIBBBBB", body)
            if depth != 8 or interlace or ctype not in (2, 3, 6):
                raise ValueError(f"PNG with depth {depth}, type {ctype}, interlace {interlace}: not handled")
        elif kind == b"PLTE":
            palette = [tuple(body[i:i + 3]) for i in range(0, len(body), 3)]
        elif kind == b"IDAT":
            idat += body
    bpp = {2: 3, 3: 1, 6: 4}[ctype]
    raw, stride = zlib.decompress(idat), width * bpp
    rows, prior, at = [], bytearray(stride), 0
    for _ in range(height):
        kind, line = raw[at], bytearray(raw[at + 1:at + 1 + stride])
        at += 1 + stride
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prior[i]
            c = prior[i - bpp] if i >= bpp else 0
            if kind == 1:
                line[i] = (line[i] + a) & 255
            elif kind == 2:
                line[i] = (line[i] + b) & 255
            elif kind == 3:
                line[i] = (line[i] + (a + b) // 2) & 255
            elif kind == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        prior = line
        if ctype == 3:
            rows.append([palette[v] for v in line])
        else:
            rows.append([tuple(line[i:i + 3]) for i in range(0, stride, bpp)])
    return width, height, rows


def load(path):
    """Corners, triangles (indices), texture coordinates per corner and the texture of each triangle."""
    js, blob = check_closed.read_glb(path)
    images = []
    for image in js.get("images", []):
        view = js["bufferViews"][image["bufferView"]]
        first = view.get("byteOffset", 0)
        images.append(png_pixels(blob[first:first + view["byteLength"]]))
    corners, uvs, tris, textures = [], [], [], []
    for node in js.get("nodes", []):
        if "mesh" not in node:
            continue
        offset = Vector(node.get("translation", (0, 0, 0)))
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            material = js["materials"][prim["material"]]["pbrMetallicRoughness"]
            texture = images[js["textures"][material["baseColorTexture"]["index"]]["source"]]
            first = len(corners)
            corners += [Vector(p) + offset for p in check_closed.accessor(js, blob, prim["attributes"]["POSITION"])]
            uvs += check_closed.accessor(js, blob, prim["attributes"]["TEXCOORD_0"])
            idx = [r[0] for r in check_closed.accessor(js, blob, prim["indices"])]
            for k in range(0, len(idx), 3):
                tris.append([first + i for i in idx[k:k + 3]])
                textures.append(texture)
    return corners, uvs, tris, textures


def colour(point, tri, corners, uvs, texture):
    """The texel the triangle shows at a point of its plane (nearest, as the game samples)."""
    a, b, c = (corners[i] for i in tri)
    v0, v1, v2 = b - a, c - a, point - a
    d00, d01, d11 = v0.dot(v0), v0.dot(v1), v1.dot(v1)
    d20, d21 = v2.dot(v0), v2.dot(v1)
    den = d00 * d11 - d01 * d01
    v = (d11 * d20 - d01 * d21) / den
    w = (d00 * d21 - d01 * d20) / den
    u = 1 - v - w
    width, height, rows = texture
    s = sum(f * uvs[i][0] for f, i in zip((u, v, w), tri))
    t = sum(f * uvs[i][1] for f, i in zip((u, v, w), tri))
    return rows[int(t * height) % height][int(s * width) % width]


def clip(poly, edge_a, edge_b):
    """The part of a 2D polygon left of the line edge_a -> edge_b (Sutherland-Hodgman)."""
    def side(p):
        return (edge_b[0] - edge_a[0]) * (p[1] - edge_a[1]) - (edge_b[1] - edge_a[1]) * (p[0] - edge_a[0])
    out = []
    for k, p in enumerate(poly):
        q = poly[(k + 1) % len(poly)]
        sp, sq = side(p), side(q)
        if sp >= 0:
            out.append(p)
        if (sp >= 0) != (sq >= 0):
            f = sp / (sp - sq)
            out.append((p[0] + f * (q[0] - p[0]), p[1] + f * (q[1] - p[1])))
    return out


def area(poly):
    return 0.5 * sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(poly, poly[1:] + poly[:1]))


def samples(poly):
    """(point, share of the area in m2) spread over a convex 2D polygon."""
    for k in range(1, len(poly) - 1):
        a, b, c = poly[0], poly[k], poly[k + 1]
        piece = abs(area([a, b, c]))
        for i in range(GRID):
            for j in range(GRID - i):
                for shift, used in ((1 / 3, True), (2 / 3, i + j < GRID - 1)):
                    if used:
                        u, v = (i + shift) / GRID, (j + shift) / GRID
                        yield ((a[0] + u * (b[0] - a[0]) + v * (c[0] - a[0]), a[1] + u * (b[1] - a[1]) + v * (c[1] - a[1])),
                               piece / GRID ** 2)


def hemisphere(normal):
    side = normal.orthogonal().normalized()
    up = normal.cross(side)
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(RAYS):
        z = 0.08 + 0.92 * (i + 0.5) / RAYS
        r = math.sqrt(1 - z * z)
        yield normal * z + side * (r * math.cos(golden * i)) + up * (r * math.sin(golden * i))


def visible(tree, point, directions):
    return any(tree.ray_cast(point, d)[0] is None for d in directions)


def check(path, distance, angle, threshold):
    """(triangles, places): one place per pair of triangles that flickers where it can be seen."""
    corners, uvs, tris, textures = load(path)
    tree = BVHTree.FromPolygons(corners, tris)
    normals, boxes = [], []
    for tri in tris:
        a, b, c = (corners[i] for i in tri)
        n = (b - a).cross(c - a)
        normals.append(n.normalized() if n.length > 1e-10 else None)
        boxes.append(([min(a[k], b[k], c[k]) - distance for k in range(3)], [max(a[k], b[k], c[k]) for k in range(3)]))
    limit = math.cos(math.radians(angle))
    places = []
    for i, ni in enumerate(normals):
        if ni is None:
            continue
        origin = corners[tris[i][0]]
        x = ni.orthogonal().normalized()
        y = ni.cross(x)

        def flat(p):
            return (p - origin).dot(x), (p - origin).dot(y)

        mine = [flat(corners[k]) for k in tris[i]]
        directions = None
        for j in range(i + 1, len(tris)):
            nj = normals[j]
            if nj is None or ni.dot(nj) < limit:
                continue
            (lo, hi), (lo2, hi2) = boxes[i], boxes[j]
            if any(lo[k] > hi2[k] or lo2[k] > hi[k] for k in range(3)):
                continue
            poly = [flat(corners[k]) for k in tris[j]]
            if area(poly) < 0:
                poly.reverse()
            for k in range(3):
                poly = clip(poly, mine[k], mine[(k + 1) % 3]) if poly else poly
            if len(poly) < 3 or abs(area(poly)) < 2e-7:
                continue
            anchor = corners[tris[j][0]]
            seen, centre, pair = 0.0, Vector((0, 0, 0)), {}
            for (u, v), share in samples(poly):
                p = origin + x * u + y * v
                gap = (p - anchor).dot(nj)
                if abs(gap) > distance:
                    continue
                one = colour(p, tris[i], corners, uvs, textures[i])
                two = colour(p - nj * gap, tris[j], corners, uvs, textures[j])
                if max(abs(a - b) for a, b in zip(one, two)) < threshold:
                    continue
                if directions is None:
                    directions = list(hemisphere(ni))
                if not visible(tree, p + ni * (distance + 1e-4), directions):
                    continue
                seen += share
                centre += p * share
                pair[(one, two)] = pair.get((one, two), 0) + share
            if seen > 0:
                places.append((seen * 1e6, centre / seen, ni, max(pair, key=pair.get)))
    return len(tris), places


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    options = {"--abstand": "0.0005", "--winkel": "2", "--farbe": "8", "--grenze": "1", "--zeilen": "12"}
    paths = []
    while args:
        arg = args.pop(0)
        if arg in options:
            options[arg] = args.pop(0)
        else:
            paths.append(arg)
    failed = 0
    for path in paths:
        count, places = check(path, float(options["--abstand"]), float(options["--winkel"]), int(options["--farbe"]))
        total = sum(p[0] for p in places)
        failed += count == 0 or total > float(options["--grenze"])
        print(f"EBENEN {os.path.basename(path)}: {len(places)} Flaechenpaare, {total:.0f} mm2 sichtbar flimmernd "
              f"({count} Dreiecke)")
        for size, at, normal, (one, two) in sorted(places, key=lambda p: -p[0])[:int(options["--zeilen"])]:
            print(f"    {size:7.1f} mm2 um ({at.x:+.3f}, {at.y:+.3f}, {at.z:+.3f}), Richtung ({normal.x:+.2f}, "
                  f"{normal.y:+.2f}, {normal.z:+.2f}), Farben {one} / {two}")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
