#!/bin/sh
# Runde 9h: Funkenflug fuer Header und Main. Voraussetzung: hintergrund.sh (key-art-kopf.png, key-art-breit.png ohne Asche).
# Schritt 1: Zuschnitt ohne und mit Logo (Tabelle l9g wie 9g). Schritt 2: tools/steam/funkenflug.py je Format.
# Aufruf: sh animieren.sh header|main
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
L="$D/../logo-final"
T="$D/../../../../tools/steam"
F="$1"
shift
export SCHILD_CACHE="$L/cache"
# Sperre (Anteile des Formats): Kopf und Hut des Jaegers
if [ "$F" = "header" ]; then SP="0.74,0.20,0.98,0.52"; else SP="0.66,0.12,0.97,0.40"; fi
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$D" --tabelle "$L/ausschnitte-final.json" --variante l9g --aus "$D/standbild/ohne" --ohne-logo --nur "$F" > /dev/null 2>&1
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$D" --tabelle "$L/ausschnitte-final.json" --variante l9g --aus "$D/standbild/mit" --logo-stil B_L1B4 --logo-modul schild --nur "$F" > /dev/null 2>&1
"$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$D/standbild/ohne/$F.png" --mit-logo "$D/standbild/mit/$F.png" --aus "$D" --name "$F" --sperre "$SP" "$@"
