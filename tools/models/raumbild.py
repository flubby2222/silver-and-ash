"""Spielbild aus Level-Zellen und .glb-Modellen ohne Spiel und ohne Blender (nur numpy): KEIN Spielbild, Nachbau (#1517).

Nachgebildet nach assets/shaders/level.fs, LookSettings.cs, SurfaceTexturing und LevelGeometry (Bildvariante 2, die
Voreinstellung): Flaechen je Zelle (2 m, Boden 0), Wand-/Boden-/Deckentextur aus der Weltposition (64 px je Meter),
Helligkeit je Blickrichtung, Modelle mit weicher Schattierung je Ecke (SmoothShading), Laterne und Nebel je Bildpunkt,
15 Bit mit 4x4-Punktmuster, 854 x 480, 70 Grad senkrecht, rechtshaendig wie raylib. Modellflaechen werden von hinten
nicht gezeichnet (wie im Spiel), Level-Flaechen von beiden Seiten. Es fehlen Figuren, Effekte und Anzeigen.

Verwendung (mit Blenders Python, das numpy mitbringt:
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe"):
    import raumbild as R
    s = R.Szene()
    s.zelle(0, 0, hoehe=3.5, wand="...png", boden="...png", decke="...png")   # begehbare Zellen
    s.loch_wand(x0, y0, z0, x1, y1, z1)          # Ausschnitt in einer Wandflaeche (Welt-Quader)
    s.loch_boden(x0, z0, x1, z1)                 # Ausschnitt im Boden
    s.modell("x.glb", (x, y, z), gier)           # gier in Grad um die Hochachse, 0: vorn = +z
    bild = s.bild(auge=(x, 1.6, z), ziel=(x, 1.2, z))           # uint8 H x W x 3, Zeile 0 oben
    R.speichern("bild.png", bild)
"""
import math
import os
import struct
import sys
import tempfile
import zlib

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import check_closed  # noqa: E402  (GLB-Leser)
import texeldichte  # noqa: E402  (node_matrix)
sys.path.insert(0, os.path.dirname(HERE))
import png_schlank  # noqa: E402  (PNG-Leser, auch Palettenbilder)

BREITE, HOEHE, FOV = 854, 480, 70.0
NEBEL = np.array((16, 11, 20)) / 255.0
NEBEL_AB, NEBEL_BIS, LATERNE_MIN = 3.25, 18.2, 0.35
NAH = 0.05
ZELLE = 2.0
BODEN_HELL, DECKE_HELL = 0.9, 0.55
WAND_HELL = {"+x": 1.0, "-x": 0.62, "+z": 0.82, "-z": 0.72}
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]).reshape(4, 4)

_bilder = {}


def bild_lesen(pfad):
    if pfad not in _bilder:
        with open(pfad, "rb") as f:
            r = png_schlank.lesen(f.read())
        if r is None:
            raise ValueError("PNG nicht lesbar: " + pfad)
        _bilder[pfad] = np.array(png_schlank.als_rgba(*r), np.uint8)[:, :3].reshape(r[1], r[0], 3)
    return _bilder[pfad]


def speichern(pfad, rgb):
    h, w = rgb.shape[:2]
    roh = b"".join(b"\x00" + rgb[y].tobytes() for y in range(h))

    def block(typ, inhalt):
        return struct.pack(">I", len(inhalt)) + typ + inhalt + struct.pack(">I", zlib.crc32(typ + inhalt) & 0xFFFFFFFF)

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + block(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + block(b"IDAT", zlib.compress(roh, 9)) + block(b"IEND", b""))


def helligkeit(n):
    """SmoothShading.Brightness."""
    n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
    q = n * n
    return (q[..., 0] * np.where(n[..., 0] > 0, WAND_HELL["+x"], WAND_HELL["-x"])
            + q[..., 1] * np.where(n[..., 1] > 0, BODEN_HELL, DECKE_HELL)
            + q[..., 2] * np.where(n[..., 2] > 0, WAND_HELL["+z"], WAND_HELL["-z"]))


