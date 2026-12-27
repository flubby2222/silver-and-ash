# Changelog-Einträge und Listen in offenen Pull Requests

Fast jeder Pull Request (PR) trägt eine Zeile in dieselben Dateien ein: `CHANGELOG.md`, `assets/HERKUNFT.md` und drei Listen in `docs/` ([foto-skript.md](foto-skript.md), [modelle.md](modelle.md), [musterraum.md](musterraum.md)). Sind zwei PRs gleichzeitig offen, stehen ihre Zeilen an derselben Stelle. Nach dem Merge des ersten hat der zweite neue Nachbarzeilen oder sogar einen Merge-Konflikt, obwohl sein eigener Eintrag gleich geblieben ist. Wie das ohne erneute Prüfung durchgeht, steht hier (Issue #313).

## So macht ein PR seinen Eintrag

1. **Eine neue Zeile, ganz oben** in den passenden Unterabschnitt von *Unveröffentlicht* (`### Hinzugefügt`, `### Geändert`, `### Behoben`). Mit Issue-Nummer am Ende, z. B. `(#313)`.
2. **Nur die eigene Zeile.** Fremde Einträge nicht umstellen, nicht umformulieren, nicht „mitbereinigen“. Auch in `HERKUNFT.md` und den Doku-Listen: eine neue Zeile anhängen, bestehende Zeilen stehen lassen.
3. **Muss ein bestehender Eintrag geändert werden** (etwa weil der PR eine Funktion aus einem früheren PR korrigiert), ist das erlaubt, aber im PR-Text unter *Bitte genauer ansehen* zu nennen. Solche Änderungen kann das Nachzieh-Skript bei einem Konflikt nicht selbst zusammenführen (siehe unten).

Am Format des Changelogs ändert sich nichts. Der Release-Workflow liest den Changelog nicht (die Release-Notizen erzeugt GitHub aus den PRs); beim Release wird *Unveröffentlicht* wie bisher umbenannt ([release.md](release.md)).

## Was `tools/pr-nachziehen.ps1` damit macht

Nach jedem Merge bringt das Skript die übrigen offenen PRs auf den neuesten `main` und überträgt die Freigaben `review` und `tester`, wenn die **eigenen Plus- und Minuszeilen** des PRs gleich geblieben sind: dieselben Dateien mit denselben Dateirechten, dieselben Zeilen in derselben Reihenfolge und an derselben Stelle. Was `main` an Zeilen daneben geändert hat, zählt nicht (#1724). Die Freigabe `design` ([design-sperre.ps1](../tools/design-sperre.ps1)) überträgt es nur, wenn zusätzlich jede Design-Datei bis aufs Byte dem alten Stand mit eingemischtem `main` gleicht; ein `unsichtbar:` in der Beschreibung von `review` bleibt stehen. Es überträgt nur, was der alte Commit hatte, mit demselben Ergebnis. Jeder unbekannte Schalter (etwa `-WhatIf`) bricht ab, bevor irgendetwas geschieht; zum Ansehen gibt es `-DryRun`.

- **Dateien, die `main` nicht angefasst hat:** der Inhalt muss bis aufs Byte derselbe sein.
- **Dateien, die auch `main` geändert hat:** Die hinzugefügten und entfernten Zeilen müssen Block für Block gleich sein und dort stehen, wo sie nach den Änderungen von `main` weiter oben stehen müssen. Zusätzlich verfällt die Freigabe, wenn dieselben Zeilen etwas anderes bedeuten können:
  - Sie stehen in einer anderen oder umbenannten Methode, Klasse, Bedingung, unter einem anderen YAML-Schlüssel oder einer anderen Überschrift (verglichen werden die weniger eingerückten Zeilen darüber – eine Bedingung über mehrere Zeilen ganz, zu `else` und `catch` auch ihr `if` oder `try` –, die Zahl der offenen Klammern und bei Markdown die Überschriften und Codeblöcke).
  - `main` hat in dieser Datei einen Blockkommentar, einen mehrzeiligen Text oder eine Präprozessor-Bedingung geöffnet oder geschlossen.
  - `main` hat zwischen dem Beginn der Methode oder Funktion und der eigenen Zeile (oder uneingerückt irgendwo darüber) ein `return`, `throw`, `break`, `continue`, `goto` oder `exit` hinzugefügt oder entfernt.
  - Binärdatei, neue, gelöschte oder umbenannte Datei, die `main` ebenfalls berührt: nicht vergleichbar.

  **Nicht erkannt** wird, was `main` sonst an der Umgebung ändert, etwa einen Wert zwei Zeilen darüber oder eine Funktion an anderer Stelle. Dafür läuft die CI auf dem neuen Commit.
- **Listen-Dateien** – genau diese fünf, mit genau dieser Schreibweise und als normale Datei: `CHANGELOG.md`, `assets/HERKUNFT.md`, `docs/foto-skript.md`, `docs/modelle.md`, `docs/musterraum.md` (`$ListFiles` in `tools/pr-nachziehen.lib.ps1`). Jede andere Datei, auch `src/CHANGELOG.md` oder `docs/release.md`, zählt wie Code.
- In den Listen-Dateien: Nur die Zeilen, die der PR hinzufügt oder entfernt, zählen, jede zusammen mit den Überschriften, unter denen sie steht (z. B. *Changelog › [Unveröffentlicht] › Hinzugefügt*). Neue oder geänderte Nachbarzeilen aus `main` zählen nicht. Ein geändertes Wort im eigenen Eintrag, ein Eintrag unter einer anderen Überschrift oder eine doppelt hineingeratene fremde Zeile zählen schon.
- **Merge-Konflikt** (GitHub zeigt *This branch has conflicts*): Liegen die Konflikte nur in Listen-Dateien, führt das Skript `main` selbst ein und behält dabei die neuen Zeilen beider Seiten (Git-Merge-Treiber `union`, nur für diesen einen Merge). Den Merge schiebt es nur hoch, wenn die eigenen Zeilen danach gleich sind; dann überträgt es die Freigaben. Sonst bleibt der PR unverändert und das Skript meldet *resolve by hand*.

Nicht verglichen wird in den Listen-Dateien die **Reihenfolge innerhalb eines Abschnitts**: Ob der eigene Eintrag über oder unter dem Nachbarn steht, ist gleich. Im Code zählt die Stelle.

**Worauf sich das Skript nicht verlässt.** Es arbeitet immer an der Wurzel des Repositorys, in dem es liegt (`git rev-parse --show-toplevel`), egal aus welchem Ordner es gestartet wird. Git läuft ohne die `GIT_*`-Umgebungsvariablen des Aufrufers und mit festen Einstellungen für den Vergleich (Kontext, Präfixe, Umbenennungen, Groß/Klein), sodass weder eine Konfiguration noch eine `.gitattributes`-Datei im Arbeitsbaum, Textumwandler (`textconv`) oder das Merkmal `-diff` den Vergleich verändern. Binärdateien werden wie Text verglichen, Zeilenenden (CRLF) zählen mit. Nach „Update branch“ überträgt es Freigaben nur, wenn der neue Kopf GitHubs Merge-Commit direkt auf dem alten Kopf ist (nicht, wenn jemand dazwischen gepusht hat). Kann es etwas nicht prüfen, setzt es keinen Status.

## Einmischen: `tools/pr-einmischen.ps1`

Für einen PR mit Konflikt in `CHANGELOG.md` oder `docs/spieltest-liste.md` (letztere gehört nicht zu den Listen-Dateien des Nachzieh-Skripts):

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-einmischen.ps1 -Branch feat/x -Worktree <arbeitsplatz> -DryRun
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-einmischen.ps1 -Branch feat/x -Worktree <arbeitsplatz>
```

`-Worktree` ist eine eigene Arbeitskopie (`git worktree add --detach <ordner>`) ohne ungesicherte Änderungen, nie der Hauptordner; danach steht sie wieder auf ihrem alten Stand. Das Werkzeug mischt `origin/main` in den Branch und pusht ohne Force. In den beiden Dateien löst es nur Konflikte, bei denen beide Seiten neue Zeilen hinzugefügt haben (erst die von `main`). Es bricht ohne Push ab (Exit 2, *merge by hand*) bei jedem anderen Konflikt, bei geänderten oder entfernten Bestandszeilen, bei derselben Zeile von beiden Seiten, bei einer doppelten Zeilennummer in der Spieltest-Liste und wenn die eigenen Plus- und Minuszeilen des PRs danach nicht mehr dieselben wären. **Freigaben überträgt es nicht**: Das darf nur `pr-nachziehen.ps1`, und das fasst einen schon nachgezogenen PR nicht mehr an.

## Eintragen: `tools/pr-eintrag.py`

```
python tools/pr-eintrag.py --abschnitt Behoben --zeilen tmp/zeilen.md --nach 150 --ordner <arbeitsplatz>
```

Die Datei hinter `--zeilen` enthält zuerst die Changelog-Zeile (`- …`), dann die Zeile oder Zeilen der Spieltest-Liste (`| 151 | … |`). Die Changelog-Zeile kommt ganz oben in den genannten Abschnitt von *Unveröffentlicht*, die Tabellenzeilen hinter die Zeile mit der Nummer `--nach`. Fehlt diese Nummer, ist eine neue Nummer schon vergeben oder passt die Spaltenzahl nicht, wird nichts geschrieben.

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
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-einmischen.tests.ps1
python tools/pr-eintrag.tests.py
```

Die Tests bauen ein Wegwerf-Repository im Temp-Ordner und prüfen beide Richtungen: verschobene Nachbarzeilen und gelöste Listen-Konflikte → gleicher Fingerabdruck; geänderter eigener Eintrag, Eintrag unter anderer Überschrift, doppelte fremde Zeile, Konflikt im Code → nicht übertragen. Ein eigener Abschnitt prüft, dass eine echte Code-Änderung nie übertragen wird, egal von wo und wie das Skript gestartet wird (Unterordner, Pfade mit `..`, fremde `GIT_*`-Variablen, Repo-Einstellungen, ungesicherte Änderungen, Binärdateien, Groß/Klein, Zeilenenden). Am Ende vergleicht der Test die Zahl der gelaufenen Prüfungen mit der erwarteten, damit ein abgebrochener Block nicht als grün durchgeht. Dazu kommen die Fälle zu den eigenen Plus- und Minuszeilen (Nachbarzeile geändert → bleibt; Zeile geändert, entfernt, verdoppelt, verschoben oder in anderer Bedeutung → verfällt) und das Skript selbst gegen ein erfundenes GitHub (`gh`-Attrappe).

## Überschneidungen offener PRs prüfen

`tools/pr-ueberschneidung.ps1` liest nur (`gh pr list`, `gh pr view --json files`) und nennt jede Datei, die in mehr als einem offenen PR vorkommt, mit den PR-Nummern; Exit 1 bei Überschneidung, sonst 0 (Exit 2: PRs nicht lesbar). Es gehört zu den Listen-Dateien oben: Die dort genannten fünf Dateien melden sich fast immer, weil jeder PR eine Zeile anhängt; das ist erwartet und kein Grund, einen PR zurückzuhalten.

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pr-ueberschneidung.ps1 -Dateien 'src/SilverAndAsh.Core/*.cs','docs/modelle.md'
```

Mit `-Dateien` (Pfade oder Muster mit `*`, Groß/Klein zählt) zeigt es zusätzlich, welche offenen PRs diese geplanten Pfade anfassen. Die Leitung prüft so ein neues Issue vor der Vergabe. `-Repo` wählt ein anderes Repository (Vorgabe `flubby2222/silver-and-ash`). Prüfskript mit festen Eingaben, ohne Netz: `tools/pr-ueberschneidung.tests.ps1`.

## Board nachziehen

Das Board (GitHub-Projekt 1) ist die einzige Liste über den Stand der Arbeit. `tools/board.py` zieht es nach und prüft es (Issue #308, Spalten seit #1642). Ohne `--anwenden` ist jeder Aufruf eine **Vorschau**: Er liest nur und listet, was er ändern würde.

| Spalte | Bedeutung |
| --- | --- |
| *Backlog* | später |
| *Als Nächstes* | eingeplant, noch arbeitet niemand daran |
| *In Arbeit* | eine Sitzung arbeitet daran |
| *Wartet auf dich* | Urteil, Antwort oder Schritt des Menschen offen |
| *Prüfung* | PR offen |
| *Fertig* | im Spiel oder erledigt |

Regeln: Eine Karte je Sache, vom Entwurf bis ins Spiel (Probe und Einbau sind keine getrennten Issues; alte Paare laufen aus). Jedes Issue beginnt mit dem Abschnitt **Stand**: letztes Urteil wörtlich mit Datum, was offen ist, nächster Schritt; die Leitung liest ihn vor jedem Schritt und schreibt ihn danach fort. Eine offene Rückfrage des Menschen hält den Einbau auf. Höchstens drei Themen gleichzeitig, berichtet wird je Thema; Sitzungen berichten in höchstens fünf Zeilen, Einzelheiten kommen als Kommentar ans Issue. *Beginn* und *Fällig* bleiben auf der Karte, **kein Datum verschiebt eine Karte**.

**Voraussetzungen:** Python 3 und eine angemeldete GitHub CLI (`gh`) mit dem Scope `project`; fehlt er, holt `gh auth refresh -s project` ihn nach. Ausgeführt wird das Skript von der Leitung nach einem Merge. **Verbrauch:** Das Skript holt mit eigenen GraphQL-Abfragen nur die Felder, die es braucht, und nennt die Kosten in jedem Lauf; bei rund 1050 Karten waren es 16 Punkte je Lauf und 2 Punkte für `--setze` (Kontingent: 5000 je Stunde für alle Sitzungen zusammen). `gh project item-list` kostet für dasselbe Board rund 900 Punkte.

```
python tools/board.py
python tools/board.py --anwenden
python tools/board.py --setze 1389 "In Arbeit"
python tools/board.py --setze 1389 "In Arbeit" --anwenden
python tools/board.py --pruefen
```

| Fall beim Nachziehen | Ergebnis |
| --- | --- |
| Issue geschlossen, PR gemergt oder geschlossen | *Fertig* |
| offener PR schließt das Issue | *Prüfung*, außer die Karte steht in *Wartet auf dich* |
| offener PR ohne Issue | *Prüfung* (außer aus *Wartet auf dich*), fehlt die Karte, wird sie angelegt |
| offenes Issue fehlt auf dem Board, Karte ohne Spalte | *Backlog* |

Das Skript ändert nie ein Datum und löscht oder archiviert nie eine Karte. Nur **gemeldet**, nicht verschoben, werden: *Prüfung* ohne offenen PR und ein offenes Issue in *Fertig*. Ein PR gilt nur dann als „schließt das Issue“, wenn GitHub die Verknüpfung kennt (`Closes #<nr>` in einem PR gegen `main`); ein gestapelter PR gegen einen anderen Branch zählt als PR ohne Issue.

**`--pruefen`** (Exitcode 3, wenn etwas gefunden ist) meldet: *Prüfung* ohne offenen PR; offener PR, dessen Issue weder in *Prüfung* noch in *Wartet auf dich* steht; Karte in *Wartet auf dich*, deren Issue zu ist. Als Hinweise, die den `Stop`-Hook nicht blockieren: Ordner `vorlagen/offen/<nr>-…` eines offenen Issues ohne Karte in *Wartet auf dich* (ob etwas in diesem Zug vorgelegt wurde, ist nicht sicher erkennbar; neue Ordner setzt der Hook selbst), Ordner eines geschlossenen Issues („vorlegen oder nach dem Urteil löschen“), Ordner, dessen Nummer kein Issue ist, und *In Arbeit* oder *Als Nächstes* mit überschrittenem *Fällig*. Ein offener PR, der nur geschlossene Issues nennt, ist kein Widerspruch: Deren Karten bleiben in *Fertig*. Der Ordner liegt neben `tools/`, sonst `--vorlagen <Pfad>`.

**Hooks** (`.claude/hooks/board.ps1`, Prüfskript ohne Netz: `tools/board-hooks.tests.ps1`). Sie wirken nur in der Hauptsitzung, nicht in Subagenten und nicht in Sitzungen in einem Worktree, und sagen nur bei einem Fehler oder einer Aufgabe etwas (eine Zeile, höchstens 300 Zeichen).

| Ereignis | Wirkung |
| --- | --- |
| Leitung startet eine Sitzung (`Agent`) | ohne Issue-Nummer blockiert (frei: `Explore`, `Plan`, `claude-code-guide`, `web-fetch`, `fork`); außer bei `reviewer` und `tester` geht die Karte aus *Backlog* oder *Als Nächstes* auf *In Arbeit* (*Prüfung* und *Wartet auf dich* bleiben) |
| neuer Ordner `vorlagen/offen/<nr>-…` (bemerkt beim nächsten Befehl, bei der nächsten Nachricht oder am Zugende) | *Wartet auf dich* |
| `gh pr create`, `gh pr merge`, `gh issue close` | *Prüfung*, nach dem Merge *Fertig* |
| Nachricht des Menschen | eine Zeile mit den Karten aus *Wartet auf dich* |
| Zug beenden (`Stop`) | blockiert bei einem Widerspruch wie oben (ohne die Hinweise), denselben je Zug nur einmal; ohne Netz lässt er durch und sagt es |

Den Merge durch Auto-Merge und die Befehle von Subagenten sieht kein Hook; das fängt die Prüfung am Zugende. *Wartet auf dich* überschreiben weder ein offener PR noch ein Sitzungsstart; das löst die Leitung.

Liest `gh` eine Liste nur zum Teil (Obergrenze 5000 Einträge), bricht das Skript ab, statt weiterzurechnen (Exitcode 2). Scheitert ein einzelnes Schreiben, laufen die übrigen weiter (Exitcode 1). Prüfskript ohne Netz: `python tools/board.tests.py`.
