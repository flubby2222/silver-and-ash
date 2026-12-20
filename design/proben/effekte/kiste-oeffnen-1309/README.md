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
