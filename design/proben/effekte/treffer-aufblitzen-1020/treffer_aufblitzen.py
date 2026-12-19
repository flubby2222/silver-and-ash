"""Effekt-Probestueck: Aufblitzen einer getroffenen Figur in drei Varianten plus Ist-Stand (Silver & Ash, Issue #1020).

Das Spiel hat schon ein Aufblitzen (GhoulViews, BatViews, GormView, ModelGormView, DummyViews): die Oberflaeche der
Figur wird im Shader (`level.fs`: `mix(texture, flash.rgb, flash.a) * Vertexfarbe`) zur Blitzfarbe gemischt,
Start 1, linear auf 0 in 0,15 s (Gorm 0,12 s; Kopftreffer: Rot (230, 40, 50), 0,35 s). Die Probe zeigt den
Ist-Stand als Bezug (Zeile "IST") und drei neue Verlaeufe. Zwischen den Zeilen aendert sich nur Farbe, Staerke, Dauer
und Verlauf; Figur, Pose, Licht und Szene sind gleich.

    IST  Ist-Stand      - warmes Weiss (255, 250, 235), linear 1 -> 0 in 9 Ticks (0,15 s), Kopftreffer rot 21 Ticks
    A    Knack          - Eisen 7 (kaltes Grauweiss), 4 Ticks, volle Staerke, harte Stufen 1 / 1 / 0,6 / 0,3
    B    Leiser Schlag  - Haut/Knochen 7 (Knochenweiss), 10 Ticks, nur 70 % Staerke, Stufen 0,7 / 0,5 / 0,3 / 0,15
    C    Weiss dann Glut- 2 Ticks Eisen 7 voll, dann 8 Ticks Messing 5 mit 40 % bis 10 % (Textur bleibt lesbar)

Figuren: Ghul (assets/models/ghoul.glb), Armbrust-Skelett (crossbow_skeleton_rest.glb), Gorm (gorm.glb), jeweils im
Ruhezustand wie im Modell gespeichert (die Bewegung beim Treffer baut die Animation, nicht dieser Effekt).
Szene: Halle aus `gorm_bruellen.py` (854 x 480, 70 Grad, Augenhoehe 1,6 m, Texturen, Laterne, Nebel, 15-Bit-Koernung).
Die Figuren werden von einem kleinen Dreiecks-Rasterer (Tiefenpuffer, Texturen ohne Filter, Vertexhelligkeit wie im
Spiel, Laterne und Nebel) gezeichnet; das Blitzen folgt der Spiel-Formel.

Aufruf aus dem Repository-Wurzelverzeichnis (Blenders Python mit NumPy):

    "<Blender-Ordner>\\5.3\\python\\bin\\python.exe" design/proben/effekte/treffer-aufblitzen-1020/treffer_aufblitzen.py

Zeit in Spiel-Ticks (60 je Sekunde). Alles Zufallsfreie, jeder Lauf liefert dieselben Dateien.
"""

import importlib.util
import json
import math
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "muendungsfeuer"))
import fackel as F  # noqa: E402
import muendungsfeuer as M  # noqa: E402  (nur save_gif_delays)

_spec = importlib.util.spec_from_file_location(
    "gorm_bruellen", os.path.join(ROOT, "design", "proben", "effekte", "gorm-bruellen-1230", "gorm_bruellen.py"))
G = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(G)

W, H = F.W, F.H
TAN = F.TAN
EYE = F.EYE
MODELS = os.path.join(ROOT, "assets", "models")

# --- Blitzfarben aus der Hauptpalette -------------------------------------------------------------------------------

IST_WHITE = (255, 250, 235)                 # GhoulViews.FlashColor
IST_RED = (230, 40, 50)                     # GhoulViews.CriticalFlashColor
EISEN7 = tuple(int(v) for v in F.IRON[7])
KNOCHEN7 = (216, 210, 192)                  # Haut/Knochen 7
MESSING5 = tuple(int(v) for v in F.GOLD[5])

# Verlauf je Variante: Liste von (Farbe, Staerke) je Tick. Kopftreffer ("crit"): dieselben Stufen doppelt so lang, rot.
IST_STEPS = [(IST_WHITE, 1.0 - t / 9.0) for t in range(9)]
IST_CRIT = [(IST_RED, 1.0 - t / 21.0) for t in range(21)]


def stretch(steps, factor=2, colour=IST_RED):
    return [(colour, a) for _, a in steps for _ in range(factor)]


