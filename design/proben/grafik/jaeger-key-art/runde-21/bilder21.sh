#!/bin/bash
# Runde 21: alle Bildsaetze. Aufruf: bash bilder21.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen21.sh)
# Nur noch die Fassung "unter" (Bandelier unter der Pelerine). Vergleich jeweils: oben Runde 20, unten Runde 21.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R20="$HERE/../runde-20"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger21_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
K20="$R20/jaeger_final_gurt_unter_mit_hut_keyart.glb"
F() { echo "$HERE/jaeger_final_gurt_unter_$1"; }      # $1 = mit_hut, ohne_hut
[ -z "$1" ] && bash pruefen21.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }
nah() { "$BL" --background --python "$ROOT/tools/models/gehalten_nah.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
RAHMEN="$(F mit_hut)_keyart.kontakt.json"

# 1) Pistolenhand: Griff aus vier Richtungen (vorn, aussen, hinten, innen) und 8 Rundum-Richtungen mit Aermel
nah "$(F mit_hut)_keyart.glb" "$HERE/pistolenhand_20_vs_21.png" --rahmen "$RAHMEN" --vergleich "$K20"
blatt "$(F mit_hut)_keyart.glb" "$HERE" --vergleich "$K20" --spalten 8 \
  --ziel 0.43,1.37,0.11 --ausschnitt 0.32 --width 300 --height 300 --name pistolenhand_8_richtungen_20_vs_21.png
# 2) Daumen nah: von der Daumenseite (innen) und von oben; Lauf ausgeblendet, damit er den Daumen von oben nicht verdeckt
nah "$(F mit_hut)_keyart.glb" "$HERE/daumen_20_vs_21.png" --rahmen "$RAHMEN" --vergleich "$K20" --richtungen innen,oben \
  --teile hand_r,stock,fittings,cock,trigger --ausschnitt 0.16 --versatz=-0.015,0,0.005 --groesse 460
# 3) Gebackene Schattierung der Hand: oben ohne, unten mit (Key-Art-Atlas)
if [ ! -f "$T/ohne_schatten_keyart.glb" ] || [ -z "$1" ]; then
  JAEGER_HANDSCHATTEN=aus JAEGER_AUS="$T/ohne_schatten.glb" JAEGER_ATLAS="$T/atlas_os" JAEGER_UV="$T/uv_os.png" \
    "$BL" --background --python jaeger21.py 2>&1 | grep -E "Error|Traceback"
fi
nah "$(F mit_hut)_keyart.glb" "$HERE/hand_schattierung_ohne_oben_mit_unten.png" --rahmen "$RAHMEN" \
  --vergleich "$T/ohne_schatten_keyart.glb"

# 4) Hand allein: alle Haltungen, Handflaeche und Handruecken, ganze Hand im Bild; Key-Art- und Spielfassung
#    (--ausschnitt ist bei breitem Blatt die Bildbreite in Metern)
for f in key spiel; do
  "$BL" --background --python hand_blatt.py -- "$T/hand_$f.glb" $f 2>&1 | grep -E "^HAND|Error|Traceback" | sort -u
  blatt "$T/hand_$f.glb" "$HERE" --ansichten 0,180 --spalten 1 --ziel 0,1.075,0 --ausschnitt 1.07 \
    --width 1500 --height 400 --name hand_haltungen_$f.png
done

# 5) Ganze Figur vorn und hinten mit Hut; Rundum-Blaetter (neutrales Licht)
blatt "$(F mit_hut)_keyart.glb" "$HERE" --ansichten 0,180 --spalten 2 --width 600 --height 900 --name vorn_hinten_mit_hut.png
blatt "$(F mit_hut)_keyart.glb" "$HERE" --name rundum_blatt_unter_mit_hut.png
blatt "$(F ohne_hut)_keyart.glb" "$HERE" --name rundum_blatt_unter_ohne_hut.png
blatt "$(F mit_hut).glb" "$HERE" --name rundum_blatt_unter_mit_hut_spiel128.png

# 6) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht
JAEGER_MODELL="$(F mit_hut).glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
echo fertig
