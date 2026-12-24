# Gittertür: Öffnungsbewegung (Issue #1539) – Einbau

Probe, nicht für `main`. Modell: Runde 1 aus `chore/props-paket3-1473` (Stand b9180ef6), unverändert. Der Knoten
`lock` wird für die Probe in vier Teile zerlegt (`teilen.py`, keine Ecke verschoben). Alle Maße im Modellraum
(x quer, +x Angelseite, y hoch, +z Schlossseite = Spielerseite). Tick 0 ist der Druck auf F, 60 Ticks je Sekunde.

**Empfehlung: Fassung A.** Grund: Sie passt zum Spielfluss (Weg nach 1,73 s frei, alles ruht nach 2,37 s), zieht
gleichmäßig wie im Hörurteil gewünscht und endet in einem Anschlag, den Bild und Klang zusammen setzen können.
B wirkt schwerer und gibt ein längeres Quietschen (2,2 s), hält den Spieler aber 3,2 s hin. Ist dem Menschen das
lange Quitschen wichtiger als das Tempo, ist B die Wahl.

## Zeitmarken (Tick / Sekunde)

Die Schwungdauern sind die der übrigen Türen: A wie die verschlossene Tür (1,3 s), B wie die Boss-Tür (2,2 s).
Davor liegen 0,7 s Schloss.

Schloss (in beiden Fassungen gleich):

| Ereignis | Tick | s |
|---|---|---|
| F gedrückt | 0 | 0,00 |
| Bügel springt auf, Schloss sackt 1,8 cm (6 bis 9) | 6 | 0,10 |
| Schloss löst sich und fällt | 10 | 0,17 |
| Riegel zieht zurück (13 cm, beschleunigt) | 14 | 0,23 |
| Riegel schlägt an | 26 | 0,43 |
| Flügel ruckt frei (0,6 Grad, bis 36) | 28 | 0,47 |
| Schloss schlägt auf dem Boden auf | 36 | 0,60 |
| Schloss liegt still | 42 | 0,70 |

Schwung (Quietschen):

| Ereignis | A: Tick / s | B: Tick / s |
|---|---|---|
| Beginn des Schwungs | 42 / 0,70 | 42 / 0,70 |
| Rost bricht (Ruck 1,4 Grad), hält kurz (46 bis 52) | – | 43 / 0,72 |
| volle Geschwindigkeit | 66 / 1,10 (80 Grad/s) | 88 / 1,47 (62 Grad/s) |
| Verlangsamen beginnt | – | 126 / 2,10 |
| **Ende des Schwungs** | **122 / 2,03** | **174 / 2,90** |
| **Anschlag** | 122 / 2,03 (mit 68 Grad/s), zweiter, leiser 134 / 2,23 | Setzen: Flügel sackt 164 bis 178, dumpfer Schlag 178 / 2,97 |
| alles ruht | 142 / 2,37 | 194 / 3,23 |
| Dauer des Quietschens | **80 Ticks = 1,33 s** | **132 Ticks = 2,20 s** |

Verlauf der Geschwindigkeit je Tick: `zeitverlauf.csv` (Winkel und Grad je Sekunde). Die Lautstärke des Quietschens
folgt dem Betrag. A: weiches Anziehen über 24 Ticks, dann gleichmäßig und leicht nachlassend (80 auf 68 Grad/s),
harter Halt, Rückprall -24 und +39 Grad/s (kurz, leise). B: ein Knack (bis 32 Grad/s), 6 Ticks fast Stille, 36 Ticks
Anziehen, 38 Ticks gleich, 48 Ticks Auslaufen ohne Schlag.

## Weg frei

Nicht sofort wie bei Holztüren: Man sähe den Spieler durch die Stäbe gehen. Vorschlag: **ab 64 Grad**, dann ist
zwischen Laibung und Flügelende 0,8 m (Körper 0,7 m und 10 cm). A: Tick 104 (1,73 s), B: Tick 130 (2,17 s). Danach
kommt der Flügel dem Spieler nie mehr entgegen: Er schwingt von ihm weg, der Rückprall in A (2,5 Grad) bleibt weit
rechts vom Durchgang. Wirkung im Kampf hat der Wert nur, wenn die Leitung ihn so einbaut.

## Richtung und Drehachse

- Der Flügel schwingt **von der Schlossseite weg** (nach -z), wie alle Türen vom Öffnenden weg. Öffnen darf man das
  Gitter deshalb nur von der Schlossseite.
