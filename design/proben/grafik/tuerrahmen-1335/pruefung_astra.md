# Prüfung zu #1335 – Türrahmen

## Runde 1 (abgelöst)

Die ursprünglichen Bilder und der damalige Aufruf von `probe.py` gehören zu Commit `c779b856`. Die Nachher-Bilder im aktuellen Ordner zeigen Runde 2.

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

## Runde 2

**Nur schwenken.** Die Verschiebung von 1,14 bzw. 1,29 m und die vergrößerte Sichtbarkeitskugel aus Runde 1 sind zurückgenommen. `DoorPose.cs` und `DoorView.cs` sind identisch mit `1533f03d`. Beide Öffnungsrichtungen nutzen vom ersten bis zum letzten Tick reine Drehungen um die senkrechten Angeln. Die Achsen stehen fest in der Türebene bei z = 0. Die offenen Flügel stehen seitlich in der Öffnung. Die lange Eisentür schwenkt wie im Ausgangsstand bis 80° und ragt dabei mit der freien Kante in den Raum.

### Freiraum im Stein

- **Holz** hat seine Achsen bei x = ±0,77 m. Das Blatt endet bei ±0,84 m. Die äußere Ecke dreht mit 7 cm seitlichem und 7 cm tiefem Versatz, also knapp 9,9 cm Radius. Damit bleibt sie innerhalb der 87,5 cm bis zur Laibung. Die Bänder beginnen an der Achse. Das obere Band endet seitlich bei 52 cm.
- **Eisen** hat seine Achse bei x = 0,73 m. Das Blatt reicht von −0,835 bis +0,835 m. Die Querbänder enden rechts an der Achse. Ihre Tiefe von 13 cm lässt 5 mm Spiel zum Pfosten bei 86,5 cm.
- **Beide kleinen Rahmen** behalten das massive Gewände. Der Spitzbogen sitzt in der Mitte der Laibung und reicht je Seite 10 cm bei Holz bzw. 15 cm bei Eisen in die Tiefe. Davor bleibt unter dem 3,36 m hohen Sturz Platz für die schmaleren, 3,22 m hohen Flügelköpfe. Die äußere Öffnung wirkt dadurch rechteckiger. Die innen liegende Spitze ist von beiden Seiten sichtbar.
- **Boss** hat seine Achsen bei x = ±0,90 m. Das 12 cm dicke Blatt verjüngt sich ab 3,20 m Höhe und endet bei 5,02 m. Die drei Bogenläufe treten auf 50, 30 und 9,5 cm Abstand von der Mitte zurück. Am Ansatz schließen waagerechte Steinflächen die Übergänge zu den tieferen Pfosten. Beim ersten Versuch traf die zu breite Schulter ab 46° den inneren Lauf. Die frühere Verjüngung und die letzte Stufe bei 9,5 cm geben ihr jetzt Platz.

### Stäbe am Bossportal

Die hellen waagerechten Stäbe waren die separaten Kämpferplatten auf 3,075 bis 3,20 m Höhe. Sie liefen bis |x| = 1 m über die Öffnung vor den gestuften Pfosten. Die separat aufgesetzten Sockel hatten denselben Überstand. In `boss_portal.py` entfallen die beiden `zbox`-Aufrufe für Sockel und Kämpfer sowie die äußeren Strebepfeiler mit Deckplatten und Fialen auf beiden Seiten. Es steht kein Teil frei vor der Wand. Die hellen senkrechten Flächen sind die Stirnseiten des geschlossenen dreistufigen Gewändes.

[Boss vorher](bilder/boss_vorher.png) und [Boss nachher](bilder/boss_nachher.png) zeigen den Rahmen ohne Blatt aus 3 m, links frontal und rechts schräg. [Zur Kamera öffnend](bilder/nachher.png) und [von der Kamera weg öffnend](bilder/offen_nachher.png) zeigen denselben Schwenk von beiden Seiten. Je Türart stehen 8 m über 3 m, von oben Holz, Eisen, Boss. Die Spalten zeigen 0°, 40° und Endlage. Alle vier Bilder gesichtet.

**Grenze des Auftrags.** Durchgangsbreiten, Spielregeln und Kollision bleiben unverändert. Damit reichen die unsichtbaren Kollisionskörper am Bossportal noch bis zu 30 cm vor die Wand. Auch die Bogenkollision hat die alten Tiefen. Das kann bei Bewegung am Rand oder bei Schüssen nahe dem Stein auffallen. Geschlossene Flügel haben sichtbare Spalte am Kopffeld. Geprüft wurde der Kontakt von Blatt und Beschlägen mit dem Rahmen, nicht mit anderen Gegenständen im Raum.

### Messprotokoll

Blender 5.3, `probe.py -- messen`, Dreieckspaare nach `durchdringung_pruefen.py` gegen beide Rahmenhälften der Variante A. Beide Richtungen in 0,1°-Schritten einschließlich Endlagen, zusätzlich die geglätteten Winkel der 60-Hz-Öffnung. Doppelte Winkel zählen einmal. Das Schloss ist nur bei 0° vorhanden. Alle vier Wandvarianten nutzen dieselbe Form.

| Tür | Winkel | Stellungen | Treffer zu / 40° / offen | Maximum | Dreiecke Rahmen / beweglich |
| --- | --- | ---: | --- | ---: | ---: |
| Holz | −90° bis +90° | 1.905 | 0 / 0 / 0 | 0 | 432 / 768 |
| Eisen | −80° bis +80° | 1.753 | 0 / 0 / 0 | 0 | 432 / 416 |
| Boss | −90° bis +90° | 2.061 | 0 / 0 / 0 | 0 | 1.512 / 732 |

