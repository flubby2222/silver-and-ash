#!/bin/sh
# Baut eine Kopie des Spiels mit den Schichten der Probe #1585 nach tmp/bau (Debug, verborgen fotografierbar).
# Danach: SPIEL=<Wurzel>/tmp/bau/src/SilverAndAsh.Game/bin/Debug/net10.0 sh tools/raumprobe/raumprobe.sh ...
set -e
HIER="$(cd "$(dirname "$0")" && pwd)"; WURZEL="$(cd "$HIER/../../../../.." && pwd)"; BAU="$WURZEL/tmp/bau"
export TEMP="$(cygpath -w "$WURZEL/tmp/t")" TMP="$(cygpath -w "$WURZEL/tmp/t")" TMPDIR="$WURZEL/tmp/t"
mkdir -p "$BAU" "$WURZEL/tmp/t"; cd "$WURZEL"
git archive HEAD src assets Directory.Build.props global.json .editorconfig SilverAndAsh.slnx | tar x -C "$BAU"
python "$HIER/einsetzen.py" "$BAU"
UseSharedCompilation=false nice -n 10 dotnet build "$BAU/src/SilverAndAsh.Game" -c Debug -m:2 -nodeReuse:false -v q -clp:ErrorsOnly
