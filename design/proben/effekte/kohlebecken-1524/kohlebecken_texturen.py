"""Effekt-Texturen der Kohlebecken-Probe (#1524): die Glut als Daumenkino auf dem unveraenderten Modell.

Liest kohlebecken.glb und kohlebecken.png (Props-Paket 2, Runde 2) und schreibt je Fassung 16 Texturen (2 s, 8 Bilder je
Sekunde), die beim Zeichnen an die Stelle der Modelltextur treten: nur die Messing-Texel (Glutbett, Brocken, Schlitze)
werden neu gefaerbt, alles andere bleibt Byte fuer Byte gleich. Dazu die Flammenbilder der Fackel (fackel.py, gleiche
Zufallsfolge) als Text und eine Pruefsummenliste fuer das Spiel.

    "<Blender>/5.3/python/bin/python.exe" -I kohlebecken_texturen.py --modell <ordner mit glb und png> --aus <ordner>
"""
import argparse
import hashlib
import importlib.util
import json
import math
import os
import shutil
import struct

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FRAMES = 16                      # 2 s Schleife, 8 Bilder je Sekunde
VARIANTS = {"a": dict(shift=0.00, gain=1.02, pulse=0.12), "b": dict(shift=0.04, gain=1.10, pulse=0.17)}
# (x, y, z, Radius) der losen Brocken, aus props.py (Funktion kohlebecken)
CHUNKS = ((-0.02, 1.215, -0.04, 0.110), (-0.19, 1.160, 0.06, 0.100), (0.17, 1.175, 0.09, 0.092),
          (0.03, 1.125, 0.24, 0.082), (-0.18, 1.125, -0.18, 0.088), (0.17, 1.135, -0.16, 0.088),
          (-0.11, 1.150, 0.17, 0.072), (0.30, 1.095, -0.03, 0.074), (0.12, 1.170, 0.19, 0.060),
          (0.07, 1.290, 0.04, 0.062))


