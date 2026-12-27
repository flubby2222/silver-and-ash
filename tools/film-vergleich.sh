#!/usr/bin/env bash
# Comparison film "before | after" out of two runs of the same motion scenes (issue #1686): first every case at real
# speed, then every case at a quarter of it. Needs ffmpeg and the Windows font consolab.ttf.
#
# Record both sides first, into one folder per run (see docs/foto-skript.md), e.g. with the build of origin/main and
# with your own:  SilverAndAsh.Game.exe --clip <scene> --hidden --out <run folder>
#
# Usage (Git Bash):
#   tools/film-vergleich.sh <before> <after> <film.mp4> <scene>:<label> [<scene>:<label> ...]
#
#   <before>, <after>  the two run folders; each holds <scene>/frame-0000.png ...
#   <label>            the line over the case; _ stands for a space
#
# Settings (environment):
#   FPS      pictures per second of the recordings, default 60 (a scene that films every tick)
#   CROP     ffmpeg crop of each picture, default 640:640:320:40 (the middle of a 1280 x 720 picture)
#   SIZE     width and height of each side in the film, default 540
#   HEADS    the two column heads, default "heute neu"
#   SLOW     the slow pass, default 4 (a quarter speed); 1 = none
set -euo pipefail

[ $# -ge 4 ] || { echo "Usage: $0 <before> <after> <film.mp4> <scene>:<label> ..." >&2; exit 2; }
before="$1"; after="$2"; film="$3"; shift 3
FPS="${FPS:-60}"; CROP="${CROP:-640:640:320:40}"; SIZE="${SIZE:-540}"; SLOW="${SLOW:-4}"
read -r left right <<<"${HEADS:-heute neu}"
font='C\:/Windows/Fonts/consolab.ttf'
parts="$film.teile"
mkdir -p "$parts"
: > "$parts/echt.txt"
: > "$parts/langsam.txt"

passes="echt"
[ "$SLOW" = 1 ] || passes="echt langsam"
for entry in "$@"; do
  scene="${entry%%:*}"
  label="${entry#*:}"; label="${label//_/ }"
  for pass in $passes; do
    factor=1; note=""
    if [ "$pass" = langsam ]; then factor="$SLOW"; note=" - 1/$SLOW"; fi
    side="crop=$CROP,scale=$SIZE:$SIZE:flags=neighbor,drawtext=fontfile='$font':x=14:y=12:fontsize=28:fontcolor=white"
    nice -n 10 ffmpeg -nostdin -loglevel error -y \
      -framerate "$FPS" -i "$before/$scene/frame-%04d.png" -framerate "$FPS" -i "$after/$scene/frame-%04d.png" \
      -filter_complex "[0:v]$side:text='$left'[l];[1:v]$side:text='$right'[r];[l][r]hstack=2,pad=iw:ih+48:0:48:black,drawtext=fontfile='$font':text='$label$note':x=(w-tw)/2:y=10:fontsize=28:fontcolor=white,setpts=$factor*PTS,fps=30[v]" \
      -map "[v]" -c:v libx264 -preset medium -crf 27 -pix_fmt yuv420p -threads 2 "$parts/$pass-$scene.mp4"
    echo "file '$pass-$scene.mp4'" >> "$parts/$pass.txt"
  done
done

cat "$parts/echt.txt" "$parts/langsam.txt" > "$parts/alle.txt"
nice -n 10 ffmpeg -nostdin -loglevel error -y -f concat -safe 0 -i "$parts/alle.txt" -c copy "$film"
rm -rf "$parts"
echo "$film"
