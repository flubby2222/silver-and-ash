"""Zwei dunkle Bilder des Gruftwaechters fuer den Tod (Probe #1264): Laterne und Auge glimmen (halb) und sind aus.

Vorlage fuer den Grafikdesigner; die Modellbilder selbst bleiben unveraendert. Nur die warmen Glasfelder der Laterne und
die Scheibe des Auges werden dunkel, Messing und Kaefig behalten ihre Farbe.
Aufruf (Blender-Python):  python bilder.py <Repository> <Zielordner>
"""
import os
import struct
import sys
import zlib

import numpy as np

LATERNE = (64, 42, 32, 24)   # x, y, Breite, Hoehe: die Bildflaeche des Teils "lantern"
AUGE = (96, 54, 12, 10)      # die Bildflaeche des Teils "eyes"


def lies(pfad):
    d = open(pfad, "rb").read()
    i, idat, pal = 8, b"", None
    while i < len(d):
        n = struct.unpack(">I", d[i:i + 4])[0]
        art, c = d[i + 4:i + 8], d[i + 8:i + 8 + n]
        i += 12 + n
        if art == b"IHDR":
            w, h, _, farbe = struct.unpack(">IIBB", c[:10])
        elif art == b"PLTE":
            pal = np.frombuffer(c, np.uint8).reshape(-1, 3)
        elif art == b"IDAT":
            idat += c
    roh = zlib.decompress(idat)
    k = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[farbe]
    zeile = w * k
    aus = np.zeros((h, zeile), np.uint8)
    pos, davor = 0, [0] * zeile
    for y in range(h):
        f, pos = roh[pos], pos + 1
        jetzt = list(roh[pos:pos + zeile])
        pos += zeile
        for x in range(zeile):
            a = jetzt[x - k] if x >= k else 0
            b, c = davor[x], davor[x - k] if x >= k else 0
            if f == 1:
                jetzt[x] = (jetzt[x] + a) & 255
            elif f == 2:
                jetzt[x] = (jetzt[x] + b) & 255
            elif f == 3:
                jetzt[x] = (jetzt[x] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                jetzt[x] = (jetzt[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        aus[y], davor = jetzt, jetzt
    bild = aus.reshape(h, w, k)
    return (pal[bild[:, :, 0]] if farbe == 3 else bild[:, :, :3]).copy()


def schreibe(pfad, bild):
    h, w = bild.shape[:2]
    roh = b"".join(b"\x00" + bild[y].tobytes() for y in range(h))

    def stueck(art, daten):
        return struct.pack(">I", len(daten)) + art + daten + struct.pack(">I", zlib.crc32(art + daten))

    with open(pfad, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + stueck(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                + stueck(b"IDAT", zlib.compress(roh, 9)) + stueck(b"IEND", b""))


def dunkel(bild, warm_anteil, auge_anteil):
    """warm_anteil: 1 = wie es ist, 0 = aus (dunkles Glas)."""
    neu = bild.astype(float)
    x, y, w, h = LATERNE
    feld = neu[y:y + h, x:x + w]
    warm = (feld[:, :, 0] > 110) & (feld[:, :, 0] > feld[:, :, 2] + 35)
    glas = np.array([34.0, 26.0, 30.0])
    feld[warm] = glas + (feld[warm] - glas) * warm_anteil
    x, y, w, h = AUGE
    hoehle = np.array([14.0, 12.0, 14.0])
    neu[y:y + h, x:x + w] = hoehle + (neu[y:y + h, x:x + w] - hoehle) * auge_anteil
    return np.clip(neu, 0, 255).astype(np.uint8)


if __name__ == "__main__":
    repo, ziel = sys.argv[1], sys.argv[2]
    os.makedirs(ziel, exist_ok=True)
    original = lies(os.path.join(repo, "assets", "models", "warden_r6.png"))
    schreibe(os.path.join(ziel, "warden_r6_glimm.png"), dunkel(original, 0.45, 0.5))
    schreibe(os.path.join(ziel, "warden_r6_aus.png"), dunkel(original, 0.04, 0.0))
    print("zwei Bilder in", ziel)
