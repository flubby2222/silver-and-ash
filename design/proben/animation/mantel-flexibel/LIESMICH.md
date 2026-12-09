# Flexibler Mantelsaum des Jägers (Issue #1074)

Probestück außerhalb des Spiels: der Rockschoss unter dem Gürtel (`coat_l`, `coat_r` in `assets/models/hunter.glb`, unverändert) bewegt sich mit Wind, Lauf, Halt und Drehung, ohne sichtbar durch Beine, Stiefel, Körper, Gürtel, Scheide oder die linke Hand zu stechen. Alles per Skript gerechnet und gerendert, nichts heruntergeladen.

## Dateien

| Was | Wo |
|---|---|
| Clips (MP4 und GIF, 480x640 bzw. GIF 320 breit, 30 Bilder/s) je Bewegung und Ansicht | `clips/<bewegung>_<ansicht>.mp4` / `.gif` |
| Bildfolgen (acht gleich weit auseinander liegende Bilder) | `clips/<bewegung>_<ansicht>_streifen.png` |
| Prüfergebnis mit Grenzen / Gegenprobe ohne Grenzen | `pruefung/mit_grenzen.txt`, `pruefung/ohne_grenzen.txt` (je mit `.json`) |
| Bibliothek (Rig, Simulation, Prüfung) | `tools/models/mantel_lib.py` |
| Prüfer | `tools/models/mantel_pruefen.py` |
| Film (Blender) und Verpacken (ffmpeg) | `tools/models/mantel_film.py`, `tools/models/mantel_kodieren.py` |

Bewegungen: `ruhe`, `wind_vorn`, `wind_hinten`, `wind_links`, `wind_rechts` (je 4 s Schleife, Windstärke 5 m/s mit leichter Schwankung), `boeig` (6 s Schleife, Wind um 40 Grad mit zwei Böen, Richtung pendelt um +-45 Grad), `lauf` (anlaufen, laufen, anhalten, 4,4 s), `drehung` (4,4 s, Drehung auf der Stelle mit Nachschwingen). Ansichten: `hinten` (wie das Key-Art) und `seite` (von links). Die Kamera folgt dem Spieler im Körperrahmen, das Schachbrett wandert durchs Bild; bei der Drehung sieht man deshalb nur den Mantel nachschwingen.

Wind-Richtung `aus_grad`: 0 = von vorn, 90 = von rechts, 180 = von hinten, 270 = von links (Spielachsen x rechts, y oben, z vorn).

## Aufbau: Bahnen und Glieder

- **12 Bahnen**, Winkelsektoren zu je 30 Grad um die Hüftachse (Mittelpunkt des Mantels). **4 freie Glieder** je Bahn auf den Höhen y = 0,86 / 0,68 / 0,52 / 0,36 m, dazu je Bahn eine feste **Wurzel** am Gürtel (y = 1,03 m). Das sind 48 bewegliche Punkte, 12 feste.
- Die 1,5k Ecken des Modells hängen über Gewichte (Winkel-Hütchen über 12 Bahnen mal Höhen-Zelte über 5 Ebenen, höchstens 2 Bahnen x 2 Ebenen je Ecke) an den Punkten. Der Mantel bleibt ein hartkantiger Low-Poly-Körper (PS1-Stil); es gibt keine neuen Flächen.
- **Steifigkeit** (Feder zur Ruhelage, Eigenfrequenz): 9,0 / 7,5 / 6,0 / 5,0 rad/s für die Ebenen 1 bis 4, also Perioden von 0,7 bis 1,25 s. Unten schwingt es langsamer und weiter, das gibt das Gewicht eines Wollmantels.
- **Dämpfung** zeta = 0,45 (Anteil der kritischen), ein bis zwei Nachschwinger, kein Seidenflattern. Luftwiderstand 2,4 1/s gegen die Geschwindigkeit relativ zur Luft; die Bahnen bekommen je nach Lage zum Wind verschieden viel Luft (Windseite gegen Lee), das erzeugt Falten statt Starrkörper-Schwingen.
- **Querverbindungen** zwischen Nachbarbahnen: Länge 0,6 bis 1,35 mal Ruhelänge (weich, Steifigkeit 0,1), damit der Saum nicht reißt und nicht zusammenklappt.
- **Winkelgrenze je Glied** (Kegel um die Ruherichtung): 55 / 65 / 75 / 85 Grad für Ebene 1 bis 4. Gliedlängen bleiben fest.
- Verlauf: Verlet in der Welt (Ort, Blickrichtung und Tempo des Spielers bewegen den Rahmen starr; was der Körper beschleunigt, wirkt als Trägheit auf die Punkte), 60 Ticks/s, 8 Zwangsdurchläufe je Tick. Es gibt keinen Zufall.

