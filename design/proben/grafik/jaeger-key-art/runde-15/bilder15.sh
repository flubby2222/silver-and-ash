#!/bin/bash
# Runde 15: alle Bildsaetze. Aufruf: bash bilder15.sh [bilder|haar]   (ohne Argument erst bauen und pruefen, siehe pruefen15.sh)
# alt/neu laufen ueber tools/rundum-blatt.py --vergleich: Runde 14 oben, Runde 15 unten.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger15_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
ALT_MIT="$HERE/../runde-14/jaeger14_erhoben.glb"; ALT_OHNE="$HERE/../runde-14/jaeger14_ohne_hut_erhoben.glb"
MIT="$HERE/jaeger15_erhoben.glb"; OHNE="$HERE/jaeger15_ohne_hut_erhoben.glb"
[ -z "$1" ] && bash pruefen15.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Haar ohne Hut: 14 oben, 15 unten; hinten, seitlich, schraeg vorn
blatt "$OHNE" "$HERE" --vergleich "$ALT_OHNE" --ansichten 180,90,45:15 --ziel 0,1.63,0 --ausschnitt 0.46 --tiefe 0.40 \
  --width 480 --height 540 --name haar_alt_neu.png
[ "$1" = "haar" ] && exit 0

# 2) Kopf nah ohne Hut (vorn, Seite, schraeg vorn, hinten) und Oberkopf (Scheitel, Ansatz)
L=()
for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
  set -- $v
  JAEGER_MODELL="$OHNE" b nah x "$T/k_$2.png" "$1" -0.01,1.66,0.0 1.0 85 500x600
  L+=("$T/k_$2.png")
done
st "$HERE/kopf_nah_ohne_hut.png" "${L[@]}"
JAEGER_MODELL="$OHNE" b nah x "$T/o1.png" 0,1,0.15 -0.01,1.68,0.0 0.75 85 500x500
JAEGER_MODELL="$OHNE" b nah x "$T/o2.png" 0.4,0.8,0.6 -0.01,1.68,0.0 0.75 85 500x500
JAEGER_MODELL="$OHNE" b nah x "$T/o3.png" -0.5,0.8,-0.5 -0.01,1.68,0.0 0.75 85 500x500
st "$HERE/oberkopf_ohne_hut.png" "$T/o1.png" "$T/o2.png" "$T/o3.png"

# 3) Taille vorn: 14 oben, 15 unten (vorn, leicht links, leicht rechts, schraeg unten)
blatt "$MIT" "$HERE" --vergleich "$ALT_MIT" --ansichten 0,25,335,0:-12 --ziel 0,0.86,0 --ausschnitt 0.80 --tiefe 0.45 \
  --width 450 --height 560 --name taille_vorn_alt_neu.png

# 4) Rundum-Blatt beider Fassungen, Spielaufloesung ohne Hut
blatt "$MIT" "$HERE" --name rundum_blatt_mit_hut.png
blatt "$OHNE" "$HERE" --name rundum_blatt_ohne_hut.png
JAEGER_MODELL="$OHNE" b gegenlicht x "$HERE/spielaufloesung_854x480_ohne_hut.png" schraeg 854x480
echo fertig
