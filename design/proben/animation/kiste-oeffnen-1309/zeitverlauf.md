# Kiste öffnen in fünf Stufen: Zeitverläufe (Probestück #1309)

Stand: Entwurf, Platzhalter-Kiste A1 (#1307, Form und Hinterkanten-Drehpunkt stehen fest, Holzfarbe und Beschläge in Arbeit) und ein Platzhalter-Schwert als Stück. Nichts davon ist im Spiel. 60 Ticks je Sekunde. Alle Werte stehen in `kiste_zeit.py` (eine Quelle für Film, Tabelle und Prüfung); diese Tabellen erzeugt `tabelle.py` daraus.

## Grundgedanke: Jede Stufe spielt die vorige mit und hängt Spannung vor die Enthüllung

Alle Stufen beginnen gleich und zeigen die Farbe der eigenen Stufe erst bei der **Enthüllung**, wenn der Deckel aufschwingt. Davor ist das Licht im Spalt blass-warm (neutral). Die Spannungsblöcke dazwischen (je 30 Ticks, jeder Block hängt an alle höheren Stufen an) flackern in den Farben der **niedrigeren** Stufen: Block 2 grün, Block 3 blau, Block 4 lila, Block 5 orange. Man „rollt“ also beim Zuschauen durch die Stufen und bleibt bei der eigenen stehen (zu Q4 „Durchrollen“). Ein Zuschauer, der Grün sieht, weiß bis zur Enthüllung noch nicht, ob es dabei bleibt.

| Stufe | Dauer bis das Stück schwebt | Blöcke vor der Enthüllung | Enthüllungsfarbe (Platzhalter) | Zusätze bei der Enthüllung |
|---|---|---|---|---|
| 1 Common | 60 Ticks (1,0 s) | keine | grün (96, 176, 88) | 10 Funken |
| 2 Rare | 90 Ticks (1,5 s) | Rütteln | blau (82, 128, 214) | 18 Funken, Bodenring |
| 3 Epic | 120 Ticks (2,0 s) | Rütteln, Stocken | lila (150, 92, 206) | 28 Funken, Bodenring, Lichtsäule |
| 4 Legendary | 150 Ticks (2,5 s) | Rütteln, Stocken, Beben | orange (232, 140, 48) | 40 Funken, zwei Bodenringe, Lichtsäule, vier kreisende Funken um das Stück |
| 5 Vampiric | 180 Ticks (3,0 s) | Rütteln, Stocken, Beben, Herzschlag | rot (200, 30, 40) | 56 Funken, zwei Bodenringe, Lichtsäule, fünf kreisende Funken, Herzschlag-Licht im Schweben (Periode 54 Ticks) |

Die Farben sind Platzhalter aus dem Auftrag (grün, blau, lila, orange, rot), keine Palettenwerte; die Art Bible legt sie fest. Funken, Ring und Säule sind harte Quadrate ohne Schein (Art Bible: kein weiches Glühen); das Innenlicht im Film ist ein Punktlicht, im Spiel braucht es dafür einen Ersatz (siehe unten, „Unsicher“).

**Gemeinsame Beats aller Stufen** (Tick gilt für den Beginn; die Enthüllung rückt je Stufe um 30 Ticks nach hinten):

1. Knacken 0 bis 8: der Deckel hebt sich 1,2 Grad und fällt zurück, die Kiste zuckt 3 mm.
2. Aufbruch 8 bis 20: der Deckel springt auf 18 Grad (abgebremst), blasses Licht im Spalt.
3. (Blöcke, je nach Stufe)
4. Enthüllung (18 Ticks): Deckel auf 113 Grad, Licht wird eigenfarbig, Funken.
5. Anschlag (10 Ticks): Deckel pendelt auf 106 Grad ein.
6. Stück steigt (22 Ticks), danach Schweben bis zum Holen mit F. Die Welt läuft weiter, keine Zeitlupe, kein Kamera-Eingriff.

## Zeitverläufe je Stufe

Phase, Beginn und Dauer in Ticks seit Öffnungsbeginn. Verläufe: ease-in = beschleunigt, ease-out = abgebremst, ease-in-out = sanft an beiden Enden (`smoothstep`, hier „sm“ im Code). Die letzten zwei Zeilen jeder Tabelle gelten nur für ein **neu entdecktes** Stück.

### Stufe 1: Common (60 Ticks = 1.00 s bis das Stück schwebt)

| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 8 | Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht |
| Aufbruch | 8 | 12 | Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 % |
| Enthüllung (Aufschwung) | 20 | 18 | Deckel schwingt in 18 Ticks auf 113 Grad (ease-in-out); Licht wechselt in 6 Ticks in die EIGENE Farbe der Stufe; Funken (10) und kein Ring |
| Anschlag | 38 | 10 | Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks) |
| Stück steigt | 38 | 22 | Stück wächst von 25 auf 100 % und steigt von der Kistenkante auf 0.95 m (ease-out), dreht sich 540 Grad (ease-out); dunkel gefiltert (neues Stück) |
| Schweben | 60 | offen | Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 60 | 60 | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |
| Neues Stück: Scherben | 90 | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |

