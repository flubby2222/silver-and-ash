#!/bin/bash
# Runde 20: alle Bildsaetze. Aufruf: bash bilder20.sh [schnell]   (ohne Argument erst bauen und pruefen, pruefen20.sh)
# Zwei Fassungen: Bandelier ueber der Pelerine (ueber) und darunter (unter). Key-Art-Fassung (1024), wo nicht anders genannt.
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; R13="$HERE/../runde-13"; R19="$HERE/../runde-19"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger20_bilder"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
EMPF=unter                                            # empfohlene Fassung fuer die Einzelbilder
K19="$R19/jaeger19_mit_hut_keyart.glb"
F() { echo "$HERE/jaeger_final_gurt_$1"; }            # $1 = ueber_mit_hut usw.
[ -z "$1" ] && bash pruefen20.sh
b() { "$BL" --background --python "$R13/buehne13.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
st() { "$BL" --background --python "$R13/nebeneinander.py" -- "$@" 2>&1 | grep -E "Error|Traceback"; return 0; }
blatt() { "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$@" --mirror 2>&1 | grep -E "Error|Traceback"; return 0; }

# 1) Gurt an der Flanke: oben Runde 19, unten Runde 20 (je Fassung); schraeg vorn, Seite, schraeg hinten, beide Flanken
for g in ueber unter; do
  blatt "$(F ${g}_mit_hut)_keyart.glb" "$HERE" --vergleich "$K19" --ansichten 60,90,135,225,270,300 --spalten 6 \
    --ziel 0,1.22,0 --ausschnitt 0.85 --width 360 --height 460 --name gurt_flanke_19_vs_20_$g.png
done
# 2) Beide Fassungen nebeneinander: oben ueber, unten unter; vorn, hinten, Profil rechts und links
blatt "$(F unter_mit_hut)_keyart.glb" "$HERE" --vergleich "$(F ueber_mit_hut)_keyart.glb" --ansichten 0,180,90,270 \
  --spalten 4 --ziel 0,1.2,0 --ausschnitt 1.0 --width 420 --height 560 --name fassungen_ueber_oben_unter_unten.png
blatt "$(F unter_mit_hut)_keyart.glb" "$HERE" --vergleich "$(F ueber_mit_hut)_keyart.glb" --ansichten 0,180,90,270 \
  --spalten 4 --ziel=-0.10,1.38,0 --ausschnitt 0.45 --width 420 --height 420 --name fassungen_schulter_nah.png
# Gegenlicht schraeg hinten (Licht der Key-Art), je Fassung, dann nebeneinander
for g in ueber unter; do
  JAEGER_MODELL="$(F ${g}_mit_hut)_keyart.glb" b gegenlicht x "$T/gl_$g.png" schraeg 960x600
done
st "$HERE/gegenlicht_schraeg_hinten_ueber_links_unter_rechts.png" "$T/gl_ueber.png" "$T/gl_unter.png"

# 3) Haar: oben Runde 19, unten Runde 20 (ein Glanzband, je Straehne versetzt)
blatt "$(F ${EMPF}_ohne_hut)_keyart.glb" "$HERE" --vergleich "$R19/jaeger19_ohne_hut_keyart.glb" --ansichten 180,135,90 \
  --spalten 3 --ziel 0,1.62,0 --ausschnitt 0.42 --width 460 --height 460 --name haar_19_vs_20.png

# 4) Ganze Figur vorn und hinten mit Hut (empfohlene Fassung)
blatt "$(F ${EMPF}_mit_hut)_keyart.glb" "$HERE" --ansichten 0,180 --spalten 2 --width 600 --height 900 \
  --name vorn_hinten_mit_hut.png

# 5) Pistolenhand: Griff aus vier Richtungen und 8 Rundum-Richtungen mit Aermel, oben Runde 19, unten Runde 20
"$BL" --background --python "$ROOT/tools/models/gehalten_nah.py" -- "$(F ${EMPF}_mit_hut)_keyart.glb" \
  "$HERE/pistolenhand_19_vs_20.png" --rahmen "$(F ${EMPF}_mit_hut)_keyart.kontakt.json" --vergleich "$K19" 2>&1 \
  | grep -E "Error|Traceback"
blatt "$(F ${EMPF}_mit_hut)_keyart.glb" "$HERE" --vergleich "$K19" --spalten 8 \
  --ziel 0.43,1.37,0.11 --ausschnitt 0.32 --width 300 --height 300 --name pistolenhand_8_richtungen_19_vs_20.png
# linke Hand (haengend), oben Runde 19, unten Runde 20
blatt "$(F ${EMPF}_mit_hut)_keyart.glb" "$HERE" --vergleich "$K19" --ansichten 0,90,180,270 --spalten 4 \
  --ziel=-0.27,0.86,0.0 --ausschnitt 0.26 --width 320 --height 320 --name linke_hand_19_vs_20.png

# 6) Hand allein: alle Haltungen, Handflaeche und Handruecken; Key-Art- und Spielfassung
for f in key spiel; do
  "$BL" --background --python hand_blatt.py -- "$T/hand_$f.glb" $f 2>&1 | grep -E "^HAND|Error|Traceback" | sort -u
  "$BL" --background --python "$ROOT/tools/rundum-blatt.py" -- "$T/hand_$f.glb" "$HERE" --ansichten 0,180 --spalten 1 \
    --ziel 0,1.10,0 --ausschnitt 0.26 --width 1500 --height 300 --name hand_haltungen_$f.png 2>&1 | grep -E "Error|Traceback"
done

# 7) Rundum-Blaetter (neutrales Licht), empfohlene Fassung; dazu die andere mit Hut
blatt "$(F ${EMPF}_mit_hut)_keyart.glb" "$HERE" --name rundum_blatt_${EMPF}_mit_hut.png
blatt "$(F ${EMPF}_ohne_hut)_keyart.glb" "$HERE" --name rundum_blatt_${EMPF}_ohne_hut.png
blatt "$(F ${EMPF}_mit_hut).glb" "$HERE" --name rundum_blatt_${EMPF}_mit_hut_spiel128.png
blatt "$(F ueber_mit_hut)_keyart.glb" "$HERE" --name rundum_blatt_ueber_mit_hut.png

# 8) Spielaufloesung 854x480 (128er Atlas) im Gegenlicht
JAEGER_MODELL="$(F ${EMPF}_mit_hut).glb" b gegenlicht x "$HERE/spielaufloesung_854x480.png" schraeg 854x480
echo fertig
