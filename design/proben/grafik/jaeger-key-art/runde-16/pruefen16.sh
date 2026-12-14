#!/bin/bash
# Runde 16: baut beide Fassungen mit Textur (128 fuers Spiel, 1024 fuer die Key-Art) und prueft sie:
# figur_pruefen.ps1 wie in Runde 15 (Form unveraendert), dazu textur_pruefen.py (Groesse, Farbzahl, Palette).
# Aufruf: bash pruefen16.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  for h in an aus; do
    JAEGER_HUT=$h "$BL" --background --python jaeger16.py 2>&1 | grep -E "DREIECKE|ATLAS |Error|Traceback" -A1
  done
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3"; }
echo "===== mit Hut"
pr jaeger16_mit_hut.glb "$GEMEINSAM;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
echo "===== ohne Hut"
pr jaeger16_ohne_hut.glb "$GEMEINSAM;hair_part:head" ""
# Haut liegt nicht in der Palette (Art Bible, Farben Regel 4: Spielfigur bleibt unveraendert); sie ist als Extra erlaubt
# und wird gezaehlt. Alle anderen Farben muessen aus der Hauptpalette stammen.
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for s in mit_hut ohne_hut; do
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
done
