# Platte C: – Prüfung, Sperre und Ursachen

**Jede neue Ursache bekommt eine Zeile in der Tabelle und einen Abschnitt** (Issue #1596). Wer die Tabelle `$PlatteUrsachen` in [tools/platte.lib.ps1](../tools/platte.lib.ps1) ergänzt, nennt die Ursache damit auch in der Meldung der Prüfung.

## C: läuft voll, was tun?

1. **Messen** (löscht nichts). Zeigt den freien Platz und die größten eigenen Ordner in `%LOCALAPPDATA%\Temp`:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/platte-pruefen.ps1 -Anzahl 9
   ```

2. **Scratchpads und Ausgabedateien der Sitzungen** ansehen, meist der größte Posten auf C: (löscht nichts):

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/platte-pruefen.ps1 -Sitzungen
   ```

   Jede Sitzung entfernt, was sie selbst angelegt hat; alte Sitzungsordner schlägt sie dem Menschen vor ([Befehl](#scratchpads-und-ausgabedateien-der-sitzungen)).

3. **Leere Ordner und Protokolle von dotnet** zählen, dann mit `-Loeschen` entfernen:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1 -Loeschen
   ```

4. **Klone, Baukopien, Einzelbilder und andere Reste in Temp:** die Abschnitte unten.
5. **Reicht das nicht**, entscheidet der Mensch: Datenträgerbereinigung von Windows, fremde Programme.

Prüfordner gemergter PRs liegen meist im Worktree-Ordner auf D: und machen C: nicht frei ([Klone und Baukopien](#klone-und-baukopien)).

## Nicht anfassen

- Auslagerungs- und Ruhezustandsdatei (`pagefile.sys`, `swapfile.sys`, `hiberfil.sys`).
- Fremde Programme und ihre Ordner.
- Ordner laufender Sitzungen, auch ihr Scratchpad und ihre Ausgabedateien.
- `%USERPROFILE%\.claude`: Einstellungen, Verläufe und Zugangsdaten. Nicht öffnen, nicht auflisten, nichts löschen.

## Das Laufwerk des Projekts (D:, Issue #1703)

Jede Sitzung bekommt eine eigene Arbeitskopie (Git: *Worktree*), die danach liegen bleibt. `tools/platte-pruefen.ps1` warnt deshalb auch unter 50 GB freiem Platz auf dem Laufwerk des Projekts (`$PlatteProjektWarnungGB` in `tools/platte.lib.ps1`, vorläufig; nur Warnung, keine Sperre).

```powershell
python tools/arbeitskopien.py                       # fertige Kopien auflisten, entfernt nichts (etwa eine Minute)
python tools/arbeitskopien.py --groessen            # dazu der Platz je Kopie (einige Minuten)
python tools/arbeitskopien.py --entfernen <Nummer>  # die Liste mit dieser Nummer entfernen, nur mit Freigabe
```

**Fertig** ist eine Kopie unter `.claude/` nur, wenn alles zutrifft: ihr Stand liegt in einem Branch, Tag oder auf GitHub; keine geänderten oder unversionierten Dateien; ignoriert sind nur `bin`, `obj`, `__pycache__` und `.claude/settings.local.json`; in diesen Ordnern liegt kein eigenes Git-Repository; nicht gesperrt; kein offener Merge oder Rebase; seit 48 Stunden unbenutzt (`--alter`; gezählt ab dem letzten Eintrag in `logs/HEAD` und den Bauordnern). Im Zweifel bleibt sie stehen, etwa bei `tmp/` mit eigenen Bildern.

**Geschützt** sind `codex-*`, `leitung-*` und `spielbar-*`; weitere Namen mit `--schuetzen <Muster>`. `--entfernen` prüft jede Kopie vorher noch einmal (auch auf Verknüpfungen), sieht unmittelbar vor dem Entfernen erneut nach Dateien, Branch und Commit, nutzt `git worktree remove` ohne `--force`, behält alle Branches und schreibt Beginn und Ende je Ordner nach `tmp/arbeitskopien.log` im Hauptordner. Prüfskript: `python tools/arbeitskopien.tests.py`.

**Was offen bleibt.** Zwischen dem letzten Blick und dem Löschen durch git liegt ein kurzes Fenster: Eine Datei in einem ignorierten Ordner oder ein Commit ohne Branch, die genau dann entstehen, gehen verloren. Deshalb nichts entfernen, während Sitzungen in den gelisteten Kopien arbeiten.

**Bricht das Entfernen ab** (etwa weil ein Programm eine Datei offen hält), kann die Kopie halb gelöscht sein. Das Werkzeug nennt den Ordner und was noch da ist, schreibt es ins Protokoll und hört auf; die übrigen Kopien der Liste bleiben unberührt. Den Rest sieht sich jemand von Hand an: Er taucht in keiner Liste mehr auf, wenn git die Kopie schon abgemeldet hat. Die Freigabe ist dann verbraucht.

**Freigabe nur durch den Menschen.** Das Auflisten schreibt die Liste nach `tmp/loesch-listen/<Nummer>.txt` im Hauptordner; die achtstellige Nummer ergibt sich aus ihrem Inhalt. Erst die Nachricht `Entfernen <Nummer>` des Menschen, allein und ohne weiteren Text, gibt genau diese Liste frei: einmal, höchstens 24 Stunden. Ein Hook trägt sie nach `.claude/loesch-freigaben.jsonl` ein, `tools/loesch-sperre.ps1` sieht im Gesprächsverlauf nach, dass sie vom Menschen kommt (wie bei `Abnahme <nr>`). Ist der Hook nicht im Hauptordner eingebaut (Datei `.claude/hooks/loesch-freigabe.ps1` und unter `UserPromptSubmit` in `.claude/settings.json` genau dieser Befehl, ein bloßes Nennen der Datei zählt nicht) oder schaltet `disableAllHooks` in `settings.json` oder `settings.local.json` des Hauptordners alle Hooks ab, gilt keine Freigabe, auch keine eingetragene: Dann entfernt das Werkzeug nichts. Eine Kopie, deren Branch oder Commit nicht mehr zur Liste passt, bleibt stehen. Den Verlauf sucht die Prüfung im Benutzerordner, wie Windows ihn kennt, nicht über die Variable `USERPROFILE` (auch bei der Design-Abnahme). Einen Schalter an der Freigabe vorbei gibt es nicht.

**Sperre in den Hooks.** `guard-shell.ps1` lässt `git worktree remove` und `git worktree move` nur an der eigenen Kopie einer Sitzung zu (auch was sie unter ihrem `tmp/` oder im Scratchpad angelegt hat), mit wörtlichem Pfad und ohne `--force`; `git worktree prune` nur als Probelauf (`--dry-run`). Keine Sitzung schreibt die Freigabe von Hand oder schickt die Nachricht. `guard-edit.ps1` hält im Hauptordner den Hook und seinen Eintrag fest und lässt in keiner Einstellungsdatei `disableAllHooks` setzen; `guard-shell.ps1` sperrt Befehle, die diesen Schalter in eine Einstellungsdatei schreiben. Offen bleibt: Wer die Einstellungen des Hauptordners anders ändert (ein Skript, ein Befehl ohne dieses Wort oder mit einer anderen Schreibweise davon), Hooks in den Einstellungen des Benutzers abschaltet oder `guard-shell.ps1` oder `tools/loesch-sperre.lib.ps1` im Hauptordner ändert, kann die Sperre verändern. Die App-Werkzeuge, die Arbeitskopien entfernen (`clean_up_worktrees`, `discard_kept_worktree`, `delete_session`), sperrt `loesch-freigabe.ps1`. `tools/pruefordner-aufraeumen.ps1` lässt `guard-shell.ps1` nur mit ausgeschriebenem `-DryRun` laufen. Nicht erfasst: gewöhnliche Lösch- und Verschiebebefehle (`rm -rf`, `Remove-Item`, `mv`), git-Aufrufe in Skripten, über einen git-Alias oder eine Variable anstelle von `git`, das Archivieren einer Sitzung (`archive_session` räumt ihre Kopie mit auf) und ein Aufruf des Aufräum-Skripts, dessen Name nicht im Befehl steht (Variable, Platzhalter). Prüfskript: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\loesch-sperre.tests.ps1`.

## Die Prüfung

`tools/platte-pruefen.ps1` gibt `0` zurück, wenn genug frei ist, `1` unter 20 GB (Warnung), `2` unter 10 GB (Sperre) und `3`, wenn sich der Platz nicht messen lässt. Die Grenzen sind vorläufig und als Parameter änderbar (`-WarnungGB`, `-SperreGB`); ihre Vorgabe steht in `tools/platte.lib.ps1`. Ein Aufruf mit `-Laufwerk` oder `-FreiGB` sieht nur dieses eine Laufwerk an (zur Probe), sonst zusätzlich das Laufwerk des Projekts.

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
  $alt | ForEach-Object { & $env:ComSpec /c rmdir /s /q $_.FullName }
  ```

- **Vermeiden:** Stryker nur über `tools/stryker.ps1`; es nutzt `tmp/` und räumt auf.

### Klone und Baukopien

- **Erkennen:** Ordner mit `.git` in Temp oder im Scratchpad; Prüfordner wie `tester-1365`, `rev1374`. Alle unter Temp, auch in Scratchpads (nur ansehen):

  ```powershell
  Get-ChildItem "$env:LOCALAPPDATA\Temp" -Recurse -Depth 5 -Force -Filter .git -ErrorAction SilentlyContinue | ForEach-Object { Split-Path $_.FullName }
  ```

- **Wegräumen:**
  - Prüfordner gemergter PRs: `tools/pruefordner-aufraeumen.ps1 -DryRun` listet sie. `-Root` ist der Ordner, in dem sie liegen, etwa das eigene Scratchpad oder `.claude/worktrees`. Ohne `-DryRun` löscht es, ohne nach einer Freigabe zu fragen; das sperrt ein Hook für Sitzungen (Issue #1703). Arbeitskopien unter `.claude/` entfernt eine Sitzung nur über `tools/arbeitskopien.py` mit Freigabe.
  - Die eigene Arbeitskopie dieser Sitzung: `git worktree remove <Pfad>`, der Pfad wörtlich und ohne `--force`; bei ungesicherter Arbeit weigert sich git. Fremde Kopien sperrt ein Hook, siehe [Das Laufwerk des Projekts](#das-laufwerk-des-projekts-d-issue-1703).
  - Ein eigener Klon unter anderem Namen: nur, wenn diese drei Befehle nichts ausgeben, also nichts offen, ungepusht oder beiseitegelegt ist (`HEAD` zählt auch Commits mit, die auf keinem Branch liegen):

    ```powershell
    git -C <Pfad> status --short
    git -C <Pfad> log --all HEAD --not --remotes --oneline
    git -C <Pfad> stash list
    ```

    Dann `& $env:ComSpec /c rmdir /s /q <Pfad>`. Fremde Klone entfernt der Mensch.
- **Vermeiden:** Kopien nur unter `tmp/` im eigenen Worktree (liegt auf D:) und am Ende selbst entfernen. Ein Agent im Worktree legt keinen zweiten an.

### Einzelbilder von Filmen

- **Erkennen:** Ordner mit 50 und mehr Bildern unter Temp (nur ansehen, kann Minuten dauern):

  ```powershell
  Get-ChildItem "$env:LOCALAPPDATA\Temp" -Recurse -File -Include *.png, *.jpg, *.bmp -ErrorAction SilentlyContinue | Group-Object DirectoryName | Where-Object Count -ge 50 | ForEach-Object { '{0,6} Bilder  {1}' -f $_.Count, $_.Name }
  ```

  Im Worktree meldet sie `pruefordner-aufraeumen.ps1 -DryRun`.
- **Wegräumen:** nur Ordner eigener Läufe, nach dem fertigen Film: `& $env:ComSpec /c rmdir /s /q <Ordner>`. Fremde schlägt die Sitzung dem Menschen vor.
- **Vermeiden:** Bilder unter `tmp/` rendern und löschen, sobald der Film steht.

### Scratchpads und Ausgabedateien der Sitzungen

- **Erkennen:** `%LOCALAPPDATA%\Temp\claude`. `tools/platte-pruefen.ps1 -Sitzungen` nennt je Sitzungsordner die Größe und die letzte Änderung (löscht nichts).
- **Wegräumen:** Eine Sitzung löscht nur, was sie selbst angelegt hat. Alte Sitzungsordner räumt **nur der Mensch** weg, **wenn keine Claude-Sitzung läuft** (App und alle Konsolen mit `claude` geschlossen). In einer eigenen PowerShell, erst die Vorschau: Ordner, in denen sich seit sieben Tagen nichts geändert hat.

  ```powershell
  $grenze = (Get-Date).AddDays(-7)
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp\claude" -Directory | Get-ChildItem -Directory | Where-Object {
      $_.LastWriteTime -lt $grenze -and -not (Get-ChildItem $_.FullName -Recurse -Force -ErrorAction SilentlyContinue | Where-Object LastWriteTime -ge $grenze | Select-Object -First 1) }
  $alt | Select-Object LastWriteTime, FullName
  ```

  Passt die Liste, und gibt `Get-Process claude -ErrorAction SilentlyContinue` nichts aus:

  ```powershell
  $alt | ForEach-Object { & $env:ComSpec /c rmdir /s /q $_.FullName }
  ```

- **Vermeiden:** Arbeitsdateien in `tmp/` des Worktrees statt ins Scratchpad. Jeden Befehl mit langer Ausgabe begrenzen (`| head -200`), jede Schleife mit fester Obergrenze und `timeout`. Am 24.12. schrieb eine Suche ohne Ende 1,3 GB Zahlen.

### Arbeitsordner von gegenprobe.sh und mktemp

- **Erkennen:** `tmp.` und zehn Zeichen. Andere Programme der Git Bash nutzen dieselben Namen.
- **Wegräumen:** erst ansehen, dann die zweite Zeile:

  ```powershell
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp" -Directory | Where-Object { $_.Name -cmatch '^tmp\.[A-Za-z0-9]{10}$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-1) }; $alt
  $alt | ForEach-Object { & $env:ComSpec /c rmdir /s /q $_.FullName }
  ```

  `rmdir` der Eingabeaufforderung folgt Verknüpfungen nicht; `Remove-Item -Recurse` in Windows PowerShell 5.1 kann das. Immer über `& $env:ComSpec /c`: Ein bloßes `cmd` startet, wenn ein anderes Programm dieses Namens im `PATH` vorn steht, nicht die Eingabeaufforderung.
- **Vermeiden:** `gegenprobe.sh` arbeitet jetzt in `tmp/t` und räumt auch nach einem Abbruch auf.

### Ordner unserer Werkzeuge, Tests und Python-Skripte

- **Erkennen:** Namen wie `silver…`, `stryker-…`, `drehfilm_…`, `long_weapons_…` oder `tmp` und acht Zeichen.
- **Wegräumen:** wie oben, mit dem Namensmuster. `tmp` und acht Zeichen nutzt jedes Python-Programm, also nur alte Ordner und erst ansehen:

  ```powershell
  $alt = Get-ChildItem "$env:LOCALAPPDATA\Temp" -Directory | Where-Object { $_.Name -cmatch '^tmp[a-z0-9_]{8}$' -and $_.LastWriteTime -lt (Get-Date).AddDays(-7) }; $alt
  $alt | ForEach-Object { & $env:ComSpec /c rmdir /s /q $_.FullName }
  ```

- **Vermeiden:** `tools/arbeitsordner.py` einbinden; `arbeitsordner.neu(...)` räumt beim Ende von Python auf.

### Blender

- **Erkennen:** `blender_` und eine Zahl in Temp. Blender räumt normalerweise selbst auf; liegen bleiben Ordner nach einem Absturz.
- **Wegräumen:** wie oben mit `^blender_`, nur wenn kein Blender läuft.
- **Vermeiden:** Blender aus der Bash starten, dann liegt `TEMP` im Arbeitsordner.
