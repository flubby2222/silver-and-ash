#!/bin/sh
# Je Format ein Bild: 9q oben, 9r unten (Originalgroesse). Aufruf: sh uebersicht.sh
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$D/vergleich-9q-9r"
for f in header main vertikal bibliothek kapsel_klein; do
  "$BL" -b --python "$D/../../../../tools/steam/vergleich.py" -- uebereinander "$D/../runde-9q/kapseln/gross/$f.png" "$D/kapseln/gross/$f.png" "$D/vergleich-9q-9r/$f.png" 2>&1 | grep -E "Error|Trace"
done
echo fertig
