#!/bin/bash
# Runde 24 (#938): Bildsaetze zum Gesicht. Aufruf: bash bilder24.sh [schnell]   (ohne Argument erst bauen und pruefen)
# Vergleiche jeweils: oben Runde 23, unten Runde 24. Kopf von vorn, dreiviertel und im Profil (der Kopf ist zur Pistole hin
# gedreht; die Richtungen sind auf seinen Blick gelegt, nicht auf den Koerper).
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R23="$HERE/../runde-23"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger24_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
[ -z "$1" ] && bash pruefen24.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
film() { "$BL" --background --python "$ROOT/tools/models/drehfilm.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }

# Kopf nah ohne Hut, neutrales Licht der Buehne: vorn, dreiviertel, Profil
kopfreihe() {  # $1 Modell ohne .glb, $2 Ausgabe
  local modell="$1" aus="$2" L=() v r n
  for v in "-0.25,0.04,1 vorn" "-0.62,0.08,0.78 dreiviertel" "-0.88,0.04,0.48 profil"; do
    r="${v% *}"; n="${v#* }"
    JAEGER_MODELL="$modell.glb" b nah x "$T/k_$n.png" "$r" -0.01,1.68,0.0 0.55 85 420x460
    L+=("$T/k_$n.png")
  done
  st "$aus" "${L[@]}"
}
# 1) Runde 23 gegen Runde 24 (Key-Art 1024)
kopfreihe "$R23/jaeger_final_gurt_unter_ohne_hut_keyart" "$T/k23.png"
kopfreihe "$HERE/jaeger_final_gurt_unter_ohne_hut_keyart" "$T/k24.png"
st --senkrecht "$HERE/gesicht_23_vs_24.png" "$T/k23.png" "$T/k24.png"
# 2) Zwei Richtungen: oben hager und kantig (Empfehlung), unten weicher und aelter
kopfreihe "$HERE/jaeger_final_weich_gurt_unter_ohne_hut_keyart" "$T/kw.png"
st --senkrecht "$HERE/richtungen_hager_vs_weich.png" "$T/k24.png" "$T/kw.png"
# 3) Spielfassung (128er Atlas): oben Runde 23, unten Runde 24
kopfreihe "$R23/jaeger_final_gurt_unter_ohne_hut" "$T/s23.png"
kopfreihe "$HERE/jaeger_final_gurt_unter_ohne_hut" "$T/s24.png"
st --senkrecht "$HERE/gesicht_23_vs_24_spiel128.png" "$T/s23.png" "$T/s24.png"
# 4) Mit Hut im Blutmond-Licht (Standbilder des Kopf-Drehfilms: vorn, dreiviertel, Profil)
KOPF="--licht blutmond --ziel=-0.01,1.66,0.0 --ausschnitt 0.34 --breite 420 --hoehe 460"
film "$R23/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$T/b23" $KOPF --standbild 1,156,146
film "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$T/b24" $KOPF --standbild 1,156,146
st "$T/b23.png" "$T/b23_bild001.png" "$T/b23_bild156.png" "$T/b23_bild146.png"
st "$T/b24.png" "$T/b24_bild001.png" "$T/b24_bild156.png" "$T/b24_bild146.png"
st --senkrecht "$HERE/gesicht_23_vs_24_mit_hut_blutmond.png" "$T/b23.png" "$T/b24.png"
# 5) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
JAEGER_MODELL="$HERE/jaeger_final_gurt_unter_mit_hut.glb" b nah x "$HERE/spielaufloesung_kopf_854x480.png" \
  "-0.45,0.02,0.9" -0.01,1.62,0.0 1.6 85 854x480
# 6) Drehfilme im Blutmond-Licht: ganze Figur und Kopf nah
film "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$HERE/filme/drehung_blutmond" --licht blutmond
film "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$HERE/filme/drehung_kopf_blutmond" $KOPF --breite 540 --hoehe 592
echo fertig
