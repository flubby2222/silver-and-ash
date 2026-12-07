"""Vergleichsbilder fuer die Steam-Grafiken (nur Blender-Python mit numpy).

Aufruf:
  blender --background --python tools/steam/vergleich.py -- nebeneinander <links.png> <rechts.png> <aus.png> [beschriftung_links beschriftung_rechts]
  blender --background --python tools/steam/vergleich.py -- grau <bild.png> <aus.png>
nebeneinander: beide Bilder auf gleiche Hoehe, mit Abstand; grau: Luminanz (Rec. 709) als Graustufenbild,
zeigt, ob eine Silhouette ohne Farbe traegt.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bildhilfe as bh  # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]
modus = a[0]
if modus == "grau":
    im = bh.load_png(os.path.abspath(a[1]))[..., :3]
    lin = im / 255.0
    y = (lin @ np.array([0.2126, 0.7152, 0.0722], np.float32)) * 255.0
    bh.save_png(np.repeat(y[..., None], 3, axis=2), os.path.abspath(a[2]))
elif modus == "nebeneinander":
    L = bh.load_png(os.path.abspath(a[1]))[..., :3]
    R = bh.load_png(os.path.abspath(a[2]))[..., :3]
    h = min(L.shape[0], R.shape[0])
    def skal(im):
        if im.shape[0] == h:
            return im
        w = int(round(im.shape[1] * h / im.shape[0]))
        yi = (np.arange(h) * im.shape[0] / h).astype(int)
        xi = (np.arange(w) * im.shape[1] / w).astype(int)
        return im[yi][:, xi]
    L, R = skal(L), skal(R)
    gap = np.full((h, 24, 3), 30.0, np.float32)
    bh.save_png(np.concatenate([L, gap, R], axis=1), os.path.abspath(a[3]))
else:
    raise SystemExit("Modus: nebeneinander oder grau")
