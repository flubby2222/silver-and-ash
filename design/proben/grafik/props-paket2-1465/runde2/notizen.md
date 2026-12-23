# Props Paket 2 (#1465), Runde 2: Lesbarkeit

Alles außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender**, kein Spielbild. Runde 1 bleibt unverändert
im Ordner darüber; die Schädelgruppe ist gegenüber Runde 1 nicht geändert.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json (-- --nur statue für ein Stück)
    blender --background --python bilder.py    # blaetter/*.png   (-- --nur abnahme,neun_meter für einzelne Blätter)

`props.py` lädt `../props.py` und ersetzt nur die sieben geänderten Stücke. `bilder.py` zeigt je Stück vorher | nachher
im selben Blickwinkel (`vergleich_*.png`) und alle acht aus 9 m (`neun_meter*.png`).

## Was geändert ist

| Stück | Änderung | Dreiecke vorher → nachher |
|---|---|---|
| Sarkophag zu | Deckflächen und Oberkanten hell, Nischen und Sockelfuge dunkel; verdeckte Lisenenflächen weg | 244 → 184 |
| Sarkophag offen | dieselben Töne; Gebeine innen als Schädel und Knochen mit weniger Dreiecken | 612 → 510 |
| Altar | dieselben Töne an Tisch und Aufsatz; Leuchter mit weniger Seiten | 556 → 484 |
| Sargstapel | verdeckte Griffflächen weg | 424 → 400 |
| Kohlebecken | dickere Beine, weiterer Kronenrand, flaches Glutbett mit losen Brocken; dunkle Kohlebrocken mit Glutflecken, helles Glutbett mit dunkler Asche (Messing) | 654 → 398 |
| Trauernde | Kopf tief geneigt, Hand hell vor der dunklen Kapuzenöffnung, Gesicht im Schatten, Falten und Saum | 466 → 414 |
| Knochenhaufen | kleiner Kern, mehr echte Knochen und Schädel darüber | 906 → 882 |
| Schädelgruppe | unverändert | 508 → 508 |

## Über 400 Dreiecke (P1)

- Sarkophag offen (510): Wandblöcke, zwei Deckelbruchstücke und Brocken sind eigene Körper, das ist der Aufbruch.
- Altar (484): Der Aufsatz mit Fialen und die zwei Leuchter sind der Umriss, an dem man den Altar erkennt.
- Trauernde (414): zwei Arme, zwei Hände und das Faltenprofil tragen die Gestalt im Umriss.
- Knochenhaufen (882): Jeder sichtbare Knochen ist ein Körper; mit weniger stand der dunkle Klotz wieder da.
- Schädelgruppe (508): vier Schädel mit vertieften Augenhöhlen; die Form sollte bleiben.

## Prüfliste „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | siehe oben; `dreiecke_zaehlen.py` bestätigt die Zahlen. |
| P2 Textur | `textur_pruefen.py --max-farben 32`: 8 von 8 OK, keine fremde Farbe. `texeldichte.py`: Median je Teil 47 bis 97 px/m, alle unter der Grenze 128 aus Regel 36. |
| P3 Stein | Stein nur aus der Reihe Stein; Messing nur am Altarkreuz und als Glut. Kein Rot, keine Stufenfarbe. |
| P4 Tür, Geländer | entfällt. |
| P5 Formenlehre | Spitzbögen an Altar, Sarkophagen und Statuensockel. |
| P6 Platten am Rahmen | entfällt. |
| P7 geschlossen | `check_closed.py`: 8 von 8, keine offene Kante. |
| P8 Übergänge | entfällt. |
| P9 Umriss | `neun_meter_lupe.png`. |
| P10 Zustände | wie Runde 1. |

**Durchdringung:** nur aufliegende und eingesetzte Teile (Deckel auf Kasten, Buch, Leuchter und Kreuz auf dem Altar, Glut in
der Schale, Gewandsaum auf dem Sockel). Särge untereinander frei. Die Fingerspitzen der Trauernden liegen an der Kapuze an
(5 Dreieckspaare), wie aus einem Block gehauen.

## Offen

- Aus 9 m bleiben Kohlebecken, Schädelgruppe und Knochenhaufen klein; die Glut ist ohne Licht nur ein gelber Fleck.
- Die Hand der Trauernden vor dem Gesicht erkennt man aus 9 m nur als hellen Zug, der Kopf und das Gewand tragen die Gestalt.
- Die Glut ist Messing (Rot ist reserviert). Dunkle Brocken nehmen ihr den Gold-Eindruck weitgehend, das helle Bett kann ohne Flamme
  und Licht (#1409) aus der Nähe aber noch an Gold erinnern.
- Kein Bild aus dem Spiel.
