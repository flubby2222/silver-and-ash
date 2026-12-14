#!/bin/bash
# Runde 15: baut beide Fassungen (mit Hut: Haar aus 13b; ohne Hut: flache Haarbaender ueber geschlossener Schale) und prueft beide mit
# tools/models/figur_pruefen.ps1. Aufruf: bash pruefen14.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  "$BL" --background --python jaeger15.py 2>&1 | grep -E "DREIECKE|HANDGELENK|Error|Traceback" -A2
  JAEGER_HUT=aus "$BL" --background --python jaeger15.py 2>&1 | grep -E "DREIECKE|Error|Traceback" -A2
fi
# Weste: der Oberteil gehoert zum Rumpf (body), der Schoss unter dem Guertel entfaellt in Runde 14 -> body:coat deckt sie ab.
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3"; }
echo "===== mit Hut"
pr jaeger15_erhoben.glb "$GEMEINSAM;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
echo "===== ohne Hut"
# Baender und Schale wurzeln wie in 13b/14 absichtlich 6 mm unter der Kappe (Wirbel, y ~ 1,72-1,75): diese Schnitte mit head
# sind von hair_mass verdeckt. Streng geprueft wird der Scheitelstreifen; Wurzeltiefe zum Vergleich mit Runde 14 einzeln.
pr jaeger15_ohne_hut_erhoben.glb "$GEMEINSAM;hair_part:head" ""
echo "===== Wurzeln unter der Kappe (erwartet: nur am Wirbel, Runde 14 ebenso)"
pr jaeger15_ohne_hut_erhoben.glb "hair_locks,hair_back:head" "" | grep -i durchdr
