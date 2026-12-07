#!/bin/bash
# Runde 23 (#938): alle Bildsaetze. Aufruf: bash bilder23.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen23.sh)
# Vergleiche jeweils: oben Runde 22, unten Runde 23.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R22="$HERE/../runde-22"; ROOT="$HERE/../../../../.."
K22="$R22/jaeger_final_gurt_unter_mit_hut_keyart.glb"
K23="$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb"
[ -z "$1" ] && bash pruefen23.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Schulter nah: vorn, hinten, aussen rechts (Pistolenarm), aussen links (haengender Arm), schraeg oben; ohne und mit Pelerine
SCH="--ansichten 0,180,90,270,30:35 --spalten 5 --ziel 0,1.36,0 --ausschnitt 0.55 --width 440 --height 440"
blatt "$K23" "$HERE" --vergleich "$K22" $SCH --ohne pelerine,hat,bandolier,charge --name schulter_22_vs_23.png
blatt "$K23" "$HERE" --vergleich "$K22" $SCH --ohne hat --name schulter_22_vs_23_mit_pelerine.png
# 2) Stiefel nah aus vier Richtungen, mit Mantel (Stulpe unter dem Mantel, keine Delle) und ohne Mantel (Farbe)
STF="--ansichten 0,90,180,270 --spalten 4 --ziel 0,0.30,0 --ausschnitt 0.75 --width 400 --height 400"
blatt "$K23" "$HERE" --vergleich "$K22" $STF --name stiefel_22_vs_23.png
blatt "$K23" "$HERE" --vergleich "$K22" $STF --ohne coat_ --name stiefel_22_vs_23_ohne_mantel.png
# 3) Pistolenhand nah (Spielfassung, Rahmen aus kontakt.json)
"$BL" --background --python "$ROOT/tools/models/gehalten_nah.py" -- "$K23" "$HERE/pistolenhand_22_vs_23.png" \
  --rahmen "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.kontakt.json" --vergleich "$K22" 2>&1 | grep -E "Error|Traceback"
# 4) Ganze Figur vorn und hinten mit Hut; Rundum-Blaetter (neutrales Licht)
blatt "$K23" "$HERE" --ansichten 0,180 --spalten 2 --width 600 --height 900 --name vorn_hinten_mit_hut.png
blatt "$K23" "$HERE" --name rundum_blatt_unter_mit_hut.png
blatt "$HERE/jaeger_final_gurt_unter_ohne_hut_keyart.glb" "$HERE" --name rundum_blatt_unter_ohne_hut.png
blatt "$HERE/jaeger_final_gurt_unter_mit_hut.glb" "$HERE" --name rundum_blatt_unter_mit_hut_spiel128.png
blatt "$K23" "$HERE" --vergleich "$K22" --name rundum_22_vs_23.png
# 5) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht; Groesse neben Gruftwaechter und Ghul des Spiels
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b groesse x "$HERE/neben_spielfiguren.png" crypt_warden_rest.glb ghoul.glb
echo fertig
