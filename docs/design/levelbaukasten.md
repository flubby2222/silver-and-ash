# Levelbaukasten: die Raum-Regeln

Issue #1010. Stand 2026-12-22. Die Entscheidungen hat der Mensch am 22.12. im Grilling (Befragung zum Plan) bestätigt: „Ja, so bauen“. Das Dokument selbst und drei Vorschläge daraus hat er am 22.12. bestätigt: „Passt, mergen“ ([#1011](https://github.com/flubby2222/silver-and-ash/issues/1011)).

## Kurzfassung

- Maßstab jedes Kampfraums ist die **Kombo aus Nah- und Fernkampf**.
- Räume bauen wir von Hand, der Zufall wählt nur aus. Nie zweimal dasselbe Konzept nacheinander.
- Kampfraum: je Tür eine ruhige Eingangszone, mindestens zwei Türplätze, 6 × 6 m freie Fläche. Jede Ebene hat einen Rundweg.
- Höhen: Kampfräume 6 m, Nebenräume 3,5 bis 4,5 m, zwei Ebenen 8 m. Hinauf nur über Treppen.
- Große Props stehen fest in der Raumvorlage, die kleinen in Zonen; alles ergibt statisch Sinn, jeder Raum wird zuerst ohne Props gespielt.
- Jedes Licht im Raum hat eine sichtbare Quelle.
- Zuerst kommen **Der Ring**, **Zwei Kammern** und die **Halle mit Empore**.
- Vieles davon gibt es noch nicht: Unten steht getrennt, was es heute gibt und was mit welchem Issue kommt.

## Die Entscheidungen

### Spielfluss und Konzept

Für jeden Kampfraum werden vier Fragen beantwortet:

1. Wo ist er betretbar?
2. Wohin verlässt man ihn?
3. Wie bewegt man sich darin?
4. Wie bewegen sich die Gegner, samt den Flugbahnen ihrer Projektile?

