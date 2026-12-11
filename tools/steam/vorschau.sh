#!/bin/sh
# Schnelle Vorschau: vorschau.sh <variante> [ansichten] [breite] [samples] -> $TEMP/steam_vorschau/<variante>
# Beispiel: sh tools/steam/vorschau.sh b1 breit,hoch 960 8
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")/../.." && pwd)"
"$BL" --background --python "$D/design/proben/steam/key-art-2/szene.py" -- --variante "$1" --ansichten "${2:-breit}" --breite "${3:-960}" --samples "${4:-8}" --aus "$TEMP/steam_vorschau/$1" 2>&1 | grep -E "Fertig|Error|Traceback|File|Reference"