- Drehachse senkrecht bei **x 0,846, z -0,065** (B sackt um denselben Punkt, Höhe y 0,42, um die Flügelnormale,
  0,45 Grad = Flügelende 1,3 cm tiefer). Öffnung 85 Grad.
- Der Drehpunkt des Knotens `leaf` (x 0,73) taugt nicht: 8 cm in den Spitzbogen. Die Angelrollen des Modells sitzen
  auf der Vorderseite und verlangen, so wie gebaut, den Schwung **zum** Spieler: Das Flügelende reicht dann 1,74 m vor
  das Gitter, durch den Spieler (Gegenprobe 3).

## Was der Grafikdesigner ändern soll

1. Knoten `lock` in `lockcase` (Kasten, Führungen), `bolt`, `bail`, `padlock` teilen.
2. Drehpunkt von `leaf` auf (0,846, 0, -0,065).
3. Angelrollen auf die Rückseite (z -0,05). Bis dahin wandert die Rolle beim Öffnen sichtbar rund 10 cm von der
   Laibung weg (schräge Ansicht).

## Was die Code-Sitzung braucht

- `GateOpening` (hier `src/SilverAndAsh.Core/Presentation/GateOpening.cs`): reine Funktionen über den Tick, ohne
  Zustand. Die Tür braucht den Tick seit dem Öffnen; `Door.OpenFraction` allein reicht nicht, weil Schloss und
  Schwung eigene Zeiten haben (Öffnungszeit A 142, B 194 Ticks – neuer Wert, Entscheidung der Leitung).
- Das gefallene Schloss bleibt liegen (Vorschlag). Alternative wie bei der Truhe: nach einigen Sekunden weg.
- Der offene Flügel ragt 0,7 m in die Zelle hinter der Tür (x ab 0,72 m neben der Mitte, bis 0,75 m weit). Kollision gibt es dort
  keine: Man läuft durch das Ende des Flügels, wenn man an der Angelseite hineingeht. Eine Truhe in der Mitte dahinter
  bleibt frei.
- `GateProbe`, die Szenen `gate-front` und `gate-back` und die Zeilen in `DoorView`/`PhotoRunner` sind Probecode.

## Messung

`messung.txt`, gerechnet von `tests/SilverAndAsh.Core.Tests/Presentation/GateOpeningProbeTests.cs` mit genau den
Matrizen, mit denen die Filme gezeichnet sind (vorher `teilen.py` nach `tmp/gitter/teile`). Geprüft je Tick: Punkte
über jede Dreiecksfläche gegen Laibung und Spitzbogen, Boden, Abstand zur Spielerseite, Schloss gegen Kasten,
Dreieckspaare Teil gegen Rahmen, lichte Breite. Drei Gegenproben (falsche Achse, falscher Drehpunkt, falsche
Richtung) schlagen an. Ecken allein hatten den Spitzbogen übersehen (2,3 cm), erst die Punkte über die Fläche zeigten
ihn.

## Grenzen der Probe

- Die neuen Dreieckspaare gegen den Rahmen (31 in A, 34 in B) sind streifende Flächen am Bogen; kein Punkt liegt
  tiefer im Stein als in Ruhe (feinste Abtastung: bis 0,2 cm).
- In der Probe steht der Rahmen der verschlossenen Holztür (`door_frame_locked_a`), das Gitter ersetzt deren Flügel.
- Keine Geräusche, keine Staub- oder Rostteilchen. Ein kleiner Rostfall an den Angeln beim Anziehen und am Anschlag
  gäbe mehr Gewicht (Effektdesigner).
- Von vorn steht der offene Flügel rechts an der Laibung und bleibt sichtbar; den ganzen Weg zeigt die schräge Ansicht
  von hinten (das gefallene Schloss liegt dort auf der verdeckten Seite).

## Dateien

`spielersicht-echtzeit.mp4`, `spielersicht-4x-langsam.mp4`, `schraeg-echtzeit.mp4`, `schraeg-4x-langsam.mp4` (A links,
B rechts, Tick im Bild), `blatt-a-*.png`, `blatt-b-*.png` (alle 12 Ticks ab Tick 0), `blatt-schloss.png` (Ticks 0, 6,
9, 14, 20, 26, 32, 36, 42), `filme.sh`, `teilen.py`, `messung.txt`, `zeitverlauf.csv`.
