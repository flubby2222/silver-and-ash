#!/bin/sh
# Spielbilder und Ereignisliste fuer die Hoerprobe #1540 (verborgenes Fenster, kein Ton).
#   sh aufnehmen.sh                 (aus der Wurzel des Repositorys, vorher: dotnet build -m:3)
# Bilder nach tmp/combo/c-<szene>/, Ereignisse nach werkzeug/ereignisse-<szene>.txt (eingecheckt, damit film.py
# nachvollziehbar bleibt).
set -e
here=$(dirname "$0"); root=$(pwd -W 2>/dev/null || pwd)
work="$root/tmp/combo"
mkdir -p "$work/hookbuild" "$work/temp"
export TEMP="$work/temp" TMP="$work/temp"
cp "$here"/StartupHook.cs "$here"/kombo.csproj "$work/hookbuild/"
dotnet build "$work/hookbuild/kombo.csproj" -m:3 -p:CoreDll="$root/src/SilverAndAsh.Core/bin/Debug/net10.0/SilverAndAsh.Core.dll" -o "$work/hook" | tail -3
exe="$root/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe"
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$work/hook/Kombo.dll")"
for scene in kombo-drei kombo-hand kombo-zehn; do
  out="$work/c-$scene"; rm -rf "$out"
  "$exe" --clip $scene --hidden --window 960x540 --out "$out" >"$work/$scene.log" 2>&1 || { tail -20 "$work/$scene.log"; exit 1; }
  grep '^EV ' "$work/$scene.log" >"$here/ereignisse-$scene.txt"
  echo "$scene: $(wc -l <"$here/ereignisse-$scene.txt") Ereignisse, $(ls "$out"/*/*.png "$out"/*.png 2>/dev/null | wc -l) Bilder"
done
