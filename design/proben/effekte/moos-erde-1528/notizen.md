# Notizen zur Probe #1528

## Was anders ist als beim abgelehnten Moos (#1400)

Dort war Moos eine gemalte Kachel in Steinfarben und las sich als Ruß. Hier ist es eine Schicht in Weltkoordinaten
mit eigenem Grün, die aus Fugen, Kanten und Wandfuß wächst, eine beleuchtete Oberkante, eine dunkle Unterseite und
einen Schatten auf dem Stein hat und sich nicht je Kachel wiederholt.

## Aufbau

- Texel: 64 je Meter, die Weltposition wird darauf eingerastet (nichts schwimmt beim Gehen, das Raster liegt fest).
- Neigung aus `dFdx`/`dFdy` der Weltposition: Boden (Normale y > 0.7), Wand (|y| <= 0.7), Decken bleiben frei.
- Rauschen und Hash mit fester Saat in Weltkoordinaten; Ränder mit dem 4x4-Punktmuster auf dem Texelraster.
- Levelkarte als kleine Textur (je Zelle: Bodenhöhe, Wand, Säule auf der Zellecke): daraus Wandfuß, Ecken,
  Oberkanten.
- Fugen: aus der Helligkeit der Blocktextur selbst (Stelle deutlich dunkler als 3 Texel daneben), keine neue Textur.
- Zwei Stärken als Uniform (Moos, Erde) und die Moos-Fassung. Reihenfolge: erst Erde, dann Moos.
- Nur beim Zeichnen der Bausteine eingeschaltet; Stärke 0 gibt bytegleiche Bilder wie `main`.

## Farben (neue Palettenreihen, Vorschlag)

| Reihe | Werte (RGB, dunkel nach hell) |
| --- | --- |
| Moos (neu) | (30,34,18) (41,47,22) (55,62,28) (71,80,35) (90,99,43) (112,118,55) |
| Erde (Auszug der Reihe aus `tools/textures/erdraum.py`) | (34,26,25) (47,36,33) (60,48,40) (73,59,47) (87,72,56) (118,101,78) |

Die volle Erdreihe aus #1402 hat zwölf Stufen; sie steht noch nicht in `hauptpalette.json`. Das Moos-Grün ist oliv
und bleibt vom Stufengrün der gewöhnlichen Beute (84,140,72) getrennt.

## Messwerte

Aus `erzeugen.py` (Raum mit Seed, 854 x 480); Bildzeit und Bitgleichheit mit `--vorher`.

- Bedeckung (Anteil der Bildpunkte auf Bausteinen, die die Schicht ändert, im Ausschnitt der Blätter, Mittel über
  Wand, Boden, Säule, Treppe):

  | Schicht | schwach 0.30 | mittel 0.55 | stark 0.90 |
  | --- | --- | --- | --- |
  | Moos A, 2 m / 9 m | 4 % / 2 % | 14 % / 12 % | 40 % / 38 % |
  | Moos B, 2 m / 9 m | 2 % / 1 % | 10 % / 7 % | 36 % / 35 % |
  | Erde, 2 m / 9 m | 5 % / 2 % | 11 % / 9 % | 34 % / 35 % |

- Helligkeit (0-255, 2 m, stark): Stein 69, Moos A 42, Moos B 44, Erde 47. Mittelfarbe im Bild: Moos A (42,45,24),
  Erde (56,45,36).
- Ghul-Haut 117 gegen die Schicht um ihn 37; gewöhnliche Beute (grün) 89. Beide bleiben klar lesbar
  (`beute-und-ghul.png`).
- Texelgröße am Bildschirm (gerechnet, nicht gemessen): 2.7 Bildpunkte bei 2 m, 0.6 bei 9 m.
- Flimmern bei 9 m (Anteil Bildpunkte mit Helligkeitssprung > 20 je 1 cm Kameraschritt): ohne Schicht 0.05 %,
  Moos A stark 3.4 %, Moos B stark 2.1 %, Erde stark 1.3 %. Versucht: in der Ferne nur ein Ton ohne Lichtkanten und
  Schatten; brachte Moos A 3.2 %, Moos B 2.0 %, Erde 0.9 % und ist nicht übernommen (die Kanten selbst flimmern).
- Stärke 0 gegen `main`: 12 von 12 Bildern bytegleich (6 Szenen, je Spielbild und Fensterbild).

