"""Die Faust fuer Nahkampfwaffen in der Ich-Sicht (melee_fist.glb, Issues #1064 und #1541).

Schneidet die Faust aus der abgenommenen "Axt mit Faust" (#1064, Runde 14: Daumen mit zwei Gliedern) heraus und legt sie als
eigenes Modell ab, damit jede Waffe mit rundem Stiel sie benutzen kann (naechste: Keule und Peitsche, #1379). Gebaut hat
die Hand design/proben/grafik/axt-faust-1064/axt_faust2.py; das geht nur auf dem Stand 3c0a6b72 (alte Axt, alte Haltung),
darum liegt das Ergebnis hunters_axe_fist.glb neben jenem Skript und ist hier die Quelle.

Aufruf (normales Python 3, aus dem Repository-Wurzelverzeichnis):
    python tools/models/melee_fist.py [<quelle.glb> <ziel.glb>]

Die Faust sind die zusammenhaengenden Teile, deren UVs im Handschuhfeld der Textur liegen (v 0,30..0,36 und u > 0,5).
Ecken, Normalen, UVs und die Textur bleiben unveraendert, die Koordinaten sind die der Axtdatei: Mit
FistGrip.FistInSleeve gezeichnet sitzt die Faust genau wie an der Axt. Danach: python tools/models/checksums.py.
"""
import json
import os
import struct
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
QUELLE = os.path.join(ROOT, "design", "proben", "grafik", "axt-faust-1064", "hunters_axe_fist.glb")
ZIEL = os.path.join(ROOT, "assets", "models", "melee_fist.glb")

FORMAT = {5126: "f", 5123: "H", 5125: "I"}
BREITE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def lesen(pfad):
    b = open(pfad, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j, d = json.loads(b[20:20 + n]), b[28 + n:]

    def feld(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        f, c = FORMAT[a["componentType"]], BREITE[a["type"]]
        schritt = v.get("byteStride", struct.calcsize(f) * c)
        return [struct.unpack_from("<%d%s" % (c, f), d, o + k * schritt) for k in range(a["count"])]

    pr = j["meshes"][0]["primitives"][0]
    attr = {name: feld(i) for name, i in pr["attributes"].items()}
    idx = [x[0] for x in feld(pr["indices"])]
    v = j["bufferViews"][j["images"][0]["bufferView"]]
    bild = d[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
    return j, attr, idx, bild


def handdreiecke(attr, idx):
    """Die Indizes der Faust, drei je Dreieck."""
    orte = {}
    ecke = [orte.setdefault(tuple(round(c, 6) for c in attr["POSITION"][i]), len(orte)) for i in idx]
    vater = list(range(len(orte)))

    def wurzel(i):
        while vater[i] != i:
            vater[i] = vater[vater[i]]
            i = vater[i]
        return i

    for t in range(0, len(ecke), 3):
        for q in ecke[t + 1:t + 3]:
            vater[wurzel(q)] = wurzel(ecke[t])
    teile = {}
    for t in range(0, len(ecke), 3):
        teile.setdefault(wurzel(ecke[t]), []).append(t)
    hand = []
    for dreiecke in teile.values():
        uv = [attr["TEXCOORD_0"][idx[t + i]] for t in dreiecke for i in range(3)]
        if min(v for _, v in uv) > 0.30 and max(v for _, v in uv) < 0.36 and min(u for u, _ in uv) > 0.5:
            for t in dreiecke:
                hand.extend(idx[t:t + 3])
    return hand


def schreiben(pfad, j, attr, hand, bild):
    neu = {}
    for i in hand:
        neu.setdefault(i, len(neu))
    daten, views, accessors = bytearray(), [], []

    def ansicht(b, ziel=None):
        daten.extend(b"\0" * (-len(daten) % 4))
        v = {"buffer": 0, "byteOffset": len(daten), "byteLength": len(b)}
        if ziel:
            v["target"] = ziel
        views.append(v)
        daten.extend(b)
        return len(views) - 1

    namen = ["POSITION", "NORMAL", "TEXCOORD_0"]
    for name in namen:
        werte = [attr[name][i] for i in neu]
        c = len(werte[0])
        a = {"bufferView": ansicht(b"".join(struct.pack("<%df" % c, *w) for w in werte), 34962),
             "componentType": 5126, "count": len(werte), "type": {2: "VEC2", 3: "VEC3"}[c]}
        if name == "POSITION":
            a["min"] = [min(w[k] for w in werte) for k in range(3)]
            a["max"] = [max(w[k] for w in werte) for k in range(3)]
        accessors.append(a)
    accessors.append({"bufferView": ansicht(struct.pack("<%dH" % len(hand), *(neu[i] for i in hand)), 34963),
                      "componentType": 5123, "count": len(hand), "type": "SCALAR"})
    bild_view = ansicht(bild)
    daten.extend(b"\0" * (-len(daten) % 4))
    # Der Name des Probeskripts bleibt stehen: So ist die Datei Byte fuer Byte die aus #1379.
    aus = {"asset": {"generator": "faust_r8.py", "version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}],
           "nodes": [{"mesh": 0, "name": "fist"}], "materials": j["materials"],
           "meshes": [{"name": "fist", "primitives": [{"attributes": {n: k for k, n in enumerate(namen)},
                                                       "indices": 3, "material": 0}]}],
           "textures": j["textures"], "images": [{"bufferView": bild_view, "mimeType": "image/png"}],
           "samplers": j["samplers"], "accessors": accessors, "bufferViews": views,
           "buffers": [{"byteLength": len(daten)}]}
    text = json.dumps(aus, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(pfad, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(text) + len(daten)))
        f.write(struct.pack("<II", len(text), 0x4E4F534A) + text)
        f.write(struct.pack("<II", len(daten), 0x004E4942) + bytes(daten))
    return len(hand) // 3


if __name__ == "__main__":
    quelle, ziel = sys.argv[1:3] if len(sys.argv) > 2 else (QUELLE, ZIEL)
    j, attr, idx, bild = lesen(quelle)
    print("Dreiecke Faust:", schreiben(ziel, j, attr, handdreiecke(attr, idx), bild))
