#!/usr/bin/env bash
# Dreht eine Fassung aus dem echten Spiel (verborgen, ohne Ton): drehen.sh <heute|spalter|schraeg|...> <quick|charged|hit> <Ordner>
# Haltungen und Zeiten kommen aus haltungen.json neben diesem Skript, ohne neuen Bau. Braucht einen gebauten Probe-Stand
# (Debug) und den Szenen-Haken: HAKEN=<AxtSzenen.dll>. Legt <Ordner>/<Fassung>-<Szene>/frame-%04d.png an.
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
LIEFER="$(cd "$HIER/../.." && pwd -W 2>/dev/null || pwd)"
WURZEL="$(cd "$LIEFER/../../../.." && pwd -W 2>/dev/null || pwd)"
art=$1; szene=$2; ziel=$3
SPIEL="$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0"
rm -rf "${ziel:?}/$art-$szene" "$ziel/roh-$art-$szene"; rm -f "$ziel/$art-$szene.log"; mkdir -p "$ziel"
[ "$art" = heute ] || export AXT_HALTUNGEN="${AXT_HALTUNGEN:-$HIER/haltungen.json}"
AXT_MODELL="$LIEFER/modell/axt_faust_probe.glb" AXT_SCHWUNG=$art AXT_LOG="$ziel/$art-$szene.log" DOTNET_STARTUP_HOOKS="${HAKEN:-$WURZEL/tmp/hook/AxtSzenen.dll}" \
    "$SPIEL/SilverAndAsh.Game.exe" --clip "axe-$szene" --hidden --out "$ziel/roh-$art-$szene" > "$ziel/$art-$szene.txt" 2>&1
mv "$ziel/roh-$art-$szene/axe-$szene" "$ziel/$art-$szene"; rm -rf "${ziel:?}/roh-$art-$szene"
# Das verborgene Fenster kann mitten im Dreh eine andere Größe bekommen; dann verwirft ffmpeg still die ersten Bilder.
groessen=$(file "$ziel/$art-$szene"/*.png | grep -o '[0-9]* x [0-9]*' | sort | uniq -c)
[ "$(wc -l <<< "$groessen")" = 1 ] || { echo "$art $szene: Fenster wechselte die Größe, neu drehen: $groessen" >&2; exit 3; }
echo "$art $szene: $(ls "$ziel/$art-$szene" | wc -l) Bilder,$groessen"
