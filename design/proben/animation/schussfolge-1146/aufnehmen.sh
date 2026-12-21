#!/bin/bash
# Nimmt Clip-Szenen der Probe auf. Aufruf: aufnehmen.sh <Tabellenordner> <Ausgabeordner (absolut, neu)> <Szene>...
# Voraussetzung: lokale Probe-Patches (siehe LIESMICH), Debug-Build.
tab="$1"; out="$2"; shift 2
export SF_GEWEHR="$tab/gewehr.csv" SF_MESSER="$tab/messer.csv"
for s in "$@"; do
  dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "$s" --out "$out" > /dev/null 2>&1
done
