# Prüfung zu #1335 – Türrahmen

Stand 20.12.2026, Ausgangscommit `1533f03d`. Blender 5.3, keine neuen Pakete oder Texturen.

## Ergebnis am Modell

Gezählt sind überlappende Dreieckspaare von Flügeln einschließlich Beschlägen gegen beide Rahmenhälften, Wandvariante A, Öffnung nach +z. Der Prüfer zählt auch Berührungen. Die Zahlen sind weder Eindringtiefen noch die Anzahl unabhängiger Schadstellen.

| Tür | Zu vorher | 40° vorher | Offen vorher | Zu / 40° / offen danach | Geprüfte Stellungen danach |
| --- | ---: | ---: | ---: | --- | ---: |
| Holz | 212 | 258 | 310 | 0 / 0 / 0 | 409 |
| Eisen | 271 | 148 | 165 | 0 / 0 / 0 | 389 |
| Boss | 0 | 225 | 335 | 0 / 0 / 0 | 439 |

`probe.py` verwendet `tree` und den Dreiecksvergleich `overlap` aus `tools/models/durchdringung_pruefen.py` direkt an den importierten GLBs. Je 1° in beide Richtungen bis 90° bzw. 80° bei Eisen, zusätzlich je 1 cm auf dem geraden Weg. Maximum danach jeweils null, auch mit Schloss auf dem gesamten geraden Weg. Geschlossen zählt einmal. A–D verwenden dieselbe Geometrie. Zum Wiederholen im Projektstamm mit den jeweiligen Modellen aus dem alten oder neuen Stand und dem neuen Prüfskript:

```powershell
& "D:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 -P design/proben/grafik/tuerrahmen-1335/probe.py -- vorher
& "D:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 -P design/proben/grafik/tuerrahmen-1335/probe.py -- nachher
```

[Vorher](bilder/vorher.png) und [nachher](bilder/nachher.png) zeigen von oben Holz, Eisen und Boss, je 8 m und 3 m Abstand zur Türebene. Spalten von links geschlossen, 40°, ganz offen. Blick von der Seite, zu der die Tür schwenkt. [Offen vom Spieler aus](bilder/offen_nachher.png) zeigt die Gegenrichtung, links 8 m, rechts 3 m. Blender-Ansichten mit 1,60 m Augenhöhe, 70° vertikal, zum hohen Portal hin leicht aufwärts. Die Nahansicht beschneidet das hohe Portal und die zur Kamera geöffneten Flügel. Die Vergleichswände und der Boden dienen der Orientierung. Alle drei Bilder gesichtet.

## Befund und Änderung

- Bei Holz traf das obere Band bereits geschlossen den Bogen. Der Bandansatz lag bei |x| = 0,865 m auf 2,50 m Höhe. Dort erlaubt der Kreis höchstens 0,785 m. Holz und Stein teilten sich außerdem die Bogenkontur. Der Bandansatz liegt jetzt bei 0,74 m.
- Bei Eisen reichten Blatt und Querbänder bis x = −0,995 m in den ab −0,865 m beginnenden Pfosten. Das Blatt endet jetzt beidseits bei 0,86 m. Das Holzblatt endet bei 0,87 m. Die Köpfe haben 0,86 m Halbbreite und 1,4225 m Radius.
- Bei allen drei Türen schwenkten die Spitzen seitlich in die Bogenunterseite und die Beschläge am Drehpunkt ins Gewände. Auch das Bossportal war nur im geschlossenen Zustand frei.
- Entfernt sind bei Holz und Eisen die vier freistehenden senkrechten Pfostenleisten je Rahmen (links und rechts auf beiden Seiten, |z| = 0,9175 bis 0,9375 m) samt ihren separaten Sockel- und Kämpferplatten. Wie beim Bossportal verbindet nun ein massives Gewände den Bogenlauf mit der Türebene. Die kleinen Rahmen haben einen Lauf, das Bossportal drei. Dort gibt es keine freistehende Leiste. Die abgestuften Gewände, Strebepfeiler und Fialen bleiben. Der Führungsbogen des Fallgitters gehört zum Gitter und ist keine seitliche Schiene.
- Die kleinen Rahmen liegen innerhalb von x und z jeweils ±1 m, y von 0 bis 3,50 m. Bogenfuß ±0,875 m, Ansatzhöhe 2 m, Innenradius 1,4375 m und die Absätze an den Pfosten bei ±0,895 bzw. ±0,865 m bleiben. Der Bossrahmen bleibt 4 × 6 m groß.