### Stufe 2: Rare (90 Ticks = 1.50 s bis das Stück schwebt)

| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 8 | Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht |
| Aufbruch | 8 | 12 | Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 % |
| Rütteln | 20 | 30 | Deckel zittert um 18 Grad (±1,6 Grad, Periode 7 Ticks, klingt ab), Kiste zuckt; Licht flackert alle 3 Ticks zwischen blass und Grün (Farbe der Stufe 1) |
| Enthüllung (Aufschwung) | 50 | 18 | Deckel schwingt in 18 Ticks auf 113 Grad (ease-in-out); Licht wechselt in 6 Ticks in die EIGENE Farbe der Stufe; Funken (18) und Bodenring (36 Ticks) |
| Anschlag | 68 | 10 | Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks) |
| Stück steigt | 68 | 22 | Stück wächst von 25 auf 100 % und steigt von der Kistenkante auf 0.95 m (ease-out), dreht sich 540 Grad (ease-out); dunkel gefiltert (neues Stück) |
| Schweben | 90 | offen | Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 90 | 60 | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |
| Neues Stück: Scherben | 120 | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |

### Stufe 3: Epic (120 Ticks = 2.00 s bis das Stück schwebt)

| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 8 | Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht |
| Aufbruch | 8 | 12 | Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 % |
| Rütteln | 20 | 30 | Deckel zittert um 18 Grad (±1,6 Grad, Periode 7 Ticks, klingt ab), Kiste zuckt; Licht flackert alle 3 Ticks zwischen blass und Grün (Farbe der Stufe 1) |
| Stocken | 50 | 30 | Deckel zieht in 14 Ticks auf 46 Grad (ease-in-out), bleibt hängen und kriecht auf 47,5; Licht blau (Farbe der Stufe 2), pulsiert langsam |
| Enthüllung (Aufschwung) | 80 | 18 | Deckel schwingt in 18 Ticks auf 113 Grad (ease-in-out); Licht wechselt in 6 Ticks in die EIGENE Farbe der Stufe; Funken (28) und Bodenring und Lichtsäule (30 Ticks) |
| Anschlag | 98 | 10 | Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks) |
| Stück steigt | 98 | 22 | Stück wächst von 25 auf 100 % und steigt von der Kistenkante auf 0.95 m (ease-out), dreht sich 540 Grad (ease-out); dunkel gefiltert (neues Stück) |
| Schweben | 120 | offen | Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 120 | 60 | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |
| Neues Stück: Scherben | 150 | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |

### Stufe 4: Legendary (150 Ticks = 2.50 s bis das Stück schwebt)

| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 8 | Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht |
| Aufbruch | 8 | 12 | Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 % |
| Rütteln | 20 | 30 | Deckel zittert um 18 Grad (±1,6 Grad, Periode 7 Ticks, klingt ab), Kiste zuckt; Licht flackert alle 3 Ticks zwischen blass und Grün (Farbe der Stufe 1) |
| Stocken | 50 | 30 | Deckel zieht in 14 Ticks auf 46 Grad (ease-in-out), bleibt hängen und kriecht auf 47,5; Licht blau (Farbe der Stufe 2), pulsiert langsam |
| Beben | 80 | 30 | Deckel hält 47,5 Grad und zittert (±0,4 bis ±2,6 Grad, Periode 5), ganze Kiste bebt stärker (2 bis 11 mm), graue Staubfunken steigen vom Boden; Licht lila (Stufe 3), pulsiert schneller |
| Enthüllung (Aufschwung) | 110 | 18 | Deckel schwingt in 18 Ticks auf 113 Grad (ease-in-out); Licht wechselt in 6 Ticks in die EIGENE Farbe der Stufe; Funken (40) und zwei Bodenringe und Lichtsäule |
| Anschlag | 128 | 10 | Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks) |
| Stück steigt | 128 | 22 | Stück wächst von 25 auf 100 % und steigt von der Kistenkante auf 0.95 m (ease-out), dreht sich 540 Grad (ease-out); dunkel gefiltert (neues Stück) |
| Schweben | 150 | offen | Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 150 | 60 | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |
| Neues Stück: Scherben | 180 | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |

