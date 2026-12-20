"""Probestueck Issue #1309 (Effekte): Stufenlicht beim Oeffnen der Kiste und Scherben fuer ein neu entdecktes Stueck.

Aufruf (Python aus dem Blender-Ordner, hat NumPy; kein bpy noetig), aus dem Repository-Wurzelverzeichnis:
    "<Blender>/5.3/python/bin/python.exe" design/proben/effekte/kiste-oeffnen-1309/kiste_effekte.py [scherben|licht|alles]

Alles entsteht hier: Strahlschnitt fuer Boden und Wand, eigener Dreiecks-Rasterer fuer die glb-Platzhalter (Kiste aus
dem Grafik-Probestueck 1307, Blunderbuss aus assets/models), PNG und GIF ueber fackel.py (Modul der Fackel-Probe).
Platzhalter-Kiste: Pfad KISTE (Umgebungsvariable KISTE_GLB ueberschreibt ihn; nur gelesen). Die Deckelbewegung hier ist
ein Platzhalter, sie gehoert dem Animationsdesigner.
"""
import os
import sys
import math
import json
import struct
import zlib
import importlib.util
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
KISTE = os.environ.get("KISTE_GLB", r"D:\Game\.claude\worktrees\grafik-1307\design\proben\grafik\kistenmodell-1307\modelle_r2\kiste_a1_unverschlossen.glb")
ITEM = os.path.join(ROOT, "assets", "models", "blunderbuss.glb")

_spec = importlib.util.spec_from_file_location("fackel", os.path.join(HERE, "..", "fackel", "fackel.py"))
F = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(F)

# --- Palette ---------------------------------------------------------------------------------------------------------
_pal = json.load(open(os.path.join(ROOT, "assets", "palette", "hauptpalette.json"), encoding="utf8"))
ROWS = {r["name"]: [np.array(c, float) for c in r["farben"]] for r in _pal["grund"] + _pal["akzent"]}
STEIN, VIOLETT, BLUTROT = ROWS["Stein"], ROWS["Violett"], ROWS["Blutrot"]
# VORSCHLAG, nicht in hauptpalette.json: Gruen, Blau und Orange fehlen; je 8 Stufen dunkel nach hell, von Hand
# nach dem Aufbau der anderen Reihen (Farbton wandert beim Aufhellen Richtung Gelb bzw. Weiss).
GRUEN = [np.array(c, float) for c in [(14, 26, 18), (24, 52, 30), (36, 84, 42), (54, 120, 56), (80, 156, 70), (116, 192, 96), (166, 224, 136), (214, 244, 190)]]
BLAU = [np.array(c, float) for c in [(14, 20, 44), (20, 34, 78), (28, 54, 122), (40, 84, 176), (62, 118, 214), (100, 156, 238), (150, 194, 250), (206, 226, 254)]]
ORANGE = [np.array(c, float) for c in [(40, 18, 10), (84, 36, 14), (132, 58, 16), (180, 84, 18), (222, 112, 28), (244, 152, 56), (250, 198, 112), (252, 228, 170)]]

# main = Farbe von Licht und Aufleuchten, bright = Funken und Kern der Strahlen, dark = Rand
TIERS = [
    dict(key="common", name="COMMON", ramp=GRUEN, m=4, D=1.0, S=0.50, R=2.2, beams=0, sparks=0, spx=0, ring=0, beat=0, drops=0),
    dict(key="rare", name="RARE", ramp=BLAU, m=4, D=1.5, S=0.75, R=2.6, beams=3, sparks=0, spx=0, ring=0, beat=0, drops=0),
    dict(key="epic", name="EPIC", ramp=VIOLETT, m=5, D=2.0, S=0.95, R=3.0, beams=5, sparks=8, spx=3, ring=0, beat=0, drops=0),
    dict(key="legendary", name="LEGENDARY", ramp=ORANGE, m=4, D=2.5, S=1.15, R=3.4, beams=7, sparks=16, spx=3, ring=1, beat=0, drops=0),
    dict(key="vampiric", name="VAMPIRIC", ramp=BLUTROT, m=5, D=3.0, S=1.30, R=3.8, beams=9, sparks=22, spx=4, ring=2, beat=1, drops=4),
]
for _t in TIERS:
    _t["main"], _t["bright"], _t["dark"] = _t["ramp"][_t["m"]], _t["ramp"][min(_t["m"] + 2, 7)], _t["ramp"][max(_t["m"] - 2, 0)]

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float) / 16.0 + 1 / 32.0
FOV_F = 480 / 2 / math.tan(math.radians(35.0))     # Bildpunkte je Meter in 1 m Tiefe bei 854 x 480, 70 Grad
FOG = np.array([16.0, 11.0, 20.0])
LUMA = np.array([0.2126, 0.7152, 0.0722])


