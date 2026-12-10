#!/bin/sh
# Rendert die fehlenden Ansichten lib und hero der Variante n9e mit dem 9f-Jaeger (Szene wie 9e). Dauer ca. 30 Minuten.
D="$(cd "$(dirname "$0")" && pwd)"
JAEGER_GLB="$D/jaeger_9f.glb" sh "$D/../key-art-9/rendern.sh" n9e lib,hero 3840 40 "$D" > "$D/render-rest.log" 2>&1
echo gerendert >> "$D/render-rest.log"
