"""Misst den Bildanteil von Jaeger, Schloss und Mond aus einer Maske (R Jaeger, G Schloss, B Mond).

Aufruf in Blender-Python:
  blender --background --python tools/steam/anteile.py -- <maske.png>[@x,y,breite,fw,fh] [...]
Ohne Zusatz: Anteil der Pixel in Prozent des ganzen Bildes. Mit @: Anteil im Ausschnitt (x, y, breite in Anteilen der
Bildbreite, die Hoehe folgt aus dem Seitenverhaeltnis fw:fh des Formats), z. B. Header: maske-hero.png@0.21,0,0.69,920,430.
Dient dem Vergleich von Kompositionen (Issue #937).
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bildhilfe as bh  # noqa: E402

for arg in sys.argv[sys.argv.index("--") + 1:]:
    pfad, _, zusatz = arg.partition("@")
    pfad = os.path.abspath(pfad)
    m = bh.load_png(pfad)[..., :3] > 127
    H, W = m.shape[:2]
    if zusatz:
        fx, fy, fb, fw, fh = [float(v) for v in zusatz.split(",")]
        x0, y0, cw = int(fx * W), int(fy * W), int(fb * W)
        ch = int(cw * fh / fw)
        m = m[y0:y0 + ch, x0:x0 + cw]
    n = m.shape[0] * m.shape[1]
    print("ANTEIL %s  Jaeger %.1f %%  Schloss %.1f %%  Mond %.1f %%" % (arg, *(100.0 * m[..., i].sum() / n for i in range(3))))
