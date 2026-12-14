#!/bin/bash
# Runde 14: baut beide Fassungen (mit Hut: Haar aus 13b; ohne Hut: Locken, Scheitel, Stirnsträhnen) und prueft beide mit
# tools/models/figur_pruefen.ps1. Aufruf: bash pruefen14.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  "$BL" --background --python jaeger14.py 2>&1 | grep -E "DREIECKE|HANDGELENK|Error|Traceback" -A2
  JAEGER_HUT=aus "$BL" --background --python jaeger14.py 2>&1 | grep -E "DREIECKE|Error|Traceback" -A2
fi
# Weste: der Oberteil gehoert zum Rumpf (body), der Schoss unter dem Guertel entfaellt in Runde 14 -> body:coat deckt sie ab.
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3"; }
echo "===== mit Hut"
pr jaeger14_erhoben.glb "$GEMEINSAM;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
echo "===== ohne Hut"
pr jaeger14_ohne_hut_erhoben.glb "$GEMEINSAM;hair_fringe,hair_part:head" ""
