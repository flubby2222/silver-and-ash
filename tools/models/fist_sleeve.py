"""Der gerade Aermel zur Faust (fist_sleeve.glb, Issues #1103 und #1541).

Richtet den Aermel aus club_hand.glb gerade: Netz, Texturkoordinaten und Textur bleiben, nur die Biegung hinter der Stulpe
(66 Grad) verschwindet. Jeder Ring wird starr auf die Stulpenachse (Datei -z) gestellt. Die Biegung macht im Spiel die
Haltung: am Handgelenk und am Ende der Stulpe (FistGrip in SilverAndAsh.Core).

Aufruf (Blenders Python, wegen numpy; aus dem Repository-Wurzelverzeichnis):
    "D:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -X utf8 -I tools/models/fist_sleeve.py [<club_hand.glb> <aus.glb>]
Danach: python tools/models/checksums.py.
"""
import json
import os
import struct
import sys

import numpy as np


def drehe(a, b):
    """Kürzeste Drehung von a nach b, Spaltenform."""
    v, c = np.cross(a, b), a @ b
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


MODELLE = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "assets", "models")
ein, aus = sys.argv[1:3] if len(sys.argv) > 2 else (os.path.join(MODELLE, "club_hand.glb"), os.path.join(MODELLE, "fist_sleeve.glb"))
b = open(ein, "rb").read()
n = struct.unpack("<I", b[12:16])[0]
j, d = json.loads(b[20:20 + n]), bytearray(b[28 + n:])


def feld(i):
    a = j["accessors"][i]
    o = j["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
    c = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
    return np.frombuffer(d, {5126: "f4", 5123: "u2", 5125: "u4"}[a["componentType"]], a["count"] * c, o).reshape(-1, c).copy(), o


def setze(i, w, grenzen=False):
    _, o = feld(i)
    d[o:o + w.size * 4] = w.astype("<f4").tobytes()
    if grenzen:
        j["accessors"][i]["min"], j["accessors"][i]["max"] = w.min(0).tolist(), w.max(0).tolist()


knoten = {k["name"]: k for k in j["nodes"]}
teil = {k: j["meshes"][v["mesh"]]["primitives"][0] for k, v in knoten.items()}
MINUS_Z = np.array([0.0, 0.0, -1.0])

# Stulpe: Ringe über die Nachbarschaft, von der Mitte der Mündung aus.
A = teil["arm_cuff"]["attributes"]
P, _ = feld(A["POSITION"])
P = P.astype(float)
N, _ = feld(A["NORMAL"])
I = feld(teil["arm_cuff"]["indices"])[0].reshape(-1, 3).astype(int)
ecken, idx = np.unique(P.round(5), axis=0, return_inverse=True)
idx = idx.ravel()
T = idx[I]
ring = np.full(len(ecken), -1)
ring[np.argmax(ecken[:, 2])] = 0
r = 0
while (ring < 0).any():
    neu = [q for t in T if (ring[t] == r).any() for q in t if ring[q] < 0]
    assert neu, "Stulpe ist nicht zusammenhängend"
    r += 1
    ring[neu] = r
# Die Enden schließen den Schlauch; Achse je Ring = Normale seiner Ebene.
mitten, achsen = [], []
for q in range(r + 1):
    e = ecken[ring == q]
    m = e.mean(0)
    if len(e) > 2:
        a = np.linalg.svd(e - m)[2][2]
        a *= np.sign(a @ (achsen[-1] if achsen and achsen[-1] is not None else MINUS_Z))
    else:
        a = None
    mitten.append(m)
    achsen.append(a)
achsen[0] = achsen[1]
achsen[-1] = achsen[-2] if achsen[-1] is None else achsen[-1]
print("Ringe der Stulpe (Zahl, Mitte, Achse, mittlerer Radius):")
s, zneu, R = mitten[0][2], [], np.eye(3)
P2, N2 = P.copy(), N.astype(float)
for q in range(r + 1):
    if q:
        w = mitten[q] - mitten[q - 1]
        s -= np.sign(w @ achsen[q]) * np.linalg.norm(w) * (q < r)      # der Deckel hinten liegt flach im Schlauch
    zneu.append(s)
    R = drehe(achsen[q], MINUS_Z)
    wahl = ring[idx] == q
    P2[wahl] = (P[wahl] - mitten[q]) @ R.T + [0, 0, s]
    N2[wahl] = N[wahl] @ R.T
    e = ecken[ring == q]
    print(" ", len(e), mitten[q].round(3), achsen[q].round(2), np.linalg.norm(e - mitten[q], axis=1).mean().round(3), "-> z", round(s, 3))
setze(A["POSITION"], P2, True)
setze(A["NORMAL"], N2)

# Unterarm: ein gerades Rohr, also nur starr auf die Achse drehen; Drehpunkt auf die Achse.
A = teil["arm_forearm"]["attributes"]
P, _ = feld(A["POSITION"])
N, _ = feld(A["NORMAL"])
P = P.astype(float)
e = np.unique(P.round(5), axis=0)
fern = e[e @ e[np.argmax(np.linalg.norm(e, axis=1))] > 0.5 * (e ** 2).sum(1).max()].mean(0)      # der ganze letzte Ring
R = drehe(fern / np.linalg.norm(fern), MINUS_Z)
# Kugelgelenk: Der Schlauch der Stulpe endet genau am Drehpunkt, der Unterarm steckt mit einer Rundung darin, die beim
# Biegen innen bleibt. Sonst stechen sich beide Rohre gegenseitig durch (Zacken im Stoff).
Q = P @ R.T
vorn = Q[:, 2] > 0.001
Q[vorn & (np.hypot(Q[:, 0], Q[:, 1]) > 0.001)] *= [0.875, 0.875, 1]
Q[vorn, 2] = np.minimum(Q[vorn, 2], 0.034)
setze(A["POSITION"], Q, True)
setze(A["NORMAL"], N @ R.T)
alt = np.array(knoten["arm_forearm"]["translation"])
tief = zneu[-1]
knoten["arm_forearm"]["translation"] = [0.0, 0.0, float(tief)]
print("Unterarm: Achse alt", (fern / np.linalg.norm(fern)).round(3), "Drehpunkt", alt.round(3), "->", round(float(tief), 3))

js = json.dumps(j, separators=(",", ":")).encode()
js += b" " * (-len(js) % 4)
with open(aus, "wb") as f:
    f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(d)))
    f.write(struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(d), 0x004E4942) + d)
