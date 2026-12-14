#!/bin/bash
# Runde 22 (#938): alle Bildsaetze. Aufruf: bash bilder22.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen22.sh)
# Vergleich jeweils: oben Runde 21, unten Runde 22 (Stiefel A). Varianten: oben B, Mitte C, unten A (Empfehlung).
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R21="$HERE/../runde-21"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger22_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
K21="$R21/jaeger_final_gurt_unter_mit_hut_keyart.glb"
K22="$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb"
[ -z "$1" ] && bash pruefen22.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }
MANTEL="coat_,pelerine,bandolier,charge,dagger,sheath"

# 1) Hose: ganze Beinpartie vorn, schraeg, Seite, hinten; mit Mantel und ohne Mantel (Schritt, Sitz, Falten)
blatt "$K22" "$HERE" --vergleich "$K21" --ansichten 0,45,90,180 --spalten 4 --ziel 0,0.72,0 --ausschnitt 0.95 \
  --width 420 --height 560 --name hose_21_vs_22.png
blatt "$K22" "$HERE" --vergleich "$K21" --ansichten 0,45,90,180 --spalten 4 --ziel 0,0.72,0 --ausschnitt 0.95 \
  --width 420 --height 560 --ohne "$MANTEL" --name hose_21_vs_22_ohne_mantel.png
# 2) Stiefel nah aus vier Richtungen (Mantel ausgeblendet, damit die Stulpe ganz zu sehen ist)
blatt "$K22" "$HERE" --vergleich "$K21" --ansichten 0,90,180,270 --spalten 4 --ziel 0,0.30,0 --ausschnitt 0.75 \
  --width 400 --height 400 --ohne coat_ --name stiefel_21_vs_22.png
# 3) Stiefel-Varianten B und C bauen (Temp) und mit A vergleichen
for v in B C; do
  if [ ! -f "$T/stiefel_$v""_keyart.glb" ] || [ -z "$1" ]; then
    JAEGER_STIEFEL=$v JAEGER_AUS="$T/stiefel_$v.glb" JAEGER_ATLAS="$T/atlas_$v" JAEGER_UV="$T/uv_$v.png" \
      "$BL" --background --python jaeger22.py 2>&1 | grep -E "^STIEFEL22|Error|Traceback" | cut -c1-200
  fi
done
blatt "$K22" "$HERE" --vergleich "$T/stiefel_B_keyart.glb,$T/stiefel_C_keyart.glb" --ansichten 0,90,180,315:15 --spalten 4 \
  --ziel 0,0.30,0 --ausschnitt 0.75 --width 400 --height 400 --ohne coat_ --name stiefel_varianten.png
# 4) Ganze Figur vorn und hinten mit Hut; Rundum-Blaetter (neutrales Licht)
blatt "$K22" "$HERE" --ansichten 0,180 --spalten 2 --width 600 --height 900 --name vorn_hinten_mit_hut.png
blatt "$K22" "$HERE" --name rundum_blatt_unter_mit_hut.png
blatt "$HERE/jaeger_final_gurt_unter_ohne_hut_keyart.glb" "$HERE" --name rundum_blatt_unter_ohne_hut.png
blatt "$HERE/jaeger_final_gurt_unter_mit_hut.glb" "$HERE" --name rundum_blatt_unter_mit_hut_spiel128.png
blatt "$K22" "$HERE" --vergleich "$K21" --name rundum_21_vs_22.png
# 5) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
echo fertig
