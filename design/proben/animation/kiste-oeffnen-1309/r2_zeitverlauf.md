# Runde 2: Kiste öffnen in fünf Stufen, Zeitverläufe (Probestück #1309)

Stand: Entwurf, nicht im Spiel. Kiste H2 (Treibholz dunkler, Beschläge A1) in der hohlen Fassung der Runde 4 (`modelle_r4/kiste_h2_verschlossen_inhalt.glb`: Kasten von innen hohl, Innenfläche mit Inhalts-Textur, eigene Leuchtfläche `glow`, die der Film mit dem animierten Leuchtmaterial belegt; der Zeitverlauf braucht dafür nichts Neues). Die Runde-4-Datei lag erst nach dem ersten Filmen vor; alle Clips und Blätter sind mit ihr neu gerendert. Stück: Platzhalter-Schwert, neu entdeckt (dunkel gefiltert). 60 Ticks je Sekunde. Alle Werte stehen in `r2_kiste_zeit.py`, diese Tabellen erzeugt `r2_tabelle.py` daraus.

## Was sich gegenüber Runde 1 geändert hat (Urteil: mehr Wucht, länger, jede Stufe erkennbar, hohle Kiste)

- **Schläge statt Flackern:** Jede Farbe ist ein eigener Schlag: Innehalten (Licht sinkt, Deckel duckt sich, Kiste staucht), Ruck (Kiste springt, Lichtstoß in der neuen Farbe, Funkenstoß, Deckel springt ein Stück weiter und schwingt nach), Nachbeben. Man kann mitzählen: grün, blau, lila, orange, rot. Jeder Schlag ist stärker als der vorige (Stärke 0,40 / 0,55 / 0,70 / 0,85); die Enthüllung ist je Stufe der stärkste (1,00 / 1,20 / 1,40 / 1,60 / 1,85).
- **Alle Stufen teilen die Schläge auf denselben Ticks** (44, 98, 152, 206, 260). Der Audiodesigner kann je Schlag einen Klang bauen und die Stufen legen sie übereinander.
- **Aufblitzen der Gegenstände (Nachtrag, Urteil des Menschen):** Während die Schläge nacheinander ablaufen, blitzen an einer festen Stelle über der Kiste ganze Gegenstands-Modelle auf (harter Wechsel, nicht freigeschaltete als schwarze Silhouette), werden zum Ende hin langsamer und halten auf dem Fund; erst nach dem Zuschlagen und dem Schlag der Enthüllung steigt der Fund aus der Kiste. Ist er neu, splittert sein schwarzer Filter ab (9 große Scherben). Tabelle weiter unten.
- **Länger:** 90 / 144 / 198 / 252 / 306 Ticks bis das Stück schwebt = 1,5 / 2,4 / 3,3 / 4,2 / 5,1 s (Richtwert der Leitung: 1,5 s und je Stufe 0,9 s mehr; Vampiric 5,1 s statt 5 s, weil 54 Ticks Abstand ganze Ticks sind). Einzeln einstellbar: `T0` (erster Schlag), `GAP` (Abstand), `PREP`, `C_DUR`, `RISE_DUR` in `r2_kiste_zeit.py`.
- **Mehr Wucht:** Kistensprung (bis 5,5 cm bei der Vampiric-Enthüllung), Stauchen vor dem Ruck, Federn nach der Landung, Deckel schlägt vor der Enthüllung auf 5 Grad zu und prellt, Deckel schwingt mit schnellem Start auf; Staub am Boden bei jeder Landung; Stück steigt mit Überschwingen von 5 cm.
- **Scherben:** 9 große (13 cm) statt 16 kleiner, bleiben am Boden liegen und schrumpfen in den letzten 12 Ticks (Dauer 56 statt 46 Ticks).
- **Kiste:** H2 hohl (Runde 4), Inneres leuchtet in der Farbe des Schlags.

## Gemeinsame Beats und Tabellen

### Gemeinsamer Anfang (alle Stufen)

