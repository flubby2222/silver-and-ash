#!/bin/bash
# Baut aus den Blender-Bildern (kiste_film.py) Clips: je Stufe GIF + MP4, dazu den Gesamtclip (alle fünf, gleichzeitig).
# Aufruf: bash clips.sh <Bilderwurzel mit s1n1..s5n1> <Variante n1|n0> <Ausgabeordner>
# Bilder heißen f<Tick>.png (Schritt 2 Ticks = 30 Bilder/s). ffmpeg kennt hier keine Glob-Muster: erst nummeriert kopieren.
set -e
ROOT="$1"; V="$2"; OUT="$3"
mkdir -p "$OUT"
for s in 1 2 3 4 5; do
  src="$ROOT/s${s}${V}"; tmp="$ROOT/seq_s${s}${V}"; rm -rf "$tmp"; mkdir -p "$tmp"
  i=0
  for f in $(ls "$src"/f*.png | sort); do cp "$f" "$tmp/$(printf 'n%04d.png' $i)"; i=$((i+1)); done
  ffmpeg -loglevel error -y -framerate 30 -i "$tmp/n%04d.png" -vf "scale=480:360:flags=neighbor,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=none" "$OUT/r2_stufe${s}_${V}.gif"
  ffmpeg -loglevel error -y -framerate 30 -i "$tmp/n%04d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$OUT/r2_stufe${s}_${V}.mp4"
done
# Gesamtclip: oben Common, Rare, Epic; unten Legendary, Vampiric, Leerfeld. Kürzere Clips halten ihr letztes Bild.
N=$(ls "$ROOT/seq_s5${V}" | wc -l)
IN=""; FL=""
for s in 1 2 3 4 5; do
  IN="$IN -framerate 30 -i $ROOT/seq_s${s}${V}/n%04d.png"
  FL="$FL[$((s-1)):v]scale=400:300:flags=neighbor,tpad=stop_mode=clone:stop=$N[v$s];"
done
FL="${FL}color=c=0x101014:s=400x300:r=30[v6];[v1][v2][v3][v4][v5][v6]xstack=inputs=6:layout=0_0|400_0|800_0|0_300|400_300|800_300,trim=end_frame=$N"
ffmpeg -loglevel error -y $IN -filter_complex "$FL" -c:v libx264 -pix_fmt yuv420p -crf 20 "$OUT/r2_alle_${V}.mp4"
ffmpeg -loglevel error -y -i "$OUT/r2_alle_${V}.mp4" -vf "scale=900:-1:flags=neighbor,split[a][b];[a]palettegen=max_colors=96:stats_mode=diff[p];[b][p]paletteuse=dither=none" "$OUT/r2_alle_${V}.gif"
ls -la "$OUT"
