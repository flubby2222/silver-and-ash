"""Vorher-Nachher-Streifen aus Animationen: je Video eine Zeile, je Zeitpunkt eine Spalte (nur Blender-Python mit numpy, ffmpeg).

Aufruf:
  blender --background --python tools/steam/streifen.py -- <aus.png> --videos oben.mp4,unten.mp4 [--zeiten 0,2,4,6,8,10]
      [--ausschnitt x,y,b,h] [--skala 1] [--abstand 8] [--diagramm "wind-art=boegen;boe-seed=14;gier-grad=15;nick-grad=5" --dauer 12
       --diagramm-hoehe 300]

--zeiten in Sekunden; --ausschnitt (Bildpunkte im Video) schneidet vor dem Vergroessern (--skala, ganzzahlig, Pixelverdopplung) aus,
z. B. den Jaeger. Die Reihenfolge der Zeilen ist die der Videos (Vorher oben). Zwischen den Zeilen ein breiterer roter Strich.
--diagramm (Runde 9t): letzte Zeile = Windkurve (tools/steam/windkurve.py, Schalter ohne --, mit ; getrennt) ueber die Breite der Bildzeilen;
die Zeit ist so gelegt, dass jede Bildspalte ueber ihrer Marke steht (Mitte der Kachel), die Kurve laeuft periodisch ueber --dauer.
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
import bildhilfe as bh  # noqa: E402
from funkenflug import ffmpeg_pfad  # noqa: E402

a = sys.argv[sys.argv.index("--") + 1:]
aus = os.path.abspath(a[0])
opt = dict(videos="", zeiten="0,2,4,6,8,10", ausschnitt="", skala="1", abstand="8", diagramm="", dauer="12", diagramm_hoehe="300")
for i in range(1, len(a), 2):
    opt[a[i].lstrip("-").replace("-", "_")] = a[i + 1]
videos = opt["videos"].split(",")
zeiten = [float(t) for t in opt["zeiten"].split(",")]
sk, ab = int(opt["skala"]), int(opt["abstand"])
tmp = arbeitsordner.neu("streifen_")
zeilen = []
for v in videos:
    bilder = []
    for k, t in enumerate(zeiten):
        p = os.path.join(tmp, "b%d_%d.png" % (len(zeilen), k))
        subprocess.run([ffmpeg_pfad(), "-y", "-loglevel", "error", "-ss", "%.3f" % t, "-i", os.path.abspath(v), "-frames:v", "1", p], check=True)
        im = bh.load_png(p)[..., :3]
        if opt["ausschnitt"]:
            x, y, b, h = [int(q) for q in opt["ausschnitt"].split(",")]
            im = im[y:y + h, x:x + b]
        if sk > 1:
            im = im.repeat(sk, axis=0).repeat(sk, axis=1)
        bilder.append(im)
    h, w = bilder[0].shape[:2]
    zeile = np.full((h, len(bilder) * w + (len(bilder) - 1) * ab, 3), 20.0, np.float32)
    for k, im in enumerate(bilder):
        zeile[:, k * (w + ab):k * (w + ab) + w] = im
    zeilen.append(zeile)
W = zeilen[0].shape[1]
if opt["diagramm"]:
    import windkurve  # noqa: E402
    d = {}
    for t in opt["diagramm"].split(";"):
        k, v = t.split("=", 1)
        d[k.strip().replace("-", "_")] = v.strip()
    T = float(opt["dauer"])
    wk = windkurve.wind(T, int(round(T * 20)), d)
    kw = w
    dt = zeiten[1] - zeiten[0] if len(zeiten) > 1 else T
    t0 = zeiten[0]
    xv = lambda t: (t - t0) / dt * (kw + ab) + kw / 2.0  # noqa: E731
    zeilen.append(windkurve.diagramm(wk, T, W, int(opt["diagramm_hoehe"]), x_von_t=xv, marken=zeiten).astype(np.float32))
teile = []
for k, z in enumerate(zeilen):
    if k:
        strich = np.full((3 * ab, W, 3), 20.0, np.float32)
        strich[ab:2 * ab] = (170, 30, 30)
        teile.append(strich)
    teile.append(z)
bh.save_png(np.concatenate(teile, axis=0), aus)
print("STREIFEN", aus, len(zeilen), "Zeilen", len(zeiten), "Zeitpunkte")
