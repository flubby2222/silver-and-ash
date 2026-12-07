#!/bin/bash
# Kopf nah aus vier Winkeln plus Oberkopf, nebeneinander. Aufruf: MODELL=pfad.glb OUT=bild.png [HUTAUS=1] bash kopf_ansichten.sh
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; R13="$(pwd -W)/../runde-13"
TMP="${TMPDIR:-/tmp}/kopf14"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
L=()
for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten" "0.3,0.9,0.3 oben"; do
  set -- $v
  JAEGER_MODELL="$MODELL" HUT_AUS="$HUTAUS" "$BL" --background --python "$R13/buehne13.py" -- nah x "$T/$2.png" "$1" -0.01,1.66,0.0 1.0 85 500x600 2>&1 | grep -E "Error|Traceback"
  L+=("$T/$2.png")
done
"$BL" --background --python "$R13/nebeneinander.py" -- "$OUT" "${L[@]}" 2>&1 | grep -E "Error|Traceback"
exit 0