A_STEPS = [(EISEN7, a) for a in (1.0, 1.0, 0.6, 0.3)]
B_STEPS = [(KNOCHEN7, a) for a in (0.7, 0.7, 0.7, 0.5, 0.5, 0.3, 0.3, 0.15, 0.15, 0.15)]
C_STEPS = [(EISEN7, 1.0)] * 2 + [(MESSING5, a) for a in (0.4, 0.4, 0.3, 0.3, 0.2, 0.2, 0.1, 0.1)]

VARIANTS = {
    "IST": dict(label="IST  WARMES WEISS, LINEAR 9 TICKS (0.15 S)", steps=IST_STEPS, crit=IST_CRIT),
    "A": dict(label="A  KNACK  EISEN 7, 4 TICKS, VOLL, 4 STUFEN", steps=A_STEPS, crit=stretch(A_STEPS)),
    "B": dict(label="B  LEISER SCHLAG  KNOCHENWEISS 70 PROZENT, 10 TICKS", steps=B_STEPS, crit=stretch(B_STEPS)),
    "C": dict(label="C  WEISS DANN GLUT  EISEN 7 2 TICKS, MESSING 5 40 PROZENT, 8 TICKS", steps=C_STEPS, crit=stretch(C_STEPS)),
}

# --- glb lesen ------------------------------------------------------------------------------------------------------

_CT = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}
_NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def load_glb(path):
    """Alle Dreiecke eines glb in Modellkoordinaten: (Ecken, Normalen, UVs, Materialnummer) und die Bilder je Material."""
    d = open(path, "rb").read()
    jl = struct.unpack("<I", d[12:16])[0]
    j = json.loads(d[20:20 + jl])
    bin_off = 20 + jl + 8
    binary = d[bin_off:]

    def acc(i):
        a = j["accessors"][i]
        bv = j["bufferViews"][a["bufferView"]]
        n = _NC[a["type"]]
        arr = np.frombuffer(binary, _CT[a["componentType"]], a["count"] * n,
                            bv.get("byteOffset", 0) + a.get("byteOffset", 0))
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
            V.append(pos[idx])
            N.append(nor[idx])
            U.append(uv[idx])
            M_.append(np.full(len(idx), prim.get("material", 0)))
    return np.concatenate(V), np.concatenate(N), np.concatenate(U), np.concatenate(M_), images


# --- Rasterer -------------------------------------------------------------------------------------------------------


class Figures:
    """G-Puffer der Figuren: Textur, Helligkeit (Vertex x Laterne), Nebel, Figurennummer je Bildpunkt."""

    def __init__(self, scene):
        self.scene = scene
        self.zbuf = scene["depth"] * (-scene["d"][..., 2])          # Kamerabstand der Szene
        self.albedo = np.zeros((H, W, 3))
        self.bright = np.zeros((H, W))
        self.fog = np.zeros((H, W))
        self.fid = np.zeros((H, W), int)
        jj, ii = np.meshgrid(np.arange(W) + 0.5, np.arange(H) + 0.5)
        self.sx = (2 * jj / W - 1) * TAN * W / H
        self.sy = (1 - 2 * ii / H) * TAN

    def place(self, fid, path, foot, yaw_deg, scale=1.0):
        V, N, U, M_, images = load_glb(path)
        a = math.radians(yaw_deg)
        R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
        V = (V * scale) @ R.T + np.asarray(foot, float)
        N = N @ R.T
        bright = F.face_brightness(N.reshape(-1, 3)).reshape(N.shape[:2])      # je Ecke
        for t in range(len(V)):
            self._tri(fid, V[t], bright[t], U[t], images[M_[t]])

    def _tri(self, fid, v, br, uv, tex):
        cam = v - EYE
        z = -cam[:, 2]
        if (z <= 0.05).any():
            return
        col = (cam[:, 0] / z / (TAN * W / H) + 1) / 2 * W
        row = (1 - cam[:, 1] / z / TAN) / 2 * H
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
        iz = b0 / z[0] + b1 / z[1] + b2 / z[2]                # perspektivisch richtig
        zi = 1.0 / np.where(iz == 0, 1e-9, iz)
        view = (slice(r0, r1), slice(c0, c1))
        ok = inside & (zi < self.zbuf[view])
        if not ok.any():
            return
        w0, w1, w2 = b0 / z[0] * zi, b1 / z[1] * zi, b2 / z[2] * zi
        u = (w0 * uv[0, 0] + w1 * uv[1, 0] + w2 * uv[2, 0])
        vv = (w0 * uv[0, 1] + w1 * uv[1, 1] + w2 * uv[2, 1])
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
        self.fid[view][ok] = fid

    def frame(self, base, states):
        """states: {figur: (Farbe, Staerke)} - Spiel-Formel: mix(Textur, Blitz, a) * Helligkeit, dann Nebel."""
        out = base.copy()
        for fid in range(1, int(self.fid.max()) + 1):
            col, amount = states.get(fid, ((0, 0, 0), 0.0))
            m = self.fid == fid
            surf = self.albedo[m] * (1 - amount) + np.array(col, float) * amount
            lit = surf * self.bright[m][:, None]
            f = self.fog[m][:, None]
            out[m] = lit * (1 - f) + F.FOG_COLOR * f
        return F.quantize(out, self.scene["thr"])


