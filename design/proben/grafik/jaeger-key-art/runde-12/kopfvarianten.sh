#!/bin/bash
# Kopfvarianten A, B, C fuer nah_kopf.png: je ein reduziertes Modell (Koerper, Kopf, Haar, Mantel), ohne Hut, drei Ansichten.
# Aufruf: bash kopfvarianten.sh <tmp-ordner (Windows-Pfad)>
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"
T="$1"
for k in A B C; do
  JAEGER_KOPF=$k JAEGER_TEIL=koerper,kopf,haar,mantel JAEGER_AUS="$T/kopf_$k.glb" "$BL" --background --python jaeger12.py 2>&1 | grep -E "TEIL head|Error|Traceback"
  for v in "0.05,0.04,1 vorn" "0.62,0.10,0.78 schraeg" "1,0.04,0 seite"; do
    set -- $v
    JAEGER_MODELL="$T/kopf_$k.glb" HUT_AUS=1 "$BL" --background --python buehne12.py -- nah x "$T/kv_${k}_$2.png" "$1" -0.01,1.70,0.02 0.85 85 500x600 2>&1 | grep -E "Error|Traceback"
  done
  "$BL" --background --python nebeneinander.py -- "$T/kv_$k.png" "$T/kv_${k}_vorn.png" "$T/kv_${k}_schraeg.png" "$T/kv_${k}_seite.png" 2>&1 | grep -E "Error|Trace"
done
"$BL" --background --python nebeneinander.py -- --senkrecht "$HERE/nah_kopf.png" "$T/kv_A.png" "$T/kv_B.png" "$T/kv_C.png" 2>&1 | grep -E "Error|Trace"
