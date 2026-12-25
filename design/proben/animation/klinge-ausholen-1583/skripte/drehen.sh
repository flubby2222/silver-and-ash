#!/usr/bin/env bash
# Dreht Szenen aus dem echten Spiel (verborgen, ohne Ton, 854x480): drehen.sh <heute|huefte|schulter> <Ausgabeordner> <Szene> [Szene ...]
# Braucht den gebauten Probe-Stand (probe.patch, Debug), HAKEN=<KlingenSzenen.dll> aus skripte/foto und MODELL=<Ordner der Probe-glb>.
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W)"; WURZEL="$(cd "$HIER/../../../../.." && pwd -W)"
art=$1; ziel=$2; shift 2; BIN="$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0"
cp "${MODELL:-$HIER/../modell}"/klinge_*.glb "$BIN/assets/models/"
# Nur in der Baukopie: Das Spiel laedt Modelle nur mit Eintrag in seiner Pruefsummenliste.
L="$BIN/assets/models/models.sha256"; { grep -v ' klinge_' "$L"; for f in klinge_faust.glb klinge_aermel.glb; do
    echo "$(sha256sum "$BIN/assets/models/$f" | cut -d' ' -f1) $(stat -c %s "$BIN/assets/models/$f") $f"; done; } > "$L.neu"; mv "$L.neu" "$L"
[ "$art" = heute ] || export KLINGE_HALTUNGEN="$HIER/haltungen.json" KLINGE_FASSUNG="$art"
export KLINGE_SZENEN="$(IFS=,; echo "$*")"
# Das verborgene Fenster kann mitten im Dreh eine andere Groesse bekommen: dann diese Szenen noch einmal, hoechstens dreimal.
for versuch in 1 2 3; do
    [ -n "$KLINGE_SZENEN" ] || break; rm -rf "$ziel/roh-$art"
    DOTNET_STARTUP_HOOKS="$(cygpath -w "${HAKEN:-$WURZEL/tmp/hook/KlingenSzenen.dll}")" timeout 2400 nice -n 10 "$BIN/SilverAndAsh.Game.exe" --clip all --hidden --window 854x480 --out "$ziel/roh-$art" > "$ziel/$art.txt" 2>&1 || tail -3 "$ziel/$art.txt"
    rest=""
    for szene in ${KLINGE_SZENEN//,/ }; do
        g=$(file "$ziel/roh-$art/$szene"/*.png | grep -o '[0-9]* x [0-9]*' | sort | uniq -c || true)
        echo "$art $szene: $g"
        if [ "$(wc -l <<< "$g")" = 1 ] && [[ "$g" == *"854 x 480" ]]; then rm -rf "${ziel:?}/$art-$szene"; mv "$ziel/roh-$art/$szene" "$ziel/$art-$szene"; else rest+=",$szene"; fi
    done
    export KLINGE_SZENEN="${rest#,}"
done
rm -rf "$ziel/roh-$art"
