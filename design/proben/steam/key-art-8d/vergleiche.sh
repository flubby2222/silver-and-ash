#!/bin/sh
# Vergleichsbilder 8c | A | B | C: Hauptbild, Jaeger nah, Small Capsule (1x und 2x). Voraussetzung: varianten.sh gelaufen.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
O="$D/vergleich"; N="${TEMP:-/tmp}/n8d"; C="$D/../key-art-8c/s3"
mkdir -p "$O" "$N"
nb() { "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$1" "$2" "$3" 2>&1 | grep -iE "error|Trace"; }
zz() { "$BL" -b --python "$T/ausschnitt.py" -- "$@" 2>&1 | grep -iE "error|Trace"; }
nb "$C/formate/main.png" "$D/a/s3/formate/main.png" "$N/m1.png"
nb "$D/b/s3/formate/main.png" "$D/c/s3/formate/main.png" "$N/m2.png"
nb "$N/m1.png" "$N/m2.png" "$O/vergleich_main_8c_A_B_C.png"
zz "$C/key-art-breit.png" "$N/j0.png" 400 600 1000 1200 2
for v in a b c; do zz "$D/$v/s3/key-art-breit.png" "$N/j$v.png" 400 600 1000 1200 2; done
nb "$N/j0.png" "$N/ja.png" "$N/j1.png"; nb "$N/jb.png" "$N/jc.png" "$N/j2.png"
nb "$N/j1.png" "$N/j2.png" "$O/nah_jaeger_8c_A_B_C.png"
zz "$C/formate/kapsel_klein.png" "$N/k0.png" 0 0 462 174 2
for v in a b c; do zz "$D/$v/s3/formate/kapsel_klein.png" "$N/k$v.png" 0 0 462 174 2; done
nb "$N/k0.png" "$N/ka.png" "$N/k1.png"; nb "$N/kb.png" "$N/kc.png" "$N/k2.png"
nb "$N/k1.png" "$N/k2.png" "$O/small_capsule_8c_A_B_C_2x.png"
nb "$C/formate/kapsel_klein.png" "$D/a/s3/formate/kapsel_klein.png" "$N/o1.png"
nb "$D/b/s3/formate/kapsel_klein.png" "$D/c/s3/formate/kapsel_klein.png" "$N/o2.png"
nb "$N/o1.png" "$N/o2.png" "$O/small_capsule_8c_A_B_C_1x.png"
ls "$O"
