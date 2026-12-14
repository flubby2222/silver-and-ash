#!/bin/sh
# Schriftrunde S1: Schild B (Bronzeband) mit den drei Schriften auf den 9e-Formaten (Header, kleine Kapsel).
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
K="$D/../key-art-9e"
export SCHILD_CACHE="$D/cache"
"$BL" -b --python "$T/schrift.py" -- "$D" 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/schrift_vergleich.py" -- "$D/vergleich.png" 2>&1 | grep -iE "error|Trace"
for S in B_T B_S B_L; do
  s=$(echo $S | tr A-Z a-z)
  "$BL" -b --python "$T/zuschnitt.py" -- --dir "$K" --tabelle "$D/../logo-2/ausschnitte-l2.json" --variante l2b \
     --aus "$D/formate-$s" --logo-stil $S --logo-modul schild --nur header,kapsel_klein 2>&1 | grep -iE "error|Trace|Logo"
done
echo FERTIG
