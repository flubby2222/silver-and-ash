#!/bin/bash
# Baut beide Haarvarianten und prueft: Haar durch Kragen/Rumpf/Mantel (durchdringung_pruefen.py), Muendung-Krempe (abstand_pruefen.py).
# Aufruf: bash pruefen13.sh <tmp-ordner>
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."; T="$1"; mkdir -p "$T"
"$BL" --background --python jaeger13.py 2>&1 | grep -E "TEIL (hair|hand|hat)|DREIECKE|Error|Traceback"
JAEGER_HAAR=zopf JAEGER_AUS="$T/jaeger13_zopf.glb" "$BL" --background --python jaeger13.py 2>&1 | grep -E "TEIL hair|DREIECKE|Error|Traceback"
for m in "$HERE/jaeger13_erhoben.glb" "$T/jaeger13_zopf.glb"; do
  echo "== $m"
  "$BL" --background --python "$ROOT/tools/models/durchdringung_pruefen.py" -- "$m" hair "collar,body,coat,jabot,hat" 2>&1 | grep -E "DURCH|ERGEB|Error"
  "$BL" --background --python "$ROOT/tools/models/abstand_pruefen.py" -- "$m" "pistol,barrel,stock" hat_brim 2>&1 | grep -E "ABSTAND|elev  0.0" | awk '/ABSTAND/{print} /ANSICHT/{if(min==""||$7<min){min=$7;l=$0}} END{print "kleinste waagerechte", l}'
done
