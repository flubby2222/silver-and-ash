"""Kleiner GLB-Leser ohne Pakete: liefert je Mesh-Knoten die Eckpunkte (Dateiraum, Knoten-Matrix angewandt).

Benutzung: python glb.py <datei.glb>   -> Knoten, Eckenzahl, Grenzen
"""
import json
import struct
import sys


def lade(pfad):
    with open(pfad, "rb") as f:
        daten = f.read()
    magic, version, laenge = struct.unpack_from("<III", daten, 0)
    assert magic == 0x46546C67
    pos = 12
    gltf = None
    bin_ = b""
    while pos < laenge:
        clen, ctype = struct.unpack_from("<II", daten, pos)
        chunk = daten[pos + 8:pos + 8 + clen]
        if ctype == 0x4E4F534A:
            gltf = json.loads(chunk.decode("utf8"))
        elif ctype == 0x004E4942:
            bin_ = chunk
        pos += 8 + clen
    return gltf, bin_


def _matrix(node):
    """Matrix 4x4 als Liste von Zeilen (glTF speichert Spalten-Hauptordnung)."""
    if "matrix" in node:
        m = node["matrix"]
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    t = node.get("translation", [0, 0, 0])
    q = node.get("rotation", [0, 0, 0, 1])
    s = node.get("scale", [1, 1, 1])
    x, y, z, w = q
    r = [
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ]
    return [[r[i][j] * s[j] for j in range(3)] + [t[i]] for i in range(3)] + [[0, 0, 0, 1]]


def _mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def knoten_ecken(gltf, bin_):
    """{Knotenname: [(x,y,z), ...]} im Dateiraum (Knoten-Hierarchie angewandt)."""
    nodes = gltf["nodes"]
    eltern = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            eltern[c] = i

    def welt(i):
        m = _matrix(nodes[i])
        while i in eltern:
            i = eltern[i]
            m = _mul(_matrix(nodes[i]), m)
        return m

    aus = {}
    for i, n in enumerate(nodes):
        if "mesh" not in n:
            continue
        m = welt(i)
        pts = []
        for prim in gltf["meshes"][n["mesh"]]["primitives"]:
            acc = gltf["accessors"][prim["attributes"]["POSITION"]]
            bv = gltf["bufferViews"][acc["bufferView"]]
            off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
            stride = bv.get("byteStride", 12)
            for k in range(acc["count"]):
                x, y, z = struct.unpack_from("<fff", bin_, off + k * stride)
                pts.append(tuple(m[r][0] * x + m[r][1] * y + m[r][2] * z + m[r][3] for r in range(3)))
        aus[n.get("name", str(i))] = pts
    return aus


if __name__ == "__main__":
    g, b = lade(sys.argv[1])
    for name, pts in knoten_ecken(g, b).items():
        xs, ys, zs = zip(*pts)
        print(name, len(pts), "x %.3f..%.3f y %.3f..%.3f z %.3f..%.3f" % (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
    print([n.get("name") for n in g["nodes"]])
