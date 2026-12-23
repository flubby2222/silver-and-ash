# Der Ring und Zwei Kammern: Messwerte und Urteil (Issue #1408)

**Entwurf, nicht im Spiel eingebaut.** Alle vier Grundrisse nebeneinander: [bogen.png](bogen.png). Kurzauftrag: [KURZAUFTRAG.md](KURZAUFTRAG.md).

## Empfehlung

**Ring B und Zwei Kammern A bauen. Soll nur einer zuerst gespielt werden, dann Ring B.**

- **Ring B** hat als einziger Ring ein Inneres: Die Kiste liegt im Kern, und von T1 aus blickt man geradewegs in den Durchgang. In der Mitte entscheidet man neu, in welchen der beiden Kreise man läuft. Ring A kennt nur eine Antwort: weiter im Kreis.
- **Zwei Kammern A** zeigt schon von der Tür aus beide Durchgänge. Die Aufgabe ist sofort klar. In B ist die Südöffnung 8 m breit und wirkt eher wie eine Halle mit Knick.

## Zahlen

Gemessen mit `tools/raum_messen.py`, Tempo aus `assets/balance.json` (Spieler 6 m/s, Ghul 5 m/s).

| | Ring A | Ring B | Kammern A | Kammern B |
| --- | --- | --- | --- | --- |
| Raster in Zellen, mit Rand | 18 × 12 | 16 × 14 | 14 × 16 | 16 × 12 |
| Bodenfläche | 512 m² | 544 m² | 576 m² | 496 m² |
| davon ohne Eingangszonen | 416 m² | 448 m² | 480 m² | 424 m² |
| Türplätze | 4 | 4 | 4 | 3 |
| Engste Stelle | 4 m | 4 m | 4 m | 4 m |
| Mögliche Lagen für 6 × 6 m, ohne Zonen und Kiste | 22 | 18 | 23 | 29 |
| Rundwege | 50 m | 39 und 39 m | 26 m (Mauer), 18 und 18 m (Pfeiler) | 36 m |
| Spieler je Runde | 8,4 s | 6,5 s | 4,4 s / 3,0 s | 6,1 s |
| Ghul je Runde | 10,0 s | 7,8 s | 5,2 s / 3,6 s | 7,3 s |
| Längste Sichtlinie | 33 m | 30 m | 33 m | 30 m |
| Fläche, die man von T1 bis zum Nebel sieht | 32 % | 12 % | 24 % | 32 % |
| Gegnerpunkte Boden / Fledermaus | 18 / 4 | 20 / 3 | 19 / 4 | 20 / 5 |
| davon gültig je Eintrittstür | 12 bis 14 | 12 bis 15 | 12 bis 15 | 12 bis 15 |

- **Zum Vergleich:** Die vier heutigen Kampfräume haben 320 bis 416 m². Die Entwürfe sind also größer, der kleinste um etwa ein Fünftel gegenüber dem größten heutigen.
- **Sichtlinie:** Der Nebel ist ab 18 m dicht. Alles darüber sieht man nicht, die längste Sichtlinie ist deshalb nur ein Vergleichswert.
- **Rundweg:** kürzester Umlauf mit 0,35 m Abstand zur Mauer, ohne Gegner und ohne Kiste.

## Engstellen und Figuren

Breiten aus `BodySizes`: Spieler und Fledermaus 0,70 m, Ghul 0,80 m, Gruftwächter 1,00 m, starker Ghul 1,04 m, Gorm 1,80 m. **Alle passen durch jede 4-m-Stelle, zwei Gruftwächter sogar nebeneinander.** Eine Kiste nimmt davon etwas weg; ihre Breite ist nicht mitgerechnet.

## Vorschlag Eingangszone: 6 m breit, 4 m tief

- **4 m tief:** So weit trägt ein Dash. Wer erschrickt, ist mit einem Dash wieder an der Tür.
- **6 m breit:** Platz, um neben der Tür zur Seite auszuweichen, auch zu zweit.
- **Kein Gegnerpunkt darin, und genug Abstand davor:** Ein Gegner braucht 0,8 s zum Auftauchen. In der Zeit kommt ein Spieler höchstens 10,3 m weit (Ausweichen, Dash, Sprung mit Stiefeln). Mit den 3 m Mindestabstand aus `balance.json` liegt ein gültiger Punkt **mindestens 13,3 m Laufweg vom Zonenrand**. Ohne Sprung und Ausweichen wären es 11,8 m.
- **Folge für #1012:** Kein einziger Punkt ist für alle Türen zugleich weit genug weg, in keinem der vier Räume. Das Spiel müsste die Punkte also **nach der Tür wählen, durch die man eintritt**. Heute entscheidet es beim Erzeugen der Ebene und beachtet `G` und `B` in der Vorlage nicht.
- **Warum zwölf Punkte je Tür:** Das größte Budget (24) reicht für zwölf Ghule. Der kleinste Abstand zweier Punkte ist 2,8 m (gefordert 2,5 m).

## Die vier Fragen

### Der Ring

| | A: Umgang um den Grabblock | B: Gespaltener Kern |
| --- | --- | --- |
| **Wo betretbar?** | vier Seiten; T1 blickt am Block vorbei in die Westgasse | vier Seiten; T1 blickt in den Durchgang durch den Kern |
| **Wohin verlässt man ihn?** | durch jede andere Tür, immer in zwei Richtungen um den Block | außen herum oder quer durch den Kern |
| **Wie bewegt sich der Spieler?** | im großen Kreis: Halle 8 m breit zum Schießen, Südgalerie 4 m zum Schlagen | in zwei Kreisen, die sich im Kern berühren; West und Süd 8 m breit, Nord und Ost 4 m |
| **Gegner und Projektile?** | Ghule teilen sich am Block. Blutgeschosse fliegen in der Nordhalle weit, um die Ecke nie. | Ghule kommen aus dem Kern oder von außen. Der Knick stoppt Schüsse bis auf einen schmalen Streifen. |

