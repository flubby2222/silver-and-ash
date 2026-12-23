# Stachelgruben, Runde 2 (#1467): tiefer, Stacheln auch unter den Brücken

Nur Probestück: nichts eingebaut, kein PR. Alle Bilder sind in Blender nachgestellt (Licht je Fläche, Laterne, Nebel, 15 Bit
und Punktmuster wie im Spiel), **keine Spielbilder**.

Urteil zu Runde 1: „Die Pits sehen gut aus, sind mir aber nicht tief genug. man soll mit nem Jump-dash raus kommen. Nicht mit
nur einem jump. Unter den Brücken darf es nicht sicher sein.“ Der Look bleibt (Texturen, Spieße, Pfähle, Brücken); geändert sind
nur Tiefe, Grubenwände und der Bereich unter den Brücken.

**Empfehlung: 2,25 m** (der Startwert hält der Rechnung stand), Eisenspieße und Steinbrücke wie in Runde 1.

## Rechnung mit der echten Physik

Wegwerf-Test im Worktree (nicht für main): ein `Player` aus `SilverAndAsh.Core`, `Balance.Default`, Tick für Tick bei
60 Ticks/s. Sprung 1,3 m in 0,8 s, Dash 4 m in 0,15 s, Gehen 6 m/s, Stufe 0,4 m, Ausdauer 5 Segmente, Grube 4 x 4 m und
8 x 4 m, Raumhöhe 3,5 m. Startpunkte im Raster über die ganze Grube (auch Ecken, Wand, Mitte).

| Tiefe | nur Sprung | Sprung + Dash, ungünstigste Stelle: Zeitfenster für den Dash |
|---|---|---|
| bis 1,65 m | kommt raus | 833 ms |
| 1,70 m | gerade nicht (Füße exakt -0,40 m, Messerschneide) | 783 ms |
| 1,75 bis 4,0 m | nein | 783 ms |
| **2,25 m** | **nein, Füße höchstens -0,95 m (nötig: -0,40 m), 0,55 m zu kurz** | **783 ms (Dash 1 bis 47 Ticks nach dem Absprung)** |
| 4,5 / 5,0 / 5,5 m | nein | 733 / 550 / 316 ms |
| ab 5,75 m | nein | kommt nicht mehr raus |

- **Bereich, der beides erfüllt: 1,75 bis etwa 5,5 m.** Die Tiefe ist also eine Frage des Bildes, nicht der Physik. 2,25 m: der
  Kopf steht 0,45 m unter dem Rand (Augen 0,65 m), man sieht, dass man in einem Loch steht, und der Sprung fehlt deutlich.
- **Nur Sprung** wurde auch mit Anlauf, 24 Richtungen, wiederholten Sprüngen und Sprung vor der Landung probiert: kein Weg.
- **Blickwinkel beim Dash** (W gehalten, `Player.AirDashDirection`): geradeaus (0 Grad) nie; 10 Grad nur Tick 16 bis 32;
  20 Grad Tick 5 bis 43; 30 bis 80 Grad Tick 1 bis 47. **Ohne W** (Dash flach) kommt man nicht hinaus, auch nicht an der Wand.
  Das gehört in ein Tutorial oder einen Hinweis im Spiel.
- **Raumhöhe 3,5 m stört nicht:** nur beim Blick fast senkrecht (89 Grad) verliert das Fenster einige Ticks am Anfang.
- **Ausdauer:** Sprung + Dash kosten 2 von 5 Segmenten (40 %). Mit leerem Balken ist die früheste Rettung nach **1,23 s** Stehen
  in der Grube. Mit genau 1 Segment kommt man nicht hinaus (der Sprung verbraucht es). Fehlversuche kosten ebenfalls. Der
  Schadenstakt muss diese 1,23 s überlebbar lassen.

`schnitt.png` zeigt die gerechnete Bahn (Mitte, Blick 35 Grad, Dash nach 0,40 s): oben am Rand nach 0,97 s gelandet.
`vergleich.png` zeigt alt und neu mit Spieler (1,8 m) und bester Sprunghöhe.

## Maße

| Was | Maß |
|---|---|
| Grubentiefe | 2,25 m (heute `LevelParser.PitFloorHeight` = -1) |
| Randstein, Ecke | wie Runde 1, Mauer nach unten in Stufen dunkler |
| Spieße / Pfähle | wie Runde 1, Spitzen 0,95 m über der Sohle, also 1,30 m unter dem Rand |
| Brücken | wie Runde 1, um 1,25 m gehoben; tiefster Punkt (Kragsteine) 1,25 m über der Sohle |
| Luft Spitze bis Brücke | mindestens **0,37 m** (Pfähle), 0,47 m (Spieße unter Stein), 0,50 m (Spieße unter Holz) |

**Passt ein Spieler (1,8 m) unter die Brücke?** Unter der Mitte ja, an den Enden nicht:

