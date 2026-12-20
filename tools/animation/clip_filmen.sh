#!/bin/bash
# Filmt eine Bewegungs-Szene des Spiels (--clip) fuer eine Probe-Fassung. Aufruf: clip_filmen.sh <szene> <ausordner> [NAME=WERT ...]
# Die Umgebungsvariablen (z. B. WHIP_PROBE=A) gelten nur fuer diesen Lauf. Kein Fenster-Dauerbetrieb: schliesst sich selbst, Zeitgrenze 120 s.
szene="${1:?Szene}"; aus="${2:?Ausordner}"; shift 2
env "$@" timeout 120 dotnet run --no-build --project src/SilverAndAsh.Game -- --clip "$szene" --out "$aus" > /dev/null 2>&1
ls "$aus/$szene" | wc -l
