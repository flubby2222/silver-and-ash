# Probestück Issue #1309 (Effekte): Stufenlicht und Scherben

Alles entsteht per Skript: `kiste_effekte.py` (NumPy aus dem Blender-Python, kein bpy). Aufruf aus dem Repository-Wurzelverzeichnis:

    "<Blender>/5.3/python/bin/python.exe" -I design/proben/effekte/kiste-oeffnen-1309/kiste_effekte.py [scherben|licht|alles]

Laufzeit etwa 4 Minuten je Teil. Die Kiste (Platzhalter aus Probestück 1307, nur gelesen) lässt sich über `KISTE_GLB` ersetzen. Das Stück ist `assets/models/blunderbuss.glb`. Der Deckel öffnet hier nur als Platzhalter; die Bewegung gehört dem Animationsdesigner. Nichts davon ist im Spiel.

Bild: 854x480-Pixelmaß (70 Grad, Augenhöhe 1,6 m), Ausschnitt gerastert, Laternenhelligkeit und Nebel wie im Spiel, Körnung (15 Bit, Bayer 4x4) zuletzt. Alle Teilchen sind harte Pixel im Punktmuster, kein weiches Glühen.

## Teil 1: Scherben (neu entdecktes Stück)

Das Stück dreht sich unter einem schwarzen Filter (Schattenriss mit hellem Rand oben und links, in zwei Schwarztönen), bremst, Risse zeichnen sich ab (ab 1,15 s), bei 1,45 s platzt der Filter in schwarze Scherben, drei Bilder Aufblitzen, das Stück leuchtet in der Stufenfarbe auf (Epic) und dreht weiter. Die Scherben sind Zellen (Voronoi) im Schattenriss, mit hellem Rand, damit sie sich vom dunklen Gewölbe lösen; am Ende lösen sie sich im Punktmuster auf.

| | A: wenige große Splitter | B: viele kleine |
|---|---|---|
| Clip | `scherben-a-grosse-splitter.gif` | `scherben-b-viele-kleine.gif` |
| Übersicht | `scherben-a-grosse-splitter-uebersicht.png` | `scherben-b-viele-kleine-uebersicht.png` |
| Scherben | 9 | 46 |
| Fläche je Scherbe (Pixel, im 300x300-Ausschnitt) | Mittel 838, 415 bis 1391 | Mittel 164, 78 bis 293 |
| Kantenlänge im Mittel | 53 px | 21 px |
| Fluggeschwindigkeit, Drehung, Schwerkraft | 95 px/s, langsam, 300 px/s2 | 210 px/s, schnell, 520 px/s2 |
| Lebensdauer der Scherben | 1,0 s = 60 Ticks | 0,75 s = 45 Ticks |
| Gesamtdauer | 2,8 s = 168 Ticks | 2,8 s = 168 Ticks |

Der Schattenriss misst 7539 Pixel (Stück etwa 0,9 m groß in 1,3 m Entfernung, bewusst größer als im Spiel, damit die Zellen lesbar sind). Das GIF ist 2-fach vergrößert.

## Teil 2: Stufenlicht (fünf Stufen)

`stufenlicht-fuenf-stufen.gif`: fünf Felder nebeneinander, gleiche Uhr, 4 s bei 20 Bildern/s. `stufenlicht-uebersicht.png`: je Stufe sechs Zeitpunkte. `stufenlicht-schwebend.png`: alle fünf im schwebenden Endzustand. Jede Stufe enthält die vorige und legt etwas darauf: Common Licht auf Boden und Wand plus 8-stufiges Glühen am Stück; Rare dazu 3 Strahlen; Epic 5 Strahlen und Funken (3 px); Legendary 7 schwingende Strahlen, Bodenring, Flackern, 16 Funken; Vampiric 9 Strahlen, 2 Ringe, Herzschlag-Puls, 22 Funken (4 px) und 4 Tropfen.

| Stufe | Dauer des Aufbaus (Ticks) | Strahlen | Funken | Helligkeit Bild ohne/mit | Gewinn nur Licht | Fläche, die sich um mehr als 24 verändert |
|---|---|---|---|---|---|---|
| Common | 60 | 0 | 0 | 55,7 / 72,0 | 16,3 | 20,7 % |
| Rare | 90 | 3 | 0 | 55,6 / 74,3 | 18,6 | 27,5 % |
| Epic | 120 | 5 | 8 | 55,4 / 81,0 | 25,7 | 33,4 % |
| Legendary | 150 | 7 | 16 | 55,7 / 91,4 | 34,8 | 39,9 % |
| Vampiric | 180 | 9 | 22 | 56,0 / 74,3 | 19,7 | 32,5 % |