### Stufe 5: Vampiric (180 Ticks = 3.00 s bis das Stück schwebt)

| Phase | Beginn (Tick) | Dauer (Ticks) | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 8 | Deckel hebt 1,2 Grad und fällt zurück (ease-in), Kiste zuckt um 3 mm; noch kein Licht |
| Aufbruch | 8 | 12 | Deckel springt auf 18 Grad (abgebremst, ease-out); helles, neutrales Licht (blass-warm) im Spalt steigt auf 55 % |
| Rütteln | 20 | 30 | Deckel zittert um 18 Grad (±1,6 Grad, Periode 7 Ticks, klingt ab), Kiste zuckt; Licht flackert alle 3 Ticks zwischen blass und Grün (Farbe der Stufe 1) |
| Stocken | 50 | 30 | Deckel zieht in 14 Ticks auf 46 Grad (ease-in-out), bleibt hängen und kriecht auf 47,5; Licht blau (Farbe der Stufe 2), pulsiert langsam |
| Beben | 80 | 30 | Deckel hält 47,5 Grad und zittert (±0,4 bis ±2,6 Grad, Periode 5), ganze Kiste bebt stärker (2 bis 11 mm), graue Staubfunken steigen vom Boden; Licht lila (Stufe 3), pulsiert schneller |
| Herzschlag | 110 | 30 | Deckel schlägt in 5 Ticks auf 6 Grad zu (ease-in), federt; 10 Ticks lang dunkel; dann zwei Schläge (Deckel +3 und +6 Grad, Kiste 6 und 10 mm, Licht orange blitzt); Deckel zieht auf 14 Grad an |
| Enthüllung (Aufschwung) | 140 | 18 | Deckel schwingt in 18 Ticks auf 113 Grad (ease-in-out); Licht wechselt in 6 Ticks in die EIGENE Farbe der Stufe; Funken (56) und zwei Bodenringe, Lichtsäule, Herzschlag-Licht im Schweben |
| Anschlag | 158 | 10 | Deckel stößt auf 113 Grad an und pendelt auf 106 Grad ein (gedämpft, Periode 14 Ticks) |
| Stück steigt | 158 | 22 | Stück wächst von 25 auf 100 % und steigt von der Kistenkante auf 0.95 m (ease-out), dreht sich 540 Grad (ease-out); dunkel gefiltert (neues Stück) |
| Schweben | 180 | offen | Ab hier holbar (F). Wippen ±1,2 cm (Periode 2 s), Drehung 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 180 | 60 | Zusatzdrehung 360 Grad (ease-in-out), dazu 30 Grad/s weiter |
| Neues Stück: Scherben | 210 | 46 | dunkler Filter platzt in 16 Scherben ab (Platzhalter), Stück zeigt seine echten Farben; Einsatz in der Mitte der Drehung, wenn sie am schnellsten ist |


## Ankerpunkte für die fünf Klänge (Audiodesigner)

Jede Stufe hat einen eigenen Klang, der wie die Animation wächst und die der vorigen Stufe umfasst. Ticks seit Öffnungsbeginn; „E“ = Beginn der Enthüllung (Common 20, Rare 50, Epic 80, Legendary 110, Vampiric 140).

