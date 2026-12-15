#!/usr/bin/env bash
# Verhaltensbeleg fuer Umbauten ohne geaendertes Verhalten (Issue #1160): faehrt dieselben Aufrufe mit zwei Builds
# hintereinander am selben Bildschirm und legt Ausgaben und SHA-256 der Fotos ab.
# Aufruf: tools/verhalten-vergleich.sh <ordner-alt> <ordner-neu> <ausgabe-ordner> [zeitgrenze-sekunden je Foto-Lauf, Standard 1500]
# <ordner-alt>/<ordner-neu>: Ergebnis von `dotnet build src/SilverAndAsh.Game -c Debug -o <ordner>` (Debug, wegen --photo).
# Danach: diff -r <ausgabe>/alt <ausgabe>/neu  (nur die Datei zeit.txt darf abweichen; sie steht ausserhalb).
set -u
alt=${1:?ordner-alt}; neu=${2:?ordner-neu}; out=${3:?ausgabe-ordner}; limit=${4:-1500}
mkdir -p "$out"
for side in alt neu; do
  dir=$alt; [ "$side" = neu ] && dir=$neu
  o="$out/$side"; mkdir -p "$o"
  exe="$dir/SilverAndAsh.Game.exe"
  start=$(date +%s)
  # Fehlerausgaben im Wortlaut (Schalter, die vor dem Fenster scheitern oder nur auflisten).
  i=0
  for args in "--seed abc" "--level nofile" "--photo nosuchscene" "--photo list" "--clip list"; do
    i=$((i+1))
    timeout 120 "$exe" $args > "$o/aus$i.txt" 2> "$o/fehler$i.txt"; echo "$args => exit $?" >> "$o/exit.txt"
  done
  timeout 300 "$exe" --smoke > "$o/smoke.txt" 2> "$o/smoke-fehler.txt"; echo "--smoke => exit $?" >> "$o/exit.txt"
  mkdir -p "$o/fotos"
  timeout "$limit" "$exe" --photo all --out "$o/fotos" > "$o/photo.txt" 2> "$o/photo-fehler.txt"; echo "--photo all => exit $?" >> "$o/exit.txt"
  (cd "$o/fotos" && find . -name '*.png' | sort | xargs sha256sum) > "$o/hashes.txt"
  wc -l < "$o/hashes.txt" > "$o/anzahl.txt"
  echo "$side: $(( $(date +%s) - start )) s" >> "$out/zeit.txt"
done
echo fertig >> "$out/zeit.txt"