| Phase | Beginn | Dauer | Was sich bewegt |
|---|---|---|---|
| Knacken | 0 | 10 | Deckel hebt 1,4 Grad und fällt zurück (ease-in), Kiste zuckt 3 mm; kein Licht |
| Aufbruch | 10 | 20 | Deckel auf 12 Grad (ease-out), blasses warmes Licht im Spalt steigt auf 55 % (Leuchtfläche der Kiste glimmt) |
| Warten | 30 | 2 | Deckel zittert ±0,3 Grad, Licht gleichmäßig |

### Die fünf Schläge (gleiche Ticks in allen Stufen)

Stufe s hat s Schläge; der letzte ist die Enthüllung. Innehalten = 12 Ticks vor dem Ruck.

| Schlag | Farbe | Innehalten ab | Ruck bei | Stärke Zwischenschlag | Stärke als Enthüllung | Deckel danach (Zwischenschlag) |
|---|---|---|---|---|---|---|
| 1 | grün | 32 | 44 (0.73 s) | 0.40 | 1.00 | 24 Grad |
| 2 | blau | 86 | 98 (1.63 s) | 0.55 | 1.20 | 40 Grad |
| 3 | lila | 140 | 152 (2.53 s) | 0.70 | 1.40 | 56 Grad |
| 4 | orange | 194 | 206 (3.43 s) | 0.85 | 1.60 | 72 Grad |
| 5 | rot | 248 | 260 (4.33 s) | – | 1.85 | – |

### Ablauf eines Zwischenschlags (k = 1 bis 4)

| Phase | Tick relativ zum Ruck | Dauer | Was sich bewegt |
|---|---|---|---|
| Innehalten | -12 | 12 | Licht sinkt in 5 Ticks auf 12 % (ease-in-out); Deckel duckt sich um 5 Grad × Stärke (6 Ticks); Kiste staucht um 3 % × Stärke (nach und nach, bis zum Ruck); leises Zittern wächst |
| Ruck | 0 | 14 | Kiste springt (Höhe 1,2 cm + 2,8 cm × Stärke, 14 Ticks), streckt sich beim Abstoßen; Deckel federt zum neuen Winkel (gedämpfte Schwingung, Periode 14 Ticks, klingt in etwa 30 Ticks aus, Überschwingen bis rund 5 Grad); Lichtstoß in der neuen Farbe |
| Landung | 14 | 8 | Kiste landet und federt (Stauchen 60 % der Vorbereitung, 8 Ticks Periode); Staubwolke am Boden (ab Schlag 2) |
| Nachbeben | 0 bis 54 | | Kiste bebt (3 mm + 8 mm × Stärke, klingt in 7 Ticks ab), danach leises Zittern (≈ 1 mm × k) bis zum nächsten Innehalten; Licht hält die neue Farbe mit ±10 % Puls |

### Ablauf der Enthüllung (letzter Schlag der Stufe)

| Phase | Tick relativ zum Ruck | Dauer | Was sich bewegt |
|---|---|---|---|
| Zuschlagen | -12 | 8 | Deckel schlägt in 8 Ticks von seinem Winkel auf 5 Grad zu (ease-in, am Ende schnell); Licht aus; Kiste staucht um 4,5 % × Stärke |
| Anschlag-Prellen | -4 | 4 | Deckel prellt 1,8 Grad hoch und zurück, Kiste zuckt 4 mm |
| Ruck (Enthüllung) | 0 | 18 | Kiste springt (2 cm + 3 cm × Stärke), Lichtstoß in der EIGENEN Farbe (Spitze 1,3 + 1,5 × Stärke, in 9 Ticks abgeklungen, die ersten Ticks mit 35 % Weiß); Deckel schwingt in 18 Ticks auf 113 Grad (schneller Start: 45 % ease-in-out, 55 % ease-out); Funkenstoß, Ringe, Säule, Staub (siehe Effekttabelle) |
| Anschlag | 18 | 10 | Deckel pendelt von 113 auf 106 Grad (gedämpft, Periode 14 Ticks) |
| Stück steigt | 18 | 28 | Stück 25 bis 100 % Größe, steigt von der Kistenkante auf 0.95 m mit kleinem Überschwingen (+5 cm, ease-out), 540 Grad Drehung; folgt Sprung und Stauchung der Kiste; neues Stück dunkel gefiltert |
| Schweben | 46 | offen | holbar (F); Wippen ±1,2 cm (Periode 2 s), 30 Grad/s; Welt läuft weiter |
| Neues Stück: Drehung | 46 | 60 | Zusatzdrehung 360 Grad (ease-in-out) |
| Neues Stück: Scherben | 76 | 56 | Filter platzt in 9 große Scherben (Platzhalter, 13 cm), fliegen 0,7 bis 1,4 m/s auseinander, fallen, bleiben liegen, schrumpfen in den letzten 12 Ticks; Stück zeigt seine echten Farben |