def glb_teile(pfad):
    """[(punkte N x 3, normalen N x 3, uv N x 2, indizes M x 3, bild)] in Weltlage der Datei, plus {name: punkt} der
    leeren Knoten."""
    js, blob = check_closed.read_glb(pfad)

    def bild(prim):
        mat = js["materials"][prim["material"]]
        tex = mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]
        nr = js["textures"][tex]["source"]
        bv = js["bufferViews"][js["images"][nr]["bufferView"]]
        off = bv.get("byteOffset", 0)
        schluessel = "%s#%d" % (pfad, nr)
        if schluessel not in _bilder:
            with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as f:
                f.write(blob[off:off + bv["byteLength"]])
            _bilder[schluessel] = bild_lesen(f.name)
            os.remove(f.name)
        return _bilder[schluessel]

    teile, anker = [], {}
    for node in js["nodes"]:
        m = np.array(texeldichte.node_matrix(node), float)
        if "mesh" not in node:
            anker[node.get("name", "")] = m[:3, 3]
            continue
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            a = prim["attributes"]
            pos = np.array(check_closed.accessor(js, blob, a["POSITION"]), float)
            nrm = np.array(check_closed.accessor(js, blob, a["NORMAL"]), float)
            uv = np.array(check_closed.accessor(js, blob, a["TEXCOORD_0"]), float)
            idx = np.array(check_closed.accessor(js, blob, prim["indices"]), int).reshape(-1, 3)
            pos = pos @ m[:3, :3].T + m[:3, 3]
            nrm = nrm @ np.linalg.inv(m[:3, :3])
            teile.append((pos, nrm, uv, idx, bild(prim)))
    return teile, anker


def dreh(gier):
    c, s = math.cos(math.radians(gier)), math.sin(math.radians(gier))
    return np.array(((c, 0, s), (0, 1, 0), (-s, 0, c)))