## Bewegung und Grenzen

Die Spitzbogenform passt nur gerade durch die Öffnung. Deshalb fährt das Blatt in den ersten 40 % der Öffnungszeit vom Spieler weg, dann schwenkt es. Das ist eine sichtbare gestalterische Entscheidung. Es gibt keine animierte mechanische Führung. Zeit, Endwinkel, Öffnungsseite, Kollision des Spielers und Spielregeln bleiben gleich. Die Sichtbarkeitskugel berücksichtigt die größere Reichweite der offenen Tür.

Auch zwischen Messpunkten bleibt der Querschnitt während der Verschiebung gleich. Bei der Drehung läuft jeder Punkt vom Drehpunkt aus weiter in Öffnungsrichtung oder liegt auf dessen Höhe, abzüglich der Beschlagtiefe. Bei den kleinen Türen bleiben mindestens 1,14 − 0,13 = 1,01 m Abstand zur Türebene, der Stein endet bei 1 m. Beim Boss bleiben 1,29 − 0,15 = 1,14 m, Sockel und Kämpfer enden bei 1,125 m. Die weiter vorstehenden Strebepfeiler und Deckplatten beginnen erst bei |x| ≥ 1,66 m, die Flügel reichen bis höchstens 1,15 m. Die Probe erfasst Flügel gegen Stein, keine gegenseitigen Kontakte der Beschläge oder andere Raumausstattung. Die Wirkung der neuen Bewegung im Spiel ist noch nicht vom Auftraggeber abgenommen.

## Netze und Tests

| GLB je Variante | Dreiecke vorher | Nachher |
| --- | ---: | ---: |
| Rahmen Holz / Eisen jeweils | 628 | 476 |
| Bossrahmen | 1 984 | 1 984 |
| Holz / Eisen / Boss beweglich | 768 / 416 / 744 | 768 / 416 / 744 |

`check_closed.py` findet keine offenen Kanten. Die acht kleinen Rahmen haben durchgehend zwei Flächen pro Kante. Mehrfach belegte Kanten bleiben beim Bossrahmen (60 vorne, 62 hinten) und bei den beweglichen Teilen. `door.py` hat `door_frame_sources.sha256` neu geschrieben, der Inhalt ist wegen gleicher Wandkacheln identisch. Alle PNGs sind unverändert. `checksums.py --check` bestätigt alle Listen.

Die ebenen Kappen in der Türebene ersetzen das alte schräge Dach. `DoorFrameLookTests` prüft Kappen und Bogenunterseite deshalb getrennt auf Lage und Richtung. Die Mindestzahl und Radiustoleranzen der Leibung bleiben. Maße, Kanten und Volumen werden auch für Variante D geprüft. `DoorPoseTests` verwendet die neuen Drehpunkte und berücksichtigt die Verschiebung bei den Endpositionen und der Winkelmessung. Ein zusätzlicher Test kontrolliert beide Richtungen in 101 Zeitschritten.

## Abschluss

`dotnet build -c Release` mit lokalen Paketquellen lief mit 0 Fehlern und 0 Warnungen. Eine zwischenzeitliche Dateisperre durch den ersten Testlauf wurde durch getrennte Ausgabe behoben. Auch der reguläre Build lief danach erneut erfolgreich. Der letzte vollständige Lauf mit `dotnet test -c Release --no-build -p:BaseOutputPath=bin/verification/` bestand alle 8.030 Tests in 15 min 2 s, 0 übersprungen. Die gezielte Auswahl für Türmodelle, Rahmen und Bewegung bestand alle 112 Tests.
