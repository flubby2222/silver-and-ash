#!/bin/sh
# Schriftrunde S4: Lombarde neu. Probeblatt, Vergleich S1/S4, Schild B_L4 (normal, dunkel, rot), Header und kleine Kapsel.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
K="$D/../key-art-9e"
export SCHILD_CACHE="$D/cache"
rm -f "$D"/cache/B_L4*
"$BL" -b --python "$T/schrift.py" -- "$D" --nur lombarde4 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/schrift_vergleich.py" -- "$D/vergleich.png" --text "SILVER & ASH" --stile lombarde,lombarde4 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/schild.py" -- "$D" B_L4 --breite 1800 --cache "$D/cache" 2>&1 | grep -iE "error|Trace"
echo SCHILD_FERTIG
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$K" --tabelle "$D/ausschnitte-l4.json" --variante l2b \
   --aus "$D/formate-b_l4" --logo-stil B_L4 --logo-modul schild --nur header,kapsel_klein 2>&1 | grep -iE "error|Trace|Logo"
echo FERTIG
