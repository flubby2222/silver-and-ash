#!/bin/sh
# Vergleichsblatt alt/neu:  sh blatt.sh <Fotos alt> <Fotos neu> <Blatt.png>   (Ordner aus foto.sh)
# Zeilen: Kopf nah, 3 m, 10 m; Spalten: Ruhe alt, Ruhe neu, Ausholen alt, Ausholen neu. Ausschnitte ungefiltert vergroessert.
alt=$1; neu=$2; ziel=$3; F="fontfile=C\\\\:/Windows/Fonts/arial.ttf:fontsize=26:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=6:x=8:y=8"
in=""; fl=""; lay=""; i=0; y=0
for z in kopf m3 m10; do
  case $z in kopf) r=300:250:300:120; t="Kopf nah";; m3) r=240:200:307:140; t="3 m";; m10) r=96:80:379:200; t="10 m";; esac
  x=0
  for p in "ruhe alt" "ruhe neu" "aus alt" "aus neu"; do
    set -- $p; o=$alt; [ $2 = neu ] && o=$neu
    c=$r; [ $z = m3 ] && [ $1 = aus ] && c=240:200:307:80; [ $z = m10 ] && [ $1 = aus ] && c=96:80:379:182; [ $z = kopf ] && [ $1 = aus ] && c=300:250:280:150
    h=Ruhe; [ $1 = aus ] && h=Ausholen
    in="$in -i $o/$z-$1/$z-$1.png"
    fl="$fl[$i]crop=$c,scale=480:400:flags=neighbor,drawtext=$F:text='$t  $h  $2'[v$i];"
    lay="$lay$([ $i = 0 ] || echo '|')$((x*480))_$((y*400))"; x=$((x+1)); i=$((i+1))
  done; y=$((y+1))
done
ffmpeg -y -loglevel error $in -filter_complex "$fl[v0][v1][v2][v3][v4][v5][v6][v7][v8][v9][v10][v11]xstack=inputs=12:layout=$lay" -frames:v 1 "$ziel"