## Grenzen gegen Clipping

Im Körperrahmen, Meter:

| Körper | Form | Maße |
|---|---|---|
| Oberschenkel links/rechts | Radialprofil aus dem echten Hosen-Netz, gedreht mit Hüftwinkel und Knie | Radius ca. 0,115 |
| Unterschenkel, Stiefel | ebenso (Profil aus Hose und Stiefel) | ca. 0,09 / 0,08 |
| Hüfte | Kapsel (-0,06, 0,99, 0) bis (0,06, 0,99, 0) | r 0,115 |
| Rücken | Kapsel (0, 0,97, -0,02) bis (0, 1,10, -0,02) | r 0,110 |
| Linker Arm | Kapsel (-0,255, 0,74, 0,025) bis (-0,265, 0,93, 0,015) | r 0,070 |
| Scheide | Quader (-0,135, 0,935, -0,172) bis (0,125, 1,105, -0,125) | |
| Linke Hand, Manschette, Rüschen | Quader (-0,338, 0,72, -0,082) bis (-0,19, 1,05, 0,085) | |

- Hüftgelenke (-0,09 / 0,98 / 0) und (0,09 / 0,98 / 0); Knie (-0,122 / 0,545 / 0,055) und (0,103 / 0,545 / 0,012). Beine schwingen im Lauf um bis 32 Grad (Hüfte), Knie bis 60 Grad.
- **Mindestabstand** zur Oberfläche: Gliedpunkte 0,03 m, Mantelecken 0,04 m (nie enger als in der Ruhe).
- Mantelecken werden nach der Haut-Verformung aus den Körpern geschoben (12 Durchläufe je Tick), auch die Stützpunkte der Dreiecke (Schwerpunkt und Kantenmitten), weil Dreiecke sonst über Beine spannen. Danach ein **Feinschliff** gegen die echten posierten Netze (BVH, nächste Oberfläche, 8 mm Rand, nur Abstand, nie Innen-Test: der war in Hohlräumen unzuverlässig).
- **Gürtelzone**: oberhalb y = 0,96 hängt der Mantel unter dem Gürtel und wird nicht mehr an den Beinen geprüft (Beinkollision nur bis y = 0,97); Beweglichkeit steigt unter dem Gürtel über 0,12 m von 0 auf 1 (Mantel ist dort eingeschnürt). Ohne das reißen Dreiecke, die halb unter dem Gürtel stecken, durch dessen Unterkante.
- Ecken innerhalb 0,05 m des Scheidenkastens und innerhalb 0,05 m von Hand, Manschette oder Rüschen werden mit Abstand zunehmend freigegeben (an der Scheide und Hand bleibt der Mantel, wo er ist).

## Prüfung

`mantel_pruefen.py` rechnet je Bewegung jeden Tick, setzt Beine, Stiefel und Körpergruppen in die Haltung des Ticks und zählt mit Blenders BVH-Baum Dreiecke des Mantels, die sich mit Hosen, Stiefeln, Körper (mit Gürtel, Schnalle, Scheide, Riemen) oder linkem Arm (mit Hand, Manschette, Rüschen) schneiden.

**Ergebnis mit Grenzen: 0 Durchstiche in allen acht Bewegungen** (`pruefung/mit_grenzen.txt`, 2.028 Ticks). Gegenprobe `--ohne-grenzen` (gleiche Simulation, keine Projektion, kein Feinschliff): in allen sieben bewegten Bewegungen Durchstiche, 18.975 bis 144.093 Dreieckspaare je Bewegung, bis zu 753 Paare in einem Tick (`pruefung/ohne_grenzen.txt`). Die Prüfung findet also, was sie finden soll.

**Ausnahme (Modellfehler, nicht Bewegung):** Im Ruhezustand schneiden 53 Mantel-Dreiecke die linke Hand samt Manschette und Rüschen (Ärmel hängt im Mantel). Diese Dreiecke und ihre Nachbarn (zwei Ringe) werden nicht gezählt; ihre Ecken bleiben am Körper. In der Ausgabe steht die Zahl unter `RUHE-DREIECKE DES MODELLS`.

