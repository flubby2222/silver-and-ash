#!/usr/bin/env bash
# Probe #1538: Bilder einer Szene aus dem Spiel. Aufruf: aufnehmen.sh <repo> <tabellen> <bilder> <szene> <ansicht>...
# Braucht den Probe-Einbau (Commit "NICHT FUER MAIN") und einen Debug-Build.
set -e
repo=$1; tab=$2; ziel=$3; szene=$4; shift 4
exe="$repo/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
for ansicht in "$@"; do
  aus="$ziel/$szene-$ansicht"
  mkdir -p "$aus"
  SILVER_BEW="$(cygpath -w "$tab/$szene.bew")" SILVER_BEW_KAM="$(cygpath -w "$tab/$szene-$ansicht.kam")" \
    "$exe" --clip bew --hidden --window 854x480 --out "$(cygpath -w "$aus")" >"$aus/lauf.log" 2>&1 || { cat "$aus/lauf.log"; exit 1; }
  echo "$szene-$ansicht: $(ls "$aus/bew" | wc -l) Bilder"
done
