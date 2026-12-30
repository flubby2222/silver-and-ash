# Probe #438: das Stück steigt aus Sirius' Relief

**Idee:** Der Brunnen gibt das Stück zurück, er führt es nicht vor. Alles passiert im Wasser: Bei einer Niete sinkt der
Glanz der Münzen und geht aus. Bei einem Treffer bleibt er stehen, die vier Speier reißen ab, im Becken wird es hell,
und das Stück steht nass aufrecht aus dem Wasser, treibt über den Rand und legt sich dabei hin. Danach läuft der Brunnen leer. Gegenüber der Truhe: keine
Schläge, keine Strahlen, keine Drehung beim Aufsteigen, ein Klang statt fünf.

## Zeitverlauf (Ticks ab dem Wurf, 60 je Sekunde)

| Tick | Niete | Treffer |
|---|---|---|
| 0-22 | drei Münzen in flachem Bogen (Scheitel 0,4 m), je 2 Ticks versetzt | gleich |
| 22 | Aufschlag: Spritzer, ein Ring nach außen, Glanz auf dem Wasser; **Münzklang** | gleich |
| 34 | zweiter, schwächerer Ring nach außen | - |
| 22-62 | der Glanz schrumpft, flackert und geht aus | Glanz bleibt |
| 40-62 | - | die vier Strahlen reißen ab und fallen (freier Fall, Gegenpaare 3 Ticks versetzt); Wasserklang blendet aus, Wellenbild steht |
| 40-54 | - | der Schleier der Quelle läuft nach unten zusammen |
| 52 | - | Licht im Becken (Raster), **Glücksklang**, erster Ring nach innen |
| 52 + 14 n | - | je Beutestufe ein Ring nach innen in ihrer Farbe (Common 1, Vampiric 5) |
| 80 | fertig (1,35 s), Brunnen bereit | - |
| S = 70 / 126 | | Common / Vampiric: das Stück bricht durch die Fläche |
| S bis S+34 | | Aufstieg aufrecht wie etwas Schwimmendes (kleines Überschwingen), sechs sperrige Stücke kleiner, Wasser spritzt und tropft |
| S+30 bis S+66 | | Treiben nach außen über den Rand; ab S+41 legt es sich in die Lage liegender Beute, die Eigendrehung läuft weich an |
| S+66 | | liegt in der Luft, **F nimmt es** (Common 136 Ticks = 2,3 s, Vampiric 192 = 3,2 s) |
| S+46 bis S+106 | | das Becken läuft leer, Münzhaufen sinken mit; Schale oben leer ab Tick 86 |

Der Werfer bestimmt den Ort: Die Münzen fallen und das Stück kommt auf der Diagonale nahe 34 Grad neben seiner
Blickrichtung herauf - nie vor einem der vier Speier und nicht hinter der Mittelsäule. Ruheplatz 0,82 bis 1,15 m vor der
Mitte (je nach Größe des Stücks), 0,96 m hoch.

**Warum aufrecht:** Zwischen Säule und Beckenwand sind 0,4 m, die obere Schale ragt bis 0,42 m. Quer liegend schnitten
14 von 17 Stücken Schale, Speier oder Wand (erste Fassung, gemessen). Deshalb sucht `ShapeOf` je Stück die kleinste
Kippung, mit der sein Grundriss durch die Lücke passt.

**Sechs Stücke passen in keiner Lage** und kommen kleiner heraus; beim Treiben nach außen wachsen sie auf volle Größe:
Peitsche 0,33, Armbrust 0,46, Messer und Stiefel 0,55, Keule 0,81, Parierschild 0,89 (Hunting Axe und alle übrigen 1,0).
Das ist der sichtbarste Kompromiss dieser Probe.

## Was der Einbau braucht (Code-Sitzung)

- **Entscheidung im Tick des Wurfs:** Treffer, Stufe und Stück stehen sofort fest (Ereignis mit Tick und Werfer-Richtung);
  die Darstellung liest nur die Ticks seit dem Wurf.
- **`Core/Presentation/WellRise.cs`** aus `spiel/WellRise.cs` übernehmen (reine Zahlen), Tests gegen jede Phase.
- **Nehmbar erst ab `SettleTick(tier)`**; vorher kein Hinweis. Trocken (Modell `verbraucht`) erst ab `DryTick(tier)`, nicht
  schon beim Verbrauchen; nach der dritten Niete läuft er ebenso leer (Zeiten ab Tick 62, nicht gefilmt).
- **Münzklang 22 Ticks nach dem Wurf** (heute sofort beim Ereignis). **Wasserschleife aus** ab Tick 40 eines Treffers
  (heute erst mit `IsSpent`). Glücksklang bei Tick 52.
- **Strahlen:** `falls` wird hier zur Laufzeit in zusammenhängende Stücke geteilt und mit `DrawBent` gezeichnet (dafür ein
  `uvOffset` an `DrawBent`). Sauberer wäre, wenn der Grafikdesigner `falls` in Strahlen, Schleier und Münzen teilt.
- **Zeichnen:** `spiel/WellRiseView.cs`; das Stück wird mit seinem Beute-Modell und freier Matrix gezeichnet (`WellRise.PiecePlace`),
  Blinken und Funken wie bei liegender Beute. Sauberer wäre ein `PickupView`-Aufruf, der eine Matrix nimmt.
- **Offen:** Silhouette beim ersten Fund (#1312) ist nicht bedacht; die Truhenklänge aus dem Entwurf sind bewusst nicht
  benutzt.

## Geprüft

`pruefen.cs` (nach `spiel/einsetzen.py`, aus dem Wurzelordner): jedes Stück der Beute, jeder Tick vom Auftauchen bis zur
Ruhe auf allen vier Diagonalen, in Ruhe eine ganze Drehung mit Schweben, gegen die Dreiecke von Becken und Säule. `--kaputt` ist die Gegenprobe.
Ergebnis (31.12.): **0 von 7480** Haltungen schneiden den Stein; die Gegenprobe (Stück 0,2 m näher an der Säule) meldet
2032.

## Film

`spiel/einsetzen.py`, Debug-Build, je Szene `--clip well-miss|well-common|well-vampiric --out <leer> --hidden`, dann
`film.py --bilder <ordner> --aus <film.mp4>`; danach `spiel/einsetzen.py --zurueck`.
