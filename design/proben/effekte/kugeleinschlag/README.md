# Effekt-Probestück: Kugeleinschlag an der Wand (Issue #852)

Drittes Probestück des Effektdesigners (Rolle: #352). Eine Pistolenkugel schlägt an der Stirnwand eines Gangs ein: Funken, Steinsplitter, kurzer Staub, in drei Varianten. Die Szene ist bei allen dreien gleich und wird nicht beurteilt; es ändert sich nur der Effekt. Der Einschlag soll zum gewählten Pulverdampf (Mündungsfeuer #361, Variante C) passen, ohne ihn zu kopieren: gleiche Bausteine (flacher Blitz, Staub aus groben grauen Quadraten, wenige Funken), aber an der Wand, kleiner und mit Splittern.

Status: **angenommen.** Urteil des Menschen am 2026-11-30 (Rückfragefenster, Auswahl wörtlich): **„C Funkenschlag (Empfohlen)“**, ohne Anmerkung, ohne Nacharbeit. Damit drei Treffer in Folge für Effekte (#353, #361, #852). Einbau-Issue: #858. Nichts im Spiel, nichts unter `assets/` (das kommt mit #858).

## Dateien

| Datei | Inhalt |
|---|---|
| `kugeleinschlag-blatt.png` | alle drei Streifen untereinander, beschriftet A/B/C |
| `kugeleinschlag-A-streifen.png`, `-B-`, `-C-` | je 10 Einzelbilder (0, 16, 33, 50, 83, 133, 200, 300, 450, 666 ms nach dem Treffer), Ausschnitt 250 × 270 um den Einschlag; darunter ein Balken für die Helligkeit des Aufleuchtens |
| `kugeleinschlag-A.gif`, `-B-`, `-C-` | volles Bild 854 × 480, 30 Bilder je Sekunde: erst 0,3 s Wand ohne Effekt, dann der Einschlag (0,9 s), dann 0,6 s Pause auf dem Endbild, endlos |
| `kugeleinschlag.py` | erzeugt alles oben |

## Die drei Varianten

| | A – Pulverschlag | B – Splitterregen | C – Funkenschlag |
|---|---|---|---|
| Blitz | flache Raute aus 2 Polygonen, 3 Bilder | kleine Raute, 2 Bilder | breite flache Raute (liegt quer), 2 Bilder |
| Staub | 9 Quadrate, wachsen von 18 cm auf 40 cm, treiben von der Wand weg und steigen (bis 0,67 s) | 3 Quadrate, klein (10 auf 20 cm), 0,4 s | 4 Quadrate, 8 auf 16 cm, 0,37 s |
| Splitter | 5, 5 cm, fliegen kurz | 11, 5 bis 7 cm, fliegen weit, fallen, prallen am Boden und liegen noch 0,1 s | 2, 5 cm |
| Funken | 3, kurz (0,23 s) | 3, kurz (0,2 s) | 9, 4 bis 5 cm, als flacher Fächer seitlich an der Wand entlang (Querschläger), bis 0,5 s |
| Einschussloch | keines | bleibt (3 dunkle Quadrate) | bleibt |
| Aufleuchten der Wand | +50 %, 4 Bilder, Radius 1,3 m | +40 %, 2 Bilder, Radius 1,1 m | +75 %, 4 Bilder, Radius 1,5 m |
| Charakter | Staubwolke trägt den Eindruck | Gestein bricht weg | Metall auf Stein, Funken tragen |

## Messwerte (4 m Abstand, 85,7 Bildpunkte je Meter)

Teilchenzahl zählt Staub, Splitter und Funken; Blitz und Loch zählen nicht mit.

| | A | B | C |
|---|---|---|---|
| Teilchen | 17 (9 Staub, 5 Splitter, 3 Funken) | 17 (3 Staub, 11 Splitter, 3 Funken) | 15 (4 Staub, 2 Splitter, 9 Funken) |
| Dauer des Effekts (Teilchen und Blitz, ohne Loch) | 41 Ticks = 0,68 s | 52 Ticks = 0,87 s | 29 Ticks = 0,48 s |
| Dauer des Aufleuchtens | 4 Ticks | 2 Ticks | 4 Ticks |
| Kleinste Teilchen (Bildpunkte, Kante) | Funken 3,4; Splitter 4,7 | Funken 3,4; Splitter 4,4 bis 5,5 | Funken 3,4 bis 4,3; Splitter 4,7 |
| Größte Staubquadrate (Anfangskante, Bildpunkte) | 15,4 (wächst auf etwa 34) | 8,6 (auf etwa 17) | 6,9 (auf etwa 14) |
| Größte Fläche der Teilchen in einem Bild (ohne Aufleuchten, Bildpunkte) | 2505 (Tick 29) | 841 (Tick 24) | 492 (Tick 15) |
| Benutzte Palettenfarben | Messing/Gold 5, 6, 7; Stein 7, 9 bis 14 (10 Farben) | Messing/Gold 5, 6, 7; Stein 1, 2, 8, 9, 11 bis 14 (11 Farben) | Messing/Gold 3, 5, 6, 7; Stein 1, 2, 8, 11, 13, 14 (10 Farben) |
| Bilder im GIF | 29 (davon 1 ohne Effekt, 1 Pause) | 29 | 29 |

Alle Teilchen sind mindestens 3 Bildpunkte groß (Regel „wenige, grobe Teilchen“). Kein Rot, kein Bloom, keine Kantenglättung.

## Szene und Stil

- Gang mit Seitenwänden bei ±1,6 m, Stirnwand 4 m vor der Kamera, Boden, Decke 3,5 m; Texturen `assets/textures/catacomb_*.png`, Kamera 1,6 m hoch, 70° senkrecht, geradeaus, 854 × 480, Laterne und Nebel wie `level.fs`. Einschlag bei x = 0,35 m, y = 1,45 m.
- Das Bild wird nach dem Zeichnen mit dem 4 × 4-Punktmuster auf 15 Bit gerastert (ADR 0010); die Teilchen werden mitgekörnt.
- Aufleuchten: warmer Lichtzuschlag (Messing 5) auf der Wand mit weichem Abfall, danach mitgekörnt. Bewusst ohne harte Stufenringe (Regel 10: Stufenkreise wirken künstlich).
- Teilchen fliegen als Weltpunkte mit Schwerkraft (6,5 m/s², etwas weniger als real, damit die Bahn in 0,8 s lesbar bleibt), prallen am Boden und an den Seitenwänden und sind gegen die Szene tiefengetestet.

## Erzeugen

Werkzeug ist das Python, das Blender mitbringt, mit NumPy. Szene, PNG, GIF und Schrift kommen aus `../fackel/fackel.py` und `../muendungsfeuer/muendungsfeuer.py` (als Module geladen). Aufruf aus dem Repository-Wurzelverzeichnis:

```
"<Blender-Ordner>\5.3\python\bin\python.exe" design/proben/effekte/kugeleinschlag/kugeleinschlag.py
```

Laufzeit unter einer Minute. Fester Seed (8521 bis 8523); ein zweiter Lauf lieferte byte-gleiche Dateien (`git status` blieb leer).

## Grenzen

- Der Einschlag ist ein Weltpunkt an einer ebenen Wand; schräge Treffer, Ecken und Boden sind nicht gezeigt.
- Das Aufleuchten ist ein Punktlicht-Zuschlag auf die Szene; im Spiel müsste die Laterne oder ein kurzes Zusatzlicht das leisten.
- Der Blitz ist eine flache Raute zur Kamera gedreht; bei sehr schrägem Blick stünde sie schief.
- Das Einschussloch (B, C) ist ein Zusatz zum Effekt; im Spiel wäre es eine Dauer-Marke mit eigener Lebenszeit und Obergrenze.
- Staub A endet in Stein 7 (dunkel) und steht im letzten Bild des Streifens (666 ms) noch als graues Quadrat vor der Wand; die Wirkung als Fleck ist nur in Bewegung zu beurteilen.
- GIFs mit höchstens 255 Farben je Bild; Streifen und Blatt sind das genaue Bild.
