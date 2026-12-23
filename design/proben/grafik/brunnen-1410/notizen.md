# Brunnen „Sirius' Relief“ – Probe zur Überarbeitung (#1410)

## Urteile

- **Runde 1**, der Mensch, wörtlich: „Der Hundebrunnen gefällt mir vom design her. Allerdings passt der hund mir nicht
  thematisch. Die spitze des quellsteins sehe ich da“
- **Runde 2**: Aufbau, Maße, Stern und beide Zustände bleiben. Oben sitzt die Spitze des Quellsteins (Entwurf B)
  statt des Hundes. Dass auch die vier Hundeköpfe entfallen, ist eine Annahme der Leitung; an ihrer Stelle sitzen
  gotische Ausgüsse ohne Tier und Gesicht. Gefragt war: so übernehmen oder Wasserstrahlen und Münzen nachbessern.
  Der Mensch, wörtlich: „Nachbessern“
- **Runde 3** (dieser Stand): Form, Spitze, Ausgüsse und Stein unverändert. Die Strahlen sind breiter und tiefer, die Münzen
  liegen in Gruppen unter dem Wasser. Der Mensch, wörtlich (23.12.2026): „Ja, übernehmen“. Genannt war ihm: Die Münzen
  sind auf die Wasserfläche gemalt, aus 4 m nur goldene Punkte, ganz nah gezackte Ränder.

Der Einbau ins Spiel ist #1423. Alle Bilder in `ansichten/` stammen aus Blender, nicht aus dem Spiel. Zwischenstände, weitere
Einzelbilder und die Bewegung liegen auf dem Branch `chore/brunnen-ueberarbeitung-1410`.

## Kurzauftrag

- **Was und wo:** ein freistehender Laufbrunnen in einem ruhigen Raum je Ebene. Man wirft eine Münze ein; danach steht er leer.
- **Gebaut von:** den Steinmetzen des Hauses, dem die Gewölbe gehörten, über einer Quelle, die sie beim Graben fanden.
  Die Spitze setzt ihr ein Turmdach auf, als stünde darunter eine Kapelle.
- **Der Name:** Die Quelle soll in den Nächten gestiegen sein, in denen Sirius, der Hundsstern, aufging. Der Stern am
  Becken erinnert daran, ein Hund kommt nicht mehr vor.
- **Benutzt von:** Jägern vor dem Abstieg. Münzen im Becken und auf dem Rand sind ihre Gaben.
- **Alter:** einige hundert Jahre, gepflegt gebaut, danach sich selbst überlassen: Moos an Fuß und Wasserlinie, ein Fugenversatz am Rand.
- **Stimmung:** der eine freundliche Ort der Ebene. Wasser ist das Hellste im Raum; ist es fort, bleibt ein stiller, trockener Stein.

Diese Geschichte, auch der Aufgang des Sirius, ist ein Vorschlag des Designers. Der Mensch hat sie nicht beurteilt; sie ist kein
festgelegtes Weltwissen.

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

| | im Spiel | Runde 1 | Runde 2 | Runde 3 |
|---|---:|---:|---:|---:|
| Dreiecke bereit/verbraucht | 372/264 | 996/756 | 992/662 | 978/662 |
| Höhe | 2,30 m | 2,30 m | 2,30 m | 2,30 m |
| Sockelradius | 0,98 m | 0,97 m | 0,97 m | 0,97 m |
| Pixel mit sichtbarem Unterschied der Zustände, 4 m | 1550 | 2548 | 2633 | 2794 |
| dasselbe, 10 m | 100 | 238 | 236 | 281 |

Sichtbar heißt: mindestens 20 von 255 Stufen in einem Farbkanal, gezählt an Spielbildern mit gleicher Kamera:
Spielmodell und Runde 3 mit `vergleich.py`, Runde 2 mit `ansichten.py`, Runde 1 mit den Bildern dieser Runde.
`vorher_nachher.png` und `kneiftest_vorher_nachher.png` zeigen das heutige Spielmodell gegen das angenommene Stück (Runde 3) aus
2, 4 und 10 m. Das ältere `vorher_nachher.png` mit dem Hundebrunnen (Runde 1) liegt nur auf dem Arbeits-Branch
`chore/brunnen-ueberarbeitung-1410`.

- `check_closed.py`: beide Dateien geschlossen, 0 offene Kanten.
- `textur_pruefen.py`: 128 x 256, 31 Farben, alle aus der Palette (gemessen vor dem Verkleinern, das Skript liest keine Palettenbilder).
- `texeldichte.py`: Stein im Median 62 px/m, Fälle 63 px/m, Wasserflächen 45 bis 47 px/m, Münzgruppen 80 px/m.
- Zwei Läufe ergeben bytegleiche Dateien (`textur.png` ist danach verlustfrei verkleinert).
- Der verbrauchte Zustand sieht aus 2 m Bildpunkt für Bildpunkt aus wie in Runde 2.

## Münzen unter Wasser: warum gemalt

