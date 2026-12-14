# 0014 – Risikoklassen für Pull Requests und QC nach Kalender

- **Status:** vorgeschlagen (angenommen mit dem Merge durch den Menschen)
- **Datum:** 2026-12-10
- **Ergänzt:** [0009](0009-leitung-designer-auto-merge.md) (Abschnitt „Merge“). Die drei Freigaben bleiben; neu ist, wie viel Prüfung dahintersteht.
- **Issues:** #1116, #1120

## Kontext

Seit [0009](0009-leitung-designer-auto-merge.md) bekommt jeder Pull Request dieselbe Prüfung: CI, eine Review auf Opus und einen Test auf Sonnet. Der Doku-PR 1115 brauchte am 2026-12-10 vier Review- und vier Testrunden. Ein Tippfehler in der Doku kostet damit so viel Prüfung wie ein Umbau der Physik.

Die QC-Runde (CRAP-Bericht, Architektur-Durchsicht, Mutation Testing) hängt bisher am Ende eines Meilensteins. Meilensteine enden unregelmäßig; die letzte Runde war am 2026-11-30. Was zwischen zwei Runden langsam wächst (Doppelungen, Komplexität, alte Modelle, die neue Regeln verletzen), fällt in keinem einzelnen PR auf.

Auslöser war der Vergleich unserer Abläufe mit dem Vortrag „Building a Safe Software Factory“ (Andrew Finch, Sonar; ausgewertet am 2026-12-10 über automatisch übersetzte Untertitel). Er beschreibt vier Prüfschleifen: am PR, nach der Auslieferung, als Wartung des Bestands nach Zeitplan und als Pflege des gesammelten Wissens. Uns fehlten die Staffelung nach Risiko und der feste Zeitplan.

Urteile des Menschen vom 2026-12-10:

- „Setze alle 5 um.“ (zu den fünf Vorschlägen aus dem Vergleich)
- „Die läuft bislang nicht regelmäßig, sollte sie aber, denk ich.“ (zur QC)
- „QC sollte per regel immer in verbesserung enden. Über mehrere zyklen sollte die overall quality steigen“

## Entscheidung

### Risikoklassen

Die Leitung nennt in jedem Issue eine Risikoklasse. Im Zweifel gilt die höhere.

| Klasse | Was dazugehört | Prüfung |
|---|---|---|
| **niedrig** | nur Doku außerhalb der Leitplanken, Berichte unter `docs/qualitaet/`, Tippfehler; kein Code, kein Asset, keine Regel | eine frische Sitzung auf Sonnet prüft gegen das Issue und setzt `review` und `tester` |
| **mittel** | alles andere | wie bisher: Reviewer auf Opus, Tester auf Sonnet |
| **hoch** | Umbauten in `Core` über mehrere Klassen, Physik, Speicherstand, Reihenfolge im Tick | wie mittel, dazu fährt der Tester vor dem Merge einen Stryker-Teillauf (`tools/stryker.ps1`) über die geänderten Dateien von `Core`; überlebende Mutanten in den geänderten Zeilen sind ein Befund, den der Autor mit einem Test schließt oder im PR begründet |

