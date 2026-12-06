#!/bin/sh
# Rendert die Master-Bilder (1920 x 960): rendern.sh <skizze> <variante> [samples]
BL="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$(cd "$(dirname "$0")" && pwd)"
"$BL" --background --python "$D/szene.py" -- --skizze "$1" --variante "$2" --breite 1920 --samples "${3:-48}" --aus "$D/$1" 2>&1 | grep -E "Fertig|Error|Traceback|File|Reference"
