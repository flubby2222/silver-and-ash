# Qualitätsbericht: CRAP-Score für Core

Je QC-Runde ein kurzer Bericht, der zeigt, wo `SilverAndAsh.Core` riskant zu ändern ist. Er ist eine **Landkarte** für Aufräum-Issues und ein **Verlauf** über die Runden – **keine Schranke**: kein CI-Schritt, kein Commit-Status, keine Pflicht je PR (#320).

## Die Formel

CRAP (*Change Risk Anti-Patterns*) verbindet je Methode die zyklomatische Komplexität *K* (Zahl der Wege durch die Methode) mit ihrer Testabdeckung *A* (0 bis 1): **CRAP = K² × (1 − A)³ + K**. Eine voll abgedeckte Methode hat also genau ihre Komplexität als Score; jede ungetestete Zeile in verzweigtem Code treibt ihn steil nach oben, und über 30 gilt eine Methode üblicherweise als riskant.

*A* ist hier die **Zeilenabdeckung** der Methode, wie ReportGenerator sie verwendet. Die Spalte „CRAP Zweige“ setzt zusätzlich die Zweigabdeckung ein – strenger, weil auch ein nie genommenes `else` zählt.

## Bericht erzeugen

Aus dem Repository (einmalig vorher `dotnet tool restore`, das Skript macht es auch selbst):

```bash
python tools/crap-report.py
```

Das Skript

1. lässt die Tests von `SilverAndAsh.Core.Tests` einmal mit Coverlet laufen (Debug, dauert seit Dezember 2026 rund 50 Minuten, siehe *Dauer des Testlaufs* unten),
2. rechnet aus der Cobertura-Datei je Methode Komplexität, Abdeckung und Score,
3. lässt ReportGenerator auf dieselbe Datei los und vergleicht dessen Scores mit den eigenen (Zeile „Gegenprobe“ im Kopf),
4. schreibt `docs/qualitaet/crap-<datum>.md` und vergleicht mit dem neuesten älteren Bericht `crap-*.md` im selben Ordner wie die Ausgabedatei.

Zwischendateien liegen in `tmp/t/silverash-crap-*` des eigenen Arbeitsordners (Issue #1563) und werden danach gelöscht, auch nach einem Fehler, Strg+C, Strg+Untbr oder SIGTERM (Issue #749); halten noch endende Testprozesse Dateien fest, versucht das Skript es ein paar Sekunden lang und nennt sonst den Ordner. Nur ein hart beendeter Prozess (Task-Manager, `taskkill /F`) kann nicht aufräumen. `--keep` behält den Ordner, z. B. für den HTML-Bericht von ReportGenerator. Weitere Schalter: `--out <datei>`, `--date <JJJJ-MM-TT>` (nur ISO-Datum), `--coverage <cobertura.xml>` (ohne neuen Testlauf) und `--no-check` (ohne ReportGenerator-Gegenprobe). Ungültige Werte für `--out` und `--date` und fehlende Werkzeuge meldet das Skript mit einem Satz, bevor es die Tests startet. Zwei Läufe auf demselben Stand ergeben dieselbe Datei.

### Eine einzelne Methode

`--method` gibt den Wert einer Methode aus, auch unter der Schwelle 10, ab der der Datenblock des Berichts sie führt, und schreibt keinen Bericht (Issue #749). Der Name ist der der Methode (`Tick`), mit Klasse (`GameWorld.Tick`) oder mit Namensraum; Überladungen, Lambdas und lokale Funktionen der Methode kommen mit. Mit einer vorhandenen Abdeckungsdatei dauert das Sekunden, ohne sie läuft erst der ganze Testlauf:

```bash
python tools/crap-report.py --keep                  # einmal: Bericht, der Ordner bleibt und wird genannt
python tools/crap-report.py --coverage <Ordner>/tests/<guid>/coverage.cobertura.xml --method GameWorld.Tick
```

Die Tests in `tests/SilverAndAsh.Core.Tests/CrapReportScriptTests.cs` laufen in der CI mit: Sie schreiben mit `--coverage` und `--no-check` zwei Berichte hintereinander und prüfen den Vergleich, `--method` und das Aufräumen nach einem Signal, ohne den langen Abdeckungslauf.

Der normale `dotnet test` misst **keine** Abdeckung; Coverlet sammelt nur, wenn das Skript `--collect "XPlat Code Coverage"` übergibt.

### Dauer des Testlaufs

Bis zum Bericht vom 2026-12-01 dauerte der Lauf 3 bis 12 Minuten. Seit den Dauerlauf-Tests aus #987 (2026-12-08) dauert der ganze Schritt rund 50 Minuten; in der QC-Runde vom 2026-12-14 scheiterte der Bericht deshalb dreimal an Zeitgrenzen (#1157). Gemessen am 2026-12-14 auf ruhigem Rechner:

- Die Core-Tests brauchen im Debug-Build auch **ohne** Abdeckung 26 Minuten. Davon bestimmt eine Klasse die Dauer: `EnemyMinimumDistanceTests` mit 1586 s, weil ihre sieben Durchläufe nacheinander laufen (im Release-Build 190 s; die CI baut in Release und merkt davon nichts).
- Ein Lauf im Release-Build hilft dem Bericht nicht: Mit Abdeckung dauerte er 38 Minuten, und der Compiler legt dort weniger Messpunkte an (14 502 statt rund 19 000 Zeilen), die Zahlen wären mit früheren Berichten nicht vergleichbar. Der Bericht bleibt deshalb bei Debug.
- Coverlet läuft mit `SingleHit`: Eine Zeile wird einmal markiert statt bei jedem Durchlauf gezählt. Der Bericht fragt nur „erreicht oder nicht“, die Zahlen bleiben gleich (an zwei Testklassen verglichen: gleiche Abdeckung, 136 s statt 211 s; ohne Abdeckung 75 s).
- Zwei ganze Läufe des Berichts hintereinander (mit `SingleHit`, Quellstand 826c839e) brauchten 55 min 14 s und 51 min 53 s und lieferten denselben Bericht. Unter Last dauert es länger (28.12.2026: 5959 s). Die Zeitgrenze des CRAP-Schritts in `tools/qc-runde.ps1` steht deshalb auf 14400 s (seit #1769, vorher 5400 s).
- Ursache des Unterschieds (gemessen, #1161): Es ist kein Debug-Code im Spiel, sondern der nicht optimierende Compiler und JIT im Debug-Build von `Core` (kaum Inlining, `System.Numerics`-Operatoren als echte Aufrufe). Beleg: ein Test aus `EnemyMinimumDistanceTests` brauchte mit Debug-Tests und Debug-`Core` 9 s, mit Debug-Tests und der Release-`Core.dll` 5 s, im ganzen Release-Build ebenfalls 5 s. Ein Eingriff im Spielcode brächte hier nichts; `Optimize` im Debug-Build von `Core` anzuschalten würde die Abdeckungszahlen unvergleichbar machen (siehe oben).
- `EnemyMinimumDistanceTests` startet seine sieben Läufe seit #1161 nebeneinander statt nacheinander (gleiche 13 Testfälle und Prüfungen). Ganze Klasse im Debug-Build: 493 s statt 1586 s, gemessen am 2026-12-14 auf einem Rechner, auf dem eine fremde Sitzung gleichzeitig testete.
- Gemeinsame Hilfsklasse `SharedRuns` (Tests von `Core`, #1161): Fälle, die teure Läufe teilen, starten alle Läufe beim ersten Zugriff als eigene Tasks auf dem Standard-Scheduler. `EnemyMinimumDistanceTests`, `FirstPersonReachTests` (205 s statt 386 s) und `BossLootSweepTests` (57 s statt 132 s) nutzen sie; Zahl der Testfälle und alle Kennzahlen der Läufe sind gleich geblieben. Im Debug-Build bleibt `EnemyMinimumDistanceTests` mit rund 8 Minuten die längste Klasse; der längste einzelne Lauf (`WalkAndDashOnce`) dauert dort etwa 5,5 Minuten und lässt sich nur durch weniger Arbeit verkürzen.
- Unter Stryker laufen diese Läufe nacheinander (jeder, wenn ein Fall ihn braucht): Stryker ordnet einen Treffer dem Test zu, der gerade läuft, und ein Lauf, auf den ein Fall nur wartet, würde dem Fall zugerechnet, der ihn gestartet hat. Der Schalter ist die Umgebungsvariable `SILVERANDASH_SEQUENTIAL_RUNS`, die `tools/stryker.ps1` setzt (gemessen mit Stryker.NET 5.2: Alle Testprozesse erben sie). Die Variable `STRYKER_MUTANT_ID_CONTROL_VAR` kam im Testprozess nicht an (gemessen mit einem Testprojekt, das beim Lauf alle Umgebungsvariablen aufschrieb), taugt hier also nicht zur Erkennung.
- Zweiter Durchgang (#1161, gemessen am 2027-01-01/02 auf belastetem Rechner mit `xUnit.MaxParallelThreads=2`): Im Debug-Build bestimmen die Läufe der Bots die Dauer, `FightRetreatTests` (1335 s, ein einziger Test), `EnemyMinimumDistanceTests` (1164 s), `FightBotTests` (853 s), `AttackTallyTests` (627 s) und `BossLootSweepTests` (619 s). Seitdem fahren die drei Wiederholungs-Tests der Kampfläufe Lauf und Wiederholung nebeneinander (`SharedRuns.Twice`), und die zwei langen Tests neben `EnemyMinimumDistanceTests`, die keinen geteilten Lauf brauchen, haben eigene Klassen (`EnemyMinimumDistanceOutOfReachTests`, `EnemyMinimumDistanceInTheWayTests`). Nur die betroffenen Klassen, vorher und nachher direkt hintereinander: im Release-Build 275 s → 199 s, Speicherspitze des Testprozesses unverändert (577 bis 591 MB); im Debug-Build 2966 s → 1721 s, dort war der Rechner beim zweiten Lauf weniger belastet (97 % → 67 %). Die drei Wiederholungs-Tests allein, Release, zweimal abwechselnd: 152 und 119 s → 85 und 70 s. Der ganze Lauf ist damit noch nicht neu gemessen; ob er unter 12 Minuten bleibt, ist offen (QC 2027-01-11).
- Noch offen: `PhotoSceneTests` (122 s, über 800 kleine Fälle, nur fünf Fälle über 5 s), `LootRulesTests` (96 s) und `EmergenceTests` (134 s) bestehen aus einzelnen schweren Fakten, die sich mit `SharedRuns` nebeneinander starten ließen, aber erst nach Umbau ihrer Rümpfe.
- Messung am 2026-12-15 (Quellstand nach #1171, Debug, 7242 Tests, Rechner nebenbei von anderen Sitzungen genutzt, deshalb schwanken ganze Läufe um mehrere Minuten): ganzer Lauf 13 min 12 s. Verteilung: Die ersten sechs bis acht Minuten sind alle zwölf Prozessoren belegt, danach läuft nur noch `EnemyMinimumDistanceTests` allein zu Ende (im ganzen Lauf bis zu 700 s statt der 330 s, die ihr längster Lauf allein braucht, weil alle Läufe sich die Prozessoren teilen). Die Zeit steckt also in der Summe der Arbeit, nicht in einem Warten. Versucht und nicht übernommen (Messzeitraum 2026-12-15): die langen Klassen per `ITestCollectionOrderer` zuerst starten (12 min 36 s, also kein Unterschied gegenüber 13 min 12 s innerhalb der Schwankung; ein Lauf zwischendurch brauchte wegen fremder Last 16 min 39 s) und zusätzlich 24 statt 12 Klassen gleichzeitig (13 min 30 s). Die Unter-12-Minuten-Marke aus #1161 erreicht man damit nicht; offen bleiben der Optimierungsschalter für `Core` im Debug-Build (Release braucht rund 8 Minuten, ändert aber die Abdeckungszahlen) und doppelte `LootReport.Run`-Läufe über mehrere Klassen (`LootRulesTests`, `LootGuaranteeTests`, `LootReportTests`). Auswertung einer trx-Datei: `python tools/testlauf-dauer.py <datei>.trx` (längste Klassen und Tests, Start und Ende der langen Tests, gleichzeitig laufende Tests je Minute).

## Bericht lesen

- **Kopf:** Commit, Werkzeug-Versionen, Gesamtabdeckung (Zeilen und Zweige), Zahl der Methoden und wie viele über 30 liegen.
- **Die 20 höchsten Scores:** Ist *CRAP* ≈ *Komplexität*, ist die Methode voll durchlaufen – das Risiko ist ihre Größe, nicht fehlende Tests. Liegt *CRAP* deutlich über der Komplexität, fehlen Tests für einen Teil der Wege. Liegt *CRAP Zweige* weit über *CRAP*, sind die Zeilen zwar durchlaufen, aber einzelne Bedingungen nie in beide Richtungen.
- **Summen je Namensraum:** Methoden, Anzahl über 30, höchster Score.
- **Vergleich:** Änderung der Kopfzahlen und Namensräume zum vorigen Bericht; Δ in der Tabelle je Methode. Der Datenblock am Ende (HTML-Kommentar) ist für diesen Vergleich da und wird nicht von Hand bearbeitet.

## Was ausgenommen ist

- **Generierter Code:** alles mit `[GeneratedCode]` und alles aus `obj/` (z. B. die Regex-Quellgeneratoren). Das ist nicht unser Code.
- **Auto-Properties** (`SkipAutoProps`): Getter und Setter ohne eigenen Rumpf, wie in Records und Balancing-Klassen, haben keine Logik.
- Vom Compiler erzeugte Record-Methoden (`Equals`, `GetHashCode`, `ToString`) meldet Coverlet von sich aus nicht.

Lambdas und lokale Funktionen stehen als eigene Einträge da (`Build › Carve`), Iteratoren als `Name (Iterator)`. Haben zwei Methoden denselben Namen und dieselbe Signatur (z. B. gleichnamige Lambdas aus verschiedenen Closures), bekommt die zweite den Zusatz ` #2` (nach Zeilennummer sortiert), damit sie im Datenblock nicht die erste überschreibt.

## Grenzen

- **Abdeckung heißt nur „durchlaufen“, nicht „geprüft“.** Ein Test, der eine Methode aufruft und nichts prüft, macht sie grün. Die Gegenproben der Reviewer (Code kurz kaputt machen, der Test muss rot werden) bleiben das schärfere Mittel.
- **Die Komplexität kommt aus dem kompilierten Code**, nicht aus dem Quelltext: `?.`, `??`, `switch`-Ausdrücke und Musterabfragen zählen als Zweige. Ein großer `switch` über eine Aufzählung hat so schnell Komplexität 50 bis 100, ohne schwer verständlich zu sein.
- **`SilverAndAsh.Game` wird nicht gemessen** – es hat keine Tests (Fenster, Grafikkarte) und enthält nach der Architektur keine Spielregeln.
- **Der Score ist keine Schranke.** Er zeigt, wo sich ein genauerer Blick lohnt; was daraus folgt, entscheidet die Leitung als Issue.

## Werkzeuge

Beide hat der Mensch am 2026-11-18 freigegeben:

- **coverlet.collector** (NuGet-Paket im Testprojekt) – misst beim Testlauf, welche Zeilen und Zweige durchlaufen werden, und schreibt eine Cobertura-Datei mit Komplexität je Methode.
- **ReportGenerator** (lokales .NET-Werkzeug, `dotnet-tools.json` im Wurzelordner) – rechnet daraus CRAP-Scores und Risk Hotspots. Maschinenlesbar mit Score für jede Methode ist nur sein Berichtstyp `Xml` (eine Datei je Klasse, Score auf ganze Zahlen gerundet). `JsonSummary` und `XmlSummary` enthalten nur Abdeckung je Klasse; `MarkdownSummary` listet Risk Hotspots, aber nur oberhalb der Schwellen (Komplexität 15, CRAP 30), ganzzahlig und in Version 5.5.12 ohne Zeilenumbrüche zwischen den Tabellenzeilen. Deshalb rechnet das Skript selbst und nutzt ReportGenerator als Gegenprobe.

## Architektur-Durchsicht

Zu jeder großen QC-Runde (Ende eines Meilensteins und nach Kalender) liest eine **frische Sitzung** `SilverAndAsh.Core` und `SilverAndAsh.Game` quer und schreibt `docs/qualitaet/architektur-<datum>.md` (Issue #328). Sie ergänzt den CRAP-Bericht: Der zeigt große und schlecht getestete Methoden, die Durchsicht zeigt, ob zwei Stellen dasselbe verschieden lösen oder ob eine Regel verletzt wird.

- **Ablauf:** Er steht in [`.claude/skills/architektur-durchsicht/SKILL.md`](../../.claude/skills/architektur-durchsicht/SKILL.md). Geliefert wird beides: die Befundliste hier als Protokoll und dazu für den Menschen ein Bildbericht mit höchstens fünf Kandidaten außerhalb des Repositorys.
- **Gesucht wird nach:** Abweichungen von den ADRs und den Architektur-Regeln in `CLAUDE.md` (Raylib in `Core`, Spielregeln in `Game`, veränderlicher `static`-Zustand, Zufall ohne Seed, „der Spieler“ statt „ein Spieler“, Zustandsänderung am Tick vorbei, Balancing-Zahlen im Code, Klang und Effekte nicht über Ereignisse), Doppelungen und großen Methoden, an die Fälle angehängt werden.
- **Form des Protokolls:** höchstens zehn Befunde, wichtigste zuerst, jeder mit Datei:Zeile, einem Satz Beleg und Einstufung (Fehler, Risiko für Coop, Aufräumen); dazu der Stand der früheren Befunde und was unauffällig war.
- **Grenzen:** Die Sitzung ändert keinen Code und legt keine Issues an, sie schlägt nur welche vor. Was nicht am Code nachgeprüft ist, steht nicht im Bericht. Sie ist wie der CRAP-Bericht keine Schranke für einzelne PRs.

## Abnahme-Protokoll vor dem Release

Vor jedem Release führt die Leitung `powershell -ExecutionPolicy Bypass -File tools/abnahmen-pruefen.ps1` aus; es listet die Urteile des Menschen aus [docs/design/abnahmen.md](../design/abnahmen.md), die noch nicht eingebaut oder ungeklärt sind, und bricht bei Zeilen ohne Quelle oder ohne Eintrag in „Eingebaut in“ ab. Es ist keine Schranke für einzelne PRs.

## QC-Runden nach Kalender

Seit [ADR 0014](../entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md) läuft die QC nach Kalender: eine **leichte Runde** alle zwei Wochen montags (nur Skripte: CRAP-Bericht, `dotnet list package --vulnerable`, `tools/abnahmen-pruefen.ps1`, Bestandsprüfer für Modelle, Überschneidungs-Prüfer für offene PRs) und ab 2027-01-11 als jede zweite Runde eine **große Runde**, dazu am Ende eines Meilensteins (zusätzlich Architektur-Durchsicht, Stryker-Teillauf, Gelerntes-Notizen verdichten). Raster: 2026-12-14 leicht, 2026-12-28 leicht, 2027-01-11 groß, 2027-01-25 leicht, 2027-02-08 groß.

- **Die leichte Runde ist ein Befehl:** `powershell -NoProfile -ExecutionPolicy Bypass -File tools/qc-runde.ps1` (Schalter `-Datum`, `-Ausgabe`, `-Repo`, `-Zeitgrenze`, `-ZeitgrenzeCrap`; Issue #1122). Das Skript ruft die vorhandenen Werkzeuge auf (CRAP-Bericht, `dotnet list package --vulnerable`, `tools/abnahmen-pruefen.ps1`, `tools/models/bestand.py`, `tools/pr-ueberschneidung.ps1`, `tools/leere-temp-ordner.ps1` ohne Löschschalter, `tools/arbeitskopien.py` ohne Entfernen-Schalter und nur mit Zahlen; Issue #1703), schreibt `qc-<datum>.md` samt `crap-<datum>.md` und `modelle-<datum>.md` in diesen Ordner und gibt die Kennzahlen als fertige Zeile für [verlauf.md](verlauf.md) aus (die Leitung prüft und trägt sie selbst ein). Ein gescheiterter Schritt steht als gescheitert im Protokoll, die übrigen laufen weiter; Befunde der Werkzeuge (verwundbares Paket, Dateien in zwei PRs, offene Urteile) sind keine gescheiterten Schritte. Das Protokoll hat oben den Platzhalter „Was aus der Verbesserung der letzten Runde wurde“ und unten „Verbesserung bis zur nächsten Runde“; beide füllt die Leitung aus. Jeder Schritt läuft als eigener Prozess im Repository-Wurzelordner, egal von wo man startet, mit Zeitgrenze (Standard 300 s, für den CRAP-Schritt 14400 s): Überschreitet er sie, beendet das Skript nur den Prozessbaum dieses Schritts und vermerkt ihn als gescheitert (Zeitgrenze). Der CRAP-Schritt steht zuletzt; er führt die Core-Tests mit Abdeckung aus (rund 50 Minuten) und holt bei Bedarf ReportGenerator über `dotnet tool restore` aus NuGet. Die Zeitgrenze beendet den Schritt hart; danach kann sein Arbeitsordner `tmp/t/silverash-crap-*` liegen bleiben. Stryker gehört nicht dazu. Prüfskript: `tools/qc-runde.tests.ps1`.
- **Jede Runde beginnt mit einer Datensicherung** (Issue #1155, Auftrag vom 2026-12-14): Der erste Schritt ruft `tools/datensicherung.ps1`. Es legt in `G:\Backup-SilverAndAsh` (andere Platte als das Projekt; Schalter `-Ziel`) einen neuen Ordner mit Datum an, darin `silver-and-ash.bundle` (ein `git bundle` aller Branches und Tags: eine Datei, aus der sich das Repository wiederherstellen lässt) und eine Kopie des Obsidian-Vaults. Seit Issue #1167 gehört dazu, was nur auf GitHub oder nur im Benutzerordner liegt: im Unterordner `GitHub` alle Issues und Pull Requests mit Kommentaren und Reviews, Labels, Meilensteine, das Board (Karten mit Spalte und Datumsfeldern) und die Regeln von `main` als JSON (nur lesend per `gh`, seitenweise; `zaehlung.txt` vergleicht die gesicherten Zahlen mit denen von GitHub, bei Abweichung gilt der Teil als gescheitert), `Werkzeug-Versionen.txt` (.NET SDK, Git, GitHub CLI, Blender, Python, lokale dotnet-Werkzeuge), `Claude-persoenlich` (aus `%USERPROFILE%\.claude` nur `skills`, `agents`, `commands`, `settings.json`, `keybindings.json`, `CLAUDE.md`; nie Gesprächsverläufe, Caches, Plugins und nichts mit `credential`, `token`, `secret`, `key`, `auth`, `password`, `.env`, `.netrc`, `.ssh`, `id_*` oder `*.pem` im Namen, gleich in welcher Groß-/Kleinschreibung; Werte in `env`-Blöcken von `settings.json` und `settings.local.json` ersetzt das Skript durch `<entfernt>`; geschrieben wird immer das bereinigte Objekt, nie der Originaltext, auch bei doppeltem `env`-Block (jede `*.json`-Datei in den Teilen bekommt dieselbe Behandlung), eine Datei mit schlüsselähnlichem Text (`sk-`, `ghp_`, `github_pat_`, `xox`, `AKIA`, `-----BEGIN`) oder eine nicht als JSON lesbare Einstellung lässt es weg und nennt nur ihren Dateinamen, die Zeile heißt dann `MIT AUSLASSUNGEN`; **Links (Junction, Symlink) folgt es nie**, es zählt und nennt sie, bei Erreichen der Tiefengrenze scheitert der Teil) `Skills-agents` (der Ordner `%USERPROFILE%\.agents\skills`, auf den die Skill-Links im Claude-Ordner zeigen; Schalter `-SkillsOrdner`; gleiche Filter wie für den Claude-Ordner: Namensfilter, Schlüssel-Muster, `env`-Werte, Links nie gefolgt; die Zeile nennt die Zahl der gesicherten Skills) und `Repository-lokal` (die nicht eingecheckte `.claude\settings.local.json`). Schalter `-OhneGitHub` und `-OhnePersoenlich`; scheitert ein Teil, nennt die Ausgabe ihn, endet mit Exitcode 1, und die übrigen Teile bleiben geschrieben. Es lädt nichts hoch und überschreibt nichts; **liegt das Ziel in einer Quelle oder ist es eine** (Vault, Repository, Claude-Ordner, Skills-Ordner; Links werden zuerst aufgelöst, auch ein Ziel, das über eine Junction in eine Quelle führt; 8.3-Kurznamen wie `REPOSI~1` setzt das System in den langen Namen um, für Quellen und Ziel; zusätzlich vergleicht das Skript jeden vorhandenen Ordner auf dem Weg vom Ziel zur Wurzel mit jeder Quelle nach **Identität** (Seriennummer des Laufwerks plus Datei-Kennung), das fängt auch `subst`- und gemappte Laufwerke, Mount-Ordner und jede andere Schreibweise; lässt sich die Identität eines vorhandenen Ordners nicht bestimmen, bricht es mit Exitcode 2 ab; ein Pfadteil des Ziels mit Leerzeichen oder Punkt am Ende ebenso), bricht es vor dem ersten Schreiben mit Exitcode 2 ab; ein Ziel ohne Laufwerksbuchstaben (UNC `\\Rechner\Freigabe`, `\\?\`, `\\.\`) weist es mit Exitcode 2 ab und nennt nur die Rolle der Quelle, sonst würde `robocopy` das Ziel endlos in sich selbst kopieren (Issue #1184; gibt es auch den Ausweich-Ordner `<datum>-<uhrzeit>` schon, bricht es ab). Es entfernt nur die eigene Teilkopie des gerade laufenden Teils, wenn dieser abbricht oder ein Schlüssel-Muster fand (kann es sie nicht entfernen, steht „Teilkopie konnte NICHT entfernt werden“ mit dem Ordner in der Ausgabe); frühere Stände und fertige Teile fasst es nie an, alte Stände räumt nur der Mensch weg.
  **Nur Zahlen im Protokoll:** Die Zeile `Sicherung ok: …` nennt nur Zahlen (kopiert, ausgelassen nach Namensfilter, Links und Schlüssel-Muster, bereinigte Dateien), keine Dateinamen und keine Pfade. Die Namen stehen in eigenen Zeilen davor („… im Einzelnen (nur Namen, nie Inhalte)“) und damit nur im Fenster. Die QC-Runde ruft die Sicherung mit `-NurZahlen` auf: Dann entfallen diese Namenszeilen, Fehlertexte nennen weder Pfade aus dem Benutzerordner noch Dateinamen, und nichts davon gelangt in das eingecheckte `qc-<datum>.md`. Nicht gesichert sind Dateien, die nicht committet sind. Fehlt der Claude-Ordner, scheitert nur dieser Teil (Exitcode 1), das Repository ist trotzdem gesichert. Fehlt das Laufwerk, steht der Schritt als gescheitert im Protokoll. Schalter der Runde: `-SicherungsZiel`, `-OhneSicherung` (für Probeläufe). Prüfskript: `tools/datensicherung.tests.ps1`.
  **Kopierstellen und ihre Bereinigung** (Issue #1179): Jede Stelle, an der das Skript Dateien aus dem Benutzerordner oder dem Vault kopiert, und was dort geschieht. Eine bereinigte JSON-Datei wird neu und kompakt geschrieben und ist daher nicht mehr Byte für Byte das Original.

  | Stelle | Dateien | Behandlung |
  |---|---|---|
  | `Copy-Gefiltert` (Unterordner von `.claude`, `Skills-agents`) | Name endet genau auf `.json` (jede Groß-/Kleinschreibung, auch `.JSON`) | bereinigt über `Convert-Settings` (`env`-Werte und Felder mit Namen wie `apiKey`, `token`, `secret`, `password` durch `<entfernt>`); nicht lesbar: weggelassen und gezählt |
  | `Copy-Gefiltert` | jeder andere Name mit `.json` darin (`.jsonl`, `.json~`, `.json_bak`, `.json-alt`, `.jsonc`, `.json5`, `.json.bak`, auch in Großbuchstaben) | nicht kopiert, weggelassen und gezählt |
  | `Copy-Gefiltert` | alle übrigen Dateien | unverändert, danach Prüfung der Kopie auf Schlüssel-Muster (`Test-Kopie`) |
  | `Save-Persoenlich`, Einzeldateien | `settings.json`, `keybindings.json` | bereinigt über `Save-Settings` |
  | `Save-Persoenlich` | `CLAUDE.md` | unverändert, Prüfung der Kopie |
  | `Save-Lokal` | `settings.local.json` des Repositorys | bereinigt über `Save-Settings` |
  | Vault, `robocopy` (1) | der ganze Vault außer jedem Ordner, in dessen Namen `obsidian` vorkommt (`.obsidian`, `.obsidian.bak`, `.obsidian-alt`, `obsidian`; auf jeder Tiefe, auch verschachtelte Vaults) | unverändert (die Notizen bleiben, wie sie sind); Links (Junctions, Symlinks) werden nie gefolgt (`/XJ`), nicht gesichert und gezählt |
  | Vault, `robocopy` (2) | jeder dieser Ordner ohne jede Datei mit `*.json*` im Namen | zunächst unverändert (Links auch hier nicht gefolgt); danach prüft das Skript jede kopierte Datei (nächste Zeilen) |
  | Vault, jeder dieser Ordner, Dateien ohne `.json` im Namen (`main.js`, `.env`, `secrets.txt`, Snippets) | jede Datei | Namensfilter auf Dateiname und jeden Ordnernamen darüber (Ausnahme `hotkeys.json`): Treffer wird aus der Kopie entfernt und gezählt (`N Namensfilter`); sonst Prüfung auf Schlüssel-Muster, Treffer wird entfernt und gezählt (`MIT AUSLASSUNGEN: N Dateien mit Schluessel-Muster`) |
  | Vault, jedes `.obsidian`, JSON | Name endet genau auf `.json`, nicht unter `plugins\` | bereinigt über `Save-Settings`; nicht lesbar oder mit Schlüssel-Muster: weggelassen und gezählt; Namensfilter (Ausnahme `hotkeys.json`): weggelassen und gezählt |
  | Vault, jedes `.obsidian\plugins` | jede Datei mit `.json` im Namen (`data.json`, `manifest.json`, ...) | nicht kopiert, weggelassen und gezählt |
  | Vault, jedes `.obsidian` | jeder andere Name mit `.json` darin (`.jsonl`, `.json~`, ...) | nicht kopiert, weggelassen und gezählt |
  | GitHub, `git bundle`, Werkzeug-Versionen | Ausgabe von `gh` und `git` | nicht nötig, enthält keine Anmeldedaten |

  **Warum so für den Vault:** Plugins legen ihre Einstellungen und Zugangsschlüssel in `.obsidian\plugins\<name>\data.json` ab. Diese Dateien wegzulassen ist der einfachste sichere Weg; die Plugins lassen sich aus `community-plugins.json` neu installieren, ihre Einstellungen gehen verloren. Die übrigen JSON-Dateien von `.obsidian` (`app.json`, `hotkeys.json`, `workspace.json` und so weiter) bleiben für eine Wiederherstellung nützlich und laufen deshalb durch dieselbe, schon geprüfte Bereinigung wie `settings.json`. Die Zeile `Vault N Dateien` nennt dazu in Klammern nur Zahlen (weggelassen, nicht lesbar oder mit Schlüssel-Muster, bereinigt, Namensfilter, Dateien mit Schlüssel-Muster); die Namen, auch die der nicht gefolgten Links, stehen nur im Fenster. Text-Werte (und Listen oder Objekte) von Feldern mit Namen wie `apiKey`, `api key`, `access_key`, `token`, `secret`, `password`, `pwd`, `passphrase`, `pat`/`…Pat`, `credential`, `cookie`, `auth…` (nicht `author`) oder mit der Endung `Key` (`openaiKey`) ersetzt die Bereinigung auf jeder Tiefe durch `<entfernt>`; Zahlen und `true`/`false` bleiben (`maxTokens`). Ein Feld, das nur `key` heißt, bleibt: Obsidians `hotkeys.json` trägt darin die Taste. Scheitert der Vault-Teil (robocopy oder Zählung), entfernt das Skript die Vault-Kopie wieder, im Ziel bleibt nichts Ungeprüftes. Relative Pfade in `-Ziel`, `-Vault`, `-ClaudeOrdner` und `-SkillsOrdner` löst es gegen den aktuellen Ordner auf. Bekannte Grenzen: Ein Schlüssel in einem Feld, dessen Name nicht nach Geheimnis klingt, und ohne bekanntes Muster erkennt das Skript nicht, auch nicht in den Dateien dieser Ordner; ein Ordner, dessen Name `obsidian` nicht enthält, gilt als gewöhnlicher Teil des Vaults und geht unverändert in die Sicherung; umgekehrt laufen auch Notizordner mit `obsidian` im Namen durch die Filter (Notizen wie `Hotkeys.md` fehlen dann, gezählt unter „.obsidian: N Namensfilter“); JSON, das als Text in einem Feld steckt, und Text-Listen auf oberster Ebene prüft die Bereinigung nicht. **Probe:** `tools/datensicherung-probe.ps1 -Fall Selbstkopie|Ordnername|RoheDatei|Feld|Pfadformen|Subst` baut je einen Fall aus Attrappen in einem neuen Temp-Ordner und sagt `OK`, `LECK` oder `TIMEOUT` (Gegenprobe: dasselbe mit einer Skript-Kopie ohne den Schutz, `-Skript`; `Pfadformen` und `Subst` brauchen keine Endlos-Kopie und dauern je Fall wenige Sekunden; `Subst` legt ein eigenes `subst`-Laufwerk auf den Temp-Ordner der Probe an und entfernt es am Ende wieder).
  **Wiederherstellen:** `git clone G:\Backup-SilverAndAsh\<datum>\silver-and-ash.bundle D:\Game-neu`, danach `git -C D:\Game-neu remote rename origin sicherung` und `git -C D:\Game-neu remote add origin https://github.com/flubby2222/silver-and-ash.git`. Die Branches der Sicherung stehen dann als `sicherung/<name>` im Klon und bleiben auch nach `git fetch --prune` erhalten; würde man stattdessen nur die Adresse von `origin` umstellen, löschte der nächste `fetch --prune` alle Branches, die es auf GitHub nicht gibt. Den Vault kopiert man aus `<datum>\Obsidian-Gamedev` zurück.
  Die GitHub-Dateien sind ein Archiv zum Nachlesen, GitHub kann sie nicht zurückspielen: jede Datei ist eine Liste von Seiten (`gh --paginate --slurp`), zum Beispiel mit `python -c` oder `jq '.[][] | {number,title,state}' issues-und-prs.json` lesbar; `issues-und-prs.json` enthält auch die Pull Requests (Schlüssel `pull_request`). Die persönliche Einrichtung kopiert man aus `<datum>\Claude-persoenlich` nach `%USERPROFILE%\.claude` zurück, die lokale Einstellung aus `Repository-lokal` nach `<Repository>\.claude`; Anmeldedaten sind nicht gesichert, `claude` fragt danach neu. **Verlinkte Skills:** Auf dem Rechner des Menschen sind die Einträge unter `%USERPROFILE%\.claude\skills` Links auf `%USERPROFILE%\.agents\skills`; da die Sicherung Links nicht folgt, steht ihr Inhalt nicht in `Claude-persoenlich`, sondern in `Skills-agents` (eigener Teil, gleiche Filter, Links darin werden ebenfalls nicht verfolgt). Beim Zurückspielen kommt `Skills-agents` nach `%USERPROFILE%\.agents\skills`, die Links im Claude-Ordner legt der Mensch neu an. Bekannte Grenzen: Schlüssel ohne bekanntes Muster in Feldern, die weder in `env` stehen noch einen Namen wie `apiKey`, `token`, `secret` oder `password` tragen, Hardlinks und Gesprächsverläufe werden nicht erkannt oder gesichert. `Werkzeug-Versionen.txt` sagt, welche Versionen neu zu installieren sind.
- **Jede Runde endet in einer Verbesserung**, die bis zur nächsten Runde umgesetzt ist. Das Protokoll der nächsten Runde beginnt damit, was daraus wurde. Was sonst auffällt und kein Fehler ist, kommt ins Sammel-Issue des Meilensteins.
- **Kennzahlen je Runde** stehen in [verlauf.md](verlauf.md). Sie zeigen, ob die Qualität über die Runden steigt; sie sind Zeiger, keine Ziele.
- **Pakete mit bekannter Sicherheitslücke** bricht schon der Build ab (NuGet-Audit des SDK 10 meldet sie als Warnung, Warnungen sind Fehler). `dotnet list package --vulnerable` in der leichten Runde fängt Lücken, die bekannt werden, während kein PR offen ist.

## Berichte

| Datum | CRAP-Bericht | Architektur-Durchsicht |
|---|---|---|
| 2026-11-18 | [crap-2026-11-18.md](crap-2026-11-18.md) | |
| 2026-11-19 | [crap-2026-11-19.md](crap-2026-11-19.md) | |
| 2026-11-24 | [crap-2026-11-24.md](crap-2026-11-24.md) | |
| 2026-11-30 | [crap-2026-11-30.md](crap-2026-11-30.md) | [architektur-2026-11-30.md](architektur-2026-11-30.md) |
| 2026-12-01 | [crap-2026-12-01.md](crap-2026-12-01.md) | – |
| 2026-12-14 | [crap-2026-12-14.md](crap-2026-12-14.md) | – |

Die Durchsicht vom 2026-11-20 steht als Kommentar im Issue #328.

Modellbestand gegen die Prüflisten der Art Bible (Issue #1118): `python tools/models/bestand.py --out docs/qualitaet/modelle-<datum>.md` misst alle Modelle in `assets/models/` (Dreiecke, Textur, Farben, fremde Farben, geschlossen, HERKUNFT-Eintrag) und markiert Abweichungen von den Richtwerten, ohne abzubrechen. Stand: [modelle-2026-12-10.md](modelle-2026-12-10.md).

## Arbeitsordner und Temp-Ordner aufräumen

Prüfung, Sperre und alle Ursachen stehen in [docs/platte-c.md](../platte-c.md). Damit C: nicht volläuft (Issue #1442): Sitzungen legen Arbeitsdateien im eigenen Arbeitsordner unter `tmp/` ab, `tools/stryker.ps1` leitet TEMP für seinen Lauf dorthin um, und die Skripte unter `tools/` löschen ihren Temp-Ordner selbst. Für das, was trotzdem liegen bleibt, gibt es zwei Skripte (Prüfskript für beide: `tools/pruefordner-aufraeumen.tests.ps1`; es löscht nur in eigenen Probe-Ordnern).

**`tools/pruefordner-aufraeumen.ps1`** findet die Prüfordner von Tester und Reviewer und räumt sie weg. **Sitzungen listen damit nur** (`-DryRun`): Ohne den Schalter löscht es ohne Freigabe, deshalb sperrt `guard-shell.ps1` diesen Aufruf (Issue #1703). Arbeitskopien entfernen sie über `tools/arbeitskopien.py` mit der Freigabe `Entfernen <Nummer>`. `-Root` ist Pflicht und nennt den Ordner, dessen direkte Unterordner angesehen werden, etwa das Scratchpad oder `.claude/worktrees`. Angenommen wird jeder Ordner außer Laufwerks-Stamm, Netzwerkpfad und -laufwerk, `subst`-Laufwerk und allem, was eine Verknüpfung im Pfad hat; ein falsches `-Root` ist also nicht harmlos. Abgelehnt wird auch ein `-Root`, das selbst wie ein Prüfordner heißt oder in einem liegt. Als Prüfordner gelten die Namen `tester-`, `te-`, `wt-rev`, `review-`, `rev`, `rv`, `fotos`, `c`, `p` und `r` mit einer PR-Nummer von 3 bis 5 Ziffern und höchstens einem kurzen Anhang (`c1384`, `p1146`, `r1374g`, `fotos1345`). **Kurznamen** (`fotos`, `c`, `p`, `r`) sehen aus wie Bildgrößen und Jahreszahlen (`p1366`, `fotos-2026`). So ein Ordner geht nur, wenn **jede Datei und Verknüpfung darin in einer geprüften git-Arbeitskopie liegt**. Sonst, auch ganz ohne Arbeitskopie, meldet das Skript ihn nur, mit Anzahl und Größe, und löscht ihn nie; den Rest entfernt man von Hand. Bei den langen Namen (`tester-`, `te-`, `wt-rev`, `review-`, `rev`, `rv`) geht der ganze Ordner wie bisher; die Ausgabe nennt, wie viele Dateien außerhalb von Arbeitskopien lagen. Ein Ordner geht nur, wenn sein PR gemergt oder geschlossen ist und er keine offenen Änderungen, keinen ungepushten Commit, keinen Stash und keine Sperre hat. **Ohne Schalter löscht das Skript diese Prüfordner**; `-DryRun` listet nur. Ordner ohne Prüfordner-Namen werden in einer Zeile gezählt.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pruefordner-aufraeumen.ps1 -Root .claude/worktrees -DryRun
```

Dazu kommen die **Einzelbilder**: `-DryRun` meldet Ordner unter `-Root` mit mindestens 50 durchnummerierten Bildern (`frame-0001.png`, `-MindestBilder`) samt Anzahl und Größe. **Das Skript löscht sie nicht**; sie gehen nur mit, wenn ein Prüfordner als Ganzes geht. Die Suche kann Minuten dauern; der Lauf ohne `-DryRun` sucht deshalb nicht und nennt nur den Befehl zum Melden. Hat C: weniger als 20 GB frei (`-SchwelleGB`, `-Laufwerk`), warnt das Skript und nennt die fünf größten Ordner unter `%TEMP%` (`-TempPfad`); diese Warnung löscht nichts.

**`tools/leere-temp-ordner.ps1`** zählt die leeren Ordner (Namen wie `ab12cd34.x5z`) und die Protokolle `Microsoft.NET.Workload_*.log`, die `dotnet build` und `dotnet test` in `%TEMP%` hinterlassen (Issue #1563). Erst `-Loeschen` entfernt sie: nur leere Ordner und nur Protokolle mit genau diesem Namen, mindestens 24 Stunden alt (`-AlterStunden`; Protokolle nie jünger). Fremde Ordner und Dateien bleiben. Ist `TEMP` auf `tmp/t` umgelenkt, sieht das Skript trotzdem in `%LOCALAPPDATA%\Temp` nach. Die leichte QC-Runde zählt sie mit und löscht nichts.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/leere-temp-ordner.ps1 -Loeschen
```

## Speicherbelegung je Tick

`python -X utf8 tools/belegung.py` zeigt, welche Methoden von `Core` im Kampf wie viele Bytes je Tick anlegen (#661). Was im Tick belegt wird, muss die Speicherbereinigung (*Garbage Collection*) wieder abräumen, und dafür hält sie das Spiel kurz an. Das Skript setzt in einer Kopie von `Core` an den Anfang jeder Methode einen Messpunkt und lässt den Kampf-Bot Räume spielen. Seit #1733 nennt das Skript auch Tick-Dauer, Speicherbereinigung und die zehn größten Ticks. Schalter und Vorgehen für Vorher/Nachher stehen im Kopf des Skripts; dort steht auch, warum man als `--stand` einen festen Commit nennt. Die Prüfsumme in der Ausgabe belegt nebenbei, dass ein Umbau den Spielverlauf nicht geändert hat.

Dass Strahlen und Kollision ohne Speicherbelegung auskommen, auch mit Kisten und Gegnern im Weg, hält `CollisionAllocationTests` fest, im Debug- wie im Release-Build.

# Mutation Testing für Core (Stryker.NET)

Die Abdeckung oben zeigt nur, was ein Test **durchläuft**. Mutation Testing prüft, ob die Tests eine Stelle auch **bemerken**, wenn sie kaputt ist (Issue #494). In jeder großen QC-Runde, neben dem CRAP-Bericht; wie dieser ist es eine **Landkarte, keine Schranke**: kein CI-Schritt, kein Commit-Status, keine Pflicht je PR. Einzige Ausnahme sind PRs der Risikoklasse *hoch* ([ADR 0014](../entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md)): Dort fährt der Tester vor dem Merge einen Teillauf über die geänderten Dateien. Die Gegenprobe von Hand in jedem PR bleibt.

## Was es ist

Stryker.NET verändert den Quelltext von `SilverAndAsh.Core` an vielen Stellen in kleinen Schritten (*Mutanten*: `<` zu `<=`, `+` zu `-`, `&&` zu `||`, eine Anweisung weglassen, ein Rückgabewert negiert) und lässt für jeden Mutanten die Tests laufen. Wird ein Test rot, gilt der Mutant als **getötet** (gut). Bleiben alle Tests grün, hat er **überlebt**: Diese Änderung merkt kein Test. Weitere Zustände: *NoCoverage* (kein Test läuft über die Stelle), *Timeout* (der Lauf kam an die Zeitgrenze, etwa durch eine Endlosschleife; Stryker zählt ihn als getötet, das Skript nicht), *CompileError* (zählt nicht).

**Mutation Score** = getötete ÷ (getötete + Zeitüberschreitungen + überlebte + ohne Abdeckung) in Prozent (so die Tabelle von `tools/stryker.ps1`; Stryker selbst rechnet Zeitüberschreitungen oben mit). Die Schwellen in `tools/stryker/stryker-config.json` (80 gut, 60 knapp) färben nur den Bericht; sie brechen nie einen Lauf ab (`break: 0`).

## Aufruf

Aus dem Repository, Windows PowerShell 5.1 (das Skript macht `dotnet tool restore` selbst):

```powershell
# Teillauf mit Testfilter: eine Datei oder ein Ordner von Core (Glob-Muster, mehrere mit Komma getrennt)
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Mutate "**/Physics/**" -TestFilter "FullyQualifiedName~SilverAndAsh.Core.Tests.Physics"

# Teillauf ohne Testfilter: Vorlauf über die ganze Suite, 9 bis 15 Minuten, bevor der erste Mutant läuft
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Mutate "**/Physics/LineOfSight.cs"

# ganz Core (lang, siehe Dauer)
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1
```

```powershell
# Bloßer Dateiname: wird zu "**/Player.cs"; trifft ein Muster keine Datei, bricht das Skript vor dem Start ab
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Mutate "Player.cs" -TestFilter "FullyQualifiedName~PlayerTickTraceTests"

# Nur Zeilenbereiche einer Datei (Datei:von-bis, mehrere Bereiche mit Komma, mehrere Dateien mit Semikolon)
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Zeilen "Player.cs:700-760,900" -TestFilter "FullyQualifiedName~PlayerCombatTests"

# Nur die Zeilen, die der Branch gegenüber origin/main geändert hat (git diff -U0, nur .cs unter src/SilverAndAsh.Core);
# vorher committen, sonst bricht das Skript ab. Den Testfilter klein halten (wenige Testklassen)
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Geaendert -TestFilter "FullyQualifiedName~PlayerTickTraceTests"
```

`-Zeilen` und `-Geaendert` rechnen Zeilen in die **Zeichen-Spannen** um, die Stryker im Muster erwartet (`**/Player.cs{a..b}{c..d}`, Zählung ab 0, Zeilenumbruch CRLF zählt zwei); Das Ende der Spanne ist exklusiv (der Index des Zeilenumbruchs), und ein Mutant zählt nur, wenn er **ganz** in einer Spanne liegt; ein Mutant über mehrere Zeilen, der nur teilweise im Bereich liegt, wird nicht getestet. Spannen, die sich berühren, werden zusammengefasst. Ein Dateiname in `-Zeilen` muss eindeutig sein (bei zwei Dateien gleichen Namens den Ordner davor, etwa `Gameplay/Player.cs`). `-Geaendert` sieht nur **committete** Änderungen (Diff gegen `origin/main`); liegen in `src/SilverAndAsh.Core` ungespeicherte Änderungen, bricht das Skript ab, weil die Zeilennummern sonst auf anderen Code zeigen würden. Ergibt `-Zeilen` oder `-Geaendert` kein Muster, bricht das Skript ebenfalls ab: Ein Lauf ohne `-m` würde ganz Core mutieren. Am Ende druckt das Skript je Datei getötete, überlebte und nicht abgedeckte Mutanten samt Score aus dem json-Bericht, nur wenn Stryker mit Exit-Code 0 endete und einen neuen Bericht geschrieben hat (der Bericht des vorigen Laufs wird vor dem Start entfernt); sonst steht dort eine Fehlermeldung und das Skript endet mit Exit-Code ungleich 0. Die Spalte „Kompilierfehler“ zählt die **ganze Datei**, nicht die gewählten Zeilen (Stryker markiert Kompilierfehler vor dem Filter). Mit `-Trocken` druckt das Skript nur die Stryker-Argumente und startet nichts. Gemessen am 2026-12-11: `-Zeilen "ActionPriority.cs:55-65"` ergab 6 getestete Mutanten, alle in den Zeilen 58 bis 65 (Zeichen-Spannen bestätigt), Dauer 9,6 Minuten (davon der Vorlauf der Tests). Prüfskript für die Logik (ohne Stryker): `tools/stryker.tests.ps1`.

**Zur Zeile „mutants got status CompileError“ im Protokoll:** Sie zählt über ganz Core (am 2026-12-11 etwa 1074 von 20 057), nicht über die Datei des Laufs. Das sieht bei einem Teillauf wie „alles Kompilierfehler“ aus (Issue #1140), ist es aber nicht: Für `Player.cs` waren es 8 von 522 Mutanten (siehe Messung unten). Die Zahlen je Datei stehen am Ende der Skriptausgabe und in der Tabelle der Konsole.

**Ursache aus #1138 (nachgerechnet):** Der damalige Aufruf war `-Mutate "**/Player.cs{1176..1266}"`, also **Zeilennummern** in einer Stryker-Spanne. Stryker liest die Zahlen als **Zeichen-Positionen**; die Zeichen 1176 bis 1266 liegen im Doc-Kommentar der Zeilen 23 und 24 vor dem Konstruktor (Stand fc89870f). Kein Mutant liegt ganz darin, also filterte Stryker die ganze Datei heraus, und übrig blieb nur die Protokollzeile mit den 1074 Kompilierfehlern über ganz Core. Deshalb rechnet `-Zeilen` Zeilen jetzt selbst in Zeichen um.

(`-ExecutionPolicy Bypass` gilt nur für diesen Aufruf; ohne es verweigert Windows PowerShell auf vielen Rechnern unsignierte Skripte.) Das Skript **lehnt** Werte für `-Mutate` und `-TestFilter` mit Anführungszeichen, Steuerzeichen, Backslash am Ende oder führendem Minus ab (Abbruch mit Fehler, bevor etwas startet): Sonst ließen sich damit eigene Stryker-Optionen einschleusen, etwa ein Dashboard-Bericht. Ein gesetzter `STRYKER_DASHBOARD_API_KEY` wird für den Lauf aus der Umgebung entfernt.

`-TestFilter "<Ausdruck>"` lässt nur passende Tests laufen und macht Teilläufe viel kürzer (siehe Dauer). `-Concurrency <n>` begrenzt die parallelen Test-Prozesse (sinnvoll, wenn nebenbei gearbeitet wird). Nicht in der CI ausführen und nicht, während im selben Ordner Gegenproben laufen: Stryker baut das Projekt neu.

`-OhneLangsame <lauf.trx>` nimmt Tests, die in diesem früheren Testlauf länger als eine Sekunde brauchten (Grenze: `-LangsamAb`), aus dem Filter. Das verkürzt Teilläufe und verhindert falsche Zeitüberschreitungen; Mutanten, die nur ein langsamer Test bemerkt, überleben dann und werden mit `tools/gegenprobe.sh` nachgefahren (#1769).

**Temp-Ordner des Laufs (Issue #1442):** Stryker legt je Lauf rund 33 MB an (`.vstest`). Das Skript setzt deshalb `TEMP`, `TMP` und `TMPDIR` für den Lauf auf einen eigenen Ordner `tmp/stryker-<zufall>` im Arbeitsordner, lässt keine Build-Server weiterlaufen (sie würden den Ordner festhalten) und löscht ihn am Ende, auch nach einem Fehler. Der Bericht unter `StrykerOutput/` bleibt. Wird der PowerShell-Prozess selbst hart beendet, bleibt der Ordner unter `tmp/` liegen, nicht auf C:.

Ein Aufruf baut Core und die Core-Tests (Debug), lässt die Tests einmal ungemutiert laufen und dann je Mutant nur die Tests, die über die Stelle laufen.

## Kleines Testprojekt (`-Klein`, Issue #1836)

Stryker startet je Mutant einen eigenen Testprozess. Im großen Testprojekt braucht er rund 45 s, bevor der erste Test läuft, auch wenn der Filter nur Millisekunden-Tests übrig lässt. Viele Mutanten zählten dadurch als Zeitüberschreitung (PR #1822: 158 von 334). Mit `-Klein` baut das Skript unter `tmp/` ein Testprojekt nur aus den passenden Testdateien und lässt Stryker darauf laufen; je Mutant sind es dann Sekunden. **Für Teilläufe der Normalfall.**

```powershell
# Testdateien wählt das Skript: alle, die einen Typ der mutierten Dateien nennen
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Klein -Mutate "LeapRoom.cs"

# Nur die Testdateien, deren Tests der Filter nennt (der Filter gilt auch im Lauf)
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Klein -Mutate "LeapRoom.cs" -TestFilter "FullyQualifiedName~.LeapRoomTests."

# Testdateien selbst nennen (relativ zu tests/SilverAndAsh.Core.Tests, mehrere mit Komma), zusammen mit -Geaendert
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Klein -Geaendert -TestDateien "Gameplay/CryptWarden*.cs,Presentation/CryptWardenSwing*.cs"

# Nur ansehen, welche Dateien hinein kämen
powershell -NoProfile -ExecutionPolicy Bypass -File tools/stryker.ps1 -Klein -Mutate "LeapRoom.cs" -Trocken
```

- **Auswahl:** `-TestDateien`, sonst die Dateien mit Tests, die `-TestFilter` nennt, sonst alle Testdateien, die einen Typ der mutierten Dateien nennen. Dazu kommen von selbst die Hilfsklassen (jede Datei, die einen dort genannten Typ der oberen Ebene erklärt, bei `partial` alle Teile). Pakete, Verweise und eingebundene Quellen stehen so wie im großen Testprojekt.
- **Baut das kleine Projekt nicht,** bricht das Skript vor Stryker ab; die fehlende Datei mit `-TestDateien` dazunehmen.
- **Große Typen** (`Player`, `GameWorld`) nennt fast jede Testdatei; dort mit `-TestDateien` oder `-TestFilter` eingrenzen, das Skript weist darauf hin.
- **Fehlt ein Test?** Am Ende steht je mutierter Datei, **wie viele Tests** aus wie vielen Klassen darüber liefen (aus der Abdeckung des Berichts), und welche Testdateien des großen Projekts einen Typ dieser Dateien nennen, aber nicht im kleinen sind. Ein Test, der den Typ nie nennt und ihn nur mittelbar benutzt, fällt so nicht auf; dafür ist die Nachfahr-Liste da.

## Fortschritt, Zeitüberschreitungen, Nachfahren

Während des Laufs steht etwa alle 20 s eine Zeile wie `Fortschritt: 23/60 Mutanten (getoetet 18, ueberlebt 3, Zeitgrenze 2) nach 4,5 Minuten`; dazwischen schreibt Stryker je Mutant ein Zeichen (`.` getötet, `S` überlebt, `T` Zeitgrenze). Die Zahlen gelten mit und ohne `-Klein`.

**Zeitüberschreitungen zählen nicht als getötet:** Die Spalte „Score ohne Zeitgrenze“ der Tabelle am Ende rechnet sie nicht mit (die Konsolentabelle von Stryker selbst tut es weiter).

Danach schreibt das Skript alle Überlebenden, Zeitüberschreitungen und Mutanten ohne Abdeckung als Liste nach `tmp/nachfahren-<id>.tsv` und nennt den Aufruf (Git Bash, Arbeitsordner committet):

```bash
tools/gegenprobe.sh --list tmp/nachfahren-1a2b3c4d.tsv
```

Jede Probe baut die Änderung in den echten Code und lässt auf dem **großen** Testprojekt die Testklassen laufen, die einen Typ der mutierten Dateien nennen, dazu die, die **nach ihm oder einem direkten Aufrufer heißen** (`Ghoul` ruft `LeapRoom` auf, also auch `GhoulLeapTests`; eigener Filter: `-NachfahrFilter`; wird er länger als 20 000 Zeichen, laufen alle Tests). Wie viele Klassen es sind, steht über dem Aufruf. Wie `gegenprobe.sh` sagt: `caught` = getötet, `SURVIVED` = überlebt, `aborted` mit `TIMED OUT` = ein Test hängt (Endlosschleife). Jede Probe hat `--timeout 300` (je Test), weil in dem breiten Filter lange Seed-Reihen liegen. Mutanten, aus denen keine eindeutige Probe wird, nennt das Skript zum Nachfahren von Hand.

## Bericht lesen

Der Bericht liegt in `StrykerOutput/reports/` (jeder Lauf überschreibt den vorigen; per `.gitignore` aus dem Repository ausgenommen): `mutation-report.html` (im Browser öffnen; Dateibaum mit Score je Datei, ein Klick auf eine Datei zeigt den Quelltext mit Markierungen) und `mutation-report.json` (maschinenlesbar). Die Konsole zeigt dieselben Zahlen als Tabelle.

- **Survived** zuerst lesen: Jeder überlebende Mutant nennt Datei, Zeile, den Originalausdruck und die Änderung. Frage: Würde ein Spieler den Unterschied bemerken? Dann fehlt ein Test oder er prüft zu schwach. Ändert sich nichts Beobachtbares (*gleichwertiger* Mutant, etwa `<` zu `<=` bei einem Wert, der nie genau die Grenze trifft), ist es kein Fehler.
- **Timeout** (Spalte „Zeitgrenze“) heißt nicht „getötet“: Kein Test wurde rot, der Lauf hat nur zu lange gedauert. Stryker rechnet ihn trotzdem zu seinem Score, die Tabelle des Skripts nicht (#1836), und unter Last überleben viele davon (#661, #1709, #1746). Das Skript listet deshalb nach der Tabelle jede Zeitüberschreitung mit Datei, Zeile, Mutator und dem Text vorher/nachher. Sie stehen auch in der Nachfahr-Liste (#1765).
- **NoCoverage** deckt sich mit der Abdeckung aus dem CRAP-Bericht: nie durchlaufen.
- Ein niedriger Score in einer Datei mit hoher Abdeckung ist der eigentliche Fund: durchlaufen, aber nicht geprüft.

Aus den auffälligsten überlebenden Mutanten macht die Leitung Test-Issues (gesammelt je Meilenstein wie die Hinweise aus Review und Test); gleichwertige Mutanten werden nicht verfolgt.

## Dauer

Jeder Aufruf hat einen **festen Vorlauf**: Stryker lässt die ganze Suite (rund 6000 Tests) einmal ungemutiert laufen und ein zweites Mal, um zu merken, welcher Test welche Stelle berührt. Das dauerte am 2026-11-30 auf einem stark ausgelasteten Rechner je etwa 9 bis 15 Minuten, ohne dass ein einziger Mutant getestet war. Danach läuft je Mutant nur, was über seine Stelle läuft.

Für Teilläufe deshalb `-Klein` (oben) oder `-TestFilter` setzen (Syntax von `dotnet test --filter`), etwa `-TestFilter "FullyQualifiedName~SilverAndAsh.Core.Tests.Physics"`: Der Vorlauf schrumpft auf einige Minuten (gemessen 4 bis 6). Der Preis: Mutanten, die nur ein Test außerhalb des Filters bemerken würde, überleben scheinbar; der Score eines gefilterten Teillaufs ist eine untere Schranke.

Aus den Messungen folgt: Ein ganzer Lauf über Core (16 959 Mutanten angelegt, davon 915 mit Übersetzungsfehler, bleiben rund 16 000 testbare) wurde **nicht** gestartet. Hochrechnung aus dem Teillauf unten (etwa 4 bis 5 Sekunden je Mutant bei ausgelastetem Rechner, zuzüglich Vorlauf): etwa **17 bis 20 Stunden**, als Untergrenze **zehn Stunden oder mehr** (ein ruhiger Rechner und die Beschränkung auf Tests je Datei verkürzen das). Deshalb nach Ordnern getrennt laufen lassen (je Meilenstein-Ende ein bis zwei Ordner, im Wechsel) oder über Nacht.

## Messung (2026-11-30, Stryker 5.2.0)

Aufruf: `-Mutate "**/Physics/LineOfSight.cs,**/Physics/ColumnDetour.cs" -TestFilter "FullyQualifiedName~SilverAndAsh.Core.Tests.Physics"`, Rechner zu 99 % ausgelastet (andere Sitzungen).

- Dauer insgesamt 12,7 Minuten; davon etwa 6,5 Minuten für die 90 getesteten Mutanten (die übrigen 16 869 waren ausgenommen: 15 942 durch den Dateifilter, 915 mit Übersetzungsfehler, 11 „Block schon abgedeckt“, 1 ohne Abdeckung).
- 57 getötet, 5 Zeitüberschreitung (zählt als getötet), 28 überlebt, 1 ohne Abdeckung: **Mutation Score 68,1 %** (`LineOfSight.cs` 81 %, `ColumnDetour.cs` 64 %).
- Überlebende Mutanten zeigen vor allem Randfälle (`<` zu `<=` an Grenzwerten), die Drehmatrix in `ColumnDetour.cs` Zeile 103 und 108 (Vorzeichen und Mal/Geteilt-Tausch, ohne dass ein Test den Umweg wirklich nachrechnet) und das Weglassen von `ArgumentNullException.ThrowIfNull` (kein Test ruft mit `null`).

## Messung `Player.cs` (2026-12-11, Stryker 5.2.0)

Aufruf: `-Mutate "**/Player.cs" -TestFilter "FullyQualifiedName~PlayerTickTraceTests" -Concurrency 2`, Rechner durch andere Läufe ausgelastet. Dauer 56,2 Minuten; `Player.cs` hat 522 Mutanten: 327 getötet, 14 Zeitüberschreitung, 120 überlebt, 43 ohne Abdeckung, 8 Übersetzungsfehler, 110 „Block schon abgedeckt“. **Mutation Score 67,6 %** (untere Schranke, da nur 6 Tests liefen). Die Datei lässt sich also auswerten. Der Eindruck „alles Kompilierfehler“ (PR #1138) entstand durch die Zeilennummern in der Spanne (siehe oben, Zeichen statt Zeilen) und die Protokollzeile mit den rund 1070 Kompilierfehlern über ganz Core.

## Nachmessung `Player.cs` (2026-12-16, Stryker 5.2.0, Issue #1163)

Die Messung vom 2026-12-11 lief nur mit 6 Tests und überschätzte die Lücken. Der Filter `FullyQualifiedName~Player` trifft 875 Tests; die Abdeckungserfassung hing darüber mehr als zwei Stunden und wurde abgebrochen. Brauchbar ist `FullyQualifiedName~Gameplay.Player` (228 Tests) oder besser eine Liste der Klassen, die `Player` unmittelbar prüfen (486 Tests: `Gameplay.Player*`, `AmmoHint`, `BoonTests`, `ExperienceTests`, `LeechTests`, `SkillPointTests`, `SilverCollectTests`, `InventoryTests`, `ItemEffectTests`, `LandingDipTests`, `MovementEventTests`, `PerfectJumpTests`, `RangedWaitInHandTests`, `ReloadTests`, `WeaponSlotTests`, `EquipmentPickupTests`, `ConsecratedAmmoTests`), jeweils mit `-Concurrency 3`. Der Bericht entsteht erst am Ende des Laufs; das Stryker-Protokoll ist UTF-16.

- Vorher (486 Tests): 426 getötet, 20 Zeitüberschreitung, 46 überlebt, 13 ohne Abdeckung, Score 88,3 %; mit nur den 228 Tests 102 überlebt und 38 ohne Abdeckung (72,3 %).
- Nachher (dieselben 486 Tests plus `PlayerMutationGapTests`, 49,7 Minuten): 379 getötet, 108 Zeitüberschreitung, 17 überlebt, 1 ohne Abdeckung, Score 96,4 %. Die offenen Mutanten sanken von 59 auf 18. Dass mehr Mutanten als Zeitüberschreitung statt als getötet zählen, liegt an der geteilten Rechnerlast; beide zählen als getötet.
- Übrig sind Grenzfälle der Zeitfenster (`<=` zu `<`, Zeilen 806, 873, 1007), `>` zu `>=` bei Längen genau am Grenzwert (1289, 1329), die NaN-Absicherung der Sprunghöhe (993, 1001), Slot-Schleife und -Grenze (1168, 1176, die dritte Runde liefert denselben Slot), `||` in der Dash-Bedingung (1206), Richtungsvorzeichen bei `Move.Y` genau 1 (1254), die Ausweichrichtung (1273), die Drehung des Blicks (1321), `EndWithin` (1236, ohne Abdeckung) und ein `return` in Zeile 1046. Die meisten sind gleichwertig oder brauchen sehr enge Zeit-Aufbauten; sie stehen im Pull-Request-Text zu Issue #1163 einzeln mit Einordnung.

## Netzwerk

Stryker.NET läuft lokal. Das Skript benutzt nur die Berichtsarten `dots`, `cleartext`, `json` und `html`; **nie** `dashboard`, `RealTimeDashboard` oder `baseline`, und es gibt keinen API-Schlüssel. Von sich aus prüft das Werkzeug auf eine neuere Version; laut [Konfigurationsseite](https://stryker-mutator.io/docs/stryker-net/configuration/) (Abschnitt `skip-version-check`) lässt sich das mit dem Schalter `--skip-version-check` abschalten (nur auf der Kommandozeile, nicht in der Einstellungsdatei), und das Skript übergibt ihn immer. Die Konfigurationsseite nennt keine Telemetrie. Der HTML-Bericht enthält eine Adresse `http://localhost:<Port>/` (Server-Sent Events für die Live-Anzeige); das ist der eigene Rechner, kein Fremdserver. Außerhalb von Stryker: `dotnet tool restore` holt das Werkzeug einmalig von nuget.org, und der Build kann wie jeder andere die NuGet-Quelle abfragen.

## Werkzeug

**Stryker.NET** (`dotnet-stryker` 5.2.0, lokales .NET-Werkzeug in `dotnet-tools.json`, kein Paket in den Projekten), vom Menschen am 2026-11-30 freigegeben. Einstellungen: `tools/stryker/stryker-config.json` (nur `SilverAndAsh.Core` mit `SilverAndAsh.Core.Tests`; `Game` bleibt außen vor). Die Einstellungsdatei enthält bewusst keinen `mutate`-Eintrag: Ob er den Schalter `-Mutate` des Skripts überstimmen würde, ist ungeprüft.
