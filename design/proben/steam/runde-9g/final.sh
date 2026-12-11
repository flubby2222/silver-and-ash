#!/bin/sh
# Runde 9g: Baum und Jaeger tauschen die Plaetze (Variante n9g in key-art-9/szene.py), Szene sonst wie 9f (Jaeger-Modell Runde 26, mit Guertel).
# Teil 1 (Probe): kopf (Header, zugleich hero) und breit (Main). Teil 2: kapsel und lib. Dauer ca. 13 Minuten je Ansicht bei 3840 px, 40 Samples.
# Aufruf: sh final.sh 1   |   sh final.sh 2
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
if [ "$1" = "1" ]; then A=kopf,breit; else A=kapsel,lib; fi
JAEGER_GLB="$D/../runde-9f/jaeger_9f.glb" sh "$S/rendern.sh" n9g "$A" 3840 40 "$D" > "$D/render-$1.log" 2>&1
echo gerendert >> "$D/render-$1.log"
