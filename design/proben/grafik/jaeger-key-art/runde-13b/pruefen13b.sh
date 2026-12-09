#!/bin/bash
# Baut beide Fassungen (mit/ohne Hut) und prueft: Haar frei von Kragen/Rumpf/Mantel/Hut, Hut frei von Haar/Kopf, Muendung-Krempe.
# Aufruf: bash pruefen13b.sh
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."; M="$HERE/jaeger13b_erhoben.glb"
"$BL" --background --python jaeger13b.py 2>&1 | grep -E "TEIL (hair|hat)|DREIECKE|Error|Traceback" -A2
JAEGER_HUT=aus JAEGER_AUS="$HERE/jaeger13b_ohne_hut_erhoben.glb" "$BL" --background --python jaeger13b.py 2>&1 | grep -E "DREIECKE|Error|Traceback" -A2
echo "== Haar gegen Kragen, Rumpf, Mantel, Jabot, Hut"
"$BL" --background --python "$ROOT/tools/models/durchdringung_pruefen.py" -- "$M" hair "collar,body,coat,jabot,hat" 2>&1 | grep -E "DURCH|ERGEB|Error"
echo "== Hut gegen Haar und Kopf"
"$BL" --background --python "$ROOT/tools/models/durchdringung_pruefen.py" -- "$M" hat "hair,head" 2>&1 | grep -E "DURCH|ERGEB|Error"
echo "== Muendung - Krempe"
"$BL" --background --python "$ROOT/tools/models/abstand_pruefen.py" -- "$M" "pistol,barrel,stock" hat_brim 2>&1 | grep -E "ABSTAND|elev  0.0" | awk '/ABSTAND/{print} /ANSICHT/{if(min==""||$7<min){min=$7;l=$0}} END{print "kleinste waagerechte", l}'
