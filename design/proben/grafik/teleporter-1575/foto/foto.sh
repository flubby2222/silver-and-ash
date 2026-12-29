#!/bin/sh
# foto.sh <Spiel-Debug-Ordner> <TeleSzenen.dll> <Zielordner> <Breite>x<Hoehe>: alle Kameras aus TELE in einem Start (verborgen).
# foto.sh ... film <name>: der Film aus TELE_FILM. Modelle vorher mit einlegen.py in die Kopie legen (Spiel nie im Repository aendern).
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$2")"
rm -rf "$3"; mkdir -p "$3"
if [ "$5" = film ]; then was="--clip $6"; else was="--photo all"; fi
"$1/SilverAndAsh.Game.exe" $was --hidden --window "$4" --out "$(cygpath -wa "$3")" > "$3.log" 2>&1 </dev/null || { echo FAIL; tail -5 "$3.log"; exit 1; }
