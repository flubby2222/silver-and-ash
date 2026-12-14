#!/bin/bash
# Runde 26 (#938): Gegenlicht-Bilder beider Haltungen vor rotem Himmel, Blatt erhoben gegen gesenkt, Vergleich im Studiolicht.
# Aufruf: bash bilder26.sh  (setzt die GLBs voraus: runde-25 und runde-26)
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."; NB="$HERE/../runde-13/nebeneinander.py"
TMP="${TMPDIR:-/tmp}/jaeger26_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
E="$HERE/../runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb"; G="$HERE/jaeger_final_gesenkt_mit_hut_keyart.glb"
st() { "$BL" --background --python "$NB" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
for h in erhoben gesenkt; do
  m="$E"; [ $h = gesenkt ] && m="$G"
  "$BL" --background --python "$ROOT/tools/models/drehfilm.py" -- "$m" "$T/gl_$h" --licht himmelrot --breite 540 --hoehe 810 \
    --winkel 0,90,135,180 2>&1 | grep -E "Error|Traceback"
  # vorn, Seite, schraeg hinten, hinten
  st "$HERE/gegenlicht_$h.png" "$T/gl_${h}_w000.png" "$T/gl_${h}_w090.png" "$T/gl_${h}_w135.png" "$T/gl_${h}_w180.png"
done
# Blatt: erhoben (hinten, schraeg hinten) neben gesenkt (hinten, schraeg hinten)
st "$HERE/gegenlicht_erhoben_vs_gesenkt.png" "$T/gl_erhoben_w180.png" "$T/gl_erhoben_w135.png" "$T/gl_gesenkt_w180.png" "$T/gl_gesenkt_w135.png"
# Studiolicht: oben erhoben, unten gesenkt; vorn, Seite, schraeg hinten, hinten
"$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$G" "$T/studio" --mirror --ansichten 0,90,135,180 \
  --vergleich "$E" --width 450 --height 640 --name haltungen_studio.png 2>&1 | grep -E "Error|Traceback"
cp "$T/studio/haltungen_studio.png" "$HERE/haltungen_studiolicht_erhoben_oben_gesenkt_unten.png"
echo fertig
