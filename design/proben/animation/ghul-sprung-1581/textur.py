"""Standbild ohne Spiel mit der echten Textur des Modells: von der Seite (parallel) oder aus Spielersicht. Laeuft mit dem Python von Blender."""
import json
import struct
import subprocess

import numpy as np

from figur import GROESSE, TEILE, WURZEL

LICHT = np.array([-.55, .75, .35]) / np.linalg.norm([-.55, .75, .35])


class Haut:
    def __init__(self, name="ghoul_strong"):
        d = (WURZEL / "assets/models" / f"{name}.glb").read_bytes()
        n = struct.unpack("<I", d[12:16])[0]
        j, b = json.loads(d[20:20 + n]), d[28 + n:]
        v = j["bufferViews"][j["images"][0]["bufferView"]]
        png = b[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        self.b, self.h = struct.unpack(">II", png[16:24])
        roh = subprocess.run(["ffmpeg", "-v", "error", "-f", "image2pipe", "-c:v", "png", "-i", "-", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], input=png, capture_output=True, check=True).stdout
        self.bild = np.frombuffer(roh, np.uint8).reshape(self.h, self.b, 3).astype(float)
        self.uv = []
        netz = {k["name"]: k["mesh"] for k in j["nodes"] if "mesh" in k}
        for teil in TEILE:
            a = j["accessors"][j["meshes"][netz[teil]]["primitives"][0]["attributes"]["TEXCOORD_0"]]
            w = j["bufferViews"][a["bufferView"]]
            o = w.get("byteOffset", 0) + a.get("byteOffset", 0)
            self.uv.append(np.array([np.frombuffer(b, "<f4", 2, o + i * (w.get("byteStride", 0) or 8)) for i in range(a["count"])]))


def grund(b, h, boden, oben=(74, 70, 80), unten=(98, 91, 98)):
    """Ruhiger Hintergrund mit Bodenkante auf Zeile boden."""
    bild = np.empty((h, b, 3))
    bild[:] = oben
    if boden < h:
        bild[max(int(boden), 0):] = unten
    return bild


def male(haut, ecken, dreiecke, ab, bild):
    h, b, _ = bild.shape
    tief = np.full((h, b), 1e9)
    for teil, (e, d, uv) in enumerate(zip(ecken, dreiecke, haut.uv)):
        q = ab(e)
        nn = np.cross(e[d[:, 1]] - e[d[:, 0]], e[d[:, 2]] - e[d[:, 0]])
        nn /= np.linalg.norm(nn, axis=1)[:, None] + 1e-12
        hell = .62 + .5 * np.clip(nn @ LICHT, 0, 1)
        for (i, j, k), s in zip(d, hell):
            p = q[[i, j, k]]
            x0, x1 = max(int(p[:, 0].min()), 0), min(int(p[:, 0].max()) + 1, b - 1)
            y0, y1 = max(int(p[:, 1].min()), 0), min(int(p[:, 1].max()) + 1, h - 1)
            den = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
            if x0 > x1 or y0 > y1 or abs(den) < 1e-9 or p[:, 2].min() < .05:
                continue
            xx, yy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            u = ((p[1, 1] - p[2, 1]) * (xx - p[2, 0]) + (p[2, 0] - p[1, 0]) * (yy - p[2, 1])) / den
            v = ((p[2, 1] - p[0, 1]) * (xx - p[2, 0]) + (p[0, 0] - p[2, 0]) * (yy - p[2, 1])) / den
            z = u * p[0, 2] + v * p[1, 2] + (1 - u - v) * p[2, 2]
            f = tief[y0:y1 + 1, x0:x1 + 1]
            m = (u >= 0) & (v >= 0) & (u + v <= 1) & (z < f)
            f[m] = z[m]
            t = u[m][:, None] * uv[i] + v[m][:, None] * uv[j] + (1 - u - v)[m][:, None] * uv[k]
            tx, ty = (np.floor(t[:, 0] * haut.b) % haut.b).astype(int), (np.floor(t[:, 1] * haut.h) % haut.h).astype(int)
            bild[y0:y1 + 1, x0:x1 + 1][m] = haut.bild[ty, tx] * s
    return bild


def seite(haut, mod, ecken, b, h, massstab, mitte, boden=26):
    """ecken in Ghul-Metern; mitte: Laengsstelle in der Bildmitte, boden: Zeilen unter der Bodenlinie. Sprungrichtung ist rechts."""
    e = [x * GROESSE for x in ecken]
    return male(haut, e, mod.dreiecke, lambda p: np.stack([b / 2 + (p[:, 2] - mitte * GROESSE) * massstab, h - boden - p[:, 1] * massstab, 10 + p[:, 0]], 1), grund(b, h, h - boden))


def vorn(haut, mod, ecken, b, h, abstand, ort, auge=1.6, fov=30, ziel=.75):
    """Aus Augenhoehe des Spielers, abstand Meter vor ort (Laengsstelle der Figur). fov kleiner als im Spiel = Ausschnitt um die Figur."""
    e = [x * GROESSE for x in ecken]
    k, neig = h / 2 / np.tan(np.radians(fov / 2)), np.arctan2(ziel - auge, abstand)

    def ab(p):
        z, y = abstand + ort * GROESSE - p[:, 2], p[:, 1] - auge
        z, y = z * np.cos(neig) + y * np.sin(neig), -z * np.sin(neig) + y * np.cos(neig)
        return np.stack([b / 2 + p[:, 0] / np.maximum(z, .02) * k, h / 2 - y / np.maximum(z, .02) * k, z], 1)

    return male(haut, e, mod.dreiecke, ab, grund(b, h, h / 2 + k * np.tan(np.arctan2(auge, abstand + 3) + neig)))
