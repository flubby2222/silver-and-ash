#!/bin/bash
# Runde 18: alle Bildsaetze. Aufruf: bash bilder18.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen18.sh)
# Empfehlung: Variante A (Bandelier). Alle Bilder mit Hut, Key-Art-Fassung (1024), wo nicht anders genannt.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R17="$HERE/../runde-17"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger18_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
E=a
[ -z "$1" ] && bash pruefen18.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Vergleich A / B / C: ganze Figur vorn und hinten, 1024, nebeneinander (je Variante eine Spalte)
L=()
for v in a b c; do
  blatt "$HERE/jaeger18_mit_hut_${v}_keyart.glb" "$T" --ansichten 0,180 --spalten 1 --width 460 --height 800 --name "abc_$v.png"
  L+=("$T/abc_$v.png")
done
st "$HERE/vergleich_a_b_c_vorn_hinten.png" "${L[@]}"

# 2) Saum nah: oben Runde 17, unten Runde 18 (Empfehlung), vorn / schraeg / hinten
blatt "$HERE/jaeger18_mit_hut_${E}_keyart.glb" "$HERE" --vergleich "$R17/jaeger17_mit_hut_keyart.glb" \
  --ansichten 0,45:10,180 --spalten 3 --ziel 0,0.6,0 --ausschnitt 0.55 --width 520 --height 520 --name saum_nah_17_vs_18.png

# 3) Gegenlicht im Licht der Key-Art: hinten und schraeg hinten, mit Dolch
JAEGER_MODELL="$HERE/jaeger18_mit_hut_${E}_keyart.glb" b gegenlicht x "$HERE/gegenlicht_hinten_mit_hut.png" hinten 1280x800
JAEGER_MODELL="$HERE/jaeger18_mit_hut_${E}_keyart.glb" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_mit_hut.png" schraeg 1280x800

# 4) Dolch nah, neutrales Licht: hinten, schraeg hinten, Seite; oben 1024, unten 128
blatt "$HERE/jaeger18_mit_hut_${E}_keyart.glb" "$HERE" --vergleich "$HERE/jaeger18_mit_hut_${E}.glb" \
  --ansichten 180,135,90 --spalten 3 --ziel 0,1.05,0 --ausschnitt 0.35 --width 500 --height 500 --name dolch_nah.png

# 5) Kopf nah mit und ohne Hut (vorn, Seite, schraeg vorn, hinten); je oben 128, unten 1024
kopfreihe() {  # $1 Modell ohne .glb, $2 Ausgabe
  local modell="$1" aus="$2" L=() v r n
  for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
    r="${v% *}"; n="${v#* }"
    JAEGER_MODELL="$modell.glb" b nah x "$T/k_$n.png" "$r" -0.01,1.68,0.0 0.85 85 420x500
    L+=("$T/k_$n.png")
  done
  st "$aus" "${L[@]}"
}
for h in mit_hut ohne_hut; do
  kopfreihe "$HERE/jaeger18_${h}_$E" "$T/ko.png"; kopfreihe "$HERE/jaeger18_${h}_${E}_keyart" "$T/ku.png"
  st --senkrecht "$HERE/kopf_nah_${h}_haarbraun.png" "$T/ko.png" "$T/ku.png"
done

# 6) Rundum-Blaetter der Empfehlung (neutrales Licht)
blatt "$HERE/jaeger18_mit_hut_${E}_keyart.glb" "$HERE" --name rundum_blatt_mit_hut.png
blatt "$HERE/jaeger18_ohne_hut_${E}_keyart.glb" "$HERE" --name rundum_blatt_ohne_hut.png
blatt "$HERE/jaeger18_mit_hut_$E.glb" "$HERE" --name rundum_blatt_mit_hut_spiel128.png

# 7) Spielaufloesung: Empfehlung 128 neben dem Bestand nicht moeglich (keine Figur im Spiel); daher 854x480-Ausschnitt
#    der Empfehlung im Gegenlicht, wie ihn ein Spieler auf mittlere Entfernung saehe
JAEGER_MODELL="$HERE/jaeger18_mit_hut_$E.glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
echo fertig
