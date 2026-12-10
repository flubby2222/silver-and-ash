#!/bin/sh
# Logo-Runde L2: Schilde A/B/C rendern und auf die 9e-Formate setzen (Breiten je Entwurf in ausschnitte-l2.json).
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
K="$D/../key-art-9e"
python "$D/tabelle_l2.py"
"$BL" -b --python "$T/schild.py" -- "$D" --breite 1800 2>&1 | grep -iE "error|Trace|OK"
for S in ${STILE:-A B C}; do
  s=$(echo $S | tr A-Z a-z)
  "$BL" -b --python "$T/zuschnitt.py" -- --dir "$K" --tabelle "$D/ausschnitte-l2.json" --variante "l2$s" \
     --aus "$D/formate-$s" --logo-stil $S --logo-modul schild --nur header,kapsel_klein,main,bibliothek 2>&1 | grep -iE "error|Trace|Logo"
done
echo FERTIG
