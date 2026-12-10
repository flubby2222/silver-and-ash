#!/bin/sh
# Baut aus den Rendern von a/s3 die Varianten b (ganzes Bild gerastert) und c (nur Jaeger + Vordergrund) und schneidet alle Formate.
# Block = Breite/960 Pixel (4 bei 3840, 2 bei der Bibliotheksansicht mit 1920), Horizont-Anteile je Ansicht fest.
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd)"
R="$D/../../../../tools/steam/raster.py"
for v in b c; do
  mkdir -p "$D/$v/s3"
  cp "$D"/a/s3/maske-*.png "$D"/a/s3/szene-*.json "$D/$v/s3/"
done
for p in breit:4:0.55 lib:2:0.55 hero:4:0.60 kapsel:4:0.58; do
  A="${p%%:*}"; r="${p#*:}"; B="${r%%:*}"; H="${r#*:}"
  S="$D/a/s3"
  "$BL" -b --python "$R" -- "$S/key-art-$A.png" "$D/b/s3/key-art-$A.png" "$B" 2>&1 | grep -E "Error|Traceback"
  "$BL" -b --python "$R" -- "$S/key-art-$A.png" "$D/c/s3/key-art-$A.png" "$B" --jaeger "$S/maske-$A.png" --unter "$H" --ohne "$S/maske-$A.png" 2>&1 | grep -E "Error|Traceback"
done
for v in a b c; do sh "$D/schneiden.sh" s3 "$D/$v/s3"; done
