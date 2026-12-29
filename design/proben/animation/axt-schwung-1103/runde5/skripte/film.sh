#!/usr/bin/env bash
# Baut Vergleichsfilm und Bildblatt: film.sh <Ordner aus drehen.sh> <Zielordner>
# Erwartet <heute|spalter|spalter5-spaet>-<hit|kill|run|down>, spalter5-<hit|kill> und für das Blatt spalter5-spaet-<jump|up|wall|switch|strong|gorm|air>.
set -euo pipefail
q=$1; ziel=$2; t="$q/teile"; rm -rf "$t"; mkdir -p "$t" "$ziel"
F="fontfile='C\:/Windows/Fonts/arial.ttf'"
name() { case $1 in heute) echo "heutiger Schwung";; spalter) echo "Runde 4";; spalter5-spaet) echo "Runde 5";; esac; }
enc=(-c:v libx264 -crf 20 -preset slow -pix_fmt yuv420p -r 60 -an)
schild() { echo "drawtext=$F:text='$1':x=(w-tw)/2:y=$2:fontsize=$3:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=$4"; }
mal() { for _ in $(seq "$2"); do echo "file '$1.mp4'" >> "$t/liste.txt"; done; }
# allein <Szene> <von> <bis> <Dehnung> <Text> <Datei> <Wiederholungen>
allein() { ffmpeg -v error -y -framerate 60 -start_number "$2" -i "$q/spalter5-spaet-$1/frame-%04d.png" -frames:v $(( ($3 - $2 + 1) * $4 )) \
    -vf "setpts=$4*PTS,fps=60,$(schild "Runde 5" 52 38 12),$(schild "$5" 108 24 8)" "${enc[@]}" "$t/$6.mp4"; mal "$6" "$7"; }
# drei <Szene> <von> <bis> <Dehnung> <Text> <Datei> <Wiederholungen>: heute, Runde 4, Runde 5
drei() { local ein=() f="" i=0
    for a in heute spalter spalter5-spaet; do ein+=(-framerate 60 -start_number "$2" -i "$q/$a-$1/frame-%04d.png")
        f+="[$i]setpts=$4*PTS,fps=60,scale=640:360,$(schild "$(name $a)" 30 22 7)[v$i];"; i=$((i+1)); done
    ffmpeg -v error -y "${ein[@]}" -f lavfi -i "color=black:s=640x360:r=60" -filter_complex \
        "$f[3]$(schild "$5" "(h-th)/2" 26 0)[v3];[v0][v1][v2][v3]xstack=inputs=4:layout=0_0|640_0|0_360|640_360" \
        -frames:v $(( ($3 - $2 + 1) * $4 )) "${enc[@]}" "$t/$6.mp4"; mal "$6" "$7"; }
# licht <Szene> <von> <bis> <Dehnung> <Text> <Datei> <Wiederholungen>: Aufleuchten wie heute und erst beim Auftreffen
licht() { local o=$2 n=$(( ($3 - $2 + 1) * $4 ))
    ffmpeg -v error -y -framerate 60 -start_number "$o" -i "$q/spalter5-$1/frame-%04d.png" -framerate 60 -start_number "$o" -i "$q/spalter5-spaet-$1/frame-%04d.png" -filter_complex \
        "[0]setpts=$4*PTS,fps=60,scale=640:360,$(schild "Aufleuchten bei Schwungbeginn (heute)" 30 20 7)[a];[1]setpts=$4*PTS,fps=60,scale=640:360,$(schild "Aufleuchten beim Auftreffen" 30 20 7)[b];[a][b]hstack,pad=1280:720:0:180,$(schild "$5" 620 26 0)" \
        -frames:v $n "${enc[@]}" "$t/$6.mp4"; mal "$6" "$7"; }
allein hit 0 65 1 "schnell, Echtzeit" a1 2
allein kill 85 165 1 "aufgeladen, tödlich, Echtzeit" a2 1
allein hit 6 47 4 "schnell, 4x langsamer" a3 1
allein kill 108 150 4 "aufgeladen, tödlich, 4x langsamer" a4 1
drei hit 0 65 1 "schnell, Echtzeit" b1 2
drei kill 85 165 1 "aufgeladen, tödlich, Echtzeit" b2 2
drei run 0 75 1 "im Laufen, Echtzeit" b3 2
drei down 0 65 1 "Blick nach unten, Echtzeit" b4 2
drei hit 6 47 4 "schnell, 4x langsamer" c1 1
drei kill 108 150 4 "aufgeladen, tödlich, 4x langsamer" c2 1
drei run 16 60 4 "im Laufen, 4x langsamer" c3 1
drei down 6 47 4 "Blick nach unten, 4x langsamer" c4 1
licht hit 0 65 1 "schnell, Echtzeit" d1 2
licht kill 85 165 1 "aufgeladen, tödlich, Echtzeit" d2 2
licht hit 6 47 4 "schnell, 4x langsamer" d3 1
licht kill 108 150 4 "aufgeladen, tödlich, 4x langsamer" d4 1
ffmpeg -v error -y -f concat -safe 0 -i "$t/liste.txt" -c copy -movflags +faststart "$ziel/vergleich.mp4"
# Bildblatt. Oben gleiche Bilder je Fassung (Schwung beginnt bei Bild 7, Treffer 16, Halt bis 22), unten die Prüffälle der Runde 5.
r=()
zeile() { local o=$1 text=$2; shift 2; local w="" n=0 b; for b in "$@"; do w+="+eq(n\,$b)"; n=$((n+1)); done
    ffmpeg -v error -y -start_number 0 -i "$q/$o/frame-%04d.png" -vf "select='${w:1}',scale=426:240,tile=${n}x1:padding=2,drawtext=$F:text='$text':x=150:y=6:fontsize=20:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=6" -frames:v 1 "$t/z${#r[@]}.png"; r+=(-i "$t/z${#r[@]}.png"); }
zeile heute-hit "heute, schnell" 9 11 14 15 16 27 30 32
zeile spalter-hit "Runde 4, schnell" 9 11 14 15 16 27 30 32
zeile spalter5-spaet-hit "Runde 5, schnell" 9 11 14 15 16 27 30 32
zeile spalter5-spaet-kill "Runde 5, aufgeladen, Gegner stirbt" 100 113 117 118 119 130 133 145
zeile spalter5-spaet-run "Runde 5, im Laufen" 18 23 26 27 28 38 42 46
zeile spalter5-spaet-jump "Runde 5, im Sprung" 16 19 23 24 28 32 34 40
zeile spalter5-spaet-up "Runde 5, Blick nach oben" 8 11 14 15 18 22 24 28
zeile spalter5-spaet-down "Runde 5, Blick nach unten" 8 11 14 15 16 27 30 34
zeile spalter5-spaet-wall "Runde 5, dicht vor der Wand" 42 45 48 49 52 56 58 62
zeile spalter5-spaet-switch "Runde 5, Waffenwechsel im Schlag" 11 15 17 18 19 20 24 30
zeile spalter5-spaet-strong "Runde 5, starker Ghul" 8 11 14 15 16 27 30 34
zeile spalter5-spaet-gorm "Runde 5, Gorm" 8 11 14 15 16 27 30 34
ffmpeg -v error -y "${r[@]}" -filter_complex "vstack=inputs=$((${#r[@]} / 2))" -frames:v 1 -q:v 4 "$ziel/blatt.jpg"
rm -rf "$t"
ffprobe -v error -show_entries stream=codec_name,pix_fmt,width,height,duration -of csv=p=0 "$ziel/vergleich.mp4"; ls -la "$ziel"
