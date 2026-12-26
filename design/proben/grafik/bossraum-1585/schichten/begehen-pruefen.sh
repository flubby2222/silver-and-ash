#!/bin/sh
# Prueft die begehbare Halle ohne Fenster und Ton: begehen-pruefen.sh <Eingabe-Skript> <leerer Zielordner>  (vorher bauen.sh)
# Ergebnis im Zielordner: lauf.txt (Gang ueber jede Zelle), bild-*.png aus der echten Spielschleife, weg.txt, bildzeit.txt
set -e
HIER="$(cd "$(dirname "$0")" && pwd)"; PROBE="$(cd "$HIER/.." && pwd)"; WURZEL="$(cd "$HIER/../../../../.." && pwd)"
mkdir -p "$2" "$WURZEL/tmp/t"; TEMP="$(cygpath -w "$WURZEL/tmp/t")"; TMP="$TEMP"; TMPDIR="$WURZEL/tmp/t"
RAUM_VERBORGEN="$(cygpath -wa "$2")"; RAUM_LAUF="$RAUM_VERBORGEN\\lauf.txt"; RAUM_DATEN="$RAUM_VERBORGEN\\daten"; RAUM_BEGEHEN=1
RAUM="$(cygpath -wa "$PROBE/a3/boss/great-hall.txt")"; RAUM_PLAN="$(cygpath -wa "$PROBE/a3/plan.txt")"; RAUM_KAMERAS="$(cygpath -wa "$PROBE/kameras-3.txt")"
DOTNET_STARTUP_HOOKS="$(cygpath -wa "$WURZEL/tmp/bau/hook/RaumProbe.dll")"
export TEMP TMP TMPDIR RAUM RAUM_PLAN RAUM_KAMERAS RAUM_VERBORGEN RAUM_LAUF RAUM_DATEN RAUM_BEGEHEN DOTNET_STARTUP_HOOKS
timeout 280 "$WURZEL/tmp/bau/src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe" --window 1280x720 --input-script "$(cygpath -wa "$1")" > "$2/ausgabe.txt" 2>&1 </dev/null \
  || { echo "Fehler $?"; grep -v "^INFO" "$2/ausgabe.txt" | tail -12; exit 1; }
cat "$2/lauf.txt" "$2/weg.txt" "$2/bildzeit.txt"; grep -hiE "warn|error" "$2"/daten/SilverAndAsh/logs/* | cut -c1-200 | head -20