## Vorschlag für das Spiel

- **Darstellung, keine Spielwirkung.** Der Mantel verändert keinen Kampfwert und keine Trefferbox. Das Ergebnis darf nie in `Core`-Spielregeln einfließen.
- **Rechnung** als Verlet-Kette: 12 Bahnen x 4 Glieder (48 Punkte) je sichtbarem Spieler, Feder zur starr mitbewegten Ruhelage, Dämpfung und Luftwiderstand, danach Zwangsdurchläufe (Gliedlänge, Winkelkegel, Querverbindung, Abstand zu Kapseln). Die Kapselprojektion braucht nur die Kapseln der Tabelle oben plus je Bein den Hüft- und Kniewinkel (aus der Gangphase des Spielers).
- **Dreiecke zu Ecken** über die Gewichte des Rigs (vorberechnet, sparse: 4 Gewichte je Ecke) in einem Schritt je Bild; kein Feinschliff nötig, wenn die Kapselränder (0,04 m) bleiben. Der Feinschliff im Probestück ist eine Prüfhilfe für die Ruhemodelle und braucht Blenders BVH.
- **Coop (ADR 0003):** Jeder Rechner leitet die Bewegung aus Zustand und Eingaben jedes Spielers ab (Ort, Blickrichtung, Tempo, Gangphase, Wind als Funktion der Spielzeit mit Seed). Es wird nichts über das Netz geschickt. Kein veränderlicher `static`-Zustand, kein `Random` ohne Seed; die Bibliothek hält das schon so.
- **Kosten:** 48 Punkte, 8 Durchläufe, Das sollte für vier Spieler in C# tragbar sein (nicht gemessen); die Hautverformung (etwa 1.500 Ecken) kann bei Entfernung auf jeden zweiten Tick gesenkt werden.

## Was der Grafikdesigner am Modell ändern müsste

1. **Linke Hand, Manschette und Rüschen aus dem Mantel ziehen** (53 Mantel-Dreiecke schneiden sie in Ruhe). Das ist heute der einzige gezählte Modellfehler und zwingt uns zu festen Ecken um die Hand.
2. **Mantel in zwei Schichten**: ein fester Gürtelring (oberhalb y = 0,96, bleibt am Körper) und ein eigener beweglicher Saum, an der Naht mit Knoten **mantel_bahn_00 bis 11** (Drehpunkte je Bahn am Gürtel, y = 1,03). Dann braucht das Spiel keine Gewichte aus der Geometrie abzuleiten.
3. **Rückseite des Gürtels** nach oben schließen: unter der Gürtelunterkante liegen Mantel-Ecken im Gürtel, das kostet uns die Einschnürung (guertel_blend).
4. Optional: Mantelsaum etwas feiner unterteilen (eine Reihe mehr bei y 0,6 bis 0,4), damit die Falten im Wind weniger groß wirken. Dreiecke, die über zwei Bahnen laufen, zeigen sonst sichtbare Kanten.

## Runde 2: gleiche Hänge links und rechts, Wind in drei Stärken

**Ursache (gemessen):** Der Mantel stand in Ruhe schon einseitig, weil das Modell asymmetrisch ist, nicht wegen Rig oder Simulation. `coat_l` reicht bis x = -0,637 m, `coat_r` nur bis 0,367 m. Abstand jeder Ecke zum Spiegelbild: Saum (y 0,4-0,6) im Mittel 10,7 cm, höchstens 30,2 cm; y 0,6-0,8 im Mittel 4,6 cm; oberhalb y 0,8 im Mittel 0,4 cm (symmetrisch). Ruhelage der Bahnpaare j und 11-j, Abweichung nach Ebene: 0,3-3,3 cm / 0,5-6,5 Grad (Ebene 1), 2,5-11 cm / 1-24 Grad (2), 7-22 cm / 12-26 Grad (3), 10-21 cm / 7-55 Grad (Saum, 4); am stärksten an den Bahnen 3/8 und 4/7. Die Ruhe-Simulation fügt nichts hinzu (Ecke ändert sich nicht, Versatz 1,3 cm).

