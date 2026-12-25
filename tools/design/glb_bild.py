"""Kleine Pixelbilder aus den Spielmodellen (GLB) ohne Blender-Szene: fuer Entwuerfe, in denen sich Stuecke drehen.

Braucht nur numpy. Aufruf mit Blenders Python (System-Python hat kein numpy):
  "<Blender>/5.3/python/bin/python.exe" -I tools/design/glb_bild.py <modell.glb> <aus.png> [--groesse 48x48] [--dreh 40]
      [--neig 35] [--roll 0] [--spitze-rechts] [--hell 1.2] [--ohne flash,muzzle]
Als Baustein:  from glb_bild import Modell;  bild = Modell(pfad).bild(breite, hoehe, dreh=40, neig=35, ...)   (RGBA, Zeile 0 oben)

Drehung wie die Waffenbilder im HUD (WeaponPicture.cs): Spitze nach rechts legen, um `neig` Grad anheben, um die Hochachse
drehen, Blick 12 Grad von oben, gerade Projektion. Die Groesse richtet sich nach der ganzen Umdrehung, das Stueck pumpt also nicht.
Harte Pixel: gerechnet wird `fein`-fach, ein Pixel steht ab 30 % Deckung, ringsum ein dunkler Rand; kein halbdurchsichtiger Pixel.
"""
import json, struct, sys, zlib
import numpy as np


def png_lesen(d):
    if isinstance(d, str):
        d = open(d, "rb").read()
    p, idat, pal, trns = 8, b"", None, None
    while p < len(d):
        n, t = struct.unpack(">I4s", d[p:p + 8])
        b = d[p + 8:p + 8 + n]
        if t == b"IHDR":
            w, h, tiefe, art, _, _, inter = struct.unpack(">IIBBBBB", b)
        elif t == b"IDAT":
            idat += b
        elif t == b"PLTE":
            pal = np.frombuffer(b, np.uint8).reshape(-1, 3)
        p += 12 + n
    assert tiefe == 8 and inter == 0 and art in (0, 2, 3, 4, 6), (tiefe, art, inter)
    k = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[art]
    roh = np.frombuffer(zlib.decompress(idat), np.uint8).reshape(h, 1 + w * k)
    aus = np.zeros((h, w * k), np.uint8)
    vor = np.zeros(w * k, np.int32)
    for y in range(h):
        f, z = roh[y, 0], roh[y, 1:].astype(np.int32)
        if f == 1:
            z = np.cumsum(z.reshape(w, k), 0).reshape(-1) & 255
        elif f == 2:
            z = (z + vor) & 255
        elif f in (3, 4):
            z = z.tolist()
            v = vor.tolist()
            for i in range(len(z)):
                a = z[i - k] if i >= k else 0
                if f == 3:
                    z[i] = (z[i] + ((a + v[i]) >> 1)) & 255
                else:
                    c = v[i - k] if i >= k else 0
                    q = a + v[i] - c
                    pa, pb, pc = abs(q - a), abs(q - v[i]), abs(q - c)
                    z[i] = (z[i] + (a if pa <= pb and pa <= pc else v[i] if pb <= pc else c)) & 255
            z = np.array(z, np.int32)
        aus[y] = z
        vor = np.asarray(z, np.int32)
    a = aus.reshape(h, w, k)
    if art == 3:
        a = pal[a[..., 0]]
    elif art in (0, 4):
        a = np.concatenate([np.repeat(a[..., :1], 3, 2), a[..., 1:]], 2)
    if a.shape[2] == 3:
        a = np.concatenate([a, np.full((h, w, 1), 255, np.uint8)], 2)
    return a.copy()


def png_schreiben(pfad, a):
    h, w = a.shape[:2]
    k = a.shape[2]
    roh = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, w * k)], 1).tobytes()
    def teil(t, b):
        return struct.pack(">I", len(b)) + t + b + struct.pack(">I", zlib.crc32(t + b))
    open(pfad, "wb").write(b"\x89PNG\r\n\x1a\n" + teil(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if k == 4 else 2, 0, 0, 0))
                           + teil(b"IDAT", zlib.compress(roh, 9)) + teil(b"IEND", b""))


