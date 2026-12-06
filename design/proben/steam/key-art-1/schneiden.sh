#!/bin/sh
# Schneidet alle Formate einer Skizze: schneiden.sh <skizze> [variante]  (Master und Maske liegen in <skizze>/)
BL="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$(cd "$(dirname "$0")" && pwd)"
S="$1"
V="${2:-genau}"
"$BL" --background --python "$D/../../../../tools/steam/zuschnitt.py" -- \
  --master "$D/$S/key-art-$V.png" --maske "$D/$S/maske.png" --tabelle "$D/ausschnitte.json" \
  --skizze "$S" --variante "$V" --aus "$D/$S/$V" --kapsel-liste 2>&1 | grep -E "^[a-z_]+ +[0-9]+x|Error|Traceback|File |Exit"