Helligkeit = mittlere Luminanz 0 bis 255, gemessen 0,5 s nach Ende des Aufbaus. Die Steigerung ist bis Legendary messbar; Vampiric ist im Mittel dunkler, weil Rot auf dem Holz wenig Luminanz bringt (Strahlenfläche dort mit 8427 Pixeln am größten). Abstand der Hauptfarben (RGB) benachbarter Stufen: Common-Rare 150, Rare-Epic 95, Epic-Legendary 178, Legendary-Vampiric 86.

## Fehlende Palettentöne (Vorschlag, nicht in `hauptpalette.json`)

Violett (Epic) und Blutrot (Vampiric) gibt es. Es fehlen ein gesättigtes Grün (Haut/Knochen ist Oliv-Grau), ein gesättigtes Blau (Eisen und Stoff sind gedämpft) und ein Orange (Messing ist Gelb, die Spitze von Blutrot Lachs). Im Skript stehen Vorschläge mit je 8 Stufen: `GRUEN`, `BLAU`, `ORANGE`. Hauptfarbe = Stufe 5 (Index 4), Aufheller = Stufe 7, Rand = Stufe 3. Epic nutzt Violett Index 5, Vampiric Blutrot Index 5.

## Grenzen

- Kiste und Deckel sind Platzhalter; die Strahlen sitzen in Bildschirmpunkten, nicht im Raum.
- Holz färbt das Licht stark: Common wirkt am Holz gelbgrün, Vampiric und Legendary sind auf der Kiste ähnlich (Orange gegen Rotorange). Die Unterscheidung tragen Stück, Boden-Fläche in der Öffnung, Strahlen und Funken.
- Nicht im Spielshader geprüft, Bewegung vom Menschen zu beurteilen. GIFs sind 1,3 bis 4,5 MB.

## Runde 2 (Stufenlicht mit Truhe H2, Scherben A nachgebessert)

Skripte: `kiste_effekte_r2.py` (Stufenlicht) und `kiste_scherben_r2.py` (Scherben A); Runde 1 und Variante B bleiben unverändert in `kiste_effekte.py`. Blender-Python mit NumPy, `-I`, je etwa 3 bis 4 Minuten.

### Stufenlicht

- **Truhe:** H2 mit Beschlägen A1 (`kiste_h2_unverschlossen.glb` aus Issue 1307, nur gelesen). Der Deckel steht auf 65 Grad (Wert aus `r3_ansichten_h2.png`); ob die Datei den Deckel schon so liefert, ist nicht gesondert geprüft, das Skript setzt den Winkel selbst um den Scharnierpunkt.
- **Farbe nicht im Holz:** Das Stufenlicht beleuchtet Boden, Wand und Öffnung mit Faktor 1,9, Truhe und Gegenstand nur mit Faktor 0,30 (Runde 1: 1,5 auf allem). Common ist dadurch nicht mehr gelbgrün (Bildmittel B 48,8 auf 54,9, G und B näher beieinander), Rare nicht mehr cremeblau.
- **Strahlen im Raum:** Dreiecke in der Szene, vom Öffnungsrand zur Kamera gedreht, mit Tiefentest hinter dem Deckel und der Truhenkante; Dichte per Bayer-Raster. Kein Umbau des Spielcodes nötig, im Spiel wären es Quads mit demselben Raster. Strahlenpunkte je Stufe (Mittel über alle Bilder): Rare 3247, Epic 7141, Legendary 12418, Vampiric 19651.
- **Vampiric als höchste Stufe:** Rot hat wenig Helligkeit, also bekommt es Fläche (größter Radius 4,8 m, neun Strahlen, 22 Funken à 4 Punkt, drei Ringe, die nach innen laufen), Bewegung (Puls, Umgebungshelligkeit 44,4 bis 57,5 gegen Legendary 57,3 bis 65,4) und Tropfen (6 Stück, 3 mal 5 Punkt). Dazu wird der Raum dunkler (Laterne auf 0,42 gedimmt). Folge, offen gesagt: Vampiric ist im Bildmittel die dunkelste der oberen Stufen (64,1 gegen Legendary 87,7), es liest sich über Farbfläche und Puls als höchste, nicht über Helligkeit. Das Urteil darüber trifft der Mensch in Bewegung.
- **Abstand Legendary gegen Vampiric im Endzustand** (`r2_messwerte-endzustand.json`): Bildmittel-RGB 24,5 (Runde 1) auf 44,0 (Runde 2); punktweise im Mittel 37,3 auf 80,1. Abstände der Nachbarn Common–Rare, Rare–Epic, Epic–Legendary, Legendary–Vampiric: Runde 1 24,9 / 28,0 / 39,5 / 24,5; Runde 2 22,4 / 23,8 / 40,6 / 44,0. Common–Rare und Rare–Epic liegen im Bildmittel weiter knapp, weil Holz und Umgebung gemeinsam grau-warm sind; getrennt tragen Boden, Öffnung und Strahlen die Farbe.
- **Dauer** wie Runde 1 (1,0 / 1,5 / 2,0 / 2,5 / 3,0 s = 60 / 90 / 120 / 150 / 180 Ticks).
- **Licht-Gewinn nur Licht** (mittlere Helligkeit mit minus ohne Effekt): Common 10,5, Rare 11,3, Epic 15,7, Legendary 20,9, Vampiric minus 12,4 (Absicht, dunklerer Raum). Messwerte je Stufe in `r2_messwerte-licht.json`.

