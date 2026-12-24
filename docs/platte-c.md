# Platte C: – Prüfung, Sperre und Ursachen

**Jede neue Ursache bekommt eine Zeile in der Tabelle und einen Abschnitt** (Issue #1596). Wer die Tabelle `$PlatteUrsachen` in [tools/platte.lib.ps1](../tools/platte.lib.ps1) ergänzt, nennt die Ursache damit auch in der Meldung der Prüfung.

## C: läuft voll, was tun?

1. **Messen** (löscht nichts). Zeigt den freien Platz und die größten eigenen Ordner in `%LOCALAPPDATA%\Temp`:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/platte-pruefen.ps1 -Anzahl 9
   ```

2. **Prüfordner gemergter PRs** ansehen, dann ohne `-DryRun` entfernen. `-Root` ist der Ordner, in dem sie liegen, etwa `.claude/worktrees` oder das eigene Scratchpad:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pruefordner-aufraeumen.ps1 -Root .claude/worktrees -DryRun
   ```

3. **Leere Ordner und Protokolle von dotnet** zählen, dann mit `-Loeschen` entfernen:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1 -Loeschen
   ```

4. **Reste in Temp**, für die es kein Werkzeug gibt: die Abschnitte unten.
5. **Reicht das nicht**, entscheidet der Mensch: Scratchpads beendeter Sitzungen, Datenträgerbereinigung von Windows, fremde Programme.

## Nicht anfassen

- Auslagerungs- und Ruhezustandsdatei (`pagefile.sys`, `swapfile.sys`, `hiberfil.sys`).
- Fremde Programme und ihre Ordner.
- Ordner laufender Sitzungen, auch ihr Scratchpad und ihre Ausgabedateien.
- `%USERPROFILE%\.claude`: Einstellungen, Verläufe und Zugangsdaten. Nicht öffnen, nicht auflisten, nichts löschen.

## Die Prüfung

`tools/platte-pruefen.ps1` gibt `0` zurück, wenn genug frei ist, `1` unter 20 GB (Warnung), `2` unter 10 GB (Sperre) und `3`, wenn sich der Platz nicht messen lässt. Die Grenzen sind vorläufig und als Parameter änderbar (`-WarnungGB`, `-SperreGB`); ihre Vorgabe steht in `tools/platte.lib.ps1`.

Der Hook `.claude/hooks/platte-check.ps1` sieht jeden Befehl und jeden Agentenstart an:

- **Sperre:** Er blockiert `dotnet` (build, test, run, publish und Verwandte), Blender, ffmpeg, Bot, Stryker, `git worktree add`, `git clone`, die schweren Skripte unter `tools/` und den Start neuer Agenten. Lesen, `git status`, Commits, Pushen und die Aufräum-Werkzeuge gehen weiter.
- **Warnung:** Er lässt durch und meldet den Stand.
- **Nicht messbar** oder Fehler im Hook: Er meldet das und lässt durch.

Er erkennt nur, was im Befehl steht. Ein eigenes Skript oder ein Alias, das intern baut, rendert oder klont, kommt durch; ein neues schweres Skript gehört in die Liste `$heavyScripts` im Hook.

## Temp-Dateien landen im Arbeitsordner (Issue #1563)

- **Bash-Befehle** einer Sitzung: Der `SessionStart`-Hook (`tools/temp-umlenken.sh`) lenkt `TEMP`, `TMP` und `TMPDIR` auf `tmp/t` des Arbeitsordners, in dem der Befehl läuft.
- **Unsere Werkzeuge** tun das selbst, auch wenn jemand sie von Hand startet: PowerShell über `tools/temp-umlenken.ps1`, Python über `tools/arbeitsordner.py`, `gegenprobe.sh` über `tools/temp-umlenken.sh`, `stryker.ps1` wie bisher selbst.
- **Nicht erfasst:** direkte Befehle im PowerShell-Werkzeug (`dotnet build` ohne Skript), Claude Code selbst (Scratchpad, Ausgabedateien) und `/tmp` der Git Bash, das auf C: bleibt. Wer in PowerShell baut, ruft im selben Aufruf zuerst `. tools\temp-umlenken.ps1` auf.
- `tmp/t` verschwindet mit dem Arbeitsordner; im Hauptordner bei Gelegenheit leeren.

Ein neues Werkzeug, das `dotnet` startet oder Temp-Dateien anlegt, bindet eine dieser drei Dateien ein.

## Ursachen im Überblick

| Ursache | Wo | Größe (gesehen) | Wer löst sie aus |
|---|---|---|---|
| Protokolle `Microsoft.NET.Workload_*.log` | Temp | 14.734 Dateien, 16,7 MB in gut zwei Wochen | jeder Aufruf von `dotnet` |
| Leere Zufallsordner `ab12cd34.x5z` | Temp | über 23.000 Ordner | `dotnet build`, `dotnet test` |
| Ordner `.vstest` | Temp | rund 33 MB je Lauf, 89 Läufe = 2,8 GB | Stryker |
| Klone und Baukopien | Temp, Scratchpad | zwei Klone = 9,1 GB; die größte Ursache | Reviewer, Tester, Code-Sitzungen |
| Einzelbilder von Filmen | Temp, Scratchpad | rund 0,45 MB je Bild | Bildfolgen, Drehfilme |
| Scratchpads der Sitzungen | `Temp\claude` | 2,7 GB am 24.12. | jede Sitzung |
| Ausgabedateien von Befehlen | `Temp\claude` | 1,3 GB aus einem Befehl | Befehle ohne Obergrenze |
| Arbeitsordner `tmp.XXXXXXXXXX` | Temp | 1 MB, 10 Ordner | `gegenprobe.sh` (bis #1563), `mktemp` |
| Ordner unserer Werkzeuge und Tests | Temp | 247 MB, 128 Einträge | Prüfskripte, Tests, Python-Werkzeuge |
| Temp-Ordner von Python `tmpXXXXXXXX` | Temp | 224 MB, 259 Einträge | Python-Skripte ohne Aufräumen |
| Sitzungsordner `blender_*` | Temp | unter 1 MB, 20 Ordner | Blender |

„Temp“ ist `%LOCALAPPDATA%\Temp`. Die Zahlen stammen aus den Issues #1442 und #1563 und aus einer Messung am 24.12.

## Die Ursachen einzeln

### Protokolle von dotnet

- **Erkennen:** `Microsoft.NET.Workload_<Prozess>_<Datum>_<Zeit>_<ms>.log` direkt in Temp.
- **Wegräumen:** `tools/leere-temp-ordner.ps1`, erst ohne, dann mit `-Loeschen`. Entfernt nur dieses Muster, nur älter als ein Tag.
- **Vermeiden:** umgelenktes `TEMP`. Ein Schalter von dotnet dagegen wirkt nicht.

### Leere Ordner von dotnet

- **Erkennen:** acht Zeichen, Punkt, drei Zeichen, ohne Inhalt.
- **Wegräumen:** dasselbe Werkzeug; nur leere Ordner, mindestens 24 Stunden alt.
- **Vermeiden:** umgelenktes `TEMP`.

### Stryker

- **Erkennen:** große `.vstest`-Ordner in Temp.
- **Wegräumen:** nur wenn kein Testlauf läuft. Erst ansehen, dann die zweite Zeile:

  ```powershell
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp" -Directory -Force | Where-Object { $_.Name -eq '.vstest' -and $_.CreationTime -lt (Get-Date).AddDays(-1) }; $alt
  $alt | ForEach-Object { cmd /c rmdir /s /q $_.FullName }
  ```

- **Vermeiden:** Stryker nur über `tools/stryker.ps1`; es nutzt `tmp/` und räumt auf.

### Klone und Baukopien

- **Erkennen:** Ordner mit `.git` in Temp oder im Scratchpad; Prüfordner wie `tester-1365`, `rev1374`.
- **Wegräumen:** `tools/pruefordner-aufraeumen.ps1` (Schritt 2 oben). Es behält alles mit ungesicherter Arbeit. Ein eigener Worktree geht mit `git worktree remove <Pfad>`.
- **Vermeiden:** Kopien nur unter `tmp/` im eigenen Worktree (liegt auf D:) und am Ende selbst entfernen. Ein Agent im Worktree legt keinen zweiten an.

### Einzelbilder von Filmen

- **Erkennen:** `pruefordner-aufraeumen.ps1 -DryRun` meldet Ordner mit vielen durchnummerierten Bildern.
- **Wegräumen:** Ordner eigener Läufe nach dem fertigen Film löschen; das Werkzeug löscht sie nicht.
- **Vermeiden:** Bilder unter `tmp/` rendern und löschen, sobald der Film steht.

### Scratchpads und Ausgabedateien der Sitzungen

- **Erkennen:** `%LOCALAPPDATA%\Temp\claude`; die Messung nennt die Größe.
- **Wegräumen:** Jede Sitzung löscht nur, was sie selbst angelegt hat. Alte Sitzungsordner räumt der Mensch weg, wenn keine Sitzung läuft.
- **Vermeiden:** Arbeitsdateien in `tmp/` des Worktrees statt ins Scratchpad. Jeden Befehl mit langer Ausgabe begrenzen (`| head -200`), jede Schleife mit fester Obergrenze und `timeout`. Am 24.12. schrieb eine Suche ohne Ende 1,3 GB Zahlen.

### Arbeitsordner von gegenprobe.sh und mktemp

- **Erkennen:** `tmp.` und zehn Zeichen. Andere Programme der Git Bash nutzen dieselben Namen.
- **Wegräumen:** erst ansehen, dann die zweite Zeile:

  ```powershell
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp" -Directory | Where-Object { $_.Name -cmatch '^tmp\.[A-Za-z0-9]{10}$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-1) }; $alt
  $alt | ForEach-Object { cmd /c rmdir /s /q $_.FullName }
  ```

  `cmd /c rmdir` folgt Verknüpfungen nicht; `Remove-Item -Recurse` in Windows PowerShell 5.1 kann das.
- **Vermeiden:** `gegenprobe.sh` arbeitet jetzt in `tmp/t` und räumt auch nach einem Abbruch auf.

### Ordner unserer Werkzeuge, Tests und Python-Skripte

- **Erkennen:** Namen wie `silver…`, `stryker-…`, `drehfilm_…`, `long_weapons_…` oder `tmp` und acht Zeichen.
- **Wegräumen:** wie oben, mit dem Namensmuster. `tmp` und acht Zeichen nutzt jedes Python-Programm, also nur alte Ordner und erst ansehen:

  ```powershell
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp" -Directory | Where-Object { $_.Name -cmatch '^tmp[a-z0-9_]{8}$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-7) }; $alt
  $alt | ForEach-Object { cmd /c rmdir /s /q $_.FullName }
  ```

- **Vermeiden:** `tools/arbeitsordner.py` einbinden; `arbeitsordner.neu(...)` räumt beim Ende von Python auf.

### Blender

- **Erkennen:** `blender_` und eine Zahl in Temp. Blender räumt normalerweise selbst auf; liegen bleiben Ordner nach einem Absturz.
- **Wegräumen:** wie oben mit `^blender_`, nur wenn kein Blender läuft.
- **Vermeiden:** Blender aus der Bash starten, dann liegt `TEMP` im Arbeitsordner.
