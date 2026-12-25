# Modell-Kacheln, Runde 2 (#1517): hohe Wandstücke

Anlass, Urteil des Menschen: „Die Modellkacheln noch nicht. Sie sollten auch Höher ragen können. Wir haben bisher nur packs, die die unteren kacheln abdecken. Sieht dann wahrscheinlich seltsam aus.“

Alle Bilder sind ein **Nachbau** des Spielbilds (`tools/models/raumbild.py`), kein Spielfoto. Es wurde kein Spiel gestartet. Die Bodenstücke aus Runde 1 sind unverändert.

## Ansehen

| Bild (`ansichten/`) | Inhalt |
| --- | --- |
| `abnahme.png` | zwei Wände 10 × 6 m, je aus ca. 5 m und 9 m; darunter Runde 1 gegen Runde 2 an denselben Plätzen aus 9 m |
| `gang.png` | Gang 3,5 m, Augenhöhe und ca. 9 m |
| `turm.png`, `grab.png`, `riss.png`, `speier.png`, `fenster.png`, `fries.png`, `turm_gang.png` | je Stück nah und 9 m, dazu vorn, Seite, hinten, schräg oben |
| `kneiftest.png` | alle Stücke aus 9 m, auf ein Viertel verkleinert |

## Stücke

Module in **absoluter Höhe**: Ursprung am Boden der Wandmitte, Geometrie auf ihrer wirklichen Höhe. Gestapelte Module bekommen dieselbe Lage.

| Stück | Module (`modell/<name>_{a,e,f}`) | Höhe (Ausschnitt) | Breite | Dreiecke | ragt vor |
| --- | --- | --- | --- | --- | --- |
| Fächerturm | `faecher_unten`, `faecher_mitte`, `faecher_krone` | 0 bis 5,25 | 2 | 1644 | 0,09 |
| Fächerstapel Gang | `faecher_unten`, `faecher_krone_gang` | 0 bis 3,00 | 2 | 1066 | 0,08 |
| Hohes Wandgrab | `wandgrab_unten`, `wandgrab_oben` | 0 bis 5,25 | 2 | 1072 | 0,11 |
| Hoher Einsturz | `einsturz_unten`, `einsturz_oben` | 0 bis 5,25 | 2 | 788 | 0,29 (Schutt am Boden) |
| Speier hoch | `speier_hoch` | 3,00 bis 5,50 | 2 | 864 | 0,53 (Kopf, Höhe 3,5 bis 5,1) |
| Vermauertes Fenster | `blendfenster` | 2,75 bis 5,50 | 2 | 320 | 0,16 |
| Schädelfries | `schaedelfries` | 3,25 bis 4,375 | 2 | 990 | 0,09 |

Für den Gang passen außerdem `wandgrab` und `einsturz` aus Runde 1 (bis 2,25 m).

Texturen: 64 px je Meter, höchstens 256 × 512 je Modul, ungefiltert, nur Haupt- und Prop-Palette, 15 bis 31 Farben. Deshalb sind Wandgrab und Einsturz in zwei Module geteilt.

## Verteilung

Beispiele aus `abnahme.png` (fünf Felder, ein Feld Luft zwischen den schweren Stücken):

- **Wand A (gefasst):** Fächerturm, leer, Wandgrab, leer, Speier.
- **Wand B (verfallen):** Schädelfries, Einsturz, leer, Fenster, Fächerturm.

Vorschlag für den Einbau: je 10 m Wand höchstens vier Stücke und mindestens ein leeres Feld, davon höchstens zwei, die vom Boden an aufsteigen; das Wandgrab nur einmal je Raum und in der Wandmitte.

## Höhe und `WallCutout` (Befund aus dem Code)

- **Ein höherer Ausschnitt geht heute schon:** `Level.CheckCutout` erlaubt `Top` bis zur lichten Höhe der Zelle (6 m, auch 8 m). Nichts in `Core` muss dafür geändert werden.
- **Ein zweiter Ausschnitt geht nicht:** `WithWallCutouts` wirft „A wall side can have at most one hole“, und `LevelGeometry.Build` schlägt je Wandseite genau einen nach. Ein Stapel ist deshalb **ein** `WallCutout` über alle Module (lückenlos, gleiche Breite): `From 0`, `To 2`, `Bottom` des untersten, `Top` des obersten.
- Zwei Stücke mit Lücke auf derselben Seite (etwa Fächer unten und Speier oben) gehen nur mit einem glatten Füllmodul dazwischen oder mit einer Änderung in `Core` (mehrere Löcher je Seite). Ich habe keins von beidem gebaut.
- **Gänge (3,5 m):** `Top` darf die Höhe nicht übersteigen. Turm, Grab, Einsturz, Speier, Fenster und Fries gehören nur in Räume mit 6 m; für Gänge gibt es den Fächerstapel 3 m und die Stücke aus Runde 1.
- **8-m-Räume:** Die Stücke passen, enden aber bei 5,5 m; darüber bleiben 2,5 m leer. Ein weiteres Fächermodul (4 bis 6 m) wäre schnell gebaut, ist aber nicht dabei.

## Was der Einbau braucht