# --- Hilfen: PNG lesen, glb lesen -----------------------------------------------------------------------------------
def decode_png(data):
    assert data[:8] == b"\x89PNG\r\n\x1a\n"
    pos, idat, plte = 8, b"", None
    while pos < len(data):
        n, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + n]
        if kind == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", body[:10])
        elif kind == b"PLTE":
            plte = np.frombuffer(body, np.uint8).reshape(-1, 3)
        elif kind == b"IDAT":
            idat += body
        pos += 12 + n
    assert depth == 8
    ch = {0: 1, 2: 3, 3: 1, 6: 4}[ctype]
    raw = np.frombuffer(zlib.decompress(idat), np.uint8)
    stride = w * ch
    out = np.zeros((h, stride), np.int32)
    prev = np.zeros(stride, np.int32)
    p = 0
    for y in range(h):
        ft = raw[p]
        row = raw[p + 1:p + 1 + stride].astype(np.int32)
        p += 1 + stride
        if ft == 0:
            cur = row
        elif ft == 2:
            cur = (row + prev) & 255
        else:
            cur = np.zeros(stride, np.int32)
            for x in range(stride):
                a = cur[x - ch] if x >= ch else 0
                b = prev[x]
                c = prev[x - ch] if x >= ch else 0
                if ft == 1:
                    pr = a
                elif ft == 3:
                    pr = (a + b) // 2
                else:
                    pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                    pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                cur[x] = (row[x] + pr) & 255
        out[y], prev = cur, cur
    img = out.reshape(h, w, ch)
    if ctype == 3:
        return plte[img[..., 0]].astype(float)
    if ch == 1:
        return np.repeat(img, 3, 2).astype(float)
    return img[..., :3].astype(float)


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
        return np.frombuffer(binchunk, dt, a["count"] * k, off).reshape(a["count"], k).astype(float if dt == np.float32 else np.int64)

    iv = j["bufferViews"][j["images"][0]["bufferView"]]
    tex = decode_png(binchunk[iv.get("byteOffset", 0):iv.get("byteOffset", 0) + iv["byteLength"]])
    parts = {}
    for nd in j["nodes"]:
        pr = j["meshes"][nd["mesh"]]["primitives"][0]
        at = pr["attributes"]
        parts[nd.get("name", str(nd["mesh"]))] = dict(
            P=acc(at["POSITION"]), UV=acc(at["TEXCOORD_0"]), I=acc(pr["indices"])[:, 0].reshape(-1, 3),
            T=np.array(nd.get("translation", [0, 0, 0]), float))
    return parts, tex


# --- Kamera und Szene ------------------------------------------------------------------------------------------------
class Cam:
    def __init__(self, eye, aim, W, H):
        self.eye, self.W, self.H = np.array(eye, float), W, H
        self.fwd = np.array(aim, float) - self.eye
        self.fwd /= np.linalg.norm(self.fwd)
        self.right = np.cross(self.fwd, [0, 1, 0])
        self.right /= np.linalg.norm(self.right)
        self.up = np.cross(self.right, self.fwd)
        # Versatz des Ausschnitts zur 854 x 480 Mitte (fuer das Punktmuster der Koernung)
        self.ox, self.oy = (854 - W) // 2, (480 - H) // 2
        ys, xs = np.mgrid[0:H, 0:W]
        self.thr = BAYER[(ys + self.oy) % 4, (xs + self.ox) % 4]
        self.ys, self.xs = ys, xs

    def rays(self):
        u = (self.xs + 0.5 - self.W / 2) / FOV_F
        v = -(self.ys + 0.5 - self.H / 2) / FOV_F
        return self.fwd + self.right * u[..., None] + self.up * v[..., None]

    def to_screen(self, P):
        d = np.asarray(P, float) - self.eye
        zc = d @ self.fwd
        zs = np.maximum(zc, 1e-4)
        return self.W / 2 + FOV_F * (d @ self.right) / zs, self.H / 2 - FOV_F * (d @ self.up) / zs, zc


