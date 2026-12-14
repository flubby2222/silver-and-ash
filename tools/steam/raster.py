"""Rastert ein Bild (Pixel-Look): auf 1/Block verkleinern (Flaechenmittel), mit Nearest-Neighbour wieder vergroessern.
Kein Punktmuster (Dithering), keine Farbreduktion. Nur Blender-Python mit numpy.

Aufruf:
  blender --background --python tools/steam/raster.py -- <ein.png> <aus.png> <block> [--jaeger maske.png] [--unter f] [--ohne maske.png]
Ohne Maskenoptionen wird das ganze Bild gerastert. Mit Maske wird nur gerastert, wo die Maske gilt:
  --jaeger maske.png   rastert, wo der Rotkanal der Maske > 127 ist (Jaeger-Maske der Ansichten, maske-<ansicht>.png)
  --unter f            rastert zusaetzlich alle Zeilen ab dem Anteil f der Bildhoehe (Vordergrund: Gelaende, Grabsteine, Wald)
  --ohne maske.png     nimmt davon Gruen (Schloss) und Blau (Mond) der Maske aus
Block in Pixeln des Eingabebildes (4 bei 3840 Breite = ein Viertel der Breite 960).
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bildhilfe as bh  # noqa: E402


def rastern(im, block):
    """im (h, w, c) float; Rueckgabe gleich gross, in Bloecken von block x block Pixeln einfarbig."""
    h, w = im.shape[:2]
    ph, pw = -h % block, -w % block
    p = np.pad(im, ((0, ph), (0, pw), (0, 0)), mode="edge")
    k = p.reshape(p.shape[0] // block, block, p.shape[1] // block, block, p.shape[2]).mean((1, 3))
    return np.repeat(np.repeat(k, block, 0), block, 1)[:h, :w]


def maske_bauen(h, w, jaeger=None, unter=None, ohne=None):
    m = np.zeros((h, w), bool)
    if jaeger is not None:
        m |= jaeger[..., 0] > 127
    if unter is not None:
        m[int(round(unter * h)):] = True
    if ohne is not None:
        m &= ~((ohne[..., 1] > 127) | (ohne[..., 2] > 127))
    return m


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    ein, aus, block = os.path.abspath(a[0]), os.path.abspath(a[1]), int(a[2])
    opt = {}
    i = 3
    while i < len(a):
        opt[a[i].lstrip("-")] = a[i + 1]
        i += 2
    im = bh.load_png(ein)[..., :3]
    r = rastern(im, block)
    if opt:
        h, w = im.shape[:2]
        ld = lambda k: bh.load_png(os.path.abspath(opt[k]))[..., :3] if k in opt else None
        m = maske_bauen(h, w, ld("jaeger"), float(opt["unter"]) if "unter" in opt else None, ld("ohne"))
        r = np.where(m[..., None], r, im)
    bh.save_png(r, aus)
    print("Fertig:", aus)