### Stufe 1: Common (90 Ticks = 1.50 s bis das Stück schwebt)

| Phase | Tick | Dauer | Inhalt |
|---|---|---|---|
| Knacken, Aufbruch, Warten | 0 | 32 | wie oben |
| **Enthüllung (Schlag 1, grün)** | 32 | 40 | Zuschlagen ab 32, Ruck bei 44, Deckel 113 auf 106 Grad, Stärke 1.00 |
| Stück steigt | 62 | 28 | siehe oben |
| Schweben | 90 | offen | |
| Neu: Drehung / Scherben | 90 / 120 | 60 / 56 | |

### Stufe 2: Rare (144 Ticks = 2.40 s bis das Stück schwebt)

| Phase | Tick | Dauer | Inhalt |
|---|---|---|---|
| Knacken, Aufbruch, Warten | 0 | 32 | wie oben |
| Schlag 1 (grün) | 32 | 54 | Innehalten ab 32, Ruck bei 44, Deckel danach 24 Grad, Stärke 0.40 |
| **Enthüllung (Schlag 2, blau)** | 86 | 40 | Zuschlagen ab 86, Ruck bei 98, Deckel 113 auf 106 Grad, Stärke 1.20 |
| Stück steigt | 116 | 28 | siehe oben |
| Schweben | 144 | offen | |
| Neu: Drehung / Scherben | 144 / 174 | 60 / 56 | |

### Stufe 3: Epic (198 Ticks = 3.30 s bis das Stück schwebt)

| Phase | Tick | Dauer | Inhalt |
|---|---|---|---|
| Knacken, Aufbruch, Warten | 0 | 32 | wie oben |
| Schlag 1 (grün) | 32 | 54 | Innehalten ab 32, Ruck bei 44, Deckel danach 24 Grad, Stärke 0.40 |
| Schlag 2 (blau) | 86 | 54 | Innehalten ab 86, Ruck bei 98, Deckel danach 40 Grad, Stärke 0.55 |
| **Enthüllung (Schlag 3, lila)** | 140 | 40 | Zuschlagen ab 140, Ruck bei 152, Deckel 113 auf 106 Grad, Stärke 1.40 |
| Stück steigt | 170 | 28 | siehe oben |
| Schweben | 198 | offen | |
| Neu: Drehung / Scherben | 198 / 228 | 60 / 56 | |

### Stufe 4: Legendary (252 Ticks = 4.20 s bis das Stück schwebt)

| Phase | Tick | Dauer | Inhalt |
|---|---|---|---|
| Knacken, Aufbruch, Warten | 0 | 32 | wie oben |
| Schlag 1 (grün) | 32 | 54 | Innehalten ab 32, Ruck bei 44, Deckel danach 24 Grad, Stärke 0.40 |
| Schlag 2 (blau) | 86 | 54 | Innehalten ab 86, Ruck bei 98, Deckel danach 40 Grad, Stärke 0.55 |
| Schlag 3 (lila) | 140 | 54 | Innehalten ab 140, Ruck bei 152, Deckel danach 56 Grad, Stärke 0.70 |
| **Enthüllung (Schlag 4, orange)** | 194 | 40 | Zuschlagen ab 194, Ruck bei 206, Deckel 113 auf 106 Grad, Stärke 1.60 |
| Stück steigt | 224 | 28 | siehe oben |
| Schweben | 252 | offen | |
| Neu: Drehung / Scherben | 252 / 282 | 60 / 56 | |