def hash2(x, y, seed):
    h = (int(x) * 374761393 + int(y) * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0


def background(cam, wall_z, light_fn):
    """Boden (y=0) und Rueckwand als Strahlschnitt, Steinreihe, Laterne, Nebel. Liefert Farbe, Tiefe, Punkte, Bodenmaske."""
    d = cam.rays()
    with np.errstate(divide="ignore", invalid="ignore"):
        tf = np.where(d[..., 1] < -1e-6, -cam.eye[1] / d[..., 1], np.inf)
        tw = np.where(d[..., 2] < -1e-6, (wall_z - cam.eye[2]) / d[..., 2], np.inf)
    floor = tf < tw
    t = np.where(floor, tf, tw)
    P = cam.eye + d * t[..., None]
    N = np.where(floor[..., None], np.array([0, 1.0, 0]), np.array([0, 0, 1.0]))
    u = P[..., 0]
    v = np.where(floor, P[..., 2], P[..., 1])
    cu, cv = np.floor(u * 4).astype(np.int64), np.floor(v * 4).astype(np.int64)
    h = ((cu * 73856093) ^ (cv * 19349663)) & 0xFFFF
    var = (h % 7) / 7.0
    idx = np.where(floor, 3 + np.floor(var * 3), 4 + np.floor(var * 3)).astype(int)
    fu, fv = u % 1.0, np.where(floor, v % 1.0, (v % 0.5) * 2)
    idx = np.where((fu < 0.04) | (fv < 0.04), 1, idx)
    base = np.array(STEIN)[idx]
    dist = t * np.linalg.norm(d, axis=-1)
    lantern = 1 - 0.65 * np.minimum(dist / 18.2, 1)
    amb = np.where(floor, 0.62, 0.52)[..., None]
    col = base * light_fn(P, N, lantern[..., None] * amb)
    fog = np.clip((dist - 3.25) / (18.2 - 3.25), 0, 1)
    fog = fog * fog * (3 - 2 * fog)
    col = col * (1 - fog[..., None]) + FOG * fog[..., None]
    return col, t, P, floor


def raster(cam, col, zb, V, UV, I, tex, light_fn, base_amb=0.9, flat=None, emissive=None, ymin=None):
    """Dreiecke in col/zb zeichnen (Tiefentest, perspektivisch richtige UV). V: Eckpunkte in Weltkoordinaten."""
    sx, sy, zc = cam.to_screen(V)
    W, H = cam.W, cam.H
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
        if flat is None or ymin is not None:
            P = b0[..., None] * V[a] + b1[..., None] * V[b] + b2[..., None] * V[c]
            if ymin is not None:
                ok &= P[..., 1] > ymin
        if not ok.any():
            continue
        if flat is not None:
            rgb = np.broadcast_to(flat, ok.shape + (3,))
        else:
            n = np.cross(V[b] - V[a], V[c] - V[a])
            ln = np.linalg.norm(n)
            if ln < 1e-12:
                continue
            n = n / ln
            if n @ (cam.eye - V[a]) < 0:
                n = -n
            uv = b0[..., None] * UV[a] + b1[..., None] * UV[b] + b2[..., None] * UV[c]
            th, tw_ = tex.shape[:2]
            rgb = tex[np.clip((uv[..., 1] * th).astype(int), 0, th - 1), np.clip((uv[..., 0] * tw_).astype(int), 0, tw_ - 1)]
            dpt = np.linalg.norm(P - cam.eye, axis=-1)
            lant = (1 - 0.65 * np.minimum(dpt / 18.2, 1))[..., None] * base_amb
            rgb = rgb * light_fn(P, n, lant)
            if emissive is not None:
                rgb = emissive(P, rgb)
        c_view = col[ya:yb + 1, xa:xb + 1]
        c_view[ok] = rgb[ok]
        sub[ok] = z[ok]


def rot_x(V, ang, pivot):
    c, s = math.cos(ang), math.sin(ang)
    d = V - pivot
    return np.stack([d[:, 0], d[:, 1] * c + d[:, 2] * s, -d[:, 1] * s + d[:, 2] * c], 1) + pivot


def rot_y(V, ang):
    c, s = math.cos(ang), math.sin(ang)
    return np.stack([V[:, 0] * c + V[:, 2] * s, V[:, 1], -V[:, 0] * s + V[:, 2] * c], 1)


def item_world(parts, centre, spin, tilt, scale):
    """Platzhalter-Stueck (Blunderbuss, Laufachse z): um die eigene Mitte, geneigt, um die Hochachse gedreht."""
    allv = np.concatenate([p["P"] + p["T"] for p in parts.values()])
    mid = (allv.min(0) + allv.max(0)) / 2
    ct, st = math.cos(tilt), math.sin(tilt)
    out = {}
    for k, p in parts.items():
        v = (p["P"] + p["T"] - mid) * scale
        v = np.stack([v[:, 0], v[:, 1] * ct - v[:, 2] * st, v[:, 1] * st + v[:, 2] * ct], 1)
        out[k] = rot_y(v, spin) + centre
    return out


# --- Beleuchtung durch das Stufenlicht ----------------------------------------------------------------------------------
def make_light(tier, lpos, strength):
    """Funktion (P, N, Laterne*amb) -> Mehrfaches der Texturfarbe: Laterne plus farbiges Punktlicht aus der Kiste."""
    col = tier["main"] / 255.0

    def fn(P, N, lant):
        if strength <= 0:
            return lant
        v = lpos - P
        d = np.linalg.norm(v, axis=-1)
        att = np.clip(1 - d / tier["R"], 0, 1) ** 1.6
        inc = np.clip(np.einsum("...i,...i->...", N, v) / np.maximum(d, 1e-6), 0, 1) * 0.65 + 0.35
        return lant + col * (att * inc * strength * 1.5)[..., None]
    return fn


def quantize(img, cam):
    q = np.clip(np.floor(np.clip(img / 255.0, 0, 1) * 31 + cam.thr[..., None]), 0, 31) / 31 * 255
    return np.rint(q).astype(np.int64)


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


# --- Licht-Szene: Kiste oeffnet, Stueck steigt auf --------------------------------------------------------------------------
CHEST_C = np.array([0.0, 0.0, -1.8])
OPENING = CHEST_C + np.array([0.0, 0.46, 0.0])
_assets = None


def assets():
    global _assets
    if _assets is None:
        _assets = (load_glb(KISTE), load_glb(ITEM))
    return _assets


def lid_angle(t):
    return math.radians(112) * smooth(t / 0.5)


def item_pose(tier, t):
    D = tier["D"]
    rise = smooth((t - 0.55 * D) / (0.45 * D))
    y = 0.50 + rise * 0.68 + (0.03 * math.sin(2 * math.pi * (t - D) / 2.6) if t > D else 0)
    return np.array([0.0, y, -1.8]), 2 * math.pi * t / 5.2, rise


def render_light(cam, tier, t, fx=True, stats=None):
    (chest, ctex), (item, itex) = assets()
    D = tier["D"]
    build = smooth(t / D) if fx else 0.0
    opened = smooth((t - 0.1) / 0.5)
    beat = 1.0
    if tier["beat"] and fx:
        ph = (t / 1.2) % 1.0
        beat = 1 + 0.35 * (math.exp(-((ph - 0.08) / 0.05) ** 2) + 0.7 * math.exp(-((ph - 0.30) / 0.06) ** 2))
    flick = 1 + 0.08 * math.sin(2 * math.pi * t * 7.0) * build if (tier["ring"] and fx) else 1.0
    S = tier["S"] * (0.12 + 0.88 * build) * opened * beat * flick if fx else 0.0
    lpos = OPENING + np.array([0, 0.25, 0.0])
    lfn = make_light(tier, lpos, S)
    col, zb, Pw, floor = background(cam, -3.4, lfn)
    zb = zb.copy()
    # Ringe auf dem Boden (Legendary 1, Vampiric 2): harte Kreisringe, am Bildpunkt gerastert
    if tier["ring"] and fx and t > 0.3:
        dd = np.hypot(Pw[..., 0] - CHEST_C[0], Pw[..., 2] - CHEST_C[2])
        for k in range(tier["ring"]):
            ph = ((t - 0.3) / 1.1 + k / tier["ring"]) % 1.0
            r = 0.45 + ph * 1.05
            on = floor & (np.abs(dd - r) < 0.035 + 0.02 * (1 - ph)) & ((1 - ph) * build > cam.thr * 0.9)
            col[on] = tier["bright"] if ph < 0.5 else tier["main"]
    # Kiste: der Deckel dreht um das Scharnier hinten
    for nm in ("base", "lid", "lock"):
        part = chest[nm]
        V = part["P"] + part["T"]
        if nm == "lid":
            V = rot_x(V, lid_angle(t), part["T"])
        raster(cam, col, zb, V + CHEST_C, part["UV"], part["I"], ctex, lfn)
    # Licht aus der Kiste: leuchtende Flaeche in der Oeffnung (harte Pixel im Punktmuster), waechst mit dem Aufbau
    if fx and opened > 0.05:
        quad = OPENING + np.array([[-0.40, 0, -0.26], [0.40, 0, -0.26], [0.40, 0, 0.26], [-0.40, 0, 0.26]])
        qx, qy, qz = cam.to_screen(quad)
        crs = []
        for i in range(4):
            j = (i + 1) % 4
            crs.append((qx[j] - qx[i]) * (cam.ys + 0.5 - qy[i]) - (qy[j] - qy[i]) * (cam.xs + 0.5 - qx[i]))
        inq = np.all([c <= 0 for c in crs], 0) | np.all([c >= 0 for c in crs], 0)
        dens = (0.30 + 0.65 * build) * opened
        on = inq & (zb > qz.mean() - 0.06) & (dens > cam.thr)
        col[on] = tier["bright"]
    sx0, sy0, _ = cam.to_screen(OPENING[None])
    ox, oy = float(sx0[0]), float(sy0[0])
    # Strahlen: Keile nach oben, am Bildpunkt gerasterte Dichte, laenger und mehr von Stufe zu Stufe
    beam_px = 0
    if fx and tier["beams"] and opened > 0.3:
        n = tier["beams"]
        for i in range(n):
            frac = 0 if n == 1 else (i / (n - 1) - 0.5) * 2
            sway = math.radians(6) * math.sin(2 * math.pi * t / 2.4 + i * 1.7) if tier["ring"] else 0.0
            ang = frac * math.radians(36) + sway
            dx, dy = math.sin(ang), -math.cos(ang)
            length = (80 + 12 * (i % 3) + 8 * n) * smooth(build * 1.2)
            if length < 6:
                continue
            rx, ry = cam.xs + 0.5 - ox, cam.ys + 0.5 - oy
            s_ = rx * dx + ry * dy
            lat = np.abs(-rx * dy + ry * dx)
            w0 = 6.0 + 1.2 * n ** 0.5
            inside = (s_ > 0) & (s_ < length) & (lat < w0 * (1 - s_ / length) + 0.4)
            dens = np.where(inside, (1 - s_ / length) * (0.95 if i % 2 == 0 else 0.7), 0)
            on = dens > cam.thr
            core = on & (lat < 0.5 * w0 * (1 - s_ / length))
            col[on] = tier["main"]
            col[core] = tier["bright"]
            beam_px += int(on.sum())
    # Stueck
    cen, spin, rise = item_pose(tier, t)
    if t > 0.55 * D:
        parts = item_world(item, cen, spin, math.radians(35), 1.7)
        k = round((1 - math.cos(2 * math.pi * t / 1.73)) / 2 * 7) / 7
        glow = (0.20 + 0.50 * k) * (0.35 + 0.65 * build) if fx else 0.0

        def emi(P, rgb):
            return rgb * (1 - glow) + tier["main"] * glow
        for nm, p in parts.items():
            raster(cam, col, zb, p, item[nm]["UV"], item[nm]["I"], itex, lfn, emissive=emi, ymin=0.30)
    # Funken: harte Quadrate, steigen aus der Oeffnung, Farbe nach Alter (hell, Hauptfarbe, dunkel)
    nsp = 0
    if fx and tier["sparks"]:
        rng = np.random.default_rng(1309 + tier["sparks"])
        sp = rng.uniform(0, 1, (tier["sparks"], 6))
        for j in range(tier["sparks"]):
            life = 1.1 + 0.5 * sp[j, 0]
            age = ((t - 0.3 * D) * 0.9 + sp[j, 1] * life) % life
            if t < 0.35 * D or sp[j, 2] > build:
                continue
            f = age / life
            if f > 0.9 and (j % 2):
                continue
            x = OPENING[0] + (sp[j, 3] - 0.5) * 0.7 + (sp[j, 4] - 0.5) * 0.25 * f
            z = OPENING[2] + (sp[j, 5] - 0.5) * 0.4
            y = OPENING[1] + 0.05 + (0.55 + 0.5 * sp[j, 0]) * age - 0.15 * age * age
            px_, py_, zz = cam.to_screen(np.array([[x, y, z]]))
            size = tier["spx"]
            c = tier["bright"] if f < 0.4 else (tier["main"] if f < 0.75 else tier["dark"])
            x0, y0 = int(round(px_[0] - size / 2)), int(round(py_[0] - size / 2))
            xa, xb, ya, yb = max(x0, 0), min(x0 + size, cam.W), max(y0, 0), min(y0 + size, cam.H)
            if xb > xa and yb > ya:
                cx_, cy_ = min(max(int(px_[0]), 0), cam.W - 1), min(max(int(py_[0]), 0), cam.H - 1)
                if zb[cy_, cx_] > zz[0] - 0.02:
                    col[ya:yb, xa:xb] = c
                    nsp += 1
    # Tropfen (nur Vampiric): dunkelrote Quadrate, die vom Stueck zurueck in die Kiste fallen
    if fx and tier["drops"] and build > 0.6 and t > 0.55 * D:
        for j in range(tier["drops"]):
            ph = (t * 0.8 + j / tier["drops"]) % 1.0
            x = cen[0] + (j - 1.5) * 0.06
            y = cen[1] - 0.12 - ph * (cen[1] - 0.5 - 0.12)
            px_, py_, _ = cam.to_screen(np.array([[x, y, -1.8 + 0.05 * (j % 2)]]))
            x0, y0 = int(round(px_[0] - 1)), int(round(py_[0] - 1))
            if 0 <= x0 < cam.W - 3 and 0 <= y0 < cam.H - 4:
                col[y0:y0 + 4, x0:x0 + 3] = tier["ramp"][3]
                nsp += 1
    if stats is not None:
        stats.update(beam_px=beam_px, sparks_drawn=nsp, S=S)
    return quantize(col, cam)


# --- 3x5-Schrift fuer Beschriftungen --------------------------------------------------------------------------------------
G = {
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110", "E": "111100110100111",
    "F": "111100110100100", "G": "011100101101011", "H": "101101111101101", "I": "111010010010111", "J": "001001001101010",
    "K": "101101110101101", "L": "100100100100111", "M": "101111111101101", "N": "110101101101101", "O": "010101101101010",
    "P": "110101110100100", "Q": "010101101111011", "R": "110101110101101", "S": "011100010001110", "T": "111010010010010",
    "U": "101101101101111", "V": "101101101101010", "W": "101101111111101", "X": "101101010101101", "Y": "101101010010010",
    "Z": "111001010100111", "0": "111101101101111", "1": "010110010010111", "2": "110001010100111", "3": "110001010001110",
    "4": "101101111001001", "5": "111100110001110", "6": "011100111101111", "7": "111001010010010", "8": "111101111101111",
    "9": "111101111001110", ".": "000000000000010", ",": "000000000010100", "-": "000000111000000", ":": "000010000010000",
    "/": "001001010100100", " ": "000000000000000", "(": "010100100100010", ")": "010001001001010", "=": "000111000111000",
    "+": "000010111010000",
}


def label(img, s, row, col, scale, colour):
    for ch in s.upper():
        g = G.get(ch, G[" "])
        for i, bit in enumerate(g):
            if bit == "1":
                y, x = row + (i // 3) * scale, col + (i % 3) * scale
                img[y:y + scale, x:x + scale] = colour
        col += 4 * scale


INK = STEIN[13]
BG = FOG


def light_all(out_dir):
    W, H = 230, 270
    cam = Cam([0, 1.6, 0], [0, 0.88, -1.8], W, H)
    FPS, T = 20, 4.0
    n = int(T * FPS)
    allframes = [[] for _ in TIERS]
    stats = {}
    lum = lambda a: (a * LUMA).sum(-1)
    no_fx = None
    for ti, tier in enumerate(TIERS):
        st_final = {}
        for i in range(n):
            st = {}
            allframes[ti].append(render_light(cam, tier, i / FPS, True, st))
            if abs(i / FPS - (tier["D"] + 0.5)) < 0.5 / FPS:
                st_final = st
        tm = tier["D"] + 0.5     # Messung: 0,5 s nach Ende des Aufbaus, Stueck schwebt
        with_fx = render_light(cam, tier, tm, True, {})
        no_fx = render_light(cam, tier, tm, False, {})
        light_only = render_light(cam, dict(tier, beams=0, sparks=0, ring=0, drops=0), tm, True, {})
        dl, dl_light = lum(with_fx) - lum(no_fx), lum(light_only) - lum(no_fx)
        stats[tier["key"]] = dict(
            name=tier["name"], dauer_s=tier["D"], dauer_ticks=int(round(tier["D"] * 60)), staerke=tier["S"], radius_m=tier["R"],
            strahlen=tier["beams"], funken=tier["sparks"], funken_px=tier["spx"], ringe=tier["ring"], tropfen=tier["drops"],
            hauptfarbe=[int(x) for x in tier["main"]], hellfarbe=[int(x) for x in tier["bright"]],
            mittlere_helligkeit_mit=round(float(lum(with_fx).mean()), 1), mittlere_helligkeit_ohne=round(float(lum(no_fx).mean()), 1),
            gewinn_nur_licht=round(float(dl_light.mean()), 1), gewinn_gesamt=round(float(dl.mean()), 1),
            flaeche_effekt_prozent=round(float((np.abs(dl) > 24).mean() * 100), 1),
            strahlen_px=st_final.get("beam_px", 0), funken_und_tropfen_gezeichnet=st_final.get("sparks_drawn", 0))
        print(tier["name"], stats[tier["key"]], flush=True)
    # Vergleichs-GIF: fuenf Felder nebeneinander, gleiche Uhr
    head = 14
    gif = []
    for i in range(n):
        row = np.tile(BG, (H + head, 5 * (W + 2) + 2, 1))
        for ti, tier in enumerate(TIERS):
            x = 2 + ti * (W + 2)
            row[head:, x:x + W] = allframes[ti][i]
            label(row, f"{ti + 1} {tier['name']} {tier['D']:.1f}S", 4, x + 2, 1, tier["bright"])
        gif.append(np.rint(row).astype(np.uint8))
    F.save_gif(gif, os.path.join(out_dir, "stufenlicht-fuenf-stufen.gif"), 100 // FPS)
    # Uebersicht: je Stufe sechs Zeitpunkte
    rows = []
    for ti, tier in enumerate(TIERS):
        D = tier["D"]
        times = [0.25, 0.5 * D, 0.8 * D, D, D + 0.6, D + 1.4]
        r = np.tile(BG, (H + 14, len(times) * (W + 2) + 2, 1))
        for k, tm in enumerate(times):
            r[14:, 2 + k * (W + 2):2 + k * (W + 2) + W] = allframes[ti][min(int(round(tm * FPS)), n - 1)]
            label(r, f"{ti + 1} {tier['name']}  T={tm:.2f} S", 4, 4 + k * (W + 2), 1, INK)
        rows.append(r)
    F.save_png(np.concatenate(rows, 0), os.path.join(out_dir, "stufenlicht-uebersicht.png"))
    # Schwebend: alle fuenf nebeneinander im Endzustand
    fin = np.tile(BG, (H + 14, 5 * (W + 2) + 2, 1))
    for ti, tier in enumerate(TIERS):
        fin[14:, 2 + ti * (W + 2):2 + ti * (W + 2) + W] = render_light(cam, tier, tier["D"] + 0.9, True, {})
        label(fin, f"{ti + 1} {tier['name']}  SCHWEBEND", 4, 4 + ti * (W + 2), 1, INK)
    F.save_png(fin, os.path.join(out_dir, "stufenlicht-schwebend.png"))
    # Lesbarkeit: Hauptfarbe gegen das Bild ohne Effekt, und die Farben gegeneinander
    wallc = no_fx.reshape(-1, 3).mean(0)
    lumv = lambda c: float((np.array(c) * LUMA).sum())
    stats["_lesbarkeit"] = dict(
        bild_ohne_effekt_mittel=[round(float(x), 1) for x in wallc],
        helligkeitsverhaeltnis_hauptfarbe_zu_bild={t["name"]: round((lumv(t["main"]) + 8) / (lumv(wallc) + 8), 2) for t in TIERS},
        rgb_abstand_nachbarstufen={f"{a['name']}-{b['name']}": round(float(np.linalg.norm(a["main"] - b["main"]))) for a, b in zip(TIERS, TIERS[1:])})
    return stats


# --- Scherben --------------------------------------------------------------------------------------------------------------
SW, SH = 300, 300
SCAM = Cam([0, 1.6, 0], [0, 1.45, -1.3], SW, SH)
SCEN = np.array([0.0, 1.45, -1.3])
FPS_S, T_S = 30, 2.8
T_CRACK, T_BURST = 1.15, 1.45
W0_SPIN = 2 * math.pi / 3.0


def spin_angle(t):
    """Dreht sich in 3 s einmal, bremst ab 0,75 s linear bis zum Platzen auf 0 (Spannung), danach langsamer weiter."""
    if t < 0.75:
        return W0_SPIN * t
    L = T_BURST - 0.75
    tau = min(t - 0.75, L)
    ang = W0_SPIN * 0.75 + W0_SPIN * (tau - tau * tau / (2 * L))
    return ang + (W0_SPIN * 0.55 * (t - T_BURST) if t > T_BURST else 0.0)


def silhouette(item, parts_w):
    zb = np.full((SH, SW), np.inf)
    col = np.zeros((SH, SW, 3))
    for nm, v in parts_w.items():
        raster(SCAM, col, zb, v, item[nm]["UV"], item[nm]["I"], None, None, flat=np.ones(3))
    return np.isfinite(zb)


def farthest_seeds(mask, n, rng):
    ys, xs = np.nonzero(mask)
    pts = np.stack([xs, ys], 1).astype(float)
    seeds = [pts[rng.integers(len(pts))]]
    dmin = np.linalg.norm(pts - seeds[0], axis=1)
    for _ in range(n - 1):
        cand = rng.integers(len(pts), size=400)
        j = cand[np.argmax(dmin[cand])]
        seeds.append(pts[j])
        dmin = np.minimum(dmin, np.linalg.norm(pts - pts[j], axis=1))
    return np.array(seeds)


def edges_top_left(m_self, w=1):
    """Randpunkte oben und links, w Bildpunkte breit."""
    out = np.zeros_like(m_self)
    for k in range(1, w + 1):
        up = np.zeros_like(m_self)
        lf = np.zeros_like(m_self)
        up[k:] = m_self[:-k]
        lf[:, k:] = m_self[:, :-k]
        out |= m_self & (~up | ~lf)
    return out


def edges_top_left_alt(m_self):
    """Randpunkte oben und links (Licht von links oben)."""
    up = np.zeros_like(m_self)
    lf = np.zeros_like(m_self)
    up[1:] = m_self[:-1]
    lf[:, 1:] = m_self[:, :-1]
    return m_self & (~up | ~lf)


R1 = dict(scale=2.1, rim=11, rim_w=1, crack=12, crack_w=1, hot=False, crop=(20, 280), prefix='')
R2 = dict(scale=2.1, rim=14, rim_w=2, crack=14, crack_w=2, hot=True, crop=(20, 280), prefix='r2_')


def scherben_variant(name, nshards, speed, omega, grav, life, grow, out_dir, o=None):
    o = dict(R1, **(o or {}))
    rng = np.random.default_rng(1309 + nshards)
    _, (item, itex) = assets()
    tier = TIERS[2]
    lpos = SCEN + np.array([0, 0.0, 0.4])
    noise = np.array([[hash2(x, y, 3) for x in range(SW)] for y in range(SH)])
    dark_a, dark_b = STEIN[0], STEIN[1] * 0.75       # zwei Schwarztoene der Zellen
    frames, stats = [], {}
    labels = None
    shard_info = None
    for i in range(int(T_S * FPS_S)):
        t = i / FPS_S
        parts_w = item_world(item, SCEN, spin_angle(t), math.radians(18), o['scale'])
        mask = silhouette(item, parts_w)
        revealed = t >= T_BURST
        k_gl, S = 0.0, 0.0
        if revealed:
            tr = t - T_BURST
            k_gl = max(0.0, 1.0 - tr / 0.5) * 0.45 + 0.10 + 0.25 * (1 - math.cos(2 * math.pi * tr / 1.73)) / 2
            S = tier["S"] * (0.4 * smooth(tr / 0.2) + 0.6 * (1 - smooth(tr / 1.2)) * smooth(tr / 0.05))
        lfn = make_light(tier, lpos, S)
        col, zb, _, _ = background(SCAM, -2.6, lfn)
        zb = zb.copy()
        if revealed:
            def emi(P, rgb, g=k_gl):
                return rgb * (1 - g) + tier["main"] * g
            for nm, v in parts_w.items():
                raster(SCAM, col, zb, v, item[nm]["UV"], item[nm]["I"], itex, lfn, emissive=emi)
            # Aufblitzen der Wand im Moment des Platzens: drei Bilder, hartes Punktmuster
            if t < T_BURST + 3 / FPS_S:
                gl = 1 - (t - T_BURST) / (3 / FPS_S)
                flash = (gl * 0.6 * np.clip(1 - np.hypot(SCAM.xs - SW / 2, SCAM.ys - SH / 2) / 150, 0, 1) > SCAM.thr) & ~mask
                col = np.where(flash[..., None], np.maximum(col, STEIN[7]), col)
        if labels is None:
            bmask = silhouette(item, item_world(item, SCEN, spin_angle(T_BURST), math.radians(18), o['scale']))
            seeds = farthest_seeds(bmask, nshards, rng)
            yy, xx = np.nonzero(bmask)
            d = (xx[:, None] - seeds[None, :, 0]) ** 2 + (yy[:, None] - seeds[None, :, 1]) ** 2
            labels = np.full((SH, SW), -1, np.int16)
            labels[yy, xx] = np.argmin(d, 1)
        if not revealed:
            # Filter: schwarzer Schattenriss mit hellem Rand oben/links, Zellen in zwei Schwarztoenen; Risse ab T_CRACK
            tone_b = (labels >= 0) & (((labels.astype(int) * 7 + 3) % 3) == 0)
            fcol = np.where(tone_b[..., None], dark_b, dark_a)
            fcol = np.where(edges_top_left(mask, o['rim_w'])[..., None], STEIN[o['rim']], fcol)
            if t >= T_CRACK:
                prog = (t - T_CRACK) / (T_BURST - T_CRACK)
                bord = np.zeros_like(mask)
                a = labels
                bord[:-1] |= (a[:-1] != a[1:]) & (a[:-1] >= 0) & (a[1:] >= 0)
                bord[:, :-1] |= (a[:, :-1] != a[:, 1:]) & (a[:, :-1] >= 0) & (a[:, 1:] >= 0)
                if o['crack_w'] > 1:
                    b2 = bord.copy()
                    b2[1:] |= bord[:-1]
                    b2[:, 1:] |= bord[:, :-1]
                    bord = b2 & mask
                cc = np.array(tier['bright']) if (o['hot'] and prog > 0.6) else STEIN[o['crack']]
                fcol = np.where((bord & (noise < prog))[..., None], cc, fcol)
            col = np.where(mask[..., None], fcol, col)
        else:
            tau = t - T_BURST
            if shard_info is None:
                shard_info = []
                lab = labels
                cy0, cx0 = [v.mean() for v in np.nonzero(lab >= 0)]
                for k in range(nshards):
                    m = lab == k
                    if not m.any():
                        shard_info.append(None)
                        continue
                    yy, xx = np.nonzero(m)
                    cx, cy = xx.mean(), yy.mean()
                    dvec = np.array([cx - cx0, cy - cy0]) + rng.normal(0, 6, 2)
                    nv = np.linalg.norm(dvec)
                    dvec = dvec / nv if nv > 1e-6 else np.array([0.0, -1.0])
                    shard_info.append(dict(
                        m=m, rim=edges_top_left(m, o['rim_w']), c=(cx, cy), size=math.hypot(xx.max() - xx.min(), yy.max() - yy.min()),
                        v=dvec * speed * rng.uniform(0.7, 1.3), w=omega * rng.uniform(-1, 1), area=int(m.sum()),
                        tone=((k * 7 + 3) % 3) == 0))
                areas = [s_["area"] for s_ in shard_info if s_]
                stats.update(scherben_zahl=len(areas), flaeche_mittel_px=round(float(np.mean(areas)), 1), flaeche_min_px=int(min(areas)),
                             flaeche_max_px=int(max(areas)), silhouette_px=int(sum(areas)),
                             kante_mittel_px=round(float(np.mean([s_["size"] for s_ in shard_info if s_])), 1))
            if tau < life:
                f = tau / life
                layer = np.zeros((SH, SW, 3))
                lay_on = np.zeros((SH, SW), bool)
                for s_ in shard_info:
                    if s_ is None:
                        continue
                    cx, cy = s_["c"]
                    th = s_["w"] * tau
                    sc = 1 + grow * f
                    dx = s_["v"][0] * tau
                    dy = s_["v"][1] * tau + 0.5 * grav * tau * tau
                    r = s_["size"] * sc + 3
                    ax, bx = int(max(0, cx + dx - r)), int(min(SW, cx + dx + r + 1))
                    ay, by = int(max(0, cy + dy - r)), int(min(SH, cy + dy + r + 1))
                    if bx <= ax or by <= ay:
                        continue
                    gy, gx = np.mgrid[ay:by, ax:bx]
                    ox_, oy_ = (gx + 0.5 - cx - dx) / sc, (gy + 0.5 - cy - dy) / sc
                    c, s = math.cos(-th), math.sin(-th)
                    srcx = np.floor(cx + c * ox_ - s * oy_).astype(int)
                    srcy = np.floor(cy + s * ox_ + c * oy_).astype(int)
                    okb = (srcx >= 0) & (srcx < SW) & (srcy >= 0) & (srcy < SH)
                    srcx, srcy = np.clip(srcx, 0, SW - 1), np.clip(srcy, 0, SH - 1)
                    keep = (1 - max(0.0, (f - 0.7) / 0.3)) > SCAM.thr[ay:by, ax:bx]     # Verschwinden am Ende: hartes Punktmuster
                    hit = okb & s_["m"][srcy, srcx] & keep
                    colr = np.where(s_["rim"][srcy, srcx][..., None], STEIN[o['rim']], dark_b if s_["tone"] else dark_a)
                    layer[ay:by, ax:bx][hit] = colr[hit]
                    lay_on[ay:by, ax:bx] |= hit
                col = np.where(lay_on[..., None], layer, col)
        frames.append(quantize(col, SCAM))
    stats.update(dauer_gesamt_s=T_S, dauer_ticks=int(round(T_S * 60)), platzen_bei_s=T_BURST, risse_ab_s=T_CRACK,
                 lebensdauer_scherben_s=life, lebensdauer_ticks=int(round(life * 60)))
    # Dateien: GIF (zweifach vergroessert), Uebersicht
    up2 = [np.repeat(np.repeat(f.astype(np.uint8), 2, 0), 2, 1) for f in frames]
    F.save_gif(up2, os.path.join(out_dir, f"{o['prefix']}scherben-{name}.gif"), 100 // FPS_S)
    picks = [0.0, 0.9, 1.25, 1.40, 1.50, 1.60, 1.75, 1.95, 2.3, 2.75]
    cells = [frames[min(int(round(p * FPS_S)), len(frames) - 1)][o['crop'][0]:o['crop'][1], o['crop'][0]:o['crop'][1]] for p in picks]
    w = cells[0].shape[1]
    sheet = np.tile(BG, (cells[0].shape[0] + 14, len(cells) * (w + 2) + 2, 1))
    for k, c in enumerate(cells):
        sheet[14:, 2 + k * (w + 2):2 + k * (w + 2) + w] = c
        label(sheet, f"{name[:1].upper()} T={picks[k]:.2f}", 4, 4 + k * (w + 2), 1, INK)
    F.save_png(sheet, os.path.join(out_dir, f"{o['prefix']}scherben-{name}-uebersicht.png"))
    # Messung: Rand gegen das Gewoelbe (Bild kurz vor den Rissen), Risse kurz vor dem Platzen
    lumf = lambda a: (np.array(a, float) * LUMA).sum(-1)
    fr0 = frames[int(1.0 * FPS_S)]
    m0 = silhouette(item, item_world(item, SCEN, spin_angle(1.0), math.radians(18), o['scale']))
    rim0 = edges_top_left(m0, o['rim_w'])
    ring = np.zeros_like(m0)
    from_far = m0.copy()
    for _ in range(6):
        d = from_far.copy(); d[1:] |= from_far[:-1]; d[:-1] |= from_far[1:]; d[:, 1:] |= from_far[:, :-1]; d[:, :-1] |= from_far[:, 1:]; from_far = d
    ring = from_far & ~m0
    lw, lr = float(lumf(fr0[ring]).mean()), float(lumf(fr0[rim0]).mean())
    stats.update(rand_px=int(rim0.sum()), rand_helligkeit=round(lr, 1), gewoelbe_helligkeit_nahe=round(lw, 1),
                 rand_zu_gewoelbe=round((lr + 8) / (lw + 8), 2), rand_abstand=round(lr - lw, 1))
    fr1 = frames[int((T_BURST - 1.5 / FPS_S) * FPS_S + 1)]
    m1 = silhouette(item, item_world(item, SCEN, spin_angle(T_BURST - 1.5 / FPS_S), math.radians(18), o['scale']))
    inner = m1 & ~edges_top_left(m1, 3)
    ys_, xs_ = np.nonzero(inner)
    lumi = lumf(fr1)
    base = lumf(np.array(dark_a)[None]) [0]
    crack_px = inner & (lumi > base + 25)
    stats.update(risse_px=int(crack_px.sum()), risse_anteil_prozent_der_flaeche=round(float(crack_px.sum() / max(inner.sum(), 1) * 100), 2),
                 risse_helligkeit=round(float(lumi[crack_px].mean()) if crack_px.any() else 0.0, 1), flaeche_helligkeit=round(float(lumi[inner & ~crack_px].mean()), 1))
    stats["_frames"] = frames
    stats["_sil_px"] = int(m0.sum())
    return stats


A_ARGS = (9, 95.0, 2.6, 300.0, 1.0, 0.40)


def scherben_r2(out_dir):
    """Variante A (angenommen): Runde 1 gegen Runde 2 (Risse und Rand), dazu Spielgroesse; B bleibt als Option in kiste_effekte.py."""
    res = {}
    r1 = scherben_variant("a-grosse-splitter", *A_ARGS, out_dir, dict(R1, prefix="r1neu_"))
    r2 = scherben_variant("a-grosse-splitter", *A_ARGS, out_dir, R2)
    # Spielgroesse: Stueck wie ueber der Kiste (Massstab 1,7 in 2,2 m gegenueber 2,1 in 1,3 m hier = 0,48), Ausschnitt halb so gross
    r3 = scherben_variant("a-spielgroesse", *A_ARGS, out_dir, dict(R2, scale=1.0, crop=(70, 230), prefix="r2_"))
    for k, v in (("A_runde1", r1), ("A_runde2", r2), ("A_runde2_spielgroesse", r3)):
        res[k] = {a: b for a, b in v.items() if not a.startswith("_")}
        print("SCHERBEN", k, res[k], flush=True)
    # Nebeneinander: drei Zeilen (Runde 1, Runde 2, Runde 2 in Spielgroesse), gleiche Zeitpunkte
    picks = [0.9, 1.25, 1.40, 1.50, 1.60, 1.75, 1.95]
    def row(v, name, c0, c1, up):
        cells = [np.repeat(np.repeat(v["_frames"][int(round(p * FPS_S))][c0:c1, c0:c1], up, 0), up, 1) for p in picks]
        w = cells[0].shape[1]
        r = np.tile(BG, (cells[0].shape[0] + 14, len(cells) * (w + 2) + 2, 1))
        for k, c in enumerate(cells):
            r[14:, 2 + k * (w + 2):2 + k * (w + 2) + w] = c
            label(r, f"{name} T={picks[k]:.2f}", 4, 4 + k * (w + 2), 1, INK)
        return r
    rows = [row(r1, "RUNDE 1", 40, 260, 1), row(r2, "RUNDE 2", 40, 260, 1), row(r3, "SPIELGROESSE (2X)", 90, 210, 2)]
    w = max(x.shape[1] for x in rows)
    rows = [np.concatenate([x, np.tile(BG, (x.shape[0], w - x.shape[1], 1))], 1) for x in rows]
    F.save_png(np.concatenate(rows, 0), os.path.join(out_dir, "r2_scherben-a-runde1-runde2.png"))
    return res


if __name__ == "__main__":
    stats = scherben_r2(HERE)
    with open(os.path.join(HERE, "r2_messwerte-scherben.json"), "w", encoding="utf8") as fh:
        json.dump(stats, fh, indent=1, ensure_ascii=False)
