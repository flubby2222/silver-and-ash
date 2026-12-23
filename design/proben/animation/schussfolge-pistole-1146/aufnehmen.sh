#!/bin/bash
# Nimmt die Clips der Probe verborgen auf (kein Fenster, kein Ton). Aufruf aus dem Wurzelverzeichnis:
#   aufnehmen.sh <Tabelle|-> <Ausgabeordner (absolut, Windows-Pfad)> <Szene>...
# "-" statt Tabelle: Stand des Spiels ohne neue Bewegung. Voraussetzung: lokaler Patch (patch/), Debug-Build.
# Je Szene entsteht <Ausgabe>/<Szene>/<Szene>/frame-*.png und <Ausgabe>/<Szene>.log (eine Zeile je Bild).
tab="$1"; out="$2"; shift 2
[ "$tab" = "-" ] && tab=""
export SF_PISTOLE="$tab"
for s in "$@"; do
  export SF_LOG="$out/$s.log"
  rm -f "$SF_LOG"
  mkdir -p "$out"
  dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "$s" --hidden --out "$out/$s" > "$out/$s.txt" 2>&1 || echo "FEHLER $s"
done
