#!/bin/sh
# Runde 2 (Gruftwaechter): nimmt B aus Runde 1 und B neu verborgen auf (nur Debug, nur auf dem Probe-Branch).
# Aufruf aus dem Repository-Wurzelverzeichnis:  sh design/proben/animation/tode-skelett-waechter-1264/runde2/clips.sh <neuer Ordner auf D:> [Szenen]
# Je Szene 190 bis 232 Bilder; danach filme.py und den Ordner loeschen. Jeder Clip braucht einen neuen Ordner.
set -e
ziel=$1
shift
wurzel="$(pwd -W 2>/dev/null || pwd)/design/proben/animation/tode-skelett-waechter-1264"
dotnet build src/SilverAndAsh.Game -c Debug -v q -m:2
for f in B1 B2; do
  if [ "$f" = B1 ]; then
    export SILVER_TOD_WAECHTER="$wurzel/tabellen/waechter_B.tod"
    unset SILVER_TOD_EFFEKTE
    szenen=${*:-"vorn fern seite"}
  else
    export SILVER_TOD_WAECHTER="$wurzel/runde2/tabellen/waechter_B2.tod" SILVER_TOD_EFFEKTE="$wurzel/runde2/texturen"
    szenen=${*:-"vorn fern seite wand saeule ring"}
  fi
  for s in $szenen; do
    dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "tod-waechter-$s" --hidden --window 854x480 --out "$ziel/$f-$s" > "$ziel-$f-$s.log" 2>&1
    echo "$f $s $(ls "$ziel/$f-$s/tod-waechter-$s" | wc -l) Bilder $(grep -h PROBE "$ziel-$f-$s.log" || true)"
  done
done
