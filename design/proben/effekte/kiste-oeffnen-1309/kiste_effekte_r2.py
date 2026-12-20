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


# --- Runde 2: Truhe H2 (Treibholz dunkler, Beschlaege A1), Stufenfarbe auf Boden, Wand, Oeffnung, Strahlen, Funken -----------
KISTE_R2 = os.environ.get("KISTE_GLB", r"D:\Game\.claude\worktrees\grafik-1307\design\proben\grafik\kistenmodell-1307\modelle_r3\kiste_h2_unverschlossen.glb")
LID_DEG = 65.0          # Deckel wie in r3_ansichten_h2.png
ENV_GAIN = 1.9          # Licht auf Boden und Wand
WOOD_GAIN = 0.30        # nur ein schwacher Schein auf dem Holz (Runde 1: 1,5 auf allem)

# Vampiric: hoechste Stufe ueber Flaeche (groesserer Radius), dunkleren Raum drumherum, Puls ueber den ganzen Raum,
# nach innen laufende Ringe und Tropfen; Rot bringt wenig Helligkeit, also traegt der Gegensatz hell/dunkel die Stufe.
TIERS[4].update(S=1.7, R=4.8, beams=9, sparks=22, spx=4, ring=3, drops=6, dim_end=0.42, pulse=0.75)
for _t in TIERS[:4]:
    _t.update(dim_end=1.0, pulse=0.0)

CHEST_C = np.array([0.0, 0.0, -1.8])
OPENING = CHEST_C + np.array([0.0, 0.46, 0.0])
_assets = None


def assets():
    global _assets
    if _assets is None:
        _assets = (load_glb(KISTE_R2), load_glb(ITEM))
    return _assets


def quantize(img, cam):
    q = np.clip(np.floor(np.clip(img / 255.0, 0, 1) * 31 + cam.thr[..., None]), 0, 31) / 31 * 255
    return np.rint(q).astype(np.int64)


def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def make_light(tier, lpos, strength, gain=ENV_GAIN, dim=1.0):
    """Funktion (P, N, Laterne*amb) -> Mehrfaches der Texturfarbe: (gedimmte) Laterne plus farbiges Punktlicht aus der Kiste."""
    col = tier["main"] / 255.0

    def fn(P, N, lant):
        if strength <= 0:
            return lant * dim
        v = lpos - P
        d = np.linalg.norm(v, axis=-1)
        att = np.clip(1 - d / tier["R"], 0, 1) ** 1.6
        inc = np.clip(np.einsum("...i,...i->...", N, v) / np.maximum(d, 1e-6), 0, 1) * 0.65 + 0.35
        return lant * dim + col * (att * inc * strength * gain)[..., None]
    return fn


def lid_angle(t):
    return math.radians(LID_DEG) * smooth(t / 0.5)


def item_pose(tier, t):
    D = tier["D"]
    rise = smooth((t - 0.55 * D) / (0.45 * D))
    y = 0.50 + rise * 0.68 + (0.03 * math.sin(2 * math.pi * (t - D) / 2.6) if t > D else 0)
    return np.array([0.0, y, -1.8]), 2 * math.pi * t / 5.2, rise


def draw_beams(cam, col, zb, tier, t, build, opened, stats):
    """Strahlen im Raum: schmale Dreiecke von der Oeffnung nach oben, zur Kamera gedreht, mit Tiefentest; am Bildpunkt im Punktmuster."""
    n = tier["beams"]
    px = 0
    for i in range(n):
        frac = 0 if n == 1 else (i / (n - 1) - 0.5) * 2
        sway = math.radians(6) * math.sin(2 * math.pi * t / 2.4 + i * 1.7) if tier["ring"] else 0.0
        ang = frac * math.radians(34) + sway
        tz = 0.35 * math.sin(i * 2.3)
        d = np.array([math.sin(ang), math.cos(ang), tz])
        d /= np.linalg.norm(d)
        L = (0.95 + 0.12 * (i % 3) + 0.07 * n) * smooth(build * 1.2)
        if L < 0.1:
            continue
        w = 0.07 + 0.008 * n
        base = OPENING + np.array([frac * 0.18, 0.0, 0.1 * math.sin(i * 1.9)])
        perp = np.cross(d, cam.fwd)
        perp /= np.linalg.norm(perp)
        pts = np.array([base - perp * w / 2, base + perp * w / 2, base + d * L])
        sx, sy, zc = cam.to_screen(pts)
        den = (sy[1] - sy[2]) * (sx[0] - sx[2]) + (sx[2] - sx[1]) * (sy[0] - sy[2])
        if abs(den) < 1e-9:
            continue
        px_, py_ = cam.xs + 0.5, cam.ys + 0.5
        w0 = ((sy[1] - sy[2]) * (px_ - sx[2]) + (sx[2] - sx[1]) * (py_ - sy[2])) / den
        w1 = ((sy[2] - sy[0]) * (px_ - sx[2]) + (sx[0] - sx[2]) * (py_ - sy[2])) / den
        w2 = 1 - w0 - w1
        z = w0 * zc[0] + w1 * zc[1] + w2 * zc[2]
        inside = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= 0) & (z < zb + 0.02)
        dens = np.where(inside, (1 - w2) * (0.95 if i % 2 == 0 else 0.7) + 0.08, 0)
        on = dens > cam.thr
        core = on & (np.abs(w0 - w1) < 0.5 * np.maximum(w0 + w1, 1e-6))
        col[on] = tier["main"]
        col[core] = tier["bright"]
        px += int(on.sum())
    stats["beam_px"] = px


