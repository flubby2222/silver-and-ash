"""Schneidet die Feuerschale für Gorms Halle (Issue #1585) aus dem abgenommenen Kohlebecken (Probe #1524, Runde 2):
alles außer dem Fußgestell. In der Halle ruht die Schale auf einer Steinkonsole, das Gestell steckte darin.

Netz, Normalen, UVs und Textur bleiben Byte für Byte gleich; nur der Knoten `stand` und seine Daten fallen weg.

Aufruf (normales Python 3, kein Blender):
    python tools/models/gorms_halle/feuerschale.py <kohlebecken.glb> [Ziel, sonst assets/models/feuerschale.glb]
Danach: python tools/models/checksums.py
"""
import json
import os
import struct
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
ZIEL = os.path.join(HIER, "..", "..", "..", "assets", "models", "feuerschale.glb")
WEG = "stand"


def lesen(pfad):
    with open(pfad, "rb") as datei:
        roh = datei.read()
    laenge = struct.unpack("<I", roh[12:16])[0]
    return json.loads(roh[20:20 + laenge]), roh[20 + laenge + 8:]


def ohne(j, daten, name):
    """Der Baum ohne den Knoten `name`; Puffer-Ansichten, die niemand mehr nennt, fallen aus den Daten."""
    if [k for k in j["nodes"] if k["name"] == name and "children" not in k] == []:
        raise SystemExit(f"Im Modell gibt es keinen Knoten '{name}' ohne Kinder.")
    behalten = [i for i, k in enumerate(j["nodes"]) if k["name"] != name]
    knoten = {alt: neu for neu, alt in enumerate(behalten)}
    j["nodes"] = [j["nodes"][i] for i in behalten]
    for k in j["nodes"] + j["scenes"]:
        for feld in ("children", "nodes"):
            if feld in k:
                k[feld] = [knoten[i] for i in k[feld] if i in knoten]

    netze = sorted({k["mesh"] for k in j["nodes"] if "mesh" in k})
    j["meshes"] = [j["meshes"][i] for i in netze]
    for k in j["nodes"]:
        if "mesh" in k:
            k["mesh"] = netze.index(k["mesh"])

    felder = [(p, n) for m in j["meshes"] for p in m["primitives"] for n in ("indices",)]
    felder += [(p["attributes"], n) for m in j["meshes"] for p in m["primitives"] for n in p["attributes"]]
    zugriffe = sorted({wo[n] for wo, n in felder})
    j["accessors"] = [j["accessors"][i] for i in zugriffe]
    for wo, n in felder:
        wo[n] = zugriffe.index(wo[n])

    nutzer = j["accessors"] + j.get("images", [])
    ansichten = sorted({n["bufferView"] for n in nutzer})
    neu = bytearray()
    liste = []
    for i in ansichten:
        ansicht = dict(j["bufferViews"][i])
        start = ansicht.get("byteOffset", 0)
        neu += b"\0" * (-len(neu) % 4)
        stueck = daten[start:start + ansicht["byteLength"]]
        ansicht["byteOffset"] = len(neu)
        neu += stueck
        liste.append(ansicht)
    j["bufferViews"] = liste
    for n in nutzer:
        n["bufferView"] = ansichten.index(n["bufferView"])
    neu += b"\0" * (-len(neu) % 4)
    j["buffers"] = [{"byteLength": len(neu)}]
    return j, bytes(neu)


def schreiben(pfad, j, daten):
    text = json.dumps(j, separators=(",", ":")).encode("utf-8")
    text += b" " * (-len(text) % 4)
    gesamt = 12 + 8 + len(text) + 8 + len(daten)
    with open(pfad, "wb") as datei:
        datei.write(struct.pack("<4sII", b"glTF", 2, gesamt))
        datei.write(struct.pack("<I4s", len(text), b"JSON") + text)
        datei.write(struct.pack("<I4s", len(daten), b"BIN\0") + daten)


if __name__ == "__main__":
    if len(sys.argv) not in (2, 3):
        raise SystemExit(__doc__)
    ziel = sys.argv[2] if len(sys.argv) == 3 else os.path.normpath(ZIEL)
    schreiben(ziel, *ohne(*lesen(sys.argv[1]), WEG))
    print("geschrieben:", ziel)
