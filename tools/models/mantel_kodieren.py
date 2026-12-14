"""Verpackt die Bildfolgen von mantel_film.py zu MP4, GIF und Bildstreifen (ffmpeg, normales Python, kein Blender).

  python tools/models/mantel_kodieren.py <bildordner> <ausgabeordner> [--fps 30] [--streifen 8] [--ffmpeg pfad]

<bildordner> enthaelt Unterordner <szenario>_<ansicht>/f000.png ...; je Unterordner entstehen <ausgabe>/<name>.mp4, .gif
und <name>_streifen.png (gleich weit auseinander liegende Bilder nebeneinander).
"""
import argparse
import glob
import os
import subprocess

ap = argparse.ArgumentParser()
ap.add_argument("bilder")
ap.add_argument("aus")
ap.add_argument("--fps", type=int, default=30)
ap.add_argument("--streifen", type=int, default=8)
ap.add_argument("--ffmpeg", default="ffmpeg")
a = ap.parse_args()
os.makedirs(a.aus, exist_ok=True)


def lauf(*args):
    subprocess.run([a.ffmpeg, "-y", "-loglevel", "error", *args], check=True)


for ordner in sorted(glob.glob(os.path.join(a.bilder, "*_*"))):
    if not os.path.isdir(ordner):
        continue
    name = os.path.basename(ordner)
    muster = os.path.join(ordner, "f%03d.png")
    n = len(glob.glob(os.path.join(ordner, "f*.png")))
    if n == 0:
        continue
    lauf("-framerate", str(a.fps), "-i", muster, "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20",
         os.path.join(a.aus, name + ".mp4"))
    pal = os.path.join(a.aus, name + "_pal.png")
    lauf("-framerate", str(a.fps), "-i", muster, "-vf", "scale=320:-1:flags=lanczos,palettegen", pal)
    lauf("-framerate", str(a.fps), "-i", muster, "-i", pal, "-lavfi", "scale=320:-1:flags=lanczos[x];[x][1:v]paletteuse",
         os.path.join(a.aus, name + ".gif"))
    os.remove(pal)
    # Bildstreifen: jedes k-te Bild, gleiche Abstaende
    k = max(1, n // a.streifen)
    lauf("-framerate", str(a.fps), "-i", muster, "-vf", "select='not(mod(n\\,%d))',scale=240:-1,tile=%dx1" % (k, min(a.streifen, (n + k - 1) // k)),
         "-frames:v", "1", os.path.join(a.aus, name + "_streifen.png"))
    print("KODIERT", name, n, "Bilder")
