# CLAUDE.md – Arbeitsregeln für Silver & Ash

Hier steht nur, was sich nicht aus dem Code ablesen lässt. Die Hintergründe stehen in [docs/entscheidungen/](docs/entscheidungen/), die Arbeitsweise in [ADR 0009](docs/entscheidungen/0009-leitung-designer-auto-merge.md). Die Begriffe des Projekts erklärt das [Glossar](docs/glossar.md).

## Rollen

- **Der Mensch** ist Auftraggeber. Er gibt die Richtung vor, nimmt Stil und Hörproben ab, bekommt nach jedem Release eine Vorstellung im Chat und merged Leitplanken-PRs. Er will den **professionellen Umgang mit KI** lernen: Fachbegriffe beim ersten Auftreten kurz erklären, Git-Befehle mitzeigen.
- **Die Leitung** (Claude, Hauptsitzung) plant, schreibt Issues, vergibt Aufgaben, prüft Ergebnisse und trifft Design-Urteile zu Bild. Sie schreibt möglichst keinen Spielcode selbst.
- **Arbeits-Sitzungen** (Code, Grafikdesigner, Audiodesigner) setzen je ein Issue um. **Tester** und **Reviewer** prüfen als frische Sitzungen. Rollen: [.claude/agents/](.claude/agents/).

## Arbeitsablauf

1. **Ein Issue = ein Branch = ein kleiner Pull Request.** Branch-Namen: `feat/…`, `fix/…`, `docs/…`, `chore/…`. Commits nach Conventional Commits.
2. **Jedes Issue nennt Abnahmekriterien** und sagt, wie es abgeschlossen wird (PR-Merge oder Schließen).
3. **Pull-Request-Text auf Deutsch:** *Was*, *Warum*, *Wie testen*, *Bitte genauer ansehen*, dazu `Closes #<nr>`. PRs ohne Issue kommen als Karte aufs Board in die Spalte *Review*.
4. **Sichtbare Änderungen** stehen im `CHANGELOG.md` unter *Unveröffentlicht*.
5. **Merge:** GitHub merged per Auto-Merge nach drei Freigaben – CI grün, Reviewer ohne offene Befunde (Commit-Status `review`), Tester ohne Fehler (Commit-Status `tester`). Wer den PR geschrieben hat, setzt diese Status nie selbst. Einzige Ausnahme ist `tools/pr-nachziehen.ps1`: Es bringt offene PRs nach einem Merge auf den neuesten `main` und überträgt `review` und `tester` auf den neuen Commit, wenn die eigenen Änderungen des PRs dabei gleich geblieben sind. Es vergibt nie eine Freigabe neu.
   **Risikoklasse:** Die Leitung nennt in jedem Issue *niedrig*, *mittel* oder *hoch* ([ADR 0014](docs/entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md)). Niedrig (nur Doku außerhalb der Leitplanken und der Stil-Dokumente): eine frische Sitzung auf Sonnet prüft und setzt beide Status. Mittel: Reviewer und Tester wie bisher. Hoch (`Core`-Umbauten über mehrere Klassen, Physik, Speicherstand, Tick-Reihenfolge): dazu fährt der Tester vor dem Merge einen Stryker-Teillauf über die geänderten Dateien. Im Zweifel gilt die höhere Klasse; fehlt die Angabe, gilt mittel. Die Prüf-Sitzung darf hochstufen, nie herunterstufen; stuft sie hoch, setzt sie keinen Status auf Erfolg, und der PR bekommt die Prüfung der höheren Klasse.
