#!/bin/sh
# Rendert Ansichten einer Variante: rendern.sh <variante> [ansichten] [breite] [samples] [ausgabeordner]  -> <variante>/
# Modelle (nur gelesen, nicht eingecheckt) in modelle/: jaeger.glb = origin/main:design/proben/grafik/jaeger-key-art/runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb,
#   schloss_g.glb = origin/feat/schloss-key-art-939:design/proben/grafik/schloss-key-art/runde-6/modelle/schloss_g.glb (per git show Ziel schreiben)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
J="${JAEGER_GLB:-$D/modelle/jaeger.glb}"
S="${SCHLOSS_GLB:-$D/modelle/schloss_g.glb}"
"$BL" --background --python "$D/szene.py" -- --variante "$1" --ansichten "${2:-breit,lib,hero}" \
  --breite "${3:-3840}" --samples "${4:-48}" --aus "${5:-$D/$1}" --jaeger "$J" --schloss "$S" 2>&1 | grep -E "Fertig|Error|Traceback|File |Reference|rror"
