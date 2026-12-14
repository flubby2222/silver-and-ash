#!/bin/bash
# Runde 25 (#938): Bildsaetze zu Augen und ruhigeren Schatten. Aufruf: bash bilder25.sh [schnell]  (ohne Argument erst bauen)
# Vergleiche: oben Runde 24, unten Runde 25. Kopf vorn, dreiviertel, Profil (Richtungen auf den Blick des Kopfes gelegt).
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R24="$HERE/../runde-24"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger25_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
[ -z "$1" ] && bash pruefen25.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
film() { "$BL" --background --python "$ROOT/tools/models/drehfilm.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }

kopfreihe() {  # $1 Modell ohne .glb, $2 Ausgabe
  local modell="$1" aus="$2" L=() v r n
  for v in "-0.25,0.04,1 vorn" "-0.62,0.08,0.78 dreiviertel" "-0.88,0.04,0.48 profil"; do
    r="${v% *}"; n="${v#* }"
    JAEGER_MODELL="$modell.glb" b nah x "$T/k_$n.png" "$r" -0.01,1.68,0.0 0.55 85 420x460
    L+=("$T/k_$n.png")
  done
  st "$aus" "${L[@]}"
}
# 1) Runde 24 gegen Runde 25 (Key-Art 1024)
kopfreihe "$R24/jaeger_final_gurt_unter_ohne_hut_keyart" "$T/k24.png"
kopfreihe "$HERE/jaeger_final_gurt_unter_ohne_hut_keyart" "$T/k25.png"
st --senkrecht "$HERE/gesicht_24_vs_25.png" "$T/k24.png" "$T/k25.png"
# 2) Zwei Staerken: oben "etwas Weiss" (Knochen 6), unten "mehr Weiss" (Knochen 7, Empfehlung)
kopfreihe "$HERE/jaeger_final_augen_etwas_gurt_unter_ohne_hut_keyart" "$T/ke.png"
st --senkrecht "$HERE/augen_etwas_vs_mehr.png" "$T/ke.png" "$T/k25.png"
# 3) Spielfassung (128er Atlas): oben Runde 24, unten Runde 25
kopfreihe "$R24/jaeger_final_gurt_unter_ohne_hut" "$T/s24.png"
kopfreihe "$HERE/jaeger_final_gurt_unter_ohne_hut" "$T/s25.png"
st --senkrecht "$HERE/gesicht_24_vs_25_spiel128.png" "$T/s24.png" "$T/s25.png"
# 4) Mit Hut im Blutmond-Licht (Standbilder des Kopf-Drehfilms)
KOPF="--licht blutmond --ziel=-0.01,1.66,0.0 --ausschnitt 0.34 --breite 420 --hoehe 460"
film "$R24/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$T/b24" $KOPF --standbild 1,156,146
film "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$T/b25" $KOPF --standbild 1,156,146
st "$T/b24.png" "$T/b24_bild001.png" "$T/b24_bild156.png" "$T/b24_bild146.png"
st "$T/b25.png" "$T/b25_bild001.png" "$T/b25_bild156.png" "$T/b25_bild146.png"
st --senkrecht "$HERE/gesicht_24_vs_25_mit_hut_blutmond.png" "$T/b24.png" "$T/b25.png"
# 5) Spielaufloesung 854x480 (128er Atlas), Kopf nah
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b nah x "$HERE/spielaufloesung_kopf_854x480.png" \
  "-0.45,0.02,0.9" -0.01,1.62,0.0 1.6 85 854x480
# 6) Drehfilm Kopf im Blutmond-Licht
film "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$HERE/filme/drehung_kopf_blutmond" $KOPF --breite 540 --hoehe 592
echo fertig
