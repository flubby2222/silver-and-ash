#!/bin/sh
# Master 9d einmal rendern (breit, lib, hero, kapsel), alle Formate schneiden, Vergleiche bauen. Dauer ca. 1 Stunde.
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
sh "$S/rendern.sh" n9d breit,lib,hero,kapsel 3840 40 "$D" > "$D/render.log" 2>&1
echo gerendert >> "$D/render.log"
sh "$S/schneiden.sh" n9d "$D" > "$D/schnitt.log" 2>&1
echo geschnitten >> "$D/render.log"
sh "$D/vergleiche.sh" > "$D/vergleiche.log" 2>&1
echo fertig >> "$D/render.log"
