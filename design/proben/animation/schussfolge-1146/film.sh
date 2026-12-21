#!/bin/bash
# Baut einen Film je Waffe: alle Fälle nacheinander in Echtzeit (60 Bilder/s), dann dieselben in Zeitlupe (x0,4).
# Aufruf: film.sh <Rohordner mit Szenenordnern> <Waffe: gewehr|messer> <Ausgabe.mp4>
roh="$1"; w="$2"; aus="$3"
szenen="folge abbruch puffer letzter"
in=(); fc=""; i=0
for pass in real slow; do
  for s in $szenen; do
    d=$(ls -d "$roh"/*/sf-$w-$s 2>/dev/null | head -1)
    in+=(-framerate 60 -start_number 0 -i "$d/frame-%04d.png")
    lab="[$i:v]scale=1280:720,setsar=1"
    [ $pass = slow ] && lab="$lab,setpts=2.5*PTS"
    # 10 Bilder Standbild am Ende als Trennung
    lab="$lab,tpad=stop_mode=clone:stop_duration=0.4"
    fc="$fc$lab[v$i];"; i=$((i+1))
  done
done
cat=""; for ((k=0;k<i;k++)); do cat="$cat[v$k]"; done
ffmpeg -y -loglevel error "${in[@]}" -filter_complex "${fc}${cat}concat=n=$i:v=1:a=0,fps=60[o]" -map "[o]" -c:v libx264 -pix_fmt yuv420p -crf 20 "$aus"
