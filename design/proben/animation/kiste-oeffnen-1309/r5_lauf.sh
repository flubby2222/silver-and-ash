#!/bin/bash
# Runde 5: Prüfung und Bilder. Aufruf: bash r5_lauf.sh <Ordner für Ausgaben>
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; H="$(cd "$(dirname "$0")" && pwd -W)"; SW="$1"
mkdir -p "$SW"
job(){ # stufe neu ansicht
  "$BL" -b --python $H/r5_kiste_film.py -- --stufe $1 --neu $2 --ansicht $3 --aus x --pruefen > "$SW/pr_$1_$3.txt" 2>&1; }
job 1 0 front & job 2 0 front & job 3 0 front & job 4 0 front & job 5 1 front & wait
job 1 0 schraeg & job 5 1 schraeg & job 1 0 seite & job 5 1 seite & wait
render(){ "$BL" -b --python $H/r5_kiste_film.py -- --stufe $1 --neu $2 --ansicht $3 --aus "$SW/$4" --b 480 --h 360 > "$SW/r_$4.txt" 2>&1; }
render 5 1 front v_front & render 5 1 schraeg v_schraeg & render 5 1 seite v_seite & render 1 0 front c_front & render 1 0 schraeg c_schraeg & wait
render 1 0 seite c_seite & render 3 0 front e_front & render 4 0 front l_front & wait
echo ALLES_FERTIG > "$SW/ENDE"