### Zwei Kammern

| | A: Pfeilerkammer | B: Innere Kammer |
| --- | --- | --- |
| **Wo betretbar?** | T1 und T2 in der Vorhalle, T3 und T4 in der Pfeilerkammer | T1 in der inneren Kammer, T2 und T3 im Umgriff |
| **Wohin verlässt man ihn?** | durch einen der zwei Durchgänge in die andere Kammer | nach Westen (4 m breit) oder Süden (8 m breit) |
| **Wie bewegt sich der Spieler?** | hält einen Durchgang, weicht um die Mauer oder um einen Pfeiler aus | räumt die Kammer, bricht dann in den Umgriff aus |
| **Gegner und Projektile?** | Ein Ghul läuft in 2,6 s um die halbe Mauer in den Rücken. Schüsse gehen nur durch die Durchgänge. | Ein Ghul braucht 3,6 s um die halbe Sperre. Durch die Südöffnung schießen Fledermäuse frei hinein. |

## Prüfliste aus dem Levelbaukasten

Beurteilt am Plan, nicht gespielt.

| Nr. | Frage | Ring A | Ring B | Kammern A | Kammern B |
| --- | --- | --- | --- | --- | --- |
| 1 | Mehr als ein Weg, kein Engpass | ja | ja | ja | ja |
| 2 | Im Kreis um eine Sperre | ja | ja, zweimal | ja, dreimal | ja |
| 3 | Layout-Art und Konzept klar | ja | ja | ja | knapp |
| 4 | Bereiche verschieden | ja | ja | ja | ja |
| 5 | Zwei Vorgehensweisen | knapp | ja | ja | ja |
| 6 | Sichtbar, woher Gegner kommen | **offen** | **offen** | **offen** | **offen** |
| 7 | Aus Bedrängnis heraus | ja | ja | ja | ja |
| 8 | Jeder Bereich hat einen Grund | ja | ja | ja | ja |
| 9 | Sichtschutz und Schusslinie | ja | ja | ja | ja |
| 10 | Eingangszone, zwei Türen, 6 × 6 m | ja | ja | ja | ja |
| 11 | Last auf Mauerwerk | ja | ja | ja | ja |
| 12 | Ohne Props gespielt | nein, noch nicht | nein, noch nicht | nein, noch nicht | nein, noch nicht |
| 13 | Kombo schlägt Einzelwaffe | ungeprüft | ungeprüft | ungeprüft | ungeprüft |

- **Zu 6:** Von der Tür aus liegt kein gültiger Gegnerpunkt im sichtbaren Bereich. Das ist fair, aber man sieht das Auftauchen nicht. Ob ein Geräusch oder ein Zeichen reicht, muss das Spiel zeigen.
- **Zu 11:** Jede freie Zelle liegt in genau einem Gewölbefeld (4 × 4, 4 × 8 oder 8 × 8 m), und jede Feldecke berührt Mauerwerk. Die Felder stehen in den `.plan.json`-Dateien. In den Spielbildern ist die Decke noch flach.

## Bekannte Schwächen

- **Alle vier:** In den 4 m breiten Gängen kann eine Fledermaus ihren Kreis (4 bis 6 m Radius) nicht fliegen. Der Lichtring des Gruftwächters (4 m Radius) füllt sie ganz; es gibt aber immer einen zweiten Weg.
- **Ring A:** Der Spieler ist schneller als der Ghul und kann endlos im Kreis laufen und schießen. Das schwächt die Klinge.
- **Ring B:** Die Mitte wird unübersichtlich, wenn viele Gegner zugleich hineindrängen. T1 sieht nur 12 % des Raums.
- **Kammern A:** größter Raum. Die Kiste steht zwischen den Pfeilern und macht dort den Weg schmaler.
- **Kammern B:** T1 führt direkt in die Kammer, dann entfällt das Hineinkämpfen. Wer drinnen bleibt, hat vermutlich einen zu sicheren Platz. Nur drei Türplätze.

## Geprüft

- **Vorlagen durch den echten Loader:** alle vier angenommen (`SilverAndAsh.Game --room <datei> --photo entrance --hidden`, Debug-Build, Spielcode unverändert).
- **Gegenprobe mit drei absichtlich kaputten Dateien:** alle abgelehnt, Exit-Code 1, kein Bild. „The floor is not connected: column 4 can't be reached from the rest.“ (Durchgänge zugemauert), „Door slot '+' in column 1 sits in a corner“, „Unknown symbol 'X' in column 2.“
- **Bilder auf Augenhöhe** (`bilder/*-eingang.png`): aus dem Spiel, Blick aus T1. Alle anderen Türplätze sind in dieser Vorschau zugemauert.

## Ungeprüft

- Nicht gespielt, kein Bot-Lauf, kein Einbau in den Ebenen-Generator (Drehen, Spiegeln, Türen zu Nachbarräumen).
- Die Gegnerpunkte sind gerechnet, nicht im Kampf erprobt.

## Neu erzeugen

```
python tools/raum_messen.py design/proben/raeume/konzeptraeume-1408/combat/*.txt
blender --background --python tools/raum_grundriss.py -- <ausgabeordner> <vorlagen> --fotos <ordner> --bogen <datei.png>
```
