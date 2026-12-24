#!/bin/sh
# Baut aus den --clip-Bildfolgen den Vergleichsfilm (heute | A | B) und das Bildblatt.
# Aufruf: vergleich.sh <Ordner mit <variante>-<szene>/<szene>/frame-NNNN.png> <Zielordner>
# Die Bilder entstehen mit SILVERANDASH_TREMBLE=heute|a|b und --clip <szene> --hidden (NICHT-FÜR-MAIN-Stand).
set -e
IN="$1"; OUT="$2"; TMP="$IN/_teile"; mkdir -p "$TMP" "$OUT"
FONT='C\:/Windows/Fonts/consolab.ttf'
CROP='crop=420:520:430:100'

teil() { # szene titel tempo(1|4) nummer
  s="$1"; t="$2"; slow="$3"; n="$4"
  if [ "$slow" = 4 ]; then tempo=" - Zeitlupe 1/4"; else tempo=" - Echtzeit"; fi
  f=""
  i=0
  for v in heute a b; do
    case $v in heute) name="heute";; a) name="A  Beben";; b) name="B  Nachschwingen";; esac
    f="$f[$i:v]$CROP,drawtext=fontfile='$FONT':text='$name':fontcolor=white:fontsize=22:box=1:boxcolor=black@0.6:boxborderw=6:x=10:y=10,pad=iw+4:ih:0:0:color=white[p$i];"
    i=$((i+1))
  done
  f="${f}[p0][p1][p2]hstack=3,pad=iw:ih+40:0:0:color=black,drawtext=fontfile='$FONT':text='$t$tempo':fontcolor=white:fontsize=22:x=12:y=h-30,setpts=$slow*PTS,fps=60,format=yuv420p[v]"
  ffmpeg -nostdin -loglevel error -y \
    -framerate 60 -i "$IN/heute-$s/$s/frame-%04d.png" \
    -framerate 60 -i "$IN/a-$s/$s/frame-%04d.png" \
    -framerate 60 -i "$IN/b-$s/$s/frame-%04d.png" \
    -filter_complex "$f" -map '[v]' -c:v libx264 -crf 22 -preset slow "$TMP/$n.mp4"
  echo "file '$n.mp4'" >> "$TMP/liste.txt"
}

rm -f "$TMP/liste.txt"
n=10
for slow in 1 4; do
  while IFS='|' read -r s t inslow; do
    [ -z "$s" ] && continue
    if [ $slow = 4 ] && [ "$inslow" != z ]; then continue; fi
    n=$((n+1)); teil "$s" "$t" $slow $n
    if [ $slow = 1 ]; then n=$((n+1)); teil "$s" "$t" 1 $n; fi
  done <<LISTE
zittern-ghul-4m|starker Ghul 4 m. Pistole (leicht), dann Gewehr (schwer)|z
zittern-ghul-9m|starker Ghul 9 m. Pistole, dann Gewehr|z
zittern-gorm-4m|Gorm 4 m. Pistole, dann Gewehr|z
zittern-gorm-9m|Gorm 9 m. Pistole, dann Gewehr|z
zittern-ghul-keule|starker Ghul. Keule (schwer, mit Hit-Stop)|z
zittern-gorm-keule|Gorm. Keule (schwer, mit Hit-Stop)|z
zittern-ghul-gang|starker Ghul kommt aus 10 m. Treffer im Lauf|
zittern-gorm-gang|Gorm kommt aus 10 m. Treffer im Lauf|
zittern-ghul-ansage|starker Ghul holt aus. Treffer in die Ansage|z
zittern-gorm-ansage|Gorm holt zum Hammer aus. Treffer in die Ansage|z
zittern-ghul-serie|starker Ghul. Klinge und Pistole so schnell wie erlaubt|
LISTE
done

ffmpeg -nostdin -loglevel error -y -f concat -safe 0 -i "$TMP/liste.txt" -c copy -movflags +faststart "$OUT/vergleich.mp4"
ls -l "$OUT/vergleich.mp4"
rm -rf "$TMP"
