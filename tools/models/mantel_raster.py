"""Legt Bildfolgen von mantel_film.py zu einem Raster zusammen (ffmpeg, normales Python, kein Blender).

  python tools/models/mantel_raster.py <bildordner> <ausgabe.png> --zeilen wind_leicht,wind_mittel,wind_stark
         --spalten vorn,hinten,links,rechts [--bilder 3] [--breite 160] [--marke ""]

Zelle = <zeile><marke>_<spalte>: --bilder gleich weit auseinander liegende Bilder des Ablaufs nebeneinander.
Mit --zeilen ruhe,ruhe --marken "alt,"  (je Zeile eine Marke) entsteht der Vergleich alt gegen neu.
"""
import argparse
import glob
import os
import subprocess

ap = argparse.ArgumentParser()
ap.add_argument("bilder")
ap.add_argument("aus")
ap.add_argument("--zeilen", required=True)
ap.add_argument("--spalten", required=True)
ap.add_argument("--marken", default="", help="Komma-Liste je Zeile, z. B. 'alt,' (leer = keine Marke)")
ap.add_argument("--bilder-je-zelle", type=int, default=3)
ap.add_argument("--breite", type=int, default=160)
ap.add_argument("--ffmpeg", default="ffmpeg")
a = ap.parse_args()
zeilen = a.zeilen.split(",")
marken = a.marken.split(",") if a.marken else [""] * len(zeilen)
spalten = a.spalten.split(",")
tmp = a.aus + "_tmp"
os.makedirs(tmp, exist_ok=True)


def lauf(*args):
    subprocess.run([a.ffmpeg, "-y", "-loglevel", "error", *args], check=True)


zeilen_png = []
for zi, (z, m) in enumerate(zip(zeilen, marken)):
    zellen = []
    for s in spalten:
        ordner = os.path.join(a.bilder, "%s%s_%s" % (z, m, s))
        n = len(glob.glob(os.path.join(ordner, "f*.png")))
        k = max(1, n // a.bilder_je_zelle)
        ziel = os.path.join(tmp, "z%d_%s.png" % (zi, s))
        lauf("-framerate", "30", "-i", os.path.join(ordner, "f%03d.png"), "-vf",
             "select='not(mod(n\\,%d))',scale=%d:-1,tile=%dx1" % (k, a.breite, a.bilder_je_zelle), "-frames:v", "1", ziel)
        zellen.append(ziel)
    zeile = os.path.join(tmp, "zeile%d.png" % zi)
    args = []
    for c in zellen:
        args += ["-i", c]
    if len(zellen) == 1:
        os.replace(zellen[0], zeile)
    else:
        lauf(*args, "-filter_complex", "hstack=inputs=%d" % len(zellen), "-frames:v", "1", zeile)
    zeilen_png.append(zeile)
args = []
for z in zeilen_png:
    args += ["-i", z]
if len(zeilen_png) == 1:
    os.replace(zeilen_png[0], a.aus)
else:
    lauf(*args, "-filter_complex", "vstack=inputs=%d" % len(zeilen_png), "-frames:v", "1", a.aus)
for f in glob.glob(os.path.join(tmp, "*.png")):
    os.remove(f)
os.rmdir(tmp)
print("RASTER", a.aus, len(zeilen), "x", len(spalten))