### Bildzeit

Median je Lauf in ms (`--bench`, Debug-Bau, 1280 x 720, 1000 Bilder), Mitte aus 3 Läufen und in Klammern die Spanne:

| Fall | room-combat | stairs-4m |
| --- | --- | --- |
| `main` | 17.9 (10.4-20.3) | 9.6 (6.1-14.0) |
| Probe, Stärke 0 | 14.4 (10.9-15.5) | 9.7 (6.1-10.7) |
| Moos A 0.9 | 18.7 (7.0-19.5) | 11.0 (6.0-11.1) |
| Moos B 0.9 | 12.5 (5.9-18.8) | 10.0 (7.6-10.3) |
| Erde 0.9 | 11.1 (8.1-16.4) | 11.0 (8.3-16.3) |
| beides 0.9 | 11.0 (7.0-17.3) | 10.9 (9.4-12.4) |

**Die Messung trägt keine Aussage über die Kosten:** Der Rechner war durch andere Sitzungen belegt, die Streuung
zwischen Läufen derselben Einstellung (bis 13 ms) ist größer als jeder Unterschied zwischen den Fällen. Vor dem Einbau
auf ruhigem Rechner nachmessen.

## Schwächen

- **Erde liest sich olivbraun** und steht auf 9 m farblich nah am Moos; allein bei mittlerer Stärke ist sie vor allem
  am Wandfuß zu sehen, an der Treppe fast nicht.
- **Beides zusammen:** Moos deckt die Erde am Wandfuß weitgehend zu.
- **Moos A stark** folgt den Fugen so dicht, dass das Mauerraster als Muster auffällt.
- **Moos B** ist bei schwach und mittel am Boden fast unsichtbar und an fernen Wänden gesprenkelt.
- Erdspritzer an der Wand wirken teils wie einzelne schwebende Klötzchen.
- Ränder mit Punktmuster wirken aus der Ferne stellenweise wie ein Gitter (vor allem bei der Erde).
- **Flimmern:** Die Schicht hat keine Mipmaps und springt beim Gehen in der Ferne deutlich mehr als der Stein
  (Messwert oben; im Clip `gang.gif` ansehen).
- Treppengeländer und Lampe bekommen Moos, weil die Treppe als ganzes Modell in der Schicht liegt.
- Ohne Schicht: Türblätter, Fallgitter, Teleporter, Truhen, Props, Trümmer, Decken.
- Säulen stehen in der Levelkarte auf Zellecken (in den gezeigten Räumen wahr, sonst nicht).
- Stärke gilt für das ganze Bild, noch nicht je Raum.
- Kein Gegenstück in `Core.Presentation`, keine Tests.

## Einbau-Hinweise (für das Einbau-Issue)

1. **Formel nach `Core.Presentation`** (wie Beleuchtung und Punktmuster): Rauschen, Punktzahl je Schicht, Levelkarte;
   mit Tests; der Shader führt dieselben Konstanten.
2. **Stärke je Raum** in die Levelkarte schreiben (Moos und Erde je Zelle) statt in zwei globale Uniforms. Dann ist ein
   Raum „stark überwuchert“, ohne beim Zeichnen umzuschalten, und Übergänge entstehen an den Zellgrenzen durch das
   Rauschen.
3. **Säulen** mit echter Lage in die Karte (oder als kurze Liste), nicht auf Ecken angenommen.
4. **Fugenmaske** einmal per Skript in den Alphakanal der Blockkacheln rechnen: spart die Texturzugriffe der
   Fugensuche im Shader, macht sie nachprüfbar und erlaubt mit verkleinerten Stufen (Mipmaps) ein ruhigeres Bild in
   der Ferne.
5. **Treppe:** Geländer und Lampe aus der Schicht nehmen (getrennt zeichnen).
6. **Art Bible:** zwei Palettenreihen und eine dritte Ausnahme zu A4 (Punktmuster an den Rändern dieser Schicht).
7. **Zusammen mit #1414** (Wasserläufe, Ruß, Feuchteflecken): dieselbe Technik trägt sie (Levelkarte, Texelraster,
   Hash, Punktmuster). Vorschlag für eine Reihenfolge in einer Funktion: Feuchte, Erde, Moos, Ruß. Feuchte Stellen in
   der Erde (Geheimraum) sind dann ein Abdunkeln der Erdschicht, keine eigene Textur.
