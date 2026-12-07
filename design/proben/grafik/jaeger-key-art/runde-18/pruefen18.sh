#!/bin/bash
# Runde 18: baut die Varianten A, B, C mit Hut (je Atlas 128 und 1024) und die Empfehlung ohne Hut, dann die Pruefungen:
# figur_pruefen.ps1 (Durchdringung der neuen Teile: Dolch, Bandelier, Pelerine, Revers, Saum gegen Beine) und
# textur_pruefen.py (Groesse, Farbzahl, Palette; Haarbraun als Zusatzreihe, Haut als gemeldetes Extra).
# Aufruf: bash pruefen18.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
EMPFEHLUNG=a
if [ "$1" != "nurpruefen" ]; then
  for v in A B C; do
    JAEGER_VARIANTE=$v JAEGER_HUT=an "$BL" --background --python jaeger18.py 2>&1 | grep -E "DREIECKE Variante|Error|Traceback" -A1
  done
  JAEGER_VARIANTE=${EMPFEHLUNG^^} JAEGER_HUT=aus "$BL" --background --python jaeger18.py 2>&1 | grep -E "DREIECKE Variante|Error|Traceback" -A1
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff;leg:coat"
DOLCH="sheath,sheath_fittings,dagger_grip,dagger_guard,dagger_straps:body,coat,belt,arm,hand,hair,leg"
declare -A TEILE=(
  [a]="bandolier,charges,charge_caps,pouch:body,arm,collar,hair,jabot,hand"
  [b]="pelerine,clasp:body,arm,collar,hair,jabot,hand"
  [c]="lapel,pocket_flap:body,arm,collar,hair,jabot,hand"
)
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3"; }
for v in a b c; do
  echo "===== Variante ${v^^} mit Hut"
  pr "jaeger18_mit_hut_$v.glb" "$GEMEINSAM;$DOLCH;${TEILE[$v]};hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
done
echo "===== Variante ${EMPFEHLUNG^^} ohne Hut"
pr "jaeger18_ohne_hut_$EMPFEHLUNG.glb" "$GEMEINSAM;$DOLCH;${TEILE[$EMPFEHLUNG]};hair_part:head" ""
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for s in mit_hut_a mit_hut_b mit_hut_c "ohne_hut_$EMPFEHLUNG"; do
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
done
