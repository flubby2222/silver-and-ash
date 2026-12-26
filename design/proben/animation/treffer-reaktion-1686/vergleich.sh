#!/bin/sh
# Baut aus den Aufnahmen von film.sh die Vergleichsfilme: zuerst alle Fälle in Echtzeit, dann in 1/4.
# Aufruf:  sh vergleich.sh <Aufnahmeordner> <Zielordner> <w|s|front>     (braucht ffmpeg und eine Windows-Schrift)
#   w      Gruftwächter: heute | neu (Fassung B)
#   s      Skelett:      heute | neu
#   front  Gruftwächter von vorn: heute | A (voll) | B (Panzerfront gedämpft)
set -e
IN="$1"; OUT="$2"; MODE="$3"
FONT='C\:/Windows/Fonts/consolab.ttf'
T="$OUT/teile-$MODE"
mkdir -p "$T"
F=w; CROP="crop=640:640:320:40"; SIZE=540
COLS="heute:heute neu:neu"
# Fall : erstes Bild : Text
LIST="vorn:0:von_vorn schwer:0:schwerer_Treffer seite:0:von_der_Seite hinten:0:von_hinten serie:0:drei_Treffer ansage:0:beim_Ausholen flanke:0:in_die_Seite,_während_er_sich_erholt"
NAME=gruftwaechter
if [ "$MODE" = s ]; then
  F=s; CROP="crop=560:560:360:100"; NAME=skelett
  LIST="vorn:30:von_vorn schwer:30:schwerer_Treffer seite:30:von_der_Seite hinten:30:von_hinten serie:30:drei_Treffer ansage:${ANSAGE_AB:-60}:beim_Anlegen"
elif [ "$MODE" = front ]; then
  SIZE=420; NAME=gruftwaechter-front
  COLS="heute:heute voll:A_voll neu:B_Panzerfront"
  LIST="vorn:0:von_vorn schwer:0:schwerer_Treffer serie:0:drei_Treffer"
fi
: > "$T/echt.txt"; : > "$T/langsam.txt"
for e in $LIST; do
  s=${e%%:*}; rest=${e#*:}; from=${rest%%:*}; label=$(echo "${rest#*:}" | tr '_' ' ')
  for speed in echt langsam; do
    if [ $speed = echt ]; then k=1; extra=""; else k=4; extra=" - 1/4"; fi
    set --; chain=""; heads=""; n=0
    for c in $COLS; do
      v=${c%%:*}; head=$(echo "${c#*:}" | tr '_' ' ')
      set -- "$@" -framerate 60 -start_number "$from" -i "$IN/$v-treffer-$F-$s/treffer-$F-$s/frame-%04d.png"
      chain="$chain[$n:v]$CROP,scale=$SIZE:$SIZE:flags=neighbor,drawtext=fontfile='$FONT':text='$head':x=14:y=12:fontsize=28:fontcolor=white[c$n];"
      heads="$heads[c$n]"; n=$((n+1))
    done
    nice -n 10 ffmpeg -nostdin -loglevel error -y "$@" \
      -filter_complex "$chain${heads}hstack=$n,pad=iw:ih+48:0:48:black,drawtext=fontfile='$FONT':text='$label$extra':x=(w-tw)/2:y=10:fontsize=28:fontcolor=white,setpts=$k*PTS,fps=30[v]" \
      -map "[v]" -c:v libx264 -preset medium -crf 29 -pix_fmt yuv420p -threads 2 "$T/$speed-$s.mp4"
    echo "file '$speed-$s.mp4'" >> "$T/$speed.txt"
  done
done
cat "$T/echt.txt" "$T/langsam.txt" > "$T/alle.txt"
nice -n 10 ffmpeg -nostdin -loglevel error -y -f concat -safe 0 -i "$T/alle.txt" -c copy "$OUT/$NAME.mp4"
rm -rf "$T"
echo "$OUT/$NAME.mp4"
