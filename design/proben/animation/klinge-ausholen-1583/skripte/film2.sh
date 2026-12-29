#!/usr/bin/env bash
# Film zur Runde 2 (#1583): film2.sh <Ordner aus drehen.sh> <Ziel.mp4>. Fassung A auf den Ghul: Echtzeit, dann der schnelle und
# der aufgeladene Stich 3x langsamer. 854x480 unverkleinert.
set -euo pipefail
q="$1/huefte-stab-hit"; ziel=$2; t="$1/teile"; rm -rf "$t"; mkdir -p "$t"
F="fontfile='C\:/Windows/Fonts/arial.ttf'"; n=0
teil() { n=$((n+1)); ffmpeg -v error -y -framerate 60 -start_number "$1" -i "$q/frame-%04d.png" \
    -vf "setpts=$3*PTS,fps=60,drawtext=$F:text='$4':x=(w-tw)/2:y=14:fontsize=18:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=6" \
    -frames:v $(( ($2 - $1 + 1) * $3 )) -c:v libx264 -crf 17 -preset slow -pix_fmt yuv420p -an "$t/$n.mp4"; echo "file '$n.mp4'" >> "$t/liste.txt"; }
teil 0 209 1 "Echtzeit"; teil 0 60 3 "schnelle Stiche, 3x langsamer"; teil 95 195 3 "aufladen und zustechen, 3x langsamer"
ffmpeg -v error -y -f concat -safe 0 -i "$t/liste.txt" -c copy -movflags +faststart "$ziel"; rm -rf "$t"
