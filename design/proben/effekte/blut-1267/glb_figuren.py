"""Baustein: glb-Figuren in die Probeszene rastern (Silver & Ash, Issue #1267).

Abgeleitet aus dem Rasterer des Probestuecks Treffer-Aufblitzen (#1020, Branch chore/treffer-aufblitzen-probe-1020):
Dreiecks-Rasterer mit Tiefenpuffer, Texturen ohne Filter, Vertexhelligkeit wie im Spiel, Laterne und Nebel. Neu hier:
Der Puffer merkt sich den Abstand je Bildpunkt (fuer Tiefentest der Teilchen), Figuren lassen sich kippen (Zusammenbruch),
und die Zusammensetzung des Bildes liefert Kommazahlen (Koernung kommt erst nach den Effekten).
"""
import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
import fackel as F  # noqa: E402

W, H, TAN, EYE = F.W, F.H, F.TAN, F.EYE
MODELS = os.path.join(ROOT, "assets", "models")
_CT = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}
_NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def load_glb(path):
    d = open(path, "rb").read()
    jl = struct.unpack("<I", d[12:16])[0]
    j = json.loads(d[20:20 + jl])
    binary = d[20 + jl + 8:]

    def acc(i):
        a = j["accessors"][i]
        bv = j["bufferViews"][a["bufferView"]]
        n = _NC[a["type"]]
        arr = np.frombuffer(binary, _CT[a["componentType"]], a["count"] * n, bv.get("byteOffset", 0) + a.get("byteOffset", 0))
        return arr.reshape(a["count"], n) if n > 1 else arr

    images = []
    for mat in j["materials"]:
        img = j["images"][j["textures"][mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"]]
        images.append(F.load_png_rgb(os.path.join(MODELS, img["name"] + ".png")))
    V, N, U, M_ = [], [], [], []
    for node in j["nodes"]:
        mesh = j["meshes"][node["mesh"]]
        off = np.array(node.get("translation", (0, 0, 0)), float)
        for prim in mesh["primitives"]:
            pos = acc(prim["attributes"]["POSITION"]).astype(float) + off
            nor = acc(prim["attributes"]["NORMAL"]).astype(float)
            uv = acc(prim["attributes"]["TEXCOORD_0"]).astype(float)
            idx = acc(prim["indices"]).astype(int).reshape(-1, 3)
            V.append(pos[idx]); N.append(nor[idx]); U.append(uv[idx]); M_.append(np.full(len(idx), prim.get("material", 0)))
    return np.concatenate(V), np.concatenate(N), np.concatenate(U), np.concatenate(M_), images


class Figures:
    """G-Puffer: Textur, Helligkeit (Vertex x Laterne), Nebel, Figurennummer und Abstand je Bildpunkt."""

    def __init__(self, scene):
        self.scene = scene
        self.zbuf = scene["depth"] * (scene["d"] @ F.FWD)
        self.dist = scene["depth"].copy()
        self.albedo = np.zeros((H, W, 3))
        self.bright = np.zeros((H, W))
        self.fog = np.zeros((H, W))
        self.fid = np.zeros((H, W), int)
        jj, ii = np.meshgrid(np.arange(W) + 0.5, np.arange(H) + 0.5)
        self.sx = (2 * jj / W - 1) * TAN * W / H
        self.sy = (1 - 2 * ii / H) * TAN

    @staticmethod
    def pose(V, N, foot, yaw_deg, scale=1.0, roll_deg=0.0, sink=0.0):
        """Drehen (Gieren), skalieren, am Fuss um die Blickachse kippen (roll), auf den Boden setzen."""
        a = math.radians(yaw_deg)
        R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
        V = (V * scale) @ R.T
        N = N @ R.T
        if roll_deg:
            b = math.radians(roll_deg)
            Rz = np.array([[math.cos(b), -math.sin(b), 0], [math.sin(b), math.cos(b), 0], [0, 0, 1]])
            V = V @ Rz.T
            N = N @ Rz.T
            V[..., 1] += -V[..., 1].min() + 0.03          # liegt auf dem Boden
        V[..., 1] -= sink
        return V + np.asarray(foot, float), N

    def place(self, fid, V, N, U, M_, images):
        bright = F.face_brightness(N.reshape(-1, 3)).reshape(N.shape[:2])
        for t in range(len(V)):
            self._tri(fid, V[t], bright[t], U[t], images[M_[t]])

    def _tri(self, fid, v, br, uv, tex):
        cam = v - EYE
        z = cam @ F.FWD
        if (z <= 0.05).any():
            return
        col = ((cam @ F.RIGHT) / z / (TAN * W / H) + 1) / 2 * W
        row = (1 - (cam @ F.UP) / z / TAN) / 2 * H
        c0, c1 = max(int(math.floor(col.min())), 0), min(int(math.ceil(col.max())) + 1, W)
        r0, r1 = max(int(math.floor(row.min())), 0), min(int(math.ceil(row.max())) + 1, H)
        if c1 <= c0 or r1 <= r0:
            return
        px, py = np.meshgrid(np.arange(c0, c1) + 0.5, np.arange(r0, r1) + 0.5)
        den = (row[1] - row[2]) * (col[0] - col[2]) + (col[2] - col[1]) * (row[0] - row[2])
        if abs(den) < 1e-9:
            return
        b0 = ((row[1] - row[2]) * (px - col[2]) + (col[2] - col[1]) * (py - row[2])) / den
        b1 = ((row[2] - row[0]) * (px - col[2]) + (col[0] - col[2]) * (py - row[2])) / den
        b2 = 1 - b0 - b1
        inside = (b0 >= 0) & (b1 >= 0) & (b2 >= 0)
        if not inside.any():
            return
        iz = b0 / z[0] + b1 / z[1] + b2 / z[2]
        zi = 1.0 / np.where(iz == 0, 1e-9, iz)
        view = (slice(r0, r1), slice(c0, c1))
        ok = inside & (zi < self.zbuf[view])
        if not ok.any():
            return
        w0, w1, w2 = b0 / z[0] * zi, b1 / z[1] * zi, b2 / z[2] * zi
        u = w0 * uv[0, 0] + w1 * uv[1, 0] + w2 * uv[2, 0]
        vv = w0 * uv[0, 1] + w1 * uv[1, 1] + w2 * uv[2, 1]
        h, w = tex.shape[:2]
        tx = np.floor(u * w).astype(int) % w
        ty = np.floor(vv * h).astype(int) % h
        dist = zi * np.sqrt(1 + self.sx[view] ** 2 + self.sy[view] ** 2)
        lantern = 1 - (1 - F.LANTERN_MIN) * np.clip(dist / F.FOG_END, 0, 1)
        x = np.clip((dist - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
        self.albedo[view][ok] = tex[ty[ok], tx[ok]]
        self.bright[view][ok] = ((w0 * br[0] + w1 * br[1] + w2 * br[2]) * lantern)[ok]
        self.fog[view][ok] = (x * x * (3 - 2 * x))[ok]
        self.zbuf[view][ok] = zi[ok]
        self.dist[view][ok] = dist[ok]
        self.fid[view][ok] = fid

    def compose(self, base, flash=None, wound=None):
        """Bild als Kommazahlen. flash: (Farbe, Staerke) fuer die Figur, wound: Maske + Farbe (dunkle Wunde)."""
        out = base.copy()
        m = self.fid > 0
        col, amount = flash if flash else ((0, 0, 0), 0.0)
        surf = self.albedo[m] * (1 - amount) + np.array(col, float) * amount
        if wound is not None:
            wm, wcol = wound
            sel = wm[m]
            surf[sel] = np.array(wcol, float)
        lit = surf * self.bright[m][:, None]
        f = self.fog[m][:, None]
        out[m] = lit * (1 - f) + F.FOG_COLOR * f
        return out
