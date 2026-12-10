#!/bin/sh
# Funkenflug-Animation (Parameter wie 9n) mit dem Standbild der gewaehlten Logo-Fassung. Aufruf: sh animieren.sh <header|main>
# Umgebung: FASSUNG=b|a|c (Vorgabe b), K=1.35. Ausgabe animation/<name>/<format>.{mp4,webm,gif} und -anfang/-mitte/-ende.png
# Voraussetzung: sh schnitt.sh standbild und sh schnitt.sh ohne (Standbilder), Tiefenkarten runde-9j/tiefe-kopf.exr und tiefe-breit.exr (tools/steam/tiefenkarte.sh)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
F="$1"
FASSUNG="${FASSUNG:-b}"; K="${K:-1.35}"
case "$FASSUNG" in a) NAME=a_schild ;; c) NAME=c_ohne ;; *) NAME="$K" ;; esac
case "$F" in
  header) TIEFE="$D/../runde-9j/tiefe-kopf.exr"; AUS_T="653,0,2650,1238"; HFOV=80 ;;
  main)   TIEFE="$D/../runde-9o/tiefe-breit.exr"; AUS_T="38,0,3763,2157"; HFOV=58 ;;
  *) echo "Aufruf: animieren.sh header|main"; exit 2 ;;
esac
MIT=""
[ "$FASSUNG" != "c" ] && MIT="--mit-logo $D/standbild/$NAME/$F.png"
mkdir -p "$D/animation/$NAME"
"$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$D/../runde-9h/standbild/ohne/$F.png" $MIT --aus "$D/animation/$NAME" --name "$F" \
   --tiefe "$TIEFE" --tiefe-ausschnitt "$AUS_T" --hfov "$HFOV" \
   --anzahl 125 --form partikel --spur 0.6 --nahrest 0.6 --staerke 1.6 --dauer 12 --kmin 3 --neigung 12
