"""Setzt die angenommene Faust (#1064, 528 Dreiecke) unveraendert an die neue Axt (Issue #1448, nicht fuer main).

Die Faust-Datei (hunters_axe_fist.glb des Zweigs probe/axt-faust-ingame-1064) enthaelt die heutige Axt, um 30 Grad um ihre
Stielachse gedreht, und die Hand. Hier wird nur die Axt getauscht: Ecken, Normalen und Farben der Hand bleiben gleich, ihre
Farbfelder wandern in das freie Feld "handfarben" der neuen Textur.

Aufruf: blender --background --python-exit-code 1 --python faust.py -- <faust_alt.glb> <axt_neu.glb> <aus.glb>
Gibt die Messung aus: groesste Abweichung der Handecken und kleinster Abstand Hand - Griff, alt gegen neu.
"""
import json
import os
import struct
import sys
import tempfile

import bpy
import numpy as np

TEX = 128
FELD = (0, 117)                    # linke untere Ecke von "handfarben" (Pixel, y von unten)
QUELLE = (66, 80, 60, 11)           # Farbstreifen der Hand in der alten Textur (x, y von unten, Breite, Hoehe)
DREHUNG = np.radians(-30.0)        # so sitzt die Axt in der angenommenen Faust


def lesen(pfad):
    b = open(pfad, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j, d = json.loads(b[20:20 + n]), b[28 + n:]

    def feld(i):
        a = j["accessors"][i]
        o = j["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
        c = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        return np.frombuffer(d, {5126: "f4", 5123: "u2", 5125: "u4"}[a["componentType"]], a["count"] * c, o).reshape(-1, c)

    pr = j["meshes"][0]["primitives"][0]
    v = j["bufferViews"][j["images"][0]["bufferView"]]
    png = d[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
    A = pr["attributes"]
    I = feld(pr["indices"]).ravel().astype(int)
    return j, feld(A["POSITION"])[I], feld(A["NORMAL"])[I], feld(A["TEXCOORD_0"])[I], bild(png)


def bild(png):
    f = tempfile.NamedTemporaryFile(suffix=".png", delete=False)
    f.write(png)
    f.close()
    im = bpy.data.images.load(f.name)
    im.colorspace_settings.name = "Non-Color"
    px = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], 4)     # y von unten
    os.unlink(f.name)
    return px


def handteile(P, UV):
    """Zusammenhaengende Teile, deren Farben nur in den Farbfeldern der Hand liegen."""
    ids = {}
    k = np.array([ids.setdefault(tuple(p), len(ids)) for p in P.round(6)]).reshape(-1, 3)
    vater = list(range(len(ids)))

    def wurzel(i):
        while vater[i] != i:
            i = vater[i]
        return i
    for t in k:
        for q in t[1:]:
            vater[wurzel(q)] = wurzel(t[0])
    c = np.array([wurzel(t[0]) for t in k])
    u = UV.reshape(-1, 3, 2)
    maske = np.zeros(len(k), bool)
    for w in np.unique(c):
        m = c == w
        q = u[m].reshape(-1, 2)
        maske |= m & (q[:, 1].min() > 0.30 and q[:, 1].max() < 0.36 and q[:, 0].min() > 0.5)
    return maske


def abstand_griff(H, A):
    """Kleinster Abstand der Handecken zum Mantel (Dreiecke) der Axt im Bereich der Hand, in mm der Datei."""
    T = A.reshape(-1, 3, 3)
    T = T[(T[:, :, 2].max(1) > H[:, 2].min() - .02) & (T[:, :, 2].min(1) < H[:, 2].max() + .02)]
    return np.array([np.linalg.norm(naechster(h, T) - h, axis=1).min() for h in np.unique(H.round(6), axis=0)]) * 1000


def naechster(p, T):
    a, b, c = T[:, 0], T[:, 1], T[:, 2]
    n = np.cross(b - a, c - a)
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    q = p - ((p - a) * n).sum(1, keepdims=True) * n
    innen = np.ones(len(T), bool)
    best, dist = q.copy(), np.full(len(T), np.inf)
    for s, e in ((a, b), (b, c), (c, a)):
        innen &= (np.cross(e - s, q - s) * n).sum(1) >= -1e-12
        t = np.clip(((p - s) * (e - s)).sum(1) / np.maximum(((e - s) ** 2).sum(1), 1e-16), 0, 1)[:, None]
        r = s + t * (e - s)
        d = np.linalg.norm(r - p, axis=1)
        w = d < dist
        best[w], dist[w] = r[w], d[w]
    best[innen] = q[innen]
    return best


def main():
    alt, neu, aus = sys.argv[sys.argv.index("--") + 1:]
    _, P0, N0, U0, B0 = lesen(alt)
    j, P1, N1, U1, B1 = lesen(neu)
    hand = np.repeat(handteile(P0, U0), 3)
    H, HN, HU = P0[hand], N0[hand], U0[hand]
    c, s = np.cos(DREHUNG), np.sin(DREHUNG)
    R = np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]])
    A, AN = P1 @ R, N1 @ R
    # Farbstreifen als Block umziehen: die Dreiecke der Hand spannen sich ueber mehrere Felder (Verlauf)
    x0, y0, b, h = QUELLE
    B1[FELD[1]:FELD[1] + h, FELD[0]:FELD[0] + b] = B0[y0:y0 + h, x0:x0 + b]
    HU2 = HU + np.array([(FELD[0] - x0) / TEX, (y0 - FELD[1]) / TEX])
    assert HU2[:, 0].min() * TEX >= FELD[0] and HU2[:, 0].max() * TEX <= FELD[0] + b
    farben = np.unique(B1[FELD[1]:FELD[1] + h, FELD[0]:FELD[0] + b, :3].reshape(-1, 3), axis=0)
    im = bpy.data.images.new("axt_faust", TEX, TEX, alpha=False)
    im.colorspace_settings.name = "Non-Color"
    im.pixels = B1.ravel()
    im.filepath_raw, im.file_format = aus[:-4] + ".png", "PNG"
    im.save()
    schreiben(aus, j, np.vstack([A, H]), np.vstack([AN, HN]), np.vstack([U1, HU2]), open(aus[:-4] + ".png", "rb").read())
    _, PZ, NZ, _, _ = lesen(aus)
    d0, d1 = abstand_griff(H, P0[~hand]), abstand_griff(H, A)
    print(f"FAUST {os.path.basename(aus)}: {len(PZ) // 3} Dreiecke (Hand {len(H) // 3}), {len(farben)} Handfarben, "
          f"Handecken max. Abweichung {np.abs(PZ[-len(H):] - H).max() * 1000:.4f} mm, Normalen {np.abs(NZ[-len(H):] - HN).max():.4f}")
    griff = d0 < 12                                                     # Ecken, die am Stiel liegen (Finger, Daumen, Handteller)
    u = np.abs(d0 - d1)                                                 # je Ecke, nicht sortiert
    print(f"  Abstand Handecke - Axt (mm der Datei), je Ecke: am Stiel {griff.sum()} von {len(d0)} Ecken, alt min {d0.min():.2f}, "
          f"neu min {d1.min():.2f}, groesster Unterschied am Stiel {u[griff].max():.2f}, uebrige {u[~griff].max():.2f}")