### Stufe 5: Vampiric (306 Ticks = 5.10 s bis das Stück schwebt)

| Phase | Tick | Dauer | Inhalt |
|---|---|---|---|
| Knacken, Aufbruch, Warten | 0 | 32 | wie oben |
| Schlag 1 (grün) | 32 | 54 | Innehalten ab 32, Ruck bei 44, Deckel danach 24 Grad, Stärke 0.40 |
| Schlag 2 (blau) | 86 | 54 | Innehalten ab 86, Ruck bei 98, Deckel danach 40 Grad, Stärke 0.55 |
| Schlag 3 (lila) | 140 | 54 | Innehalten ab 140, Ruck bei 152, Deckel danach 56 Grad, Stärke 0.70 |
| Schlag 4 (orange) | 194 | 54 | Innehalten ab 194, Ruck bei 206, Deckel danach 72 Grad, Stärke 0.85 |
| **Enthüllung (Schlag 5, rot)** | 248 | 40 | Zuschlagen ab 248, Ruck bei 260, Deckel 113 auf 106 Grad, Stärke 1.85 |
| Stück steigt | 278 | 28 | siehe oben |
| Schweben | 306 | offen | |
| Neu: Drehung / Scherben | 306 / 336 | 60 / 56 | |

### Effekttabelle (Einsatz, Dauer, Stärke je Effekt; Farbe = Farbe des Schlags)

Platzhalter im Film: harte Würfel und Dreiecke; die echten Effekte baut der Effektdesigner.

| Effekt | Wann (Tick, ab Ruck) | Dauer (Ticks) | Menge / Stärke | Stufen |
|---|---|---|---|---|
| Lichtstoß | 0 | 9 (Abklingen), dann Halten | Spitze 1,1 + 1,2 × Stärke (Zwischenschlag), 1,3 + 1,5 × Stärke (Enthüllung); Halten 0,8 bzw. 1,0; erste Ticks 35 % Weiß | alle Schläge |
| Lichtdunkel | -12 | 5 | Licht fällt auf 12 % (Zwischenschlag) bzw. 0 (Enthüllung) | alle Schläge |
| Funkenstoß | 0 bis 8 (Streuung) | 30 bis 52 je Funke | Zwischenschlag 12/18/26/36 Funken, Enthüllung 26/40/58/80/110 | alle |
| Staub am Boden | 14 | 26 | 8 + 14 × Stärke graue Funken steigen 0,4 m | ab Schlag 2 (auch Enthüllung) |
| Bodenring | 2 | 30 (Zwischen) / 38 (Enthüllung) | 24 Punkte, Radius 0,5 bis 0,9–1,5 m; Enthüllung: 1 Ring (Stufe 1, 2), 2 Ringe (ab 3, 7 Ticks versetzt), 3 Ringe (Stufe 5) | Zwischenschlag ab Schlag 2 |
| Lichtsäule | 0 | 22 (Zwischen) / 34 (Enthüllung) | 7 Zellen (Zwischenschlag ab 3, Enthüllung Stufe 2), 14 Zellen (Enthüllung ab Stufe 3) | |
| Kistenbeben | 0 | 7 (Abklingen) | 3 mm + 8 mm × Stärke | alle Schläge |
| Kistensprung | 0 | 14 + 8 (Landung) | Zwischenschlag 1,2 cm + 2,8 cm × Stärke, Enthüllung 2 cm + 3 cm × Stärke | alle Schläge |
| Kreisende Funken | Schweben | bis zum Holen | 4 (Legendary), 5 (Vampiric), Radius 0,3 m | ab Stufe 4 |
| Herzschlag-Licht | Schweben | Periode 54 | 0,85 bis 1,2 | Stufe 5 |

### Aufblitzen der Gegenstände (Nachtrag: keine Rolle, feste Stelle, harter Wechsel)

