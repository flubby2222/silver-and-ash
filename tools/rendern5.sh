#!/bin/sh
# Rendert Karten- und Grossbilder (Runde 5):  tools/rendern5.sh <Ordner> [Namen,komma]; Blender-Pfad fest, fuer alle acht Gegenstaende siehe tools/models/gegenstaende_bauen.sh
B="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"; D=$1; N=$2
"$B" --background --python tools/models/kartenbild.py -- --out $D/bilder --modelle $D/modelle --tabelle $D/ansichten5.json --nur ${N:-HuntersBootsB1,HuntersBootsB2} 2>&1 | grep "^kartenbild"
G=$(echo ${N:-HuntersBootsB1,HuntersBootsB2} | sed 's/,/_s,/g')_s
"$B" --background --python tools/models/kartenbild.py -- --out $D/gross --modelle $D/modelle --tabelle $D/ansichten5.json --groesse 126x96 --faktor 1 --nur $G 2>&1 | grep "^kartenbild"