- **Kein PR wird ohne Prüfung gemergt.** CI, `review` und `tester` bleiben für jede Klasse Pflicht. Wer den PR geschrieben hat, setzt sie nie selbst.
- **Stil- und Regeldokumente sind nicht niedrig.** `docs/design/art-bible.md`, `docs/design/audio-bible.md` und `docs/design/abnahmen.md` geben Urteile des Menschen wieder; ein falscher Wortlaut dort wirkt auf jede spätere Arbeit. Sie sind mittel.
- **Leitplanken-PRs** bleiben beim Menschen, unabhängig von der Klasse.
- Findet die Prüfung eines niedrigen PRs etwas, das über Doku hinausgeht (Code, Asset, Regel, Stil-Dokument), stuft sie den PR hoch: Sie setzt dann **keinen** Status auf Erfolg, sagt es im Bericht, und der PR bekommt die Prüfung der höheren Klasse durch Reviewer und Tester.
- **Damit hebt dieses ADR für die Klasse hoch eine ältere Regel auf:** Mutation Testing war bisher nie Schranke für einzelne PRs (#494). Für mittel und niedrig bleibt das so; Stryker läuft weiter nur lokal.
- **PRs ohne Issue:** Die Leitung nennt die Klasse auf der Board-Karte oder in einem PR-Kommentar. Fehlt die Angabe, gilt mittel.

### QC nach Kalender

| Runde | Wann | Was | Wer |
|---|---|---|---|
| **leicht** | alle zwei Wochen montags, erstmals 2026-12-14 | CRAP-Bericht, `dotnet list package --vulnerable`, `tools/abnahmen-pruefen.ps1`, Bestandsprüfer für Modelle, Überschneidungs-Prüfer für offene PRs | nur Skripte, keine Prüf-Sitzung |
| **groß** | ab 2027-01-11 ist jede zweite Runde die große (2027-01-11, 2027-02-08, …), dazu am Ende eines Meilensteins | alles aus der leichten Runde, dazu Architektur-Durchsicht durch eine frische Sitzung, Stryker-Teillauf, Gelerntes-Notizen verdichten | Leitung und eine frische Sitzung |

Die Termine liegen auf einem Raster: 2026-12-14 (leicht), 2026-12-28 (leicht), 2027-01-11 (groß), 2027-01-25 (leicht), 2027-02-08 (groß) und so weiter. Fällt ein Termin in eine Zeit, in der niemand arbeitet, läuft die Runde am nächsten Arbeitstag; das Raster verschiebt sich dadurch nicht.

### Jede Runde endet in einer Verbesserung

- **Jede** QC-Runde, auch die leichte, benennt mindestens eine Verbesserung, die bis zur nächsten Runde **umgesetzt** ist – nicht nur als Issue abgelegt. Das Protokoll der nächsten Runde beginnt damit, was daraus wurde.
- Was einer Runde sonst auffällt und kein Fehler und nicht im Spiel sichtbar ist, kommt als Eintrag ins Sammel-Issue des Meilensteins, nicht als eigenes Issue.
- Eine Runde ohne umgesetzte Verbesserung aus der Vorrunde ist ein Befund; die Leitung nennt ihn dem Menschen.
- **Die Qualität wird über die Runden gemessen.** `docs/qualitaet/verlauf.md` bekommt je Runde eine Zeile mit festen Kennzahlen. Steigt über zwei Runden in Folge keine Kennzahl und fällt eine, legt die Leitung dem Menschen im Chat nach der Runde dar, warum, und was sich ändert.
- Die Kennzahlen sind Zeiger, keine Ziele: Kein Test wird geschrieben und keine Methode zerlegt, nur damit eine Zahl steigt. Was eine Runde verbessert, wählt die Leitung nach dem Nutzen für das Spiel.

## Konsequenzen

- Doku-PRs kosten weniger Kontingent; dafür prüft sie ein schwächeres Modell. Fehler in reiner Doku lassen sich nachträglich billig beheben, deshalb ist das vertretbar.
- Die Einstufung ist ein Urteil der Leitung und kann falsch sein. Die Prüf-Sitzung darf hochstufen, nie herunterstufen.
- Die leichte Runde braucht ein Skript, das sie in einem Zug ausführt (#1122), und die beiden Prüfer (#1118, #1119). Bis sie gemergt sind, läuft die leichte Runde mit dem, was da ist.
- Bekannte Sicherheitslücken in Paketen bricht schon der Build ab: Das NuGet-Audit des SDK 10 meldet sie beim Wiederherstellen als Warnung, und Warnungen sind Fehler (`Directory.Build.props`). Die leichte Runde prüft zusätzlich, weil eine Lücke auch bekannt werden kann, während kein PR offen ist.
- Die große Runde am Meilenstein-Ende bleibt, wie sie in `CLAUDE.md` steht; der Kalender kommt hinzu.
