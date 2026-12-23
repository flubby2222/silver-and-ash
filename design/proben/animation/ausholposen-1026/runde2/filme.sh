#!/bin/sh
# Baut die Filme aus Spielersicht: Echtzeit (60 Bilder = 60 Ticks) und Zeitlupe (Viertel). Aus dem Repo-Ordner starten:
#   sh filme.sh <lauf.json> <ordner mit ghoul*.glb> <ordner fuer Einzelbilder> <ergebnis-ordner> <auftrag> [<auftrag> ...]
# Auftraege: ghul_spieler ghul_seite fledermaus. Braucht Blender-Python (PY) und ffmpeg. Die Einzelbilder werden
# geloescht, sobald die beiden mp4 stehen.
set -e
PY="${PY:-/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe}"
hier=$(dirname "$0")
lauf=$1; modelle=$2; bilder=$3; ziel=$4; shift 4
mkdir -p "$ziel"
for auftrag in "$@"; do
    "$PY" "$hier/film.py" "$auftrag" "$lauf" "$modelle" "$bilder/$auftrag"
    ffmpeg -v error -y -framerate 60 -i "$bilder/$auftrag/%04d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$ziel/$auftrag.mp4"
    ffmpeg -v error -y -framerate 15 -i "$bilder/$auftrag/%04d.png" -r 60 -c:v libx264 -pix_fmt yuv420p -crf 20 "$ziel/${auftrag}_zeitlupe.mp4"
    rm "$bilder/$auftrag"/*.png
    rmdir "$bilder/$auftrag"
done