**Behebung:** `Figur(glb, symmetrie="rechts")` setzt `coat_l` in der geladenen Kopie als Spiegelbild von `coat_r` (x -> -x, Normalen gedreht). `coat_r` ist die schmalere, ruhigere Hälfte. `"alt"` ist der Modellzustand (Gegenprobe), `"links"` spiegelt umgekehrt. `hunter.glb` auf main bleibt unverändert.

**Änderungsliste für den Grafikdesigner (neuer Punkt 5):** Saum von `coat_l` als Spiegelbild von `coat_r` bauen (heute 772 gegen 834 Ecken, links am Saum bis 22 cm weiter ausgestellt). Das gilt für Ruhelage und Modell, die Probekopie zeigt das Ergebnis.

**Prüfschritt Symmetrie in Ruhe** (`mantel_pruefen.py --nur-symmetrie [--symmetrie rechts|alt]`): Grenzen Bahnpaar höchstens 1,0 cm und 2,0 Grad, Ecke nach der Ruhe-Simulation höchstens 1,5 cm. Begründung: 1 cm sind bei 640 Pixeln für 2,2 m rund 3 Pixel, also gerade nicht sichtbar; 2 Grad sind bei einem Glied von 0,2 m etwa 0,7 cm; die 1,5 cm für die Ecke lassen der Simulation Platz (gemessen 0,81 cm durch Hand- und Scheidenzone, die nur auf einer Seite stehen).

| Zustand | Bahnpaar | Ecke Mittel/Max | Ergebnis |
|---|---|---|---|
| symmetrisiert (`rechts`) | 0,0 cm, 0,0 Grad | 0,05 / 0,81 cm | symmetrisch |
| Gegenprobe `alt` | 22,12 cm, 54,6 Grad | 4,21 / 30,24 cm | asymmetrisch (rot) |

**Wind in drei Stärken:** `wind_leicht` 2,5 m/s, `wind_mittel` 5 m/s, `wind_stark` 8 m/s, jeweils Schleife über 4 s mit 18 % und 8 % Schwankung (Spitzen also bis etwa 3,2 / 6,3 / 10 m/s). Richtung 50 Grad aus Sicht des Jägers: der Wind kommt schräg von vorn rechts (0 = von vorn, 90 = von rechts). So bekommt die rechte Hälfte den Wind, die linke liegt im Lee und reagiert anders.

**Gewollte Asymmetrie im Wind:** `luft_je_bahn` moduliert jede Bahn mit eigener Frequenz und Phase (j % 3, j * 2,399). Das ist das Flattern und kein Fehler; es ist nicht spiegelsymmetrisch. In Ruhe (ohne Wind) ist der Mantel symmetrisch.

**Durchstich-Prüfung** (`pruefung/runde-2/`): mit Grenzen ruhe, wind_leicht, wind_mittel, wind_stark je 180 bzw. 240 Ticks, 0 Durchstiche (größter Versatz 0,13 / 0,19 / 0,25 m). Gegenprobe ohne Grenzen: ruhe 0, wind_leicht 83.469 Paare in 240 Ticks (höchstens 382 je Tick), wind_mittel 72.712 (436), wind_stark 57.338 (270). Runde 1 (`pruefung/mit_grenzen.txt`) steht unverändert da; die Beine und der Körper sind mit dem Symmetriefix neu gerechnet, die Szenarien boeig, lauf, drehung und wind_vorn/hinten/links/rechts wurden in Runde 2 nicht neu geprüft.

**Clips und Raster (Runde 2):**
- `clips-runde-2/`: 4 Ruhe-Clips (vorn, hinten, links, rechts), 12 Wind-Clips (`wind_leicht|mittel|stark` je vorn, hinten, links, rechts) als MP4, GIF und Streifen, dazu `ruhealt_vorn` und `ruhealt_hinten` (alter Zustand zum Vergleich). `links` heißt die Kamera auf der linken Seite des Jägers, `rechts` auf der rechten.
- `raster_wind_staerke_x_ansicht.png`: Zeilen = Stärke, Spalten = Ansicht, je drei Phasen.
- `ruhe_vergleich_alt_neu.png`: oben alt, unten neu, links vorn, rechts hinten.
- `raster_ruhe_4_ansichten.png`.
- Neues Werkzeug `tools/models/mantel_raster.py`.

**Unsicher:** Der gespiegelte Saum sieht aus der Nähe nach einer Spiegelung aus (gleiche Falten links und rechts); ob das dem Menschen als zu glatt erscheint, ist ungeprüft. Die Szenarien boeig, lauf, drehung wurden mit dem symmetrischen Mantel nicht neu geprüft oder gefilmt.

