#!/bin/bash
# Runde 17: alle Bildsaetze. Aufruf: bash bilder17.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen17.sh)
# Vergleiche zeigen Runde 16 und Runde 17 mit derselben Kamera; wo zwei Zeilen stehen: oben 128 (Spiel), unten 1024 (Key-Art).
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R16="$HERE/../runde-16"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger17_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
[ -z "$1" ] && bash pruefen17.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Gesicht B, Runde 16 gegen 17, ohne Hut: je vorn und schraeg; oben 128, unten 1024
for f in "" _keyart; do
  L=()
  for r in 16 17; do
    D="$R16"; [ $r = 17 ] && D="$HERE"
    JAEGER_MODELL="$D/jaeger${r}_ohne_hut$f.glb" b nah x "$T/g${r}${f}_v.png" 0.05,0.03,1 -0.01,1.665,0.0 0.55 85 360x400
    JAEGER_MODELL="$D/jaeger${r}_ohne_hut$f.glb" b nah x "$T/g${r}${f}_s.png" 0.32,0.05,0.95 -0.01,1.665,0.0 0.55 85 360x400
    L+=("$T/g${r}${f}_v.png" "$T/g${r}${f}_s.png")
  done
  st "$T/g$f.png" "${L[@]}"
done
st --senkrecht "$HERE/gesicht_b_16_vs_17.png" "$T/g.png" "$T/g_keyart.png"

# 2) Kopf nah ohne Hut (vorn, Seite, schraeg vorn, hinten); oben 128, unten 1024
kopfreihe() {  # $1 Modell ohne .glb, $2 Ausgabe
  local modell="$1" aus="$2" L=() v r n
  for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
    r="${v% *}"; n="${v#* }"
    JAEGER_MODELL="$modell.glb" b nah x "$T/k_$n.png" "$r" -0.01,1.68,0.0 0.85 85 420x500
    L+=("$T/k_$n.png")
  done
  st "$aus" "${L[@]}"
}
kopfreihe "$HERE/jaeger17_ohne_hut" "$T/ko.png"; kopfreihe "$HERE/jaeger17_ohne_hut_keyart" "$T/ku.png"
st --senkrecht "$HERE/kopf_nah_ohne_hut.png" "$T/ko.png" "$T/ku.png"

# 3) Hutband rot (Runde 16) gegen Leder (vorlaeufige Entscheidung), Key-Art-Fassung; oben rot, unten Leder
JAEGER_HUT=an JAEGER_BAND=rot JAEGER_AUFL=1024 JAEGER_AUS="$T/band_rot.glb" JAEGER_ATLAS="$T/atlas_rot" JAEGER_UV="$T/uv_rot.png" \
  "$BL" --background --python jaeger17.py 2>&1 | grep -E "Error|Traceback"
kopfreihe "$T/band_rot_keyart" "$T/br.png"; kopfreihe "$HERE/jaeger17_mit_hut_keyart" "$T/bl.png"
st --senkrecht "$HERE/kopf_nah_mit_hut_band_rot_vs_leder.png" "$T/br.png" "$T/bl.png"

# 4) Rundum-Blaetter (neutrales Licht)
blatt "$HERE/jaeger17_mit_hut_keyart.glb" "$HERE" --name rundum_blatt_mit_hut.png
blatt "$HERE/jaeger17_ohne_hut_keyart.glb" "$HERE" --name rundum_blatt_ohne_hut.png
blatt "$HERE/jaeger17_mit_hut.glb" "$HERE" --name rundum_blatt_mit_hut_spiel128.png

# 5) Gegenlicht im Licht der Key-Art (rotes Mondlicht von hinten), 1024
JAEGER_MODELL="$HERE/jaeger17_mit_hut_keyart.glb" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_mit_hut.png" schraeg 1280x800

# 6) Mantel nah, oben 16, unten 17 (Key-Art), vorn / schraeg / hinten
blatt "$HERE/jaeger17_mit_hut_keyart.glb" "$HERE" --vergleich "$R16/jaeger16_mit_hut_keyart.glb" \
  --ansichten 0,45:10,180 --spalten 3 --ziel 0,0.75,0 --ausschnitt 0.75 --width 520 --height 600 --name mantel_nah_16_vs_17.png

# 7) Kontrast: ganze Figur, neutrales Licht, links 16, rechts 17; erst 1024, dann 128
for f in _keyart ""; do
  blatt "$R16/jaeger16_mit_hut$f.glb" "$T" --ansichten 20:8 --spalten 1 --width 520 --height 900 --name "c16$f.png"
  blatt "$HERE/jaeger17_mit_hut$f.glb" "$T" --ansichten 20:8 --spalten 1 --width 520 --height 900 --name "c17$f.png"
done
st "$HERE/kontrast_16_vs_17.png" "$T/c16_keyart.png" "$T/c17_keyart.png" "$T/c16.png" "$T/c17.png"
echo fertig
