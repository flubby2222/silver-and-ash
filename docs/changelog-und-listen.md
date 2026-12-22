# Changelog-Einträge und Listen in offenen Pull Requests

Fast jeder Pull Request (PR) trägt eine Zeile in dieselben Dateien ein: `CHANGELOG.md`, `assets/HERKUNFT.md` und drei Listen in `docs/` ([foto-skript.md](foto-skript.md), [modelle.md](modelle.md), [musterraum.md](musterraum.md)). Sind zwei PRs gleichzeitig offen, stehen ihre Zeilen an derselben Stelle. Nach dem Merge des ersten hat der zweite neue Nachbarzeilen oder sogar einen Merge-Konflikt, obwohl sein eigener Eintrag gleich geblieben ist. Wie das ohne erneute Prüfung durchgeht, steht hier (Issue #313).

## So macht ein PR seinen Eintrag

1. **Eine neue Zeile, ganz oben** in den passenden Unterabschnitt von *Unveröffentlicht* (`### Hinzugefügt`, `### Geändert`, `### Behoben`). Mit Issue-Nummer am Ende, z. B. `(#313)`.
2. **Nur die eigene Zeile.** Fremde Einträge nicht umstellen, nicht umformulieren, nicht „mitbereinigen“. Auch in `HERKUNFT.md` und den Doku-Listen: eine neue Zeile anhängen, bestehende Zeilen stehen lassen.
3. **Muss ein bestehender Eintrag geändert werden** (etwa weil der PR eine Funktion aus einem früheren PR korrigiert), ist das erlaubt, aber im PR-Text unter *Bitte genauer ansehen* zu nennen. Solche Änderungen kann das Nachzieh-Skript bei einem Konflikt nicht selbst zusammenführen (siehe unten).

Am Format des Changelogs ändert sich nichts. Der Release-Workflow liest den Changelog nicht (die Release-Notizen erzeugt GitHub aus den PRs); beim Release wird *Unveröffentlicht* wie bisher umbenannt ([release.md](release.md)).

## Was `tools/pr-nachziehen.ps1` damit macht

Nach jedem Merge bringt das Skript die übrigen offenen PRs auf den neuesten `main` und überträgt die Freigaben `review` und `tester`, wenn die **eigenen Änderungen** des PRs gleich geblieben sind. Verglichen wird ein Fingerabdruck dieser Änderungen.

- **Code und alle anderen Dateien:** wie bisher mit drei Zeilen Kontext. Ändert `main` etwas direkt neben einer Code-Änderung des PRs, gilt der PR als verändert und wird neu geprüft.
- **Listen-Dateien** – genau diese fünf, mit genau dieser Schreibweise und als normale Datei: `CHANGELOG.md`, `assets/HERKUNFT.md`, `docs/foto-skript.md`, `docs/modelle.md`, `docs/musterraum.md` (`$ListFiles` in `tools/pr-nachziehen.lib.ps1`). Jede andere Datei, auch `src/CHANGELOG.md` oder `docs/release.md`, zählt wie Code.
- In den Listen-Dateien: Nur die Zeilen, die der PR hinzufügt oder entfernt, zählen, jede zusammen mit den Überschriften, unter denen sie steht (z. B. *Changelog › [Unveröffentlicht] › Hinzugefügt*). Neue oder geänderte Nachbarzeilen aus `main` ändern den Fingerabdruck nicht. Ein geändertes Wort im eigenen Eintrag, ein Eintrag unter einer anderen Überschrift oder eine doppelt hineingeratene fremde Zeile ändern ihn schon.
- **Merge-Konflikt** (GitHub zeigt *This branch has conflicts*): Liegen die Konflikte nur in Listen-Dateien, führt das Skript `main` selbst ein und behält dabei die neuen Zeilen beider Seiten (Git-Merge-Treiber `union`, nur für diesen einen Merge). Den Merge schiebt es nur hoch, wenn der Fingerabdruck danach gleich ist; dann überträgt es die Freigaben. Sonst bleibt der PR unverändert und das Skript meldet *resolve by hand*.

Nicht verglichen wird in den Listen-Dateien die **Reihenfolge innerhalb eines Abschnitts**: Ob der eigene Eintrag über oder unter dem Nachbarn steht, ändert den Fingerabdruck nicht. Im Code zählt sie.

**Worauf sich das Skript nicht verlässt.** Es arbeitet immer an der Wurzel des Repositorys, in dem es liegt (`git rev-parse --show-toplevel`), egal aus welchem Ordner es gestartet wird. Git läuft ohne die `GIT_*`-Umgebungsvariablen des Aufrufers und mit festen Einstellungen für den Vergleich (Kontext, Präfixe, Umbenennungen, Groß/Klein), sodass weder eine Konfiguration noch eine `.gitattributes`-Datei im Arbeitsbaum, Textumwandler (`textconv`) oder das Merkmal `-diff` den Fingerabdruck verändern. Binärdateien werden wie Text verglichen, Zeilenenden (CRLF) zählen mit. Nach „Update branch“ überträgt es Freigaben nur, wenn der neue Kopf GitHubs Merge-Commit direkt auf dem alten Kopf ist (nicht, wenn jemand dazwischen gepusht hat). Kann es etwas nicht prüfen, setzt es keinen Status.

## Wenn doch von Hand zusammengeführt werden muss

Das passiert bei Konflikten im Code oder wenn beide Seiten denselben Listen-Eintrag geändert haben.

```
git switch <branch>
git merge origin/main
# Konflikte lösen: in Listen beide neuen Zeilen behalten, keine alte Fassung zurückholen
git diff origin/main...HEAD -- CHANGELOG.md assets/HERKUNFT.md docs/
```

Der letzte Befehl zeigt die eigenen Änderungen des PRs. Steht dort mehr als der eigene Eintrag, ist beim Lösen eine fremde Zeile hineingeraten (so geschehen bei #311). Danach `tools/pr-nachziehen.ps1 -Number <nr>` laufen lassen: Ist der eigene Eintrag gleich geblieben, überträgt es die Freigaben.

## Tests

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-nachziehen.tests.ps1
```

Die Tests bauen ein Wegwerf-Repository im Temp-Ordner und prüfen beide Richtungen: verschobene Nachbarzeilen und gelöste Listen-Konflikte → gleicher Fingerabdruck; geänderter eigener Eintrag, Eintrag unter anderer Überschrift, doppelte fremde Zeile, Konflikt im Code → nicht übertragen. Ein eigener Abschnitt prüft, dass eine echte Code-Änderung nie übertragen wird, egal von wo und wie das Skript gestartet wird (Unterordner, Pfade mit `..`, fremde `GIT_*`-Variablen, Repo-Einstellungen, ungesicherte Änderungen, Binärdateien, Groß/Klein, Zeilenenden). Am Ende vergleicht der Test die Zahl der gelaufenen Prüfungen mit der erwarteten, damit ein abgebrochener Block nicht als grün durchgeht.

## Überschneidungen offener PRs prüfen

`tools/pr-ueberschneidung.ps1` liest nur (`gh pr list`, `gh pr view --json files`) und nennt jede Datei, die in mehr als einem offenen PR vorkommt, mit den PR-Nummern; Exit 1 bei Überschneidung, sonst 0 (Exit 2: PRs nicht lesbar). Es gehört zu den Listen-Dateien oben: Die dort genannten fünf Dateien melden sich fast immer, weil jeder PR eine Zeile anhängt; das ist erwartet und kein Grund, einen PR zurückzuhalten.

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1 -Dateien 'src/SilverAndAsh.Core/*.cs','docs/modelle.md'
```

Mit `-Dateien` (Pfade oder Muster mit `*`, Groß/Klein zählt) zeigt es zusätzlich, welche offenen PRs diese geplanten Pfade anfassen. Die Leitung prüft so ein neues Issue vor der Vergabe. `-Repo` wählt ein anderes Repository (Vorgabe `flubby2222/silver-and-ash`). Prüfskript mit festen Eingaben, ohne Netz: `tools/pr-ueberschneidung.tests.ps1`.

## Board nachziehen

`tools/board.py` zieht das Kanban-Board (GitHub-Projekt 1) nach (Issue #308). Ohne Schalter ist es eine **Vorschau**: Es liest nur und listet, was es ändern würde. Geschrieben wird erst mit `--anwenden`.

**Voraussetzungen:** Python 3 und eine angemeldete GitHub CLI (`gh`) mit dem Scope `project`; fehlt er, holt `gh auth refresh -s project` ihn nach. Ausgeführt wird das Skript von der Leitung nach einem Merge. **Verbrauch:** Das Skript holt mit eigenen GraphQL-Abfragen nur die Felder, die es braucht, und nennt die Kosten in jedem Lauf; bei rund 900 Karten waren es 14 Punkte je Lauf und 2 Punkte für `--setze` (Kontingent: 5000 je Stunde für alle Sitzungen zusammen). `gh project item-list` kostet für dasselbe Board rund 900 Punkte.

```
python tools/board.py
python tools/board.py --anwenden
python tools/board.py --setze 1389 "In Arbeit"
python tools/board.py --setze 1389 "In Arbeit" --anwenden
```

| Fall | Ergebnis |
| --- | --- |
| Issue geschlossen, PR gemergt oder geschlossen | *Fertig* |
| offener PR schließt das Issue (auch aus *In Arbeit*) | *Review* |
| offener PR ohne Issue | *Review*, fehlt die Karte, wird sie angelegt |
| offenes Issue fehlt auf dem Board | *Backlog* (eine neue Karte hat noch keinen Termin) |
| Karte ohne Spalte | je nach Datum *Backlog*, *Termin Anfangen* oder *Deadline Beachten* |
| *Termin Anfangen* und der Zeitraum hat begonnen (*Beginn*, sonst *Fällig*) | *Deadline Beachten* |

*In Arbeit* bleibt sonst unberührt: Diese Spalte setzt die Leitung mit `--setze`. Das Skript ändert nie ein Datum und löscht oder archiviert nie eine Karte. Nur **gemeldet**, nicht verschoben, werden: *Review* ohne offenen PR (etwa Probestücke, die auf ein Urteil warten), ein offenes Issue in *Fertig*, eine Karte im *Backlog* mit Termin und eine in *Termin Anfangen* ohne Termin. Ein PR gilt nur dann als „schließt das Issue“, wenn GitHub die Verknüpfung kennt (`Closes #<nr>` in einem PR gegen `main`); ein gestapelter PR gegen einen anderen Branch zählt als PR ohne Issue.

Liest `gh` eine Liste nur zum Teil (Obergrenze 5000 Einträge), bricht das Skript ab, statt weiterzurechnen (Exitcode 2). Scheitert ein einzelnes Schreiben, laufen die übrigen weiter (Exitcode 1). Prüfskript ohne Netz: `python tools/board.tests.py`.
