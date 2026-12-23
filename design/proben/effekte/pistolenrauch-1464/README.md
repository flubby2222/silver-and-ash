# Probe: Pistolenrauch (#1464)

## Kurzauftrag

1. Der Rauch der Steinschlosspistole nach dem Schuss, kürzer oder dünner.
2. Vor der Mündung, im Blick auf das Ziel: Tisch aus 2 m, Ghul aus 2 m und 6 m.
3. Schwarzpulver eines Jägers: grauer Dampf, vom Messing des Mündungsfeuers angeblitzt.
4. Nichts Verwittertes; Farben und Quadrate bleiben die angenommenen („Pulverdampf“, 18.11.2026).
5. Wucht beim Schuss, danach freie Sicht auf das, was man getroffen hat.
6. Mündungsfeuer, Licht, Klang und Treffer-Effekt bleiben, wie sie sind.

## Die Fassungen

| | Was passiert | Letzter Tick |
|---|---|---|
| heute | 10 Quadrate stehen an der Mündung und steigen langsam | 39 |
| A kurz | gleicher Stoß, ab Tick 10 geht je Tick ein Quadrat, der Rest rückt zusammen, schnellere Graustufen; Ort wie heute | 18 |
| B seitlich | gleicher Stoß, dann weht die Wolke nach rechts aus der Schusslinie, Quadrate kleiner und zusammengezogen | 29 |

Mündungsfeuer und die ersten vier Ticks Rauch sind in allen drei Fassungen gleich.

## Ergebnis

Ticks, in denen der Rauch mindestens 2 % der Trefferzone verdeckt (60 Ticks = 1 s), in Klammern die größte verdeckte
Fläche der Zone:

| Lage | heute | A kurz | B seitlich |
|---|---|---|---|
| Tisch 2 m | 38 (8 %) | 15 (8 %) | 15 (7 %) |
| Ghul 2 m (Kopf und Balken) | 36 (39 %) | 15 (17 %) | 1 (2 %) |
| Ghul 6 m (Kopf und Balken) | 25 (32 %) | 0 (2 %) | 0 (0 %) |

- **Fast alles ist Mündungsrauch.** Der Treffer-Effekt ändert nur am Tisch etwas, 3 bis 4 Ticks lang (Licht des
  Einschlags, Splitter); beim Ghul nichts (das Aufblitzen der Figur verdeckt nichts und zählt nicht).
- Die Wolke hängt an der Mündung: Ihr Platz im Bild ist in allen Entfernungen derselbe, etwas rechts über dem
  Fadenkreuz. Je kleiner das Ziel, desto mehr von seinem Kopf liegt darunter.
- Am Tisch ist der Prozentwert klein, weil die Zone die ganze Platte ist; die Wolke sitzt aber auf der Mitte des
  Bruchs.

**Empfehlung: B.** Es macht beim Gegner die Sicht fast sofort frei (1 statt 36 Ticks aus 2 m), und der Pulverdampf
bleibt trotzdem eine halbe Sekunde zu sehen, nur neben der Schusslinie. A ist ruhiger, deckt aber aus 2 m noch eine
Viertelsekunde den Kopf.

**Schwächen von B:** Die Wolke zieht immer nach rechts und kann dort für kurze Zeit über einem zweiten Gegner
liegen. Sie ist nach Tick 6 deutlich kleiner als heute (größte Fläche 30 %), der Schuss wirkt danach leiser. Am Ende
sind es wenige kleine Quadrate, die man als einzelne Punkte lesen kann. **Schwächen von A:** Die Wolke verschwindet
merklich schneller als die angenommene („Pulverdampf“ steht etwa 0,6 s, A 0,3 s) und wird nur ein Drittel so groß.

## Ansehen

- `bogen.png`: alle Lagen und Fassungen bei Tick 1, 4, 8, 12, 16, 22, 30, 40 (auf halbe Größe).
- `tisch-2m.mp4`, `ghul-2m.mp4`, `ghul-6m.mp4`: heute, A, B nebeneinander, Echtzeit, dreimal hintereinander.
- `...-halb.mp4`: dasselbe im halben Tempo. Die Zahl unten rechts ist der Tick seit dem Schuss.

## Messweise

Aufgenommen aus dem echten Spiel (`--clip pistol-shot --hidden`), ein Bild je Tick, 1280x720. Das Spiel ist
deterministisch: Jeder Lauf wird Pixel für Pixel mit demselben Lauf ohne Rauch und ohne Treffer-Effekt verglichen.
Ein geänderter Pixel (Summe der RGB-Unterschiede über 6) gilt als verdeckt.

- **Trefferzone:** das Rechteck, in dem man den Treffer liest. Tisch: die beschädigten Pixel (vor gegen nach dem
  Schuss). Ghul: oberes Drittel der Figur samt Lebensbalken.
- **Verdeckter Tick:** mindestens 2 % der Fläche sind geändert.
- **Rauch** = nur Mündungsrauch, **Treffer** = nur Treffer-Effekt am Ziel (Licht, Splitter), **gesamt** = beides.

Alle Zahlen: `messwerte.md` (Tabelle) und `kennzahlen.json` (Verlauf je Tick).

## Neu erzeugen

`dotnet build src/SilverAndAsh.Game` auf diesem Branch, dann mit einem Python mit numpy (etwa dem von Blender)
`python -I mach_filme.py`. Der Probecode (`src/SilverAndAsh.Game/Probe/SmokeProbe.cs` und die Haken dazu, samt dem
Tisch aus #1457) ist ein eigener Commit und nicht für `main`.

## Einbau

Die Dauer und die Größe des Rauchs stehen in `SilverAndAsh.Core/Presentation/MuzzleBlast.cs`; Büchse und
Donnerbüchse nutzen dieselbe Wolke. Der Einbau ist deshalb ein Auftrag für eine Code-Sitzung samt ihren Tests
(`MuzzleBlastTests`, `MuzzleSmokeTests`, `SmokeCheckTests` nachsehen) und der Entscheidung, ob die lange Wolke bei
den langen Waffen bleibt.

## Nicht geprüft

Dauerfeuer, Büchse und Donnerbüchse, helle Räume, Bewegung und Drehen während der Wolke, Blick nach oben oder unten,
geweihte Munition.
