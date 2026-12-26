#!/bin/sh
# Baut eine Kopie des Spiels mit den Schichten der Probe #1585 nach tmp/bau (Debug, verborgen fotografierbar).
# Danach: SPIEL=<Wurzel>/tmp/bau/src/SilverAndAsh.Game/bin/Debug/net10.0 sh tools/raumprobe/raumprobe.sh ...
set -e
HIER="$(cd "$(dirname "$0")" && pwd)"; WURZEL="$(cd "$HIER/../../../../.." && pwd)"; BAU="$WURZEL/tmp/bau"
export TEMP="$(cygpath -w "$WURZEL/tmp/t")" TMP="$(cygpath -w "$WURZEL/tmp/t")" TMPDIR="$WURZEL/tmp/t"
mkdir -p "$BAU" "$WURZEL/tmp/t"; cd "$WURZEL"
git archive HEAD src assets Directory.Build.props global.json .editorconfig SilverAndAsh.slnx | tar x -C "$BAU"
python "$HIER/einsetzen.py" "$BAU"
UseSharedCompilation=false nice -n 10 dotnet build "$BAU/src/SilverAndAsh.Game" -c Debug -p:Optimize=true -m:2 -nodeReuse:false -v q -clp:ErrorsOnly
# Der Startup-Hook der Raumprobe, neben der Kopie: damit laeuft die Halle auch begehbar (halle-ansehen.ps1, begehen-pruefen.sh).
UseSharedCompilation=false nice -n 10 dotnet build "$WURZEL/tools/raumprobe/RaumProbe.csproj" -c Debug -m:2 -nodeReuse:false -v q -clp:ErrorsOnly \
  -p:CoreDll="$(cygpath -wa "$BAU/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Core.dll")" \
  -p:BaseIntermediateOutputPath="$(cygpath -ma "$BAU/hook-obj")/" -o "$BAU/hook"
