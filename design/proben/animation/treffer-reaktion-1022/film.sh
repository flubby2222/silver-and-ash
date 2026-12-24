#!/bin/sh
# Nimmt die Probe-Szenen verborgen auf (Probe-Commit nötig). Aufruf im Wurzelordner nach "dotnet build src/SilverAndAsh.Game":
#   sh design/proben/animation/treffer-reaktion-1022/film.sh <Zielordner> [Szenen] [Varianten]
# Varianten: heute a b; a-seite, a-hinten, b-seite, b-hinten (nur Fledermaus: angenommener zweiter Angreifer).
set -e
OUT="$1"
ALLE="treffer-ghul-vorn treffer-ghul-seite treffer-ghul-hinten treffer-ghul-keule treffer-ghul-serie treffer-ghul-kriechen treffer-vg-ghul-stun treffer-vg-ghul-angriff treffer-fledermaus treffer-fledermaus-keule treffer-fledermaus-serie treffer-vg-fledermaus-kreischen"
SCENES="${2:-$ALLE}"
VARIANTS="${3:-heute a b}"
mkdir -p "$OUT"
for s in $SCENES; do
  for v in $VARIANTS; do
    rm -rf "$OUT/$v-$s"
    recoil="${v%%-*}"
    from=""
    case "$v" in *-seite) from=side ;; *-hinten) from=back ;; esac
    SILVERANDASH_RECOIL=$recoil SILVERANDASH_HITFROM=$from src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe --clip "$s" --hidden --out "$OUT/$v-$s" >"$OUT/$v-$s.log" 2>&1 || echo "FEHLER $v $s"
  done
done
