#!/bin/bash
# Baut aus den Einzelbildern (ghul_treffer.py --modus bilder) Blaetter und GIFs. Aufruf: bauen.sh <zwischen-ordner> <ausgabe-ordner>
# Braucht ffmpeg (drawtext). Blatt: Zeilen = heute, A, B; Spalten = Ticks. GIF: heute | A | B nebeneinander, 4x langsam (15 fps), Ticktext im Bild.
Z="$1"; A="$2"; mkdir -p "$A"
F="C\\:/Windows/Fonts/consola.ttf"
TICKS="-2 0 1 2 3 4 6 9 12 18 24"
nm() { printf "t%+03d.png" "$1"; }
for R in vorn seite hinten; do
  ROWS=""
  for V in heute a b; do
    IN=""; FC=""; i=0; N=0
    for T in $TICKS; do IN="$IN -i $Z/$R/$V/$(nm $T)"; FC="$FC[$i:v]scale=210:-1,drawtext=fontfile='$F':text='$V t$T':x=4:y=4:fontsize=16:fontcolor=white:box=1:boxcolor=black@0.6[c$i];"; i=$((i+1)); done
    S=""; for ((k=0;k<i;k++)); do S="$S[c$k]"; done
    ffmpeg -hide_banner -loglevel error -y $IN -filter_complex "${FC}${S}hstack=inputs=$i" -frames:v 1 "$Z/zeile_${R}_$V.png"
  done
  ffmpeg -hide_banner -loglevel error -y -i "$Z/zeile_${R}_heute.png" -i "$Z/zeile_${R}_a.png" -i "$Z/zeile_${R}_b.png" -filter_complex "vstack=inputs=3" -frames:v 1 "$A/blatt_$R.png"
  # GIF: ffmpeg kennt keine Muster mit Vorzeichen, deshalb fortlaufend nummerierte Kopien
  for V in heute a b; do mkdir -p "$Z/seq/$R/$V"; i=0; for T in $(seq -4 30); do cp "$Z/$R/$V/$(nm $T)" "$Z/seq/$R/$V/f$(printf %03d $i).png"; i=$((i+1)); done; done
  ffmpeg -hide_banner -loglevel error -y -framerate 15 -i "$Z/seq/$R/heute/f%03d.png" -framerate 15 -i "$Z/seq/$R/a/f%03d.png" -framerate 15 -i "$Z/seq/$R/b/f%03d.png" \
    -filter_complex "[0:v]scale=300:-1,drawtext=fontfile='$F':text='heute':x=6:y=6:fontsize=18:fontcolor=white:box=1:boxcolor=black@0.6[x0];[1:v]scale=300:-1,drawtext=fontfile='$F':text='A stark':x=6:y=6:fontsize=18:fontcolor=white:box=1:boxcolor=black@0.6[x1];[2:v]scale=300:-1,drawtext=fontfile='$F':text='B schwach':x=6:y=6:fontsize=18:fontcolor=white:box=1:boxcolor=black@0.6[x2];[x0][x1][x2]hstack=inputs=3,drawtext=fontfile='$F':text='Tick %{eif\\:n-4\\:d}  (4x langsam)':x=w-tw-8:y=h-th-8:fontsize=20:fontcolor=yellow:box=1:boxcolor=black@0.6,split[a][b];[a]palettegen=max_colors=48[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" "$A/treffer_$R.gif"
done
ls -l "$A"
