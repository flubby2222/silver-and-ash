#!/bin/bash
# Runde 14: alle Bildsaetze. Aufruf: bash bilder14.sh [bilder]   (ohne Argument erst bauen und pruefen, siehe pruefen14.sh)
# Nahansichten und alt/neu laufen ueber tools/rundum-blatt.py (--ziel, --ausschnitt, --tiefe, --vergleich).
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger14_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
ALT_MIT="$HERE/../runde-13b/jaeger13b_erhoben.glb"; ALT_OHNE="$HERE/../runde-13b/jaeger13b_ohne_hut_erhoben.glb"
MIT="$HERE/jaeger14_erhoben.glb"; OHNE="$HERE/jaeger14_ohne_hut_erhoben.glb"
[ "$1" != "bilder" ] && bash pruefen14.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Haar ohne Hut: 13b links, 14 rechts
for v in "0,0.05,-1 hinten" "1,0.05,0 seite" "0.6,0.08,0.8 schraegvorn"; do
  set -- $v
  JAEGER_MODELL="$ALT_OHNE" b nah x "$T/${2}_alt.png" "$1" -0.01,1.62,0.0 1.05 85 500x600
  JAEGER_MODELL="$OHNE"     b nah x "$T/${2}_neu.png" "$1" -0.01,1.62,0.0 1.05 85 500x600
  st "$HERE/haar_alt_neu_$2.png" "$T/${2}_alt.png" "$T/${2}_neu.png"
done

# 2) je Fassung: Kopf nah, Gegenlicht, Spielaufloesung, Rundum-Blatt
for f in mit ohne; do
  [ $f = mit ] && M="$MIT" || M="$OHNE"
  L=()
  for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
    set -- $v
    JAEGER_MODELL="$M" b nah x "$T/k_${f}_$2.png" "$1" -0.01,1.66,0.0 1.0 85 500x600
    L+=("$T/k_${f}_$2.png")
  done
  st "$HERE/kopf_nah_${f}_hut.png" "${L[@]}"
  JAEGER_MODELL="$M" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_${f}_hut.png" schraeg 1280x800
  JAEGER_MODELL="$M" b gegenlicht x "$HERE/spielaufloesung_854x480_${f}_hut.png" schraeg 854x480
  blatt "$M" "$HERE" --name "rundum_blatt_${f}_hut.png"
done
# Oberkopf ohne Hut: Scheitel, Stirnansatz, Stirnstraehnen
JAEGER_MODELL="$OHNE" b nah x "$T/o1.png" 0,1,0.15 -0.01,1.68,0.0 0.75 85 500x500
JAEGER_MODELL="$OHNE" b nah x "$T/o2.png" 0.4,0.8,0.6 -0.01,1.68,0.0 0.75 85 500x500
JAEGER_MODELL="$OHNE" b nah x "$T/o3.png" -0.5,0.8,0.5 -0.01,1.68,0.0 0.75 85 500x500
st "$HERE/oberkopf_ohne_hut.png" "$T/o1.png" "$T/o2.png" "$T/o3.png"

# 3) Hand alt (oben, 13b) und neu (unten): vorn, hinten, innen, aussen
blatt "$MIT" "$HERE" --vergleich "$ALT_MIT" --ansichten 0,180,270,90 --ziel 0.43,1.37,0.07 --ausschnitt 0.30 --tiefe 0.22 \
  --width 450 --height 500 --name hand_alt_neu.png
# 4) Taille alt (oben) und neu (unten): vorn, Seite, hinten, schraeg
blatt "$MIT" "$HERE" --vergleich "$ALT_MIT" --ansichten 0,270,180,315:20 --ziel 0,0.98,0 --ausschnitt 0.80 --tiefe 0.45 \
  --width 450 --height 560 --name taille_alt_neu.png
# 5) Beleg Fassung mit Hut: Kopf, Haar und Hut 13b (oben) gegen 14 (unten) - nur Hand und Taille sind neu
blatt "$MIT" "$HERE" --vergleich "$ALT_MIT" --ansichten 0,90,180,45:20 --ziel 0,1.66,0 --ausschnitt 0.50 \
  --width 420 --height 480 --name beleg_mit_hut_kopf_unveraendert.png
echo fertig
