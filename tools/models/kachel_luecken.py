"""Lueckentest fuer Wandkacheln ohne Build: Strahlen von vorn durch das Loch der Kachel.

Aufruf:
  python tools/models/kachel_luecken.py <modul.glb> [<modul.glb> ...] --unten 3.0 --oben 5.5

Mehrere Dateien sind die gestapelten Module einer Kachel; --unten/--oben sind die Kanten des Lochs (WallTile.cs).
Rechnet wie WallTileTests.The_models_close_the_hole_of_their_piece_seen_from_any_place_in_front: Trifft ein Strahl
nichts oder zuerst eine Rueckseite, ist das eine Luecke - auch wenn zwei Flaechen sich nur durchdringen. Nur
Standardbibliothek. Ende mit Code 1, wenn es Luecken gibt.
"""
import argparse
import json
import struct
import sys

def sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def kreuz(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def punkt(a, b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]

def lies(pfad):
    b = open(pfad, "rb").read()
    n = struct.unpack_from("<I", b, 12)[0]
    j = json.loads(b[20:20 + n])
    daten = b[20 + n + 8:]
    def acc(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        fmt = {5126: "f", 5123: "H", 5125: "I", 5121: "B"}[a["componentType"]]
        k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        werte = struct.unpack_from("<%d%s" % (a["count"] * k, fmt), daten, o)
        return [werte[i:i + k] for i in range(0, len(werte), k)]
    tris = []
    for m in j["meshes"]:
        for p in m["primitives"]:
            pos = acc(p["attributes"]["POSITION"])
            idx = [i[0] for i in acc(p["indices"])]
            tris += [(pos[idx[i]], pos[idx[i+1]], pos[idx[i+2]]) for i in range(0, len(idx), 3)]
    return tris

def treffer(eye, d, a, b, c):
    ab, ac = sub(b, a), sub(c, a)
    p = kreuz(d, ac)
    det = punkt(ab, p)
    if abs(det) < 1e-9: return None
    s = sub(eye, a)
    u = punkt(s, p) / det
    if u < -1e-5 or u > 1 + 1e-5: return None
    q = kreuz(s, ab)
    v = punkt(d, q) / det
    if v < -1e-5 or u + v > 1 + 1e-5: return None
    t = punkt(ac, q) / det
    return t if t > 0 else None

def main():
    ap = argparse.ArgumentParser(description="Lueckentest fuer Wandkacheln ohne Build.")
    ap.add_argument("glb", nargs="+")
    ap.add_argument("--unten", type=float, required=True)
    ap.add_argument("--oben", type=float, required=True)
    arg = ap.parse_args()
    dreiecke = [t for pfad in arg.glb for t in lies(pfad)]
    offen = []
    for auge in ((0.013, 1.6, 2.0), (-0.71, 0.53, 2.0), (0.69, 2.9, 2.0), (0.021, 1.6, 9.0)):
        x = -0.97
        while x < 0.98:
            y = arg.unten + 0.031
            while y < arg.oben - 0.01:
                d = sub((x, y, 0.0), auge)
                laenge = punkt(d, d) ** 0.5
                d = (d[0] / laenge, d[1] / laenge, d[2] / laenge)
                bestes = None
                for i, (a, b, c) in enumerate(dreiecke):
                    t = treffer(auge, d, a, b, c)
                    if t is not None and (bestes is None or t < bestes[0]):
                        bestes = (t, i, punkt(kreuz(sub(b, a), sub(c, a)), d) < 0)
                if bestes is None:
                    offen.append((auge, x, y, None))
                elif not bestes[2]:
                    offen.append((auge, x, y, bestes[1]))
                y += 1 / 12
            x += 1 / 12
    for auge, x, y, i in offen[:12]:
        ecken = None if i is None else [[round(k, 3) for k in ecke] for ecke in dreiecke[i]]
        print("Auge", auge, "Punkt", (round(x, 3), round(y, 3)), "nichts getroffen" if i is None else ("Rueckseite", i, ecken))
    print(len(offen), "Fehlstrahlen,", len(dreiecke), "Dreiecke")
    return 1 if offen else 0


if __name__ == "__main__":
    sys.exit(main())
