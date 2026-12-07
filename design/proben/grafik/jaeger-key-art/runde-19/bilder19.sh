#!/bin/bash
# Runde 19: alle Bildsaetze. Aufruf: bash bilder19.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen19.sh)
# Bilder mit Hut, Key-Art-Fassung (1024), wo nicht anders genannt. Pelerine links (ohne Pistole), Bandelier darueber.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R18="$HERE/../runde-18"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger19_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
K="$HERE/jaeger19_mit_hut_keyart"
[ -z "$1" ] && bash pruefen19.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Ganze Figur vorn und hinten, mit Hut
blatt "$K.glb" "$HERE" --ansichten 0,180 --spalten 2 --width 600 --height 900 --name vorn_hinten_mit_hut.png

# 2) Gegenlicht schraeg hinten (Licht der Key-Art)
JAEGER_MODELL="$K.glb" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_mit_hut.png" schraeg 1280x800

# 3) Schulter nah (Pelerine + Bandelier), schraeg vorn und schraeg hinten; oben Runde 18 (A, Bandelier), unten Runde 19
blatt "$K.glb" "$HERE" --vergleich "$R18/jaeger18_mit_hut_a_keyart.glb" --ansichten 315:15,225:15 --spalten 2 \
  --ziel=-0.17,1.42,0.0 --ausschnitt 0.45 --width 560 --height 560 --name schulter_nah_18_vs_19.png

# 4) Gurt vorn nah: oben Runde 18, unten Runde 19 (1024); dazu Runde 19 in 128
blatt "$K.glb" "$HERE" --vergleich "$R18/jaeger18_mit_hut_a_keyart.glb" --ansichten 0,20 --spalten 2 \
  --ziel 0.0,1.28,0.05 --ausschnitt 0.6 --width 560 --height 600 --name gurt_vorn_18_vs_19.png
blatt "$HERE/jaeger19_mit_hut.glb" "$HERE" --ansichten 0,20 --spalten 2 \
  --ziel 0.0,1.28,0.05 --ausschnitt 0.6 --width 560 --height 600 --name gurt_vorn_19_spiel128.png

# 5) Pistolenhand aus vier Richtungen des Griffs: oben Runde 18, unten Runde 19
"$BL" --background --python "$ROOT/tools/models/gehalten_nah.py" -- "$K.glb" "$HERE/pistolenhand_18_vs_19.png" \
  --rahmen "$K.kontakt.json" --vergleich "$R18/jaeger18_mit_hut_a_keyart.glb" 2>&1 | grep -E "Error|Traceback"
# 5b) Hand im Ganzen aus allen 8 Rundum-Richtungen (mit Aermel): oben Runde 18, unten Runde 19
blatt "$K.glb" "$HERE" --vergleich "$R18/jaeger18_mit_hut_a_keyart.glb" --spalten 8 \
  --ziel 0.455,1.375,0.125 --ausschnitt 0.32 --width 300 --height 300 --name pistolenhand_8_richtungen_18_vs_19.png

# 6) Kopf nah ohne Hut (vorn, Seite, schraeg vorn, hinten); oben 128, unten 1024
kopfreihe() {  # $1 Modell ohne .glb, $2 Ausgabe
  local modell="$1" aus="$2" L=() v r n
  for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
    r="${v% *}"; n="${v#* }"
    JAEGER_MODELL="$modell.glb" b nah x "$T/k_$n.png" "$r" -0.01,1.68,0.0 0.85 85 420x500
    L+=("$T/k_$n.png")
  done
  st "$aus" "${L[@]}"
}
kopfreihe "$HERE/jaeger19_ohne_hut" "$T/ko.png"; kopfreihe "$HERE/jaeger19_ohne_hut_keyart" "$T/ku.png"
st --senkrecht "$HERE/kopf_nah_ohne_hut.png" "$T/ko.png" "$T/ku.png"
# Kopf hinten 18 neben 19 (Haar dunkler, laengs laufende Baender, Glanzband quer)
blatt "$HERE/jaeger19_ohne_hut_keyart.glb" "$HERE" --vergleich "$R18/jaeger18_ohne_hut_a_keyart.glb" --ansichten 180,135,90 \
  --spalten 3 --ziel 0,1.62,0 --ausschnitt 0.42 --width 460 --height 460 --name haar_18_vs_19.png

# 7) Saum vorn: oben Runde 18, unten Runde 19 (weniger helle Spritzer)
blatt "$K.glb" "$HERE" --vergleich "$R18/jaeger18_mit_hut_a_keyart.glb" --ansichten 0,45:10 --spalten 2 \
  --ziel 0,0.6,0 --ausschnitt 0.55 --width 520 --height 520 --name saum_vorn_18_vs_19.png

# 8) Rundum-Blaetter (neutrales Licht)
blatt "$K.glb" "$HERE" --name rundum_blatt_mit_hut.png
blatt "$HERE/jaeger19_ohne_hut_keyart.glb" "$HERE" --name rundum_blatt_ohne_hut.png
blatt "$HERE/jaeger19_mit_hut.glb" "$HERE" --name rundum_blatt_mit_hut_spiel128.png

# 9) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht
JAEGER_MODELL="$HERE/jaeger19_mit_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
echo fertig
