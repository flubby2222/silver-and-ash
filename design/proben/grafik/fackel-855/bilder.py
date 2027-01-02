"""Spielbild-Nachbau der Wandfackel (#855): Katakombenwand, Fackel, abgenommene Flamme (#353) und Lichtschein.

KEIN Spielbild: nur NumPy, aber mit den Formeln des Spiels - Laterne, Nebel, 15 Bit mit 4 x 4-Punktmuster
(assets/shaders/level.fs), Raumlicht der Art "Torch" (Core/Presentation/RoomLightLooks, RoomLighting), Flackern
LightFlicker.Fire. Flamme und Funken kommen aus der Effekt-Probe (design/proben/effekte/fackel, Flamme A,
Licht Runde 2 B). Raster wie tools/models/raumbild.py, hier mit Zwischenpuffer, damit ein Film schnell geht.

Aufruf (Blenders Python bringt NumPy mit), aus dem Repository-Wurzelverzeichnis:
    "<Blender>\\5.3\\python\\bin\\python.exe" design/proben/grafik/fackel-855/bilder.py [--flach ORDNER] [--filme ORDNER-FUER-BILDER]
--flach: Modelle ohne Schattierung (fackel_modell.py -- --flach --ordner ...) fuer das Vergleichsbild.
Ohne --filme nur die Standbilder nach ansichten/. Mit --filme zusaetzlich die Einzelbilder; ffmpeg setzt sie zusammen.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
sys.path.insert(0, os.path.join(ROOT, "design", "proben", "effekte", "fackel"))
import check_closed  # noqa: E402
import fackel as FL  # noqa: E402  (Flamme und Palette der Effekt-Probe)
import raumbild as R  # noqa: E402
import texeldichte  # noqa: E402

FLAME = FL.flipbook_images()
GOLD = FL.GOLD
MODELL = os.path.join(HERE, "modell")
BILDER = os.path.join(HERE, "ansichten")

# RoomLightLooks: Torch (FireColour, Strength, Reach, Wrap)
TORCH_COLOUR = np.array((1.0, 0.794, 0.299))
STRENGTH, REACH, WRAP = 1.2, 4.5, 0.35


# ----------------------------------------------------------------------------------------------------------- Flackern
def _value(step, seed, channel):
    m = (1 << 64) - 1
    x = ((step * 0x9E3779B97F4A7C15) & m) ^ ((seed & 0xFFFFFFFF) << 8) ^ channel
    x = ((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9) & m
    x = ((x ^ (x >> 27)) * 0x94D049BB133111EB) & m
    x ^= x >> 31
    return (x >> 40) / float(1 << 23) - 1.0


def _noise(tick, step_ticks, seed, channel):
    step, rest = divmod(tick, step_ticks)
    f = rest / step_ticks
    f = f * f * (3 - 2 * f)
    return _value(step, seed, channel) * (1 - f) + _value(step + 1, seed, channel) * f


def flackern(tick, seed):
    """LightFlicker.Fire: (Faktor, Versatz)."""
    side = 0.035 / math.sqrt(2)
    offset = np.array((side * _noise(tick, 6, seed, 1), 0.027 * _noise(tick, 6, seed, 2),
                       side * _noise(tick, 6, seed, 3)))
    return 1.0 + 0.25 * _noise(tick, 3, seed, 0), offset


# ------------------------------------------------------------------------------------------------------------- Modelle
def glb_lesen(pfad):
    """[(punkte, normalen, uv, indizes, bild, leuchtet)] und {name: punkt} der leeren Knoten."""
    js, blob = check_closed.read_glb(pfad)
    teile, anker = [], {}
    for node in js["nodes"]:
        m = np.array(texeldichte.node_matrix(node), float)
        if "mesh" not in node:
            anker[node.get("name", "")] = m[:3, 3]
            continue
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            a = prim["attributes"]
            pos = np.array(check_closed.accessor(js, blob, a["POSITION"]), float) @ m[:3, :3].T + m[:3, 3]
            nrm = np.array(check_closed.accessor(js, blob, a["NORMAL"]), float) @ np.linalg.inv(m[:3, :3])
            uv = np.array(check_closed.accessor(js, blob, a["TEXCOORD_0"]), float)
            idx = np.array(check_closed.accessor(js, blob, prim["indices"]), int).reshape(-1, 3)
            tex = js["materials"][prim["material"]]["pbrMetallicRoughness"]["baseColorTexture"]["index"]
            bv = js["bufferViews"][js["images"][js["textures"][tex]["source"]]["bufferView"]]
            off = bv.get("byteOffset", 0)
            r = R.png_schlank.lesen(bytes(blob[off:off + bv["byteLength"]]))
            bild = np.array(R.png_schlank.als_rgba(*r), np.uint8)[:, :3].reshape(r[1], r[0], 3)
            teile.append((pos, nrm, uv, idx, bild, node.get("name", "").startswith("glow")))
    return teile, anker


class Raum:
    """Katakombenwand bei z = 0, Boden y = 0, Decke; links eine Seitenwand. Modelle stehen davor."""

    def __init__(self, decke=3.5, links=-5.0, rechts=7.0, laenge=14.0):
        tex = {k: R.bild_lesen(os.path.join(ROOT, "assets", "textures", "catacomb_%s.png" % k))
               for k in ("wall", "floor", "ceiling")}
        self.tris = []          # (ecken 3x3, uv 3x2, hell 3, bild, nur vorn, leuchtet)
        self.lichter = []       # (flammenfuss, keim)

        def viereck(ecken, uvs, hell, bild):
            for t in ((0, 1, 2), (0, 2, 3)):
                self.tris.append((np.array([ecken[k] for k in t], float), np.array([uvs[k] for k in t], float),
                                  np.full(3, hell), bild, False, False))

        x0, x1 = links, rechts
        e = [(x0, 0, 0), (x1, 0, 0), (x1, decke, 0), (x0, decke, 0)]
        viereck(e, [(p[0], -p[1]) for p in e], R.WAND_HELL["+z"], tex["wall"])
        e = [(x0, 0, laenge), (x0, 0, 0), (x0, decke, 0), (x0, decke, laenge)]
        viereck(e, [(-p[2], -p[1]) for p in e], R.WAND_HELL["+x"], tex["wall"])
        e = [(x0, 0, 0), (x0, 0, laenge), (x1, 0, laenge), (x1, 0, 0)]
        viereck(e, [(p[0], p[2]) for p in e], R.BODEN_HELL, tex["floor"])
        e = [(x0, decke, 0), (x1, decke, 0), (x1, decke, laenge), (x0, decke, laenge)]
        viereck(e, [(-p[0], p[2]) for p in e], R.DECKE_HELL, tex["ceiling"])

    def modell(self, pfad, lage=(0.0, 0.0, 0.0), flamme=True, keim=7):
        teile, anker = glb_lesen(pfad)
        for pos, nrm, uv, idx, bild, glow in teile:
            p = pos + np.array(lage, float)
            h = R.helligkeit(nrm)
            for t in idx:
                self.tris.append((p[t], uv[t], h[t], bild, True, glow))
        if flamme and "flame" in anker:
            self.lichter.append((anker["flame"] + np.array(lage, float), keim))

    # ------------------------------------------------------------------------------------------------ Zwischenpuffer
    def puffer(self, auge, ziel, breite, hoehe, fov=70.0):
        auge = np.array(auge, float)
        f = np.array(ziel, float) - auge
        f /= np.linalg.norm(f)
        r = np.cross(f, (0.0, 1.0, 0.0))
        r /= np.linalg.norm(r)
        o = np.cross(r, f)
        M = np.stack([r, o, f])
        brenn = hoehe / 2 / math.tan(math.radians(fov / 2))
        albedo = np.zeros((hoehe, breite, 3))
        welt = np.zeros((hoehe, breite, 3))
        normale = np.zeros((hoehe, breite, 3))
        glow = np.zeros((hoehe, breite))
        tiefe = np.zeros((hoehe, breite))
        for pos, uv, hell, tex, nur_vorn, leuchtet in self.tris:
            v = np.concatenate([(pos - auge) @ M.T, pos, uv, hell[:, None]], axis=1)
            if (v[:, 2] < 0.05).all():
                continue
            vieleck = []
            for k in range(3):
                a, b = v[k], v[(k + 1) % 3]
                if a[2] >= 0.05:
                    vieleck.append(a)
                if (a[2] >= 0.05) != (b[2] >= 0.05):
                    vieleck.append(a + (b - a) * (0.05 - a[2]) / (b[2] - a[2]))
            vieleck = np.array(vieleck)
            sx = breite / 2 + vieleck[:, 0] / vieleck[:, 2] * brenn
            sy = hoehe / 2 - vieleck[:, 1] / vieleck[:, 2] * brenn
            n = np.cross(pos[1] - pos[0], pos[2] - pos[0])
            n /= max(np.linalg.norm(n), 1e-12)
            if np.dot(n, auge - pos[0]) < 0:
                n = -n
            for k in range(1, len(vieleck) - 1):
                e = [0, k, k + 1]
                x, y = sx[e], sy[e]
                fl = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
                if abs(fl) < 1e-9 or (nur_vorn and fl > 0):
                    continue
                X0, X1 = max(0, int(math.floor(x.min() - 0.5))), min(breite - 1, int(math.ceil(x.max() - 0.5)))
                Y0, Y1 = max(0, int(math.floor(y.min() - 0.5))), min(hoehe - 1, int(math.ceil(y.max() - 0.5)))
                if X1 < X0 or Y1 < Y0:
                    continue
                gx, gy = np.meshgrid(np.arange(X0, X1 + 1) + 0.5, np.arange(Y0, Y1 + 1) + 0.5)
                w1 = ((gx - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (gy - y[0])) / fl
                w2 = ((x[1] - x[0]) * (gy - y[0]) - (gx - x[0]) * (y[1] - y[0])) / fl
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
                th, tw = tex.shape[:2]
                c = tex[np.floor(w[:, 4] * th + 1e-7).astype(int) % th, np.floor(w[:, 3] * tw + 1e-7).astype(int) % tw]
                albedo[iy, ix] = c / 255.0 * w[:, 5][:, None]
                welt[iy, ix] = w[:, :3]
                normale[iy, ix] = n
                glow[iy, ix] = 1.0 if leuchtet else 0.0
                tiefe[iy, ix] = inv
        abstand = np.linalg.norm(welt - auge, axis=2)
        abstand[tiefe == 0] = R.NEBEL_BIS
        return dict(auge=auge, M=M, brenn=brenn, albedo=albedo, welt=welt, n=normale, glow=glow, tiefe=tiefe,
                    abstand=abstand)

    # ------------------------------------------------------------------------------------------------------- Bild
    def bild(self, b, tick=None):
        """Puffer b beleuchten, Flammen und Funken zeichnen, 15 Bit. tick None: ohne Flamme und Raumlicht."""
        abstand = b["abstand"]
        lat = 1.0 - (1.0 - R.LATERNE_MIN) * np.clip(abstand / R.NEBEL_BIS, 0, 1)
        lat = np.maximum(lat, b["glow"])
        nebel = np.clip((abstand - R.NEBEL_AB) / (R.NEBEL_BIS - R.NEBEL_AB), 0, 1)
        nebel = (nebel * nebel * (3 - 2 * nebel))[..., None]
        farbe = b["albedo"] * lat[..., None] * (1 - nebel) + R.NEBEL * nebel
        if tick is not None:
            summe = np.zeros_like(farbe)
            for fuss, keim in self.lichter:
                faktor, versatz = flackern(tick, keim)
                v = fuss + np.array((0.0, 0.10, 0.0)) + versatz - b["welt"]
                d = np.maximum(np.linalg.norm(v, axis=2), 0.001)
                rest = np.clip(1 - d / REACH, 0, 1)
                t = np.clip(((b["n"] * v).sum(2) / d + 0.02) / 0.47, 0, 1)
                gedreht = t * t * (3 - 2 * t)
                zu = gedreht + (1 - gedreht) * WRAP
                summe += TORCH_COLOUR * (STRENGTH * faktor) * (rest * rest * (3 - 2 * rest) * zu)[..., None]
            groesste = summe.max(axis=2)
            summe *= np.where(groesste > 1.2, 1.2 / np.maximum(groesste, 1e-9), 1.0)[..., None]
            summe[b["tiefe"] == 0] = 0
            farbe = farbe + b["albedo"] * summe * (1 - b["glow"])[..., None] * (1 - nebel)
            for fuss, keim in self.lichter:
                self._flamme(farbe, b, fuss, tick, keim)
        h, w = farbe.shape[:2]
        yy, xx = np.mgrid[0:h, 0:w]
        schwelle = (R.BAYER[(h - 1 - yy) % 4, xx % 4] + 0.5) / 16.0
        stufe = np.clip(np.floor(np.clip(farbe, 0, 1) * 31.0 + schwelle[..., None]), 0, 31)
        return np.floor(stufe / 31.0 * 255 + 0.5).astype(np.uint8)

    def _punkt(self, farbe, b, welt):
        """Welt -> (Spalte, Zeile, Tiefe, Nebelanteil)."""
        v = b["M"] @ (welt - b["auge"])
        h, w = farbe.shape[:2]
        d = np.linalg.norm(welt - b["auge"])
        n = min(max((d - R.NEBEL_AB) / (R.NEBEL_BIS - R.NEBEL_AB), 0), 1)
        return (w / 2 + v[0] / v[2] * b["brenn"], h / 2 - v[1] / v[2] * b["brenn"], v[2], n * n * (3 - 2 * n))

    def _flamme(self, farbe, b, fuss, tick, keim):
        h, w = farbe.shape[:2]
        t = (tick + keim % 60) / 60.0
        texel = FLAME[int(math.floor(t * 10)) % len(FLAME)]
        th, tw = texel.shape
        col, row, z, nebel = self._punkt(farbe, b, fuss)
        if z <= 0.05:
            return
        sc = FL.A_TEXEL / z * b["brenn"]
        links = col - tw / 2 * sc
        r1, r2 = max(int(math.floor(row - th * sc)), 0), min(int(math.ceil(row)), h)
        c1, c2 = max(int(math.floor(links)), 0), min(int(math.ceil(links + tw * sc)), w)
        if r2 <= r1 or c2 <= c1:
            return
        rr, cc = np.meshgrid(np.arange(r1, r2) + 0.5, np.arange(c1, c2) + 0.5, indexing="ij")
        tx = np.floor((cc - links) / sc).astype(int)
        ty = np.floor((row - rr) / sc).astype(int)
        ok = (tx >= 0) & (tx < tw) & (ty >= 0) & (ty < th)
        idx = np.full(rr.shape, -1)
        idx[ok] = texel[ty[ok], tx[ok]]
        m = (idx >= 0) & (b["tiefe"][r1:r2, c1:c2] < 1.0 / z)
        pal = np.array(FL.A_COLOURS) / 255.0 * (1 - nebel) + R.NEBEL * nebel
        region = farbe[r1:r2, c1:c2]
        region[m] = pal[idx[m]]
        for k in range(4):                                  # 4 Funken, je 0,6 s, um 0,25 s versetzt
            a = ((t + k / 4) % 1.0) / 0.6
            if a >= 1:
                continue
            side = (-1, 1, 0.4, -0.5)[k]
            p = fuss + np.array((side * (0.03 + 0.12 * a) + 0.02 * math.sin(7 * a + k), 0.3 + 0.5 * a, 0.02 * side))
            col, row, z, nebel = self._punkt(farbe, b, p)
            if z <= 0.05:
                continue
            s = max(2, int(round(0.016 / z * b["brenn"])))
            r0, c0 = int(math.floor(row - s / 2 + 0.5)), int(math.floor(col - s / 2 + 0.5))
            r1, c1, r2, c2 = max(r0, 0), max(c0, 0), min(r0 + s, h), min(c0 + s, w)
            if r2 <= r1 or c2 <= c1:
                continue
            m = b["tiefe"][r1:r2, c1:c2] < 1.0 / z
            farbe[r1:r2, c1:c2][m] = (GOLD[7] if a < 0.6 else GOLD[5]) / 255.0 * (1 - nebel) + R.NEBEL * nebel


def kamera(abstand, gier=22.0, auge_h=1.6, ziel=(0.0, 2.15, 0.18), nick_ziel=None):
    """Auge abstand Meter (waagrecht) vor der Fackel, um gier Grad seitlich; Blick auf ziel."""
    g = math.radians(gier)
    auge = (ziel[0] + abstand * math.sin(g), auge_h, ziel[2] + abstand * math.cos(g))
    return auge, (ziel[0], ziel[1] if nick_ziel is None else nick_ziel, ziel[2])


def standbilder():
    os.makedirs(BILDER, exist_ok=True)
    for name in ("a", "b"):
        raum = Raum()
        raum.modell(os.path.join(MODELL, "fackel_%s.glb" % name))
        for meter, ziel_h in ((2.0, 1.95), (8.0, 1.65)):
            auge, ziel = kamera(meter, nick_ziel=ziel_h)
            b = raum.puffer(auge, ziel, 854, 480)
            R.speichern(os.path.join(BILDER, "%s_%dm.png" % (name, meter)), raum.bild(b, tick=41))
        auge, ziel = kamera(1.1, gier=48.0, ziel=(0.0, 2.05, 0.2), nick_ziel=2.05)
        b = raum.puffer(auge, ziel, 854, 480)
        R.speichern(os.path.join(BILDER, "%s_nah.png" % name), raum.bild(b, tick=41))
        R.speichern(os.path.join(BILDER, "%s_nah_ohne_flamme.png" % name), raum.bild(b))
    # Massstab: Kerzenstaender (Boden), A, B, Schale des Kohlebeckens (hier auf dem Boden) in einer Reihe
    raum = Raum()
    raum.modell(os.path.join(ROOT, "assets", "models", "prop_kerzenstaender.glb"), (-1.45, 0.0, 0.40), flamme=False)
    raum.modell(os.path.join(MODELL, "fackel_a.glb"), (-0.45, 0.0, 0.0), keim=7)
    raum.modell(os.path.join(MODELL, "fackel_b.glb"), (0.55, 0.0, 0.0), keim=23)
    schale = os.path.join(ROOT, "assets", "models", "feuerschale.glb")
    punkte = np.concatenate([t[0] for t in glb_lesen(schale)[0]])
    lo, hi = punkte.min(0), punkte.max(0)
    raum.modell(schale, (1.75 - (lo[0] + hi[0]) / 2, -lo[1], 0.55 - (lo[2] + hi[2]) / 2), flamme=False)
    b = raum.puffer((0.2, 1.6, 3.2), (0.15, 1.45, 0.0), 1708, 960)
    R.speichern(os.path.join(BILDER, "massstab.png"), raum.bild(b, tick=41))


def ansicht(pfade, breite, hoehe, hoch_m, mitte, gier=0.0, nick=0.0):
    """Nebelfarbe, nur Textur und Helligkeit je Richtung, fast ohne Fluchtlinien. pfade: [(glb, x)] nebeneinander.
    hoch_m: Bildhoehe in Metern; gier/nick: Blickrichtung um das Modell (Grad)."""
    raum = Raum.__new__(Raum)
    raum.tris, raum.lichter = [], []
    for pfad, x in pfade:
        raum.modell(pfad, (x, 0.0, 0.0), flamme=False)
    return _fern(raum, breite, hoehe, hoch_m, mitte, gier, nick)


def ansichten(flach_ordner=None):
    """Vier Blickwinkel je Fassung (vorn, Seite, hinten, schraeg oben); mit flach_ordner darunter dieselben ohne
    gebackene Schattierung. Dazu beide neben Kerzenstaender und Kohlebecken im selben Massstab."""
    winkel = ((0, 0), (90, 0), (180, 0), (40, 28))
    for name in ("a", "b"):
        zeilen = []
        for ordner in [MODELL] + ([flach_ordner] if flach_ordner else []):
            pfad = os.path.join(ordner, "fackel_%s.glb" % name)
            p = np.concatenate([t[0] for t in glb_lesen(pfad)[0]])
            mitte = tuple((p.min(0) + p.max(0)) / 2)
            zeilen.append(np.concatenate([ansicht([(pfad, 0.0)], 420, 560, 0.86, mitte, g, n) for g, n in winkel], 1))
        R.speichern(os.path.join(BILDER, "%s_ansichten.png" % name), zeilen[0])
        if flach_ordner:
            R.speichern(os.path.join(BILDER, "%s_ohne_und_mit_schattierung.png" % name),
                        np.concatenate([zeilen[1], zeilen[0]], 0))
    modelle = os.path.join(ROOT, "assets", "models")
    reihe = [(os.path.join(modelle, "prop_kerzenstaender.glb"), -1.05), (os.path.join(MODELL, "fackel_a.glb"), -0.30),
             (os.path.join(MODELL, "fackel_b.glb"), 0.30)]
    schale = os.path.join(modelle, "feuerschale.glb")
    p = np.concatenate([t[0] for t in glb_lesen(schale)[0]])
    raum_reihe = []
    for g, n in ((0, 0), (40, 18)):
        # Die Schale hat ihren eigenen Ursprung: eigene Szene mit verschobenem Modell
        raum = Raum.__new__(Raum)
        raum.tris, raum.lichter = [], []
        for pfad, x in reihe:
            raum.modell(pfad, (x, 0.0, 0.0), flamme=False)
        raum.modell(schale, (1.15 - (p[:, 0].min() + p[:, 0].max()) / 2, -p[:, 1].min(),
                             -(p[:, 2].min() + p[:, 2].max()) / 2), flamme=False)
        raum_reihe.append(_fern(raum, 1500, 1000, 2.7, (0.05, 1.18, 0.1), g, n))
    R.speichern(os.path.join(BILDER, "massstab_ansichten.png"), np.concatenate(raum_reihe, 0))


def _fern(raum, breite, hoehe, hoch_m, mitte, gier, nick):
    fov = 8.0
    weit = hoch_m / 2 / math.tan(math.radians(fov / 2))
    g, n = math.radians(gier), math.radians(nick)
    auge = np.array(mitte) + weit * np.array((math.sin(g) * math.cos(n), math.sin(n), math.cos(g) * math.cos(n)))
    b = raum.puffer(auge, mitte, breite, hoehe, fov)
    farbe = np.where(b["tiefe"][..., None] > 0, b["albedo"], R.NEBEL)
    return np.floor(np.clip(farbe, 0, 1) * 255 + 0.5).astype(np.uint8)


def filme(ziel_ordner, sekunden=4, bps=20):
    raeume = {}
    for name in ("a", "b"):
        raum = Raum()
        raum.modell(os.path.join(MODELL, "fackel_%s.glb" % name))
        auge, ziel = kamera(1.9, gier=26.0, nick_ziel=1.93)
        raeume["film_%s" % name] = (raum, raum.puffer(auge, ziel, 1280, 720))
    raum = Raum()
    raum.modell(os.path.join(MODELL, "fackel_a.glb"), (-1.3, 0.0, 0.0), keim=7)
    raum.modell(os.path.join(MODELL, "fackel_b.glb"), (1.3, 0.0, 0.0), keim=23)
    raeume["film_beide"] = (raum, raum.puffer((0.5, 1.6, 3.4), (0.0, 1.75, 0.0), 1280, 720))
    for name, (raum, b) in raeume.items():
        d = os.path.join(ziel_ordner, name)
        os.makedirs(d, exist_ok=True)
        for i in range(sekunden * bps):
            R.speichern(os.path.join(d, "%04d.png" % i), raum.bild(b, tick=i * 60 // bps))


def main(argv):
    standbilder()
    ansichten(os.path.abspath(argv[argv.index("--flach") + 1]) if "--flach" in argv else None)
    if "--filme" in argv:
        filme(os.path.abspath(argv[argv.index("--filme") + 1]))


main(sys.argv[1:])