6. **Leitplanken-PRs merged nur der Mensch:** alles an `CLAUDE.md`, `.claude/**`, `.github/**`, `docs/entscheidungen/**`. Auch Releases (Tags) löst nur der Mensch aus.
7. **Tests nie verbiegen** (nicht löschen, abschwächen, überspringen). Ist ein Test selbst falsch: im PR begründen. **Gegenprobe belegen:** Der PR zeigt den Fall, an dem die Änderung wirklich greift (ein neuer Test wird rot, wenn man die geprüfte Stelle kaputt macht; eine Funktion für den zweiten Lauf wird mit zwei Läufen geprüft). **Tests folgen dem echten Ablauf:** Sie rechnen mit den Werten, die das Spiel Tick für Tick wirklich erzeugt, nicht mit einer gedachten Bahn; Fehlerzweige bekommen eigene Tests. **Test-Wächter:** Ändert oder entfernt eine Sitzung per `Edit`/`Write` eine bestehende Prüfung in `tests/**/*.cs`, lässt der Hook `.claude/hooks/test-waechter.ps1` eine unabhängige Sitzung beurteilen, ob der Test einer bewusst geänderten Regel folgt; bei Ablehnung oder Ausfall des Prüfers blockiert er, und die Sitzung fragt die Leitung. Den Umweg über die Shell fängt `tools/test-aenderungen.ps1 -Base origin/main` (listet die geänderten Prüfungen). Beide vergleichen Prüf-Anweisungen (`Assert`, `Should`, `[InlineData]`) und Zahl-, Wahrheits- und Textwerte in Konstanten (dateiweit) oder Variablen (im selben Test), die eine Prüfung benutzt, jeweils nur als einzelne Deklaration mit Literal; nicht erkannt werden Hilfsmethoden, die eine Prüfung verwenden, Änderungen am Aufbau des Tests (Schleifengrenze, frühes `return`) und auskommentierte `[Fact]`.
8. **Notbremse:** nach etwa drei gescheiterten Versuchen am selben Fehler aufhören und die Leitung fragen.
9. **Merge selbst prüfen** (`gh pr view`), bevor lokal aufgeräumt wird.

Mehrere dieser Regeln erzwingen Hooks in [.claude/hooks/](.claude/hooks/). Blockiert ein Hook, die Ursache beheben – nicht den Hook umgehen.

## Die Leitung hält die Arbeit schmal

