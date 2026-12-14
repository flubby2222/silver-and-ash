#!/bin/bash
# Erzeugt beide Haarvarianten der Runde 13 und alle Abgabebilder.  Aufruf:  bash bilder13.sh [modell|bilder|alles]
#   jaeger13_erhoben.glb = offenes Haar,  jaeger13_zopf_erhoben.glb = Zopf mit roter Schleife
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"
ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger13_bilder"
mkdir -p "$TMP"
TMPW="$(cd "$TMP" && pwd -W)"
OFFEN="$HERE/jaeger13_erhoben.glb"; ZOPF="$HERE/jaeger13_zopf_erhoben.glb"
WHAT="${1:-alles}"
if [ "$WHAT" != "bilder" ]; then
  "$BL" --background --python jaeger13.py 2>&1 | grep -E "DREIECKE|Error|Traceback"
  JAEGER_HAAR=zopf JAEGER_AUS="$ZOPF" "$BL" --background --python jaeger13.py 2>&1 | grep -E "DREIECKE|Error|Traceback"
fi
[ "$WHAT" = "modell" ] && exit 0
b() { "$BL" --background --python buehne13.py -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
nah() { b nah x "$TMPW/$1.png" "$2" "$3" "$4" "$5" "$6"; }
stitch() { "$BL" --background --python nebeneinander.py -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }

# Kopf B ohne und mit Hut (oben ohne, unten mit), offenes Haar und Zopf
bash kopfansichten.sh "$TMPW/ko_ohne.png" "$TMPW/ka"
bash kopfansichten.sh "$TMPW/ko_mit.png" "$TMPW/ka" mit_hut
"$BL" --background --python nebeneinander.py -- "$HERE/nah_kopf.png" "$TMPW/ko_ohne.png" "$TMPW/ko_mit.png" --senkrecht 2>&1 | grep -E "Error|Trace"
JAEGER_MODELL="$ZOPF" bash kopfansichten.sh "$TMPW/kz_ohne.png" "$TMPW/kz"
JAEGER_MODELL="$ZOPF" bash kopfansichten.sh "$TMPW/kz_mit.png" "$TMPW/kz" mit_hut
"$BL" --background --python nebeneinander.py -- "$HERE/nah_kopf_zopf.png" "$TMPW/kz_ohne.png" "$TMPW/kz_mit.png" --senkrecht 2>&1 | grep -E "Error|Trace"

# Haarvarianten nebeneinander mit Hut: links offen, rechts Zopf
for m in offen zopf; do
  [ $m = offen ] && export JAEGER_MODELL="$OFFEN" || export JAEGER_MODELL="$ZOPF"
  nah hv_${m}_hinten 0,0.06,-1 -0.01,1.50,0.0 1.5 70 600x800
  nah hv_${m}_seite  1,0.06,0  -0.01,1.50,0.0 1.5 70 600x800
  b gegenlicht x "$TMPW/hv_${m}_gl.png" schraeg 800x800
  b gegenlicht x "$TMPW/hv_${m}_glh.png" hinten 800x800
done
unset JAEGER_MODELL
stitch "$HERE/haar_varianten_hinten.png" "$TMPW/hv_offen_hinten.png" "$TMPW/hv_zopf_hinten.png"
stitch "$HERE/haar_varianten_seite.png" "$TMPW/hv_offen_seite.png" "$TMPW/hv_zopf_seite.png"
stitch "$HERE/haar_varianten_gegenlicht.png" "$TMPW/hv_offen_gl.png" "$TMPW/hv_zopf_gl.png" "$TMPW/hv_offen_glh.png" "$TMPW/hv_zopf_glh.png"

nah h1 0.3,0.15,1    0.454,1.358,0.115 0.55 70 600x600    # Griffhand vorn
nah h2 1,0.1,0.1     0.454,1.358,0.115 0.55 70 600x600    # Griffhand Seite
nah h3 -0.4,0.1,-1   0.454,1.358,0.115 0.55 70 600x600    # Griffhand hinten
nah h4 -0.3,0.1,1    -0.237,0.840,0.019 0.55 70 600x600   # freie Hand vorn
nah h5 -1,0.1,0.1    -0.237,0.840,0.019 0.55 70 600x600   # freie Hand Seite
stitch "$HERE/nah_haende.png" "$TMPW/h1.png" "$TMPW/h2.png" "$TMPW/h3.png" "$TMPW/h4.png" "$TMPW/h5.png"

b gegenlicht x "$HERE/gegenlicht_schraeg_hinten.png" schraeg 1280x800
JAEGER_MODELL="$ZOPF" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_zopf.png" schraeg 1280x800
b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
JAEGER_MODELL="$ZOPF" b gegenlicht x "$HERE/spielaufloesung_854x480_zopf.png" schraeg 854x480
for v in "0,0.05,1 vorn" "0.62,0.12,0.78 schraeg" "0,0.05,-1 hinten"; do   # links Runde 12, rechts Runde 13 (offen)
  set -- $v
  JAEGER_BEIDE=1 b nah x "$TMPW/v_$2.png" "$1" 0,0.92,0 4.4 50 800x900
done
stitch "$HERE/vergleich_r12_r13.png" "$TMPW/v_vorn.png" "$TMPW/v_schraeg.png" "$TMPW/v_hinten.png"

b vergleich x "$TMPW/a_spiel_s.png" spiel schraeg
b vergleich x "$TMPW/a_fig_s.png" figur schraeg
stitch "$HERE/vergleich_aermel_spiel.png" "$TMPW/a_spiel_s.png" "$TMPW/a_fig_s.png"
b groesse x "$HERE/groesse_neben_spielfiguren.png"
"$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$OFFEN" "$HERE" --mirror 2>&1 | grep -E "Error|Traceback"
echo fertig