Dateien: `r2_stufenlicht-fuenf-stufen.gif` (alle fünf auf einer Uhr, 3,7 MB), `r2_stufenlicht-uebersicht.png`, `r2_stufenlicht-schwebend.png` (Endzustand nebeneinander), `r2_vergleich-runde1-runde2.png`.

### Scherben A (angenommen), nachgebessert

Form, Zahl (9) und Bewegung unverändert. Geändert nur: Rand zwei statt ein Bildpunkt breit und heller (Stein 14 statt 11), Risse zwei Punkt breit, in der letzten Phase in der hellen Stufenfarbe statt Stein 12. Gemessen (`r2_messwerte-scherben.json`):

| | Runde 1 | Runde 2 | Runde 2 in Spielgröße |
| --- | --- | --- | --- |
| Randpunkte | 439 | 863 | 384 |
| Rand-Helligkeit | 109,3 | 132,8 | 132,8 |
| Gewölbe daneben | 27,7 | 27,7 | 27,6 |
| Rand zu Gewölbe (Verhältnis) | 3,28 | 3,94 | 3,96 |
| Risspunkte kurz vor dem Platzen | 242 | 483 | 207 |
| Anteil der Fläche | 3,8 % | 7,6 % | 18,5 % |
| Riss-Helligkeit | 117,5 | 208,0 | 208,5 |

Spielgröße: Maßstab 1,0 statt 2,1, Stück im Mittel 180 Bildpunkte groß (115 bis 355), Ausschnitt 160 mal 160 und im Streifen zweifach vergrößert. Die Splitter bleiben dort an Rand und Rissen lesbar; die Fläche selbst ist fast schwarz (Helligkeit 17), gelesen wird also nur über den Rand. Das ist eine Schätzung des Maßstabs über der Kiste (etwa 0,48 der Probengröße), nicht im Spiel gemessen.

Dateien: `r2_scherben-a-grosse-splitter.gif`, `r2_scherben-a-grosse-splitter-uebersicht.png`, `r2_scherben-a-spielgroesse.gif`, `r2_scherben-a-spielgroesse-uebersicht.png`, `r2_scherben-a-runde1-runde2.png` (Runde 1, Runde 2 und Spielgröße untereinander, gleiche Zeitpunkte).

## Runde 3 (Inhalt der Truhe, leichte Bewegung)

Urteil des Menschen zu Runde 2: die farbigen Platzhalter gefallen, sie sollen eine leichte Animation bekommen und der Inhalt der Truhe werden. Skript: `kiste_effekte_r3.py` (lädt `kiste_effekte_r2.py`; Strahlen, Funken, Raumlicht, Ringe, Tropfen und Scherben bleiben wie Runde 2). Truhe: `modelle_r4/kiste_h2_platte_futter.glb` aus Issue 1307, nur gelesen; Knoten `base`, `glow`, `lid`, `lock` wie angekündigt, Fläche `glow` 0,60 mal 0,38 m, Oberkante y 0,126, Deckel 65 Grad.

### Zwei Varianten der Bewegung

- **Schimmern:** eine langsame Welle läuft über die Fläche, das Punktmuster wabert (hell, Hauptfarbe, dunkel). Die mittlere Helligkeit bleibt fast gleich, es bewegt sich die Rasterung.
- **Atmen:** die ganze Fläche wird gleichmäßig dichter und lichter, zur Mitte hin etwas stärker.
- **Körper:** Die Fläche ist von Anfang an dicht (Dichte 0,80 bis 0,98 statt 0,30 bis 0,95 in Runde 2); die unterste Randzeile ist dunkel, die oberste hell. Die Stufenfarbe liegt als harte Hell/Haupt/Dunkel-Punkte der Rampe darauf, kein weiches Glühen.
- **Vampiric:** Der Herzschlag aus dem Raum (Periode 1,2 s) steuert die Fläche mit, es kommt keine zweite Bewegung dazu. Schimmern hat dort nur eine schwache Welle obendrauf.
- Stärke steigt mit der Stufe (Schwankungsanteil 0,10 / 0,12 / 0,14 / 0,17), Periode sinkt (Atmen 3,4 / 3,0 / 2,6 / 2,2 s, Schimmern 3,2 / 2,8 / 2,4 / 2,0 s).