class Szene:
    def __init__(self):
        self.zellen = {}
        self.wandloecher = []
        self.bodenloecher = []
        self.modelle = []                                   # (punkte 3x3, uv 3x2, hell 3, bild, nur vorn)

    # ------------------------------------------------------------------------------------------------ Aufbau
    def zelle(self, i, j, hoehe=3.5, wand=None, boden=None, decke=None):
        self.zellen[(i, j)] = (hoehe, wand, boden, decke)

    def loch_wand(self, x0, y0, z0, x1, y1, z1):
        self.wandloecher.append((min(x0, x1), min(y0, y1), min(z0, z1), max(x0, x1), max(y0, y1), max(z0, z1)))

    def loch_boden(self, x0, z0, x1, z1):
        self.bodenloecher.append((min(x0, x1), min(z0, z1), max(x0, x1), max(z0, z1)))

    def modell(self, pfad, lage=(0.0, 0.0, 0.0), gier=0.0, nur_vorn=False):
        teile, anker = glb_teile(pfad)
        r = dreh(gier)
        for pos, nrm, uv, idx, bild in teile:
            p = pos @ r.T + np.array(lage, float)
            h = helligkeit(nrm @ r.T)
            for t in idx:
                if nur_vorn and not (np.abs(pos[t][:, 2]).max() < 1e-3 and nrm[t][:, 2].min() > 0.9):
                    continue                                        # nur Flaechen in der Wandebene (Randpruefung)
                self.modelle.append((p[t], uv[t], h[t], bild, True))
        return {k: v @ r.T + np.array(lage, float) for k, v in anker.items()}

    # ------------------------------------------------------------------------------------------------ Level
    def _level(self):
        tris = []

        def viereck(ecken, uvs, hell, bild):
            for t in ((0, 1, 2), (0, 2, 3)):
                tris.append((np.array([ecken[k] for k in t], float), np.array([uvs[k] for k in t], float),
                             np.full(3, hell), bild, False))

        def ohne_loecher(rect, loecher):
            """rect (u0, v0, u1, v1) minus Loecher: Liste von Rechtecken."""
            teile = [rect]
            for l in loecher:
                neu = []
                for u0, v0, u1, v1 in teile:
                    a0, b0, a1, b1 = max(u0, l[0]), max(v0, l[1]), min(u1, l[2]), min(v1, l[3])
                    if a1 - a0 <= 1e-6 or b1 - b0 <= 1e-6:
                        neu.append((u0, v0, u1, v1))
                        continue
                    for r in ((u0, v0, a0, v1), (a1, v0, u1, v1), (a0, v0, a1, b0), (a0, b1, a1, v1)):
                        if r[2] - r[0] > 1e-6 and r[3] - r[1] > 1e-6:
                            neu.append(r)
                teile = neu
            return teile

        for (i, j), (hoch, wand, boden, decke) in self.zellen.items():
            x0, x1, z0, z1 = i * ZELLE, (i + 1) * ZELLE, j * ZELLE, (j + 1) * ZELLE
            if boden:
                loecher = self.bodenloecher
                for a0, b0, a1, b1 in ohne_loecher((x0, z0, x1, z1), loecher):
                    ecken = [(a0, 0, b0), (a0, 0, b1), (a1, 0, b1), (a1, 0, b0)]
                    viereck(ecken, [(e[0], e[2]) for e in ecken], BODEN_HELL, bild_lesen(boden))
            if decke:
                ecken = [(x0, hoch, z0), (x1, hoch, z0), (x1, hoch, z1), (x0, hoch, z1)]
                viereck(ecken, [(-e[0], e[2]) for e in ecken], DECKE_HELL, bild_lesen(decke))
            if not wand:
                continue
            for di, dj, normal in ((-1, 0, "+x"), (1, 0, "-x"), (0, -1, "+z"), (0, 1, "-z")):
                nachbar = self.zellen.get((i + di, j + dj))
                unten = 0.0 if nachbar is None else nachbar[0]
                if unten >= hoch:
                    continue
                achse = 0 if di else 2
                fest = {(-1, 0): x0, (1, 0): x1, (0, -1): z0, (0, 1): z1}[(di, dj)]
                lauf0, lauf1 = (z0, z1) if di else (x0, x1)
                loecher = []
                for l in self.wandloecher:
                    if l[achse] - 1e-3 <= fest <= l[achse + 3] + 1e-3:
                        andere = 2 - achse
                        loecher.append((l[andere], l[1], l[andere + 3], l[4]))
                for a0, b0, a1, b1 in ohne_loecher((lauf0, unten, lauf1, hoch), loecher):
                    ecken = [(fest, b, a) if di else (a, b, fest) for a, b in ((a0, b0), (a1, b0), (a1, b1), (a0, b1))]
                    u = {"+x": lambda e: -e[2], "-x": lambda e: e[2], "+z": lambda e: e[0], "-z": lambda e: -e[0]}[normal]
                    viereck(ecken, [(u(e), -e[1]) for e in ecken], WAND_HELL[normal], bild_lesen(wand))
        return tris

    # ------------------------------------------------------------------------------------------------ Bild
    def bild(self, auge, ziel, breite=BREITE, hoehe=HOEHE, fov=FOV, licht=True, hintergrund=None):
        auge = np.array(auge, float)
        f = np.array(ziel, float) - auge
        f /= np.linalg.norm(f)
        r = np.cross(f, (0.0, 1.0, 0.0))
        r /= np.linalg.norm(r)
        o = np.cross(r, f)
        M = np.stack([r, o, f])
        brenn = hoehe / 2 / math.tan(math.radians(fov / 2))
        farbe = np.zeros((hoehe, breite, 3))
        farbe[:] = NEBEL if hintergrund is None else np.array(hintergrund) / 255.0
        tiefe = np.zeros((hoehe, breite))                      # 1 / Entfernung entlang der Blickachse
        for pos, uv, hell, tex, nur_vorn in self._level() + self.modelle:
            sicht = (pos - auge) @ M.T
            # Ecken: Sicht (3), Welt (3), uv (2), hell (1)
            v = np.concatenate([sicht, pos, uv, hell[:, None]], axis=1)
            if (v[:, 2] < NAH).all():
                continue
            vieleck = []
            for k in range(3):                                  # an der Nahebene abschneiden
                a, b = v[k], v[(k + 1) % 3]
                if a[2] >= NAH:
                    vieleck.append(a)
                if (a[2] >= NAH) != (b[2] >= NAH):
                    vieleck.append(a + (b - a) * (NAH - a[2]) / (b[2] - a[2]))
            vieleck = np.array(vieleck)
            sx = breite / 2 + vieleck[:, 0] / vieleck[:, 2] * brenn
            sy = hoehe / 2 - vieleck[:, 1] / vieleck[:, 2] * brenn
            for k in range(1, len(vieleck) - 1):
                e = [0, k, k + 1]
                x, y = sx[e], sy[e]
                flaeche = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
                if abs(flaeche) < 1e-9 or (nur_vorn and flaeche > 0):
                    continue
                X0, X1 = max(0, int(math.floor(x.min() - 0.5))), min(breite - 1, int(math.ceil(x.max() - 0.5)))
                Y0, Y1 = max(0, int(math.floor(y.min() - 0.5))), min(hoehe - 1, int(math.ceil(y.max() - 0.5)))
                if X1 < X0 or Y1 < Y0:
                    continue
                gx, gy = np.meshgrid(np.arange(X0, X1 + 1) + 0.5, np.arange(Y0, Y1 + 1) + 0.5)
                w1 = ((gx - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (gy - y[0])) / flaeche
                w2 = ((x[1] - x[0]) * (gy - y[0]) - (gx - x[0]) * (y[1] - y[0])) / flaeche
                w0 = 1 - w1 - w2
                drin = (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9)
                if not drin.any():
                    continue
                gew = np.stack([w0[drin], w1[drin], w2[drin]], 1) / vieleck[e, 2][None, :]
                inv = gew.sum(1)
                iy, ix = np.nonzero(drin)
                iy, ix = iy + Y0, ix + X0
                vorn = inv > tiefe[iy, ix] + 1e-9
                if not vorn.any():
                    continue
                iy, ix, inv, gew = iy[vorn], ix[vorn], inv[vorn], gew[vorn]
                w = (gew / inv[:, None]) @ vieleck[e, 3:]
                welt, uvp, hp = w[:, :3], w[:, 3:5], w[:, 5]
                th, tw = tex.shape[:2]
                c = tex[np.floor(uvp[:, 1] * th + 1e-7).astype(int) % th, np.floor(uvp[:, 0] * tw + 1e-7).astype(int) % tw]
                c = c / 255.0 * hp[:, None]
                if licht:
                    d = np.linalg.norm(welt - auge, axis=1)
                    lat = 1.0 - (1.0 - LATERNE_MIN) * np.clip(d / NEBEL_BIS, 0, 1)
                    n = np.clip((d - NEBEL_AB) / (NEBEL_BIS - NEBEL_AB), 0, 1)
                    n = (n * n * (3 - 2 * n))[:, None]
                    c = c * lat[:, None] * (1 - n) + NEBEL * n
                tiefe[iy, ix] = inv
                farbe[iy, ix] = c
        if not licht:
            return np.clip(farbe * 255 + 0.5, 0, 255).astype(np.uint8)
        yy, xx = np.mgrid[0:hoehe, 0:breite]
        schwelle = (BAYER[(hoehe - 1 - yy) % 4, xx % 4] + 0.5) / 16.0
        stufe = np.clip(np.floor(np.clip(farbe, 0, 1) * 31.0 + schwelle[..., None]), 0, 31)
        return np.floor(stufe / 31.0 * 255 + 0.5).astype(np.uint8)


def kneifen(rgb, n=8):
    h, w = rgb.shape[0] // n * n, rgb.shape[1] // n * n
    klein = rgb[:h, :w].astype(float).reshape(h // n, n, w // n, n, 3).mean(axis=(1, 3))
    return np.repeat(np.repeat(klein, n, 0), n, 1).astype(np.uint8)
