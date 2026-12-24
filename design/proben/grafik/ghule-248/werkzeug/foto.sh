#!/bin/sh
# Spielbilder der Ghule (verborgen):  sh foto.sh <Spiel.exe> <Ausgabeordner> <Nah.dll> <n|s> [szene ...]
# Nah.dll: dotnet build nah.csproj -p:CoreDll=<SilverAndAsh.Core.dll> -o <Ordner>  (Kopie des Ordners ausserhalb von design/ bauen)
exe=$1; out=$2; hook=$3; k=$4; shift 4
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$hook")"
q=1; [ "$k" = s ] && q=1.3                                  # der starke Ghul steht 1,3-fach im Spiel
# name,Art,Haltung,Azimut,Abstand,Blickhoehe,Augenhoehe,Blickpunkt voraus   (Meter am normalen Ghul; 1,6 m = Augenhoehe des Spielers)
n() { awk "BEGIN{printf \"%.3f\", $1 * $q}"; }
z() { echo "$1,$k,$2,$3,$(n $4),$(n $5),$(n $6),$(n $7)"; }
export NAH_SCENES="$(z kopf-ruhe rest 25 0.62 0.79 0.86 0.34);$(z kopf-aus windup 25 0.72 0.98 1.02 0.26);$(z kopf-seite rest 90 0.62 0.76 0.85 0.24);m3-ruhe,$k,rest,0,3,$(n .42),1.6;m3-aus,$k,windup,0,3,$(n .42),1.6;m10-ruhe,$k,rest,0,10,$(n .42),1.6;m10-aus,$k,windup,0,10,$(n .42),1.6;$(z vorn rest 0 1.45 0.42 0.75 0.1);$(z seite rest 90 1.45 0.42 0.7 0.08);$(z hinten rest 180 1.45 0.42 0.95 0);$(z oben rest 40 1.35 0.40 1.55 0.08);$(z hand rest 30 0.55 0.10 0.40 0.36);$(z fuss rest 130 0.75 0.14 0.45 -0.22);$(z kriech strike 60 1.6 0.42 0.8 0.1);$(z aus-seite windup 70 1.6 0.55 0.8 0.1);$(z schulter-ruhe rest 40 0.85 0.62 0.80 0.16);$(z schulter-aus windup 30 0.95 0.86 0.90 0.05);$(z ellbogen-aus windup 60 0.95 1.05 0.95 0.05);$(z huefte-aus windup 25 0.95 0.50 0.62 -0.12);$(z huefte-seite windup 80 0.95 0.50 0.62 -0.2);$(z fuss-nah rest 125 0.42 0.09 0.26 -0.36);$(z fuss-hinten rest 200 0.55 0.10 0.30 -0.36);$(z kamm-vorn rest 0 1.15 0.80 1.05 0.1)"
[ $# = 0 ] && set -- kopf-ruhe kopf-aus m3-ruhe m3-aus m10-ruhe m10-aus
mkdir -p "$out"; i=0
for s in "$@"; do                                                     # vier Spiele zugleich
  ( "$exe" --photo "$s" --hidden --window 854x480 --out "$(cygpath -wa "$out")\\$s" >"$out/$s.log" 2>&1 </dev/null || { echo "FAIL $s"; tail -4 "$out/$s.log"; } ) &
  i=$((i+1)); [ $((i%4)) = 0 ] && wait
done
wait
