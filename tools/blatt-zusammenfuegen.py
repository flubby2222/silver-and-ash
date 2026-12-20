"""Fuegt PNG-Bilder zu einem Blatt zusammen (Raster, Beschriftung in 3x5-Pixelschrift). Laeuft in Blender (kein PIL noetig).

  blender --background --python tools/blatt-zusammenfuegen.py -- <ausgabe.png> <spalten> <bild.png|Beschriftung> [...]
      [--zuschnitt x0,y0,x1,y1]  Ausschnitt aus jedem Bild (Pixel, von oben links), vor dem Verkleinern
      [--breite 427]    Breite je Kachel in Pixel (Bilder werden pixelgenau mit Nearest verkleinert; Standard: Originalbreite)
Beschriftung nur Grossbuchstaben, Ziffern und  . , : = - + / ( )  (Umlaute ohne Punkte schreiben).
"""
import os
import sys

import bpy
import numpy as np

F = {
    "A": "010101111101101", "B": "110101110101110", "C": "011100100100011", "D": "110101101101110", "E": "111100110100111",
    "F": "111100110100100", "G": "011100101101011", "H": "101101111101101", "I": "111010010010111", "J": "001001001101010",
    "K": "101101110101101", "L": "100100100100111", "M": "101111111101101", "N": "110101101101101", "O": "010101101101010",
    "P": "110101110100100", "Q": "010101101111011", "R": "110101110101101", "S": "011100010001110", "T": "111010010010010",
    "U": "101101101101111", "V": "101101101101010", "W": "101101111111101", "X": "101101010101101", "Y": "101101010010010",
    "Z": "111001010100111", "0": "111101101101111", "1": "010110010010111", "2": "110001010100111", "3": "110001010001110",
    "4": "101101111001001", "5": "111100110001110", "6": "011100111101111", "7": "111001010010010", "8": "111101111101111",
    "9": "111101111001110", ".": "000000000000010", ",": "000000000010100", ":": "000010000010000", "=": "000111000111000",
    "-": "000000111000000", "+": "000010111010000", "/": "001001010100100", "(": "010100100100010", ")": "010001001001010",
    " ": "0" * 15,
}


def text(a, x, y, s, farbe=(1, 1, 0.6, 1), k=2):
    """Zeichnet s ab Pixel (x, y von oben links) in Feld a (H, W, 4)."""
    for ch in s.upper():
        g = F.get(ch, F[" "])
        for i, b in enumerate(g):
            if b == "1":
                r, c = divmod(i, 3)
                yy, xx = y + r * k, x + c * k
                a[a.shape[0] - yy - k:a.shape[0] - yy, xx:xx + k] = farbe
        x += 4 * k


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    breite = None
    if "--breite" in a:
        i = a.index("--breite"); breite = int(a[i + 1]); del a[i:i + 2]
    zs = None
    if "--zuschnitt" in a:
        i = a.index("--zuschnitt"); zs = [int(v) for v in a[i + 1].split(",")]; del a[i:i + 2]
    out, spalten, kach = a[0], int(a[1]), a[2:]
    tiles = []
    for t in kach:
        pfad, _, label = t.partition("|")
        img = bpy.data.images.load(os.path.abspath(pfad))
        w, h = img.size
        arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        if zs:
            arr = arr[h - zs[3]:h - zs[1], zs[0]:zs[2]]
            h, w = arr.shape[:2]
        if breite and breite != w:
            nh = max(1, round(h * breite / w))
            xi = (np.arange(breite) * w / breite).astype(int); yi = (np.arange(nh) * h / nh).astype(int)
            arr = arr[yi][:, xi]
        tiles.append((arr, label))
    th = max(t[0].shape[0] for t in tiles); tw = max(t[0].shape[1] for t in tiles)
    zeilen = (len(tiles) + spalten - 1) // spalten
    sheet = np.zeros((zeilen * th, spalten * tw, 4), np.float32); sheet[..., 3] = 1; sheet[..., :3] = 0.05
    for i, (arr, label) in enumerate(tiles):
        r, c = divmod(i, spalten)
        h, w = arr.shape[:2]
        y0 = (zeilen - 1 - r) * th
        sheet[y0:y0 + h, c * tw:c * tw + w] = arr
        if label:
            sub = sheet[y0:y0 + th, c * tw:c * tw + tw]
            text(sub, 6, 6, label)
        sheet[y0:y0 + th, c * tw:c * tw + 1] = 0.02
    img = bpy.data.images.new("blatt", sheet.shape[1], sheet.shape[0])
    img.pixels = sheet.ravel()
    img.filepath_raw = os.path.abspath(out); img.file_format = "PNG"; img.save()
    print("blatt", out, sheet.shape[1], sheet.shape[0])


main()
