#!/bin/sh
# Runde 9g: Logo B_L1B4 mittig ueber dem Baum, alle Formate. Aufruf: sh schneiden.sh [format,format]  (ohne Argument alle)
# Voraussetzung: key-art-/maske-/szene-<ansicht>.json fuer kopf, breit, kapsel, lib in diesem Ordner (final.sh 1 und 2).
# Das Schild kommt unveraendert aus logo-final/blau4/schild-b_l1b4.png (Cache des Zuschnitts) oder wird neu gerendert.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
L="$D/../logo-final"
T="$D/../../../../tools/steam"
export SCHILD_CACHE="$L/cache"
python "$T/logo_ueber_baum.py" --dir "$D" --tabelle "$L/ausschnitte-final.json" --variante l9g --hoehe header=0.86 > "$D/logo-lage.txt"
NUR=""
[ -n "$1" ] && NUR="--nur $1"
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$D" --tabelle "$L/ausschnitte-final.json" --variante l9g \
   --aus "$D/formate" --logo-stil B_L1B4 --logo-modul schild $NUR 2>&1 | grep -iE "error|Trace|Logo|ragt" > "$D/schnitt.log"
echo FERTIG
