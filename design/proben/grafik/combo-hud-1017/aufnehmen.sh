#!/bin/sh
# Spielbilder fuer die Bildprobe #1017 (verborgen, kein Fenster, nichts Hoerbares).
#   sh aufnehmen.sh <Arbeitsordner>          (aus der Wurzel des Repositorys, vorher: dotnet build -m:3)
# Baut den Startup-Hook (werkzeug/) und filmt die beiden Kampfszenen in 1920x1080, 960x540 und 854x480, jeder Tick ein Bild.
# Die Bildordner sind gross: nach entwuerfe.py loeschen.
set -e
here=$(dirname "$0"); work=$1; root=$(pwd -W 2>/dev/null || pwd)
mkdir -p "$work/hookbuild" "$work/temp"
work=$(cd "$work" && (pwd -W 2>/dev/null || pwd))
export TEMP="$work/temp" TMP="$work/temp"
cp "$here"/werkzeug/* "$work/hookbuild/"
dotnet build "$work/hookbuild/nah.csproj" -m:3 -p:CoreDll="$root/src/SilverAndAsh.Core/bin/Debug/net10.0/SilverAndAsh.Core.dll" -o "$work/hook"
exe="$root/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$work/hook/Kampf.dll")"
for size in 1920x1080 960x540 854x480; do
  for scene in kampf-twin kampf-reap; do
    out="$work/c$size-$scene"; rm -rf "$out"
    "$exe" --clip $scene --hidden --window $size --out "$out" >"$work/$size-$scene.log" 2>&1
    case $size in 854x480) cp "$work/$size-$scene.log" "$work/854-$scene.log";; esac
    echo "$size $scene: $(grep -cE '^(HIT|DEAD)' "$work/$size-$scene.log") Ereignisse"
  done
done
