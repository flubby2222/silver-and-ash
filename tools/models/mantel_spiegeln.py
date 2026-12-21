"""Mantelhaelfte als exaktes Spiegelbild der anderen in eine glb schreiben (Issue #1134).

Aus hunter.glb entsteht eine Kopie, in der `coat_l` das Spiegelbild von `coat_r` an der Mittelebene des Jaegers (x = 0) ist, oder
umgekehrt (--quelle coat_l --ziel coat_r). Die Quellhaelfte bleibt Byte fuer Byte gleich; das Ziel bekommt:
  Ecken    x -> -x (Float32-Vorzeichenwechsel, verlustfrei), Ecken-Reihenfolge wie die Quelle (Ecke i links = Ecke i rechts)
  Normalen x -> -x
  UV       von der Quelle (beide Haelften nutzen dieselben Texel; die gemalte Schattierung ist damit auch gespiegelt gleich)
  Dreiecke Umlaufrichtung vertauscht (Ecke 1 und 2 je Dreieck), sonst zeigte das Spiegelbild nach innen
Nicht benutzte Puffer-Bereiche werden entfernt (Datei bleibt schlank). Reines Python, kein Blender, kein numpy.

Aufruf: python tools/models/mantel_spiegeln.py <eingang.glb> <ausgang.glb> [--quelle coat_r] [--ziel coat_l] [--ebene 0.0]
Mit --pruefen <glb> wird nur geprueft, ob Ziel und Quelle gespiegelt gleich sind (Exit-Code 1 sonst); Ausgabe je Merkmal
"SPIEGEL <merkmal> OK|FEHLER". Mit --verschiebe <m> wird das Ziel absichtlich um <m> in x verschoben (Gegenprobe fuer --pruefen).
"""
import argparse
import json
import struct
import sys


def lesen(pfad):
    d = open(pfad, "rb").read()
    n = struct.unpack("<I", d[12:16])[0]
    j = json.loads(d[20:20 + n])
    o = 20 + n
    m = struct.unpack("<I", d[o:o + 4])[0]
    return j, d[o + 8:o + 8 + m]


def schreiben(pfad, j, b):
    b = b + b"\0" * (-len(b) % 4)
    j["buffers"] = [{"byteLength": len(b)}]
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    out = b"glTF" + struct.pack("<II", 2, 12 + 8 + len(js) + 8 + len(b))
    out += struct.pack("<I", len(js)) + b"JSON" + js + struct.pack("<I", len(b)) + b"BIN\0" + b
    open(pfad, "wb").write(out)


SIZE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}
FMT = {5126: "f", 5123: "H", 5125: "I"}


def feld(j, b, ai):
    a = j["accessors"][ai]
    v = j["bufferViews"][a["bufferView"]]
    k = SIZE[a["type"]]
    off = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    f = "<%d%s" % (a["count"] * k, FMT[a["componentType"]])
    flach = struct.unpack_from(f, b, off)
    return [flach[i:i + k] for i in range(0, len(flach), k)] if k > 1 else list(flach)


def teil(j, name):
    for m in j["meshes"]:
        if m["name"].split(".")[0] == name:
            return m["primitives"][0]
    raise SystemExit("Teil %s fehlt" % name)


def spiegel_daten(q, ebene=0.0, verschiebe=0.0):
    """Ecken, Normalen, UV, Dreiecke (als Float32-Listen) der Spiegelhaelfte aus den Daten der Quelle."""
    pos = [(2 * ebene - p[0] + verschiebe, p[1], p[2]) for p in q["pos"]]
    nor = [(-n[0], n[1], n[2]) for n in q["nor"]]
    idx = q["idx"]
    idx2 = []
    for i in range(0, len(idx), 3):
        idx2 += [idx[i], idx[i + 2], idx[i + 1]]
    return pos, nor, q["uv"], idx2


def teil_daten(j, b, name):
    p = teil(j, name)
    at = p["attributes"]
    return dict(pos=feld(j, b, at["POSITION"]), nor=feld(j, b, at["NORMAL"]), uv=feld(j, b, at["TEXCOORD_0"]), idx=feld(j, b, p["indices"]))


