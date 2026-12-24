"""Gemeinsames fuer die Todesprobe #1264 (Armbrust-Skelett, Gruftwaechter).

Lauf mit dem Python von Blender (braucht numpy). Koordinaten wie im Spiel: y oben, die Figur blickt nach +z,
der Spieler steht also bei +z. -x ist die rechte Seite der Figur.

Tabellendatei (.tod), alles little-endian:
  "TOD1", int Koerper, int Ticks, Koerper x 3 float Ruheursprung,
  int Teile, je Teil: int Namenslaenge, Name, int Ecken, Ecken x byte Koerpernummer,
  Ticks x Koerper x 7 float (Ursprung x y z, Quaternion x y z w).
Ecke im Figurenraum = R(q) * (Ecke_Datei - Ruheursprung) + Ursprung.
"""
import json
import struct

import numpy as np


def lade_glb(pfad):
    """Liste (Name, Drehpunkt, Ecken im Figurenraum, Indizes) je Knoten mit Netz, Reihenfolge wie in der Datei."""
    daten = open(pfad, "rb").read()
    jl = struct.unpack("<I", daten[12:16])[0]
    j = json.loads(daten[20:20 + jl])
    puffer = daten[20 + jl + 8:]

    def zugriff(i):
        a = j["accessors"][i]
        bv = j["bufferViews"][a["bufferView"]]
        start = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        typ = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}[a["componentType"]]
        breite = bv.get("byteStride", n * np.dtype(typ).itemsize)
        werte = [np.frombuffer(puffer, typ, n, start + k * breite) for k in range(a["count"])]
        return np.array(werte)

    teile = []
    for knoten in j["nodes"]:
        if "mesh" not in knoten:
            continue
        p = j["meshes"][knoten["mesh"]]["primitives"][0]
        t = np.array(knoten.get("translation", [0, 0, 0]), float)
        ecken = zugriff(p["attributes"]["POSITION"]).astype(float) + t
        indizes = zugriff(p["indices"]).astype(int).reshape(-1)
        teile.append((knoten["name"], t, ecken, indizes))
    return teile


def inseln(ecken, indizes):
    """Zusammenhaengende Stuecke eines Netzes (nach Lage verschweisst): Liste von Dreiecksnummern, sortiert wie glb.py."""
    schluessel = {}
    w = [schluessel.setdefault(tuple(np.round(p / 1e-4).astype(int)), len(schluessel)) for p in ecken]
    vater = list(range(len(schluessel)))

    def wurzel(a):
        while vater[a] != a:
            vater[a] = vater[vater[a]]
            a = vater[a]
        return a

    for t in range(0, len(indizes), 3):
        a, b, c = (w[i] for i in indizes[t:t + 3])
        vater[wurzel(a)] = wurzel(b)
        vater[wurzel(c)] = wurzel(b)
    gruppen = {}
    for t in range(0, len(indizes), 3):
        gruppen.setdefault(wurzel(w[indizes[t]]), []).append(t // 3)

    def ordnung(tris):
        p = ecken[[indizes[3 * t + k] for t in tris for k in range(3)]]
        return (-p[:, 1].max(), p[:, 0].min())

    return sorted(gruppen.values(), key=ordnung)


# ---------------------------------------------------------------- Drehungen
def q_mal(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return np.array([aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw,
                     aw * bw - ax * bx - ay * by - az * bz])


def q_inv(q):
    return np.array([-q[0], -q[1], -q[2], q[3]])


def q_norm(q):
    return q / np.linalg.norm(q)


def q_achse(achse, grad):
    a = np.array(achse, float)
    a /= np.linalg.norm(a)
    w = np.radians(grad) / 2
    return np.array([*(a * np.sin(w)), np.cos(w)])


def q_x(grad):
    return q_achse((1, 0, 0), grad)


def q_y(grad):
    return q_achse((0, 1, 0), grad)


def q_z(grad):
    return q_achse((0, 0, 1), grad)


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def q_aus_matrix(m):
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = np.array([(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4])
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
        q = np.zeros(4)
        q[i] = s / 4
        q[j] = (m[j, i] + m[i, j]) / s
        q[k] = (m[k, i] + m[i, k]) / s
        q[3] = (m[k, j] - m[j, k]) / s
    return q_norm(q)


def q_zwischen(von, nach):
    """Kuerzeste Drehung, die die Richtung von auf nach legt."""
    a = von / np.linalg.norm(von)
    b = nach / np.linalg.norm(nach)
    d = float(np.dot(a, b))
    if d < -0.9999:
        h = np.cross(a, (1, 0, 0))
        if np.linalg.norm(h) < 1e-6:
            h = np.cross(a, (0, 0, 1))
        return q_achse(h, 180)
    c = np.cross(a, b)
    return q_norm(np.array([*c, 1 + d]))


def slerp(a, b, t):
    d = float(np.dot(a, b))
    if d < 0:
        b, d = -b, -d
    if d > 0.9995:
        return q_norm(a + (b - a) * t)
    w = np.arccos(d)
    return (np.sin((1 - t) * w) * a + np.sin(t * w) * b) / np.sin(w)


# ---------------------------------------------------------------- Tabelle
def schreibe(pfad, urspruenge, teile, bilder):
    """teile: Liste (Name, Koerpernummer je Ecke); bilder: Array Ticks x Koerper x 7."""
    with open(pfad, "wb") as f:
        f.write(b"TOD1")
        f.write(struct.pack("<ii", len(urspruenge), len(bilder)))
        f.write(np.asarray(urspruenge, np.float32).tobytes())
        f.write(struct.pack("<i", len(teile)))
        for name, nummern in teile:
            roh = name.encode()
            f.write(struct.pack("<i", len(roh)) + roh + struct.pack("<i", len(nummern)))
            f.write(bytes(int(n) for n in nummern))
        f.write(np.asarray(bilder, np.float32).tobytes())


def lies(pfad):
    d = open(pfad, "rb").read()
    assert d[:4] == b"TOD1"
    nk, nt = struct.unpack_from("<ii", d, 4)
    o = 12
    urspruenge = np.frombuffer(d, np.float32, nk * 3, o).reshape(nk, 3).astype(float)
    o += nk * 12
    (nteile,) = struct.unpack_from("<i", d, o)
    o += 4
    teile = []
    for _ in range(nteile):
        (ln,) = struct.unpack_from("<i", d, o)
        o += 4
        name = d[o:o + ln].decode()
        o += ln
        (ne,) = struct.unpack_from("<i", d, o)
        o += 4
        teile.append((name, np.frombuffer(d, np.uint8, ne, o).astype(int)))
        o += ne
    bilder = np.frombuffer(d, np.float32, nt * nk * 7, o).reshape(nt, nk, 7).astype(float)
    return urspruenge, teile, bilder