## Runde 3: harter Durchdringungs-Check, Stiefelrand

**Urteil des Menschen:** Der Mantel geht an den Stiefeln durch den oberen Rand.

**Ursache:** Die Prüfung der Runde 2 nahm eine "Handzone" von der Prüfung aus, und diese Zone schloss Beine und Stiefel ein. Genau dort lagen die Verletzungen, sie wurden als Modellbestand weggezählt. Dazu findet ein reiner Dreiecks-Überlapp keine Punkte im offenen Stiefelschaft und keine Kanten, die nur die Randecke schneiden.

**Neues Werkzeug `tools/models/durchdringung_check.py`:** prüft jedes bewegte Teil (hier coat_l, coat_r, Rüschen, hand_l) gegen die echten Netze aller anderen Teile, Bild für Bild. Drei Arten von Treffern: UEBERLAPP (Dreiecke schneiden sich), INNEN (Punkt liegt im Zielnetz, Strahl waagerecht von der Schnittmitte) und ABSTAND (näher als 2 mm an der Oberfläche). Stichproben sind Eckpunkte, Dreiecksmitten und Kantenmitten. Ausgenommen wird nur, was schon in der Ruhehaltung des Modells durchsticht (Modellfehler), und nie unterhalb von y 0,70 und nie Beine oder Stiefel. Bei Treffern: Exit-Code 1, Ausgabe von Teil, Gegenteil, Art, Bild, Ort, Tiefe, dazu Markierungsbilder (vorn und seitlich, Treffer rot).

**Einbindung:** `mantel_film.py` und `mantel_pruefen.py` rufen den Check nach jeder Bewegungserzeugung auf; ist er rot, bricht der Film ab, ohne Bilder. Abschalten nur mit `--ohne-durchdringungs-check`. Ich habe ihn nur für den Altstand-Vergleich (`ruhealt_*`, absichtlich der alte Mantel) benutzt. `--check-jeden N` prüft nur jedes N-te Bild (nur für die Nahaufnahme benutzt), `--check-bilder ordner` schreibt Markierungsbilder.

**Gegenprobe auf dem Stand von Runde 2** (`pruefung/runde-3/gegenprobe_runde2.txt`): ruhe in 90 von 90 geprüften Bildern rot, wind_leicht, wind_mittel und wind_stark je 120 von 120. coat_l gegen leg_hose und boot_l, INNEN bis 15 bis 16 mm, zum Beispiel boot_l bei [-0,135, 0,602, 0,135]. Markierungen: `pruefung/runde-3/gegenprobe_stiefelrand_ruhe.png` und `gegenprobe_stiefelrand_wind_stark.png` (links Vorderansicht, rechts Seite, rot = Treffer).

**Korrektur der Grenzen (GRENZEN_VERSION 11):** Stiefelschaft samt Oberrand mit Spiel (14 mm unterhalb y 0,70, darüber 8 mm), die festgehaltenen Eckpunkte der Handzone werden nur noch von den Beinen weggeschoben, und ein Nachschliff schiebt jeden Punkt höchstens einmal je Durchgang waagerecht aus dem Zielnetz, bis höchstens 6 cm von der Simulation entfernt.

**Ergebnis (alle Bilder, Check ohne Auslassung):**

| Szenario | Bilder | Treffer | Laufzeit Check |
|---|---|---|---|
| ruhe | 180 | 0, grün | 93 s |
| wind_leicht | 240 | 0, grün | 130 s |
| wind_mittel | 240 | 0, grün | 126 s |
| wind_stark | 240 | 0, grün | 114 s |
| boeig | 360 | 0, grün | 316 s |
| lauf | 264 | 28 Bilder rot | 170 s |
| drehung | 264 | 8 Bilder rot | 178 s |

**Offen, ehrlich:** Lauf (Bilder 34 bis etwa 87) und Drehung (ab Bild 35) sind mit dem symmetrischen Mantel noch rot: coat_l gegen die Hose an der linken Hüfte, y 0,67 bis 0,74, INNEN bis 45 mm (Lauf), bis 26 mm (Drehung), dazu einmal coat_r mit 60 mm. Der Nachschliff behebt tiefe Durchstiche nicht, größere Grenzen erzeugen neue am Stiefel. Wahrscheinlich ist das Beinprofil der Simulation am vorderen linken Oberschenkel für den Schwung nach vorn zu klein; das muss in der Simulation, nicht im Nachschliff behoben werden. Lauf und Drehung gehören deshalb nicht zum Vorschlag für das Spiel, solange der Check rot ist. Die Wind-Clips und die Ruhe sind grün und stehen in `clips-runde-3/`.