# --- Szene ----------------------------------------------------------------------------------------------------------

FIGURES = {
    1: dict(name="GHUL", file="ghoul.glb", foot=(-1.25, 0.0, -3.6), yaw=24.0),
    2: dict(name="SKELETT", file="crossbow_skeleton_rest.glb", foot=(1.45, 0.0, -5.0), yaw=-20.0),
    3: dict(name="GORM", file="gorm.glb", foot=(0.0, 0.0, -9.0), yaw=8.0),
}


def build():
    scene = G.build_scene()
    figs = Figures(scene)
    for fid, f in FIGURES.items():
        figs.place(fid, os.path.join(MODELS, f["file"]), f["foot"], f["yaw"])
    base = F.shade(scene, np.zeros((H, W)))
    return scene, figs, base


def lum(img):
    return img[..., 0] * 0.2126 + img[..., 1] * 0.7152 + img[..., 2] * 0.0722


def crops(figs):
    """Feste Ausschnitte (Zeile, Spalte) 150 x 150 um jede Figur."""
    out = {}
    for fid in FIGURES:
        ys, xs = np.nonzero(figs.fid == fid)
        cy, cx = (ys.min() + ys.max()) // 2, (xs.min() + xs.max()) // 2
        out[fid] = (int(np.clip(cy - 75, 0, H - 150)), int(np.clip(cx - 75, 0, W - 150)),
                    int(ys.max() - ys.min() + 1), int(xs.max() - xs.min() + 1))
    return out


CROP = 150
GAP = 4
BG = F.FOG_COLOR
INK = F.STONE[14]
BAR = F.GOLD[6]


def timeline(spec, crit):
    return spec["crit"] if crit else spec["steps"]


def state_at(steps, tick):
    return steps[tick] if 0 <= tick < len(steps) else ((0, 0, 0), 0.0)


def label_block(width, text_, scale=3, h=30):
    b = np.tile(BG, (h, width, 1))
    F.text(b, text_, 3, GAP, scale, INK)
    return b


def cell(frame, crop):
    r, c = crop[0], crop[1]
    return frame[r:r + CROP, c:c + CROP]


