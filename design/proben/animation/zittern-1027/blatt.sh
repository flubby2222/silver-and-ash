#!/bin/sh
# Bildblatt zum Vergleich: je Fall eine Zeile heute, A, B; Bilder im Abstand von 2 Ticks ab dem Treffer.
# Aufruf: blatt.sh <Ordner der Bildfolgen> <Zielordner>   (dieselben Eingaben wie vergleich.sh)
set -e
IN="$1"; OUT="$2"; TMP="$IN/_blatt"; mkdir -p "$TMP" "$OUT"
FONT='C\:/Windows/Fonts/consolab.ttf'

zeile() { # nummer szene variante erstes-bild beschriftung
  ffmpeg -nostdin -loglevel error -y -start_number "$4" -i "$IN/$3-$2/$2/frame-%04d.png" -frames:v 1 \
    -vf "framestep=2,crop=300:440:490:110,scale=200:294:flags=neighbor,tile=10x1:padding=2:color=white,pad=iw:ih+22:0:22:color=black,drawtext=fontfile='$FONT':text='$5':fontcolor=white:fontsize=16:x=6:y=3" \
    "$TMP/$1.png"
}

n=10
while IFS='|' read -r s start titel; do
  [ -z "$s" ] && continue
  for v in heute a b; do
    case $v in heute) name="heute";; a) name="A Beben";; b) name="B Nachschwingen";; esac
    n=$((n+1)); zeile $n "$s" $v "$start" "$titel - $name"
  done
done <<LISTE
zittern-ghul-4m|13|starker Ghul 4 m, leicht (Pistole)
zittern-ghul-4m|61|starker Ghul 4 m, schwer (Gewehr)
zittern-gorm-4m|13|Gorm 4 m, leicht (Pistole)
zittern-gorm-4m|61|Gorm 4 m, schwer (Gewehr)
zittern-gorm-9m|61|Gorm 9 m, schwer (Gewehr)
LISTE
ffmpeg -nostdin -loglevel error -y -pattern_type sequence -start_number 11 -i "$TMP/%d.png" -frames:v 1 -vf "tile=1x15:padding=8:color=0x404040" "$OUT/blatt.png"
rm -rf "$TMP"
ls -l "$OUT/blatt.png"
