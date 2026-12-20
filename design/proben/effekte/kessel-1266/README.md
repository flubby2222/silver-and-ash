# Probestück #1266: brodelnder Hängekessel (Effekte, Runde 1)

Modell: Hängekessel des Grafikdesigners (`design/proben/grafik/kessel-1266/modell/kessel_haengend.glb`, nur gelesen).
Alles entsteht per Skript, nichts heruntergeladen. Dies ist ein Probestück außerhalb des Spiels; nichts in `assets/` oder `src/`.

## Dateien

| Clip (mp4 + GIF in `clips/`, Bildstreifen in `streifen/`) | Inhalt |
|---|---|
| `simmern_2m`, `simmern_4m` | sanftes Simmern mit Feuer |
| `kochen_2m`, `kochen_4m` | starkes Kochen mit Feuer |
| `nur_sud_simmern_2m/4m`, `nur_sud_kochen_2m/4m` | Vergleich: nur Sud, Dampf und Blasen, ohne Feuer, ohne Feuerlicht |

- Alle Clips: Spielbild 854 x 480 (70 Grad senkrecht, Augenhöhe 1,6 m, Blick auf den Kessel), Schleife genau 1 s = 60 Ticks in 20 Bildern (alle 3 Ticks). Das GIF ist 1:1, die mp4 ist dieselbe Schleife dreimal, mit Nearest-Neighbour auf 1708 x 960 vergrößert (keine Weichzeichnung).
- Bildstreifen: 10 Bilder, alle 6 Ticks, Ausschnitt um den Kessel (4 m: 2-fach vergrößert). Die Zahl in der Ecke ist der Tick.
- `messwerte.json`: alle Zahlen unten, vom Skript gemessen.
- Das Skript erzeugt alles neu: `"<Blender>/5.3/python/bin/python.exe" -I kessel_effekt.py` (Blender-Python hat NumPy; ffmpeg im PATH für die mp4, sonst `--ohne-mp4`). Zwei Läufe hintereinander liefern byte-gleiche Dateien (mit `git status` geprüft). Dauer etwa 2,5 Minuten.
- `kessel_szene.py`: glb-Rasterer mit G-Puffer (Weltposition, Normale, Albedo, Tiefe je Bildpunkt), Licht, Nebel und 15-Bit-Körnung wie in `level.fs`. Ein Näherungsbau des Spiel-Shaders wie bei den früheren Proben, kein Spielbild.

## Was zu sehen ist

- **Sud:** Blasen wachsen (35 bis 100 % ihrer Größe), platzen in fünf Tropfen und eine gestrichelte Welle auf dem Sud. Der Sud schwankt leicht (Textur verschoben, ganzzahlige Frequenzen), ein heller Streifen wandert darüber. Bleibt in der Haut/Knochen-Reihe der Hauptpalette.
- **Dampf:** grobe Zellen aus Stein 10 bis 12, mit dem 4 x 4-Punktmuster als „Dichte“ statt Alphawert, steigt über den Rand, wächst, löst sich auf.
- **Feuer:** dieselben Mittel wie Fackel und Reinigende Flamme: Flammenzungen als Daumenkino (9 x 15 Texel, 5 Bilder, alle 6 Ticks ein Bild, Messing/Gold 7, 6, 5, 3), Glut am Boden der Feuerstelle (Messing 3 bis 7, pulsiert), wenige Funken (Messing 7, 6, 4). Zungen und Glut werden von Steinen und Kessel verdeckt (Tiefenprüfung).
- **Licht:** ein Punktlicht unter dem Kessel in Messing 5, Modell der Fackel (`(1 - d/R)^2`, weicher Abfall, keine Stufenringe, kein Glühen), Stärke schwankt, die Lichtmitte wandert.
- **Rot:** Das Feuer nutzt nur die Messing/Gold-Reihe, nie Blutrot. Rot bleibt Blut, Treffern, Gefahr und Vampirischem vorbehalten (Art Bible, Effekte); das Licht ist Messing 5 wie bei der Fackel. Dampf ist Stein, Sud und Blasen sind Haut/Knochen.

