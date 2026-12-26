#!/bin/sh
# Nimmt die Probe-Szenen verborgen auf (probe.patch auf dem Skelett-Zweig, dann "dotnet build src/SilverAndAsh.Game").
# Aufruf im Wurzelordner der gepatchten Kopie:  sh film.sh <Zielordner> [Szenen] [Varianten: heute neu voll]
set -e
OUT="$1"
ALLE="treffer-w-vorn treffer-w-schwer treffer-w-seite treffer-w-hinten treffer-w-serie treffer-w-ansage treffer-w-flanke treffer-s-vorn treffer-s-schwer treffer-s-seite treffer-s-hinten treffer-s-serie treffer-s-ansage"
SCENES="${2:-$ALLE}"
VARIANTS="${3:-heute neu}"
mkdir -p "$OUT"
for s in $SCENES; do
  for v in $VARIANTS; do
    rm -rf "$OUT/$v-$s"
    r=""; if [ "$v" != heute ]; then r="$v"; fi
    SILVERANDASH_PROBE_NOTURN=1 SILVERANDASH_RECOIL=$r timeout 800 src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe --clip "$s" --hidden --out "$OUT/$v-$s" >"$OUT/$v-$s.log" 2>&1 || echo "FEHLER $v $s"
  done
done