def load_fackel():
    spec = importlib.util.spec_from_file_location("fackel", os.path.join(HERE, "..", "fackel", "fackel.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def read_glb(path):
    """{Knotenname: (Positionen mit Knotenverschiebung, Normalen, UVs, Dreiecke)}."""
    data = open(path, "rb").read()
    length = struct.unpack("<I", data[12:16])[0]
    doc = json.loads(data[20:20 + length])
    binary = data[20 + length + 8:]
    kinds = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}
    width = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

    def accessor(index):
        a = doc["accessors"][index]
        view = doc["bufferViews"][a["bufferView"]]
        n = width[a["type"]]
        offset = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(binary, kinds[a["componentType"]], a["count"] * n, offset).reshape(a["count"], n)

    parts = {}
    for node in doc["nodes"]:
        primitive = doc["meshes"][node["mesh"]]["primitives"][0]
        move = np.array(node.get("translation", [0, 0, 0]), np.float32)
        attributes = primitive["attributes"]
        parts[node["name"]] = (accessor(attributes["POSITION"]) + move, accessor(attributes["NORMAL"]),
                               accessor(attributes["TEXCOORD_0"]), accessor(primitive["indices"]).reshape(-1, 3))
    return parts


def rasterize(part, width, height):
    """Je Texel Weltpunkt, Normale und Koerper (zusammenhaengendes Netzstueck) der Dreiecke dieses Teils."""
    pos, nor, uv, tris = part
    # Koerper: Dreiecke, die eine Ecke (gleiche Lage) teilen
    key = [tuple(np.round(p, 4)) for p in pos]
    parent = {}

    def find(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for tri in tris:
        for other in tri[1:]:
            parent[find(key[other])] = find(key[tri[0]])
    bodies = {}
    where = np.zeros((height, width, 3))
    normal = np.zeros((height, width, 3))
    body = np.full((height, width), -1)
    size = np.array([width, height])
    for tri in tris:
        a, b, c = uv[tri] * size
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int)
        x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-9:
            continue
        for y in range(y0 - 1, y1 + 1):
            for x in range(x0 - 1, x1 + 1):
                px, py = x + 0.5, y + 0.5
                l0 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / den
                l1 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / den
                l2 = 1 - l0 - l1
                if min(l0, l1, l2) < -0.08:
                    continue
                tx, ty = x % width, y % height
                if body[ty, tx] >= 0 and min(l0, l1, l2) < 0:
                    continue
                where[ty, tx] = l0 * pos[tri[0]] + l1 * pos[tri[1]] + l2 * pos[tri[2]]
                n = l0 * nor[tri[0]] + l1 * nor[tri[1]] + l2 * nor[tri[2]]
                normal[ty, tx] = n / max(np.linalg.norm(n), 1e-6)
                body[ty, tx] = bodies.setdefault(find(key[tri[0]]), len(bodies))
    return where, normal, body


def bake(model_dir, out_dir):
    fackel = load_fackel()
    atlas = fackel.load_png_rgb(os.path.join(model_dir, "kohlebecken.png"))
    height, width = atlas.shape[:2]
    pal = json.load(open(os.path.join(HERE, "palette_glut.json"), encoding="utf-8"))
    brass = [np.array(c, float) for c in pal["messing"]]
    iron = [np.array(c, float) for c in pal["rusteisen"]]
    hot = np.zeros((height, width), bool)
    step = np.full((height, width), -1)
    for i, colour in enumerate(brass):
        match = np.abs(atlas - colour).max(axis=2) <= 1.5
        hot |= match
        step[match] = i

    parts = read_glb(os.path.join(model_dir, "kohlebecken.glb"))
    where, normal, body = rasterize(parts["coals"], width, height)
    bowl_where, _, bowl_body = rasterize(parts["bowl"], width, height)
    coals = hot & (body >= 0)
    bowl = hot & (bowl_body >= 0) & ~coals

    rng = np.random.default_rng(1524)
    # Glutzellen: Saatpunkte im Becken, die Adern liegen auf den Zellgrenzen
    seeds = np.stack([rng.uniform(-0.40, 0.40, 420), rng.uniform(1.00, 1.34, 420), rng.uniform(-0.40, 0.40, 420)], 1)
    phase = rng.uniform(0, 2 * math.pi, len(seeds))
    rate = rng.integers(1, 3, len(seeds))
    p = where[coals]
    n = normal[coals]
    dist = np.linalg.norm(p[:, None, :] - seeds[None, :, :], axis=2)
    near = np.argsort(dist, axis=1)[:, :2]
    d1 = dist[np.arange(len(p)), near[:, 0]]
    d2 = dist[np.arange(len(p)), near[:, 1]]
    cell = near[:, 0]
    vein = np.clip(1 - (d2 - d1) / 0.022, 0, 1)
    thin = np.clip(1 - (d2 - d1) / 0.011, 0, 1)

    # Brocken oder Bett: der Koerper mit den meisten Texeln unter der Spitze ist das Bett
    ids = body[coals]
    spans = {i: np.ptp(p[ids == i][:, 0]) for i in np.unique(ids)}
    bed = ids == max(spans, key=spans.get)
    centres = np.array([c[:3] for c in CHUNKS])
    radii = np.array([c[3] for c in CHUNKS])
    nearest = np.argmin(np.linalg.norm(p[:, None, :] - centres[None], axis=2), axis=1)
    under = np.clip((centres[nearest, 1] - p[:, 1]) / radii[nearest] + 0.25, 0, 1)
    top = ~bed & (n[:, 1] > 0.30)
    flank = ~bed & ~top
    ash = rng.uniform(0, 1, len(p)) < 0.10
    radius = np.hypot(p[:, 0], p[:, 2])
    # unter den Brocken gestaute Hitze, freie Flaechen verascht
    gap = np.clip(1 - (np.min(np.linalg.norm(p[:, None, :] - centres[None], axis=2) - radii[None], axis=1)) / 0.07, 0, 1)

    bx = bowl_where[bowl]
    sector = np.floor((np.arctan2(bx[:, 2], bx[:, 0]) + math.pi / 2) / (math.pi / 5)).astype(int) % 10
    slit_phase = rng.uniform(0, 2 * math.pi, 10)
    slit_low = np.clip((0.94 - bx[:, 1]) / 0.12, 0, 1)
    inside = np.hypot(bx[:, 0], bx[:, 2]) < 0.34
    bowl_step = step[bowl]

    stats = {}
    for name, look in VARIANTS.items():
        shares = []
        for k in range(FRAMES):
            w = 2 * math.pi * k / FRAMES
            pulse = np.sin(w * rate[cell] + phase[cell])
            wave = np.sin(w + 9.0 * (p[:, 0] + p[:, 2]))
            heat = np.where(bed, 0.20 + 0.42 * vein + 0.20 * gap + 0.14 * np.clip(1 - radius / 0.36, 0, 1), 0.0)
            heat = np.where(flank, 0.14 + 0.46 * vein + 0.34 * under, heat)
            heat = np.where(top, 0.04 + 0.66 * thin, heat)
            heat = heat * look["gain"] + look["shift"] + look["pulse"] * pulse * np.where(top, 0.5, 1.0) + 0.07 * wave
            colour = np.empty((len(p), 3))
            colour[:] = iron[0]
            for limit, value in ((0.20, iron[1]), (0.34, brass[0]), (0.47, brass[1]), (0.61, brass[2]),
                                 (0.75, brass[3]), (0.88, brass[4]), (1.02, brass[5])):
                colour[heat >= limit] = value
            # Aschekruste: helle Flecken auf den Oberseiten, wo nichts glueht
            colour[top & ash & (heat < 0.34)] = iron[4]
            colour[top & ash & (heat < 0.20)] = iron[3]
            out = atlas.copy()
            out[coals] = colour
            flick = 0.6 * np.sin(w * 3 + slit_phase[sector]) + 0.4 * np.sin(w * 5 + 2.3 * slit_phase[sector])
            level = np.clip(np.rint(np.where(bowl_step >= 5, 3.0, 1.2) + slit_low + 1.3 * flick * (0.6 + 2.5 * look["pulse"])), 0, 5)
            level = np.where(inside, 1 + (flick > 0.45), level).astype(int)
            out[bowl] = np.array(brass)[level]
            out[hot & ~coals & ~bowl] = brass[1]      # Saum um die Inseln: am Dreiecksrand mit abgetastet
            fackel.save_png(out, os.path.join(out_dir, f"glut_{name}_{k:02d}.png"))
            shares.append(float((heat >= 0.75).mean()))
        stats[name] = dict(anteil_texel_ab_messing4=[round(min(shares), 3), round(max(shares), 3)])

    stats["texel"] = dict(glutbett_und_brocken=int(coals.sum()), schlitze_und_schale=int(bowl.sum()),
                          davon_vorher_ab_messing5=int((step[hot] >= 5).sum()), messing_texel=int(hot.sum()))
    return fackel, stats


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--modell", required=True)
    parser.add_argument("--aus", required=True)
    args = parser.parse_args()
    os.makedirs(args.aus, exist_ok=True)
    for name in ("kohlebecken.glb", "kohlebecken.png"):
        shutil.copy(os.path.join(args.modell, name), os.path.join(args.aus, name))
    fackel, stats = bake(args.modell, args.aus)
    with open(os.path.join(args.aus, "flammen.txt"), "w", newline="\n") as f:
        for image in fackel.flipbook_images():
            # oberste Zeile zuerst (in fackel.py ist Zeile 0 der Fuss)
            f.write("\n".join("".join("." if v < 0 else str(v) for v in row) for row in image[::-1]) + "\n\n")
    with open(os.path.join(args.aus, "models.sha256"), "w", newline="\n") as f:
        for name in sorted(os.listdir(args.aus)):
            if name.endswith((".glb", ".png")):
                data = open(os.path.join(args.aus, name), "rb").read()
                f.write(f"{hashlib.sha256(data).hexdigest()} {len(data)} {name}\n")
    print("STATS " + json.dumps(stats))


if __name__ == "__main__":
    main()
