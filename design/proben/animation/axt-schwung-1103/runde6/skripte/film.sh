#!/usr/bin/env bash
# Baut Vergleichsfilm und Bildblatt der Runde 6: film.sh <Ordner aus drehen.sh> <Zielordner>
# Erwartet <spalter5-spaet|vorn-spaet>-<hit|kill|air|run> samt .log, für das Blatt dazu vorn-spaet-<down|up|jump|wall|switch|strong|gorm>.
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
PY="${PY:-/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe}"
q=$1; ziel=$2; t="$q/teile"; rm -rf "$t"; mkdir -p "$t" "$ziel"
F="fontfile='C\:/Windows/Fonts/arial.ttf'"
enc=(-c:v libx264 -crf 20 -preset slow -pix_fmt yuv420p -r 60 -an)
schild() { echo "drawtext=$F:text='$1':x=$5:y=$2:fontsize=$3:fontcolor=white:box=1:boxcolor=black@0.6:boxborderw=$4"; }
mal() { for _ in $(seq "$2"); do echo "file '$1.mp4'" >> "$t/liste.txt"; done; }
# Seitenansicht und Draufsicht je Szene, einmal gerechnet
for s in "hit 65" "kill 165" "air 65" "run 75"; do set -- $s
    for a in spalter5-spaet vorn-spaet; do "$PY" -X utf8 -I "$HIER/ansicht.py" "$q/$a-$1.log" 0 "$2" "$t/$a-$1.mkv"; done; done
# allein <Szene> <von> <bis> <Dehnung> <Text> <Datei> <Wiederholungen>
allein() { ffmpeg -v error -y -framerate 60 -start_number "$2" -i "$q/vorn-spaet-$1/frame-%04d.png" -frames:v $(( ($3 - $2 + 1) * $4 )) \
    -vf "setpts=$4*PTS,fps=60,$(schild "Runde 6" 52 38 12 "(w-tw)/2"),$(schild "$5" 108 24 8 "(w-tw)/2")" "${enc[@]}" "$t/$6.mp4"; mal "$6" "$7"; }
# paar <Szene> <von> <bis> <Dehnung> <Text> <Datei> <Wiederholungen>: links Runde 5, rechts Runde 6; oben das Spiel, unten Seite und Draufsicht
paar() { local ein=() f="" i=0 n; for a in spalter5-spaet vorn-spaet; do
        n="Runde $((5 + i / 2))"; ein+=(-framerate 60 -start_number "$2" -i "$q/$a-$1/frame-%04d.png" -i "$t/$a-$1.mkv")
        f+="[$i]setpts=$4*PTS,fps=60,scale=640:360,$(schild "$n" 30 22 7 "(w-tw)/2"),$(schild "$5" 62 15 5 "(w-tw)/2")[v$i];"
        f+="[$((i + 1))]trim=start_frame=$2:end_frame=$(($3 + 1)),setpts=$4*(PTS-STARTPTS),fps=60,$(schild "von der Seite, vorn ist rechts" 12 14 5 "(320-tw)/2"),$(schild "von oben, vorn ist oben" 12 14 5 "320+(320-tw)/2")[v$((i + 1))];"
        i=$((i + 2)); done
    ffmpeg -v error -y "${ein[@]}" -filter_complex "$f[v0][v2][v1][v3]xstack=inputs=4:layout=0_0|640_0|0_360|640_360" \
        -frames:v $(( ($3 - $2 + 1) * $4 )) "${enc[@]}" "$t/$6.mp4"; mal "$6" "$7"; }
allein hit 0 65 1 "schnell, Echtzeit" a1 2
allein kill 85 165 1 "aufgeladen, tödlich, Echtzeit" a2 2
allein air 0 60 1 "ins Leere, Echtzeit" a3 2
paar hit 0 65 1 "schnell, Echtzeit" b1 2
paar kill 85 165 1 "aufgeladen, tödlich, Echtzeit" b2 2
paar run 0 75 1 "im Laufen, Echtzeit" b3 2
paar air 0 60 1 "ins Leere, Echtzeit" b4 2
paar hit 6 47 4 "schnell, 4x langsamer" c1 1
paar kill 108 150 4 "aufgeladen, tödlich, 4x langsamer" c2 1
paar air 6 42 4 "ins Leere, 4x langsamer" c3 1
ffmpeg -v error -y -f concat -safe 0 -i "$t/liste.txt" -c copy -movflags +faststart "$ziel/vergleich.mp4"
# Bildblatt: oben gleiche Bilder je Runde (Schwung beginnt bei Bild 7, Treffer 16, Halt bis 22), darunter die Prüffälle.
r=()
zeile() { local o=$1 text=$2; shift 2; local w="" n=0 b; for b in "$@"; do w+="+eq(n\,$b)"; n=$((n+1)); done
    ffmpeg -v error -y -start_number 0 -i "$q/$o/frame-%04d.png" -vf "select='${w:1}',scale=426:240,tile=${n}x1:padding=2,drawtext=$F:text='$text':x=150:y=6:fontsize=20:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=6" -frames:v 1 "$t/z${#r[@]}.png"; r+=(-i "$t/z${#r[@]}.png"); }
sicht() { "$PY" -X utf8 -I "$HIER/ansicht.py" "$q/$1.log" 0 40 - "$t/s.png" 9,11,14,15,16,29,30,32
    ffmpeg -v error -y -i "$t/s.png" -vf "scale=3422:-2,drawtext=$F:text='$2':x=150:y=6:fontsize=20:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=6" -frames:v 1 "$t/z${#r[@]}.png"; r+=(-i "$t/z${#r[@]}.png"); }
zeile spalter5-spaet-hit "Runde 5, schnell" 9 11 14 15 16 29 30 32
sicht spalter5-spaet-hit "Runde 5, je Bild von der Seite und von oben"
zeile vorn-spaet-hit "Runde 6, schnell" 9 11 14 15 16 29 30 32
sicht vorn-spaet-hit "Runde 6, je Bild von der Seite und von oben"
zeile vorn-spaet-kill "Runde 6, aufgeladen, Gegner stirbt" 100 113 117 118 119 130 133 145
zeile vorn-spaet-air "Runde 6, ins Leere" 11 14 15 16 18 20 23 28
zeile vorn-spaet-run "Runde 6, im Laufen" 18 23 26 27 28 38 42 46
zeile vorn-spaet-jump "Runde 6, im Sprung" 16 19 23 24 28 32 34 40
zeile vorn-spaet-up "Runde 6, Blick nach oben" 8 11 14 15 18 22 24 28
zeile vorn-spaet-down "Runde 6, Blick nach unten" 8 11 14 15 16 27 30 34
zeile vorn-spaet-wall "Runde 6, dicht vor der Wand" 42 45 48 49 52 56 58 62
zeile vorn-spaet-switch "Runde 6, Waffenwechsel im Schlag" 11 15 17 18 19 20 24 30
zeile vorn-spaet-strong "Runde 6, starker Ghul" 8 11 14 15 16 27 30 34
zeile vorn-spaet-gorm "Runde 6, Gorm" 8 11 14 15 16 27 30 34
ffmpeg -v error -y "${r[@]}" -filter_complex "vstack=inputs=$((${#r[@]} / 2))" -frames:v 1 -q:v 4 "$ziel/blatt.jpg"
rm -rf "$t"
ffprobe -v error -show_entries stream=codec_name,pix_fmt,width,height,duration -of csv=p=0 "$ziel/vergleich.mp4"; ls -la "$ziel"