## Messwerte (alle aus dem Skript, siehe messwerte.json)

**Sud sichtbar (Blick auf y = 0,7 m, wie die Messung des Grafikdesigners):**

| Abstand | Bildpunkte je Meter | Sud sichtbar | Rahmen | Anteil Bild | vom Rand verdeckt |
|---|---|---|---|---|---|
| 2 m | 171 | 4628 px | 136 x 44 | 1,13 % | 51,5 % (9540 px ohne Verdeckung) |
| 4 m | 86 | 522 px | 68 x 11 | 0,13 % | 72,7 % (1910 px ohne Verdeckung) |

Das weicht von der Annahme im Auftrag ab (etwa 80 x 40 px, ein Viertel verdeckt): Bei 2 m ist die Fläche breiter (136 px), aber knapp zur Hälfte verdeckt; bei 4 m bleibt ein Streifen von 11 Bildpunkten Höhe.

**Teilchengrößen in Bildpunkten (Hoch/niedrig über alle 20 Bilder):**

| Teilchen | 2 m simmern | 2 m kochen | 4 m simmern | 4 m kochen |
|---|---|---|---|---|
| Blase (Durchmesser) | 3 bis 12 | 6 bis 19 | 3 bis 6 | 3 bis 10 |
| Tropfen beim Platzen | 2 | 2 bis 3 | 2 | 2 |
| Dampfzelle (Kante) | 3 | 3 | 2 | 2 |
| Flammen-Texel (Kante) | 2 bis 3 | 3 bis 5 | 2 | 2 bis 3 |
| Flammenzunge (Höhe) | 30 bis 45 | 45 bis 75 | 30 | 30 bis 45 |
| Glut | 4 bis 5 | 4 bis 5 | 2 bis 3 | 2 bis 3 |
| Funke | 4 bis 5 | 4 bis 6 | 2 bis 3 | 2 bis 3 |

Alle Teilchen sind mindestens 2 Bildpunkte groß (Regel: nie unter einem Pixel; hier auf 2 gerundet). Die kleinsten Blasen beim 4-m-Abstand haben 3 Bildpunkte.

**Menge (je Schleife):**

| | simmern | kochen |
|---|---|---|
| Blasen (gleichzeitig) | 2 bis 7 (7 Blasen, je 1 Lauf/s) | 6 bis 13 (14 Blasen, 7 davon 2 Läufe/s) |
| Platzer gleichzeitig | 0 bis 5 | 1 bis 8 (bis 40 Tropfen) |
| Dampfwolken | 5 | 10 |
| Flammenzungen | 5 | 8 |
| Glut | 9 | 14 |
| Funken (1 je 36 Ticks Lebensdauer) | 3 | 6 |
| Teilchen-Objekte (Blasen, Dampfwolken, Zungen, Glut, Funken) | 29 | 52 |
| dazu Dampfzellen / Tropfen gleichzeitig | 33 bis 101 / bis 25 | 69 bis 153 / bis 40 |

**Schleife:** 60 Ticks. Flammenbild alle 6 Ticks (10 je Sekunde), Funken leben 36 Ticks, Blasen leben 60 Ticks (simmern) bzw. 30 Ticks (kochen, die Hälfte der Blasen), davon die letzten 30 % das Platzen.

**Licht:**

| | simmern | kochen |
|---|---|---|
| Lichtradius (Parameter) | 2,6 m | 3,4 m |
| Reichweite auf dem Boden, wo es noch mindestens einen Körnungsschritt (255/31) hebt | 1,7 m | 2,2 m |
| Stärke der Lichtquelle | +-14,5 % | +-24,1 % |
| Lichtmitte wandert (Spanne x, y, z) | 3,0 / 3,0 / 4,0 cm | 5,1 / 5,1 / 6,7 cm |
| Leuchtdichte Steinring, gemessen im Bild (Schwankung) | +-4,1 % (76,6 mittel) | +-7,6 % (80,7 mittel) |
| Leuchtdichte Kesselbauch | +-4,2 % | +-7,7 % |
| Leuchtdichte Boden bis 2 m vom Feuer | +-2,1 % | +-5,0 % |

