"""Baustein fuer das Effekt-Probestueck Issue #1266 (brodelnder Kessel): Szene, glb-Rasterer und G-Puffer.

Der Kessel (Haengekessel am Dreibein, Probestueck des Grafikdesigners, nur gelesen) wird einmal je Kamera in einen
G-Puffer gerastert: je Bildpunkt Weltposition, Normale, Albedo, Texturkoordinate, Tiefe und Teil (Umgebung, Kessel,
Sud). Das Licht (Laterne, Nebel, Feuer) wird danach je Bild vektorisiert gerechnet. Das spart den teuren
Dreieckslauf in jedem Bild.

Szene wie in fackel.py (Probe #353) und im Spiel: 854 x 480, 70 Grad senkrecht, Augenhoehe 1,6 m, Laterne und Nebel
wie in level.fs, Flaechenhelligkeit nach Richtung (LookSettings), Katakomben-Texturen aus assets/textures (nur gelesen),
Koernung 15 Bit mit 4 x 4-Punktmuster (Musterzeile 3 - y % 4).

Werkzeug: das Python aus dem Blender-Ordner (hat NumPy), ohne bpy:
    "<Blender>/5.3/python/bin/python.exe" -I design/proben/effekte/kessel-1266/kessel_effekt.py
"""
import importlib.util
import json
import math
import os
import struct

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))

# fackel.py (Probe #353): PNG/GIF-Schreiber, Palette, Schrift, Flammen-Daumenkino, face_brightness
_spec = importlib.util.spec_from_file_location("fackel", os.path.join(HERE, "..", "fackel", "fackel.py"))
F = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(F)

KESSEL_GLB = os.environ.get("KESSEL_GLB", os.path.join(ROOT, "design", "proben", "grafik", "kessel-1266", "modell",
                                                       "kessel_haengend.glb"))

W, H = 854, 480
FOV_F = H / 2 / math.tan(math.radians(35.0))      # Bildpunkte je Meter in 1 m Tiefe
FOG = F.FOG_COLOR
BAYER = F.BAYER
GOLD, STONE, IRON, WOOD = F.GOLD, F.STONE, F.IRON, F.WOOD
WARM = F.WARM
THR = (BAYER[3 - (np.arange(H)[:, None] % 4), np.arange(W)[None, :] % 4] + 0.5) / 16.0

ROOM_BACK_Z, ROOM_SIDE_X, CEIL_Y = -8.0, 3.0, 3.5
KETTLE_Z = -4.0                       # Kessel-Mitte in der Welt; die Kamera rueckt davor (2 m oder 4 m)
KETTLE = np.array([0.0, 0.0, KETTLE_Z])
EYE_Y = 1.6
AIM_Y = 0.7                           # Blick auf den Kessel (wie die Sichtbarkeitsmessung des Grafikdesigners)

ID_ENV, ID_BASE, ID_BREW = 0, 1, 2
FLAT_SOUP = False                     # Runde 2: Sud als ebene Scheibe (das Modell hat eine erhoehte Mitte)


# --- glb lesen (mehrere Materialien) ---------------------------------------------------------------------------------
def load_glb(path):
    b = open(path, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + n])
    binchunk = b[20 + n + 8:]

    def acc(i):
        a = j["accessors"][i]
        bv = j["bufferViews"][a["bufferView"]]
        dt = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}[a["componentType"]]
        k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(binchunk, dt, a["count"] * k, off).reshape(a["count"], k)

    def image(i):
        bv = j["bufferViews"][j["images"][i]["bufferView"]]
        data = binchunk[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]
        return decode_png(data)

    parts = {}
    for nd in j["nodes"]:
        pr = j["meshes"][nd["mesh"]]["primitives"][0]
        at = pr["attributes"]
        mat = j["materials"][pr["material"]]
        tex = image(j["textures"][mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"])
        parts[nd["name"]] = dict(
            P=acc(at["POSITION"]).astype(float), N=acc(at["NORMAL"]).astype(float), UV=acc(at["TEXCOORD_0"]).astype(float),
            I=acc(pr["indices"])[:, 0].astype(np.int64).reshape(-1, 3), T=np.array(nd.get("translation", [0, 0, 0]), float),
            tex=tex)
    if FLAT_SOUP:
        b = parts["brew"]["P"]
        b[b[:, 1] >= 0, 1] = 0.035        # Aussenring (y=0,0) und erhoehte Mitte (y=0,035) auf eine Hoehe
        parts["brew"]["N"][:] = (0.0, 1.0, 0.0)
    return parts


def decode_png(data):
    import zlib
    pos, idat, plte, w, h, ctype = 8, b"", None, 0, 0, 2
    while pos < len(data):
        n, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + n]
        if kind == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", body[:10])
            assert depth == 8
        elif kind == b"PLTE":
            plte = np.frombuffer(body, np.uint8).reshape(-1, 3)
        elif kind == b"IDAT":
            idat += body
        pos += 12 + n
    ch = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[ctype]
    raw = np.frombuffer(zlib.decompress(idat), np.uint8)
    stride = w * ch
    out = np.zeros((h, stride), np.int64)
    prev = np.zeros(stride, np.int64)
    for y in range(h):
        row = raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)].astype(np.int64)
        f = raw[y * (stride + 1)]
        cur = np.zeros(stride, np.int64)
        if f == 0:
            cur = row
        elif f == 1:
            for x in range(stride):
                cur[x] = (row[x] + (cur[x - ch] if x >= ch else 0)) & 255
        elif f == 2:
            cur = (row + prev) & 255
        elif f == 3:
            for x in range(stride):
                cur[x] = (row[x] + (((cur[x - ch] if x >= ch else 0) + prev[x]) >> 1)) & 255
        else:
            for x in range(stride):
                a = cur[x - ch] if x >= ch else 0
                bb = prev[x]
                c = prev[x - ch] if x >= ch else 0
                p = a + bb - c
                pa, pb, pc = abs(p - a), abs(p - bb), abs(p - c)
                pr = a if (pa <= pb and pa <= pc) else (bb if pb <= pc else c)
                cur[x] = (row[x] + pr) & 255
        out[y], prev = cur, cur
    img = out.reshape(h, w, ch)
    if ctype == 3:
        return plte[img[..., 0]].astype(float)
    if ch == 1:
        return np.repeat(img, 3, 2).astype(float)
    return img[..., :3].astype(float)