- Jede normale Gegnerart kann in jedem Kampfraum vorkommen, im Rahmen der Balancing-Regeln. Bosse stehen nur in Bossräumen.
- Räume entstehen von Hand. Dasselbe Konzept kommt nie zweimal nacheinander: Zwei Kampfräume, die direkt oder über Gänge verbunden sind, bekommen nie dasselbe.
- Start-, Schatz- und Geheimräume haben kein Kampfkonzept und keine Layout-Art (Wert „keine“). Das geht dem Abnahmekriterium von #1011 vor, soweit es für jede Vorlage eine Layout-Art verlangt.
- Ein Kampfraum hat mindestens zwei Türplätze, je Tür eine ruhige Eingangszone und eine freie Fläche von 6 × 6 m. Alle Gegner erscheinen auf einmal und verteilt.
- Kein Gegner-Punkt liegt näher am Rand einer Eingangszone als die größte Strecke, die ein Spieler in der Auftauchzeit zurücklegt, plus 3 m (#1012), zusammen rund 15 m. Ist ein Raum dafür zu klein, steht das in der Vorlage (`entrance: short`), und dort gilt die Laufzeit-Regel aus #987. Das trifft heute auf alle vier Kampfräume zu: Ihre tiefsten Felder liegen 11 bis 20 m hinter der nächsten möglichen Tür.
- Jede Ebene hat mindestens einen Rundweg.

### Höhen, Statik, Props, Licht

- **Höhen:** Kampfräume 6 m, Nebenräume 3,5 bis 4,5 m. Räume mit zwei Ebenen 8 m: 2,75 m frei unter der Empore, Platte 0,25 m, 5 m darüber.
- **Treppen und Geländer:** Hinauf geht es nur über Treppen. Geländer halten auf, wer läuft, aber keine Schüsse. In der Demo gibt es keine Gruben.
- **Schüsse durch Holz** (der Mensch am 23.12., [#1406](https://github.com/flubby2222/silver-and-ash/issues/1406), noch nicht gebaut): „Durch die Holztreppe sollte man schießen können“ und „Durch holzboden ebenfalls“. Platte und Treppe brauchen dafür ein Material (Holz oder Stein) im Level-Format.
  - **Holztreppe:** hält auf, wer läuft, aber keine Schüsse und Projektile, von allen Seiten, auch von unten durch die Stufen.
  - **Holzboden einer Empore:** Schüsse und Projektile gehen hindurch, von oben und von unten; Körper trägt und stoppt er weiter.
  - **Stein:** Steintreppe und Stein-Empore stoppen Schüsse und Projektile; die Stein-Empore stoppt auch die Sichtlinie.
  - Vorläufig (Leitung), Holztreppe: Das gilt für Spieler und Gegner, die Gegner sehen hindurch, und die ganze Treppe ist durchlässig, nicht nur die Lücken zwischen den Stufen. Sie ist unzerstörbar, sonst wäre die Empore nicht mehr erreichbar.
  - Vorläufig (Leitung), Holzboden: Gegner sehen und zielen nicht hindurch, weil der Spieler sie dort auch kaum sieht.
- **Statik:** Alles muss statisch Sinn ergeben. Keine Holzböden und Holzdecken in den Katakomben; Holzemporen und die Balken im Erdraum sind erlaubt. Gewölbefelder sind 4 × 4 oder 8 × 8 m, Säulen stehen nur an Feldecken.
- **Große Props stehen fest** (der Mensch am 24.12.2026, [#1012](https://github.com/flubby2222/silver-and-ash/issues/1012)): „Die Props sollten glaube ich doch nicht random in den Räumen spawnen“, dann „Zumindest die großen nicht“. Sie stehen in der Raumvorlage und werden nicht per Zufall verteilt; beim Drehen und Spiegeln des Raums wandern sie mit. Das ersetzt für sie Punkt 6 des Prop-Grillings vom 17.11.2026 ([#214](https://github.com/flubby2222/silver-and-ash/issues/214)).
  - Vorläufig (Leitung): Groß ist, was den Weg versperrt oder Deckung gibt (etwa Sarg, Sarkophag, Altar, Statue, Strohbett, Käfig, Karren, Regal, Betbank, Kamin, Kohlebecken, Tisch, Kisten- und Fassstapel, Fass). Kleines (etwa Eimer, Urne, Krug, Kürbis, Bücherstapel, Kerzen, Knochen, Spinnweben) darf je Lauf wechseln, aber nur auf von Hand gesetzten Plätzen; der Seed entscheidet. Abwechslung bei den großen Stücken kommt aus mehreren Vorlagen.
- **Prop-Zonen:** klein, 2 × 2 m oder 2 × 4 m, ausgerichtet an Wand, Ecke oder frei. Deckungszonen sind immer gefüllt, Zierzonen dürfen leer bleiben.
- **Zerbrechen:** Holz und Ton zerbrechen durch Nah- und Fernkampf, Stein nie (Ausnahme, vorläufig: die Holztreppe zur Empore). Danach ist der Weg frei, selten liegt etwas Silber darin. Gegner zerstören vorerst nichts.
- **Ohne Props zuerst:** Jeder Raum muss ohne Props spielbar sein und wird so zuerst gespielt.
- **Licht und Kisten:** Das Licht passt zuerst zum Dungeon. Kisten stehen nur an besonderen Orten; dort wird die Beleuchtung eigens abgestimmt.
- **Licht hat immer eine Quelle** (der Mensch am 24.12.2026, [#1409](https://github.com/flubby2222/silver-and-ash/issues/1409)): „Licht sollte immer auch eine Quelle haben.“
  - Auslegung der Leitung: Jede feste Lichtquelle gehört zu einem sichtbaren Stück (Fackel, Kerze, Kohlebecken, Kamin), und das Licht sitzt an dessen Flamme. Kein Licht ohne Modell, auch nicht am Kistenplatz. Geht die Flamme aus oder zerbricht das Stück, geht das Licht aus. Ausnahme ist die Laterne des Jägers: Er trägt sie, sie ist in der Ich-Sicht nicht zu sehen.

### Vorschläge, noch nicht einzeln bestätigt

Drei Leitsätze für alle Räume, aus einem vom Menschen genannten Video zum Leveldesign. **Sie sind ein Vorschlag, keine Regel:** Am 24.12.2026 wurden sie nur zusammen mit der Frage nach den Raum-Konzepten vorgelegt ([#1408](https://github.com/flubby2222/silver-and-ash/issues/1408)), nicht einzeln bestätigt.

- Feuerschein zeigt den Ausgang.
- Gesperrtes sieht immer gleich aus.
- Das Ziel ist von jeder Tür aus sichtbar.

### Umfang

- Die ersten Konzepte: **Der Ring** (Block in der Mitte, Rundweg), **Zwei Kammern** (zwei Durchgänge), **Halle mit Empore** (zwei Treppen, darunter begehbar).
- Demo: 20 Vorlagen, davon 8 Kampfräume, 3 davon mit Höhen. 1.0: rund 25.
- Ein Coop-Set für vier kommt erst, wenn der Solo-Mix stimmt, mit übertragbaren Elementen.

## Heute und kommt

| Thema | Gibt es heute | Kommt mit |
| --- | --- | --- |
| Vorlagen | 14 Textdateien, davon 4 Kampfräume ([Übersicht als Bild](levelbaukasten/raum-konzepte.png)); der Generator wählt per Seed, dreht und spiegelt | mehr Räume (#1408, #215) |
| Konzept und Layout-Art | Zeilen `layout`, `concept` und `idea` in jeder Vorlage ([level-format.md](../level-format.md#raum-vorlagen)); dasselbe Konzept kommt nie zweimal nacheinander (#1011) | |
| Gegner | alle in einer Welle, auf von Hand gesetzten Punkten ([Übersicht als Bild](levelbaukasten/raum-punkte.png)), der Seed wählt aus (#1012); nie in der Eingangszone, mindestens 4 m von Türen, 3 m von Spielern, 2,5 m voneinander | |
| Gegnerarten | Ghule und Fledermäuse (höchstens 3 je Raum); der Gruftwächter (Elite, nicht „normal“) nur kurz vor dem Boss | |
| Nahkampf | keine feste Zahl von Angreifern; ihre Treffer landen nacheinander, aus dem Rücken seltener (`attackTurns` in `assets/balance.json`, #1403) | |
| Kombo-Nachweis | Kombo-Bonus im Spiel; der Kampf-Bot vergleicht Räume (`fight --room`, #1404) und nutzt mit `--both-hands` beide Hände (#1593) | |
| Rundweg | jede Ebene hat einen oder zwei, im Schnitt 1,75; 89 % der Kampfräume haben mindestens zwei Zugänge (#1013) | |
| Höhe | Gang 3,5 m, jeder andere Raum 6 m; das Format kennt Podeste und Gruben, keine Vorlage nutzt sie | je Vorlage (#1405) |
| Empore, Geländer | nicht vorhanden; die Wegsuche kennt eine Ebene | Platte und Treppe mit Material Holz oder Stein (#1406), Wegsuche (#1407) |
| Sperren | Wandzellen, Brunnen, stehende Kisten; Säulen nur im Bossraum | Gewölbe und Säulen (#1401, #284) |
| Props | feste Plätze in acht Raumvorlagen, sie zerbrechen nach Treffern (PR #1707); Kerzenständer brennen (PR #1762) | Zonen (#1012) |
| Kisten | nur in Schatz- und Geheimräumen (#1568) | eigens abgestimmtes Licht am Kistenplatz |
| Licht | Laterne, Mündungsfeuer, Einschlag; feste Lichtquellen, jede an einem sichtbaren Stück (PR #1601), darunter Kerzenständer (PR #1762) | Fackel (#855), Kohlebecken (#1542) |
| Feste Ausstattung | je Vorlage eine Datei `.fittings` mit Bodenmuster, Nischen, Pfeilern, Modellen, Flammen, Lichtern und Schichten auf dem Stein (Moos, Erde, Ruß, Wasser); bisher nur Gorms Halle (#1585) | |

## Die vier Layout-Arten

Quelle: Aubrey Serr, „Designing Radically Non-Linear Single Player Levels“, [GDC-Vortrag](https://www.youtube.com/watch?v=CTBor4rhnQs) (27:40). Gelesen sind nur die automatischen englischen Untertitel; Folien und Bilder sind nicht angesehen. Der Vortrag handelt von ganzen Karten: Die Übertragung auf einzelne Räume und alle Skizzen sind unsere.

Die Zeichen sind die des [Level-Formats](../level-format.md) (`#` Sperre, `.` Boden, `+` Tür, `C` Truhe, 1 Zeichen = 2 × 2 m). Es sind Prinzipbilder, keine fertigen Vorlagen.

```
Symmetrisch         Konzentrisch

######+#######      ######+#######
#............#      #............#
#....#..#....#      #............#
#.C..#..#....#      #..###..###..#
#............#      #..#......#..#
#............#      +.....C......+
#....#..#....#      #..#......#..#
#....#..#..C.#      #..###..###..#
#............#      #............#
#######+######      ######+#######

Knoten              Feld

##+###########      ##############
#....#...#...#      #..C.........#
#............+      #..##....##..#
#....#...#...#      #............#
##.####.####.#      #.....##.....#
#.....#......#      #............#
+............#      +..#......#..#
#.....#......#      #............#
#.....#......#      #............#
##########+###      #######+######
```

| Art | Idee (Vortrag, 10:00–11:40) | Im Schloss (unsere Ableitung) | Kampf (unsere Ableitung) |
| --- | --- | --- | --- |
| Symmetrisch | ruhige Mittellinie, Wahl links oder rechts, zurück zur Mitte | Kapellenschiff, Thronhalle | Mitte für Fernschüsse, Trennwände für kurze Abstände |
| Konzentrisch | außen sicherer, innen das Ziel | Innenhof, Brunnenraum | außen ausdünnen, innen die Klinge |
| Knoten | kleine Lichtungen, vielfach verbunden | Gruft, Kerker | Schuss durch den Durchgang, Klinge in der Kammer |
| Feld | große Fläche, Risiko nimmt zu | Friedhof, lange Halle | vorstoßen und zum Eingang zurückziehen |

**Zu den ersten Konzepten (unsere Einschätzung):** Der Ring ist am ehesten konzentrisch, Zwei Kammern ein Knoten; die Halle legt ihre Art beim Bau fest.

Drei Regeln aus dem Vortrag bleiben:

- **Fläche plus Sperren statt Pfade** (00:47–01:33): erst das Rechteck füllen, dann Sperren hineinstellen.
- **Ein eigenes Konzept je Raum** (11:40–13:40): Konzept und Layout stützen sich.
- **Die ganze Fläche im Spiel** (03:50–05:19): Jeder Arm und jede Ecke braucht Gegner, Beute, Deckung oder eine Abkürzung. Die Eingangszone ist ausgenommen: Ruhe ist ihr Zweck.

## Prüfliste je Vorlage

Jede Frage mit **Ja** zu beantworten; ein **Nein** ist ein Fehler. Kampfräume beantworten alle, Start-, Schatz- und Geheimräume nur 8 und 11. Der Bossraum beantwortet 1 bis 9, 11 und 12 (vom Menschen am 22.12. bestätigt): 10 passt nicht zu seinem einzigen Zugang, 13 vergleicht Kampfräume. Gänge werden nicht geprüft. „Vortrag“ heißt: Er nennt den Fehler selbst (15:12–16:43).

| Nr. | Frage | Fehler bei Nein | Woher |
| --- | --- | --- | --- |
| 1 | Führt aus jedem Bereich mehr als ein Weg, ohne einzigen Engpass? | zu linear | Vortrag |
| 2 | Kann man um mindestens eine Sperre im Kreis laufen? | zu linear | Wir |
| 3 | Ist die Layout-Art erkennbar und das Konzept in einem Satz gesagt? | keine Struktur | Vortrag |
| 4 | Unterscheiden sich die Bereiche in Gefahr oder Nutzen? | zu gleichförmig | Vortrag |
| 5 | Gibt es mindestens zwei sinnvolle Vorgehensweisen? | nur eine Lösung | Vortrag |
| 6 | Sieht man, warum etwas passiert (woher Gegner kommen)? | Zufall ohne sichtbare Ursache | Vortrag |
| 7 | Kann man sich aus Bedrängnis herausarbeiten? | man fühlt sich hilflos | Vortrag |
| 8 | Hat jeder Bereich außer Eingangszonen und Startraum einen Grund, hinzugehen? | Raum wirkt leer | Wir |
| 9 | Gibt es Sichtschutz **und** freie Schusslinie? | eine Waffenart ist nutzlos | Wir |
| 10 | Ruhige Eingangszone je Tür, zwei Türplätze, 6 × 6 m frei? | kein Einstieg, kein Platz | Grilling |
| 11 | Liegt jede Last sichtbar auf Säule, Balken oder Wand, ohne Holzboden oder -decke in den Katakomben? | unglaubwürdig | Grilling |
| 12 | Ist der Raum ohne Props gespielt? | Props verdecken Schwächen | Grilling |
| 13 | Schlägt im Bot-Vergleich die Kombo jede Waffe allein? | Kombo lohnt nicht | Grilling |

## Die heutigen Raumvorlagen

![Alle Raumvorlagen mit Layout-Art und Konzept](levelbaukasten/raum-konzepte.png)

Das Bild zeichnet `tools/raum-konzepte-blatt.ps1` aus den Vorlagen und den deutschen Texten in `levelbaukasten/raum-konzepte.json`; nach jeder neuen oder geänderten Vorlage neu zeichnen.

### Konzepte (Issue #1011, vorläufige Zuordnung)

Gemessen ist im Grundriss ohne Props, von Feldmitte zu Feldmitte: wie viel Prozent des Bodens man von einem Feld im Schnitt sieht, und von welchem Türplatz man am wenigsten sieht.

| Vorlage | Layout-Art | Konzept | Sicht im Schnitt | schlechteste Tür | Was den Raum trägt |
| --- | --- | --- | --- | --- | --- |
| `combat/pillars` | symmetrisch | `four-blocks` | 53 % | 57 % | vier freistehende Blöcke, kein Engpass |
| `combat/niches` | Knoten | `breach` | 40 % | 27 % | ein einziger Durchlass von 2 m zwischen den Hälften |
| `combat/t-crossing` | symmetrisch | `crossroads` | 69 % | 30 % | eine offene Mitte, von der man 92 % des Bodens sieht; ein Block am Fuß |
| `combat/l-hall` | Feld (am wenigsten eindeutig) | `blind-corners` | 69 % | 24 % | zwei Knicke hintereinander, kein freistehender Block |
| `boss/great-hall` | symmetrisch | `breaking-cover` | 100 % ohne Säulen | 100 % | sechs Säulen, die Gorm zerschlägt |

Am nächsten verwandt sind `crossroads` und `blind-corners`: gleich viel Sicht im Schnitt, in beiden ein Feld mit Blick über 92 %. Getrennt sind sie, weil die T-Kreuzung um ihre Mitte geht und einen Umlauf hat, die Winkelhalle dagegen ein Weg um zwei Ecken ist.

### Kein Konzept zweimal nacheinander, gemessen über 1000 Ebenen

`dotnet run tools/room-concepts.cs` baut die Ebenen der Seeds 1 bis 1000 einmal ohne und einmal mit der Regel. `--same` legt Konzepte zusammen und zeigt so, was mit weniger Konzepten wäre:

| | ohne Regel | mit Regel, 4 Konzepte | mit Regel, 3 Konzepte | mit Regel, 2 Konzepte |
| --- | --- | --- | --- | --- |
| Paare mit gleichem Konzept | 3351 von 13689 (24,5 %) | 0 | 0 | 0 |
| nicht baubare Ebenen | 0 | 0 | 0 | 0 |
| geänderte Ebenen | – | 978 | 995 | 1000 |
| Schleifen je Ebene | 1,69 | 1,30 | 1,04 | 0,52 |
| Ebenen ohne Schleife | 66 | 182 | 306 | 569 |

Die vier Konzepte reichen also, und die Regel hängt nicht daran, ob man `crossroads` und `blind-corners` als zwei Konzepte gelten lässt. Der Preis sind weniger Schleifen: Manche zweite Verbindung fiele zwischen zwei Räume mit gleichem Konzept und bleibt deshalb Wand. Die Tabelle zeigt den Stand ohne die Regel zum Rundweg; mit ihr (nächster Abschnitt) sind es wieder mehr als vorher.

### Jede Ebene hat einen Rundweg, gemessen über 1000 Ebenen (Issue #1013)

Der Generator verwirft einen Anlauf mit zu wenigen Schleifen und würfelt mit demselben Seed weiter: Der erste Anlauf muss alle bringen, die `layout.maxLoops` erlaubt, jeder weitere darf eine weniger bringen, aber nie keine. Ein Zugang ist jede Tür und jeder Gang eines Raums. `dotnet run tools/level-ways.cs` misst das über die Seeds 1 bis 1000:

| | vor #1011 | heute |
| --- | --- | --- |
| Schleifen je Ebene | 1,69 | 1,75 |
| Ebenen ohne Schleife / mit einer / mit zwei | 66 / 174 / 760 | 0 / 253 / 747 |
| Kampfräume mit mindestens zwei Zugängen | 87,5 % | 88,6 % |
| alle Räume ohne Gänge mit mindestens zwei Zugängen | 65,0 % | 65,9 % |
| Paare mit gleichem Konzept | 3351 | 0 |

Start-, Schatz-, Geheim- und Bossraum haben mit Absicht nur einen Zugang, deshalb liegt der Anteil über alle Räume tiefer.

### Vorgeschlagene Deckenhöhen

Noch nicht eingebaut: Sichtbares braucht erst die Abnahme des Menschen. Grundlage sind die Ziel-Werte oben (Kampfräume 6 m, Nebenräume 3,5 bis 4,5 m).

| Vorlage | heute | Vorschlag | Warum |
| --- | --- | --- | --- |
| alle vier Kampfräume | 6 m | 6 m | Ziel-Wert; keiner hat zwei Ebenen |
| `boss/great-hall` | 6 m | 6 m | Säulen und Gewölbe sind dafür gebaut, Gorms Keule reicht fast heran |
| Vorraum (fest eingebaut) | 6 m | 6 m | das Bosstor ist 6 m hoch |
| `start/crypt-gate` | 6 m | 4,5 m | größter Nebenraum; der Teleporter ist 2,85 m hoch |
| `treasure/alcoves`, `treasure/crypt` | 6 m | 4,5 m | je 140 m² Boden; der hohe Steinsarg (3,94 m, #1841) braucht mindestens 4 m |
| `treasure/vault` | 6 m | 3,5 m | nur 60 m² Boden, soll eng wirken |
| `secret/shrine` | 6 m | 4 m | klein, wie der andere Geheimraum |
| `secret/nook` | 4 m | 4 m | schon heute so, der Erdraum ist dafür gebaut |
| alle Gänge | 3,5 m | 3,5 m | so hoch wie die Türen |

### Prüfliste, Stand vor #1011

**Unsere Einschätzung aus den Textrastern, nicht im Spiel nachgeprüft.** Die Nummern sind die verletzten Fragen aus 1 bis 9.

| Vorlage | Am ehesten | Verletzt | Warum |
| --- | --- | --- | --- |
| `combat/l-hall` | keine klare (am nächsten Feld) | 1, 2, 3, 7, 8 | unten links ein toter Arm; keine freistehende Sperre |
| `combat/niches` | Knoten mit nur zwei Teilen | 1, 3, 7, 8 | die Hälften hängen an einem einzigen 2-m-Durchlass |
| `combat/pillars` | symmetrisch | 3, 4 | vier gleiche Blöcke: viele Wege, keiner anders |
| `combat/t-crossing` | symmetrisch (Ansatz) | 3, 8 | Umlauf um den Block; Balkenenden mit ungenutztem Türplatz sind leer |
| `boss/great-hall` | symmetrisch | 4 | sechs gleiche Säulen; dass Gorm sie zerschlägt, ist schon eine Art Konzept. Seit #1585 unterscheiden sich die Seiten im Bild: Westen und Tor erhalten, Osten eingestürzt, Süden Kerker |

Zu Frage 10: Alle vier Kampfräume haben mindestens drei Türplätze und ein freies Feld von 6 × 6 m; die Eingangszone hinter jedem Türplatz (6 × 4 m) ist frei von Gegnerpunkten (#1012). Der Bossraum hat absichtlich nur einen Zugang ([ADR 0005](../entscheidungen/0005-ebenen-raeume-durchlauf.md)).

## Reihenfolge

1. Proben: Props, Texturen, Gewölbe und Emporen, Erdraum (#1399 bis #1402).
2. Nach dem 27.12.: Nahkampf-Regeln (#1403, erledigt) und Bot (#1404, erledigt); dazu Raumhöhen (#1405) und #1011 bis #1013.
3. Ring und Zwei Kammern ohne Props, **der Mensch spielt sie** (#1408, erster PR).
4. Platte (#1406), Wegsuche (#1407), dann die Halle (#1408, zweiter PR).
5. Raumlicht (#1409), Props und Kacheln.
6. Die übrigen Räume.
7. Zuletzt #1014: Das Risiko steigt lesbar mit der Tiefe, der Rückweg ist eine Pause. Heute wachsen Gegner-Budget und Anteil der Fledermäuse schon mit dem Abstand zum Start, die Truhen-Güte nicht (nur Raumart und Schloss).

## Feste Ausstattung (Issue #1585)

Ein Raum mit eigener Geschichte bekommt sie als Datei neben seiner Vorlage; das Format steht in [level-format.md](../level-format.md#feste-ausstattung-eines-raums-issue-1585). Beim Zeichnen gilt:

- **Zuerst die Wege:** Festes steht an der Wand. Ein Test lässt Gorm (auch im Ansturm) und Ghule zu jedem festen Stück laufen.
- **Die Tür kann woanders liegen:** Was zum Tor gehört, kommt in eine `group gate`, was zusammengehört, in eine `group`.
- **Decke:** Gewölbeteile verdecken im Kampf nichts.
- **Erde nur im Geheimraum** (Issue #1416): `secret/nook` ist in die Erde gegraben und mit Jochen und Brettern abgestützt, `secret/shrine` und alle anderen Räume bleiben aus Stein. Eine Kiste oder ein Prop steht dort nie an einem Ständer: Zwischen den Jochen sind rund 1,8 m frei, vor der Tür 2,5 m. Der Raum ist 4 m hoch (als einziger mit eigener `ceiling`-Zeile). Seine rissige Wand zeigt auch auf der Erdseite Stein, die Variante der Gegenseite: Rissige Platten aus Erde gibt es nicht (beides vorläufige Entscheidungen der Leitung).

## Offene Punkte

- **Eingangszone:** 6 m breit und 4 m tief hinter jedem Türplatz (#1012, dieselbe Größe wie in den Proberäumen aus #1408). Vorläufig, bis ein Spieltest etwas anderes zeigt.