| Ereignis | Tick | Stufen | Hinweis |
|---|---|---|---|
| Knacken (Holz, Riegel) | 7 | alle | kurz, trocken, noch keine Farbe |
| Aufbruch (Deckel springt auf) | 8 bis 20 | alle | Auftakt, endet auf 18 Grad |
| Rütteln | 20 bis 50 | ab Rare | Klappern, Licht flackert alle 3 Ticks (grün) |
| Stocken | 50 bis 80 | ab Epic | Ziehen 14 Ticks, Haken bei 64 (blau) |
| Beben | 80 bis 110 | ab Legendary | wachsendes Grollen, Deckelklappern (lila) |
| Zuschlagen | 115 | Vampiric | harter Anschlag, danach 10 Ticks Stille (Tick 115 bis 125) |
| Herzschlag 1 und 2 | 128 und 133 | Vampiric | zwei dumpfe Schläge (orange Blitze) |
| Enthüllung | E bis E+18 | alle | Deckel schwingt auf, Klang der eigenen Stufe; hier trägt die Stufe |
| Anschlag des Deckels | E+18 | alle | Dumpfer Stoß, 10 Ticks Nachpendeln |
| Stück steigt | E+18 bis E+40 | alle | Schimmer, steigt 22 Ticks |
| Schweben erreicht | E+40 (= Gesamtdauer) | alle | Klang klingt aus oder geht in ein Halteklang über (Vampiric: Herzschlag im Takt von 54 Ticks) |
| Scherben platzen (nur neues Stück) | Gesamtdauer + 30 | alle | Schwarzes Splittern, 46 Ticks Nachhall |

## Was jede Stufe von der vorigen unterscheidet

- **Common**: kurzer, direkter Weg. Knacken, Aufbruch, Aufschwung, Stück steigt. Grünes Licht und 10 Funken, kein Ring.
- **Rare**: dazu **Rütteln** (30 Ticks), der Deckel bleibt auf 18 Grad stehen, zittert, Licht flackert Grün und kippt zur Enthüllung ins Blaue. Dazu ein Bodenring.
- **Epic**: dazu **Stocken** (30 Ticks): Deckel zieht in 14 Ticks auf 46 Grad, hakt, kriecht. Licht blau. Enthüllung lila mit Lichtsäule.
- **Legendary**: dazu **Beben** (30 Ticks): ganze Kiste bebt bis 11 mm, graue Staubfunken vom Boden, Deckel klappert. Licht lila. Enthüllung orange, zwei Ringe, vier kreisende Funken.
- **Vampiric**: dazu **Herzschlag** (30 Ticks): der Deckel schlägt zu, es wird dunkel (10 Ticks), zwei Schläge, dann die Enthüllung in Rot, Herzschlag-Licht im Schweben.

## Neues, noch nie entdecktes Stück (Einsatz für den Effektdesigner)

- Während des Steigens (Tick E+18 bis E+40) ist das Stück **dunkel gefiltert** (fast schwarz, 1,2 % Helligkeit), es dreht sich 540 Grad (ease-out).
- Ab dem Schweben (Tick `T` = Gesamtdauer) dreht es sich zusätzlich um **360 Grad in 60 Ticks** (ease-in-out), dazu die ruhige Dauerdrehung von 30 Grad/s.
- **Der Filter platzt bei `T + 30`** (Mitte der Drehung, größte Drehgeschwindigkeit). Im Film sind es 16 schwarze Dreiecke als Platzhalter: Start an der Stückmitte (0,95 m über dem Boden), Geschwindigkeit 0,8 bis 1,8 m/s nach außen, Schwerkraft 3 m/s², Größe 5,5 cm schrumpfend bis Tick `T + 76`, bleiben am Boden liegen. Die Effektdesigner-Fassung ersetzt sie; Einsatz und Dauer (46 Ticks) bitte beibehalten. Im selben Tick wechselt das Stück zu seinen echten Farben.
- Das Stück ist ab `T` holbar (F); die Drehung und die Scherben laufen währenddessen weiter und blockieren nichts. Ein bekanntes Stück hat weder Filter noch Zusatzdrehung (Clips `*_n0`).

## Prüfungen (Gegenprobe belegt)

`kiste_film.py --pruefen` prüft in **jedem Tick** (nicht nur bei den Bildern) per Dreiecksschnitt: Deckel gegen Kiste (ab 2 Grad Öffnung), Stück gegen Deckel und Kiste, Deckel gegen die Wand, und misst die Stück-Unterkante über dem Kistenrand. Ergebnis `ergebnis/pruefung.txt`: 0 Ticks mit Befund in allen fünf Stufen; Stück-Unterkante mindestens 12 mm über dem Rand. Die Gegenprobe war der erste Lauf: Die Prüfung fand echte Fehler (Stück steckte 2 Ticks in der Kiste, weil die Unterkante falsch gerechnet war; Deckel 1,6 cm vor der Wand), beide sind behoben.

## Unsicher