# --- Kamera ----------------------------------------------------------------------------------------------------------
class Cam:
    def __init__(self, eye, aim):
        self.eye = np.array(eye, float)
        f = np.array(aim, float) - self.eye
        self.fwd = f / np.linalg.norm(f)
        self.right = np.cross(self.fwd, [0, 1, 0])
        self.right /= np.linalg.norm(self.right)
        self.up = np.cross(self.right, self.fwd)

    def rays(self):
        ys, xs = np.mgrid[0:H, 0:W]
        u = (xs + 0.5 - W / 2) / FOV_F
        v = -(ys + 0.5 - H / 2) / FOV_F
        return self.fwd + self.right * u[..., None] + self.up * v[..., None]       # d . fwd = 1: t ist die Tiefe

    def to_screen(self, P):
        d = np.asarray(P, float) - self.eye
        zc = d @ self.fwd
        zs = np.maximum(zc, 1e-4)
        return W / 2 + FOV_F * (d @ self.right) / zs, H / 2 - FOV_F * (d @ self.up) / zs, zc

    def px_per_m(self, z):
        return FOV_F / z


def make_cam(dist):
    eye = np.array([0.0, EYE_Y, KETTLE_Z + dist])
    return Cam(eye, [0.0, AIM_Y, KETTLE_Z])


# --- G-Puffer --------------------------------------------------------------------------------------------------------
def _sample(img, u, v):
    s = img.shape[0]
    return img[np.floor(v * s).astype(int) % s, np.floor(u * s).astype(int) % s]


def build_gbuffer(cam):
    d = cam.rays()
    tex = {k: F.load_png_rgb(os.path.join(ROOT, "assets", "textures", f"catacomb_{k}.png")) for k in ("wall", "floor", "ceiling")}
    inf = np.full((H, W), np.inf)
    eye = cam.eye
    with np.errstate(divide="ignore", invalid="ignore"):
        t_back = np.where(d[..., 2] < -1e-9, (ROOM_BACK_Z - eye[2]) / d[..., 2], inf)
        t_floor = np.where(d[..., 1] < -1e-9, -eye[1] / d[..., 1], inf)
        t_ceil = np.where(d[..., 1] > 1e-9, (CEIL_Y - eye[1]) / d[..., 1], inf)
        t_r = np.where(d[..., 0] > 1e-9, (ROOM_SIDE_X - eye[0]) / d[..., 0], inf)
        t_l = np.where(d[..., 0] < -1e-9, (-ROOM_SIDE_X - eye[0]) / d[..., 0], inf)
    ts = np.stack([t_back, t_floor, t_ceil, t_r, t_l])
    which = np.argmin(ts, 0)
    t = ts.min(0)
    P = eye + d * t[..., None]
    N = np.zeros((H, W, 3))
    alb = np.zeros((H, W, 3))
    normals = {0: (0, 0, 1), 1: (0, 1, 0), 2: (0, -1, 0), 3: (-1, 0, 0), 4: (1, 0, 0)}
    for k, nv in normals.items():
        N[which == k] = nv
    m = which == 0
    alb[m] = _sample(tex["wall"], P[m][:, 0], -P[m][:, 1])
    m = which == 1
    alb[m] = _sample(tex["floor"], P[m][:, 0], P[m][:, 2])
    m = which == 2
    alb[m] = _sample(tex["ceiling"], P[m][:, 0], P[m][:, 2])
    m = (which == 3) | (which == 4)
    alb[m] = _sample(tex["wall"], P[m][:, 2], -P[m][:, 1])
    bright = F.face_brightness(N)
    gb = dict(P=P, N=N, alb=alb, bright=bright, z=t.copy(), id=np.zeros((H, W), np.int8), uv=np.zeros((H, W, 2)))
    parts = load_glb(KESSEL_GLB)
    for name, pid in (("base", ID_BASE), ("brew", ID_BREW)):
        p = parts[name]
        rasterize(cam, gb, p["P"] + p["T"] + KETTLE, p["N"], p["UV"], p["I"], p["tex"], pid)
    gb["dist"] = np.linalg.norm(gb["P"] - eye, axis=-1)
    gb["lantern"] = 1 - (1 - F.LANTERN_MIN) * np.clip(gb["dist"] / F.FOG_END, 0, 1)
    x = np.clip((gb["dist"] - F.FOG_START) / (F.FOG_END - F.FOG_START), 0, 1)
    gb["fog"] = x * x * (3 - 2 * x)
    return gb


