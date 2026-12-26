#!/usr/bin/env bash
# Prueffaelle einer Fassung als Blatt: pruefblatt.sh <Ordner aus drehen.sh> <Fassung> <Ziel.png> (je Zeile eine Szene, 8 Bilder)
set -euo pipefail
q=$1; a=$2; z=$3; F="fontfile='C\:/Windows/Fonts/arial.ttf'"; t="$q/teile-$a"; rm -rf "$t"; mkdir -p "$t"; r=(); k=0
zeile() { local o=$1 text=$2; shift 2; local w="" i; for i in "$@"; do w+="+eq(n\,$i)"; done
    ffmpeg -v error -y -start_number 0 -i "$q/$a-$o/frame-%04d.png" -vf "select='${w:1}',scale=426:240,tile=$#x1:padding=2,drawtext=$F:text='$text':x=150:y=6:fontsize=18:fontcolor=white:box=1:boxcolor=black@0.7:boxborderw=5" -frames:v 1 "$t/$k.png"; r+=(-i "$t/$k.png"); k=$((k+1)); }
zeile stab-air "schneller Stich ins Leere" 19 22 24 26 28 31 35 40
zeile stab-air "Aufladen" 74 80 88 96 106 116 130 154
zeile stab-air "aufgeladener Stich ins Leere" 156 158 160 162 164 167 172 178
zeile stab-hit "zwei schnelle Stiche, starker Ghul 2 m" 6 11 14 20 28 48 54 62
zeile stab-hit "aufgeladen auf denselben Ghul" 90 110 154 159 162 165 172 185
zeile stab-half "halb geladen" 14 24 36 42 46 49 54 60
zeile stab-run "im Laufen" 12 40 70 88 95 99 104 115
zeile stab-jump "im Sprung" 30 52 58 66 80 90 93 100
zeile stab-up "Blick nach oben" 10 40 78 84 88 91 96 104
zeile stab-down "Blick nach unten" 10 40 78 84 88 91 96 104
zeile stab-wall "dicht vor der Wand" 40 80 110 142 148 152 156 166
zeile stab-turn "beim Drehen" 20 50 80 90 96 99 104 115
zeile stab-switch "Waffenwechsel beim Aufladen" 30 58 62 66 78 82 86 100
ffmpeg -v error -y "${r[@]}" -filter_complex "vstack=inputs=$k" -frames:v 1 -q:v 4 "$z"; rm -rf "$t"