def schreiben(pfad, vorlage, P, N, U, png):
    voll = np.hstack([P, N, U]).astype("<f4")
    ecken, idx = np.unique(voll, axis=0, return_inverse=True)
    idx = idx.ravel().astype("<u2")
    teile = [ecken[:, :3].tobytes(), ecken[:, 3:6].tobytes(), ecken[:, 6:].tobytes(), idx.tobytes(), png]
    b, views = b"", []
    for t in teile:
        b += b"\0" * (-len(b) % 4)
        views.append({"buffer": 0, "byteOffset": len(b), "byteLength": len(t)})
        b += t
    b += b"\0" * (-len(b) % 4)
    n = len(ecken)
    j = {"asset": {"version": "2.0", "generator": "faust.py"}, "scene": 0, "scenes": [{"nodes": [0]}],
         "nodes": [{"mesh": 0, "name": "axe"}],
         "materials": [dict(vorlage["materials"][0], name="axt_faust")],
         "meshes": [{"name": "axt_faust", "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2},
                                                           "indices": 3, "material": 0}]}],
         "textures": vorlage["textures"], "samplers": vorlage.get("samplers", []),
         "images": [{"bufferView": 4, "mimeType": "image/png", "name": "axt_faust"}],
         "accessors": [
             {"bufferView": 0, "componentType": 5126, "count": n, "type": "VEC3",
              "min": ecken[:, :3].min(0).tolist(), "max": ecken[:, :3].max(0).tolist()},
             {"bufferView": 1, "componentType": 5126, "count": n, "type": "VEC3"},
             {"bufferView": 2, "componentType": 5126, "count": n, "type": "VEC2"},
             {"bufferView": 3, "componentType": 5123, "count": len(idx), "type": "SCALAR"}],
         "bufferViews": views, "buffers": [{"byteLength": len(b)}]}
    js = json.dumps(j, separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    with open(pfad, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(b)))
        f.write(struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(b), 0x004E4942) + b)


if __name__ == "__main__":
    main()