| Unterseite über der Sohle | Mitte | 1 m von der Mitte | am Auflager |
|---|---:|---:|---:|
| Stein (Median) | 1,93 m | 1,79 m | 1,57 m |
| Holz (Median; Balken tiefer) | 2,19 m (min. 1,81) | 2,18 m (min. 1,76) | 2,18 m (min. 1,54) |

Ein Spieler als Scheibe (Radius 0,35 m) passt an 35 % der Standorte unter die Steinbrücke, an 73 % unter die Holzbrücke.

## Grubenwände

Sieben Mauern, alle 2 m periodisch (Steine laufen über die Zellgrenze), 64 Pixel je Meter, nichts gestreckt:
`grube_rand_a` (abgeschlagene Ecke und Riss), `_b` (Nische mit Schädel), `_c` (Abfluss mit Nässestreifen), `_d` und `_e`
(schlicht), `grube_wand_d/e` (unter den Brücken, ohne Randstein). `raum.png` zeigt die 12-m-Wand: keine sichtbare Wiederholung.

Für den Einbau: Fassung je Zelle aus einem Hash, Gewichte d und e je 30 %, a und c je 15 %, b 10 %, nie zweimal dieselbe
nebeneinander. `grube_wand_d/e` haben dasselbe Mauerwerk wie `grube_rand_d/e` und zählen dabei als dieselbe Fassung.

## Dreiecke und Texturen

| Teil | Dreiecke | Textur |
|---|---:|---|
| `grube_rand_a, c, d` / `_e` | 136 | 176 x 168 / 168 x 176 |
| `grube_rand_b` | 274 | 224 x 152 |
| `grube_wand_d, e` | 72 | 136 x 168 |
| `grube_ecke` | 52 | 72 x 176 |
| `grube_boden_eisen` | 422 | 168 x 152 |
| `grube_boden_pfaehle` / `_ohne` | 916 / 324 | 144 x 352 / 152 x 280 |
| `bruecke_stein_4` | 628 | 424 x 144 |
| `bruecke_holz_4` | 924 | 496 x 176 |

Farben wie in Runde 1: Stein nur Hauptpalette; Holz, Eisen und Klingen aus den in #1401 angenommenen Reihen plus zwei
Schnittholz-Töne. **Vor einem Einbau in die Palette aufnehmen** (`textur_pruefen.py` meldet sie als fremd).

## Prüfungen

- `check_closed.py`: alle 13 Modelle geschlossen, 0 offene Kanten.
- `anschluss_pruefen.py --gegenprobe`, Szene `halle`: in Ordnung, 0 Flimmerflächen, nichts hängt in der Luft, größte
  Durchdringung 0,062 m (erlaubt 0,070); alle drei Gegenproben erkannt.
- Flimmerprüfung je Modell (jeder Körper gegen jeden): 0.
- `texeldichte.py`: Median 64 px/m bei allen.
- Zweiter Bau: alle 26 Dateien byte-gleich.

Bauen: `blender -b --python design/proben/grafik/stachelgruben-1467/runde2/modelle_bauen.py`, Bilder mit `bilder.py -- <Ordner>`.
`grube_tief.py` baut auf `../grube_bausteine.py` auf; die Tiefe steht in `GRUBE_TIEF` (Vorgabe 2,25).

## Schwächen und Hinweise für den Einbau

1. **Core kennt keine Brücke.** Eine Zelle hat genau eine Bodenhöhe (`Cell.FloorHeight`); oben gehen und darunter stehen
   geht heute nicht. Zwei Wege: (a) die Brückenzelle ist in Core normaler Boden, dann kommt niemand darunter und die Stacheln
   dort sind nur Bild (billig, die Brücke wirkt aus der Grube wie eine unsichtbare Wand); (b) ein echtes Deck als Körper mit
   Luft darunter. `BoxBody` sperrt nur seitlich (soweit gelesen), ein Kopfstoß von unten fehlt also.
2. **Kopf an den Brückenenden:** Bei Weg (b) ragt die Kamera an den Auflagern in den Stein oder die Strebe (Unterseite bis
   1,52 m). Unter der Brücke wäre auch der Sprung gedeckelt: man muss erst höchstens 1 m zur Seite treten, dann Sprung + Dash.
3. **9 m bleibt schwach:** Von dort liest man eine dunkle Kante, die Spitzen kaum. Das war schon in Runde 1 so und wird durch die
   Tiefe schlechter.
4. Die abgeschlagene Ecke (Fassung a) liest sich aus der Nähe eher wie ein aufgemalter Zacken als wie fehlender Stein.
5. Keine Innenecke (L-förmige Gruben), nur eine Brückengröße (4 m).
6. Im Spiel ungeprüft: Schadenstakt, Gegner an der Kante, Licht, Bildrate (die Halle der Bilder hat rund 10 200 Dreiecke).

**Besser als in Runde 1:** Tiefe und Ausdauer mit der echten Physik gerechnet statt geschätzt, Mauern über die Zellgrenze
gemauert statt gekachelt. **Als Nächstes:** die Grube aus 9 m lesbar machen (hellere Kante zur Grube hin oder ein Schimmer
auf den Spitzen).
