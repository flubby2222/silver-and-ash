#!/bin/sh
# Vergleichsbilder 9b | 9c: Hauptbild, Small Capsule (1x, 2x), Bibliothek, Jaeger nah.
# Voraussetzung: key-art-9/n9b/ und key-art-9c/ (Ansichten + formate/) vorhanden, siehe final.sh
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
B="$D/../key-art-9/n9b"
O="$D/vergleich"; N="${TEMP:-/tmp}/n9cv"
mkdir -p "$O" "$N"
nb() { "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$1" "$2" "$3" 2>&1 | grep -iE "error|Trace"; }
zz() { "$BL" -b --python "$T/ausschnitt.py" -- "$@" 2>&1 | grep -iE "error|Trace"; }
nb "$B/formate/main.png" "$D/formate/main.png" "$O/vergleich_main_9b_9c.png"
zz "$B/formate/kapsel_klein.png" "$N/k0.png" 0 0 462 174 2
zz "$D/formate/kapsel_klein.png" "$N/k1.png" 0 0 462 174 2
nb "$N/k0.png" "$N/k1.png" "$O/small_capsule_9b_9c_2x.png"
nb "$B/formate/kapsel_klein.png" "$D/formate/kapsel_klein.png" "$O/small_capsule_9b_9c_1x.png"
nb "$B/formate/bibliothek.png" "$D/formate/bibliothek.png" "$O/bibliothek_9b_9c.png"
zz "$B/key-art-breit.png" "$N/j0.png" 80 440 1260 1500 1
zz "$D/key-art-breit.png" "$N/j1.png" 80 440 1260 1500 1
nb "$N/j0.png" "$N/j1.png" "$O/nah_jaeger_9b_9c.png"
ls "$O"
