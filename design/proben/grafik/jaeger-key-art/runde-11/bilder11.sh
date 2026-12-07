#!/bin/bash
# Erzeugt das Low-Poly-Modell der Runde 11 und alle Abgabebilder.  Aufruf:  bash bilder11.sh [modell|bilder|alles]
#   modell = nur jaeger11_erhoben.glb bauen;  bilder = nur die Bilder (Modell unveraendert);  alles = beides (Standard)
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"
ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger11_bilder"
mkdir -p "$TMP"
TMPW="$(cd "$TMP" && pwd -W)"
WHAT="${1:-alles}"
if [ "$WHAT" != "bilder" ]; then
  "$BL" --background --python jaeger11.py 2>&1 | grep -E "LOW|DREIECKE|Error|Traceback|scheitert"
fi
[ "$WHAT" = "modell" ] && exit 0
b() { "$BL" --background --python buehne11.py -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
nah() { b nah x "$TMPW/$1.png" "$2" "$3" "$4" "$5" "$6"; }
stitch() { "$BL" --background --python nebeneinander.py -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }

# Kopf mit und ohne Hut (oben mit, unten ohne)
for h in mit ohne; do
  [ $h = ohne ] && export HUT_AUS=1
  nah k_${h}_vorn    0.05,0.04,1       -0.01,1.70,0.02 0.85 85 500x600
  nah k_${h}_schraeg 0.62,0.10,0.78    -0.01,1.70,0.02 0.85 85 500x600
  nah k_${h}_seite   1,0.04,0          -0.01,1.70,0.02 0.85 85 500x600
  nah k_${h}_hinten  -0.62,0.16,-0.78  -0.01,1.70,0.02 0.85 85 500x600
  stitch "$TMPW/k_$h.png" "$TMPW/k_${h}_vorn.png" "$TMPW/k_${h}_schraeg.png" "$TMPW/k_${h}_seite.png" "$TMPW/k_${h}_hinten.png"
  unset HUT_AUS
done
stitch --senkrecht "$HERE/nah_kopf.png" "$TMPW/k_mit.png" "$TMPW/k_ohne.png"
KOPF_NAH=1 b gegenlicht x "$HERE/nah_kopf_profil_gegenlicht.png" seite 900x700

nah h1 0.35,0.1,-0.9 0.30,1.10,0.10 1.7 60 700x700
nah h2 0.2,0.1,1     0.15,1.05,0.15 1.7 60 700x700
nah h3 1,0.05,0.1    0.30,1.20,0.10 1.5 60 700x700
stitch "$HERE/nah_haende.png" "$TMPW/h1.png" "$TMPW/h2.png" "$TMPW/h3.png"

nah r1 0,0.1,-1      -0.05,1.0,-0.1 2.6 60 700x900
nah r2 -0.7,0.1,-0.7 -0.05,1.0,-0.1 2.6 60 700x900
stitch "$HERE/nah_mantel_ruecken.png" "$TMPW/r1.png" "$TMPW/r2.png"

nah s1 -0.6,0.2,-0.8 0,0.35,0    1.9 60 700x800
nah s2 1,0.1,0       0,0.35,0.05 1.9 60 700x800
nah s3 0.3,0.15,1    0,0.35,0.05 1.9 60 700x800
stitch "$HERE/nah_stiefel.png" "$TMPW/s1.png" "$TMPW/s2.png" "$TMPW/s3.png"

b gegenlicht x "$HERE/gegenlicht_schraeg_hinten.png" schraeg 1280x800
b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
JAEGER_BEIDE=1 b gegenlicht x "$TMPW/v_gl.png" schraeg 1280x800
for v in "0,0.05,1 vorn" "0.62,0.12,0.78 schraeg" "0,0.05,-1 hinten"; do   # links Runde 10, rechts Runde 11
  set -- $v
  JAEGER_BEIDE=1 b nah x "$TMPW/v_$2.png" "$1" 0,0.92,0 4.4 50 800x900
done
stitch "$HERE/vergleich_r10_r11.png" "$TMPW/v_vorn.png" "$TMPW/v_schraeg.png" "$TMPW/v_hinten.png"

b vergleich x "$TMPW/a_spiel_s.png" spiel schraeg
b vergleich x "$TMPW/a_fig_s.png" figur schraeg
b vergleich x "$TMPW/a_spiel_w.png" spiel seite
b vergleich x "$TMPW/a_fig_w.png" figur seite
stitch "$HERE/vergleich_aermel_spiel.png" "$TMPW/a_spiel_s.png" "$TMPW/a_fig_s.png" "$TMPW/a_spiel_w.png" "$TMPW/a_fig_w.png"

b groesse x "$HERE/groesse_neben_spielfiguren.png"
"$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$HERE/jaeger11_erhoben.glb" "$HERE" --mirror 2>&1 | grep -E "Error|Traceback"
echo fertig