Die Lichtquelle schwankt wie bei der Fackel (Fackel Runde 2: etwa +-25 %), die Flächen im Bild schwanken weniger, weil Laterne und Grundhelligkeit fest bleiben. Die Zahlen sind (max - min)/(max + min) der mittleren Leuchtdichte (0,2126 R + 0,7152 G + 0,0722 B) über 20 Bilder, vor dem Zeichnen der Teilchen.

## Empfehlung

**Simmern.** Der Sud ist bei 4 m nur 11 Bildpunkte hoch und zu drei Vierteln vom Rand verdeckt; dort lesen sich einzelne Blasen von 3 bis 6 Punkten als Aufblitzen. Beim Kochen sind bis zu 13 Blasen und bis zu 40 Tropfen in dieser Fläche, das ist unruhig und verschluckt den Sud (siehe `streifen/kochen_4m.png`). Simmern kostet weniger (29 gegen 52 Teilchen-Objekte, weniger Tropfen und Dampfzellen) und passt zur Ruhe einer Fackelhalle, in der das Feuer der Hauptdarsteller bleibt. Kochen taugt als zweite Stufe für Ereignisse (zum Beispiel nach dem Öffnen der Kiste oder bei einem Boss-Raum).

## Grenzen und offene Punkte

- Der Sud hat bei 4 m nur 522 sichtbare Punkte; Muster darin sind nicht zu erkennen, nur Blitzen.
- Das Licht bestrahlt den Sud nicht (Faktor 0,2): Das Feuer liegt unter dem Kessel, auf dem Sud wirkte es falsch (zuerst gelb).
- Dampf ist die schwächste Stelle: grobe Zellen mit Punktmuster lesen sich bei 2 m als Schleier, bei 4 m eher als Streu. Eine Alternative (ruhigere, größere Rauchfahnen) wäre die nächste Runde.
- Die Flammenzungen sind Billboards (zur Kamera gedreht); in der Welt wirken sie von der Seite weniger raumhaft. Ein Spiel-Einbau braucht keine neue Eingabe aus `Core`: Die Zeit läuft über die Darstellungs-Uhr, nicht über Spielzeit.
- Näherung des Spiel-Shaders, kein Spielbild: Vor dem Einbau mit dem echten Licht nachmessen.

## Runde 2 (nur "kochen"; Urteil des Menschen: kräftig kochend gefällt, Stufe im Sud weg, Blasen wirkten wie Seifenblasen)

Skript: `kessel_effekt_r2.py` (lädt Runde 1, setzt `kessel_szene.FLAT_SOUP = True`). Neu erzeugt: `clips/r2_kochen_2m|4m|nah.(gif|mp4)`, `streifen/r2_kochen_*.png`, `r2_messwerte.json`. Zweimal gelaufen, `r2_messwerte.json` byteidentisch.

**Ursache der Stufe: das Modell.** Der Knoten `brew` in `kessel_haengend.glb` hat einen Außenring auf Höhe y=0,0 (Radius 0,445) und eine erhöhte Mitte auf y=0,035 (Radius 0,276) mit schräger Kante dazwischen. Textur und Effekt sind unschuldig. Die Probe ersetzt den Sud durch eine ebene Scheibe (alle Sudpixel auf Höhe 0,815 m, gemessen), das Modell bleibt unberührt. Hinweis an den Grafikdesigner: `brew` auf eine Höhe legen.

**Brodeln statt Blasen:** keine Kreise mehr. Der Sud ist ein Höhenfeld, pro Bildpunkt mit Parallaxe und Normale schattiert (Licht- und Schattenseite in harten Stufen von 0,12, kein Umriss, undurchsichtig, Sud-Farbe). 31 Lebensläufe je Sekunde (13 große: Radius 7,5 bis 11,8 cm, Höhe 4,0 bis 6,4 cm; 18 kleine: Radius 2,2 bis 3,3 cm). Jede wächst 70 % der Zeit mit Lappenumriss und Streckung, platzt dann mit Krater (bis -2,7 cm) und kurzem Ring, wirft 8 (groß) bzw. 3 (klein) Tropfen in Sud-Farbe. Wölbungen laufen ineinander (Höhen addieren sich), dazu flache Wellen (4 und 3 mm). Schleife 60 Ticks.

