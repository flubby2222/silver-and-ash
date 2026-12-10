#!/bin/sh
# Runde 9h: Szene 9g ohne Asche und Funken (Variante n9h), nur Header- und Main-Ansicht. Dauer ca. 13 Minuten je Ansicht bei 3840 px, 40 Samples.
# Aufruf: sh hintergrund.sh [ansichten]   (Standard kopf,breit)
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
A="${1:-kopf,breit}"
JAEGER_GLB="$D/../runde-9f/jaeger_9f.glb" sh "$S/rendern.sh" n9h "$A" 3840 40 "$D" > "$D/render.log" 2>&1
echo gerendert >> "$D/render.log"