**Clips:** `clips-runde-3/` mit ruhe und Wind in drei Stärken aus vier Ansichten (mp4, gif, Streifen), `ruhealt_vorn/hinten` zum Vergleich, die Rasterbilder `raster_wind_staerke_x_ansicht.png`, `raster_ruhe_4_ansichten.png`, `ruhe_vergleich_alt_neu.png` und die Nahaufnahme der Stiefel bei starkem Wind in `clips-runde-3/nah/` (vorn, links, rechts).

**Unsicher:** Der INNEN-Test nimmt einen Strahl von der Schnittmitte und ist beim zweibeinigen Hosennetz nur angenähert. Stichproben sind Punkte, nicht Flächen: ein Dreieck, das mitten über eine Kante streicht, kann zwischen den Stichproben liegen (UEBERLAPP fängt das meist). Die Handzone um die linke Hand bleibt fest. Das linke Bein und der linke Stiefel sind im Modell nicht spiegelgleich zum rechten. Der Rand von 14 mm macht den Mantel am Bein etwas bauschiger.

## Runde 4: Hüfte links (nicht grün, Stand ehrlich)

Urteil zu Runde 3: „Ruhe/Wind ok, Hüfte nachholen“. Ruhe und Wind sind unverändert (der neue Code wirkt nur bei bewegtem Bein, `s` = 0 in Ruhe).

**Ursachen gefunden:**
1. Das gespiegelte Mantelstück liegt in Ruhe am linken Bein bis 23 mm im Hosenprofil. Diese Ruhe-Durchdringung wurde in den Schwung mitgenommen (negatives `mins_v`). Neu: `bein_luft` (6 mm), skaliert mit der Beinbewegung (`bein_raus`). Lauf 28 auf 26 rote Bilder.
2. Der INNEN-Test hat bei der zweibeinigen Hose falsch gemeldet (Mittelpunkt zwischen den Beinen, das vorgeschwungene Bein fängt den Strahl). Neu in `durchdringung_check.py`: Mittelpunkt lokal aus der Schnittscheibe in 15 cm Umkreis; der Strahl zählt nur, wenn er die Fläche von innen trifft. Ein reiner Normalentest wurde probiert und verworfen (Fehltreffer überall). Das ist eine Korrektur des Checks, keine Lockerung: der Punkt lag 12 mm außerhalb des linken Profils und 19 cm vom rechten Bein. Die Gegenprobe auf dem Stand von Runde 2 mit dem geänderten `_innen` wurde NICHT wiederholt.
3. Handtasche (x -0,2, y 0,80-0,93, z 0-0,07): Hand, Manschette und Rüschen liegen in Ruhe nur 9-11 mm von der Hose. Große gestreckte Dreiecke mit fast festen Ecken (fest_fak 0,4-1,0) werden von `fein` 55-70 mm bewegt und durchstechen.

**Versuche ohne Erfolg:** mehr Nachschliff-Pässe und Grenze 0,12 (keine Änderung), `hand_blend=0.14` (drehung 10 auf 5 rote Bilder, lauf 27 auf 22, aber nicht grün und nicht auf Ruhe/Wind geprüft, darum nicht übernommen).

| Szenario | rote Bilder von 264 (Stand im Code) |
|---|---|
| ruhe, wind_leicht/mittel/stark | unverändert grün (Runde 3), unter Runde-4-Code nicht neu gelaufen |
| lauf | 27 (INNEN 47 mm coat_l, coat_r 60 mm Bild 48/49, boot_l, Hand/Manschette klein) |
| drehung | 10 (Handtasche) |

Der INNEN-Strahltest „nur von innen“ ist im Check, aber nach dem letzten Lauf nicht mehr gemessen.

**Nächster Ansatz:** Taschenecken von `fein`/`nachschliff` ausnehmen (auf Ruhe/`mantel_tick` einfrieren) und die gestreckten Dreiecke durch zusätzliche Unterteilung im Modell entschärfen (Grafikdesigner). Clips und Hüft-Nahaufnahme von Runde 4 fehlen, weil `mantel_film.py` bei rotem Check abbricht; die Runde-3-Clips liegen in `clips-runde-3/`.

