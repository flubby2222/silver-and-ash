#!/bin/sh
# Logo-Runde L1: Logos A/B/C neu rechnen und auf die 9e-Formate setzen (Platzierung aus der 9e-Tabelle, unveraendert).
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
K="$D/../key-art-9e"
"$BL" -b --python "$T/logo.py" -- "$D" --breite 1600 2>&1 | grep -iE "error|Trace"
for S in ${STILE:-A B C}; do
  s=$(echo $S | tr A-Z a-z)
  "$BL" -b --python "$T/zuschnitt.py" -- --dir "$K" --tabelle "$D/../key-art-9/ausschnitte.json" --variante n9e \
     --aus "$D/formate-$s" --logo-stil $S --nur header,kapsel_klein,main,bibliothek 2>&1 | grep -iE "error|Trace|Logo"
done
echo FERTIG
