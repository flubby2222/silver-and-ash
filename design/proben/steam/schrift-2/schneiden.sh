#!/bin/sh
# Schriftrunde S2: echte Fraktur. Probeblatt, Vergleich, Schild B_F, Header und kleine Kapsel auf der 9e-Key-Art.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
K="$D/../key-art-9e"
export SCHILD_CACHE="$D/cache"
"$BL" -b --python "$T/schrift.py" -- "$D" --nur fraktur 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/schrift_vergleich.py" -- "$D/vergleich.png" --stile fraktur,lombarde 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/schild.py" -- "$D" B_F --breite 1800 --cache "$D/cache" 2>&1 | grep -iE "error|Trace"
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$K" --tabelle "$D/../logo-2/ausschnitte-l2.json" --variante l2b \
   --aus "$D/formate-b_f" --logo-stil B_F --logo-modul schild --nur header,kapsel_klein 2>&1 | grep -iE "error|Trace|Logo"
echo FERTIG
