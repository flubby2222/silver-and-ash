#!/bin/sh
# Rendert Ansichten einer Variante: rendern.sh <variante> [ansichten] [breite] [samples]  -> <variante>/
BL="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$(cd "$(dirname "$0")" && pwd)"
"$BL" --background --python "$D/szene.py" -- --variante "$1" --ansichten "${2:-breit,lib,hero}" \
  --breite "${3:-3840}" --samples "${4:-48}" --aus "$D/$1" 2>&1 | grep -E "Fertig|Error|Traceback|File |Reference"
