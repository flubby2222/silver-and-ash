#!/bin/bash
# Runde 13b: feineres offenes Haar, Hut an Kopf B und Haar angepasst. Zwei Fassungen: mit Hut, ohne Hut (JAEGER_HUT=aus).
# Aufruf: bash bilder13b.sh [bilder]     (ohne Argument erst bauen und pruefen, siehe pruefen13b.sh)
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger13b_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
ALT="$R13/jaeger13_erhoben.glb"; MIT="$HERE/jaeger13b_erhoben.glb"; OHNE="$HERE/jaeger13b_ohne_hut_erhoben.glb"
[ "$1" != "bilder" ] && bash pruefen13b.sh 2>&1 | grep -v "INFO\|TEIL\|^--"
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
ANS=("0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten")

# 1) Haar alt (Runde 13) gegen neu: je Ansicht links alt, rechts neu; oben ohne Hut, unten mit Hut
for v in "0,0.05,-1 hinten" "1,0.05,0 seite" "0.6,0.08,0.8 schraegvorn"; do
  set -- $v
  JAEGER_MODELL="$ALT" HUT_AUS=1 b nah x "$T/${2}_ohne_alt.png" "$1" -0.01,1.62,0.0 1.05 85 500x600
  JAEGER_MODELL="$OHNE"          b nah x "$T/${2}_ohne_neu.png" "$1" -0.01,1.62,0.0 1.05 85 500x600
  JAEGER_MODELL="$ALT"           b nah x "$T/${2}_mit_alt.png"  "$1" -0.01,1.62,0.0 1.05 85 500x600
  JAEGER_MODELL="$MIT"           b nah x "$T/${2}_mit_neu.png"  "$1" -0.01,1.62,0.0 1.05 85 500x600
  st "$T/${2}_ohne.png" "$T/${2}_ohne_alt.png" "$T/${2}_ohne_neu.png"
  st "$T/${2}_mit.png" "$T/${2}_mit_alt.png" "$T/${2}_mit_neu.png"
  st --senkrecht "$HERE/haar_alt_neu_$2.png" "$T/${2}_ohne.png" "$T/${2}_mit.png"
done
JAEGER_MODELL="$ALT" b gegenlicht x "$T/gl_alt.png" schraeg 900x800
JAEGER_MODELL="$MIT" b gegenlicht x "$T/gl_neu.png" schraeg 900x800
st "$HERE/haar_alt_neu_gegenlicht.png" "$T/gl_alt.png" "$T/gl_neu.png"

# 2) je Fassung: Kopf nah (vorn, Seite, schraeg vorn, hinten), Gegenlicht schraeg hinten, Rundum-Blatt, Spielaufloesung
for f in mit ohne; do
  [ $f = mit ] && M="$MIT" || M="$OHNE"
  L=()
  for v in "${ANS[@]}"; do
    set -- $v
    JAEGER_MODELL="$M" b nah x "$T/k_${f}_$2.png" "$1" -0.01,1.66,0.0 1.0 85 500x600
    L+=("$T/k_${f}_$2.png")
  done
  st "$HERE/kopf_nah_${f}_hut.png" "${L[@]}"
  JAEGER_MODELL="$M" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_${f}_hut.png" schraeg 1280x800
  JAEGER_MODELL="$M" b gegenlicht x "$HERE/spielaufloesung_854x480_${f}_hut.png" schraeg 854x480
  "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$M" "$HERE" --mirror --name "rundum_blatt_${f}_hut.png" 2>&1 | grep -E "Error|Traceback"
done
# Oberkopf ohne Hut von schraeg oben (Scheitel und Oberkopf muessen sauber sein)
JAEGER_MODELL="$OHNE" b nah x "$T/o1.png" 0.3,0.9,0.3 -0.01,1.70,0.0 0.8 85 500x500
JAEGER_MODELL="$OHNE" b nah x "$T/o2.png" -0.3,0.9,-0.4 -0.01,1.70,0.0 0.8 85 500x500
st "$HERE/oberkopf_ohne_hut.png" "$T/o1.png" "$T/o2.png"
echo fertig
