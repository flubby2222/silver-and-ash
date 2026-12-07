#!/bin/bash
# Runde 17: baut beide Fassungen (mit/ohne Hut; je Atlas 128 und 1024) und prueft sie wie Runde 16:
# figur_pruefen.ps1 (Form unveraendert) und textur_pruefen.py (Groesse, Farbzahl, Palette; Haut als gemeldetes Extra).
# Aufruf: bash pruefen17.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  for h in an aus; do
    JAEGER_HUT=$h "$BL" --background --python jaeger17.py 2>&1 | grep -E "ATLAS |Error|Traceback" -A1
  done
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3"; }
echo "===== mit Hut"
pr jaeger17_mit_hut.glb "$GEMEINSAM;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
echo "===== ohne Hut"
pr jaeger17_ohne_hut.glb "$GEMEINSAM;hair_part:head" ""
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for s in mit_hut ohne_hut; do
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
done