## Runde 5: Hüfte links (Drehung grün, Lauf nicht grün, Notbremse)

Auftrag: Check absichern, Bewegung reparieren, alle sechs Szenarien neu messen. Ablauf und Sackgassen zum Wiederholen: `tools/models/ANLEITUNG-durchdringung.md`.

**Check abgesichert, nicht geändert.** Gegenprobe gegen den bekannt roten Stand (Bibliothek aus Runde 2) mit dem Check aus Runde 4: ROT in 90 von 90 Bildern, Stiefel und Hose werden weiter gefunden. Zweitmessung je INNEN-Treffer (Strahl-Parität plus Beinprofil, `mantel_gegenprobe.py --zweitmessung`): Der alte Check meldete im Lauf INNEN 49 mm (coat_l) und 60 mm (coat_r), beide Fehlalarm (parity 0, Profil +5 bis +52 mm); alle 26 INNEN-Treffer des Checks aus Runde 4 sind ECHT. Damit ist die Änderung aus Runde 4 eine Korrektur, keine Lockerung. In Runde 5 wurde am Check nichts geändert.

**Ursache gemessen** (`mantel_diagnose.py`, Lage je Ecke nach jeder Stufe): Mantel-Dreiecke spannen sich über das vorschwingende linke Bein. Alle drei Ecken liegen außerhalb des Profils, der Schwerpunkt innen; die radiale Projektion schob tief liegende Ecken auf die Gegenseite des Beins (bis 15 cm Weg). Der Nachschliff lief jedes Mal bis an seine Grenze (48 bis 60 mm) und konnte das nicht lösen.

**Neu in `mantel_lib.py` (Parameter, `GRENZEN_VERSION` 14):**
- `bein_richtung_ruhe=1.0`: tief im Bein liegende Ecken werden in ihrer Ruherichtung um die Beinachse hinausgeschoben statt radial.
- `bein_richtung_stand=1.0`: dasselbe auch bei stehendem Bein (Drehung, Wind).
- `hand_blend` 0,05 auf 0,14 m: breitere Haltezone um Hand, Manschette, Rüschen.
- `bein_richtung_flach` (Voreinstellung 0, nicht übernommen, siehe unten).

| Szenario | Start (Runde 4, Check R4) | Runde 5 | Stand der Prüfung |
|---|---|---|---|
| ruhe | grün | grün | `pruefung/runde-5/ruhe_wind.txt` |
| wind_leicht | grün | grün | ebd. |
| wind_mittel | grün | grün | ebd. |
| wind_stark | **rot, 4 Bilder** (Tasche an der Hand, Bild 30/31/67) | **grün** | ebd. |
| lauf | 25 | **3** (ABSTAND < 2 mm an der Handtasche Bild 36-37, UEBERLAPP Stiefel Bild 57) | `lauf_drehung.txt` |
| drehung | 10 | **0, grün** | ebd. |

wind_stark war schon im Ausgangsstand rot (unter dem Check von Runde 4 nie neu gelaufen). Er wird grün, ändert sich dabei aber sichtbar an der linken Hand: Abweichung zur abgenommenen Folge bis 131 mm an den Taschenecken 634 und 85, im Mittel 6,2 mm (`mantel_vergleich.py --bezug`). Die Rucke dort sind weg (größter Sprung je Tick 124,6 auf 20,0 mm). wind_leicht weicht bis 66 mm ab (Mittel 2,5 mm), wind_mittel bis 101 mm (Mittel 4,5 mm), ruhe bis 23 mm an einer Ecke (Mittel 0,1 mm), jeweils in der Handzone. Bitte am Clip beurteilen, ob das die abgenommene Ruhe/Wind-Bewegung verletzt.

**Sprünge je Tick** (größter Weg einer Ecke von Tick zu Tick, Ticks über 100 mm): lauf 348,6 mm/15 auf 268,4 mm/14, drehung 288,9 mm/9 auf 144,1 mm/3. Beides ist im Clip noch ein Ruck und für das Spiel nicht gut genug.

