#!/bin/sh
# foto.sh <Spiel-Debug-Ordner> <Nah.dll> <Zielordner>: die sechs Bilder fuer den Vergleich alt/neu (854x480, verborgen).
# Fuer "alt" die alten crossbow_skeleton_* und eine passende models.sha256 in <Spiel-Debug-Ordner>/assets/models legen.
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$2")"
export NAH="r2,Rest,2,0,0;r2q,Rest,2,-40,0;r10,Rest,10,0,90;a2,Announce,2,0,0;a2q,Announce,2,-40,0;a10,Announce,10,0,90"
mkdir -p "$3"
for s in r2 r2q r10 a2 a2q a10; do
  "$1/SilverAndAsh.Game.exe" --photo $s --hidden --window 854x480 --out "$(cygpath -wa "$3")\\$s" > "$3/$s.log" 2>&1 </dev/null || { echo FAIL $s; tail -5 "$3/$s.log"; }
done
