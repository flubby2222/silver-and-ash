#!/bin/sh
# Rendert Karten- und Grossbilder der Runde 3:  tools/rendern3.sh <Ordner> [Namen,komma]
B="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"; D=$1; N=$2
"$B" --background --python tools/models/kartenbild.py -- --out $D/bilder --modelle $D/modelle --tabelle $D/ansichten4.json --nur ${N:-HuntersBootsA,HuntersBootsB,ParryShieldA,ParryShieldB} 2>&1 | grep "^kartenbild"
G=$(echo ${N:-HuntersBootsA,HuntersBootsB,ParryShieldA,ParryShieldB} | sed 's/,/_s,/g')_s
"$B" --background --python tools/models/kartenbild.py -- --out $D/gross --modelle $D/modelle --tabelle $D/ansichten4.json --groesse 126x96 --faktor 1 --nur $G 2>&1 | grep "^kartenbild"