### Sichtbarkeit aus Spielhöhe (Befund)

Aus Augenhöhe 1,6 m, 1,8 m Abstand und Deckel 65 Grad verdeckt die Vorderwand der Truhe den Boden fast ganz. Von der Fläche (3734 Bildpunkte unverdeckt, 6,0 % des Bildes) sind **nur 16,3 % sichtbar (610 Bildpunkte, ein dünner Streifen an der Hinterkante)**. Als Inhalt, der körperhaft wirkt, trägt das nicht. Vorschlag (mit Präfix `r3h_` gerechnet, sonst identisch): die Fläche um 0,16 m anheben, also die Truhe höher gefüllt (Oberkante y 0,286 statt 0,126). Dann sind **65,2 % sichtbar (2436 Bildpunkte)** und die Fläche liest sich als Inhalt. Das wäre eine Änderung am Modell von Issue 1307 (Position des Knotens `glow`, nicht mehr als 0,16 m nach oben); im Skript ist es nur ein Verschiebewert (`GLOW_LIFT`).

### Messwerte

Mittlere Helligkeit (Luma 0 bis 255) der sichtbaren Fläche, 10 s im Beharrungszustand ab D + 0,3 s, 12 Bilder je Sekunde, ohne Stück darüber. Zu lesen als: min bis max, Periode der stärksten Frequenz (FFT), Streuung je Bildpunkt (mittlere Standardabweichung über die Zeit), Anteil der Bildpunkte, die zwischen zwei Bildern (1/12 s) um mehr als 6 Stufen wechseln. Vollständig in `r3_messwerte.json` (Modell wie im Modell) und `r3h_messwerte.json` (angehoben).

Variante Atmen, angehoben (`r3h_`): Common 178,3 bis 193,3 (8,1 %), Rare 157,9 bis 177,8 (11,9 %), Epic 164,9 bis 197,6 (17,8 %), Legendary 169,0 bis 195,6 (14,6 %), Vampiric 107,2 bis 118,7 (10,5 %, Periode 1,2 s).
Variante Schimmern, angehoben: Schwankung der Mittelhelligkeit nur 0,5 bis 0,9 % (Vampiric 4,1 %), dafür Streuung je Bildpunkt 6,0 / 7,6 / 10,7 / 11,0 / 5,8 und 0,9 bis 3,4 % wechselnde Bildpunkte je Bildpaar.
Unangehoben (`r3_`, Modell wie geliefert): gleiche Muster, Atmen 6,2 / 10,6 / 14,8 / 11,8 / 7,2 %, Schimmern 1,2 bis 3,9 %, jeweils auf nur 610 Bildpunkten.
Vampiric ist im Mittel dunkler (um 105 bis 118), weil das Rot wenig Helligkeit hat; der Unterschied zu Legendary (um 170 bis 185) bleibt als Stufenmerkmal erhalten.

### Stufenfolge an derselben Kiste

`r3_stufenfolge-common-rare-epic.gif` (und `r3h_`): beide Varianten nebeneinander, Common 1,6 s, Rare 1,8 s, Epic 2,2 s. Der Deckel bleibt offen; bis 0,6 s nach dem Schlag zeigt die Fläche die bisher erreichte Stufe, dann wechselt sie auf die neue Farbe (Rare zuerst Common-Grün, Epic zuerst Rare-Blau). Das Stück ist dabei ausgeblendet. Der Streifen dazu: `r3_stufenfolge-streifen.png`.

### Dateien

`r3_stufenlicht-schimmern.gif`, `r3_stufenlicht-atmen.gif` (alle fünf Stufen, 5 s, 12 Bilder je Sekunde, je etwa 2,8 MB), `r3_uebersicht.png` (je Variante und Stufe sechs Ausschnitte der Fläche), `r3_vergleich-runde2-runde3.png`, `r3_messwerte.json`; dieselben Dateien mit Präfix `r3h_` für den Vorschlag mit höher gefüllter Fläche.

### Grenzen

Bewegung nur in Zahlen und Standbildern beurteilt, nicht im Spiel. Die Messreihe läuft ohne das schwebende Stück; im Bild verdeckt es einen Teil der Strahlen, nicht der Fläche. Die Zeitpunkte des Stufenwechsels (0,6 s) sind meine Annahme.
