#!/bin/sh
# Raumvorlage mit fester Ausstattung im Spiellicht fotografieren, ohne das Spiel zu aendern (nur Debug-Build, verborgen).
# raumprobe.sh <Raumdatei> <Plan oder -> <Kameras> <leerer Zielordner> [Breite x Hoehe]
#   Raumdatei  .../boss/great-hall.txt: der Ordnername ist die Raumart; ersetzt die gleichnamige Vorlage des Spiels
#   Plan       Zeilen in Zellen der Vorlage: look, tile, niche, pillar, column, model und prop (jede .glb), hole, light, moss, earth, soot, water (Beschreibung in StartupHook.cs); "-" = wie im Spiel heute
#   Kameras    Zeilen: Name x z  BlickX BlickY BlickZ [nogorm] [gorm=x,z] [world]  in Metern ab der Ecke der Vorlage
# Danach: python tools/raumprobe/zaehlen.py <Zielordner>/zahlen.txt  (Dreiecke des Raums)
set -e
HIER="$(cd "$(dirname "$0")" && pwd)"; WURZEL="$(cd "$HIER/../.." && pwd)"
SPIEL="${SPIEL:-$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0}"
mkdir -p "$WURZEL/tmp/t"; TEMP="$(cygpath -w "$WURZEL/tmp/t")"; TMP="$TEMP"; TMPDIR="$WURZEL/tmp/t"; export TEMP TMP TMPDIR
DLL="$WURZEL/tmp/raumprobe/RaumProbe.dll"
if [ ! -f "$DLL" ] || [ "$HIER/StartupHook.cs" -nt "$DLL" ] || [ "$SPIEL/SilverAndAsh.Core.dll" -nt "$DLL" ]; then
  UseSharedCompilation=false nice -n 10 dotnet build "$HIER/RaumProbe.csproj" -c Debug -m:2 -nodeReuse:false -v q -clp:ErrorsOnly \
    -p:CoreDll="$(cygpath -wa "$SPIEL/SilverAndAsh.Core.dll")" -p:BaseIntermediateOutputPath="$(cygpath -ma "$WURZEL/tmp/raumprobe-obj")/" -o "$WURZEL/tmp/raumprobe"
fi
mkdir -p "$4"
RAUM="$(cygpath -wa "$1")"; RAUM_KAMERAS="$(cygpath -wa "$3")"; RAUM_ZAHLEN="$(cygpath -wa "$WURZEL/tmp/t/zahlen.txt")"
if [ "$2" = - ]; then RAUM_PLAN=; else RAUM_PLAN="$(cygpath -wa "$2")"; fi
export RAUM RAUM_PLAN RAUM_KAMERAS RAUM_ZAHLEN DOTNET_STARTUP_HOOKS="$(cygpath -wa "$DLL")"
if [ -n "$BENCH" ]; then                        # BENCH=<Kameraname>: nur die Bildzeit dieser Kamera messen (grob, der Rechner muss frei sein)
  timeout 300 "$SPIEL/SilverAndAsh.Game.exe" --bench "$BENCH" --hidden --window "${5:-854x480}" 2>/dev/null </dev/null | grep -v "^INFO" | tail -6; exit 0
fi
timeout 600 "$SPIEL/SilverAndAsh.Game.exe" --photo all --hidden --window "${5:-854x480}" --out "$(cygpath -wa "$4")" > "$WURZEL/tmp/t/raumprobe.log" 2>&1 </dev/null \
  || { grep -v "^INFO" "$WURZEL/tmp/t/raumprobe.log" | grep -v "^   at" | tail -8; exit 1; }
mv "$WURZEL/tmp/t/zahlen.txt" "$4/zahlen.txt"; ls "$4"