Ein ganzes Gegenstands-Modell erscheint an fester Stelle über der Kiste (Mitte 1.28 m hoch, 0.18 m vor der Kistenmitte, 40 cm lang) und wird hart vom nächsten ersetzt; dabei schwillt jedes neue Modell in 4 Ticks von 130 auf 100 % ab und dreht sich 7 Grad je Tick. Nicht freigeschaltete (Platzhalter-Indizes [2, 5, 7]) sind schwarze Silhouetten ohne Licht; ist der Fund neu, ist auch Index 0 (der Fund) schwarz. Die Folge beginnt bei Tick 12, wird zum Ende hin langsamer (Abstand 4 bis 10 Ticks, quadratisch ansteigend), jeder Schlag bekommt auf seinem Ruck-Tick einen eigenen Blitz, der **letzte Blitz ist der Fund (Index 0)** und steht 14 Ticks, bis das Zuschlagen vor der Enthüllung beginnt (Ende der Folge = Ruck minus 12). Danach steigt der Fund wie bisher aus der Kiste und schwebt.

| Stufe | Beginn | Ende | Zahl der Blitze | Abstände (erste / letzte) | Fund steht ab | Blitze auf den Schlägen (Ticks) |
|---|---|---|---|---|---|---|
| Common | 12 | 32 | 2 | 6 / 6 | 18 | – |
| Rare | 12 | 86 | 13 | 4 / 9 | 72 | 44 |
| Epic | 12 | 140 | 23 | 4 / 10 | 126 | 44, 98 |
| Legendary | 12 | 194 | 34 | 4 / 10 | 180 | 44, 98, 152 |
| Vampiric | 12 | 248 | 43 | 4 / 12 | 234 | 44, 98, 152, 206 |

Folge der Blitze (Starttick:Index, 0 = Fund), Vampiric:

12:3, 16:6, 20:2, 24:5, 28:1, 32:7, 36:4, 40:3, 44:6, 48:2, 52:5, 56:1, 60:7, 64:4, 68:3, 72:6, 76:2, 80:5, 84:1, 89:7, 94:4, 98:3, 104:6, 109:2, 114:5, 119:1, 124:7, 129:4, 134:3, 140:6, 146:2, 152:5, 158:1, 164:7, 170:4, 177:3, 184:6, 191:2, 198:5, 206:1, 214:7, 222:4, 234:0

## Ankerpunkte für die fünf Klänge (Audiodesigner)

Alle Ticks seit Öffnungsbeginn, gleich in jeder Stufe. Je Schlag ein Klangbaustein; Stufe s spielt die Bausteine 1 bis s, der letzte ist die Enthüllung und trägt die Stufe.

| Ereignis | Tick | Stufen | Hinweis |
|---|---|---|---|
| Aufblitzen läuft | 12 bis Enthüllung minus 12 (Common 12 bis 32, Rare bis 86, Epic bis 140, Legendary bis 194, Vampiric bis 248) | alle | Blitzfolge siehe Tabelle: Abstand 4 Ticks am Anfang bis 10 bis 12 Ticks am Ende; ein kurzer Ton je Blitz (schwarze Silhouetten dumpfer); auf jedem Schlag ein Blitz mit dem Schlag-Klang; der Fund steht die letzten 14 Ticks |
| Knacken | 0 bis 10 (Höhepunkt 6) | alle | Holz, Riegel; kurz |
| Aufbruch | 10 bis 30 | alle | Deckel hebt sich auf 12 Grad, leises Schimmern |
| Innehalten 1 | 32 bis 44 | alle | Luft anhalten, Sog; Licht sinkt |
| **Schlag 1 grün** | 44 (Zwischenschlag ab Rare; Enthüllung bei Common) | alle | Ruck, Lichtstoß, kurzer Funkenstoß; Deckel 24 Grad |
| Innehalten 2 | 86 bis 98 | ab Rare | |
| **Schlag 2 blau** | 98 | ab Rare | stärker; Ring, Staub bei Landung (112) |
| Innehalten 3 | 140 bis 152 | ab Epic | |
| **Schlag 3 lila** | 152 | ab Epic | stärker; Ring, kleine Säule |
| Innehalten 4 | 194 bis 206 | ab Legendary | |
| **Schlag 4 orange** | 206 | ab Legendary | stärker; Deckel 72 Grad |
| Zuschlagen (Enthüllung) | Ruck minus 12 bis minus 4, Prellen minus 4 bis 0 | alle | Deckel knallt auf 5 Grad zu, Stille danach; bei Common ab 32, bei Vampiric ab 248 |
| **Enthüllung** | Common 44, Rare 98, Epic 152, Legendary 206, Vampiric 260 | alle | größter Moment: Sprung, Lichtstoß, Funken, Ringe, Säule, Deckel in 18 Ticks auf 113 Grad |
| Landung | Enthüllung plus 14 | alle ab Rare, bei Common nur Sprung | Staub |
| Anschlag des Deckels | Enthüllung plus 18 | alle | 10 Ticks Nachpendeln |
| Stück steigt | Enthüllung plus 18 bis plus 46 | alle | Schimmer, Überschwingen bei plus 36 |
| Schweben | Enthüllung plus 46 (= Gesamtdauer) | alle | Vampiric: Herzschlag-Licht, Periode 54 |
| Scherben (nur neues Stück) | Gesamtdauer plus 30 bis plus 86 | alle | Splittern, große Stücke, Aufprall am Boden |

