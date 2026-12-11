#!/bin/sh
# Nahausschnitt: nah.sh <bild.png> <aus.png> <x0> <y0> <x1> <y1> [faktor]  (Pixel des Eingabebildes)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
"$BL" -b --python "$D/../../../../tools/steam/ausschnitt.py" -- "$@" 2>&1 | grep -E "Error|Traceback|rror" 
