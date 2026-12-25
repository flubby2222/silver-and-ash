"""Bildstreifen aus Clip-Bildern (frame-0000.png ...) mit ffmpeg, ohne PIL.

Wählt Bilder aus einem Clip-Ordner (--clip des Spiels), schneidet einen Ausschnitt heraus, vergrößert ihn und legt die Bilder
in einem Raster nebeneinander. Gedacht für die Prüfung von Bewegungen (Handgelenk, Durchdringen, Sprünge) und für Blätter in
Probenordnern.

Beispiele:
    python tools/animation/bildstreifen.py --ordner D:/x/clips/sf-gewehr-folge --bilder 12:96:6 --aus D:/x/streifen.png
    python tools/animation/bildstreifen.py --ordner ... --bilder 12,18,24 --ausschnitt 640:420:640:300 --skala 1.5 --spalten 3 --aus ...

--bilder: Liste "12,18,24" oder Bereich "von:bis:schritt" (bis ausgeschlossen); Nummern sind die der Dateien.
--ausschnitt: "Breite:Höhe:x:y" in Bildpunkten des Clips (Standard 1280x720 ganz).
--skala: Vergrößerung des Ausschnitts (Standard 1).
--spalten: Bilder je Zeile (Standard: alle in einer Zeile).
"""

import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import os
import shutil
import subprocess
import sys
import tempfile


def numbers(spec):
    if ":" in spec:
        start, stop, step = (int(p) for p in spec.split(":"))
        return list(range(start, stop, step))
    return [int(p) for p in spec.split(",") if p]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--ordner", required=True)
    parser.add_argument("--bilder", required=True)
    parser.add_argument("--ausschnitt", default="1280:720:0:0")
    parser.add_argument("--skala", type=float, default=1.0)
    parser.add_argument("--spalten", type=int, default=0)
    parser.add_argument("--aus", required=True)
    args = parser.parse_args()

    picked = numbers(args.bilder)
    width, height, x, y = (int(p) for p in args.ausschnitt.split(":"))
    columns = args.spalten or len(picked)
    rows = -(-len(picked) // columns)
    ffmpeg = shutil.which("ffmpeg")
    if ffmpeg is None:
        print("ffmpeg nicht gefunden", file=sys.stderr)
        return 2

    with tempfile.TemporaryDirectory() as temp:
        for index, number in enumerate(picked):
            source = os.path.join(args.ordner, "frame-%04d.png" % number)
            if not os.path.isfile(source):
                print("fehlt: " + source, file=sys.stderr)
                return 1
            shutil.copyfile(source, os.path.join(temp, "f%03d.png" % index))

        scaled_w, scaled_h = int(width * args.skala), int(height * args.skala)
        filters = f"crop={width}:{height}:{x}:{y},scale={scaled_w}:{scaled_h}:flags=neighbor,tile={columns}x{rows}:padding=4:color=0x202020"
        command = [ffmpeg, "-y", "-loglevel", "error", "-start_number", "0", "-i", os.path.join(temp, "f%03d.png"),
                   "-vf", filters, "-frames:v", "1", args.aus]
        return subprocess.call(command)


if __name__ == "__main__":
    sys.exit(main())
