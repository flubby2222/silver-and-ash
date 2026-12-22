# Brunnen „Sirius' Relief“ – Probe zur Überarbeitung (#1410)

## Urteile

- **Runde 1**, der Mensch, wörtlich: „Der Hundebrunnen gefällt mir vom design her. Allerdings passt der hund mir nicht
  thematisch. Die spitze des quellsteins sehe ich da“
- **Runde 2** (dieser Stand): Aufbau, Maße, Stern und beide Zustände bleiben. Oben sitzt die Spitze des Quellsteins (Entwurf B)
  statt des Hundes. Dass auch die vier Hundeköpfe entfallen, ist eine Annahme der Leitung; an ihrer Stelle sitzen
  gotische Ausgüsse ohne Tier und Gesicht. Urteil steht aus.

## Kurzauftrag

- **Was und wo:** ein freistehender Laufbrunnen in einem ruhigen Raum je Ebene. Man wirft eine Münze ein; danach steht er leer.
- **Gebaut von:** den Steinmetzen des Hauses, dem die Gewölbe gehörten, über einer Quelle, die sie beim Graben fanden.
  Die Spitze setzt ihr ein Turmdach auf, als stünde darunter eine Kapelle.
- **Der Name:** Die Quelle soll in den Nächten gestiegen sein, in denen Sirius, der Hundsstern, aufging. Der Stern am
  Becken erinnert daran, ein Hund kommt nicht mehr vor.
- **Benutzt von:** Jägern vor dem Abstieg. Münzen im Becken und auf dem Rand sind ihre Gaben.
- **Alter:** einige hundert Jahre, gepflegt gebaut, danach sich selbst überlassen: Moos an Fuß und Wasserlinie, ein Fugenversatz am Rand.
- **Stimmung:** der eine freundliche Ort der Ebene. Wasser ist das Hellste im Raum; ist es fort, bleibt ein stiller, trockener Stein.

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

## Entwürfe aus Runde 1 (`ansichten/entwuerfe.png`)

| Entwurf | Dreiecke bereit/verbraucht | Urteil |
|---|---|---|
| **A Vier Hunde** (empfohlen) | 964/756 | Erzählt den Namen: Hund blickt nach oben, vier Hundeköpfe speien das Wasser. |
| B Quellstein | 320/240 | Ruhigstes Fernsignal, wirkt aber wie ein Grabmal. |
| C Dreischaler | 680/456 | Größter Unterschied der Zustände, wirkt aber wie eine Torte. |

Runde 1 arbeitete A aus, mit dem geschlossenen Wasserschleier aus B, weil A aus 10 m zu schwach war. Runde 2 behält das
und nimmt zusätzlich Sims und Spitze aus B.

## Maße und Prüfwerte

| | im Spiel | Runde 1 | Runde 2 |
|---|---:|---:|---:|
| Dreiecke bereit/verbraucht | 372/264 | 996/756 | 992/662 |
| Höhe | 2,30 m | 2,30 m | 2,30 m |
| Sockelradius | 0,98 m | 0,97 m | 0,97 m |
| Pixel mit sichtbarem Unterschied der Zustände, 4 m | 1550 | 2548 | 2633 |
| dasselbe, 10 m | 100 | 238 | 236 |

Sichtbar heißt: mindestens 20 von 255 Stufen in einem Farbkanal, gemessen an `vorher_nachher.png` (Runde 1) und
`runde1_runde2.png` (Runde 2).

- `check_closed.py`: beide Dateien geschlossen, 0 offene Kanten.
- `textur_pruefen.py`: 128 x 256, 26 Farben, alle aus der Palette (gemessen vor dem Verkleinern, das Skript liest keine Palettenbilder).
- `texeldichte.py`: Stein im Median 62 px/m, Fälle 67 px/m, Wasserflächen 45 bis 47 px/m, einzelne Münzen bis 134 px/m.
- Zwei Läufe ergeben bytegleiche Dateien (`textur.png` ist danach verlustfrei verkleinert).

## Schattierung

Verdeckung und Schlagschatten sind je Texel gebacken und auf Palettenstufen gelegt (`ansichten/schattierung.png`). Teilen
sich mehrere Seiten ein Feld, wird die frei sichtbare zuletzt gebacken. Sonst erbt sie den Schatten der Ausgüsse.
`brunnen.py` bricht ab, wenn sich zwei Felder der Stein-Textur überlappen. In Runde 2 lag kurz die Oberseite des Simses auf
der Schalenlippe und machte dort dunkle Flecken.

## Für den Einbau

- Teile wie bisher `body`, `column`, `water_basin`, `water_bowl1`, `falls`; **`water_bowl2` entfällt** (zwei Stufen statt drei).
  Anzupassen wären `WellOfSiriusLook.cs` und das Wort „dreistufig“ im Glossar.
- Wasser läuft mit den Werten des Spiels: 4 Bilder, 0,15 s, Verschiebung 0,25 (Becken) und 0,125 (Fälle).
- Höhe und Kollisionsradius (2,3 m und 0,95 m) können bleiben.

## Noch schwach, noch offen

- Das Wasser im Becken besteht aus zwei um 180 Grad gedrehten Hälften, die Wiederholung bleibt also. Seine Texel sind gröber als am Stein.
- Die seitlichen Strahlen sind im Profil dünn und aus 4 bis 10 m schmaler als der vordere.
- Die Münzen liegen auf Höhe des Wasserspiegels, weil das Wasser undurchsichtig ist; aus der Nähe wirken sie, als schwämmen sie.
  Aus 4 m sind sie kaum zu sehen. Im verbrauchten Zustand fehlen sie.
- Die Dreieckszahl liegt knapp unter dem Richtwert von 1000.
- Nicht geprüft: echtes Spielbild mit Laterne und Spiellicht, Laufzeitverhalten, Zusammenspiel mit dem Benutzen-Hinweis.
  Die Spielbilder hier sind in Blender nachgebaut.

## Neu bauen

Ohne Angabe entsteht Runde 2. `BRUNNEN_FASSUNG=hund` baut die Hunde-Fassung aus Runde 1 als `brunnen_*_hund.glb`.
`ansichten.py` braucht beide.

    blender --background -t 2 --python design/proben/grafik/brunnen-1410/brunnen.py
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/ansichten.py
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/entwuerfe.py -- design/proben/grafik/brunnen-1410/ansichten
