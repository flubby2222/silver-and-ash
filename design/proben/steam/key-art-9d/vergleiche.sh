#!/bin/sh
# Vergleichsbilder 9c | 9d: Hauptbild, Header, Waldsaum nah (Hauptbild, Hero), Bibliothek, Small Capsule.
# Voraussetzung: key-art-9c/ und key-art-9d/ (Ansichten + formate/) vorhanden, siehe final.sh
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
T="$D/../../../../tools/steam"
B="$D/../key-art-9c"
O="$D/vergleich"; N="${TEMP:-/tmp}/n9dv"
mkdir -p "$O" "$N"
nb() { "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$1" "$2" "$3" 2>&1 | grep -iE "error|Trace"; }
zz() { "$BL" -b --python "$T/ausschnitt.py" -- "$@" 2>&1 | grep -iE "error|Trace"; }
nb "$B/formate/main.png" "$D/formate/main.png" "$O/vergleich_main_9c_9d.png"
nb "$B/formate/header.png" "$D/formate/header.png" "$O/vergleich_header_9c_9d.png"
nb "$B/formate/kapsel_klein.png" "$D/formate/kapsel_klein.png" "$O/small_capsule_9c_9d_1x.png"
nb "$B/formate/bibliothek.png" "$D/formate/bibliothek.png" "$O/bibliothek_9c_9d.png"
# Waldsaum nah: Hauptbild (Master 3840) Band ueber dem Gras, 1:1; Hero 1:1
zz "$B/key-art-breit.png" "$N/w0.png" 700 1080 2700 1560 1
zz "$D/key-art-breit.png" "$N/w1.png" 700 1080 2700 1560 1
nb "$N/w0.png" "$N/w1.png" "$O/waldsaum_nah_breit_9c_9d.png"
zz "$B/key-art-hero.png" "$N/h0.png" 600 380 2600 800 1
zz "$D/key-art-hero.png" "$N/h1.png" 600 380 2600 800 1
nb "$N/h0.png" "$N/h1.png" "$O/waldsaum_nah_hero_9c_9d.png"
ls "$O"
