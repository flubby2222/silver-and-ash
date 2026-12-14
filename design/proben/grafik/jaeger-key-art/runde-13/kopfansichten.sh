#!/bin/bash
# Kopf und Haar aus vier Richtungen (vorn, Seite, schraeg hinten, hinten) als ein Streifen.
# Aufruf: bash kopfansichten.sh <ausgabe.png> <tmp-ordner> [mit_hut]   (JAEGER_MODELL waehlt das Modell)
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
OUT="$1"; T="$2"; HUT="$3"; mkdir -p "$T"
[ -z "$HUT" ] && export HUT_AUS=1
for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "-0.62,0.10,-0.78 schraeghinten" "0,0.04,-1 hinten"; do
  set -- $v
  "$BL" --background --python buehne13.py -- nah x "$T/ka_$2.png" "$1" -0.01,1.64,0.0 1.0 85 500x600 2>&1 | grep -E "Error|Trace"
done
"$BL" --background --python nebeneinander.py -- "$OUT" "$T/ka_vorn.png" "$T/ka_seite.png" "$T/ka_schraeghinten.png" "$T/ka_hinten.png" 2>&1 | grep -E "Error|Trace"
exit 0