def rasterize(cam, gb, V, Nv, UV, I, tex, pid):
    sx, sy, zc = cam.to_screen(V)
    zb, col, Pb, Nb, uvb, idb, br = gb["z"], gb["alb"], gb["P"], gb["N"], gb["uv"], gb["id"], gb["bright"]
    th, tw = tex.shape[:2]
    for tri in I:
        a, b, c = tri
        if min(zc[a], zc[b], zc[c]) < 0.05:
            continue
        x0, y0, x1, y1, x2, y2 = sx[a], sy[a], sx[b], sy[b], sx[c], sy[c]
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-9:
            continue
        xa, xb = int(max(0, math.floor(min(x0, x1, x2)))), int(min(W - 1, math.ceil(max(x0, x1, x2))))
        ya, yb = int(max(0, math.floor(min(y0, y1, y2)))), int(min(H - 1, math.ceil(max(y0, y1, y2))))
        if xb < xa or yb < ya:
            continue
        gy, gx = np.mgrid[ya:yb + 1, xa:xb + 1]
        px, py = gx + 0.5, gy + 0.5
        w0 = ((y1 - y2) * (px - x2) + (x2 - x1) * (py - y2)) / den
        w1 = ((y2 - y0) * (px - x2) + (x0 - x2) * (py - y2)) / den
        w2 = 1 - w0 - w1
        inside = (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9)
        if not inside.any():
            continue
        iw0, iw1, iw2 = w0 / zc[a], w1 / zc[b], w2 / zc[c]
        z = 1 / (iw0 + iw1 + iw2)
        b0, b1, b2 = iw0 * z, iw1 * z, iw2 * z
        sub = zb[ya:yb + 1, xa:xb + 1]
        ok = inside & (z < sub)
        if not ok.any():
            continue
        P = b0[..., None] * V[a] + b1[..., None] * V[b] + b2[..., None] * V[c]
        n = Nv[a] + Nv[b] + Nv[c]
        n = n / max(np.linalg.norm(n), 1e-9)
        if n @ (cam.eye - V[a]) < 0:
            n = -n                                         # doppelseitig: Normale zur Kamera drehen
        uv = b0[..., None] * UV[a] + b1[..., None] * UV[b] + b2[..., None] * UV[c]
        rgb = tex[np.clip((uv[..., 1] * th).astype(int), 0, th - 1), np.clip((uv[..., 0] * tw).astype(int), 0, tw - 1)]
        sl = (slice(ya, yb + 1), slice(xa, xb + 1))
        col[sl][ok] = rgb[ok]
        Pb[sl][ok] = P[ok]
        Nb[sl][ok] = n
        uvb[sl][ok] = uv[ok]
        idb[sl][ok] = pid
        br[sl][ok] = float(F.face_brightness(n[None])[0])
        sub[ok] = z[ok]


# --- Beleuchtung und Koernung ------------------------------------------------------------------------------------------
def shade(gb, extra_light=None, tint=None):
    """Laterne + Flaechenhelligkeit + (optional) Zusatzlicht (H x W, ohne Farbe, mit WARM gefaerbt), Nebel."""
    alb = gb["alb"] if tint is None else tint
    lit = alb * (gb["bright"] * gb["lantern"])[..., None]
    if extra_light is not None:
        lit = lit + alb * extra_light[..., None] * WARM
    return lit * (1 - gb["fog"][..., None]) + FOG * gb["fog"][..., None]


def quantize(img):
    q = np.clip(np.floor(np.clip(img / 255.0, 0, 1) * 31 + THR[..., None]), 0, 31) / 31 * 255
    return np.rint(q).astype(np.int64)


def luma(img):
    return img @ np.array([0.2126, 0.7152, 0.0722])
