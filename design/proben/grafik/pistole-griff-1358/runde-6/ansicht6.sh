#!/bin/bash
# Aufruf: ansicht5.sh <D5-Ordner> <Ausgabe.png>   (Hand in sechs Ansichten und Ich-Sicht-Vorschau)
cd "$(dirname "$0")/.."
A4_ORDNER="$1" A4_AUS="$2" A4_ZEIT="Pistole #1358 Runde 5" "/d/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python ansichten4.py 2>&1 | grep -E "Trace|Error|Bild"
