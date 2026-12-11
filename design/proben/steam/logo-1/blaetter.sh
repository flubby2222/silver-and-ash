#!/bin/sh
# Vergleichsblaetter Platzhalter | A | B | C aus den Formaten der 9e und der Logo-Runde L1.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
P="$D/../key-art-9e/formate"
O="$D/vergleich"
mkdir -p "$O"
bl() { "$BL" -b --python "$T/blatt.py" -- "$@" 2>&1 | grep -iE "error|Trace|OK"; }
bl "$O/blatt_header.png" 2 "$P/header.png" "$D/formate-a/header.png" "$D/formate-b/header.png" "$D/formate-c/header.png"
bl "$O/blatt_kapsel_klein_1x.png" 4 "$P/kapsel_klein.png" "$D/formate-a/kapsel_klein.png" "$D/formate-b/kapsel_klein.png" "$D/formate-c/kapsel_klein.png"
bl "$O/blatt_kapsel_231x87.png" 4 --verkleinern 231x87 --nah 2 "$P/kapsel_klein.png" "$D/formate-a/kapsel_klein.png" "$D/formate-b/kapsel_klein.png" "$D/formate-c/kapsel_klein.png"
bl "$O/blatt_kapsel_120x45.png" 4 --verkleinern 120x45 --nah 4 "$P/kapsel_klein.png" "$D/formate-a/kapsel_klein.png" "$D/formate-b/kapsel_klein.png" "$D/formate-c/kapsel_klein.png"
bl "$O/blatt_main.png" 2 "$P/main.png" "$D/formate-a/main.png" "$D/formate-b/main.png" "$D/formate-c/main.png"
bl "$O/blatt_bibliothek.png" 4 "$P/bibliothek.png" "$D/formate-a/bibliothek.png" "$D/formate-b/bibliothek.png" "$D/formate-c/bibliothek.png"
echo FERTIG
