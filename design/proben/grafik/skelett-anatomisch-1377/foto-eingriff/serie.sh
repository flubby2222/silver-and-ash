#!/bin/bash
# serie.sh <ordner mit crossbow_skeleton_{rest,announce}.{glb,png}> <Rest|Announce> <zielordner>
# Nimmt mit dem Eingriff aus eingriff.py alle Kameras aus liste_<Haltung>.txt auf (verborgen, 854x480).
set -e
H="$(cd "$(dirname "$0")" && pwd)"; cd "$H/../../../../.."
B=src/SilverAndAsh.Game/bin/Debug/net10.0
python "$H/summen.py" "$1" $B/assets/models/models.sha256; cp "$1"/crossbow_skeleton_* $B/assets/models/
rm -rf "$3"; mkdir -p "$3"
export SKELETT_STANCE=$2 SKELETT_PROBE=3,0,0,0 SKELETT_LISTE="$(cygpath -w "$H/liste_$2.txt")"
S=crossbow-skeleton-rest-4m; [ "$2" = Announce ] && S=crossbow-skeleton-announce-4m
$B/SilverAndAsh.Game.exe --photo $S --hidden --window 854x480 --out "$(cygpath -w "$(cd "$3" && pwd)")"
