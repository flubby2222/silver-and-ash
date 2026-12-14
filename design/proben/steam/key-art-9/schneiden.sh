#!/bin/sh
# Schneidet alle Formate einer Variante: schneiden.sh <variante> [ordner]  (Ansichten liegen in <ordner>, Vorgabe <variante>/; Formate in <ordner>/formate)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
O="${2:-$D/$1}"
"$BL" --background --python "$D/../../../../tools/steam/zuschnitt.py" -- \
  --dir "$O" --tabelle "$D/ausschnitte.json" --variante "$1" --aus "$O/formate" 2>&1 | grep -E "^[a-z_]+ +[0-9]+x|Error|Traceback|File |Exit|LOGO|ragt"
