#!/usr/bin/env bash
# Gegenproben fuer .claude/hooks/guard-shell.ps1: Jeder Fall nennt den erwarteten Exit-Code
# (2 = blockiert, 0 = erlaubt). Aufruf aus dem Repository-Wurzelordner:  sh tools/hook-proben.sh
# Neue Regeln im Hook bekommen hier ihre Faelle (mindestens einen roten und einen gruenen).
set -u
hook=".claude/hooks/guard-shell.ps1"
fehler=0

probe() {
  erwartet=$1; befehl=$2
  printf '%s' "$befehl" \
    | python -c "import json,sys;print(json.dumps({'cwd':'.','tool_input':{'command':sys.stdin.read()}}))" \
    | powershell -NoProfile -ExecutionPolicy Bypass -File "$hook" >/dev/null 2>&1
  ist=$?
  if [ "$ist" -ne "$erwartet" ]; then
    echo "FALSCH (erwartet $erwartet, ist $ist): $befehl"; fehler=$((fehler+1))
  else
    echo "ok $ist: $befehl"
  fi
}

# Warteschleifen ohne Zeitgrenze
probe 2 'until grep -q "Bestanden\|Failed" out.txt; do sleep 10; done; tail -8 out.txt'
probe 2 'until [ -f x.done ]; do sleep 15; done'
probe 2 'while true; do sleep 5; done'
probe 2 'bash -c "until grep -q X f; do sleep 10; done"'
probe 2 "eval 'until grep -q X f; do sleep 10; done'"
probe 2 'while (-not (Test-Path x)) { Start-Sleep 5 }'
probe 2 'do { Start-Sleep 5 } until (Test-Path x)'
# Warteschleifen mit Zeitgrenze und andere Befehle
probe 0 'timeout 3600 bash -c "until grep -q X f; do sleep 10; done"'
probe 0 'n=0; until grep -q X f || [ $n -ge 360 ]; do sleep 10; n=$((n+1)); done'
probe 0 '$d=(Get-Date).AddHours(1); while (-not (Test-Path x) -and (Get-Date) -lt $d) { Start-Sleep 5 }'
probe 0 'for i in 1 2 3; do sleep 1; done'
probe 0 'while read -r line; do echo $line; done < f'
probe 0 'git commit -m "fix: until grep sleep loop"'
probe 0 'dotnet test tests/SilverAndAsh.Core.Tests -c Release'
# Bestehende Regeln
probe 2 'git push --force'
probe 2 'git reset --hard'

echo "Fehler: $fehler"
[ "$fehler" -eq 0 ]
