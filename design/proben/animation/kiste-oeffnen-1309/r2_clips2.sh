#!/bin/bash
# Clips aus benannten Bilderordnern (Nachtrag Runde 2): bash r2_clips2.sh <Wurzel> <Ausgabe> <Ordner>:<Clipname> ...
# Beispiel: bash r2_clips2.sh $S/r2 clips s1n0:r2_stufe1_common s5n1:r2_stufe5_vampiric_schwarz
# Bilder f<Tick>.png (Schritt 2 Ticks = 30 Bilder/s); ffmpeg kennt hier keine Glob-Muster: erst nummeriert kopieren.
set -e
ROOT="$1"; OUT="$2"; shift 2
mkdir -p "$OUT"
for sp in "$@"; do
  d="${sp%%:*}"; n="${sp##*:}"; tmp="$ROOT/seq_$d"; rm -rf "$tmp"; mkdir -p "$tmp"; i=0
  for f in $(ls "$ROOT/$d"/f*.png | sort); do cp "$f" "$tmp/$(printf 'n%04d.png' $i)"; i=$((i+1)); done
  ffmpeg -loglevel error -y -framerate 30 -i "$tmp/n%04d.png" -vf "scale=480:360:flags=neighbor,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=none" "$OUT/$n.gif"
  ffmpeg -loglevel error -y -framerate 30 -i "$tmp/n%04d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$OUT/$n.mp4"
done
