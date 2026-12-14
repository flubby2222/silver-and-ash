#!/bin/sh
# Runde 9k: wie 9j, weniger und dunklere Funken, Vordergrund ausgeduennt (Verdeckung durch Baum, Grabsteine, Jaeger). Nutzt die Standbilder aus runde-9h/standbild und die Tiefenkarte
# tiefe-kopf.exr (erzeugt mit tools/steam/tiefenkarte.sh n9h kopf <ordner> 3840 <jaeger.glb>).
# Aufruf: sh animieren.sh [weitere Parameter fuer funkenflug.py]   (nur Header; Ausschnitt x,y,b,h aus runde-9h/standbild/ohne/pruefung.txt)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../runde-9h/standbild"
T="$D/../../../../tools/steam"
"$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$S/ohne/header.png" --mit-logo "$S/mit/header.png" --aus "$D" --name header \
   --tiefe "$D/../runde-9j/tiefe-kopf.exr" --tiefe-ausschnitt 653,0,2650,1238 --hfov 80 \
   --anzahl 1750 --staerke 1.6 --nahrest 0.3 --dauer 12 --kmin 3 --neigung 12 "$@"
