"""Liest die Teile eines glb als Dreiecksnetze in Dateikoordinaten (glTF-Lage + Knoten-Verschiebung), so wie das Spiel sie lädt.

Nur numpy (Blenders Python). Gemeinsam für vorsuche.py und messen.py.
"""
import json
import struct

import numpy as np

COMPONENTS = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def lade(pfad):
    """Teile als {Name: (Ecken Nx3, Dreiecke Mx3)} und Drehpunkte {Name: Vektor}."""
    with open(pfad, "rb") as datei:
        daten = datei.read()
    laenge = struct.unpack_from("<I", daten, 12)[0]
    gltf = json.loads(daten[20:20 + laenge])
    bin_start = 20 + laenge + 8
    blob = daten[bin_start:]

    def feld(nummer):
        acc = gltf["accessors"][nummer]
        view = gltf["bufferViews"][acc["bufferView"]]
        typ = COMPONENTS[acc["componentType"]]
        breite = WIDTHS[acc["type"]]
        start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
        schritt = view.get("byteStride", breite * np.dtype(typ).itemsize)
        zeilen = [np.frombuffer(blob, typ, breite, start + i * schritt) for i in range(acc["count"])]
        return np.array(zeilen, dtype=np.float64 if typ == np.float32 else np.int64)

    teile, punkte = {}, {}
    for knoten in gltf["nodes"]:
        if "mesh" not in knoten:
            continue
        lage = np.array(knoten.get("translation", [0, 0, 0]), dtype=np.float64)
        ecken, dreiecke, versatz = [], [], 0
        for prim in gltf["meshes"][knoten["mesh"]]["primitives"]:
            orte = feld(prim["attributes"]["POSITION"]) + lage
            index = feld(prim["indices"]).reshape(-1, 3) if "indices" in prim else np.arange(len(orte)).reshape(-1, 3)
            ecken.append(orte)
            dreiecke.append(index + versatz)
            versatz += len(orte)
        teile[knoten["name"]] = (np.vstack(ecken), np.vstack(dreiecke))
        punkte[knoten["name"]] = lage
    return teile, punkte


def wende(ecken, matrix):
    """Zeilenvektoren wie System.Numerics: v' = v * M (4x4, Verschiebung in der letzten Zeile)."""
    return ecken @ matrix[:3, :3] + matrix[3, :3]
