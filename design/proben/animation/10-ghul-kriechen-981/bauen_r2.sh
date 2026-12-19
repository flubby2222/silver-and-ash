#!/bin/bash
# Baut aus den Einzelbildern (ghul_kriechen.py --modus bilder, Ticks 24..150 in Zweierschritten) Blaetter und GIFs.
# Aufruf: bauen.sh <zwischen-ordner> <ausgabe-ordner>
# Runde 2. Blatt: Zeilen = heute, A (Runde 1), A nur Ellbogen, A etwas hoeher, A deutlich hoeher. GIF: A (Runde 1) | Ellbogen | etwas hoeher | deutlich hoeher, mit Ticknummer im Bild;
# "echt" = Echtzeit (30 Bilder je Sekunde bei Zweierschritten), "langsam" = Ticks 36..84 in 4facher Zeitlupe.
# ffmpeg kennt keine Muster mit Luecken: Kopien fortlaufend nummerieren. Jedes GIF muss unter 1 MB bleiben (Breite sinkt, bis es passt).
Z="$1"; A="$2"; mkdir -p "$A"
F="C\\:/Windows/Fonts/consola.ttf"
VARS="heute a e h1 h2"; GVARS="a e h1 h2"
declare -A NAME=( [heute]="heute" [a]="A Runde 1" [e]="A Ellbogen" [h1]="A etwas hoeher" [h2]="A deutlich hoeher" )
LOGO="ffmpeg -hide_banner -loglevel error -y"
for R in ${ANSICHTEN:-$(ls "$Z" | grep -E "^(seite_folgt|seite_fest|vorn|spieler)$")}; do
  # seite_fest zeigt nur die Strecke, die ins Bild passt (Ticks 24..90); die anderen Ansichten 24..150
  BEG=24; TL=36
  if [ "$R" = seite_fest ]; then BIS=90; BLATT="24 36 44 52 60 70 80 88"; NECHT=34
  elif [ "$R" = spieler ]; then BEG=64; TL=96; BIS=150; BLATT="76 88 98 106 112 118 134 150"; NECHT=44   # Ghul ist anfangs 8 m weg: Gif ab Tick 64
  else BIS=150; BLATT="24 36 44 52 60 118 134 150"; NECHT=64; fi
  for V in $VARS; do
    mkdir -p "$Z/seq/$R/$V"; i=0
    for T in $(seq $BEG 2 $BIS); do cp "$Z/$R/$V/t$(printf %03d $T).png" "$Z/seq/$R/$V/f$(printf %03d $i).png"; i=$((i+1)); done
  done
  # Blatt
  for V in $VARS; do
    IN=""; FC=""; i=0
    for T in $BLATT; do IN="$IN -i $Z/$R/$V/t$(printf %03d $T).png"; FC="$FC[$i:v]scale=200:-1,drawtext=fontfile='$F':text='${NAME[$V]} t$T':x=4:y=4:fontsize=14:fontcolor=white:box=1:boxcolor=black@0.6[c$i];"; i=$((i+1)); done
    S=""; for ((k=0;k<i;k++)); do S="$S[c$k]"; done
    $LOGO $IN -filter_complex "${FC}${S}hstack=inputs=$i" -frames:v 1 "$Z/zeile_${R}_$V.png"
  done
  $LOGO -i "$Z/zeile_${R}_heute.png" -i "$Z/zeile_${R}_a.png" -i "$Z/zeile_${R}_e.png" -i "$Z/zeile_${R}_h1.png" -i "$Z/zeile_${R}_h2.png" -filter_complex "vstack=inputs=5" -frames:v 1 "$A/blatt_$R.png"
  # GIFs
  for MODUS in echt langsam; do
    if [ "$MODUS" = echt ]; then START=0; N=$NECHT; FPS=30; T0=$BEG; TXT="Echtzeit"; else START=$(( (TL-BEG)/2 )); N=25; FPS=7.5; T0=$TL; TXT="4x langsam"; fi
    for W in 260 230 200 180 160 140 120; do COL=48; [ "$W" -le 160 ] && COL=32
      INP=""; FC=""; k=0
      for V in $GVARS; do INP="$INP -framerate $FPS -start_number $START -i $Z/seq/$R/$V/f%03d.png"; FC="$FC[$k:v]trim=end_frame=$N,scale=$W:-1,drawtext=fontfile='$F':text='${NAME[$V]}':x=5:y=5:fontsize=15:fontcolor=white:box=1:boxcolor=black@0.6[x$k];"; k=$((k+1)); done
      $LOGO $INP -filter_complex "${FC}[x0][x1][x2][x3]hstack=inputs=4,drawtext=fontfile='$F':text='Tick %{eif\\:n*2+$T0\\:d}  ($TXT)':x=w-tw-6:y=h-th-6:fontsize=17:fontcolor=yellow:box=1:boxcolor=black@0.6,split[a][b];[a]palettegen=max_colors=$COL[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" "$A/kriechen_${R}_$MODUS.gif"
      SZ=$(stat -c %s "$A/kriechen_${R}_$MODUS.gif"); [ "$SZ" -lt 1000000 ] && break
    done
    echo "$R $MODUS Breite $W: $SZ Byte"
  done
done
ls -l "$A"
