#!/bin/sh
# Rendert Ansichten einer Variante: rendern.sh <variante> [ansichten] [breite] [samples] [ausgabeordner]  -> <variante>/
# Modelle ueber JAEGER_GLB und SCHLOSS_GLB (nur gelesen):
#   Jaeger: Worktree jaeger-schlank, runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb (Branch feat/jaeger-figur-938)
#   Schloss G: Branch feat/schloss-key-art-939, design/proben/grafik/schloss-key-art/runde-6/modelle/schloss_g.glb
#   (vorher mit "git show <branch>:<pfad> > $TEMP/steam_modelle/schloss_g.glb" ablegen)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
J="${JAEGER_GLB:?JAEGER_GLB setzen: Jaeger-Key-Art Runde 25, design/proben/grafik/jaeger-key-art/runde-25/jaeger_final_gurt_unter_mit_hut_keyart.glb}"
S="${SCHLOSS_GLB:-$TEMP/steam_modelle/schloss_g.glb}"
"$BL" --background --python "$D/szene.py" -- --variante "$1" --ansichten "${2:-breit,lib,hero}" \
  --breite "${3:-3840}" --samples "${4:-48}" --aus "${5:-$D/$1}" --jaeger "$J" --schloss "$S" 2>&1 | grep -E "Fertig|Error|Traceback|File |Reference|rror"