Alle zwölf Rahmen haben laut `check_closed.py` null offene Kanten und keine Kanten mit mehr als zwei Flächen. Alle Modellprüfsummen stimmen. Die Quelllisten und die vorhandenen PNG-Texturen sind nach der Neuerzeugung bytegleich.

### Tests gegenüber 1533f03d

- `DoorPoseTests` enthält wieder alle ursprünglichen Prüfungen mit den damaligen Referenzachsen. Der Zusatztest aus Runde 1 prüft jetzt die vollständige Drehmatrix und exakt null Verschiebung in 101 Schritten pro Richtung und Türart.
- `DoorFrameClosedTests` bezieht auch Wandvariante D ein. `DoorFrameLookTests` prüft zusätzlich D in den gemeinsamen Datensätzen sowie die ebenen Kappen getrennt von der Bogenunterseite. Der Bossrahmen muss jetzt wie die anderen exakt an der Wand enden.
- `BossPortalTests` prüft A–D. Die Eckpunkte der entfernten Vorsprünge im Modell zu verlangen, würde die Stäbe wieder vorschreiben. Deshalb prüft der Test jetzt die bündigen Wandkanten und für jeden Modellpunkt einschließlich des obersten Bereichs die Wandgrenze und die Lage im bisherigen Kollisionsstein. Die Prüfungen der Laufkanten und der Spielkollision bleiben erhalten.

### Filme und Wiederholung

[Holz](film/normal.mp4) · [Eisen](film/locked.mp4) · [Boss](film/boss.mp4). Aus 3 m, je Tick ein Blender-Bild mit Blick vom Öffnenden, einschließlich Ausgangsbild und Endlage. Die erste Folge läuft mit 60 Bildern je Sekunde, die zweite mit 15 Ausgangsbildern je Sekunde auf 60 ausgegeben. Die Zeitlupe zeigt also jedes Bild viermal. Keine Tonspur.

Aus dem Worktree mit Blender 5.3 und ffmpeg im Suchpfad. Für `boss_vorher` standen vor dem Umbau die Modelle aus `c779b856` im Modellordner. Die übrigen Modi verwenden die neuen GLBs.

```powershell
$d = 'design/proben/grafik/tuerrahmen-1335'
$env:TEMP = $env:TMP = (New-Item -ItemType Directory -Force .runde2).FullName
foreach ($mode in 'messen','bilder','film') {
    blender -b --python-exit-code 1 -P "$d/probe.py" -- $mode
}
New-Item -ItemType Directory -Force "$d/film"
foreach ($kind in 'normal','locked','boss') {
    $frames = ".runde2/$kind/%03d.png"
    ffmpeg -framerate 60 -i $frames -framerate 15 -i $frames -filter_complex "[1:v]fps=60[slow];[0:v][slow]concat=n=2:v=1:a=0[v]" -map "[v]" -an -c:v libx264 -crf 15 -pix_fmt yuv420p -movflags +faststart "$d/film/$kind.mp4"
}
```

### Abschluss Runde 2

`dotnet build -c Release` mit lokalen Paketquellen lief mit 0 Warnungen und 0 Fehlern. Alle 151 gezielten Tests und anschließend alle 8.031 Tests mit `dotnet test -c Release --no-build` bestanden, 0 übersprungen (12 min 36 s). Die drei MP4s wurden vollständig dekodiert. Laut ffprobe haben sie je eine Videospur ohne Ton, 768 × 432 Pixel, 60 Bilder/s und 275, 395 bzw. 665 Bilder einschließlich der vierfachen Wiederholung in der Zeitlupe.

## Runde 3 (Bossportal)

Urteil des Menschen zu Runde 2: Die Pfosten sollen bleiben, die kleinen abstehenden Teile weg, die Balken bis zum Boden. Umsetzung in `tools/models/boss_portal.py`:

- Beide Strebepfeiler (x 1,72 bis 2,0, 0,24 m vor der Wand) mit Deckplatte und Fiale sind zurück, auf beiden Wandseiten.
- Sie laufen mit vollem Querschnitt gerade von y = 0 bis zur Deckplatte; kein Sockel, keine breitere Fußplatte. Sockelblöcke der Bogenläufe, Kämpferplatten (3,1 m) und Nasen bleiben weg. Alle Bogenläufe reichen gerade bis zum Boden.
- Bild: `bilder/boss_runde3.png` (frontal und schräg aus 3 m, ohne Blatt), Film: `film/boss.mp4` (665 Bilder, 768 × 432).
- `probe.py -- --nur-boss messen`: Maximum 0 bei 2.061 Stellungen. Alle Boss-Rahmen 0 offene Kanten.
- Tests: `BossPortalTests` und `DoorFrameLookTests` wieder auf dem Stand von `main`, mit zwei Abweichungen: Sockel und Kämpfer haben im Modell keine Ecken mehr (Eckenprüfung überspringt sie), und der Pfeiler beginnt bei 0 statt 0,5 m. Der Pfeilerfuß unter 0,5 m ragt bis 0,115 m über den Kollisionsblock hinaus; die Prüfung "liegt auf dem Stein" bewertet ihn deshalb an der Oberkante des alten Sockels. Die Kollision blieb unverändert. 461 Tür- und Portaltests grün, Release-Build ohne Warnung.
