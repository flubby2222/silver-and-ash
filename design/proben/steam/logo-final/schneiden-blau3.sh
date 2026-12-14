#!/bin/sh
# Logo final: Schild B_L1B3 (blau mit roten Akzenten; S1-Lombarde, vereinte Form mit Fase) auf Key-Art 9f, alle Steam-Formate.
# Voraussetzung: runde-9f/ mit Ansichten key-art-{breit,kapsel,kopf,lib,hero}.png und Masken (siehe runde-9f/final.sh, rendern_rest.sh).
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
export SCHILD_CACHE="$D/cache"
rm -f "$D"/cache/B_L1B3*
"$BL" -b --python "$T/schild.py" -- "$D/blau3" B_L1B3 --breite 1800 --cache "$D/cache" 2>&1 | grep -iE "error|Trace"
echo SCHILD_FERTIG
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$D/../runde-9f" --tabelle "$D/ausschnitte-final.json" --variante l2b \
   --aus "$D/blau3/formate" --logo-stil B_L1B3 --logo-modul schild 2>&1 | grep -iE "error|Trace|Logo|ragt" > "$D/blau3/schnitt.log"
echo FERTIG
