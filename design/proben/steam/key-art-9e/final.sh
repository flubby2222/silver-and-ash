#!/bin/sh
# Runde 9e: Szene wie 9d. Breit, lib, hero, kapsel stammen aus key-art-9d (identisch, dort gerendert); neu ist nur die Ansicht "kopf"
# (Kamera wie hero, Baum weiter links) fuer den Header. Dauer ca. 15 Minuten.
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
sh "$S/rendern.sh" n9e kopf 3840 40 "$D" > "$D/render.log" 2>&1
echo gerendert >> "$D/render.log"
sh "$S/schneiden.sh" n9e "$D" > "$D/schnitt.log" 2>&1
echo geschnitten >> "$D/render.log"
sh "$D/vergleiche.sh" > "$D/vergleiche.log" 2>&1
echo fertig >> "$D/render.log"