def pruefen(pfad, quelle, ziel, ebene, verschiebe, toleranz=1e-6):
    """Ziel gegen das Spiegelbild der Quelle vergleichen. Gibt Zahl der Fehler zurueck."""
    j, b = lesen(pfad)
    q, z = teil_daten(j, b, quelle), teil_daten(j, b, ziel)
    pos, nor, uv, idx = spiegel_daten(q, ebene)
    fehler = 0
    ok = len(z["pos"]) == len(pos)
    ab = max((abs(a - c) for p, r in zip(pos, z["pos"]) for a, c in zip(p, r)), default=9) if ok else 9
    nab = max((abs(a - c) for p, r in zip(nor, z["nor"]) for a, c in zip(p, r)), default=9) if ok else 9
    for merkmal, gut, text in (("ecken", ok and ab <= toleranz, "max.abweichung_mm=%.4f n=%d/%d" % (ab * 1000, len(z["pos"]), len(pos))),
                               ("normalen", ok and nab <= toleranz, "max.abweichung=%.6f" % nab),
                               ("uv", z["uv"] == uv, ""),
                               ("umlauf", z["idx"] == idx, "Dreiecke=%d" % (len(idx) // 3))):
        fehler += not gut
        print("SPIEGEL %s %s %s" % (merkmal, "OK" if gut else "FEHLER", text))
    return fehler


def spiegeln(ein, aus, quelle, ziel, ebene, verschiebe=0.0):
    j, b = lesen(ein)
    q = teil_daten(j, b, quelle)
    pos, nor, uv, idx = spiegel_daten(q, ebene, verschiebe)
    p = teil(j, ziel)
    at = p["attributes"]
    neu = bytearray()

    def anlegen(ai, werte, comp, ziel_typ):
        a = j["accessors"][ai]
        k = SIZE[a["type"]]
        flach = [x for w in werte for x in (w if k > 1 else (w,))]
        daten = struct.pack("<%d%s" % (len(flach), FMT[comp]), *flach)
        # Platzhalter-Ansicht: Offset wird beim Neuaufbau gesetzt; die Bytes liegen in `neu`
        j["bufferViews"].append({"buffer": 0, "byteLength": len(daten), "byteOffset": len(b) + len(neu), "target": ziel_typ})
        neu.extend(daten + b"\0" * (-len(daten) % 4))
        a["bufferView"] = len(j["bufferViews"]) - 1
        a["componentType"] = comp
        a["byteOffset"] = 0
        a["count"] = len(werte)
        if "min" in a:
            a["min"] = [min(w[i] for w in werte) for i in range(k)]
            a["max"] = [max(w[i] for w in werte) for i in range(k)]
    b0 = b + b"\0" * (-len(b) % 4)
    j["bufferViews"] = list(j["bufferViews"])
    off0 = len(b0)
    # Offsets relativ zu b0 setzen
    start = len(j["bufferViews"])
    anlegen(at["POSITION"], pos, 5126, 34962)
    anlegen(at["NORMAL"], nor, 5126, 34962)
    anlegen(at["TEXCOORD_0"], uv, 5126, 34962)
    anlegen(p["indices"], idx, 5123, 34963)
    for v in j["bufferViews"][start:]:
        v["byteOffset"] += off0 - len(b)
    schreiben_kompakt(aus, j, b0 + bytes(neu))


def ersetze_positionen(ein, aus, ziel, pos):
    """Nur die Ecken (POSITION) des Teils `ziel` ersetzen (Normalen, UV, Dreiecke bleiben); fuer mantel_ausweichen.py."""
    j, b = lesen(ein)
    a = j["accessors"][teil(j, ziel)["attributes"]["POSITION"]]
    if a["count"] != len(pos):
        raise SystemExit("Eckenzahl passt nicht")
    daten = struct.pack("<%df" % (3 * len(pos)), *[x for p in pos for x in p])
    b0 = b + b"\0" * (-len(b) % 4)
    j["bufferViews"] = list(j["bufferViews"]) + [{"buffer": 0, "byteLength": len(daten), "byteOffset": len(b0), "target": 34962}]
    a["bufferView"] = len(j["bufferViews"]) - 1
    a["byteOffset"] = 0
    a["min"] = [min(p[i] for p in pos) for i in range(3)]
    a["max"] = [max(p[i] for p in pos) for i in range(3)]
    schreiben_kompakt(aus, j, b0 + daten)


def schreiben_kompakt(pfad, j, b):
    """Nur Puffer-Ansichten behalten, die Zugriffe oder Bilder benutzen; Reihenfolge bleibt, Offsets neu."""
    benutzt = sorted({a["bufferView"] for a in j["accessors"] if "bufferView" in a} | {i["bufferView"] for i in j.get("images", []) if "bufferView" in i})
    karte, ansichten, neu = {}, [], bytearray()
    for alt in benutzt:
        v = dict(j["bufferViews"][alt])
        daten = b[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        v["byteOffset"] = len(neu)
        neu.extend(daten + b"\0" * (-len(daten) % 4))
        karte[alt] = len(ansichten)
        ansichten.append(v)
    for a in j["accessors"]:
        if "bufferView" in a:
            a["bufferView"] = karte[a["bufferView"]]
    for i in j.get("images", []):
        if "bufferView" in i:
            i["bufferView"] = karte[i["bufferView"]]
    j["bufferViews"] = ansichten
    schreiben(pfad, j, bytes(neu))


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("ein")
    ap.add_argument("aus", nargs="?")
    ap.add_argument("--quelle", default="coat_r")
    ap.add_argument("--ziel", default="coat_l")
    ap.add_argument("--ebene", type=float, default=0.0, help="Spiegelebene x = ebene (Mittelebene des Jaegers: 0)")
    ap.add_argument("--pruefen", action="store_true", help="nur pruefen: ist Ziel das Spiegelbild der Quelle (eingang = die glb)")
    ap.add_argument("--verschiebe", type=float, default=0.0, help="Gegenprobe: Ziel absichtlich um so viel (m) in x verschieben")
    a = ap.parse_args()
    if a.pruefen and a.verschiebe:
        ap.error("--pruefen und --verschiebe passen nicht zusammen (--verschiebe wirkt nur beim Schreiben)")
    if a.pruefen:
        sys.exit(1 if pruefen(a.ein, a.quelle, a.ziel, a.ebene, 0.0) else 0)
    if not a.aus:
        ap.error("Ausgangsdatei fehlt")
    spiegeln(a.ein, a.aus, a.quelle, a.ziel, a.ebene, a.verschiebe)
    print("gespiegelt:", a.quelle, "->", a.ziel, "Datei", a.aus)
    sys.exit(1 if pruefen(a.aus, a.quelle, a.ziel, a.ebene, 0.0) and not a.verschiebe else 0)
