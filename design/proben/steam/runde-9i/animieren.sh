#!/bin/sh
# Runde 9i: Funkenflug mit Neigung nach unten und Schwere. Nutzt die Standbilder (ohne/mit Logo) aus runde-9h/standbild (siehe 9h/animieren.sh).
# Aufruf: sh animieren.sh header [weitere Parameter fuer funkenflug.py]
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../runde-9h/standbild"
T="$D/../../../../tools/steam"
F="$1"
shift
if [ "$F" = "header" ]; then SP="0.74,0.20,0.98,0.52"; else SP="0.66,0.12,0.97,0.40"; fi
"$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$S/ohne/$F.png" --mit-logo "$S/mit/$F.png" --aus "$D" --name "$F" --sperre "$SP" \
   --anzahl 780 --staerke 1.6 --dauer 12 --kmin 3 --neigung 12 --schwere 0.6 "$@"