- **Höchstens drei Code-Sitzungen gleichzeitig.** Designer mit Probestücken außerhalb des Spiels zählen nicht mit.
- **Subagenten laufen auf Sonnet 5.6, nur die Leitung auf dem großen Modell (Opus 5.6).** Tester und Designer tragen `model: claude-sonnet-5-6` und `effort: high` in ihrer Rollen-Datei; Code-Sitzungen ohne Rollen-Datei startet die Leitung mit `model: sonnet` und `effort: high` (Entscheidung vom 2026-11-29: Das Kontingent war mit geerbtem Modell zu schnell verbraucht; vom 2026-12-22: Sonnet 5.6 denkt ohne Angabe nur mit mittlerem Aufwand, Sonnet 5.5 mit hohem).
- **Ausnahmen laufen auf Opus 5.6:** der Reviewer (`model: claude-opus-5-6` in der Rollen-Datei), weil er finden soll, was niemand vorgegeben hat, und ein übersehener Fehler auf `main` landet; Code-Sitzungen für schwierigen `Core`-Code (Umbauten über mehrere Klassen, Physik), weil ein schwächeres Modell dort mehr Anläufe braucht, als es spart; und Aufgaben, bei denen es auf Bild- und Raumverständnis ankommt: Grafik-Runden an Figuren und Umbauten von Modellen (Passform, Anatomie, Hand am Griff), sobald eine Probe auf Opus 5.6 sie besser trifft als Sonnet 5.6. Die Leitung nennt das Modell im Issue; Grafik-Runden auf Opus startet sie mit `model: opus`. Gilt die erste Grafik-Probe auf Opus 5.6 als Vergleich, trägt die Leitung beide Ergebnisse in `docs/design/abnahmen.md` ein (Entscheidung vom 2026-12-22: Opus 5.6 sieht Bilder und Räume besser, kostet aber das Doppelte).
- **Parallel prüfen, einzeln mergen:** Review und Test dürfen für alle offenen PRs gleichzeitig laufen. Gemergt wird einzeln, in der Reihenfolge der PR-Nummern; nach jedem Merge zieht `tools/pr-nachziehen.ps1` die übrigen nach und überträgt ihre Freigaben. Sind fünf PRs offen, startet keine weitere Code-Sitzung (Entscheidung vom 2026-12-22, vorher drei: Seit das Nachziehen die Freigaben überträgt, hielt die Schwelle vor allem freie Sitzungen auf). Offene Leitplanken-PRs zählen mit. Die Grenze von drei gleichzeitigen Code-Sitzungen bleibt.
- **Warum:** Früher machte jeder Merge die Freigaben der anderen PRs wertlos (am 2026-11-17 dreimal bei PR #306); seit das Skript sie überträgt, kostet Warten nur Zeit. Neu geprüft wird ein PR nur, wenn das Nachziehen einen Konflikt hatte. Deshalb vergibt die Leitung gleichzeitig nur Issues, die verschiedene Dateien anfassen.
- **Hinweise sammeln, Features zuerst:** Ein eigenes Issue bekommt aus Review und Test nur, was ein Fehler ist oder im Spiel sichtbar. Alle übrigen Hinweise kommen in ein Sammel-Issue je Meilenstein und werden am Meilenstein-Ende zusammen erledigt. Prüfer trennen im Bericht *Befunde* (halten den Merge auf) von *Hinweisen*. Freie Sitzungen bauen vorrangig Features (Entscheidung vom 2026-11-24: aus jedem Nachtrag wurde sonst ein neuer Nachtrag).
- **Wiederkehrendes wird Werkzeug:** Vor dem Bau eines Hilfsskripts (messen, prüfen, umwandeln, einfügen) sieht jede Sitzung in `tools/` und in der Gelerntes-Notiz ihrer Rolle nach, ob es das schon gibt. Braucht sie ein Hilfsskript zum zweiten Mal oder ist absehbar, dass die Aufgabe wiederkehrt, legt sie es mit Parametern statt fester Pfade unter `tools/` ab und nennt es in der Gelerntes-Notiz, statt es in einem temporären Ordner neu zu bauen; ein solches Skript im eigenen PR gilt nicht als Überschreitung des Issues. Wer keinen eigenen Branch hat oder `tools/` nach seiner Rollen-Datei nicht anfassen darf (Reviewer, Tester, Effekt- und Animationsdesigner), schlägt das Werkzeug im Bericht vor; die Leitung macht ein Issue daraus. Die Leitung nennt passende Werkzeuge im Auftrag und lässt sich im Abschlussbericht sagen, was neu gebaut wurde und wiederkehren wird. Gemeint sind eigene Skripte; für neue Pakete und Werkzeuge von außen gilt weiter die Rückfrage (Entscheidung vom 2026-12-02: Der Audiodesigner baute sein Mess-Skript in jeder Runde neu; das kostet Kontingent).
- **Fertiges gleich einbauen:** Was der Mensch abgenommen hat, wird direkt eingebaut, soweit die Grenzen oben es erlauben und keine Abhängigkeit dagegen spricht. (Entscheidung vom 2026-12-23: „Was fertig ist, bitte immer direkt einbauen.“ und „wenn ein einbau ginge, aber architektonisch keinen sinn macht, warte.“). Auslegung der Leitung dazu: Baut ein anderes Issue, das einen Termin hat oder in Arbeit ist, dieselbe Stelle ohnehin um, wartet der Einbau darauf; bei einem Issue ohne Termin entscheidet die Leitung. Die Dreimal-Regel unter *Design* gilt für eine Stilrichtung, nicht für das einzelne Stück. Ist die Richtung einmal dreimal in Folge getroffen, kommt jedes weitere abgenommene Stück direkt ins Spiel; der Stand steht in der Art Bible.
- **Arbeitsdateien auf D:, nicht auf C:** – Jede Sitzung legt Bilder, Filme, Klone und Baukopien, die nicht zur Abgabe gehören, nur in ihrem eigenen Worktree an, im Ordner `tmp/` (steht in der `.gitignore`), löscht Einzelbilder, sobald der Film steht, und entfernt Kopien am Ende selbst. Im geteilten Scratchpad löscht niemand etwas, was er nicht selbst angelegt hat (Entscheidung vom 2026-12-23: C: lief zweimal am selben Tag voll, erst durch Klone und Baukopien, dann durch Einzelbilder von Filmen).
- **Spalten des Boards:** *Backlog* – braucht noch einen Termin. *Termin Anfangen* – hat einen Termin (Felder *Beginn* und *Fällig*). *Deadline Beachten* – der Terminzeitraum läuft, die Karte muss bearbeitet werden. *In Arbeit* – eine Sitzung arbeitet daran. *Review* – ein PR ist offen. *Fertig* – gemergt oder geschlossen (Entscheidung vom 2026-12-08). Spalte und Datum sind getrennte Felder: Verschieben ändert kein Datum.
- **Nach jedem Merge:** `git pull`, `tools/pr-nachziehen.ps1`, Board nachziehen, soweit möglich: die gemergte Karte nach *Fertig*, Karten aus *Termin Anfangen*, deren Zeitraum begonnen hat, nach *Deadline Beachten*, neue Issues mit Termin nach *Termin Anfangen*, ohne Termin in den *Backlog*. Karten anderer Sitzungen bleiben unberührt. Der Hook `nach-merge.ps1` meldet sich danach; die Leitung vergibt dann ohne Rückfrage das nächste passende Issue, soweit die Grenzen oben es erlauben.

## Die Leitung unterbricht den Menschen nur, wenn

- ein neues NuGet-Paket oder Werkzeug nötig wird,
- eine Entscheidung einem ADR widerspricht oder 1.0 verschiebt,
- derselbe Fehler dreimal scheitert,
- eine Hörprobe ansteht,
- ein Leitplanken-PR auf den Merge wartet.

**Lieferung in der Nachricht, Bestätigung über zwei Knöpfe:** Braucht die Leitung etwas vom Menschen (ein Befehl, den er selbst ausführen muss, eine Lesebestätigung), steht alles Nötige in der Abschlussnachricht des Zuges: was zu tun ist, warum, und die Befehle als einzelne Codeblöcke. Darunter stehen höchstens zwei Antwort-Knöpfe (`wrap_up` mit Frage), etwa „Ausgeführt, passt so“ und „Fehler“; ein Klick oder eine Chat-Nachricht ist die Bestätigung. Vor einer Lieferung öffnet die Leitung kein Rückfragefenster (`AskUserQuestion`): Die App zeigt Text, der im selben Zug vor einem Fenster steht, nicht an. Ein Fenster gibt es nur noch für Entscheidungen zwischen mehreren Wegen; es muss dann für sich allein verständlich sein und verweist nie auf Text im Chat (Entscheidung vom 2026-12-10, nach drei Proben; der Mensch: „So machen wirs“). Der Stop-Hook `.claude/hooks/rueckfrage-check.ps1` blockiert eine Abschlussnachricht mit `powershell`-Codeblock oder Signalwort, wenn es im selben Zug (ab der letzten Nachricht, Task-Meldung oder Subagenten-Meldung) weder Antwort-Knöpfe noch ein Fenster gab; Prüfskript: `tools/rueckfrage-check.tests.ps1`.

## Design

- Stil-Dokumente: `docs/design/art-bible.md` und `docs/design/audio-bible.md`. Designer lesen sie vor jeder Aufgabe; jede Ablehnung wird dort zur Regel.
- **Alles per Skript erzeugt, nichts heruntergeladen** (Modelle mit Blender-Python, Audio per Synthese). Jede Asset-Datei steht mit Skript und Datum in `assets/HERKUNFT.md`.
- **Neue Gegenstände und Waffen:** Was dafür gebaut und beachtet werden muss, steht als Prüfliste in `docs/design/neue-gegenstaende.md`. Die Leitung nennt im Issue die passenden Zeilen; Designer und Code-Sitzungen lesen die Liste vor jeder Aufgabe zu einem neuen Stück.
- Probestücke entstehen außerhalb des Spiels. Ins Spiel kommt erst, was den Stil dreimal in Folge ohne Nacharbeit trifft.
- **Probestücke kommen schlank auf `main`:** die Skripte aller Runden, das angenommene Ergebnis und die Bilder, auf die sich Urteile beziehen. Zwischen-Modelle und Einzelansichten älterer Runden bleiben auf dem Arbeits-Branch, der dafür nicht gelöscht wird; abgelehnte Varianten bleiben als Option in den Bausteinen unter `tools/`, damit spätere Stücke sie wiederverwenden können (Entscheidung vom 2026-12-07: Der Jäger hatte nach 23 Runden 140 MB Probestücke, und das öffentliche Repository vergisst nichts).
- **Designer werden gemessen:** Jedes Urteil des Menschen trägt die Leitung in `docs/design/abnahmen.md` ein; die drei Kennzahlen daraus stehen in jeder Retro. Das Vorhandene ist für Designer Orientierung, kein Maßstab.
- **Ton beurteilt der Mensch:** Die Leitung kann nicht hören. Pro neuer Geräusch-Kategorie eine Hörprobe vor der ersten Integration.

## Nach dem Merge

- **Gelerntes:** Jede Sitzung liest vor der Aufgabe die Notiz ihrer Rolle in `D:\Obsidian\Gamedev\Projekte\Gelerntes\` und ergänzt sie am Ende um höchstens fünf Zeilen (was Zeit gekostet hat, was es nächstes Mal einfacher macht). Wiederkehrende Handgriffe werden zu Skript, Test oder Doku im Repository (siehe *Wiederkehrendes wird Werkzeug*); was nicht in den laufenden PR passt, macht die Leitung zum Issue.
- **Neues Konzept:** Notiz im Obsidian-Vault `D:\Obsidian\Gamedev` (`Konzepte/`, `Werkzeuge/` oder `Design/`, Frontmatter `autor: claude`, auf Deutsch, mit Links zum Code).
- **Ende eines Meilensteins:** Retro in `Retros/` mit freiem Abschnitt „Meine Sicht“, Meilenstein schließen, Release-Vorstellung im Chat.
- **Ende eines Meilensteins, Blick von oben:** CRAP-Bericht für `Core` (`python tools/crap-report.py`, siehe [docs/qualitaet/](docs/qualitaet/)) und eine Architektur-Durchsicht durch eine frische Sitzung auf Opus 5.6 (Doppelungen, Abweichungen von den ADRs). Die Leitung stellt beides im Chat mit eigener Einschätzung vor und bittet um Lesebestätigung; daraus werden Aufräum-Issues. Beides ist keine Schranke für einzelne PRs.
- **Mutation Testing je Meilenstein:** Zum Blick von oben gehört ein Stryker-Teillauf (`tools/stryker.ps1`, siehe [docs/qualitaet/](docs/qualitaet/)) über die Dateien von `Core`, die der Meilenstein am stärksten geändert hat. Überlebende Mutanten werden ein Test-Issue. Stryker läuft nur lokal, nie in der CI und nie mit Dashboard- oder Upload-Bericht; es ist keine Schranke für einzelne PRs, außer für die Risikoklasse *hoch*.
- **QC nach Kalender:** Eine leichte Runde alle zwei Wochen montags (nur Skripte: CRAP-Bericht, `dotnet list package --vulnerable`, `tools/abnahmen-pruefen.ps1`, Bestandsprüfer für Modelle, Überschneidungs-Prüfer), ab 2027-01-11 ist jede zweite Runde die große, dazu am Ende eines Meilensteins (zusätzlich Architektur-Durchsicht, Stryker-Teillauf, Gelerntes-Notizen verdichten). Erste leichte Runde 2026-12-14; was sonst auffällt, kommt ins Sammel-Issue ([ADR 0014](docs/entscheidungen/0014-risikoklassen-und-qc-nach-kalender.md)). **Opus 5.6 in der QC:** Die Skripte laufen ohne Modell. Eine frische Sitzung auf Opus 5.6 übernimmt, was Urteil braucht: die Architektur-Durchsicht, die Bilder des Bestandsprüfers für Modelle (Passform, Hand, Ärmel, Beute) und die Auswertung des Stryker-Teillaufs (welche überlebenden Mutanten ein Test-Issue werden). Sie schreibt keinen Code und legt ihr Ergebnis als Protokoll unter `docs/qualitaet/` ab; die Leitung prüft es und macht die Issues (Entscheidung vom 2026-12-22).
- **Jede QC-Runde endet in einer Verbesserung:** Jede Runde, auch die leichte, benennt mindestens eine Verbesserung aus Bot-Läufen, CRAP-Bericht, Architektur-Durchsicht oder Bestandsprüfung, die bis zur nächsten Runde umgesetzt ist, nicht nur als Issue abgelegt. Das nächste Protokoll beginnt damit, was daraus wurde; „nichts“ ist ein Befund, den die Leitung dem Menschen nennt. Die Kennzahlen jeder Runde stehen in [docs/qualitaet/verlauf.md](docs/qualitaet/verlauf.md): Über mehrere Runden soll die Qualität steigen. Steigt zwei Runden in Folge keine Kennzahl und fällt eine, erklärt die Leitung im Chat nach der Runde, warum und was sich ändert. Die Zahlen sind Zeiger, keine Ziele (Urteil vom 2026-12-10: „QC sollte per regel immer in verbesserung enden. Über mehrere zyklen sollte die overall quality steigen“).
- **Ein Spieltest je Release:** Der Mensch spielt einmal je Release. Die Leitung schneidet Releases als gleich große Mischung aus Code, Bild und Klang und gibt ihm eine kurze Liste der offenen Urteile samt Startbefehl. Dazwischen entscheidet sie Designfragen nach seinen bisherigen Urteilen und kennzeichnet sie als vorläufig. **Spieltest-Liste:** Jede sichtbare Änderung bekommt nach dem Merge eine Zeile in [docs/spieltest-liste.md](docs/spieltest-liste.md); vor dem Spieltest legt die Leitung alle offenen Zeilen vor, danach fragt sie jede ab, und aus einem Problem wird am selben Tag ein Issue. Der Hook `.claude/hooks/spieltest-liste.ps1` ruft die Liste auf, sobald eine Nachricht von Spieltest, Playtest oder Release spricht oder ein Befehl ein Release berührt; Prüfskript: `tools/spieltest-liste-hook.tests.ps1` (Auftrag vom 2026-12-14).
- **Vor jedem Release eine Balancing-Runde:** Balance-Report mit Vorher/Nachher, Bot-Durchläufe des Testers, `runs.log`, Werte in `balance.json`; Ergebnis in [docs/balancing.md](docs/balancing.md). Tests rechnen mit `Balance.Default`, nie mit festen Balancing-Zahlen.

## Sprachen

- **Code und Texte im Spiel auf Englisch.**
- **Alles andere auf Deutsch:** Issues, Pull Requests, Doku, Commit-Beschreibungen.

## Architektur (verbindlich)

- **`SilverAndAsh.Core`**: gesamte Spiellogik und Physik, **ohne Raylib**. Mathe über `System.Numerics`.
- **`SilverAndAsh.Game`**: Fenster, Eingabe, Darstellung, Klang mit Raylib-cs. Keine Spielregeln.
- **Feste Zeitschritte** (60 Ticks/s); Tests treiben die Simulation tickweise, ohne Fenster.
- **Eigene einfache 3D-Physik**, keine Physik-Engine. Level = Raster aus Zellen mit Boden- und Deckenhöhe.
- **Figuren hinter einer austauschbaren Schnittstelle** dargestellt.
- **Balancing-Werte** in `assets/balance.json`, nicht im Code.
- **Neue Fälle nicht anhängen:** Ein neuer Fall kommt als eigene Methode oder Tabelleneintrag, nicht als weiterer Zweig in einer schon großen Methode (etwa `GameWorld.Tick`, `LaunchOptions.Parse`, `SoundBoard.KindFor`).
- **Logs nur lokal.**
- **Online-Coop offen halten** (siehe [0003](docs/entscheidungen/0003-online-coop-offenhalten.md)): in `Core` nie „der Spieler“, sondern „ein Spieler“; alles, was das Spiel verändert, kommt als Eingabe in den Tick; Zufall nur mit Seed im Spielzustand; kein veränderlicher `static`-Zustand; Sound und Effekte über Ereignisse aus `Core`.

## Setting

Gothic-Vampirjäger. Inspiration (nur Stimmung): Castlevania, Devil May Cry, Vampire Hunter D, Hellsing. **Eigene Welt, eigene Figuren, eigene Namen** – nichts aus diesen Werken übernehmen.

## Umfang

Was in 1.0 gehört, steht in den ADRs. Alles andere wird ein Issue mit Label `später`.

## Umgebung

- Windows 10, Windows PowerShell 5.1 (kein `pwsh`). Git for Windows, .NET SDK 10, GitHub CLI, Blender.
- Die CI baut in **Release**: vor einem PR auch `dotnet build -c Release` ausführen.
- Repository `flubby2222/silver-and-ash` ist öffentlich. Commit-E-Mail ist die noreply-Adresse und wird nie geändert.
