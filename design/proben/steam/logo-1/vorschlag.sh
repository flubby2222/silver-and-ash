#!/bin/sh
# Vorschlag: groessere Logo-Breite auf Header, Kapsel klein und Hauptbild (das neue Logo ist flacher als der Platzhalter).
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
python "$D/tabelle_l1.py"
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$D/../key-art-9e" --tabelle "$D/ausschnitte-l1.json" --variante l1 \
   --aus "$D/vorschlag-a" --logo-stil A --nur header,kapsel_klein,main 2>&1 | grep -iE "error|Trace|Logo"
echo FERTIG
