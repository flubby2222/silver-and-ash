#!/bin/bash
# Aufruf: clips.sh <filmordner> <zielordner>  -> je Ordner <figur>_<var>_<ansicht> eine GIF (30 B/s = 2 Ticks je Bild)
for d in "$1"/*_spiel "$1"/*_seite; do
  n=$(basename "$d"); T="$d/_num"; rm -rf "$T"; mkdir -p "$T"; i=0
  for f in $(ls "$d"/t*.png | sort); do cp "$f" "$T/$(printf %04d $i).png"; i=$((i+1)); done
  ffmpeg -hide_banner -loglevel error -y -framerate 30 -i "$T/%04d.png" -vf "palettegen=max_colors=64:stats_mode=diff" "$T/p.png"
  ffmpeg -hide_banner -loglevel error -y -framerate 30 -i "$T/%04d.png" -i "$T/p.png" -lavfi "paletteuse=dither=none" "$2/$n.gif"
  rm -rf "$T"
done
