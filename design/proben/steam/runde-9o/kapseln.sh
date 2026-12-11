#!/bin/sh
# Runde 9o: Kapseln als Standbilder mit den Funken des Standbilds 9g (Variante n9g, mit Asche), alle Formate, in drei Logo-Fassungen:
# a_schild (B_L1B4), b_schrift (nur Schriftzug mit dunklem Halo), c_ohne (kein Logo). Hintergrund und Hero haben nie ein Logo.
# Voraussetzung: key-art-/maske-<ansicht>.png fuer kopf, breit, kapsel, lib in runde-9g (siehe runde-9g/final.sh). Mit neuem Jaeger:
# erst runde-9g/final.sh 1 und 2 mit dem neuen JAEGER_GLB neu rendern (oder alles.sh), dann dieses Skript.
# Aufruf: sh kapseln.sh [format,format]   (ohne Argument alle Formate)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
L="$D/../logo-final"
T="$D/../../../../tools/steam"
G="${KAPSEL_QUELLE:-$D/../runde-9g}"
export SCHILD_CACHE="$L/cache"
NUR=""
[ -n "$1" ] && NUR="--nur $1"
for V in a_schild b_schrift c_ohne; do
  case "$V" in
    a_schild)  OPT="--logo-stil B_L1B4 --logo-modul schild" ;;
    b_schrift) OPT="--logo-stil B_L1B4 --logo-modul schild --nur-schrift" ;;
    *)         OPT="--ohne-logo" ;;
  esac
  mkdir -p "$D/kapseln/$V"
  "$BL" -b --python "$T/zuschnitt.py" -- --dir "$G" --tabelle "$L/ausschnitte-final.json" --variante l9g --aus "$D/kapseln/$V" $OPT $NUR > "$D/kapseln/$V.log" 2>&1
done
echo FERTIG