def strip(name, spec, figs, base, cr, ticks, crit=False):
    steps = timeline(spec, crit)
    rows = []
    for fid in FIGURES:
        cells = []
        for t in ticks:
            fr = figs.frame(base, {fid: state_at(steps, t)})
            cells.append(cell(fr, cr[fid]))
            cells.append(np.tile(BG, (CROP, GAP, 1)))
        rows.append(np.concatenate(cells, 1))
    width = rows[0].shape[1]
    bar_h = 28
    bar = np.tile(BG, (bar_h, width, 1))
    for n, t in enumerate(ticks):
        x = n * (CROP + GAP)
        h = int(round(state_at(steps, t)[1] * (bar_h - 10)))
        if h:
            bar[bar_h - 2 - h:bar_h - 2, x + CROP // 2 - 20:x + CROP // 2 + 20] = BAR
        F.text(bar, f"{t} T", 2, x + 4, 2, INK)
    gap = np.tile(BG, (GAP, width, 1))
    body = np.concatenate([x for r in rows for x in (r, gap)] + [bar], 0)
    head = label_block(width, spec["label"] + ("  KOPFTREFFER" if crit else ""))
    return np.concatenate([head, body], 0)


def comparison(figs, base, cr, ticks):
    """Zeilen = Varianten, Spalten = Figur x Tick (1:1)."""
    rows = []
    for name, spec in VARIANTS.items():
        cells = []
        for fid in FIGURES:
            for t in ticks:
                fr = figs.frame(base, {fid: state_at(spec["steps"], t)})
                cells.append(cell(fr, cr[fid]))
                cells.append(np.tile(BG, (CROP, GAP, 1)))
            cells.append(np.tile(BG, (CROP, GAP * 3, 1)))
        row = np.concatenate(cells, 1)
        rows.append(np.concatenate([label_block(row.shape[1], spec["label"], 2, 22), row], 0))
    width = rows[0].shape[1]
    title = np.tile(BG, (52, width, 1))
    F.text(title, "TREFFER-AUFBLITZEN - IST-STAND UND DREI VARIANTEN (ISSUE #1020).  SPALTEN JE FIGUR (GHUL, SKELETT, "
                  "GORM): TICK " + ", ".join(str(t) for t in ticks) + " NACH DEM TREFFER (60 TICKS = 1 S)", 8, GAP, 2, INK)
    F.text(title, "NUR FARBE, STAERKE, DAUER UND VERLAUF AENDERN SICH. FIGUREN IN RUHEPOSE, LICHT UND ENTFERNUNG GLEICH "
                  "(GHUL 3.6 M, SKELETT 5 M, GORM 9 M)", 30, GAP, 2, INK)
    sep = np.tile(BG, (8, width, 1))
    return np.concatenate([title] + [x for r in rows for x in (r, sep)], 0)


def zoom(img, k=2):
    return np.repeat(np.repeat(img, k, 0), k, 1)


def figure_sheet(fid, figs, base, cr, ticks):
    """Eine Figur, 2-fach, Zeilen = Varianten, Spalten = Ticks: zum genauen Ansehen."""
    rows = []
    for name, spec in VARIANTS.items():
        cells = []
        for t in ticks:
            fr = figs.frame(base, {fid: state_at(spec["steps"], t)})
            cells.append(zoom(cell(fr, cr[fid])))
            cells.append(np.tile(BG, (CROP * 2, GAP, 1)))
        row = np.concatenate(cells, 1)
        rows.append(np.concatenate([label_block(row.shape[1], spec["label"], 2, 22), row], 0))
    width = rows[0].shape[1]
    title = np.tile(BG, (30, width, 1))
    F.text(title, f"{FIGURES[fid]['name']}, 2-FACH. TICK " + ", ".join(str(t) for t in ticks) + " NACH DEM TREFFER", 8, GAP, 2, INK)
    sep = np.tile(BG, (8, width, 1))
    return np.concatenate([title] + [x for r in rows for x in (r, sep)], 0)


# --- Kurven ---------------------------------------------------------------------------------------------------------


def curves():
    n, h, wd = 24, 120, 24 * 14
    colours = {"IST": F.STONE[13], "A": F.IRON[7], "B": np.array(KNOCHEN7, float), "C": F.GOLD[5]}
    blocks = []
    for crit in (False, True):
        nt = 24 if not crit else 24
        panel = np.tile(BG, (h + 60, wd + 80, 1))
        panel[h + 8, 40:40 + wd] = F.STONE[8]
        F.text(panel, "STAERKE 1.0", 4, 0, 1, INK)
        F.text(panel, "KOPFTREFFER (ROT)" if crit else "NORMALER TREFFER", h + 22, 40, 2, INK)
        for k, (name, spec) in enumerate(VARIANTS.items()):
            steps = timeline(spec, crit)
            for t in range(nt):
                a = state_at(steps, t)[1]
                hh = int(round(a * h))
                y0 = h + 6 - hh
                x0 = 40 + t * 14 + k * 3
                if hh:
                    panel[y0:h + 6, x0:x0 + 3] = colours[name]
            F.text(panel, name, h + 40, 40 + k * 70, 2, colours[name])
        for t in range(0, nt, 6):
            F.text(panel, str(t), h + 10, 40 + t * 14, 1, INK)
        blocks.append(panel)
    return np.concatenate([blocks[0], np.tile(BG, (blocks[0].shape[0], 16, 1)), blocks[1]], 1)


# --- Messwerte ------------------------------------------------------------------------------------------------------


def dilate(mask, k):
    out = mask.copy()
    for dy in range(-k, k + 1):
        for dx in range(-k, k + 1):
            out |= np.roll(np.roll(mask, dy, 0), dx, 1)
    return out


def measure(figs, base):
    res = {}
    plain = {fid: figs.frame(base, {}) for fid in [0]}[0].astype(float)
    for fid, f in FIGURES.items():
        m = figs.fid == fid
        ring = dilate(m, 3) & ~dilate(m, 1) & (figs.fid == 0)
        l0 = lum(plain)[m].mean()
        bg = lum(plain)[ring].mean()
        res[f["name"]] = dict(area=int(m.sum()), bbox=(int(np.ptp(np.nonzero(m)[0]) + 1), int(np.ptp(np.nonzero(m)[1]) + 1)),
                              lum0=l0, lumbg=bg, per={})
        for name, spec in VARIANTS.items():
            lums = []
            for t in range(len(spec["steps"])):
                img = figs.frame(base, {fid: state_at(spec["steps"], t)}).astype(float)
                lums.append(lum(img)[m].mean())
            peak = max(lums)
            res[f["name"]]["per"][name] = dict(
                ticks=len(spec["steps"]), peak_ratio=peak / l0, peak_vs_bg=peak / bg, base_vs_bg=l0 / bg,
                ticks_half=sum(1 for _, a in spec["steps"] if a >= 0.5),
                ticks_visible=sum(1 for l in lums if l > l0 * 1.25),
                lums=[round(x, 1) for x in lums])
    return res


# --- GIF: eine Szene, Treffer nacheinander --------------------------------------------------------------------------

LOOP = 150
HITS = [(10, 1, False), (45, 2, False), (80, 3, False), (115, 1, True)]      # (Tick, Figur, Kopftreffer)


def scene_states(spec, tick):
    st = {}
    for t0, fid, crit in HITS:
        s = state_at(timeline(spec, crit), tick - t0)
        if s[1] > 0:
            st[fid] = s
    return st


def gif(name, spec, figs, base, slow):
    frames, delays = [], []
    for tick in range(LOOP):
        fr = figs.frame(base, scene_states(spec, tick)).astype(np.uint8)
        if frames and np.array_equal(frames[-1], fr):
            delays[-1] += 6 if slow else 2
        else:
            frames.append(fr)
            delays.append(6 if slow else 2)
    path = os.path.join(HERE, f"aufblitzen-{name}-{'langsam' if slow else 'echtzeit'}.gif")
    M.save_gif_delays(frames, delays, path)
    return path


def main():
    scene, figs, base = build()
    cr = crops(figs)
    print("Figuren (Hoehe x Breite in Bildpunkten):", {FIGURES[f]["name"]: cr[f][2:] for f in FIGURES})
    ticks = [0, 1, 2, 3, 4, 6, 9, 12]
    for name, spec in VARIANTS.items():
        F.save_png(strip(name, spec, figs, base, cr, ticks), os.path.join(HERE, f"aufblitzen-{name}-streifen.png"))
    F.save_png(strip("C", VARIANTS["C"], figs, base, cr, [0, 2, 4, 6, 9, 12, 16, 20], crit=True),
               os.path.join(HERE, "aufblitzen-C-kopftreffer-streifen.png"))
    F.save_png(comparison(figs, base, cr, [0, 1, 3, 6]), os.path.join(HERE, "aufblitzen-vergleich.png"))
    for fid, f in FIGURES.items():
        F.save_png(figure_sheet(fid, figs, base, cr, [0, 1, 2, 3, 5, 8]),
                   os.path.join(HERE, f"aufblitzen-vergleich-{f['name'].lower()}.png"))
    F.save_png(curves(), os.path.join(HERE, "aufblitzen-kurven.png"))
    for name, spec in VARIANTS.items():
        gif(name, spec, figs, base, slow=False)
        gif(name, spec, figs, base, slow=True)
    res = measure(figs, base)
    with open(os.path.join(HERE, "messwerte.json"), "w", encoding="utf-8", newline="\n") as fh:
        json.dump(res, fh, indent=1, ensure_ascii=False)
    for fig, r in res.items():
        print(fig, "Flaeche", r["area"], "Hoehe x Breite", r["bbox"], "Helligkeit ruhig %.1f, Umgebung %.1f" % (r["lum0"], r["lumbg"]))
        for v, p in r["per"].items():
            print("  ", v, "Ticks", p["ticks"], "Spitze x%.2f" % p["peak_ratio"], "Figur/Umgebung ruhig %.2f -> Spitze %.2f" %
                  (p["base_vs_bg"], p["peak_vs_bg"]), "Ticks >=50%%: %d" % p["ticks_half"], "Ticks sichtbar (>+25%%): %d" % p["ticks_visible"])


if __name__ == "__main__":
    main()
