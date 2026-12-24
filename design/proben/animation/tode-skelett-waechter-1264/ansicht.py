"""Schnelle Vorschau einer Tabelle ohne das Spiel: Raster mit numpy, flach schattiert, als PNG.

Nur zum Einrichten der Bewegung (kein Beleg): Kameras 'vorn' (Spielersicht aus 3,5 m), 'seite', 'oben'.
Aufruf:  python ansicht.py <Repository> <skelett|waechter> <Tabelle.tod> <Ausgabe.png> <Tick,Tick,...> [vorn,seite,oben]
"""
import os
import struct
import sys
import zlib

import numpy as np

import gemeinsam as g

B, H = 320, 240


def png(pfad, bild):
    h, b, _ = bild.shape
    roh = b"".join(b"\x00" + bild[y].tobytes() for y in range(h))

    def stueck(art, daten):
        return struct.pack(">I", len(daten)) + art + daten + struct.pack(">I", zlib.crc32(art + daten))

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + stueck(b"IHDR", struct.pack(">IIBBBBB", b, h, 8, 2, 0, 0, 0))
                + stueck(b"IDAT", zlib.compress(roh, 6)) + stueck(b"IEND", b""))


def lade(repo, figur):
    name = "crossbow_skeleton_rest.glb" if figur == "skelett" else "warden_r6.glb"
    return {n: (e, i) for n, _, e, i in g.lade_glb(os.path.join(repo, "assets", "models", name))}


def welt(teile, urspruenge, zuordnung, bild):
    """Alle Dreiecke eines Ticks: (N x 3 x 3, Koerpernummer)."""
    dreiecke, nummern = [], []
    for name, nr in zuordnung:
        ecken, idx = teile[name]
        e = ecken
        p = np.empty_like(e)
        for k in np.unique(nr):
            m = nr == k
            p[m] = (e[m] - urspruenge[k]) @ g.matrix(bild[k, 3:]).T + bild[k, :3]
        t = idx.reshape(-1, 3)
        dreiecke.append(p[t])
        nummern.append(nr[t[:, 0]])
    return np.vstack(dreiecke), np.concatenate(nummern)


FARBEN = np.random.RandomState(3).randint(90, 235, (64, 3))


def raster(dreiecke, nummern, auge, ziel, boden=True):
    vor = ziel - auge
    vor = vor / np.linalg.norm(vor)
    rechts = np.cross(vor, (0, 1, 0))
    rechts /= np.linalg.norm(rechts)
    hoch = np.cross(rechts, vor)
    f = H / 2 / np.tan(np.radians(30))
    bild = np.zeros((H, B, 3), np.uint8) + 40
    tiefe = np.full((H, B), np.inf)

    def projiziere(p):
        q = p - auge
        z = q @ vor
        return np.stack([B / 2 + f * (q @ rechts) / z, H / 2 - f * (q @ hoch) / z, z], axis=-1)

    if boden:
        linien = []
        for k in np.arange(-4, 4.01, 0.5):
            for s in np.linspace(-4, 4, 800):
                linien.append((k, 0, s))
                linien.append((s, 0, k))
        p = projiziere(np.array(linien, float))
        m = (p[:, 2] > 0.2) & (p[:, 0] >= 0) & (p[:, 0] < B - 1) & (p[:, 1] >= 0) & (p[:, 1] < H - 1)
        for x, y, z in p[m]:
            bild[int(y), int(x)] = (90, 90, 100)

    licht = np.array([0.4, 0.8, 0.45])
    licht /= np.linalg.norm(licht)
    proj = projiziere(dreiecke)
    for k in range(len(dreiecke)):
        a, b, c = proj[k]
        if min(a[2], b[2], c[2]) <= 0.1:
            continue
        x0, x1 = int(max(min(a[0], b[0], c[0]), 0)), int(min(max(a[0], b[0], c[0]) + 1, B - 1))
        y0, y1 = int(max(min(a[1], b[1], c[1]), 0)), int(min(max(a[1], b[1], c[1]) + 1, H - 1))
        if x1 < x0 or y1 < y0:
            continue
        d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        w1 = ((xs - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (ys - a[1])) / d
        w2 = ((b[0] - a[0]) * (ys - a[1]) - (xs - a[0]) * (b[1] - a[1])) / d
        w0 = 1 - w1 - w2
        innen = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not innen.any():
            continue
        z = 1 / (w0 / a[2] + w1 / b[2] + w2 / c[2])
        sicht = innen & (z < tiefe[y0:y1 + 1, x0:x1 + 1])
        n = np.cross(dreiecke[k, 1] - dreiecke[k, 0], dreiecke[k, 2] - dreiecke[k, 0])
        n = n / max(np.linalg.norm(n), 1e-12)
        hell = 0.45 + 0.55 * abs(float(n @ licht))
        tiefe[y0:y1 + 1, x0:x1 + 1][sicht] = z[sicht]
        bild[y0:y1 + 1, x0:x1 + 1][sicht] = np.clip(FARBEN[nummern[k]] * hell, 0, 255).astype(np.uint8)
    return bild


KAMERAS = {
    "vorn": (np.array([0, 1.6, 3.5]), np.array([0, 0.6, 0])),
    "seite": (np.array([3.6, 1.4, 0.3]), np.array([0, 0.6, 0.3])),
    "oben": (np.array([0.01, 5.0, 0.3]), np.array([0, 0, 0.3])),
}

if __name__ == "__main__":
    repo, figur, tabelle, aus, ticks = sys.argv[1:6]
    kameras = sys.argv[6].split(",") if len(sys.argv) > 6 else ["vorn", "seite"]
    teile = lade(repo, figur)
    urspruenge, zuordnung, bilder = g.lies(tabelle)
    reihen = []
    for kam in kameras:
        reihe = []
        for t in (int(x) for x in ticks.split(",")):
            d, n = welt(teile, urspruenge, zuordnung, bilder[min(t, len(bilder) - 1)])
            feld = raster(d, n, *KAMERAS[kam])
            feld[:, 0] = 255
            reihe.append(feld)
        zeile = np.hstack(reihe)
        zeile[0] = 255
        reihen.append(zeile)
    png(aus, np.vstack(reihen))
