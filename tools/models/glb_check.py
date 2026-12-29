"""Nennt je Netz eines .glb-Modells die Masse und ob es geschlossen ist (Issue #554).

Aufruf (normales Python 3, aus dem Repository-Wurzelverzeichnis):
    python tools/models/glb_check.py assets/models/wall_niche_room_a.glb [...]
Die Masse sind die Ausdehnung x, y, z in Metern in den Achsen des Spiels (x seitlich, y oben, z vorn), mit der Lage und
Drehung der Knoten. Ob ein Netz geschlossen ist, rechnet check_closed.py; wer nur das wissen will, nimmt jenes.
Rueckgabewert 1, wenn ein Netz offene Kanten hat; sonst 2, wenn ein Aufruf ohne Datei kommt oder ein Modell kein Netz hat.
"""

import os
import sys

from check_closed import accessor, check, read_glb


def placed(node, p):
    """Ein Punkt des Netzes in den Koordinaten des Elternknotens: Groesse, dann Drehung, dann Lage."""
    if "matrix" in node:
        m = node["matrix"]
        return tuple(m[i] * p[0] + m[4 + i] * p[1] + m[8 + i] * p[2] + m[12 + i] for i in range(3))
    x, y, z = (c * s for c, s in zip(p, node.get("scale", (1, 1, 1))))
    qx, qy, qz, qw = node.get("rotation", (0, 0, 0, 1))
    tx, ty, tz = 2 * (qy * z - qz * y), 2 * (qz * x - qx * z), 2 * (qx * y - qy * x)
    turned = (x + qw * tx + qy * tz - qz * ty, y + qw * ty + qz * tx - qx * tz, z + qw * tz + qx * ty - qy * tx)
    return tuple(c + t for c, t in zip(turned, node.get("translation", (0, 0, 0))))


def sizes(path):
    """Liste (Netzname, kleinste Ecke, groesste Ecke)."""
    js, blob = read_glb(path)
    nodes = js.get("nodes", [])
    parent = {child: i for i, node in enumerate(nodes) for child in node.get("children", [])}
    result = []
    for i, node in enumerate(nodes):
        if "mesh" not in node:
            continue
        mesh = js["meshes"][node["mesh"]]
        points = [p for prim in mesh["primitives"] for p in accessor(js, blob, prim["attributes"]["POSITION"])]
        at = i
        while at is not None:
            points = [placed(nodes[at], p) for p in points]
            at = parent.get(at)
        result.append((node.get("name", mesh.get("name", "?")),
                       [min(p[a] for p in points) for a in range(3)], [max(p[a] for p in points) for a in range(3)]))
    return result


def main():
    paths = sys.argv[1:]
    if not paths:
        print(__doc__)
        return 2
    bad = 0
    empty = 0
    for path in paths:
        parts = check(path)
        if not sum(p[1] for p in parts):
            empty += 1
            print(f"{os.path.basename(path)}: KEIN NETZ (0 Dreiecke)")
            continue
        open_total = sum(p[2] for p in parts)
        bad += open_total > 0
        print(f"{os.path.basename(path)}: {'OFFEN' if open_total else 'geschlossen'} "
              f"({sum(p[1] for p in parts)} Dreiecke, {open_total} offene Kanten)")
        for name, low, high in sizes(path):
            spans = ", ".join(f"{axis} {a:.4f}..{b:.4f}" for axis, a, b in zip("xyz", low, high))
            print(f"    {name}: {spans}")
    return 1 if bad else 2 if empty else 0


if __name__ == "__main__":
    sys.exit(main())
