#!/bin/bash
# Pistolenhand aus vier Winkeln (vorn, hinten, innen, aussen) nebeneinander.
# Aufruf: bash hand_ansichten.sh modell.glb ausgabe.png [ziel x,y,z]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; R13="../runde-13"
TMP="${TMPDIR:-/tmp}/jaeger14_hand"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
MODELL="$1"; OUT="$2"; Z="${3:-0.43,1.375,0.075}"; L=()
for v in "0.25,0.1,1 vorn" "-0.25,0.1,-1 hinten" "-1,0.15,0.25 innen" "1,0.15,0.1 aussen"; do set -- $v
  JAEGER_MODELL="$MODELL" "$BL" --background --python "$R13/buehne13.py" -- nah x "$T/$2.png" "$1" "$Z" ${DIST:-0.42} 70 450x500 2>&1 | grep -E "Error|Trace"
  L+=("$T/$2.png"); done
"$BL" --background --python "$R13/nebeneinander.py" -- "$OUT" "${L[@]}" 2>&1 | grep -E "Error|Trace"; exit 0