## Prüfungen

`r2_kiste_film.py --pruefen` prüft in **jedem Tick** per Dreiecksschnitt: Deckel gegen Kiste (ab 2 Grad), Stück gegen Deckel und Kiste, **aufblitzender Gegenstand gegen Deckel und Kiste**, Deckel gegen die Wand (Abstand 2 cm), und misst die Stück-Unterkante über dem Kistenrand (Sprung und Stauchung der Kiste eingerechnet). Ergebnis in `ergebnis/r2_pruefung.txt`: 0 Ticks mit Befund in allen fünf Stufen (211 bis 427 Ticks je Stufe; Stufe 5 mit neuem Fund 487), Stück-Unterkante mindestens 2,9 cm über dem Rand, tiefster Punkt der aufblitzenden Gegenstände 0,98 m (Rand 0,43 m).

**Gegenproben:** (1) Erster Lauf: Stück steckte in der nachfedernden Kiste (Stufe 4 Tick 224, Stufe 5 Tick 278); behoben, das Stück macht Sprung und Stauchung der Kiste mit. (2) Die aufblitzenden Gegenstände steckten zuerst im Deckel (Stelle über der Kistenmitte: Stufe 2 17 Ticks, Stufe 5 über 50 Ticks mit Befund, weil der Deckel auf dem Weg nach oben durch die Mitte schwingt); die Stelle liegt jetzt außerhalb des Bogens, den der Deckel überstreicht (1,0 m vom Scharnier, Deckel 0,7 m lang), und die Prüfung ist grün.

## Deckel und Wand: Enthüllung mit 96 Grad

`clips/r2_stufe5_113_gegen_96grad.mp4` (und `r2_stufe5_vampiric_96grad.mp4`): links 113 Grad (Spitze, danach 106), rechts 96 Grad (Spitze, danach 89); mit der Blitzfolge, ohne neuen Fund. Deckel hinten: 0,784 m gegenüber 0,676 m, also 43 cm gegenüber 33 cm hinter der Hinterkante der Kiste (0,350 m). Optisch ändert sich wenig: die Deckelinnenseite steht im Bild etwas flacher, der Lichtstoß in die Deckelunterseite wirkt gleich. Entscheidung weiter offen (Platzierungsregel für Kisten oder kleinerer Winkel); die Zeiten bleiben gleich.

## Unsicher