def render_light(cam, tier, t, fx=True, stats=None):
    (chest, ctex), (item, itex) = assets()
    D = tier["D"]
    build = smooth(t / D) if fx else 0.0
    opened = smooth((t - 0.1) / 0.5)
    beat = 1.0
    if tier["beat"] and fx:
        ph = (t / 1.2) % 1.0
        beat = 1 + tier["pulse"] * (math.exp(-((ph - 0.08) / 0.05) ** 2) + 0.7 * math.exp(-((ph - 0.30) / 0.06) ** 2))
    flick = 1 + 0.08 * math.sin(2 * math.pi * t * 7.0) * build if (tier["ring"] and not tier["beat"] and fx) else 1.0
    S = tier["S"] * (0.12 + 0.88 * build) * opened * beat * flick if fx else 0.0
    dim = 1 - (1 - tier["dim_end"]) * build * opened if fx else 1.0
    lpos = OPENING + np.array([0, 0.25, 0.0])
    lenv = make_light(tier, lpos, S, ENV_GAIN, dim)
    lwood = make_light(tier, lpos, S, WOOD_GAIN, dim)
    col, zb, Pw, floor = background(cam, -3.4, lenv)
    zb = zb.copy()
    zb0 = zb.copy()
    # Ringe auf dem Boden: harte Kreisringe im Punktmuster; bei Vampiric laufen sie nach innen (zum Herzen hin)
    if tier["ring"] and fx and t > 0.3:
        dd = np.hypot(Pw[..., 0] - CHEST_C[0], Pw[..., 2] - CHEST_C[2])
        for k in range(tier["ring"]):
            ph = ((t - 0.3) / 1.1 + k / tier["ring"]) % 1.0
            r = (1.5 - ph * 1.05) if tier["beat"] else (0.45 + ph * 1.05)
            on = floor & (np.abs(dd - r) < 0.035 + 0.02 * (1 - ph)) & ((1 - ph) * build > cam.thr * 0.9)
            col[on] = tier["bright"] if ph < 0.5 else tier["main"]
    for nm in ("base", "lid", "lock"):
        part = chest[nm]
        V = part["P"] + part["T"]
        if nm == "lid":
            V = rot_x(V, lid_angle(t), part["T"])
        raster(cam, col, zb, V + CHEST_C, part["UV"], part["I"], ctex, lwood)
    env = zb == zb0          # Boden und Wand, nicht von Kiste verdeckt
    # leuchtende Oeffnung (harte Pixel im Punktmuster)
    if fx and opened > 0.05:
        quad = OPENING + np.array([[-0.40, 0, -0.26], [0.40, 0, -0.26], [0.40, 0, 0.26], [-0.40, 0, 0.26]])
        qx, qy, qz = cam.to_screen(quad)
        crs = []
        for i in range(4):
            j = (i + 1) % 4
            crs.append((qx[j] - qx[i]) * (cam.ys + 0.5 - qy[i]) - (qy[j] - qy[i]) * (cam.xs + 0.5 - qx[i]))
        inq = np.all([c <= 0 for c in crs], 0) | np.all([c >= 0 for c in crs], 0)
        dens = min(1.0, (0.30 + 0.65 * build) * opened * (0.85 + 0.15 * beat))
        on = inq & (zb > qz.mean() - 0.06) & (dens > cam.thr)
        col[on] = tier["bright"]
    bstats = {"beam_px": 0}
    if fx and tier["beams"] and opened > 0.3:
        draw_beams(cam, col, zb, tier, t, build, opened, bstats)
    cen, spin, rise = item_pose(tier, t)
    if t > 0.55 * D:
        parts = item_world(item, cen, spin, math.radians(35), 1.7)
        k = round((1 - math.cos(2 * math.pi * t / 1.73)) / 2 * 7) / 7
        glow = (0.20 + 0.50 * k) * (0.35 + 0.65 * build) if fx else 0.0

        def emi(P, rgb):
            return rgb * (1 - glow) + tier["main"] * glow
        for nm, p in parts.items():
            raster(cam, col, zb, p, item[nm]["UV"], item[nm]["I"], itex, lwood, emissive=emi, ymin=0.30)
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
    # Tropfen (Vampiric): fallen vom Stueck zurueck in die Kiste, 3 x 5 Bildpunkte
    if fx and tier["drops"] and build > 0.6 and t > 0.55 * D:
        for j in range(tier["drops"]):
            ph = (t * 0.8 + j / tier["drops"]) % 1.0
            x = cen[0] + (j - (tier["drops"] - 1) / 2) * 0.05
            y = cen[1] - 0.12 - ph * (cen[1] - 0.5 - 0.12)
            px_, py_, _ = cam.to_screen(np.array([[x, y, -1.8 + 0.05 * (j % 2)]]))
            x0, y0 = int(round(px_[0] - 1)), int(round(py_[0] - 1))
            if 0 <= x0 < cam.W - 3 and 0 <= y0 < cam.H - 5:
                col[y0:y0 + 5, x0:x0 + 3] = tier["ramp"][3]
                nsp += 1
    if stats is not None:
        stats.update(beam_px=bstats["beam_px"], sparks_drawn=nsp, S=S, env=env)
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
    envs = {}
    finals = {}
    for ti, tier in enumerate(TIERS):
        st_final = {}
        for i in range(n):
            st = {}
            allframes[ti].append(render_light(cam, tier, i / FPS, True, st))
            if abs(i / FPS - (tier["D"] + 0.5)) < 0.5 / FPS:
                st_final = st
        tm = tier["D"] + 0.5
        sf = {}
        with_fx = render_light(cam, tier, tm, True, sf)
        no_fx = render_light(cam, tier, tm, False, {})
        light_only = render_light(cam, dict(tier, beams=0, sparks=0, ring=0, drops=0), tm, True, {})
        env = sf["env"]
        envs[tier["key"]] = env
        dl, dl_light = lum(with_fx) - lum(no_fx), lum(light_only) - lum(no_fx)
        envmean = with_fx[env].mean(0)
        envlum_series = [float(lum(allframes[ti][i][envs[tier["key"]]]).mean()) for i in range(int((tier["D"] + 0.2) * FPS), n)]
        stats[tier["key"]] = dict(
            name=tier["name"], dauer_s=tier["D"], dauer_ticks=int(round(tier["D"] * 60)), staerke=tier["S"], radius_m=tier["R"],
            strahlen=tier["beams"], funken=tier["sparks"], funken_px=tier["spx"], ringe=tier["ring"], tropfen=tier["drops"],
            hauptfarbe=[int(x) for x in tier["main"]], hellfarbe=[int(x) for x in tier["bright"]],
            mittlere_helligkeit_mit=round(float(lum(with_fx).mean()), 1), mittlere_helligkeit_ohne=round(float(lum(no_fx).mean()), 1),
            gewinn_nur_licht=round(float(dl_light.mean()), 1), gewinn_gesamt=round(float(dl.mean()), 1),
            flaeche_effekt_prozent=round(float((np.abs(dl) > 24).mean() * 100), 1),
            umgebung_anteil_bild_prozent=round(float(env.mean() * 100), 1),
            umgebung_rgb_mittel=[round(float(x), 1) for x in envmean], umgebung_helligkeit=round(float(lum(with_fx[env]).mean()), 1),
            umgebung_helligkeit_min=round(min(envlum_series), 1), umgebung_helligkeit_max=round(max(envlum_series), 1),
            strahlen_px=st_final.get("beam_px", 0), funken_und_tropfen_gezeichnet=st_final.get("sparks_drawn", 0))
        print(tier["name"], {k: v for k, v in stats[tier["key"]].items() if k.startswith("umgebung") or k in ("gewinn_nur_licht", "strahlen_px")}, flush=True)
    head = 14
    gif = []
    for i in range(n):
        row = np.tile(BG, (H + head, 5 * (W + 2) + 2, 1))
        for ti, tier in enumerate(TIERS):
            x = 2 + ti * (W + 2)
            row[head:, x:x + W] = allframes[ti][i]
            label(row, f"{ti + 1} {tier['name']} {tier['D']:.1f}S", 4, x + 2, 1, tier["bright"])
        gif.append(np.rint(row).astype(np.uint8))
    F.save_gif(gif, os.path.join(out_dir, "r2_stufenlicht-fuenf-stufen.gif"), 100 // FPS)
    rows = []
    for ti, tier in enumerate(TIERS):
        D = tier["D"]
        times = [0.25, 0.5 * D, 0.8 * D, D, D + 0.6, D + 1.4]
        r = np.tile(BG, (H + 14, len(times) * (W + 2) + 2, 1))
        for k, tm in enumerate(times):
            r[14:, 2 + k * (W + 2):2 + k * (W + 2) + W] = allframes[ti][min(int(round(tm * FPS)), n - 1)]
            label(r, f"{ti + 1} {tier['name']}  T={tm:.2f} S", 4, 4 + k * (W + 2), 1, INK)
        rows.append(r)
    F.save_png(np.concatenate(rows, 0), os.path.join(out_dir, "r2_stufenlicht-uebersicht.png"))
    fin = np.tile(BG, (H + 14, 5 * (W + 2) + 2, 1))
    for ti, tier in enumerate(TIERS):
        sf = {}
        img = render_light(cam, tier, tier["D"] + 0.9, True, sf)
        finals[tier["key"]] = (img, sf["env"])
        fin[14:, 2 + ti * (W + 2):2 + ti * (W + 2) + W] = img
        label(fin, f"{ti + 1} {tier['name']}  SCHWEBEND", 4, 4 + ti * (W + 2), 1, INK)
    F.save_png(fin, os.path.join(out_dir, "r2_stufenlicht-schwebend.png"))
    # Vergleich Runde 1 (eingecheckter Endzustand) gegen Runde 2
    r1 = F.load_png_rgb(os.path.join(out_dir, "stufenlicht-schwebend.png")).astype(float)
    w = max(r1.shape[1], fin.shape[1])
    pad = lambda a: np.concatenate([a, np.tile(BG, (a.shape[0], w - a.shape[1], 1))], 1)
    ban = lambda s: (lambda b: (label(b, s, 3, 4, 2, INK), b)[1])(np.tile(BG, (14, w, 1)))
    F.save_png(np.concatenate([ban("RUNDE 1 (GOLDGELBE PLATZHALTER-KISTE, LICHT AUF ALLEM)"), pad(r1), ban("RUNDE 2 (TRUHE H2, FARBE AUF BODEN, WAND, OEFFNUNG, STRAHLEN IM RAUM)"), pad(fin)], 0),
               os.path.join(out_dir, "r2_vergleich-runde1-runde2.png"))
    # Unterscheidbarkeit im Endzustand (Umgebung = Boden und Wand, Kiste und Stueck ausgenommen)
    lumv = lambda c: float((np.array(c) * LUMA).sum())
    fm = {k: np.array(v[0], float)[v[1]].mean(0) for k, v in finals.items()}
    keys = [t["key"] for t in TIERS]
    full = {k: np.array(v[0], float).reshape(-1, 3).mean(0) for k, v in finals.items()}
    stats["_endzustand"] = dict(
        umgebung_rgb={k: [round(float(x), 1) for x in fm[k]] for k in keys},
        abstand_umgebung_nachbarstufen={f"{a}-{b}": round(float(np.linalg.norm(fm[a] - fm[b])), 1) for a, b in zip(keys, keys[1:])},
        abstand_umgebung_alle_paare={f"{a}-{b}": round(float(np.linalg.norm(fm[a] - fm[b])), 1) for i, a in enumerate(keys) for b in keys[i + 1:]},
        abstand_ganzes_bild_legendary_vampiric=round(float(np.linalg.norm(full["legendary"] - full["vampiric"])), 1),
        helligkeit_umgebung={k: round(lumv(fm[k]), 1) for k in keys},
        hauptfarbe_abstand_nachbarstufen={f"{a['name']}-{b['name']}": round(float(np.linalg.norm(a["main"] - b["main"]))) for a, b in zip(TIERS, TIERS[1:])})
    return stats


if __name__ == "__main__":
    stats = {"licht": light_all(HERE)}
    for v in stats["licht"].values():
        if isinstance(v, dict):
            v.pop("env", None)
    with open(os.path.join(HERE, "r2_messwerte-licht.json"), "w", encoding="utf8") as fh:
        json.dump(stats, fh, indent=1, ensure_ascii=False)
