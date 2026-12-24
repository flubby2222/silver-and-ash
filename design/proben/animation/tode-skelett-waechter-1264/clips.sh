#!/bin/sh
# Nimmt die Clips der Todesfassungen verborgen auf (nur Debug, nur auf dem Probe-Branch: Spielcode "NICHT FUER MAIN").
# Aufruf aus dem Repository-Wurzelverzeichnis:  sh design/proben/animation/tode-skelett-waechter-1264/clips.sh <neuer Ordner auf D:>
# Je Fassung (heute, A, B) und Szene 149 Bilder; danach filme.py und den Ordner loeschen.
set -e
ziel=$1
tab="$(pwd -W 2>/dev/null || pwd)/design/proben/animation/tode-skelett-waechter-1264/tabellen"
dotnet build src/SilverAndAsh.Game -c Debug -v q -m:2
for f in heute A B; do
  for s in waechter-vorn waechter-seite skelett-vorn skelett-seite; do
    if [ "$f" = heute ]; then
      unset SILVER_TOD_WAECHTER SILVER_TOD_SKELETT
    else
      export SILVER_TOD_WAECHTER="$tab/waechter_$f.tod" SILVER_TOD_SKELETT="$tab/skelett_$f.tod"
    fi
    dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "tod-$s" --hidden --window 854x480 --out "$ziel/$f-$s" > "$ziel-$f-$s.log" 2>&1
    echo "$f $s $(ls "$ziel/$f-$s/tod-$s" | wc -l) Bilder"
  done
done
