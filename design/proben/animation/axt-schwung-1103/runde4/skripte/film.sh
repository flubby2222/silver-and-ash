#!/usr/bin/env bash
# Baut Vergleichsfilm und Bildblatt aus den gedrehten Bildern: film.sh <Ordner aus drehen.sh> <Zielordner>
# Erwartet <heute|spalter|schraeg>-<hit|quick|charged>. Film: 1. einzeln in Echtzeit, 2. einzeln viermal langsamer,
# 3. alle drei nebeneinander (Echtzeit, dann viermal langsamer).
set -euo pipefail
q=$1; ziel=$2; t="$q/teile"; rm -rf "$t"; mkdir -p "$t" "$ziel"
F="fontfile='C\:/Windows/Fonts/arial.ttf'"
name() { case $1 in heute) echo "heute im Spiel";; spalter) echo "Variante 1 – Spalter";; schraeg) echo "Variante 2 – Schräghieb";; esac; }
enc=(-c:v libx264 -crf 20 -preset slow -pix_fmt yuv420p -r 60 -an)
# teil <Fassung> <Szene> <von> <bis> <Dehnung> <Zusatz> <Datei>
teil() { ffmpeg -v error -y -framerate 60 -start_number "$3" -i "$q/$1-$2/frame-%04d.png" -frames:v $(( ($4 - $3 + 1) * $5 )) \
    -vf "setpts=$5*PTS,fps=60,drawtext=$F:text='$(name "$1")':x=(w-tw)/2:y=52:fontsize=38:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=12,drawtext=$F:text='$6':x=(w-tw)/2:y=108:fontsize=24:fontcolor=white:box=1:boxcolor=black@0.5:boxborderw=8" \
    "${enc[@]}" "$t/$7.mp4"; echo "file '$7.mp4'" >> "$t/liste.txt"; }
for a in heute spalter schraeg; do
    teil $a hit 0 69 1 "schnell, Gegner nah, Echtzeit" "1-$a-a"; echo "file '1-$a-a.mp4'" >> "$t/liste.txt"
    teil $a charged 85 160 1 "aufgeladen, Echtzeit" "1-$a-b"
done
for a in heute spalter schraeg; do
    teil $a hit 6 45 4 "schnell, Gegner nah, 4x langsamer" "2-$a-a"
    teil $a charged 108 146 4 "aufgeladen, 4x langsamer" "2-$a-b"
done
# gitter <Szene> <von> <bis> <Dehnung> <Text> <Datei>
gitter() {
    local ein=() f="" i=0
    for a in heute spalter schraeg; do ein+=(-framerate 60 -start_number "$2" -i "$q/$a-$1/frame-%04d.png")
        f+="[$i]setpts=$4*PTS,fps=60,scale=640:360,drawtext=$F:text='$(name $a)':x=(w-tw)/2:y=30:fontsize=22:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=7[v$i];"; i=$((i+1)); done
    ffmpeg -v error -y "${ein[@]}" -f lavfi -i "color=black:s=640x360:r=60" -filter_complex \
        "$f[3]drawtext=$F:text='$5':x=(w-tw)/2:y=(h-th)/2:fontsize=26:fontcolor=white[v3];[v0][v1][v2][v3]xstack=inputs=4:layout=0_0|640_0|0_360|640_360" \
        -frames:v $(( ($3 - $2 + 1) * $4 )) "${enc[@]}" "$t/$6.mp4"; echo "file '$6.mp4'" >> "$t/liste.txt"; }
gitter hit 0 69 1 "schnell, Echtzeit" 3-a; echo "file '3-a.mp4'" >> "$t/liste.txt"
gitter charged 85 160 1 "aufgeladen, Echtzeit" 3-b
gitter quick 15 70 1 "schnell in die Luft, Echtzeit" 3-c
gitter hit 6 45 4 "schnell, 4x langsamer" 3-d
ffmpeg -v error -y -f concat -safe 0 -i "$t/liste.txt" -c copy -movflags +faststart "$ziel/vergleich.mp4"
# Bildblatt: gleiche Bilder in allen Zeilen. Schwung beginnt bei Bild 7; 16 = Treffer, 16-22 = Treffer-Halt des Spiels.
blatt() { local s=$1 aus=$2; shift 2; local wahl="" n=0 r=()
    for b in "$@"; do wahl+="+eq(n\,$b)"; n=$((n+1)); done
    for a in heute spalter schraeg; do ffmpeg -v error -y -start_number 0 -i "$q/$a-$s/frame-%04d.png" -vf \
        "select='${wahl:1}',scale=480:270,drawtext=$F:text='$(name $a)':x=w*0.43:y=8:fontsize=17:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=5,tile=${n}x1:padding=2" -frames:v 1 "$t/z-$a.png"; r+=(-i "$t/z-$a.png"); done
    ffmpeg -v error -y "${r[@]}" -filter_complex "vstack=inputs=3" -frames:v 1 -q:v 3 "$aus"; }
blatt hit "$ziel/blatt-schnell.jpg" 9 11 13 14 15 16 25 33 36
blatt charged "$ziel/blatt-geladen.jpg" 108 113 115 117 118 119 128 136 139
rm -rf "$t"
ffprobe -v error -show_entries stream=codec_name,pix_fmt,width,height,duration -of csv=p=0 "$ziel/vergleich.mp4"; ls -la "$ziel"
