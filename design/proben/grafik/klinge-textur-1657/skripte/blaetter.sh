#!/usr/bin/env bash
# blaetter.sh <Arbeitsordner> <Ausgabeordner> : beschriftete Blaetter mit ffmpeg.
# Erwartet im Arbeitsordner bilder/{alt,heute,A,B}/{rest-blade-pistol,equipment-blade}*.png (Fotoszenen), film/*/loot-blade-turn (foto/),
# karte/{A,B}/SilverBlade.png, karte/{alt,heute}.png und bilder/{ans,mat,schat,best}.png (blatt_rendern.py).
set -e; T=$1 O=$2; I=$T/bilder; mkdir -p $O; N=flags=neighbor
txt() { echo "drawtext=fontfile='C\\:/Windows/Fonts/arial.ttf':text='$1':x=$2:y=$3:fontsize=${4:-30}:fontcolor=white:box=1:boxcolor=0x000000B0:boxborderw=6"; }
FF="ffmpeg -v error -y"
# 1 Ich-Sicht: fuenf Ausschnitte, gleiches Licht, vierfach
C="crop=170:270:185:205,scale=iw*4:ih*4:$N"; P="crop=170:270:495:205,scale=iw*4:ih*4:$N"; r=rest-blade-pistol.png
$FF -i $I/alt/$r -i $I/heute/$r -i $I/A/$r -i $I/B/$r -i $I/B/$r -filter_complex "[0]$C,$(txt 'alte Klinge' 14 14)[a];[1]$C,$(txt 'heute im Spiel' 14 14)[b];[2]$C,$(txt 'A  nach der alten Klinge' 14 14)[c];[3]$C,$(txt 'B  nach der Pistole' 14 14)[d];[4]$P,$(txt 'Pistole' 14 14)[e];[a][b][c][d][e]hstack=5" -frames:v 1 $O/1-vergleich-ich-sicht.png
# 2 Material gross
h=570; $FF -i $I/mat.png -vf "$(txt 'alte Klinge' 700 20),$(txt 'heute im Spiel' 700 $((h+20))),$(txt 'A' 700 $((2*h+20))),$(txt 'B' 700 $((3*h+20))),$(txt 'Pistole' 700 $((4*h+430)))" -frames:v 1 $O/2-vergleich-material.png
# 3 Je Fassung das ganze Bild
for f in A B; do $FF -i $I/$f/$r -vf "scale=1708:960:$N" -frames:v 1 $O/3-ich-sicht-$f.png; cp $I/$f/$r $O/3-ich-sicht-$f-854x480.png; done
# 4 Beute: ruhigster Augenblick des Schimmers (Bild 0) und zweite Seite (Bild 28)
q=""; e=""; k=0; for b in 0000 0028; do for f in alt heute A B; do q="$q -i $T/film/$f/loot-blade-turn/frame-$b.png"; [ $b = 0000 ] && t=$f || t=" "; e="$e[$k]crop=200:140:530:270,scale=iw*3:ih*3:$N,$(txt "$t" 10 10 26)[v$k];"; k=$((k+1)); done; done
$FF $q -filter_complex "${e}[v0][v1][v2][v3]hstack=4[x];[v4][v5][v6][v7]hstack=4[y];[x][y]vstack" -frames:v 1 $O/4-beute.png
# 5 Karte im Spiel und Kartenbild
s=equipment-blade-screen.png; K="crop=212:244:8:94,scale=iw*3:ih*3:$N"
$FF -i $I/heute/$s -i $I/A/$s -i $I/B/$s -filter_complex "[0]$K,$(txt 'heute' 24 660)[a];[1]$K,$(txt 'A' 24 660)[b];[2]$K,$(txt 'B' 24 660)[c];[a][b][c]hstack=3" -frames:v 1 $O/5-karte.png
cp $T/karte/A/SilverBlade.png $O/5-kartenbild-A.png; cp $T/karte/B/SilverBlade.png $O/5-kartenbild-B.png
# 6 Ansichten, 7 Schattierung, 8 Bestand
h=221; $FF -i $I/ans.png -vf "$(txt 'alt' 8 8 22),$(txt 'heute' 8 $((h+8)) 22),$(txt 'A' 8 $((2*h+8)) 22),$(txt 'B' 8 $((3*h+8)) 22)" -frames:v 1 $O/6-ansichten.png
h=360; $FF -i $I/schat.png -vf "$(txt 'A ohne Schattierung' 330 12 24),$(txt 'A' 330 $((h+12)) 24),$(txt 'B ohne Schattierung' 330 $((2*h+12)) 24),$(txt 'B' 330 $((3*h+12)) 24)" -frames:v 1 $O/7-schattierung.png
h=300; $FF -i $I/best.png -vf "$(txt 'A' 8 8 24),$(txt 'B' 8 $((h+8)) 24),$(txt 'Pistole' 8 $((2*h+8)) 24),$(txt 'Wurfmesser' 8 $((3*h+8)) 24)" -frames:v 1 $O/8-bestand.png
