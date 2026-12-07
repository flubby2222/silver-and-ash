#!/bin/bash
# Runde 16: alle Bildsaetze. Aufruf: bash bilder16.sh [bilder|gesicht]   (ohne Argument erst bauen und pruefen, pruefen16.sh)
# Wo zwei Zeilen stehen: oben die Spielfassung (Atlas 128), unten die Key-Art-Fassung (Atlas 1024), gleiche Form.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger16_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
[ -z "$1" ] && bash pruefen16.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Gesicht: Varianten A (Augenschlitze, Brauen), B (Weiss und Pupille), C (B mit Bartschatten), ohne Hut, von vorn
#    und schraeg; oben 128, unten 1024. B ist die Fassung der GLBs, A und C entstehen nur im Temp-Ordner.
OBEN=(); UNTEN=()
for g in A B C; do
  if [ "$g" = B ]; then M="$HERE/jaeger16_ohne_hut"; else
    M="$T/gesicht_$g"
    JAEGER_HUT=aus JAEGER_GESICHT=$g JAEGER_AUS="$M.glb" JAEGER_ATLAS="$T/atlas_$g" JAEGER_UV="$T/uv_$g.png" \
      "$BL" --background --python jaeger16.py 2>&1 | grep -E "Error|Traceback"
  fi
  for f in "" _keyart; do
    JAEGER_MODELL="$M$f.glb" b nah x "$T/g_${g}${f}_v.png" 0.05,0.03,1 -0.01,1.665,0.0 0.55 85 360x400
    JAEGER_MODELL="$M$f.glb" b nah x "$T/g_${g}${f}_s.png" 0.32,0.05,0.95 -0.01,1.665,0.0 0.55 85 360x400
  done
  OBEN+=("$T/g_${g}_v.png" "$T/g_${g}_s.png"); UNTEN+=("$T/g_${g}_keyart_v.png" "$T/g_${g}_keyart_s.png")
done
st "$T/go.png" "${OBEN[@]}"; st "$T/gu.png" "${UNTEN[@]}"
st --senkrecht "$HERE/gesicht_varianten.png" "$T/go.png" "$T/gu.png"
[ "$1" = "gesicht" ] && exit 0

# 2) Kopf nah mit und ohne Hut (vorn, Seite, schraeg vorn, hinten); oben 128, unten 1024
for s in mit_hut ohne_hut; do
  for f in "" _keyart; do
    L=()
    for v in "0.05,0.04,1 vorn" "1,0.04,0 seite" "0.62,0.08,0.78 schraegvorn" "0,0.04,-1 hinten"; do
      set -- $v
      JAEGER_MODELL="$HERE/jaeger16_$s$f.glb" b nah x "$T/k_$2$f.png" "$1" -0.01,1.68,0.0 0.85 85 420x500
      L+=("$T/k_$2$f.png")
    done
    st "$T/k$f.png" "${L[@]}"
  done
  st --senkrecht "$HERE/kopf_nah_$s.png" "$T/k.png" "$T/k_keyart.png"
done

# 3) Rundum-Blatt beider Fassungen: Key-Art-Textur, dazu die Spielfassung
for s in mit_hut ohne_hut; do
  blatt "$HERE/jaeger16_${s}_keyart.glb" "$HERE" --name "rundum_blatt_$s.png"
  blatt "$HERE/jaeger16_$s.glb" "$HERE" --name "rundum_blatt_${s}_spiel128.png"
done

# 4) Spielaufloesung (Atlas 128) und Gegenlicht im Licht der Key-Art (Atlas 1024)
JAEGER_MODELL="$HERE/jaeger16_mit_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480_mit_hut.png" schraeg 854x480
JAEGER_MODELL="$HERE/jaeger16_ohne_hut.glb" b gegenlicht x "$HERE/spielaufloesung_854x480_ohne_hut.png" schraeg 854x480
JAEGER_MODELL="$HERE/jaeger16_mit_hut_keyart.glb" b gegenlicht x "$HERE/gegenlicht_schraeg_hinten_mit_hut.png" schraeg 1280x800

# 5) Form 15 (oben) gegen Textur 16 (unten), mit Hut, Key-Art-Fassung
blatt "$HERE/jaeger16_mit_hut_keyart.glb" "$HERE" --vergleich "$HERE/../runde-15/jaeger15_erhoben.glb" \
  --ansichten 0,90,180,45:15 --width 450 --height 700 --name vergleich_form15_textur16.png
echo fertig
