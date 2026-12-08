#!/bin/sh
# Nahausschnitt: nah.sh <bild.png> <aus.png> <x0> <y0> <x1> <y1> [faktor]  (Pixel des Eingabebildes)
BL="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$(cd "$(dirname "$0")" && pwd)"
"$BL" -b --python "$D/../../../../tools/steam/ausschnitt.py" -- "$@" 2>&1 | grep -E "Error|Traceback|rror" 
