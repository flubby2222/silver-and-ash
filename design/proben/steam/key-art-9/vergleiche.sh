#!/bin/sh
# Vergleichsbilder 8c | 9a | 9b: Hauptbild, Jaeger nah (Lichtsaum), Small Capsule (1x, 2x), Bibliothek. Voraussetzung: n9a/ und n9b/ geschnitten.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
O="$D/vergleich"; N="${TEMP:-/tmp}/n9v"; C="$D/../key-art-8c/s3"
mkdir -p "$O" "$N"
nb() { "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$1" "$2" "$3" 2>&1 | grep -iE "error|Trace"; }
zz() { "$BL" -b --python "$T/ausschnitt.py" -- "$@" 2>&1 | grep -iE "error|Trace"; }
# Hauptbild
nb "$C/formate/main.png" "$D/n9a/formate/main.png" "$N/m1.png"
nb "$N/m1.png" "$D/n9b/formate/main.png" "$O/vergleich_main_8c_9a_9b.png"
# Jaeger nah (Hut bis Hueften, Lichtsaum)
zz "$C/key-art-breit.png" "$N/j0.png" 80 440 1260 1500 1
zz "$D/n9a/key-art-breit.png" "$N/ja.png" 80 440 1260 1500 1
zz "$D/n9b/key-art-breit.png" "$N/jb.png" 80 440 1260 1500 1
nb "$N/j0.png" "$N/ja.png" "$N/j1.png"
nb "$N/j1.png" "$N/jb.png" "$O/nah_jaeger_8c_9a_9b.png"
# Small Capsule
zz "$C/formate/kapsel_klein.png" "$N/k0.png" 0 0 462 174 2
zz "$D/n9a/formate/kapsel_klein.png" "$N/ka.png" 0 0 462 174 2
zz "$D/n9b/formate/kapsel_klein.png" "$N/kb.png" 0 0 462 174 2
nb "$N/k0.png" "$N/ka.png" "$N/k1.png"
nb "$N/k1.png" "$N/kb.png" "$O/small_capsule_8c_9a_9b_2x.png"
nb "$C/formate/kapsel_klein.png" "$D/n9a/formate/kapsel_klein.png" "$N/o1.png"
nb "$N/o1.png" "$D/n9b/formate/kapsel_klein.png" "$O/small_capsule_8c_9a_9b_1x.png"
# Bibliothek (Hochformat)
nb "$C/formate/bibliothek.png" "$D/n9a/formate/bibliothek.png" "$N/b1.png"
nb "$N/b1.png" "$D/n9b/formate/bibliothek.png" "$O/bibliothek_8c_9a_9b.png"
ls "$O"
