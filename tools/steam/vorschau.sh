#!/bin/sh
# Schnelle Vorschau: vorschau.sh <skizze> [breite] [samples] -> Ausgabe nach $TEMP/steam_vorschau/<skizze>
BL="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$(cd "$(dirname "$0")/../.." && pwd)"
"$BL" --background --python "$D/design/proben/steam/key-art-1/szene.py" -- --skizze "$1" --variante genau --breite "${2:-960}" --samples "${3:-8}" --aus "$TEMP/steam_vorschau/$1" 2>&1 | grep -E "Fertig|Error|Traceback|File|Reference"