Messwerte (Spielentfernung): Tropfen 2 bis 3 px bei 2 m, 2 px bei 4 m, 2 bis 6 px aus 1 m; Dampfzelle 7 / 3 / 11 px; Sud sichtbar 5348 px (2 m) und 714 px (4 m), 47,8 % bzw. 66,2 % vom Rand verdeckt; Anteil Sudfläche mit Licht-/Schattenstufe 8 bis 19 %; Feuerlicht unverändert (kochen ±24 %).

Ehrliches Urteil aus den Streifen: aus 1 m liest es als zähes, quellendes Brodeln (Hügel mit heller und dunkler Seite, Krater, Tropfen), nicht mehr als Kreise; die Wirkung ist eher träge-dickflüssig als wild. Bei 2 m ist es nur noch Unruhe der Fläche plus Tropfen, bei 4 m tragen die Tropfen allein. Dampf ist sehr zurückhaltend und im Dunkeln kaum zu sehen.

## Runde 3 (nur Dampf; Urteil des Menschen zu Runde 2: "Passt, Dampf nachbessern")

Skript: `kessel_effekt_r3.py` (lädt Runde 2 und ersetzt nur `draw_steam`; Sud, Feuer, Licht, Tropfen unverändert). Neu: `clips/r3_{a,b}_{nah,2m,4m}.(gif|mp4)`, `streifen/r3_*.png`, `r3_messwerte.json`. Zweimal gelaufen, Messwerte byteidentisch.

Was am Dampf der Runde 2 störte: Rasterblöcke von 3 bis 11 px, dunkel (Stein 6 bis 8, dunkler als die Wand), deckend, direkt über dem Sud. Jetzt: durchscheinender Schleier, Mischung mit dem hellsten Stein (Stufe 14, mit Laternenabfall), unten bis 22 % vom Feuer warm angehaucht, drei Deckungsstufen (0,26 / 0,42 / 0,60) mit Punktmuster, Raster 2 x 2 px (Bild selbst 1 px mit 4 x 4-Körnung, vorher 3 bis 11 px). Über dem Kesselrand sichtbar, unmittelbar darüber auf 25 % abgeschwächt (Anstieg bis 0,22 m Höhe). Tiefentest wie die Kesselmitte, also hinter der vorderen Wand.

- **a, breiter Schleier:** 7 Säulen, 3 Schwaden je Säule, Radius 13 bis 37 cm, weitet sich und dünnt aus.
- **b, einzelne Fahnen:** 5 Säulen, Radius 6 bis 15 cm, schlängelnd.

Verdeckung des sichtbaren Suds durch Dampf (Anteil der Sudpixel mit Dampf, Bereich je Bild / Mittel; gewichtet mit Deckung in Klammern, Maximum):
| | nah (1 m) | 2 m | 4 m |
|---|---|---|---|
| a | 23,6 bis 26,8 % / 25,4 % (10,1 %) | 16,4 bis 22,8 % / 19,8 % (6,9 %) | 7,0 bis 21,1 % / 13,7 % (5,5 %) |
| b | 3,9 bis 8,1 % / 6,0 % (2,9 %) | 0,4 bis 3,8 % / 2,0 % (1,0 %) | 0,0 bis 0,1 % / 0,0 % (0,0 %) |

Ehrlich: b liest bei 2 m deutlich als aufsteigende Dampffahnen (hell, durchscheinend, fein gekörnt) und verdeckt den Sud kaum; bei 4 m fast verschwunden, wie verlangt. a liest als Dunstschleier, hängt aber im Nah-Clip wie eine leichte Trübung über der hinteren Sudhälfte (grauer Film), das ist die Schwäche. Empfehlung: b.
