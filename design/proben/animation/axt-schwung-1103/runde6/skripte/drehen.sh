#!/usr/bin/env bash
# Dreht eine Fassung aus dem echten Spiel (verborgen, ohne Ton):
#   drehen.sh <spalter5-spaet|vorn-spaet> <Szene> <Ordner (absolut)>
# Wie runde5/skripte/drehen.sh (dort stehen die Szenen); vorn liest haltungen.json neben diesem Skript.
# Braucht einen gebauten Probe-Stand (Debug) und HAKEN=<AxtSzenen.dll> aus runde5/skripte/foto.
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
S="$(cd "$HIER/../.." && pwd -W 2>/dev/null || pwd)"
WURZEL="$(cd "$S/../../../.." && pwd -W 2>/dev/null || pwd)"
art=$1; szene=$2; ziel=$3
mkdir -p "$ziel"
export AXT_MODELL="$S/runde5/modell/axt_faust_probe.glb" AXT_AERMEL="$S/runde5/modell/aermel_gerade.glb" AXT_SCHWUNG="${art%-spaet}" AXT_LOG="$ziel/$art-$szene.log"
case $art in
    spalter5*) export AXT_HALTUNGEN="$S/runde5/skripte/haltungen.json" ;;
    vorn*) export AXT_HALTUNGEN="$HIER/haltungen.json" ;;
esac
[ "$art" = "${art%-spaet}" ] || export AXT_LEUCHTEN=spaet
for versuch in 1 2 3; do
    rm -rf "${ziel:?}/$art-$szene" "$ziel/roh-$art-$szene"; rm -f "$AXT_LOG"
    DOTNET_STARTUP_HOOKS="${HAKEN:-$WURZEL/tmp/hook/AxtSzenen.dll}" "$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe" \
        --clip "axe-$szene" --hidden --out "$ziel/roh-$art-$szene" > "$ziel/$art-$szene.txt" 2>&1
    mv "$ziel/roh-$art-$szene/axe-$szene" "$ziel/$art-$szene"; rm -rf "${ziel:?}/roh-$art-$szene"
    # Das verborgene Fenster kann mitten im Dreh eine andere Größe bekommen; dann verwirft ffmpeg still die ersten Bilder.
    groessen=$(file "$ziel/$art-$szene"/*.png | grep -o '[0-9]* x [0-9]*' | sort | uniq -c)
    [ "$(wc -l <<< "$groessen")" = 1 ] && [[ "$groessen" == *"1280 x 720" ]] && { echo "$art $szene: $(ls "$ziel/$art-$szene" | wc -l) Bilder,$groessen"; exit 0; }
done
echo "$art $szene: Fenster wechselte dreimal die Größe: $groessen" >&2; exit 3
