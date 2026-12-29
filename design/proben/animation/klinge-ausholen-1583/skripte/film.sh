#!/usr/bin/env bash
# Baut die Filme zu #1583: film.sh <Ordner aus drehen.sh> <Zielordner>. Erwartet <heute|huefte|schulter>-<stab-air|stab-hit>.
#   spielansicht.mp4: 854x480 unverkleinert, heute, A, B nacheinander (Echtzeit). vergleich.mp4: alle drei nebeneinander, Echtzeit und 4x langsamer.
set -euo pipefail
q=$1; ziel=$2; t="$q/teile"; rm -rf "$t"; mkdir -p "$t" "$ziel"
F="fontfile='C\:/Windows/Fonts/arial.ttf'"; enc=(-c:v libx264 -crf 18 -preset slow -pix_fmt yuv420p -r 60 -an)
declare -A N=([heute]="heute im Spiel" [huefte]="A Hüfte" [schulter]="B Schulter")
schild() { echo "drawtext=$F:text='$1':x=(w-tw)/2:y=$2:fontsize=$3:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=6"; }
# allein <Szene> <Fassung> <Text>
allein() { ffmpeg -v error -y -framerate 60 -start_number 0 -i "$q/$2-$1/frame-%04d.png" -vf "$(schild "${N[$2]}" 14 24),$(schild "$3" 52 16)" "${enc[@]}" "$t/s-$1-$2.mp4"
    echo "file 's-$1-$2.mp4'" >> "$t/spiel.txt"; }
# drei <Szene> <von> <bis> <Dehnung> <Text>
z=0
drei() { local ein=() f="" i=0; for a in heute huefte schulter; do ein+=(-framerate 60 -start_number "$2" -i "$q/$a-$1/frame-%04d.png")
        f+="[$i]setpts=$4*PTS,fps=60,scale=640:360,$(schild "${N[$a]}" 8 20),$(schild "$5" 36 14)[v$i];"; i=$((i+1)); done
    z=$((z+1)); ffmpeg -v error -y "${ein[@]}" -filter_complex "$f[v0][v1][v2]hstack=inputs=3" -frames:v $(( ($3 - $2 + 1) * $4 )) "${enc[@]}" "$t/v$z.mp4"
    echo "file 'v$z.mp4'" >> "$t/vergleich.txt"; }
for a in heute huefte schulter; do allein stab-air $a "schneller Stich, dann voll aufgeladen"; allein stab-hit $a "zwei schnelle Stiche, dann aufgeladen, starker Ghul"; done
drei stab-air 0 209 1 "Echtzeit"; drei stab-hit 0 209 1 "Echtzeit"
drei stab-air 18 48 4 "schneller Stich, 4x langsamer"; drei stab-air 70 130 2 "Aufladen, 2x langsamer"; drei stab-air 150 190 4 "aufgeladener Stich, 4x langsamer"
drei stab-hit 150 190 4 "aufgeladener Stich trifft, 4x langsamer"
for f in spiel vergleich; do ffmpeg -v error -y -f concat -safe 0 -i "$t/$f.txt" -c copy -movflags +faststart "$ziel/$([ $f = spiel ] && echo spielansicht || echo vergleich).mp4"; done
rm -rf "$t"; ls -la "$ziel"
