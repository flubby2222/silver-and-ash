#!/bin/bash
# Taille (Weste, Guertel, Mantelansatz) aus vier Winkeln nah nebeneinander.
# Aufruf: bash taille_ansichten.sh modell.glb ausgabe.png
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; R13="../runde-13"
TMP="${TMPDIR:-/tmp}/jaeger14_taille"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
MODELL="$1"; OUT="$2"; L=()
for v in "0.05,0.05,1 vorn" "1,0.05,0.05 seite" "0,0.05,-1 hinten" "-0.7,0.25,0.7 schraeg"; do set -- $v
  JAEGER_MODELL="$MODELL" "$BL" --background --python "$R13/buehne13.py" -- nah x "$T/$2.png" "$1" 0.0,0.98,0.0 ${DIST:-1.25} 70 450x560 2>&1 | grep -E "Error|Trace"
  L+=("$T/$2.png"); done
"$BL" --background --python "$R13/nebeneinander.py" -- "$OUT" "${L[@]}" 2>&1 | grep -E "Error|Trace"; exit 0
