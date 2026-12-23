"""Bild wie im Spiel, ohne das Spiel zu starten (Probestueck #1089; unveraendert uebernommen aus
chore/taumeln-probe-1089 bis auf den Projektpfad): kleiner Software-Rasterer mit der Rechnung aus
assets/shaders/level.fs (Vertexhelligkeit nach SmoothShading, Laterne, Nebel, 15-Bit mit Bayer-Muster, naechster Texel).

Nur numpy (Blender bringt es mit), nichts zu installieren. Koordinaten wie glTF: x seitlich, y oben, z vorn.
"""
import json
import os
import struct
import zlib

import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", ".."))
B, H = 854, 480
VFOV = 70.0
# LookSettings.cs
NEBEL = np.array([16, 11, 20], np.float32) / 255.0
NEBEL_AB, NEBEL_BIS, LATERNE_MIN = 3.25, 18.2, 0.35
HELL = {"+x": 1.0, "-x": 0.62, "+y": 0.9, "-y": 0.55, "+z": 0.82, "-z": 0.72}
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5], np.float32).reshape(4, 4)
_yy, _xx = np.mgrid[0:H, 0:B]
SCHWELLE = (BAYER[(H - 1 - _yy) % 4, _xx % 4] + 0.5) / 16.0


# ---------------------------------------------------------------------------------------------- Dateien
def png_lesen(daten):
    """8-Bit-PNG (RGB, RGBA oder Palette) als (h, w, 3) float32 0..1."""
    pos, idat, palette = 8, b"", None
    while pos < len(daten):
        n = struct.unpack(">I", daten[pos:pos + 4])[0]
        art, inhalt = daten[pos + 4:pos + 8], daten[pos + 8:pos + 8 + n]
        if art == b"IHDR":
            w, h, tiefe, farbe = struct.unpack(">IIBB", inhalt[:10])
        elif art == b"PLTE":
            palette = np.frombuffer(inhalt, np.uint8).reshape(-1, 3)
        elif art == b"IDAT":
            idat += inhalt
        pos += 12 + n
    assert tiefe == 8, "nur 8 Bit"
    k = {2: 3, 6: 4, 3: 1, 0: 1}[farbe]
    roh = zlib.decompress(idat)
    zeile = w * k
    out = np.zeros((h, zeile), np.uint8)
    vor = bytearray(zeile)
    for y in range(h):
        f = roh[y * (zeile + 1)]
        z = bytearray(roh[y * (zeile + 1) + 1:(y + 1) * (zeile + 1)])
        for i in range(zeile):
            a = z[i - k] if i >= k else 0
            b = vor[i]
            c = vor[i - k] if i >= k else 0
            if f == 1:
                z[i] = (z[i] + a) & 255
            elif f == 2:
                z[i] = (z[i] + b) & 255
            elif f == 3:
                z[i] = (z[i] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                z[i] = (z[i] + (a if pa <= pb and pa <= pc else (b if pb <= pc else c))) & 255
        out[y] = np.frombuffer(bytes(z), np.uint8)
        vor = z
    if farbe == 3:
        rgb = palette[out]
    elif farbe == 0:
        rgb = np.repeat(out[:, :, None], 3, axis=2)
    else:
        rgb = out.reshape(h, w, k)[:, :, :3]
    return rgb.astype(np.float32) / 255.0


def png_schreiben(pfad, bild):
    h, w, _ = bild.shape
    roh = b"".join(b"\x00" + bild[y].tobytes() for y in range(h))

    def stueck(art, inhalt):
        return struct.pack(">I", len(inhalt)) + art + inhalt + struct.pack(">I", zlib.crc32(art + inhalt))

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + stueck(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + stueck(b"IDAT", zlib.compress(roh, 9)) + stueck(b"IEND", b""))


def glb_lesen(pfad):
    """Teile eines Modells: name -> (pivot, ecken, normalen, uv, dreiecke); dazu die Textur."""
    b = open(pfad, "rb").read()
    n = struct.unpack_from("<I", b, 12)[0]
    j = json.loads(b[20:20 + n])
    rest = b[20 + n + 8:]

    def feld(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        art = {5126: np.float32, 5123: np.uint16, 5125: np.uint32, 5121: np.uint8}[a["componentType"]]
        k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        assert v.get("byteStride", k * np.dtype(art).itemsize) == k * np.dtype(art).itemsize
        return np.frombuffer(rest, art, a["count"] * k, start).reshape(a["count"], k)

    teile = {}
    for knoten in j["nodes"]:
        if "mesh" not in knoten:
            continue
        p = j["meshes"][knoten["mesh"]]["primitives"][0]
        teile[knoten["name"]] = (
            np.array(knoten.get("translation", [0, 0, 0]), float),
            feld(p["attributes"]["POSITION"]).astype(float),
            feld(p["attributes"]["NORMAL"]).astype(float),
            feld(p["attributes"]["TEXCOORD_0"]).astype(float),
            feld(p["indices"]).astype(int).reshape(-1, 3))
    v = j["bufferViews"][j["images"][0]["bufferView"]]
    tex = png_lesen(rest[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
    return teile, tex


def textur(name):
    return png_lesen(open(os.path.join(ROOT, "assets", "textures", name), "rb").read())


# ---------------------------------------------------------------------------------------------- Zeichnen
def helligkeit(normalen):
    n = normalen / np.maximum(np.linalg.norm(normalen, axis=1, keepdims=True), 1e-9)
    q = n * n
    return (q[:, 0] * np.where(n[:, 0] > 0, HELL["+x"], HELL["-x"])
            + q[:, 1] * np.where(n[:, 1] > 0, HELL["+y"], HELL["-y"])
            + q[:, 2] * np.where(n[:, 2] > 0, HELL["+z"], HELL["-z"]))


class Kamera:
    def __init__(self, auge, ziel, vfov=VFOV):
        self.auge = np.array(auge, float)
        f = np.array(ziel, float) - self.auge
        f /= np.linalg.norm(f)
        r = np.cross(f, [0.0, 1.0, 0.0])
        r /= np.linalg.norm(r)
        self.basis = np.stack([r, np.cross(r, f), f])
        self.t = np.tan(np.radians(vfov) / 2)

    def punkt(self, p):
        v = self.basis @ (np.array(p, float) - self.auge)
        return ((v[0] / (v[2] * self.t * B / H) + 1) * B / 2, (1 - v[1] / (v[2] * self.t)) * H / 2)


class Puffer:
    """Tiefe und, je Pixel, Farbe der Flaeche (vor Licht), Helligkeit, Abstand, Leuchten."""

    def __init__(self):
        self.iz = np.zeros((H, B), np.float32)
        self.farbe = np.zeros((H, B, 3), np.float32)
        self.hell = np.zeros((H, B), np.float32)
        self.abstand = np.full((H, B), 100.0, np.float32)
        self.glut = np.zeros((H, B), np.float32)

    def kopie(self):
        p = Puffer.__new__(Puffer)
        for k, v in self.__dict__.items():
            setattr(p, k, v.copy())
        return p

    def dreiecke(self, kam, ecken, hell, uv, tri, tex=None, farbe=None, blitz=None, glut=0.0):
        """ecken in Weltkoordinaten; hell je Ecke; tex (h, w, 3) oder einfarbig farbe; blitz = (farbe, anteil)."""
        v = (ecken - kam.auge) @ kam.basis.T
        attr = np.concatenate([v, ecken, uv, hell[:, None]], axis=1)    # 0..2 Kamera, 3..5 Welt, 6..7 uv, 8 hell
        for d in tri:
            poly = list(attr[d])
            if min(a[2] for a in poly) < 0.05:                          # an der Nahebene abschneiden
                neu = []
                for i in range(len(poly)):
                    a, b = poly[i], poly[(i + 1) % len(poly)]
                    if a[2] >= 0.05:
                        neu.append(a)
                    if (a[2] >= 0.05) != (b[2] >= 0.05):
                        neu.append(a + (b - a) * (0.05 - a[2]) / (b[2] - a[2]))
                poly = neu
            for i in range(1, len(poly) - 1):
                self._eins(kam, np.stack([poly[0], poly[i], poly[i + 1]]), tex, farbe, blitz, glut)

    def _eins(self, kam, a, tex, farbe, blitz, glut):
        z = a[:, 2]
        x = (a[:, 0] / (z * kam.t * B / H) + 1) * B / 2
        y = (1 - a[:, 1] / (z * kam.t)) * H / 2
        x0, x1 = max(int(np.floor(x.min() - 0.5)), 0), min(int(np.ceil(x.max())), B - 1)
        y0, y1 = max(int(np.floor(y.min() - 0.5)), 0), min(int(np.ceil(y.max())), H - 1)
        if x0 > x1 or y0 > y1:
            return
        flaeche = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(flaeche) < 1e-9:
            return
        px = np.arange(x0, x1 + 1) + 0.5
        py = (np.arange(y0, y1 + 1) + 0.5)[:, None]
        w1 = ((px - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (py - y[0])) / flaeche
        w2 = ((x[1] - x[0]) * (py - y[0]) - (px - x[0]) * (y[1] - y[0])) / flaeche
        w0 = 1 - w1 - w2
        innen = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not innen.any():
            return
        iz = w0 / z[0] + w1 / z[1] + w2 / z[2]
        sicht = innen & (iz > self.iz[y0:y1 + 1, x0:x1 + 1])
        if not sicht.any():
            return
        jj, ii = np.nonzero(sicht)
        g = np.stack([w0[jj, ii] / z[0], w1[jj, ii] / z[1], w2[jj, ii] / z[2]], axis=1) / iz[jj, ii][:, None]
        wert = g @ a
        jj, ii = jj + y0, ii + x0
        self.iz[jj, ii] = iz[jj - y0, ii - x0]
        if tex is None:
            f = np.broadcast_to(np.asarray(farbe, np.float32) / 255.0, (len(jj), 3))
        else:
            th, tw = tex.shape[:2]
            f = tex[(np.floor(wert[:, 7] * th).astype(int)) % th, (np.floor(wert[:, 6] * tw).astype(int)) % tw]
        if blitz is not None and blitz[1] > 0:
            f = f * (1 - blitz[1]) + np.asarray(blitz[0], np.float32) / 255.0 * blitz[1]
        self.farbe[jj, ii] = f
        self.hell[jj, ii] = wert[:, 8]
        self.abstand[jj, ii] = np.linalg.norm(wert[:, 3:6] - kam.auge, axis=1)
        self.glut[jj, ii] = glut

    def bild(self):
        d = self.abstand
        laterne = np.maximum(1 - (1 - LATERNE_MIN) * np.clip(d / NEBEL_BIS, 0, 1), self.glut)
        s = np.clip((d - NEBEL_AB) / (NEBEL_BIS - NEBEL_AB), 0, 1)
        nebel = (s * s * (3 - 2 * s))[:, :, None]
        c = self.farbe * (self.hell * laterne)[:, :, None]
        c = c * (1 - nebel) + NEBEL * nebel
        c = np.clip(np.floor(np.clip(c, 0, 1) * 31 + SCHWELLE[:, :, None]), 0, 31) / 31
        return (c * 255 + 0.5).astype(np.uint8)


def gang(kam, breite=8.0, hoehe=3.2, von=-4, bis=20):
    """Ein Gang mit den Steinen des Spiels, einmal je Kamera gezeichnet."""
    boden = [textur(n) for n in ("catacomb_floor.png", "catacomb_floor_b.png", "catacomb_floor_c.png", "catacomb_floor_d.png")]
    wand = [textur(n) for n in ("catacomb_wall.png", "catacomb_wall_b.png")]
    decke = textur("catacomb_ceiling.png")
    p = Puffer()
    uv = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], float)
    tri = np.array([[0, 1, 2], [0, 2, 3]])

    def quad(ecken, normal, tex):
        e = np.array(ecken, float)
        p.dreiecke(kam, e, helligkeit(np.tile(np.array(normal, float), (4, 1))), uv, tri, tex=tex)

    h = breite / 2
    for z in range(von, bis):
        for i in range(int(breite)):
            x = -h + i
            quad([(x, 0, z), (x + 1, 0, z), (x + 1, 0, z + 1), (x, 0, z + 1)], (0, 1, 0), boden[(i * 7 + z * 3) % 4])
            quad([(x, hoehe, z), (x + 1, hoehe, z), (x + 1, hoehe, z + 1), (x, hoehe, z + 1)], (0, -1, 0), decke)
        for k in range(int(np.ceil(hoehe))):
            oben, unten = min(k + 1, hoehe), k
            for seite in (-1, 1):
                x = seite * h
                quad([(x, oben, z), (x, oben, z + 1), (x, unten, z + 1), (x, unten, z)], (-seite, 0, 0), wand[(z + k) % 2])
    return p


# ---------------------------------------------------------------------------------------------- Schrift
_Z = {
    "A": "01110 10001 10001 11111 10001 10001 10001", "B": "11110 10001 11110 10001 10001 10001 11110",
    "C": "01110 10001 10000 10000 10000 10001 01110", "D": "11110 10001 10001 10001 10001 10001 11110",
    "E": "11111 10000 11110 10000 10000 10000 11111", "F": "11111 10000 11110 10000 10000 10000 10000",
    "G": "01110 10001 10000 10111 10001 10001 01111", "H": "10001 10001 11111 10001 10001 10001 10001",
    "I": "11111 00100 00100 00100 00100 00100 11111", "J": "00111 00010 00010 00010 00010 10010 01100",
    "K": "10001 10010 11100 10010 10001 10001 10001", "L": "10000 10000 10000 10000 10000 10000 11111",
    "M": "10001 11011 10101 10101 10001 10001 10001", "N": "10001 11001 10101 10011 10001 10001 10001",
    "O": "01110 10001 10001 10001 10001 10001 01110", "P": "11110 10001 10001 11110 10000 10000 10000",
    "Q": "01110 10001 10001 10001 10101 10010 01101", "R": "11110 10001 10001 11110 10100 10010 10001",
    "S": "01111 10000 01110 00001 00001 10001 01110", "T": "11111 00100 00100 00100 00100 00100 00100",
    "U": "10001 10001 10001 10001 10001 10001 01110", "V": "10001 10001 10001 10001 01010 01010 00100",
    "W": "10001 10001 10001 10101 10101 11011 10001", "X": "10001 01010 00100 00100 00100 01010 10001",
    "Y": "10001 01010 00100 00100 00100 00100 00100", "Z": "11111 00001 00010 00100 01000 10000 11111",
    "0": "01110 10011 10101 10101 11001 10001 01110", "1": "00100 01100 00100 00100 00100 00100 01110",
    "2": "01110 10001 00001 00110 01000 10000 11111", "3": "11110 00001 00110 00001 00001 10001 01110",
    "4": "00010 00110 01010 10010 11111 00010 00010", "5": "11111 10000 11110 00001 00001 10001 01110",
    "6": "00110 01000 10000 11110 10001 10001 01110", "7": "11111 00001 00010 00100 01000 01000 01000",
    "8": "01110 10001 01110 10001 10001 10001 01110", "9": "01110 10001 10001 01111 00001 00010 01100",
    ".": "00000 00000 00000 00000 00000 00110 00110", ",": "00000 00000 00000 00000 00110 00100 01000",
    ":": "00000 00110 00110 00000 00110 00110 00000", "-": "00000 00000 00000 11111 00000 00000 00000",
    "|": "00100 00100 00100 00100 00100 00100 00100", "/": "00001 00010 00010 00100 01000 01000 10000",
    "+": "00000 00100 00100 11111 00100 00100 00000", " ": "00000 00000 00000 00000 00000 00000 00000",
}


def text(bild, s, x, y, k=2, farbe=(225, 220, 205)):
    for i, zeichen in enumerate(s.upper()):
        m = np.array([[int(c) for c in z] for z in _Z.get(zeichen, _Z[" "]).split()], bool)
        m = np.repeat(np.repeat(m, k, 0), k, 1)
        for dx, dy, f in ((k // 2 + 1, k // 2 + 1, (0, 0, 0)), (0, 0, farbe)):
            x0, y0 = x + i * 6 * k + dx, y + dy
            h, w = m.shape
            if y0 + h <= bild.shape[0] and x0 + w <= bild.shape[1]:
                bild[y0:y0 + h, x0:x0 + w][m] = f