1. Je Wandseite eine Liste von Modellen an derselben Lage (Stapel) und genau ein `WallCutout` über die Vereinigung.
2. Je Wandsorte eigene Dateien (`_a`, `_e`, `_f`); weitere Sorten: `kacheln2.py -- --wand b` (Eintrag in `WAENDE` in `../kacheln.py`).
3. Raumhöhe prüfen, bevor ein Stück gesetzt wird.
4. Ecken-Regel aus Runde 1 gilt weiter: je Mauerzelle nur an einer Seite ein tiefes Stück (Tiefe 0,45 m).
5. Leere Knoten `lamp_anchor` (Ampel im Wandgrab, für eine spätere Flamme) und `spout_anchor` (Maul des Speiers).
6. `HERKUNFT.md`, `models.sha256`, Fotos aus dem Spiel.

## Was im Weg stehen kann

- **Wandpfeiler** (heute nur im Showroom): nicht auf dieselbe Wandseite; die Stücke nutzen die Feldbreite bis 2 cm an den Rand.
- **Wandbänder** (#282, abgenommen, noch nicht im Spiel): Der Sockel (0 bis 0,5 m, 6 cm vor) und der Abschluss (oberste 0,5 m, 13 cm vor) müssten an Feldern mit Stück aussetzen. Die Stücke enden bei höchstens 5,5 m (Raum 6 m) und 3,0 m (Gang), also unter dem Abschluss; am Sockel beginnen Turm, Grab und Einsturz im selben Bereich.
- **Gewölbe und Halbsäulen** (#1401) und **Konsolen** (#1522), beides Proben: Unter einem Gewölbe mit Kämpfer bei 3 oder 5 m verdecken Rippen und Schildbögen den oberen Teil. Dort passen nur Stücke unter dem Kämpfer oder mittig im Schildbogen. Konsolen und Säulen nicht auf ein Feld mit Stück.
- Fledermäuse kreisen in 2,0 bis 2,8 m Höhe; die vorspringenden Teile oben (ab 3,4 m) stören sie nicht. Nichts hat Kollision, Bolzen fliegen durch Vorsprünge hindurch bis zur Wandfläche.

## Geändert an gemeinsamen Bausteinen

`tools/models/kachel_bausteine.py` (nur von diesem Issue benutzt): Taschen dürfen jetzt nach oben offen sein (für Stücke, die im Modul darüber weitergehen), und bei Wandstücken, die nicht am Boden beginnen, zählt auch die Unterkante als Naht. `../kacheln.py` baut nur noch, wenn es direkt gestartet wird.

Aus Runde 1 sind fünf Modelle neu gebaut (`einsturz_f`, `grabfaecher_e`, `schaedelreihe_a/e/f`): Vier der committeten Dateien stammten von einem älteren Skriptstand (anders gepackter Atlas), die fünfte ändert sich durch die neue Unterkanten-Naht. Sie sehen im Vergleichsrender gleich aus; die Bilder und das Urteil aus Runde 1 bleiben gültig.

## Prüfungen

- **Geschlossenheit:** alle 33 Modelle ohne offene Kante (`tools/models/check_closed.py`). Der Speier hat wie in Runde 1 Kanten mit mehr als zwei Flächen (angesetzte Teile).
- **Farben:** keine Farbe außerhalb von Haupt- und Prop-Palette; 15 bis 31 Farben je Modell.
- **Texeldichte:** Median 64 px je Meter bei allen Modulen (`tools/models/texeldichte.py`).
- **Nähte** (`bilder2.py naht`): 39 537 Randpunkte gegen die Wandtextur und 8 367 Punkte an den Modulfugen, 0 abweichend. Beim Einsturz ist die absichtlich abgedunkelte Bruchkante ausgenommen.

## Schwächen

- **Kein Spielfoto.** Licht, Nebel und Farbe sind der Nachbau; der Einbau muss das bestätigen.
- **9 m ist dunkel.** Umrisse (Turm, Grabbogen, Riss, Speier, Fenster) lesen sich; Fialen, Ampel, Liegefigur und Grabplatten nicht. Die Ampel braucht beim Einbau eine Flamme oder ein Licht.
- **Schädelfries klein:** aus 9 m nur ein dunkles Band mit hellen Punkten. Er wirkt erst aus der Nähe.
- **Speier:** aus 9 m verschmelzen Kopf, Hörner und Flügel noch teilweise; er steht aber jetzt vor einer dunklen Nische und ist als Form erkennbar.
- **8-m-Räume** bleiben oben 2,5 m leer; ein Modul von 4 bis 6 m fehlt.
- **Ein Ausschnitt je Wandseite:** unten und oben auf demselben Feld geht ohne Füllmodul oder `Core`-Änderung nicht.
- **Gang:** nur der Fächerstapel ist neu; sonst die Stücke aus Runde 1.
- **Wiederholung:** jedes Stück hat eine Fassung; zweimal dasselbe im Blick fällt auf.
- Teile oben am Wandgrab stehen 1,4 cm über die Feldbreite hinaus.
- Die Einzelansichten Seite und hinten zeigen fast nur die Plattendicke; sie belegen wenig.