def rot(achse, grad):
    r = np.radians(grad)
    c, s = np.cos(r), np.sin(r)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]],
                     "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[achse])


class Modell:
    def __init__(self, pfad, ohne=()):
        d = open(pfad, "rb").read()
        n = struct.unpack("<I", d[12:16])[0]
        j = json.loads(d[20:20 + n])
        bin_ = d[20 + n + 8:]
        def feld(i):
            a = j["accessors"][i]
            v = j["bufferViews"][a["bufferView"]]
            typ = {5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]
            z = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
            ab = v.get("byteOffset", 0) + a.get("byteOffset", 0)
            return np.frombuffer(bin_, typ, a["count"] * z, ab).reshape(-1, z)
        v = j["bufferViews"][j["images"][0]["bufferView"]]
        self.tex = png_lesen(bin_[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
        self.ecken, self.uv = [], []
        def matrix(k):
            m = np.eye(4)
            if "matrix" in k:
                return np.array(k["matrix"], float).reshape(4, 4).T
            if "rotation" in k:
                x, y, z, w = k["rotation"]
                m[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                             [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                             [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
            m[:3, :3] = m[:3, :3] * np.array(k.get("scale", [1, 1, 1]))
            m[:3, 3] = k.get("translation", [0, 0, 0])
            return m
        def lauf(i, m):
            k = j["nodes"][i]
            m = m @ matrix(k)
            if "mesh" in k and not any(k.get("name", "").startswith(o) for o in ohne):
                for p in j["meshes"][k["mesh"]]["primitives"]:
                    e = feld(p["attributes"]["POSITION"]) @ m[:3, :3].T + m[:3, 3]
                    f = feld(p["indices"])[:, 0].astype(int)
                    self.ecken.append(e[f].reshape(-1, 3, 3))
                    self.uv.append(feld(p["attributes"]["TEXCOORD_0"])[f].reshape(-1, 3, 2))
            for c in k.get("children", []):
                lauf(c, m)
        for i in j["scenes"][j.get("scene", 0)]["nodes"]:
            lauf(i, np.eye(4))
        self.ecken = np.concatenate(self.ecken).astype(float)
        self.uv = np.concatenate(self.uv).astype(float)
        self.merk = {}

    def bild(self, breite, hoehe, dreh=0, neig=0, roll=0, spitze_rechts=False, hell=1.15, fein=4, fuell=.94, rand=(16, 11, 20),
             stufe=None, glanz=0.0, kopien=1):
        """RGBA breite x hoehe. stufe/glanz: Farbe der Stufe und wie weit das Stueck zu ihr aufleuchtet (0..1)."""
        schluessel = (breite, hoehe, round(dreh, 2), neig, roll, spitze_rechts, hell, stufe, glanz, kopien)
        if schluessel in self.merk:
            return self.merk[schluessel]
        e, uv = self.ecken, self.uv
        lage = rot("z", neig) @ (rot("y", 90) if spitze_rechts else np.eye(3)) @ rot("z", roll)
        e = e @ lage.T
        lo, hi = e.reshape(-1, 3).min(0), e.reshape(-1, 3).max(0)
        e = e - (lo + hi) / 2
        if kopien == 3:
            br = (hi - lo).max()
            teile = [e @ rot("z", w).T + np.array([x * br, 0, z * br]) for w, x, z in ((16, -.17, -.05), (0, 0, .05), (-16, .17, -.05))]
            e, uv = np.concatenate(teile), np.concatenate([uv] * 3)
        punkte = e.reshape(-1, 3)
        blick = rot("x", 12)
        radius = np.sqrt(punkte[:, 0] ** 2 + punkte[:, 2] ** 2).max()
        hoch = np.abs(punkte[:, 1]).max() * np.cos(np.radians(12)) + radius * np.sin(np.radians(12))
        m = min((breite - 2) * fuell / 2 / radius, (hoehe - 2) * fuell / 2 / hoch) * fein
        e = e @ (blick @ rot("y", dreh)).T
        W, H = breite * fein, hoehe * fein
        x, y, z = W / 2 + e[..., 0] * m, H / 2 - e[..., 1] * m, e[..., 2] * m
        tiefe = np.full((H, W), -1e9)
        farbe = np.zeros((H, W, 3), np.float32)
        th, tw = self.tex.shape[:2]
        n = np.cross(e[:, 1] - e[:, 0], e[:, 2] - e[:, 0])
        n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-12
        n = np.where(n[:, 2:] < 0, -n, n)
        licht = np.array([-.45, .7, .55]) / np.linalg.norm([-.45, .7, .55])
        ton = hell * (.72 + .5 * np.clip(n @ licht, 0, 1))
        for i in range(len(e)):
            X, Y = x[i], y[i]
            x0, x1 = max(int(X.min()), 0), min(int(X.max()) + 2, W)
            y0, y1 = max(int(Y.min()), 0), min(int(Y.max()) + 2, H)
            d = (Y[1] - Y[2]) * (X[0] - X[2]) + (X[2] - X[1]) * (Y[0] - Y[2])
            if x0 >= x1 or y0 >= y1 or abs(d) < 1e-9:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
            a = ((Y[1] - Y[2]) * (gx - X[2]) + (X[2] - X[1]) * (gy - Y[2])) / d
            b = ((Y[2] - Y[0]) * (gx - X[2]) + (X[0] - X[2]) * (gy - Y[2])) / d
            c = 1 - a - b
            zz = a * z[i, 0] + b * z[i, 1] + c * z[i, 2]
            ok = (a >= 0) & (b >= 0) & (c >= 0) & (zz > tiefe[y0:y1, x0:x1])
            if not ok.any():
                continue
            u = (a * uv[i, 0, 0] + b * uv[i, 1, 0] + c * uv[i, 2, 0])[ok]
            v = (a * uv[i, 0, 1] + b * uv[i, 1, 1] + c * uv[i, 2, 1])[ok]
            t = self.tex[np.clip((v % 1.0001 * th).astype(int), 0, th - 1), np.clip((u % 1.0001 * tw).astype(int), 0, tw - 1)]
            sicht = t[:, 3] > 127
            jj, ii = np.nonzero(ok)
            jj, ii = jj[sicht] + y0, ii[sicht] + x0
            tiefe[jj, ii] = zz[ok][sicht]
            farbe[jj, ii] = t[sicht, :3] * ton[i]
        deck = (tiefe > -1e8).reshape(hoehe, fein, breite, fein)
        zahl = deck.sum((1, 3))
        summe = farbe.reshape(hoehe, fein, breite, fein, 3).sum((1, 3))
        voll = zahl >= .3 * fein * fein
        aus = np.zeros((hoehe, breite, 4), np.uint8)
        f = summe / np.maximum(zahl, 1)[..., None]
        if stufe is not None and glanz > 0:
            f = f * (1 - glanz) + np.array(stufe) * glanz
        aus[voll, :3] = (np.clip(f, 0, 255).astype(np.uint8) & 0xF8 | 4)[voll]
        aus[voll, 3] = 255
        if rand is not None:
            p = np.pad(voll, 1)
            saum = (p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]) & ~voll
            aus[saum] = (*rand, 255)
        self.merk[schluessel] = aus
        return aus


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("modell"); ap.add_argument("aus")
    ap.add_argument("--groesse", default="48x48"); ap.add_argument("--dreh", type=float, default=40)
    ap.add_argument("--neig", type=float, default=0); ap.add_argument("--roll", type=float, default=0)
    ap.add_argument("--spitze-rechts", action="store_true"); ap.add_argument("--hell", type=float, default=1.15)
    ap.add_argument("--ohne", default="flash")
    o = ap.parse_args()
    b, h = map(int, o.groesse.split("x"))
    png_schreiben(o.aus, Modell(o.modell, tuple(o.ohne.split(","))).bild(b, h, o.dreh, o.neig, o.roll, o.spitze_rechts, o.hell))
