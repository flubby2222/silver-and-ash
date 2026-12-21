#!/bin/bash
# Aufruf: lauf20.sh <name> <SHIFT_D>   (im Worktree-Wurzelordner ausfuehren)
set -e
R=design/proben/grafik/klinge-hand-977/runde20
cd $R; export TMP=$PWD/tmp TEMP=$PWD/tmp; mkdir -p m_$1 tmp
cat kopf19.py loesung19.py tail20.py > pn_$1.py
AUS=$PWD/m_$1 MODUS=neu BILD=$PWD/tmp S_CUT=0.002 SHIFT_D=$2 CAPDEL=${CAPDEL:-0} NUR=${NUR:-} ARMK=${ARMK:-0.5} "D:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python pn_$1.py 2>&1 | grep -E "R20|FERTIG|Error|Trace" || true
cd ../../../../..
cp $R/m_$1/blade_fist.glb $R/m_$1/blade_fist_hand.glb assets/models/
python tools/models/checksums.py >/dev/null
dotnet build src/SilverAndAsh.Game -v q 2>&1 | tail -2
O="C:/Users/flubb/AppData/Local/Temp/k20/c_$1"
rm -rf "$O"
dotnet run --no-build --project src/SilverAndAsh.Game -- --clip blade-quick --out "$O" 2>&1 | tail -2
ls "$O/blade-quick" | wc -l
