#!/bin/sh
# Nimmt die Clips der Todesfassungen verborgen auf (nur Debug). Aufruf aus dem Repository-Wurzelverzeichnis:
#   sh design/proben/animation/ghul-tod-1264/clips.sh <neuer leerer Ordner> [Fassungen] [Szenen]
set -e
ziel=$1
fassungen=${2:-"A B Astra"}
szenen=${3:-"kriechen-2m kriechen-6m ausholen-2m kriechen-seite ausholen-seite stark-2m stark-seite stark-ausholen-seite"}
dotnet build src/SilverAndAsh.Game -c Debug -v q
for f in $fassungen; do (
  for s in $szenen; do
    SILVER_GHUL_TOD=$f dotnet run --no-build --project src/SilverAndAsh.Game -- \
      --clip "ghul-tod-$s" --hidden --window 854x480 --out "$ziel/$f-$s" > "$ziel-$f-$s.log" 2>&1
    echo "$f $s $(ls "$ziel/$f-$s/ghul-tod-$s" | wc -l) Bilder"
  done ) &
done
wait
