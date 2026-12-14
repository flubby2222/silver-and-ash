#!/bin/sh
# Tiefen-Durchgang (Kameraabstand je Bildpunkt, Nebel zaehlt nicht) einer Szene aus design/proben/steam/key-art-9/szene.py -> <ordner>/tiefe-<ansicht>.exr
# (Rot = Abstand in Szeneneinheiten, Himmel 3000, Bildpunkte oben nach unten wie das Hauptbild). Dauert wenige Sekunden, keine Beleuchtung.
# Aufruf: sh tiefenkarte.sh <variante> <ansichten> <ordner> [breite=3840] [jaeger.glb]
#   z. B. sh tiefenkarte.sh n9h kopf design/proben/steam/runde-9j 3840 design/proben/steam/runde-9f/jaeger_9f.glb
# Danach: funkenflug.py --tiefe <ordner>/tiefe-<ansicht>.exr --tiefe-ausschnitt x,y,b,h (Ausschnitt des Formats im Master, steht in pruefung.txt)
T="$(cd "$(dirname "$0")" && pwd)"
S="$T/../../design/proben/steam/key-art-9"
V="$1"; A="$2"; O="$(cd "$3" && pwd)"; B="${4:-3840}"
[ -n "$5" ] && export JAEGER_GLB="$(cd "$(dirname "$5")" && pwd)/$(basename "$5")"
TIEFE_NUR=1 sh "$S/rendern.sh" "$V" "$A" "$B" 4 "$O"
