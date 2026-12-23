#!/bin/sh
# Vergleichsblatt mit drei Spalten (heute | Runde 1 | Runde 2), Ausschnitte ungefiltert vergroessert:
#   sh blatt.sh <Fotos heute> <Fotos R1> <Fotos R2> <Blatt.png> <Szene=B:H:X:Y[=Text]> ...      (Ordner aus foto.sh, je Szene eine Zeile)
#   ohne Szenen: Kopf nah, 3 m und 10 m, je Ruhe und Ausholen
a=$1; b=$2; c=$3; ziel=$4; shift 4
[ $# = 0 ] && set -- "kopf-ruhe=300:250:300:120=Kopf  Ruhe" "kopf-aus=300:250:280:150=Kopf  Ausholen" "m3-ruhe=240:200:307:140=3 m  Ruhe" \
  "m3-aus=240:200:307:80=3 m  Ausholen" "m10-ruhe=96:80:379:200=10 m  Ruhe" "m10-aus=96:80:379:182=10 m  Ausholen"
F="fontfile=C\\\\:/Windows/Fonts/arial.ttf:fontsize=26:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=6:x=8:y=8"
i=0; y=0; fl=""; lay=""; vs=""; n=$(($#*3)); liste=$(mktemp)
for z in "$@"; do
  s=${z%%=*}; r=${z#*=}; t=${r#*=}; r=${r%%=*}; x=0
  for o in "$a" "$b" "$c"; do
    case $x in 0) h=heute;; 1) h="Runde 1";; *) h="Runde 2";; esac
    printf '%s\n' "$o/$s/$s.png" >>"$liste"
    fl="$fl[$i]crop=$r,scale=480:400:flags=neighbor,drawtext=$F:text='$t  $h'[v$i];"; vs="$vs[v$i]"
    lay="$lay$([ $i = 0 ] || echo '|')$((x*480))_$((y*400))"; x=$((x+1)); i=$((i+1))
  done; y=$((y+1))
done
in=$(sed 's/^/-i /' "$liste"); rm "$liste"
ffmpeg -y -loglevel error $in -filter_complex "$fl${vs}xstack=inputs=$n:layout=$lay" -frames:v 1 "$ziel"
