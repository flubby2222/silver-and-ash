"""Vergleicht zwei GLB-Dateien geometrisch: Binärteil (Ecken, Indizes, UVs) Byte für Byte, JSON ohne Bildnamen.
Aufruf: python tools/models/glb_vergleichen.py a.glb b.glb   (Exit 0 = gleich). Ohne Blender lauffähig.
Nutzen: eine Option in einem Erzeuger ("Vorgabe bleibt gleich") belegen, ohne dass Dateinamen im Kopf stören."""
import json
import struct
import sys


def lies(pfad):
    d = open(pfad, "rb").read()
    laenge = struct.unpack_from("<I", d, 12)[0]
    j = json.loads(d[20:20 + laenge])
    rest = d[20 + laenge:]
    bin_ = rest[8:8 + struct.unpack_from("<I", rest, 0)[0]] if rest else b""
    for k in ("images",):
        for i in j.get(k, []):
            i.pop("name", None)
            i.pop("uri", None)
    return j, bin_


def main():
    (ja, ba), (jb, bb) = lies(sys.argv[1]), lies(sys.argv[2])
    ok_bin, ok_json = ba == bb, ja == jb
    print("Binärteil: %s (%d / %d Byte)" % ("gleich" if ok_bin else "VERSCHIEDEN", len(ba), len(bb)))
    print("JSON ohne Bildnamen: %s" % ("gleich" if ok_json else "VERSCHIEDEN"))
    if not ok_json:
        for k in sorted(set(ja) | set(jb)):
            if ja.get(k) != jb.get(k):
                print("  Abschnitt verschieden:", k)
    sys.exit(0 if ok_bin and ok_json else 1)


main()
