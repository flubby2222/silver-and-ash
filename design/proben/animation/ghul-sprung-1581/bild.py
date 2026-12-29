"""Vorschau ohne Spiel: Blatt mit Phasen von der Seite und aus Spielersicht. Aufruf: bild.py <A|B> <treffer|daneben> <aus.png> [Ticks|von:bis:schritt] [seite|vorn|beide]"""
import struct
import sys
import zlib

import numpy as np

from figur import GROESSE, TEILE
from rechnen import Bewegung

FARBE = {"torso": (120, 110, 100), "head": (190, 200, 170), "jaw": (150, 80, 70)}


def farbe(teil):
    return FARBE.get(teil, (110, 150, 190) if "_nx" in teil else (190, 150, 100))


def male(ecken, dreiecke, abbildung, b, h):
    """abbildung: Punkte -> (x, y, Tiefe) in Bildpunkten; einfacher Tiefenpuffer."""
    bild, tief = np.full((h, b, 3), 26, np.uint8), np.full((h, b), 1e9)
    licht = np.array([.4, .8, -.45]) / np.linalg.norm([.4, .8, -.45])
    for teil, e, d in zip(TEILE, ecken, dreiecke):
        q = abbildung(e)
        nn = np.cross(e[d[:, 1]] - e[d[:, 0]], e[d[:, 2]] - e[d[:, 0]])
        nn /= np.linalg.norm(nn, axis=1)[:, None] + 1e-12
        hell = .45 + .55 * np.abs(nn @ licht)
        for (i, j, k), s in zip(d, hell):
            p = q[[i, j, k]]
            if p[:, 2].min() < .05:
                continue
            x0, x1 = max(int(p[:, 0].min()), 0), min(int(p[:, 0].max()) + 1, b - 1)
            y0, y1 = max(int(p[:, 1].min()), 0), min(int(p[:, 1].max()) + 1, h - 1)
            if x0 > x1 or y0 > y1:
                continue
            xx, yy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
            den = (p[1, 1] - p[2, 1]) * (p[0, 0] - p[2, 0]) + (p[2, 0] - p[1, 0]) * (p[0, 1] - p[2, 1])
            if abs(den) < 1e-9:
                continue
            u = ((p[1, 1] - p[2, 1]) * (xx - p[2, 0]) + (p[2, 0] - p[1, 0]) * (yy - p[2, 1])) / den
            v = ((p[2, 1] - p[0, 1]) * (xx - p[2, 0]) + (p[0, 0] - p[2, 0]) * (yy - p[2, 1])) / den
            z = u * p[0, 2] + v * p[1, 2] + (1 - u - v) * p[2, 2]
            f = tief[y0:y1 + 1, x0:x1 + 1]
            m = (u >= 0) & (v >= 0) & (u + v <= 1) & (z < f)
            f[m] = z[m]
            bild[y0:y1 + 1, x0:x1 + 1][m] = np.array(farbe(teil)) * s
    return bild


def seite(bew, t, b=300, h=300, massstab=95):
    """Von der Seite, die Figur laeuft nach rechts; Boden als Linie, senkrechte Striche je Meter im Raum."""
    e = [x * GROESSE for x in bew.ecken(t)]
    mitte = bew.weg(t) * GROESSE

    def ab(p):
        return np.stack([b / 2 + (p[:, 2] - mitte) * massstab, h - 18 - p[:, 1] * massstab, 10 + p[:, 0]], 1)

    bild = male(e, bew.mod.dreiecke, ab, b, h)
    bild[h - 18, :] = (90, 90, 90)
    for m in range(-3, 14):
        x = int(b / 2 + (m - mitte) * massstab)
        if 0 <= x < b:
            bild[h - 17:h - 9, x] = (200, 200, 90)
    return bild


def vorn(bew, t, b=300, h=230, abstand=None, auge=1.6, fov=70):
    """Aus der Sicht des Spielers: Auge 1,6 m, Blick auf die Figur zu, Sichtfeld wie im Spiel."""
    e = [x * GROESSE for x in bew.ecken(t)]
    ziel = abstand if abstand is not None else (bew.vor + bew.weit) * GROESSE + .95
    k = h / 2 / np.tan(np.radians(fov / 2))
    neig = np.radians(-8)

    def ab(p):
        z, y = ziel - p[:, 2], p[:, 1] - auge
        z, y = z * np.cos(neig) + y * np.sin(neig), -z * np.sin(neig) + y * np.cos(neig)
        zz = np.maximum(z, .02)
        return np.stack([b / 2 + p[:, 0] / zz * k, h / 2 - y / zz * k, z], 1)

    return male(e, bew.mod.dreiecke, ab, b, h)


ZIFFERN = {"0": "757", "1": "262", "2": "717", "3": "737"}


def zahl(bild, n, x=4, y=4, g=2):
    muster = ["111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111",
              "111001001001001", "111101111101111", "111101111001111"]
    for c in str(n):
        for i, m in enumerate(muster[int(c)]):
            if m == "1":
                bild[y + i // 3 * g:y + (i // 3 + 1) * g, x + i % 3 * g:x + (i % 3 + 1) * g] = 255
        x += 4 * g
    return bild


def png(pfad, bild):
    h, b, _ = bild.shape
    roh = b"".join(b"\0" + z.tobytes() for z in bild)

    def st(n, d):
        return struct.pack(">I", len(d)) + n + d + struct.pack(">I", zlib.crc32(n + d))

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + st(b"IHDR", struct.pack(">IIBBBBB", b, h, 8, 2, 0, 0, 0)) + st(b"IDAT", zlib.compress(roh, 6)) + st(b"IEND", b""))


def blatt(bilder, spalten):
    leer = np.zeros_like(bilder[0])
    bilder = bilder + [leer] * (-len(bilder) % spalten)
    return np.concatenate([np.concatenate(bilder[i:i + spalten], 1) for i in range(0, len(bilder), spalten)], 0)


if __name__ == "__main__":
    fassung, ende, aus = sys.argv[1:4]
    bew = Bewegung(fassung, ende)
    wahl = sys.argv[4] if len(sys.argv) > 4 else f"0:{bew.dauer}:6"
    ticks = list(range(*map(int, wahl.split(":")))) if ":" in wahl else [int(x) for x in wahl.split(",")]
    sicht = sys.argv[5] if len(sys.argv) > 5 else "seite"
    bilder = []
    for t in ticks:
        teile = ([seite(bew, t)] if sicht != "vorn" else []) + ([vorn(bew, t)] if sicht != "seite" else [])
        bilder.append(zahl(np.concatenate(teile, 0), t))
    png(aus, blatt(bilder, 6))
