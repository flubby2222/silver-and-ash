#!/bin/sh
# Schneidet Formate aus den Master-Renderings zu, je Logo-Fassung. Aufruf: sh schnitt.sh <kapseln|standbild|ohne> [format,format]
#   kapseln   alle Formate aus den 9g-Masken (runde-9r/master-g, mit Asche)            -> kapseln/<name>/
#   standbild Header und Main aus den 9h-Masken (runde-9h, ohne Asche)        -> standbild/<name>/   (Vordergrund der Animation)
#   ohne      dieselben ohne Logo (Hintergrund der Animation)                 -> runde-9r/standbild/ohne/
# Umgebung: FASSUNG=b|a|c (Vorgabe b: nur Schriftzug; a: Schild; c: ohne Logo), METALL=silber|gold (Vorgabe silber), K=1.35 (Schrift-Faktor, nur b)
# <name>: b -> "$K" (wie 9p), a -> a_schild, c -> c_ohne.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
L="$D/../logo-final"
T="$D/../../../../tools/steam"
export SCHILD_CACHE="$L/cache"
WAS="$1"
FASSUNG="${FASSUNG:-b}"; K="${K:-2.4}"
NUR=""
[ -n "$2" ] && NUR="--nur $2"
case "$FASSUNG" in
  a) NAME=a_schild; OPT="--logo-stil B_L1B4 --logo-modul schild" ;;
  c) NAME=c_ohne;   OPT="--ohne-logo" ;;
  *) NAME=gross;    OPT="--logo-stil B_L1B4 --logo-modul schild --nur-schrift --metall ${METALL:-silber} --schrift-faktor $K" ;;
esac
case "$WAS" in
  kapseln)   Q="${MASTER_G:-$D/master-g}"; AUS="$D/kapseln/$NAME" ;;
  standbild) Q="${MASTER_H:-$D/master-h}"; AUS="$D/standbild/$NAME"; [ -z "$NUR" ] && NUR="--nur header,main" ;;
  ohne)      Q="${MASTER_H:-$D/master-h}"; AUS="$D/standbild/ohne"; OPT="--ohne-logo"; [ -z "$NUR" ] && NUR="--nur header,main" ;;
  *) echo "Aufruf: schnitt.sh kapseln|standbild|ohne [formate]"; exit 2 ;;
esac
mkdir -p "$AUS"
"$BL" -b --python "$T/zuschnitt.py" -- --dir "$Q" --tabelle "$L/ausschnitte-final.json" --variante l9q --aus "$AUS" $OPT $NUR 2>&1 | grep -E "Faktor|Error|Trace" | sed 's/Ausschnitt.*Faktor/Faktor/' | cut -c1-200
echo "FERTIG $WAS -> $AUS"
