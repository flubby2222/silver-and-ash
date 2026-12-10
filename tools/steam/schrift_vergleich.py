"""Vergleichsblatt der Schriftrichtungen: je Zeile gross, 231x87 und 120x45 (Weiss auf Dunkel).
Aufruf: blender -b --python schrift_vergleich.py -- <ausgabe.png> [--text "Silver & Ash"] [--stile fraktur,lombarde]"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import schrift, bildhilfe as bh

BG = np.array((14, 12, 20), np.float32)


def feld(text, stil, W, H, anteil=0.78):
    lay, b = schrift.text_umriss(text, stil)
    ys = [y for _, ps in lay for q in ps for _, y in q]
    ext = max(1.0, max(ys)) - min(0.0, min(ys))  # Oberlaengen und Unterlaengen der Fraktur zaehlen mit
    h = min(anteil * W / (b + 0.24), 0.62 * H / (ext + 0.24))
    m, _ = schrift.maske(text, stil, h)
    out = np.zeros((H, W, 3), np.float32) + BG
    y0, x0 = (H - m.shape[0]) // 2, (W - m.shape[1]) // 2
    a = m[..., None]
    out[y0:y0 + m.shape[0], x0:x0 + m.shape[1]] = out[y0:y0 + m.shape[0], x0:x0 + m.shape[1]] * (1 - a) + 238 * a
    return out


def haupt(argv):
    ziel = os.path.abspath(argv[0])
    text = argv[argv.index("--text") + 1] if "--text" in argv else "Silver & Ash"
    stile = argv[argv.index("--stile") + 1].split(",") if "--stile" in argv else list(schrift.STILE)
    zeilen = []
    for stil in stile:
        gross = feld(text, stil, 1500, 300, 0.92)
        k1 = feld(text, stil, 231, 87)
        k2 = feld(text, stil, 120, 45)
        z = np.zeros((300, 1500 + 40 + 231 + 40 + 120, 3), np.float32) + BG
        z[:, :1500] = gross
        z[106:106 + 87, 1540:1540 + 231] = k1
        z[127:127 + 45, 1811:1811 + 120] = k2
        zeilen.append(z)
    bild = np.zeros((sum(z.shape[0] for z in zeilen) + 20 * (len(zeilen) + 1), zeilen[0].shape[1] + 40, 3), np.float32) + BG * 0.6
    y = 20
    for z in zeilen:
        bild[y:y + z.shape[0], 20:20 + z.shape[1]] = z
        y += z.shape[0] + 20
    bh.save_png(bild, ziel)
    print("OK", ziel)


if __name__ == "__main__":
    haupt(sys.argv[sys.argv.index("--") + 1:])
