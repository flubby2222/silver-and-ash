# Brunnen „Sirius' Relief“ – Probe zur Überarbeitung (#1410)

## Kurzauftrag

- **Was und wo:** ein freistehender Laufbrunnen in einem ruhigen Raum je Ebene. Man wirft eine Münze ein; danach steht er leer.
- **Gebaut von:** den Steinmetzen des Hauses, dem die Gewölbe gehörten, zum Gedenken an die Jagdhunde. Der Name kommt vom Hundsstern.
- **Benutzt von:** Jägern vor dem Abstieg. Münzen im Becken sind ihre Gaben.
- **Alter:** einige hundert Jahre, gepflegt gebaut, danach sich selbst überlassen: Moos an Fuß und Wasserlinie, ein Fugenversatz am Rand.
- **Stimmung:** der eine freundliche Ort der Ebene. Wasser ist das Hellste im Raum; ist es fort, bleibt ein wachender Hund aus Stein.

Diese Geschichte ist ein Vorschlag des Designers, kein festgelegtes Weltwissen.

## Schwächen des bisherigen Brunnens

- Das Wasser fällt als dünne eckige Stäbe von Schalenrändern, ohne Ausguss; im Becken grobe, gestreckte Texel.
- Die Münzen sind ein bis zwei Texel groß und lesen sich als gelbe Rechtecke.
- Die Säule sieht nach Holz aus und endet in einer kahlen Spitze. Nichts erzählt den Namen.
- Die Schalenränder tragen gestauchtes Mauerwerk, das Becken wirkt wie eine Ziegelwand, kaum gebackene Schattierung.
- Aus 10 m unterscheiden sich die Zustände nur durch dünne blaue Striche.

## Vorbilder (nur angesehen, nichts gespeichert)

- Achteckiger Brunnen, Padua um 1450, V&A: Löwenmäuler als Ausgüsse. https://collections.vam.ac.uk/item/O119330/octagonal-fountain-fountain-unknown
- Brunnenhaus Kloster Maulbronn: Schalen auf einem Pfeiler (nur im Suchergebnis gesehen).
- Lavabo St Nicholas Priory, Exeter, um 1170: Pfeiler mit Ausgüssen rundum (nur im Suchergebnis gesehen).

## Entwürfe (`ansichten/entwuerfe.png`)

| Entwurf | Dreiecke bereit/verbraucht | Urteil |
|---|---|---|
| **A Vier Hunde** (empfohlen) | 964/756 | Erzählt den Namen: Hund blickt nach oben, vier Hundeköpfe speien das Wasser. |
| B Quellstein | 320/240 | Ruhigstes Fernsignal, wirkt aber wie ein Grabmal. |
| C Dreischaler | 680/456 | Größter Unterschied der Zustände, wirkt aber wie eine Torte. |

Ausgearbeitet ist A. Der geschlossene Wasserschleier unter dem Hund kam aus B dazu, weil A aus 10 m zu schwach war.

## Maße und Prüfwerte

| | bisher | neu |
|---|---:|---:|
| Dreiecke bereit/verbraucht | 372/264 | 996/756 |
| Höhe | 2,30 m | 2,30 m |
| Sockelradius | 0,98 m | 0,97 m |
| Pixel mit sichtbarem Unterschied der Zustände, 4 m | 1550 | 2548 |
| dasselbe, 10 m | 100 | 238 |

Sichtbar heißt: mindestens 20 von 255 Stufen in einem Farbkanal, gemessen an `vorher_nachher.png`.

- `check_closed.py`: beide Dateien geschlossen, 0 offene Kanten.
- `textur_pruefen.py`: 128 x 256, 27 Farben, alle aus der Palette.
- `texeldichte.py`: Stein im Median 61 bis 62 px/m, Wasser 47 bis 75 px/m.
- Zwei Läufe ergeben bytegleiche Dateien (`textur.png` ist danach verlustfrei verkleinert).

## Schattierung

Verdeckung und Schlagschatten sind je Texel gebacken und auf Palettenstufen gelegt (`ansichten/schattierung.png`). Teilen
sich mehrere Seiten ein Feld, wird die frei sichtbare zuletzt gebacken. Sonst erbt sie den Schatten der Hundeköpfe.

## Für den Einbau

- Teile wie bisher `body`, `column`, `water_basin`, `water_bowl1`, `falls`; **`water_bowl2` entfällt** (zwei Stufen statt drei).
  Anzupassen wären `WellOfSiriusLook.cs` und das Wort „dreistufig“ im Glossar.
- Wasser läuft mit den Werten des Spiels: 4 Bilder, 0,15 s, Verschiebung 0,25 (Becken) und 0,125 (Fälle).
- Höhe und Kollisionsradius (2,3 m und 0,95 m) können bleiben.

## Noch schwach, noch offen

- Aus 10 m ist der Hund eine Figur, aber nicht sicher als Hund zu erkennen.
- Das Wasser im Becken wiederholt sich je Achtel gespiegelt; von schräg oben sieht man das Muster.
- Die Dreieckszahl liegt knapp unter dem Richtwert von 1000.
- Nicht geprüft: echtes Spielbild mit Laterne und Spiellicht, Laufzeitverhalten, Zusammenspiel mit dem Benutzen-Hinweis.
  Die Spielbilder hier sind in Blender nachgebaut.

## Neu bauen

    blender --background -t 2 --python design/proben/grafik/brunnen-1410/brunnen.py
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/ansichten.py
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/entwuerfe.py -- design/proben/grafik/brunnen-1410/ansichten
