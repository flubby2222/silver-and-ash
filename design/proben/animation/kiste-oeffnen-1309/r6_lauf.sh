#!/bin/bash
# Runde 6: dieselben Clips wie Runde 5 (r5_kiste_film.py unveraendert), nur mit dem geltenden Kistenmodell (b, rohes Holz).
# Aufruf: bash r6_lauf.sh <Ordner fuer Zwischenbilder (eigener Unterordner, wird danach geloescht)>
# Schritte: Pruefung je Tick (Stufe 1, 3, 5), Bilder (Stufe 1 Common, 3 Epic, 5 Vampiric schwarz, je front/schraeg/seite),
# danach r6_clips.sh. Hoechstens 5 Blender-Prozesse gleichzeitig.
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; H="$(cd "$(dirname "$0")" && pwd -W)"; SW="$1"
KISTE="$H/modelle_r5/kiste_h2_platte_holz.glb"   # aus origin/chore/kistenmodell-probe-1307, modelle_r5
mkdir -p "$SW"
export BL H SW KISTE
pruef(){ "$BL" -b --python $H/r5_kiste_film.py -- --stufe $1 --neu $2 --ansicht front --kiste "$KISTE" --aus x --pruefen > "$SW/pr_$1.txt" 2>&1; }
render(){ "$BL" -b --python $H/r5_kiste_film.py -- --stufe $1 --neu $2 --ansicht $3 --kiste "$KISTE" --aus "$SW/$4" --b 480 --h 360 > "$SW/r_$4.txt" 2>&1; }
export -f pruef render
printf '%s\n' "pruef 1 0" "pruef 3 0" "pruef 5 1" \
  "render 5 1 front v_front" "render 5 1 schraeg v_schraeg" "render 5 1 seite v_seite" \
  "render 1 0 front c_front" "render 1 0 schraeg c_schraeg" "render 1 0 seite c_seite" \
  "render 3 0 front e_front" "render 3 0 schraeg e_schraeg" "render 3 0 seite e_seite" \
  | xargs -P 5 -I{} bash -c "{}"
echo ALLES_FERTIG > "$SW/ENDE"
