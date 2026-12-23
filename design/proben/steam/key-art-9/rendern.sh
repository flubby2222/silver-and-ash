#!/bin/sh
# Rendert Ansichten einer Variante: rendern.sh <variante> [ansichten] [breite] [samples] [ausgabeordner] [weitere szene.py-Argumente, z. B. --spiegeln 0 --kreuze 4]  -> <variante>/
# Modelle (nur gelesen, nicht eingecheckt) in modelle/: jaeger.glb = Grafikdesigner-Jaeger Runde 25 (main), schloss_g.glb = Schloss G Runde 6 (Branch feat/schloss-key-art-939)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
J="${JAEGER_GLB:-$D/modelle/jaeger.glb}"
S="${SCHLOSS_GLB:-$D/modelle/schloss_g.glb}"
V="$1"; A="${2:-breit,lib,hero}"; B="${3:-3840}"; N="${4:-48}"; O="${5:-$D/$V}"
if [ $# -gt 5 ]; then shift 5; else set --; fi
"$BL" --background --python "$D/szene.py" -- --variante "$V" --ansichten "$A" \
  --breite "$B" --samples "$N" --aus "$O" --jaeger "$J" --schloss "$S" "$@" 2>&1 | grep -E "Fertig|BAUMPRUEFUNG|HANDMASKE|SCHOSS|Error|Traceback|File |Reference|rror"
