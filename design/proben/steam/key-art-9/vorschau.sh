#!/bin/sh
# Vorschau beider Varianten: vorschau.sh [breite] [samples] [ansichten]  -> vor/n9a, vor/n9b (ohne Zuschnitt)
D="$(cd "$(dirname "$0")" && pwd)"
B="${1:-1280}"; N="${2:-12}"; A="${3:-breit,lib,hero,kapsel}"
for V in n9a n9b; do
  sh "$D/rendern.sh" "$V" "$A" "$B" "$N" "$D/vor/$V"
done
echo vorschau-fertig
