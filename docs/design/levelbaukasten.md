# Levelbaukasten: die Raum-Regeln

Issue #1010. Stand 2026-12-22. **Vorläufig, bis der Mensch es gelesen und bestätigt hat.**

## Kurzfassung

Ein Raum ist eine begehbare Fläche, in die wir Sperren stellen, kein gezeichneter Weg. Jeder Kampfraum bekommt genau eine von vier Layout-Arten (symmetrisch, konzentrisch, Knoten, Feld) und ein eigenes Konzept in einem Satz. Die ganze Fläche soll im Spiel sein: Jede Ecke braucht einen Grund, hinzugehen. Eine Ja/Nein-Prüfliste beurteilt jede Vorlage, und nach unserer Einschätzung besteht keiner der vier heutigen Kampfräume alle Fragen. Zum Mitbestätigen schlagen wir für #1011 vor: Räume ohne Kampf tragen die Layout-Art „keine“, und „nie zweimal dieselbe Art nacheinander“ meint Räume, die direkt oder über Gänge verbunden sind.

**Quelle:** Aubrey Serr, „Designing Radically Non-Linear Single Player Levels“, [GDC-Vortrag](https://www.youtube.com/watch?v=CTBor4rhnQs) (27:40). Gelesen sind die automatischen englischen Untertitel; Folien und Bilder sind nicht angesehen. Alle Skizzen hier sind unsere eigenen. Der Vortrag handelt von ganzen Karten, die viel größer sind als unsere Räume: Die Übertragung auf den Raum ist unsere.

Überall gilt: **Vortrag** = was dort gesagt wird, **Wir** = unsere Ableitung, **Heute** = Stand im Code.

## Die vier Layout-Arten

**Vortrag** (10:00–11:40): Zuerst ein klares Layout wählen, sonst entsteht ein beliebiger Haufen aus Hindernissen, Gegnern und Belohnungen. Vier Beispiele, keine abschließende Liste. Ziel ist nicht, den Weg des Spielers vorherzusagen, sondern dass jeder Weg interessant bleibt.

Die Skizzen nutzen die Zeichen des [Level-Formats](../level-format.md) (`#` Sperre, `.` Boden, `+` Tür, `C` Truhe, 1 Zeichen = 2 × 2 m). Es sind Prinzipbilder, keine fertigen Vorlagen. „Kampf“ und „Im Schloss“ sind unsere Ableitung, soweit nicht anders gesagt.

### Symmetrisch

```
######+#######
#............#
#....#..#....#
#.C..#..#....#
#............#
#............#
#....#..#....#
#....#..#..C.#
#............#
#######+######
```

- **Vortrag:** Eine ruhige Mittellinie mit der Wahl links oder rechts; auf halbem Weg kommt man zur Mitte zurück, das gibt Takt. Passt, wenn das Thema ein Hauptweg ist.
- **Im Schloss:** Kapellenschiff, Thronhalle, Galerie.
- **Kampf:** Man wählt, welche Seite zuerst dran ist. Die Mitte erlaubt Fernschüsse in beide Seiten, die Trennwände geben dem Nahkampf kurze Abstände.

### Konzentrisch

```
######+#######
#............#
#............#
#..###..###..#
#..#......#..#
+.....C......+
#..#......#..#
#..###..###..#
#............#
######+#######
```

- **Vortrag:** Außen ist es sicherer; wer erst erkundet, wird belohnt, bevor es in die Mitte geht. Passt zum Sturm auf eine Burg.
- **Im Schloss:** Innenhof, Brunnenraum, Reliquie in der Mitte.
- **Kampf:** Außen mit der Schusswaffe ausdünnen, dann hinein. Der Ring ist der Umlauf, auf dem man Nahkämpfern ausweicht; die Mitte ist eng und gehört der Klinge.

### Knoten

```
##+###########
#....#...#...#
#............+
#....#...#...#
##.####.####.#
#.....#......#
+............#
#.....#......#
#.....#......#
##########+###
```

- **Vortrag:** Kleine Lichtungen, vielfach verbunden; Begegnung und Weg wechseln schnell. Der Spieler muss einen Kampf sauber führen, sonst schwappt er in den Nachbarknoten über. Passt zu Ruinen und Elendsvierteln.
- **Im Schloss:** Gruft mit Kammern, Kerker, eingestürzter Flügel.
- **Kampf:** Kurze Sichtlinien, häufiger Wechsel: Schuss durch den Durchgang, Klinge in der Kammer. Bei uns kommen alle Gegner eines Raums zugleich hervor; die Wände müssen die Knoten also wirklich trennen.

### Feld

```
##############
#..C.........#
#..##....##..#
#............#
#.....##.....#
#............#
#..#......#..#
#............#
#............#
#######+######
```

- **Vortrag:** Eine große Fläche, deren Risiko zunimmt. Man stößt vor, zieht sich zurück und bestimmt das Tempo selbst. Beispiel: eine Landung am Strand.
- **Im Schloss:** Friedhof, lange Halle, Waffenkammer mit Beute am Ende.
- **Kampf:** Vorn Fernkampf und Deckung, hinten dichter und gefährlicher. Vorstoß mit der Klinge, Rückzug zum Eingang.

**Kombinieren (Wir):** Der [Kampf-Pfeiler](kampf-pfeiler.md) „Klinge und Schusswaffe greifen ineinander“ braucht in jedem Raum beides: eine freie Schusslinie und Stellen, an denen man nah herankommt. Die Kombo (#1016) belohnt den schnellen Wechsel. Sperren brechen auch die Sicht der Fledermaus, und gegen den Gruftwächter, bei dem Treffer von vorn fast nichts anrichten, braucht es einen Weg in die Flanke oder den Rücken.

## Drei Regeln

**1. Fläche plus Sperren statt Pfade.**
- **Vortrag** (00:47–01:33): Lineare Level beginnen mit Wegen. Die Alternative beginnt mit einer begehbaren Fläche und stellt Wände hinein.
- **Wir:** Beim Entwerfen zuerst das Rechteck füllen, dann Sperren setzen. Sperren sind nur, was wirklich blockiert: Wandzellen und Säulen.
- **Heute:** Vorlagen sind Textraster, Sperren sind Wandzellen. Kollidierende Säulen gibt es nur im Bossraum, die übrigen Bausteine sind noch nicht in Räumen ([Musterraum](../musterraum.md), #284).

**2. Ein eigenes Konzept je Raum.**
- **Vortrag** (11:40–13:40): Jede Karte soll spielerisch eigen sein, etwa über eine sonst wenig genutzte Mechanik. Konzept und Layout sollen sich stützen: Im Beispiel ist die Mitte eine Falle und das Layout konzentrisch.
- **Wir:** Ein Satz je Vorlage, etwa „Die Truhe in der Mitte lockt, wer außen nicht aufräumt, wird umstellt“.
- **Heute:** Eine Vorlage kennt weder Layout-Art noch Konzept. Der Generator zieht zufällig unter den passenden Vorlagen (auch gedreht oder gespiegelt), Wiederholungen sind möglich.

**3. Die ganze Fläche im Spiel.**
- **Vortrag** (03:50–05:19, 19:00): Bei Ms. Pac-Man ist die Karte so klein, dass „the whole map is in play“. In Receiver, an dem Serr selbst gearbeitet hat, aktivieren zufällig belegte, von Hand gesetzte Punkte für Gegner und Ziele den Raum.
- **Wir:** Jeder Arm und jede Ecke braucht Gegner, Beute, Deckung oder eine Abkürzung.
- **Heute:** Gegner stehen auf zufälligen freien Zellen, mindestens 4 m von Türen. Feste Punkte gibt es nur für Truhen und Gorm; nur 15 % der Kampfräume bekommen eine Truhe. Ungenutzte Türplätze bleiben Wand, so entstehen Sackgassen, die in der Vorlage keine sind.

Zum Zufall sagt Serr in der Fragerunde (23:20): sparsam einsetzen, ein wenig davon vergrößert den Wiederspielwert stark.

## Prüfliste

Jede Frage mit **Ja** zu beantworten; ein **Nein** ist ein Fehler. Räume ohne Kampf brauchen nur die Fragen 3 und 8, Gänge werden nicht geprüft. Die Spalte „Woher“ sagt, ob der Vortrag den Fehler nennt (15:12–16:43) oder wir ihn ergänzen.

| Nr. | Frage an die Raumvorlage | Fehler bei Nein | Woher |
| --- | --- | --- | --- |
| 1 | Führt aus jedem Bereich mehr als ein Weg, ohne einzigen Engpass? | zu linear | Vortrag |
| 2 | Kann man um mindestens eine Sperre im Kreis laufen? | zu linear | Wir |
| 3 | Ist die Layout-Art erkennbar (ohne Kampf: „keine“) und das Konzept in einem Satz gesagt? | keine Struktur | Vortrag |
| 4 | Unterscheiden sich die Bereiche in Gefahr oder Nutzen? | zu gleichförmig, immer dasselbe Vorgehen | Vortrag |
| 5 | Gibt es mindestens zwei sinnvolle Vorgehensweisen? | nur eine Lösung vorgegeben | Vortrag |
| 6 | Sieht man, warum etwas passiert (woher Gegner kommen, was sich ändert)? | Zufall ohne sichtbare Ursache | Vortrag |
| 7 | Kann man sich aus Bedrängnis herausarbeiten? | der Spieler fühlt sich hilflos | Vortrag |
| 8 | Hat jeder Bereich einen Grund, hinzugehen, egal welche Türen offen sind? | Raum wirkt leer | Wir (nach 00:47) |
| 9 | Gibt es Sichtschutz **und** freie Schusslinie? | eine Waffenart ist nutzlos | Wir |

Frage 6 beurteilt nicht die Vorlage allein: Ein Gegner, der sichtbar aus dem Boden steigt, erfüllt sie; ein unsichtbarer Auslöser nicht. Der Vortrag nennt auch den Preis dieser Bauweise: genau getaktete Filmmomente und scharf gestellte Aufgaben gibt es mit ihr nicht.

## Die heutigen Raumvorlagen

**Unsere Einschätzung aus den Textrastern, nicht im Spiel nachgeprüft.** Die Nummern sind die verletzten Fragen.

| Vorlage | Am ehesten | Verletzt | Warum |
| --- | --- | --- | --- |
| `combat/l-hall` | keine klare (am nächsten Feld) | 1, 2, 3, 7, 8 | Unten links ein toter Arm ohne Inhalt; keine freistehende Sperre. |
| `combat/niches` | Knoten mit nur zwei Teilen | 1, 3, 7, 8 | Die Hälften hängen an einem einzigen 2-m-Durchlass, direkt davor der Truhenplatz. |
| `combat/pillars` | symmetrisch | 3, 4 | Vier gleiche Blöcke: viele Wege, aber keiner anders als der andere. |
| `combat/t-crossing` | symmetrisch (Ansatz) | 3, 8 | Umlauf um den Block im Stamm; die Balkenenden sind ohne Tür leer. |
| `boss/great-hall` | symmetrisch | 4 | Sechs gleiche Säulen. Dass Gorm sie zerschlägt, gibt als einziger Raum schon eine Art Konzept. |

Räume ohne Kampf brauchen nur die Fragen 3 und 8: `secret/nook`, `treasure/vault` und `treasure/crypt` sind fast gleiche leere Rechtecke mit Truhen (3). `treasure/alcoves` (Truhen in Nischen) und `secret/shrine` (Blockkranz um die Truhe) haben eine eigene Form. `start/crypt-gate` und der eingebaute Vorraum sind mit Absicht leer. Die drei Gänge (`corridor/straight`, `bend`, `zigzag`) sind reine Wege und bekommen keine Layout-Art.

## Was die Folge-Issues übernehmen

- **#1011 (Layout-Art und Konzept als Daten):** die vier Arten, der Konzept-Satz, die Prüfliste als Abnahme je Vorlage. Vorschlag: Räume ohne Kampf tragen die Art „keine“; „nie zweimal nacheinander“ meint Räume, die direkt oder über Gänge verbunden sind. Mit nur vier Kampfvorlagen braucht diese Regel bald mehr Vorlagen je Art (#215).
- **#1012 (von Hand gesetzte Punkte, Auswahl per Seed):** Die Punkte setzen das Konzept um (Falle in der Mitte, Beute hinten im Feld) und aktivieren tote Arme. Der Seed wählt nur aus. Die Abstandsregel aus dem Issue-Kommentar bleibt.
- **#1013 (mehrere Wege):** Fragen 1 und 2 im Raum, Schleifen auf der Ebene. Schatz-, Geheim- und Bossraum haben laut [ADR 0005](../entscheidungen/0005-ebenen-raeume-durchlauf.md) absichtlich nur einen Zugang und zählen nicht mit. Heute versucht der Generator höchstens zwei Schleifen, garantiert aber keine.
- **#1014 (Risiko mit der Tiefe, Rückweg als Atempause):** Vortrag (19:45): In einem Beispiel ist jedes Teilstück schwerer als das vorige, das lohnt das Absuchen, und der Rückweg ist eine Pause. Heute wachsen Gegner-Budget und Anteil der Fledermäuse schon mit dem Abstand zum Start (`balance.json`), geräumte Räume bleiben offen. Die Truhen-Güte wächst nicht mit: Sie hängt nur von Raumart und Schloss ab. Offen ist vor allem, dass man das Risiko **sieht**, und die Kurve im Balance-Report.
