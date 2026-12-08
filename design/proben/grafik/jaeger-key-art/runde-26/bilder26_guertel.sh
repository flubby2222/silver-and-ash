#!/bin/bash
# Runde 26 Guertel (#938): Bilder. Aufruf: bash bilder26_guertel.sh (setzt die GLBs aus runde-25 und runde-26 voraus)
#  a) Rundum-Blatt mit und ohne Hut (Key-Art-Fassung)
#  b) Vorher/Nachher Guertelbereich: oben Runde 25, unten Runde 26; vorn, Seite, hinten, schraeg hinten
#  c) Nahansicht der Seite, 26 cm Ausschnitt: wie flach der Guertel anliegt
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."; RB="$ROOT/tools/rundum-blatt.py"
A="$HERE/../runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb"; N="$HERE/jaeger_final_guertel_mit_hut_keyart.glb"
TMP="${TMPDIR:-/tmp}/jaeger26g_bilder"; rm -rf "$TMP"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
rb() { "$BL" --background --python "$RB" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
for h in mit ohne; do
  rb "$HERE/jaeger_final_guertel_${h}_hut_keyart.glb" "$T/r_$h" --mirror --width 570 --height 810 --name rundum.png
  cp "$T/r_$h/rundum.png" "$HERE/rundum_blatt_guertel_${h}_hut.png"
done
rb "$N" "$T/vn" --mirror --ansichten 0,90,180,135 --ziel 0,1.05,0 --ausschnitt 0.5 --vergleich "$A" --width 500 --height 500 --name vn.png
cp "$T/vn/vn.png" "$HERE/guertel_vorher_nachher_vorn_seite_hinten.png"
# Hinten gross (die Key-Art zeigt den Jaeger von hinten): oben 25, unten 26
rb "$N" "$T/hi" --mirror --ansichten 180,160,200 --ziel 0,1.05,0 --ausschnitt 0.42 --vergleich "$A" --width 560 --height 560 --name hi.png
cp "$T/hi/hi.png" "$HERE/guertel_vorher_nachher_hinten_gross.png"
# Seite nah: oben 25, unten 26; rechte und linke Seite
rb "$N" "$T/sn" --mirror --ansichten 90,270 --ziel 0,1.06,0 --ausschnitt 0.26 --vergleich "$A" --width 700 --height 700 --name sn.png
cp "$T/sn/sn.png" "$HERE/guertel_seite_nah_25_oben_26_unten.png"
echo fertig
