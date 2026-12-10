#!/bin/sh
# Runde 9f: Szene, Licht, Komposition und Schnitt genau wie 9e (Variante n9e); getauscht wird nur das Jaeger-Modell
# gegen die Key-Art-Fassung mit Guertel aus PR #1066 (Runde 26, jaeger_final_guertel_mit_hut_keyart.glb, aus main geholt:
#   git show main:design/proben/grafik/jaeger-key-art/runde-26/jaeger_final_guertel_mit_hut_keyart.glb > jaeger_9f.glb).
# Ansichten: breit (Hauptbild), kapsel (Kapsel klein), kopf (Header). Formate: main, header, kapsel_klein. Dauer ca. 40 Minuten.
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
JAEGER_GLB="$D/jaeger_9f.glb" sh "$S/rendern.sh" n9e breit,kapsel,kopf 3840 40 "$D" > "$D/render.log" 2>&1
echo gerendert >> "$D/render.log"
sh "$S/schneiden.sh" n9e "$D" > "$D/schnitt.log" 2>&1
echo geschnitten >> "$D/render.log"
