#!/bin/sh
# Schneidet alle Formate einer Variante: schneiden.sh <variante>  (Ansichten liegen in <variante>/)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
"$BL" --background --python "$D/../../../../tools/steam/zuschnitt.py" -- \
  --dir "${2:-$D/$1}" --tabelle "$D/ausschnitte.json" --variante "$1" --aus "${2:-$D/$1}/formate" 2>&1 | grep -E "^[a-z_]+ +[0-9]+x|Error|Traceback|File |Exit|LOGO|ragt"
