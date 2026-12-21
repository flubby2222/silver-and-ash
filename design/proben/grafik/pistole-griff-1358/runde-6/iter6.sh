#!/bin/bash
# Aufruf: iter5.sh <name> <GRIP x,y,z> <SCHULTER x,y,z>
# Baut Hand und Pistole neu, kopiert die glbs NUR lokal nach assets/models (nie committen), setzt PistolGrip und PistolGripShoulder
# in WeaponPose.cs, baut das Spiel und fotografiert Ruhe, Schuss, Mitte des Nachladens in <Scratchpad>/<name>.
set -e
cd /d/Game/.claude/worktrees/agent-a6f80de9dcbb28d5f
N=$1; GR=$2; SH=$3
SP="C:/Users/flubb/AppData/Local/Temp/claude/8a186033b8f54103/e74fc0eb-927f-4bb0-a86e-2f0ca92aa8fb/scratchpad"
R=design/proben/grafik/pistole-griff-1358
GRIP=$GR SCHULTER=$SH "/d/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python $R/hand_runde6.py 2>&1 | grep -E "^H4|Traceback|Error" | grep -E "Handgelenk|unter 0|Dreiecke|Trace|Error"
cp $R/runde-6/D6/pistol.glb $R/runde-6/D6/pistol_hand.glb assets/models/
python tools/models/checksums.py >/dev/null
f() { python -c "import sys;print(', '.join(x+'f' for x in sys.argv[1].split(',')))" "$1"; }
gx=$(echo $GR | cut -d, -f1); gy=$(echo $GR | cut -d, -f2); gz=$(echo $GR | cut -d, -f3)
sx=$(echo $SH | cut -d, -f1); sy=$(echo $SH | cut -d, -f2); sz=$(echo $SH | cut -d, -f3)
sed -i "s/PistolGrip { get; } = new([^)]*)/PistolGrip { get; } = new(${gx}f, ${gy}f, ${gz}f)/;s/PistolGripShoulder { get; } = new([^)]*)/PistolGripShoulder { get; } = new(${sx}f, ${sy}f, ${sz}f)/" src/SilverAndAsh.Core/Presentation/WeaponPose.cs
grep -nE "PistolGrip(Shoulder)? \{" src/SilverAndAsh.Core/Presentation/WeaponPose.cs
dotnet build src/SilverAndAsh.Game -c Debug 2>&1 | grep -E " error |Fehler" | head -3
mkdir -p $SP/$N
for s in rest-blade-pistol pistol-recoil hud-reload-mid; do timeout 120 dotnet run --project src/SilverAndAsh.Game --no-build -- --photo $s --out "$SP/$N/$s" >/dev/null 2>&1; done
ls $SP/$N/*/*.png | grep -v screen
