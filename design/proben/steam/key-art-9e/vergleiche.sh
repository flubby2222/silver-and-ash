#!/bin/sh
# Vergleichsbilder 9d | 9e: Header, Hauptbild, Kapsel klein (1x), Hero. Voraussetzung: key-art-9d/ und key-art-9e/ mit formate/, siehe final.sh
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
B="$D/../key-art-9d"
O="$D/vergleich"
mkdir -p "$O"
nb() { "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$1" "$2" "$3" 2>&1 | grep -iE "error|Trace"; }
nb "$B/formate/header.png" "$D/formate/header.png" "$O/vergleich_header_9d_9e.png"
nb "$B/formate/main.png" "$D/formate/main.png" "$O/vergleich_main_9d_9e.png"
nb "$B/formate/kapsel_klein.png" "$D/formate/kapsel_klein.png" "$O/small_capsule_9d_9e_1x.png"
nb "$B/formate/hero.png" "$D/formate/hero.png" "$O/vergleich_hero_9d_9e.png"
ls "$O"
