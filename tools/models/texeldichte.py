"""Misst die Texeldichte (Pixel je Meter) der .glb-Modelle, ohne Blender (Issue #610, Art Bible Regel 36).

Je Dreieck: Dichte = Wurzel(UV-Flaeche in Pixeln / Weltflaeche in m^2). Die UV-Flaeche zaehlt in Pixeln der Textur,
die das Material des Dreiecks benutzt; die Weltflaeche beruecksichtigt die Knoten-Transformationen der Datei.
Je Modell: flaechengewichteter Median und Streuung (P10, P90) sowie der Hoechstwert. Dreiecke ohne UV-Flaeche (alle
Ecken lesen dieselbe Stelle oder eine Linie) zaehlen nicht in die Dichte, sondern als Anteil "einfarbig".
"Belegung" = Summe der UV-Flaechen durch die Flaeche der Textur(en); ueber 100 % heisst, Pixel werden mehrfach benutzt
(Kachel oder gemeinsame Insel).

Die Dichte gilt fuer die Groesse in der Datei. Zeichnet das Spiel ein Modell vergroessert, teilt man durch den Faktor:
--massstab name=faktor (mehrfach moeglich).

Aufruf (normales Python 3, aus dem Repository-Wurzelverzeichnis):
    python tools/models/texeldichte.py                              alle Modelle in assets/models/
    python tools/models/texeldichte.py assets/models/chest.glb [...]
    python tools/models/texeldichte.py --teile assets/models/chest.glb     je Teil (Knoten) eine Zeile
    python tools/models/texeldichte.py --massstab phiole_a=1.15 --markdown tabelle.md
    python tools/models/texeldichte.py --selbsttest                 Faelle mit bekannter Antwort, Exit 1 bei Abweichung
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import glob
import json
import math
import os
import re
import struct
import sys
import tempfile
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import check_closed  # noqa: E402  (GLB-Leser: read_glb, accessor)

MODELS = os.path.join(HERE, "..", "..", "assets", "models")
FLACH = 1e-3          # UV-Flaeche in Pixeln^2, darunter liest das Dreieck keine Flaeche


def mat_mul(a, b):
    """4x4, zeilenweise; a * b (erst b, dann a, Spaltenvektoren)."""
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def node_matrix(node):
    """Lokale Matrix eines glTF-Knotens (matrix oder T * R * S)."""
    if "matrix" in node:
        m = node["matrix"]  # spaltenweise
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    tx, ty, tz = node.get("translation", (0, 0, 0))
    x, y, z, w = node.get("rotation", (0, 0, 0, 1))
    sx, sy, sz = node.get("scale", (1, 1, 1))
    rot = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
           [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
           [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    scale = (sx, sy, sz)
    out = [[rot[r][c] * scale[c] for c in range(3)] + [(tx, ty, tz)[r]] for r in range(3)]
    out.append([0, 0, 0, 1])
    return out


def world_matrices(js):
    """Weltmatrix je Knoten."""
    nodes = js.get("nodes", [])
    result = [None] * len(nodes)
    children = {c for n in nodes for c in n.get("children", [])}
    stack = [(i, [[1 if r == c else 0 for c in range(4)] for r in range(4)]) for i in range(len(nodes)) if i not in children]
    while stack:
        i, parent = stack.pop()
        result[i] = mat_mul(parent, node_matrix(nodes[i]))
        stack += [(c, result[i]) for c in nodes[i].get("children", [])]
    return result


def apply(m, p):
    return tuple(m[r][0] * p[0] + m[r][1] * p[1] + m[r][2] * p[2] + m[r][3] for r in range(3))


def area3(a, b, c):
    u = [b[i] - a[i] for i in range(3)]
    v = [c[i] - a[i] for i in range(3)]
    n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
    return 0.5 * math.sqrt(sum(x * x for x in n))


def area2(a, b, c):
    return 0.5 * abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]))


def png_size(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("Bild ist kein PNG")
    return struct.unpack(">II", data[16:24])


def texture_size(js, blob, prim):
    """(Bildindex, Breite, Hoehe, UV-Satz) der Grundfarbe, oder None ohne Textur."""
    if "material" not in prim:
        return None
    info = js["materials"][prim["material"]].get("pbrMetallicRoughness", {}).get("baseColorTexture")
    if info is None:
        return None
    image = js["textures"][info["index"]]["source"]
    bv = js["bufferViews"][js["images"][image]["bufferView"]]
    off = bv.get("byteOffset", 0)
    w, h = png_size(blob[off:off + 32])
    return image, w, h, info.get("texCoord", 0)


def triangles(path):
    """Liefert (Teil, Weltflaeche, UV-Flaeche in Pixeln^2 oder None ohne Textur, Bildschluessel, W, H) je Dreieck."""
    js, blob = check_closed.read_glb(path)
    matrices = world_matrices(js)
    for n, node in enumerate(js.get("nodes", [])):
        if "mesh" not in node:
            continue
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            if prim.get("mode", 4) != 4:
                continue
            pos = [apply(matrices[n], p) for p in check_closed.accessor(js, blob, prim["attributes"]["POSITION"])]
            idx = ([r[0] for r in check_closed.accessor(js, blob, prim["indices"])] if "indices" in prim
                   else list(range(len(pos))))
            tex = texture_size(js, blob, prim)
            uv = None
            if tex and ("TEXCOORD_%d" % tex[3]) in prim["attributes"]:
                acc = js["accessors"][prim["attributes"]["TEXCOORD_%d" % tex[3]]]
                norm = {5121: 255.0, 5123: 65535.0}.get(acc["componentType"], 1.0)
                uv = [(u / norm * tex[1], v / norm * tex[2])
                      for u, v in check_closed.accessor(js, blob, prim["attributes"]["TEXCOORD_%d" % tex[3]])]
            for i in range(0, len(idx), 3):
                a, b, c = idx[i:i + 3]
                world = area3(pos[a], pos[b], pos[c])
                if uv is None:
                    yield node.get("name", "?"), world, None, None, 0, 0
                else:
                    yield node.get("name", "?"), world, area2(uv[a], uv[b], uv[c]), tex[0], tex[1], tex[2]


def quantile(pairs, q):
    """Flaechengewichtetes Quantil: pairs = [(wert, gewicht)] sortiert nach Wert."""
    total = sum(w for _, w in pairs)
    run = 0.0
    for value, weight in pairs:
        run += weight
        if run >= q * total - 1e-9:
            return value
    return pairs[-1][0]


def measure(tris, scale=1.0):
    """Kennzahlen einer Dreiecksliste; scale = Faktor, mit dem das Spiel das Modell zeichnet."""
    tris = list(tris)
    pairs = sorted((math.sqrt(uv / area) / scale, area) for _, area, uv, *_ in tris
                   if uv is not None and uv > FLACH and area > 1e-9)
    total = sum(t[1] for t in tris) * scale * scale
    flat = sum(t[1] for t in tris if t[2] is None or t[2] <= FLACH) * scale * scale
    images = {t[3]: (t[4], t[5]) for t in tris if t[3] is not None}
    used = sum(t[2] for t in tris if t[2] is not None)
    size = sum(w * h for w, h in images.values())
    result = {"flaeche": total, "einfarbig": flat / total if total else 0.0,
              "bilder": sorted(images.values()), "belegung": used / size if size else 0.0, "dreiecke": len(tris)}
    for key, q in (("p10", 0.10), ("median", 0.5), ("p90", 0.90)):
        result[key] = quantile(pairs, q) if pairs else None
    result["max"] = pairs[-1][0] if pairs else None
    return result


def fmt(v):
    return "-" if v is None else "%.0f" % v


HEADER = ["| Modell | Textur | Flaeche m^2 | P10 | Median | P90 | max | einfarbig | Belegung |",
          "|---|---|---:|---:|---:|---:|---:|---:|---:|"]


def row(name, r, scale):
    label = name if scale == 1.0 else "%s (x%g)" % (name, scale)
    tex = ", ".join("%dx%d" % b for b in r["bilder"]) or "-"
    return "| %s | %s | %.2f | %s | %s | %s | %s | %.0f %% | %.0f %% |" % (
        label, tex, r["flaeche"], fmt(r["p10"]), fmt(r["median"]), fmt(r["p90"]), fmt(r["max"]),
        100 * r["einfarbig"], 100 * r["belegung"])


# ---------------------------------------------------------------- Selbsttest

def make_png(w, h):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    raw = b"".join(b"\x00" + b"\x40" * w * 3 for _ in range(h))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def make_glb(path, quads, size, scale=1.0, parent=None):
    """quads: [(Breite m, Hoehe m, u0, v0, u1, v1)] in der Ebene, eine Textur size=(W, H); parent = Massstab eines
    Elternknotens ueber dem Mesh-Knoten."""
    pos, uv, idx = [], [], []
    x = 0.0
    for wm, hm, u0, v0, u1, v1 in quads:
        base = len(pos)
        pos += [(x, 0, 0), (x + wm, 0, 0), (x + wm, hm, 0), (x, hm, 0)]
        uv += [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        idx += [base, base + 1, base + 2, base, base + 2, base + 3]
        x += wm + 0.1
    png = make_png(*size)
    blobs = [b"".join(struct.pack("<3f", *p) for p in pos), b"".join(struct.pack("<2f", *p) for p in uv),
             struct.pack("<%dH" % len(idx), *idx), png]
    views, blob = [], b""
    for data in blobs:
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data)})
        blob += data + b"\x00" * (-len(data) % 4)
    js = {"asset": {"version": "2.0"}, "nodes": [{"mesh": 0, "name": "t", "scale": [scale, scale, scale]}],
          "meshes": [{"primitives": [{"attributes": {"POSITION": 0, "TEXCOORD_0": 1}, "indices": 2, "material": 0}]}],
          "materials": [{"pbrMetallicRoughness": {"baseColorTexture": {"index": 0}}}],
          "textures": [{"source": 0}], "images": [{"bufferView": 3, "mimeType": "image/png"}],
          "accessors": [{"bufferView": 0, "componentType": 5126, "count": len(pos), "type": "VEC3"},
                        {"bufferView": 1, "componentType": 5126, "count": len(uv), "type": "VEC2"},
                        {"bufferView": 2, "componentType": 5123, "count": len(idx), "type": "SCALAR"}],
          "bufferViews": views, "buffers": [{"byteLength": len(blob)}]}
    if parent is not None:
        js["nodes"] = [{"children": [1], "scale": [parent] * 3}, js["nodes"][0]]
    text = json.dumps(js).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)))
        f.write(struct.pack("<I4s", len(text), b"JSON") + text)
        f.write(struct.pack("<I4s", len(blob), b"BIN\x00") + blob)


def selbsttest():
    eins = [(1, 1, 0, 0, 1, 1)]
    # (Text, Vierecke, Textur, Knoten-Massstab, Eltern-Massstab, Zeichen-Massstab, Median, einfarbig, Flaeche m^2)
    cases = [
        ("1 x 1 m auf 64 x 64", eins, (64, 64), 1.0, None, 1.0, 64, 0.0, 1),
        ("2 x 1 m auf 128 x 64 (Breite und Hoehe getrennt)", [(2, 1, 0, 0, 1, 1)], (128, 64), 1.0, None, 1.0, 64, 0.0, 2),
        ("1 x 1 m, halbe Textur 256", [(1, 1, 0, 0, .5, .5)], (256, 256), 1.0, None, 1.0, 128, 0.0, 1),
        ("3 x 3 m gekachelt (UV 0..3) auf 64", [(3, 3, 0, 0, 3, 3)], (64, 64), 1.0, None, 1.0, 64, 0.0, 9),
        ("Knoten-Massstab 2", eins, (64, 64), 2.0, None, 1.0, 32, 0.0, 4),
        ("Elternknoten mit Massstab 2", eins, (64, 64), 1.0, 2.0, 1.0, 32, 0.0, 4),
        ("Zeichen-Massstab 2: Flaeche waechst im Quadrat", eins, (64, 64), 1.0, None, 2.0, 32, 0.0, 4),
        ("UV zusammengeklappt", [(1, 1, .5, .5, .5, .5)], (64, 64), 1.0, None, 1.0, None, 1.0, 1),
        ("grosse Flaeche 32 px/m, 20 winzige 1280 px/m: Median nach Flaeche",
         [(2, 2, 0, 0, 1, 1)] + [(.05, .05, 0, 0, 1, 1)] * 20, (64, 64), 1.0, None, 1.0, 32, 0.0, 4.05),
        ("1 m^2 mit 32, 2 m^2 mit 64, 1 m^2 mit 128 px/m: Median, nicht P10, P90 oder Mittel",
         [(1, 1, 0, 0, .25, .25), (2, 1, 0, 0, 1, .5), (1, 1, 0, 0, 1, 1)], (128, 128), 1.0, None, 1.0, 64, 0.0, 4),
    ]
    bad = 0
    with tempfile.TemporaryDirectory() as folder:
        for i, (text, quads, size, node_scale, parent, draw, want, want_flat, want_area) in enumerate(cases):
            path = os.path.join(folder, "fall%d.glb" % i)
            make_glb(path, quads, size, node_scale, parent)
            r = measure(triangles(path), draw)
            got = r["median"]
            ok = ((got is None and want is None) or (got is not None and want is not None and abs(got - want) < 0.01))
            ok = ok and abs(r["einfarbig"] - want_flat) < 1e-6 and abs(r["flaeche"] - want_area) < 1e-5
            bad += not ok
            print("%s  %s: Median %s (soll %s), Flaeche %.4g m^2 (soll %g), einfarbig %.0f %%" % (
                "ok    " if ok else "FALSCH", text, got and round(got, 2), want, r["flaeche"], want_area,
                100 * r["einfarbig"]))
    print("%d von %d Faellen falsch" % (bad, len(cases)))
    return 1 if bad else 0


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("paths", nargs="*")
    ap.add_argument("--teile", action="store_true", help="je Teil (Knoten) eine Zeile")
    ap.add_argument("--massstab", action="append", default=[], metavar="NAME=FAKTOR",
                    help="Faktor, mit dem das Spiel das Modell zeichnet (Name als regulaerer Ausdruck)")
    ap.add_argument("--markdown", default="", help="Tabelle in diese Datei statt nach stdout")
    ap.add_argument("--selbsttest", action="store_true")
    a = ap.parse_args(argv)
    if a.selbsttest:
        return selbsttest()
    scales = []
    for item in a.massstab:
        name, _, factor = item.partition("=")
        scales.append((name, float(factor)))
    paths = a.paths or sorted(glob.glob(os.path.join(MODELS, "*.glb")))
    out = list(HEADER)
    for path in paths:
        name = os.path.splitext(os.path.basename(path))[0]
        scale = next((f for pattern, f in scales if re.fullmatch(pattern, name)), 1.0)
        tris = list(triangles(path))
        if a.teile:
            for part in dict.fromkeys(t[0] for t in tris):
                out.append(row("%s/%s" % (name, part), measure([t for t in tris if t[0] == part], scale), scale))
        else:
            out.append(row(name, measure(tris, scale), scale))
    text = "\n".join(out) + "\n"
    if a.markdown:
        with open(a.markdown, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
        print("%d Modelle -> %s" % (len(paths), a.markdown))
    else:
        sys.stdout.write(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
