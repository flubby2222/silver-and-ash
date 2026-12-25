"""Druckt je Teil von gorm.glb Drehpunkt, Box (um den Drehpunkt) und Elternteil. Aufruf: python modell_masse.py <glb>"""
import json, struct, sys

data = open(sys.argv[1], "rb").read()
length = struct.unpack_from("<I", data, 12)[0]
doc = json.loads(data[20:20 + length])
nodes = doc["nodes"]
parent = {}
for i, n in enumerate(nodes):
    for c in n.get("children", []):
        parent[c] = i


def world(i):
    t = nodes[i].get("translation", [0, 0, 0])
    if i in parent:
        p = world(parent[i])
        return [a + b for a, b in zip(p, t)]
    return t


for i, n in enumerate(nodes):
    lo, hi = [9e9] * 3, [-9e9] * 3
    if "mesh" in n:
        for prim in doc["meshes"][n["mesh"]]["primitives"]:
            acc = doc["accessors"][prim["attributes"]["POSITION"]]
            lo = [min(a, b) for a, b in zip(lo, acc["min"])]
            hi = [max(a, b) for a, b in zip(hi, acc["max"])]
    w = world(i)
    print("%-14s pivot (%5.2f %5.2f %5.2f) box x %5.2f..%5.2f y %5.2f..%5.2f z %5.2f..%5.2f parent %s rot %s" % (
        n.get("name"), *w, lo[0], hi[0], lo[1], hi[1], lo[2], hi[2],
        nodes[parent[i]]["name"] if i in parent else "-", n.get("rotation")))