- **Platz hinter der Kiste:** Der Deckel schwingt beim Anschlag (113 Grad) bis **43,4 cm hinter die Hinterkante der Kiste** und pendelt auf 106 Grad (39 cm) ein. Das ist wegen der dicken, gewölbten Deckelform mehr als bei der Bestandskiste (110 Grad). Steht eine Kiste näher als etwa 0,45 m an einer Wand, durchsticht der Deckel sie. Braucht eine Platzierungsregel im Raum-Code oder einen kleineren Öffnungswinkel (bei 96 Grad: 33 cm); das ist keine Entscheidung der Animation allein, bitte an die Leitung.
- **Innenlicht:** Der Film benutzt ein Punktlicht über der Kiste. Die Platzhalter-Kiste hat oben eine geschlossene Fläche, das Licht erscheint deshalb als heller Fleck auf der Oberseite statt als Licht aus dem Inneren; und das Spiel hat kein weiches Licht dieser Art (Art Bible: hartes Punktraster, am Bildpixel festgemacht). Für den Einbau braucht es entweder eine hohle Kiste mit einer Leuchtfläche (Grafikdesigner) oder ein Punktraster-Licht auf Deckelunterseite und Boden (Effektdesigner). Die Zeitverläufe der Lichtfarbe stehen in `kiste_zeit.light`.
- **Farben, Stückgröße, Kamera:** Platzhalter (Farben aus dem Auftrag, Schwert auf 1,6-fach vergrößert, Kamera 1,75 m vor der Kiste in Augenhöhe 1,5 m, nicht die Spielkamera).
- **Dauer der Spannung:** 3 s Vampiric ist eine Setzung (Auftrag: 1 / 1,5 / 2 / 2,5 / 3 s). Ob 30 Ticks je Block für die Wiederholung beim hundertsten Öffnen zu lang sind, kann nur der Spieltest zeigen; die Blöcke sind einzeln kürzbar (`BLOCK` in `kiste_zeit.py`).
- **Stufe am ersten Bild:** Bis zur Enthüllung zeigen alle Stufen blasses Licht; die Dauer der Wartezeit und das Rütteln verraten die Stufe aber, wenn man den Ablauf kennt (Rütteln heißt mindestens Rare). Das ist gewollt (Steigerung erleben), aber ein Veteran liest die Stufe nach ca. 1 s.

## Nicht geprüft

- Kein Einbau, keine Prüfung im Spiel (Rig, `ChestPose`, Kamera, Tick-Takt). Die Animation ist als Haltungsfunktion gedacht (`lid_angle`, `chest_shake`, `item`), aber nicht als `ChestPose`-Code gebaut. Das Spiel hat bisher nur zwei Deckelzustände (zu/offen) und keinen Öffnungs-Tick-Zähler im Core: ein Zähler im Core (wie bei den Türen) ist nötig, damit Welt und Bild übereinstimmen.
- Bildrand in der Ich-Sicht: nicht gemessen (Kamera ist eine Annahme).
- Effekte (Funken, Ring, Säule, Scherben) sind Würfel und Dreiecke im Film, keine Spiel-Effekte.
- Der Film läuft mit 30 Bildern/s (jeder zweite Tick), die Zeitwerte gelten für 60 Ticks.
- Nicht angehört, nicht im Spiel gesehen; der Mensch urteilt am Clip.

## Dateien

- Clips je Stufe (neues Stück): `clips/stufe1_n1.gif` bis `stufe5_n1.gif` (480 x 360) und `.mp4` (640 x 480); bekanntes Stück: `clips/stufe1_n0.mp4` bis `stufe5_n0.mp4`.
- Alle fünf gleichzeitig (oben Common, Rare, Epic; unten Legendary, Vampiric): `clips/alle_n1.gif` und `clips/alle_n1.mp4`, ebenso `alle_n0.mp4`. Alle starten gleichzeitig; kürzere halten ihr letztes Bild.
- Blätter mit zwölf gleichmäßig verteilten Bildern je Stufe: `ergebnis/blatt_stufe1.jpg` bis `blatt_stufe5.jpg`.
- Quellen: `kiste_zeit.py` (Zeitverlauf), `kiste_film.py` (Blender-Film und Prüfung), `clips.sh`, `tabelle.py`.
- Neu bauen: `blender -b --python kiste_film.py -- --stufe 3 --neu 1 --aus <abs. Ordner>`, danach `bash clips.sh <Wurzel> n1 <Ausgabe>`.