`WellOfSiriusView` zeichnet alle Teile im festen Durchgang, dort setzt `level.fs` die Deckkraft auf 1. Einen halbdurchsichtigen
Durchgang gibt es (`LevelShader.BeginSeeThrough`, genutzt für Staub und Flugspuren), er muss aber nach allem Festen laufen.
Echtes Durchscheinen bräuchte also eine Änderung an `WellOfSiriusView` und `WorldPainter`. Deshalb sind die Münzen gemalt:
Vier Ausschnitte des Wasserspiegels tragen ein feineres Bild mit demselben Wasser, fahlen Münzen, dünnem Schatten und Wellen
darüber. Sie gehören zum Teil `falls`, weil ihre vier Bilder wie dort 16 Pixel auseinander liegen. Es blinkt je Bild ein Teil der Münzen.
Der Beuteton Orange (Legendary) kommt nicht vor.

## Schattierung

Verdeckung und Schlagschatten sind je Texel gebacken und auf Palettenstufen gelegt (Vergleichsbild `schattierung.png`, entsteht mit `ansichten.py`). Teilen
sich mehrere Seiten ein Feld, wird die frei sichtbare zuletzt gebacken. Sonst erbt sie den Schatten der Ausgüsse.
`brunnen.py` bricht ab, wenn sich zwei Felder der Stein-Textur überlappen. In Runde 2 lag kurz die Oberseite des Simses auf
der Schalenlippe und machte dort dunkle Flecken.

## Für den Einbau

- Teile wie bisher `body`, `column`, `water_basin`, `water_bowl1`, `falls`; **`water_bowl2` entfällt** (zwei Stufen statt drei).
  Anzupassen wären `WellOfSiriusLook.cs`, „three-tier“ im Kommentar von `WellOfSirius.cs` und das Wort „dreistufig“ im Glossar.
- Wasser läuft mit den Werten des Spiels: 4 Bilder, 0,15 s, Verschiebung 0,25 (Becken) und 0,125 (Fälle).
- Höhe und Kollisionsradius (2,3 m und 0,95 m) können bleiben.

## Noch schwach, noch offen

- Das Wasser im Becken besteht aus zwei um 180 Grad gedrehten Hälften, die Wiederholung bleibt also. Seine Texel sind gröber als am Stein.
- Die Münzen sind gemalt: Beim Vorbeigehen verschieben sie sich nicht gegen das Wasser. Ganz nah sind ihre Ränder gezackt,
  und die gerade blinkenden Münzen wirken näher an der Oberfläche als die übrigen.
- Aus 4 m sind die Münzen nur einzelne goldene Bildpunkte, im Kneif-Test aus 4 m verschwinden sie.
- Aus 10 m bleibt vom Wasser im Kneif-Test nur ein schwacher blauer Schimmer; im Spielmodell ist dort fast nichts zu sehen.
- Genau von der Seite in Spielauflösung (`strahl_seite_spielbild.png`, 854 x 480, 2 und 4 m): Die beiden seitlichen Strahlen sind aus 2 m
  klar als Wasser zu lesen, mit Bogen, Streifen und Schaumfuß. Aus 4 m sind sie nur etwa 4 bis 8 Bildpunkte breit, aber noch als Wasser erkennbar.
- Nach dem Urteil vom 23.12.2026 entstanden und dem Menschen dabei nicht vorgelegt: `strahl_seite_spielbild.png`, `vorher_nachher.png` (heutige
  Fassung), `kneiftest_vorher_nachher.png` und die 10-m-Zeile in `kneiftest_runde3.png`. Modell und Textur sind seitdem unverändert.
- Gegenüberliegende Münzgruppen sind gleich.
- Die Dreieckszahl liegt knapp unter dem Richtwert von 1000.
- Nicht geprüft: echtes Spielbild mit Laterne und Spiellicht, Laufzeitverhalten, Zusammenspiel mit dem Benutzen-Hinweis.
  Die Spielbilder hier sind in Blender nachgebaut.

## Neu bauen

Ohne Angabe entsteht Runde 3. `BRUNNEN_FASSUNG=hund` baut die Hunde-Fassung mit den heutigen Bausteinen als `brunnen_*_hund.glb`.
`runde1/` und `runde2/` enthalten die Skripte dieser Runden (Commits eb54a78c und 46761a1e), geändert sind nur Pfade und die
Fußzeile der Bilder; sie bauen die damaligen Modelle bytegleich nach. `ansichten.py` baut Runde 2 für den Vergleich selbst.
Es legt neben den Bildern hier auch Einzelbilder und `bewegung.mp4` ab, deshalb am besten einen eigenen Ordner angeben.
„im Spiel“, „vorher“ und „alter Brunnen“ laden den Brunnen aus `assets/models`; nach dem Einbau (#1423) zeigen sie dort den neuen.
`vergleich.py` nimmt deshalb auch zwei beliebige Stände als Dateien an (Aufruf im Kopf des Skripts).

    blender --background -t 2 --python design/proben/grafik/brunnen-1410/brunnen.py
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/ansichten.py -- <ausgabeordner>
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/vergleich.py -- <ausgabeordner>
    blender --background -t 2 --python design/proben/grafik/brunnen-1410/entwuerfe.py -- <ausgabeordner>
