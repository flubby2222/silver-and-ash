#!/bin/sh
# Nimmt die Probe-Szenen verborgen auf. Aufruf im Wurzelordner nach "dotnet build":
#   sh design/proben/animation/zittern-1027/film.sh <Zielordner> [Szenen] [Varianten]
set -e
OUT="$1"
SCENES="${2:-zittern-ghul-4m zittern-ghul-9m zittern-gorm-4m zittern-gorm-9m zittern-ghul-gang zittern-gorm-gang zittern-ghul-ansage zittern-gorm-ansage zittern-ghul-keule zittern-gorm-keule zittern-ghul-serie}"
VARIANTS="${3:-heute a b}"
mkdir -p "$OUT"
for s in $SCENES; do
  for v in $VARIANTS; do
    rm -rf "$OUT/$v-$s"
    SILVERANDASH_TREMBLE=$v dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "$s" --hidden --out "$OUT/$v-$s" >"$OUT/$v-$s.log" 2>&1 || echo "FEHLER $v $s"
  done
done