- **Common ist mit 20 Ticks Blitzfolge sehr kurz** (zwei Blitze, 12 bis 32): Die Stufe hat nur den einen Schlag bei Tick 44 und der Auftrag lässt die Gesamtlänge bei 1,5 s. Soll auch Common mehrere Modelle durchblitzen lassen, muss `T0` (erster Schlag) für alle Stufen später liegen (sonst +0,3 s je zusätzlichem Blitz).
- **Blitz und Schläge:** Die Blitzfolge läuft durch die Schläge hindurch; sie hält nicht an, wenn der Deckel nach oben schwingt. Ob das beim Mitzählen der Farben stört, urteilt der Mensch am Clip.
- **Stelle der Blitze** (1,28 m hoch, 0,18 m vor Kistenmitte) ist durch den Deckelweg bestimmt, nicht durch die Kamera; der Fund schwebt danach auf 0,95 m.

- **Innenfläche:** Die Leuchtfläche (`glow`) liegt tief im Kasten und ist von der Kamera nur flach zu sehen; deshalb wirkt das Innere vor allem über das Licht auf Futter und Deckelunterseite (Lampe tiefer gesetzt und stärker als bei der massiven Kiste). Ob die Inhalts-Textur als „Inhalt" gelesen wird, urteilt der Mensch am Clip. Die Leuchtstärke ist ein Platzhalterwert.
- **Länge beim hundertsten Öffnen:** 5,1 s für Vampiric sind laut Auftrag; ob die Spannungsblöcke zu lang werden, entscheidet der Spieltest. Jeder Schlag ist einzeln kürzbar (`GAP`).
- **Wirkung am Platzhalter-Raster:** Funken sind Würfel bis 3 cm; im Spiel mit 160 Funken gleichzeitig und Bildraster muss der Effektdesigner prüfen, ob es passt; Anzahl und Größe stehen in der Effekttabelle.
- **Deckelwinkel zwischen den Schlägen** (24 / 40 / 56 / 72 Grad) sind Setzungen; der Deckel schlägt vor der Enthüllung immer auf 5 Grad zu, auch bei Vampiric aus 72 Grad (bis 22 Grad je Tick).
- Farben, Stückgröße, Kamera: weiterhin Platzhalter wie in Runde 1.

## Nicht geprüft

- Kein Einbau, keine Prüfung im Spiel; Bildrand der Ich-Sicht nicht gemessen (Kamera ist eine Annahme).
- Clips wurden nie abgespielt (nur Einzelbilder und Blätter angesehen); Film mit 30 Bildern/s (jeder zweite Tick).
- Klänge nicht abgestimmt; Effekte sind Platzhalter.
- Die Gegenstände der Blitzfolge sind sieben Waffen-Modelle des Spiels als Platzhalter (Lage und Größe nach Hülle ausgerichtet, nicht nach Spielgröße); welche schwarz sind, ist gesetzt, nicht aus einem Lexikon.

## Dateien

- Clips (480 x 360, 30 Bilder/s): `clips/r2_stufe1_common`, `r2_stufe2_rare`, `r2_stufe3_epic`, `r2_stufe5_vampiric` (alle mit bereits bekanntem Fund, `.gif` und `.mp4`), `r2_stufe5_vampiric_schwarzer_fund` (neuer Fund: Filter splittert ab), `r2_stufe5_vampiric_96grad`, `r2_stufe5_113_gegen_96grad.mp4`, `r2_vergleich_runde1_runde2_stufe5.mp4` (links Runde 1, rechts Runde 2; ohne Blitzfolge verglichen ist das Runde-1-Bild das ältere). Legendary nicht neu gefilmt (gleiche Bausteine, Zeiten in der Tabelle).
- Blätter: `ergebnis/r2_blatt_common.jpg`, `r2_blatt_epic.jpg`, `r2_blatt_vampiric_schwarzer_fund.jpg`.
- Quellen: `r2_kiste_zeit.py`, `r2_kiste_film.py`, `r2_tabelle.py`, `r2_clips2.sh` (`r2_clips.sh` ist die Fassung vor dem Nachtrag). Neu bauen: `blender -b --python r2_kiste_film.py -- --stufe 3 --neu 0 --aus <abs. Ordner> [--offen 96]`, danach `bash r2_clips2.sh <Wurzel> <Ausgabe> <Ordner>:<Clipname>`. Tabellen: `python -I -X utf8 r2_tabelle.py`.
