#!/bin/sh
# Runde 9o: Funkenflug (Verfahren und Parameter von 9n) in drei Logo-Fassungen: a_schild (B_L1B4), b_schrift (nur Schriftzug mit dunklem Halo), c_ohne.
# Voraussetzungen: runde-9h/key-art-kopf.png und key-art-breit.png (ohne Asche, siehe runde-9h/hintergrund.sh), Tiefenkarten tiefe-kopf.exr
# (runde-9j) und tiefe-breit.exr (hier; beide aus tools/steam/tiefenkarte.sh). Schritt 1 schneidet die Standbilder ohne Logo und mit Schriftzug neu zu
# (a_schild nutzt die Standbilder aus runde-9h), Schritt 2 laesst tools/steam/funkenflug.py laufen.
# Aufruf: sh animieren.sh header|main [a_schild b_schrift c_ohne]   (ohne Fassung: alle drei)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
L="$D/../logo-final"
T="$D/../../../../tools/steam"
H="$D/../runde-9h"
F="$1"
shift
FASSUNGEN="${*:-a_schild b_schrift c_ohne}"
export SCHILD_CACHE="$L/cache"
if [ "$F" = "header" ]; then
  TIEFE="$D/../runde-9j/tiefe-kopf.exr"; AUS="653,0,2650,1238"; HFOV=80
else
  TIEFE="$D/tiefe-breit.exr"; AUS="38,0,3763,2157"; HFOV=58
fi
mkdir -p "$D/standbild/b_schrift"
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$H" --tabelle "$L/ausschnitte-final.json" --variante l9g --aus "$D/standbild/b_schrift" \
   --logo-stil B_L1B4 --logo-modul schild --nur-schrift --nur "$F" > /dev/null 2>&1
for V in $FASSUNGEN; do
  case "$V" in
    a_schild)  MIT="--mit-logo $H/standbild/mit/$F.png" ;;
    b_schrift) MIT="--mit-logo $D/standbild/b_schrift/$F.png" ;;
    *)         MIT="" ;;
  esac
  mkdir -p "$D/animation/$V"
  "$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$H/standbild/ohne/$F.png" $MIT --aus "$D/animation/$V" --name "$F" \
     --tiefe "$TIEFE" --tiefe-ausschnitt "$AUS" --hfov "$HFOV" \
     --anzahl 125 --form partikel --spur 0.6 --nahrest 0.6 --staerke 1.6 --dauer 12 --kmin 3 --neigung 12
done
