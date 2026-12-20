#!/bin/bash
# Runde 6: baut aus den Bildern von r6_lauf.sh die Clips (GIF + MP4, 480x360, 30 Bilder/s) nach clips/r6_<ansicht>_stufe<n>_<name>.
# Aufruf: bash r6_clips.sh <Ordner der Zwischenbilder (r6_lauf.sh)> <Zwischenordner fuer nummerierte Kopien>
# ffmpeg kennt hier keine Glob-Muster und braucht fortlaufende Nummern: erst nummeriert kopieren.
set -e
SW="$1"; TMP="$2"; H="$(cd "$(dirname "$0")" && pwd)"; OUT="$H/clips"
mkdir -p "$OUT" "$TMP"
clip(){ # Bilderordner  Dateiname ohne Endung
  local src="$SW/$1" t="$TMP/seq_$1"; rm -rf "$t"; mkdir -p "$t"; local i=0 f
  for f in $(ls "$src"/f*.png | sort); do cp "$f" "$t/$(printf 'n%04d.png' $i)"; i=$((i+1)); done
  echo "$2 $i Bilder"
  ffmpeg -loglevel error -y -framerate 30 -i "$t/n%04d.png" -vf "scale=480:360:flags=neighbor,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=none" "$OUT/$2.gif"
  ffmpeg -loglevel error -y -framerate 30 -i "$t/n%04d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$OUT/$2.mp4"
}
for v in front schraeg seite; do
  clip c_$v r6_${v}_stufe1_common
  clip e_$v r6_${v}_stufe3_epic
  clip v_$v r6_${v}_stufe5_vampiric_schwarz
done