**Lauf bleibt rot, Notbremse.** Vier Anläufe auf den Rest: `bein_richtung_flach=1` (Bild 57 weg, dafür 5 Bilder ABSTAND und 87 statt 14 Ticks mit Sprüngen über 100 mm), `flach=0,25` (5 Bilder), `bein_luft=0,009` (2 Bilder), beides zusammen (3 Bilder, Bild 73). Der Rest wandert zwischen Bild 36-38, 57 und 73 und sitzt immer an der Handtasche (x -0,19, y 0,81-0,90): Hand, Manschette und Rüschen liegen schon in Ruhe nur 9-11 mm von der Hose, die fest gehaltenen Taschenecken haben keinen Platz, wenn das Bein vorschwingt. Vorschlag an die Leitung: Grafikdesigner prüft Abstand Hand/Manschette zur Hose und die Unterteilung der Tasche am linken Mantel; danach erneut prüfen.

**Clips:** `clips-runde-5/` nur für die Drehung (vorn, links, Hüft-Nahaufnahme; mp4 und Streifen, Raster `raster_drehung.png`). Im Raster sieht man in der zweiten Spalte vorn den Ruck als zerknitterte Mantelfront: grün im Check, aber noch nicht spieltauglich. Lauf-Clips fehlen, weil `mantel_film.py` bei rotem Check abbricht und der Opt-out tabu ist.

**Neue Werkzeuge:** `mantel_gegenprobe.py` (fremde Bibliothek oder fremder Check gegen dieselbe Bewegung, Zweitmessung), `mantel_diagnose.py` (Lage einzelner Ecken nach jeder Stufe), `mantel_vergleich.py` (Sprünge je Tick, Abweichung zu einer Bezugsfolge, läuft mit Blenders Python), `mantel_film.py` mit `--mitte`/`--bildhoehe` für die Nahaufnahme.

## Unsicherheiten

- Die Verformung ist eine Verschiebungs-Haut, kein echter Stoff: Dreiecke zwischen Bahnen mit sehr verschiedener Auslenkung strecken sich (ungeprüft bei mehr als 6,5 m/s Wind).
- Die Beinprofile sind aus dem Mesh abgeleitet und gelten nur für diese Hose und die Gangphase des Probestücks (Hüfte bis 32 Grad, Knie bis 60 Grad). Andere Bewegungen (Springen, Rutschen, Ducken) müssen erst eingemessen werden.
- Geprüft wird nur der Mantel gegen Beine, Körper und linken Arm, nicht gegen Waffen in der Hand oder gegen das Level.
- Blender-Stoff-Simulation zum Vergleich habe ich nicht gebaut; die Eigenrechnung ist nachvollziehbar und ist die, die das Spiel übernehmen kann.

## Werkzeuge

```
blender --background --python tools/models/mantel_pruefen.py -- assets/models/hunter.glb [--szenarien lauf,drehung] [--ohne-grenzen] [--param rand_ecke=0.04] [--json aus.json] [--cache ordner]
blender --background --python tools/models/mantel_film.py -- assets/models/hunter.glb bilderordner [--szenario wind_links] [--ansicht hinten,seite] [--param k=v] [--cache ordner] [--stand 0,20]
python tools/models/mantel_kodieren.py bilderordner clips [--ffmpeg pfad]
```

`--cache` teilt die gerechneten Mantelfolgen zwischen Prüfer und Film (Schlüssel enthält alle Parameter). Der Prüfer endet mit Exit-Code 1, wenn mit Grenzen ein Durchstich bleibt.

```
blender --background --python tools/models/durchdringung_check.py -- datei.glb bewegung.npz --bewegt coat_l,coat_r [--gegen ...] [--ausser ...] [--toleranz 0.002] [--jeden N] [--bild ordner]
```

Neue Bewegungswerkzeuge rufen `durchdringung_check` nach der Erzeugung auf. Schalter `--ohne-durchdringungs-check` (Film und Prüfer) nur mit Nennung im Bericht.

## Hinweis zum schlanken Stand auf main

Auf main liegen nur die Skripte, das angenommene Modell und die Bilder, auf die sich Urteile beziehen (Wind-Raster, Streifen von Lauf und Hand, Vorher/Nachher der Runde 28, Prüfergebnisse). Clips (mp4/gif), Zwischen-Modelle und Einzelansichten älterer Runden liegen nur auf dem Branch `feat/mantel-flexibel-1074`; Verweise auf sie in diesem Text laufen daher ins Leere.
