#!/bin/bash
# Aufruf: skizze.sh <figur> <variante> <ticks> <ansicht> <zwischen>  -> zwischen/blatt_<figur>_<var>_<ansicht>.png (Ticks nebeneinander, max 8)
B="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"
H="$(cd "$(dirname "$0")" && pwd)"
Z="$5"; mkdir -p "$Z"
"$B" -b --python "$H/tod.py" -- --figur $1 --variante $2 --entwurf "${ENT:-entwuerfe}" --modus skizze --ticks $3 --ansichten $4 --aus "$Z" --samples 4 > "$Z/log_skizze.txt" 2>&1
IN=""; N=0
for t in ${3//,/ }; do IN="$IN -i $Z/$1_$2_$4/t$(printf %04d $t).png"; N=$((N+1)); done
ffmpeg -hide_banner -loglevel error -y $IN -filter_complex "hstack=inputs=$N,scale=iw/2:-1" -frames:v 1 "$Z/blatt_$1_$2_$4.png"
echo "$Z/blatt_$1_$2_$4.png"
