"""Die Truhe fuers Spiel (Issue #1338): Treibholz H2, Beschlaege A1, hohl, innen rohes Holz (#1307, Runde 5), mit
getrenntem Schloss fuer das Entriegeln (#1336, Fassung B).

Was das Skript tut:
  1. Es baut mit tools/models/kiste_neutral.py (Fassung "r5") die angenommene verschlossene Truhe, Atlas "holz".
  2. Es teilt den einen Schloss-Knoten in drei: lock (Schild, bleibt stehen), padlock (Kasten) und hasp (Riegel). Die
     Dreiecke werden an den drei Halbbreiten 0,14 / 0,10 / 0,055 getrennt; Drehpunkte wie in der Probe #1336
     (padlock 0 / 0,375 / 0,40, hasp 0 / 0,36 / 0,40).
  3. Kasten und Riegel sind im Probestueck helles Metall; im Spiel dunkles Eisen wie die Beschlaege (vorlaeufige
     Entscheidung der Leitung, Issue #1338): die Texturkoordinaten zeigen auf die dunklen Felder "lock" und
     "lockface" des Atlas statt auf "extra" und "kasten". Der Atlas selbst bleibt unveraendert.
  4. Es schreibt chest.glb (Knoten base, glow, lid, lock, padlock, hasp; ohne Animation - der Zeitverlauf steht in
     SilverAndAsh.Core, Presentation/ChestOpening.cs) und chest.png (der Atlas).

Die unverschlossene Truhe ist dasselbe Modell ohne padlock und hasp (das Schild lock bleibt) - die Dreiecke von base,
lid und lock sind die der "platte"-Fassung (424 Dreiecke).

Aufruf (aus dem Wurzelordner; Blenders Python bringt NumPy mit, TEMP/TMP vorher auf einen Ordner im Arbeitsbaum setzen):
    "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/models/kiste_h2.py -- <Ausgabeordner>
Danach `python tools/models/checksums.py` (Pruefsummenliste) und `python tools/models/kiste_h2_pruefen.py`.
Nichts heruntergeladen.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import json
import os
import struct
import sys
import tempfile

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

TEX = 128.0
# Atlas-Felder in Texeln (u, v wie in der glb-Datei, v von oben): Quelle -> Ziel. "extra" (helles Metall, 8 x 8) wird zum
# dunklen Feld "lock" (16 x 16), "kasten" (heller Kasten mit Schluesselloch) zum dunklen Feld "lockface".
MAPPINGS = [
    ((88.0, 64.0, 96.0, 72.0), (96.0, 64.0, 112.0, 80.0)),
    ((56.0, 64.0, 80.0, 88.0), (32.0, 64.0, 56.0, 88.0)),
]
# Teile des Schloss-Knotens: (Name, Halbbreite, Drehpunkt in Welt/Modellraum, Zahl der Dreiecke)
LOCK_PARTS = [("lock", 0.14, None, 16), ("padlock", 0.10, [0.0, 0.375, 0.4], 12), ("hasp", 0.055, [0.0, 0.36, 0.4], 12)]


def read_glb(path):
    raw = open(path, "rb").read()
    end = 20 + struct.unpack_from("<I", raw, 12)[0]
    return json.loads(raw[20:end]), bytearray(raw[end + 8:])


def write_glb(path, doc, buf):
    doc["buffers"][0]["byteLength"] = len(buf)
    meta = json.dumps(doc, separators=(",", ":")).encode()
    meta += b" " * (-len(meta) % 4)
    buf = bytes(buf) + bytes(-len(buf) % 4)
    size = 28 + len(meta) + len(buf)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sIII4s", b"glTF", 2, size, len(meta), b"JSON") + meta
                + struct.pack("<I4s", len(buf), b"BIN\0") + buf)


def remap_uv(uv):
    """Verschiebt die Texturkoordinaten (Einheit 0..1) der hellen Felder auf die dunklen."""
    px = uv * TEX
    out = px.copy()
    for (sx0, sy0, sx1, sy1), (tx0, ty0, tx1, ty1) in MAPPINGS:
        inside = (px[:, 0] >= sx0) & (px[:, 0] <= sx1) & (px[:, 1] >= sy0) & (px[:, 1] <= sy1)
        out[inside, 0] = tx0 + (px[inside, 0] - sx0) * (tx1 - tx0) / (sx1 - sx0)
        out[inside, 1] = ty0 + (px[inside, 1] - sy0) * (ty1 - ty0) / (sy1 - sy0)
    return (out / TEX).astype("<f4")


def split(quelle, ziel_glb, ziel_png):
    doc, buf = read_glb(quelle)
    nodes = doc["nodes"]
    assert [n["name"] for n in nodes] == ["base", "glow", "lid", "lock"]
    accessors = doc["accessors"]

    def read(index, width):
        a = accessors[index]
        view = doc["bufferViews"][a["bufferView"]]
        dtype = {5126: "<f4", 5123: "<u2"}[a["componentType"]]
        return np.frombuffer(buf, dtype, a["count"] * width, view["byteOffset"] + a.get("byteOffset", 0)).copy().reshape(-1, width)

    def add(data, kind, indices=False):
        a = np.asarray(data, dtype="<u2" if indices else "<f4")
        buf.extend(bytes(-len(buf) % 4))
        doc["bufferViews"].append(dict(buffer=0, byteOffset=len(buf), byteLength=a.nbytes,
                                       target=34963 if indices else 34962))
        buf.extend(a.tobytes())
        acc = dict(bufferView=len(doc["bufferViews"]) - 1, count=len(a), type=kind,
                   componentType=5123 if indices else 5126)
        if kind in ("VEC3", "SCALAR"):
            acc.update(min=np.atleast_1d(a.min(0)).tolist(), max=np.atleast_1d(a.max(0)).tolist())
        accessors.append(acc)
        return len(accessors) - 1

    original = doc["meshes"][3]["primitives"][0]
    attrs = original["attributes"]
    positions = read(attrs["POSITION"], 3)
    triangles = read(original["indices"], 1).reshape(-1, 3)
    widths = np.abs(positions[triangles, 0]).max(axis=1)
    lock_shift = np.array(nodes[3]["translation"])
    for i, (name, width, pivot, count) in enumerate(LOCK_PARTS, 3):
        selected = triangles[np.isclose(widths, width)]
        assert len(selected) == count, (name, len(selected))
        used, indices = np.unique(selected.flatten(), return_inverse=True)
        data = {}
        for key, index in attrs.items():
            kind = accessors[index]["type"]
            values = read(index, int(kind[-1]))[used]
            if key == "POSITION" and pivot is not None:
                values = values + lock_shift - np.array(pivot)   # Ecken relativ zum neuen Drehpunkt
            if key == "TEXCOORD_0" and pivot is not None:
                values = remap_uv(values)
            data[key] = add(values, kind)
        mesh = dict(name=name, primitives=[dict(attributes=data, material=original["material"],
                                                indices=add(indices.astype("<u2"), "SCALAR", True))])
        if i == 3:
            doc["meshes"][3] = mesh
        else:
            doc["meshes"].append(mesh)
            nodes.append(dict(name=name, mesh=i, translation=pivot))
            doc["scenes"][0]["nodes"].append(i)

    doc.pop("animations", None)
    view = doc["bufferViews"][doc["images"][0]["bufferView"]]
    with open(ziel_png, "wb") as f:
        f.write(bytes(buf[view["byteOffset"]:view["byteOffset"] + view["byteLength"]]))
    write_glb(ziel_glb, doc, buf)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    out = os.path.abspath(args[0]) if args else os.path.join(os.getcwd(), "kiste_h2")
    os.makedirs(out, exist_ok=True)
    import kiste_neutral
    with tempfile.TemporaryDirectory() as tmp:
        kiste_neutral.main_r5(tmp)
        split(os.path.join(tmp, "kiste_h2_verschlossen_holz.glb"), os.path.join(out, "chest.glb"), os.path.join(out, "chest.png"))
    print("FERTIG", out)


if __name__ == "__main__":
    main()
