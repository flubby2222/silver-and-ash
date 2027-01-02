# Props-Paket 2 und Kohlebecken gekürzt (#1479, #1542)

Probestücke außerhalb des Spiels. **Alle Bilder sind ein Nachbau in Blender** (854 × 480, 70° senkrecht, Augen 1,6 m,
Nebel und Punktmuster wie im Spiel), kein Spielbild. Eingebaut ist nichts; der Einbau kommt nach dem Urteil des Menschen.

## Erzeugen

    python tools/blender-start.py --temp tmp/t design/proben/grafik/props-paket2-kuerzen-1479/kuerzen.py

Schreibt nach `modell/`. `vorlage/` enthält die unveränderten Erzeuger der abgenommenen Fassungen (Paket 2 von
`chore/props-paket2-1465` @ 59d0be7f, Kohlebecken von `chore/kohlebecken-effekt-1524` @ c4351a44), `werkzeug/` die
Bausteine aus `chore/props-kuerzen-1544`, die auf `main` noch fehlen. Der Vergleich steht in `bilder.py` (Aufruf im Kopf).

## Dreiecke

| Stück | abgenommen | gekürzt | Richtwert |
|---|---:|---:|---:|
| Sarkophag, offen | 510 | 398 | 400 |
| Altar | 484 | 400 | 400 |
| Trauernde | 414 | 398 | 400 |
| Schädelgruppe | 508 | 396 | 400 |
| Knochenhaufen | 882 | 400 | 400 |
| Kohlebecken | 498 | 398 | 400 |
| zusammen | 3296 | 2390 | 2400 |

Unverändert bleiben Sarkophag zu (184), Sargstapel (400) und der zerbrochene Sarg (422, Richtwert 600).

## Wo gespart ist

- **Sarkophag:** Kasten, Gesims und Grund sind ein Körper (44 statt 108), die Innenkante des Gesimses ist gemalt. Die
  Knochen im Inneren sind schlanker gebaut, zwei kleine Brocken dreieckig.
- **Altar:** Schaft und Spitze der Fialen sind ein Körper, die Leuchter zwei Kegel mit dreikantigem Schaft, beide
  Buchseiten ein Körper.
- **Trauernde:** die Ärmelzipfel sind Keile, die linke Hand hat einen Ring weniger.
- **Schädelgruppe:** vier statt fünf Ringe je Schädel, die Augenhöhlen sind weiter vertieft.
- **Knochenhaufen:** Schädel mit 28 statt 54 Dreiecken. Sechs frei liegende Knochen behalten ihre Form, die übrigen sind
  gerade Stäbe mit gemaltem Schaft. Vier fehlen; es sind die, die man aus zwölf Richtungen am wenigsten sah.
- **Kohlebecken:** dreikantige Beine, Füße als Pyramiden, Ring als Band, Glutbett als flacher Kegel. Alle 13 Brocken
  sind unverändert.

## Abweichungen vom abgenommenen Stand

- **Knochenhaufen:** Am ehesten zu sehen. Die meisten Knochen im Haufen haben keine dicken Enden mehr, sie sehen aus der
  Nähe wie gerade Stäbe aus. Die Schädel sind oben spitzer. Umriss und Zahl der Schädel sind gleich.
- **Schädelgruppe:** Die Schädeldecken sind aus der Nähe kantiger.
- **Kohlebecken:** Die Füße laufen schräg zu, vorher waren es Klötze. Der Ring zwischen den Beinen ist ein aufrechtes Band
  und hat eine Roststelle mehr. Zwischen den Brocken sieht man etwas mehr Glut.
- **Altar:** Unter den Fialenspitzen ist der Schatten gemalt, der kleine Überstand fehlt.
- **Sarkophag und Trauernde:** Aus 2 m ist kaum ein Unterschied zu sehen; die Ärmelzipfel laufen spitzer zu.
- Aus 9 m ist kaum ein Unterschied zu sehen; am Kohlebecken wirken die Beine etwas schmaler, im Haufen liegen die
  hellen Stellen anders.

## Geprüft

- Zweimal gebaut, alle 31 Dateien gleich. `check_closed.py`: 0 offene Kanten an allen sechs Modellen.
- `textur_pruefen.py` mit `vorlage/palette.json`, höchstens 32 Farben: fünfmal OK. Das Kohlebecken hat dieselben sieben
  Glutfarben wie die abgenommene Fassung, sie stehen nicht in der Palette und laufen über `--extra`.
- `ebenen_pruefen.py`: kein Flimmern. Die abgenommenen Fassungen flimmerten noch am Altar (5919 mm²) und am Sarkophag
  (636 mm²); dafür stehen Giebel und Querbalken jetzt 3 mm versetzt.
- `vorlage/kohlebecken/pruefen.py`: alle 13 Brocken liegen auf, die Gegenprobe schlägt an.
- `truemmer_pruefen.py` gegen die abgenommene Fassung: an Haufen, Schädelgruppe und Sarkophag schwebt nichts, nichts ragt
  über die alten Maße. Der gefallene Sarkophagdeckel steckt wie abgenommen 17 mm im Boden.
- `texeldichte.py`: Median 54 bis 70 px/m.

## Offen für den Einbau

- Das Kohlebecken bringt wie die abgenommene Probe 16 Glut-Bilder und `punkte.txt` mit; der Glut- und Flammen-Code aus
  #1524 muss die neuen Dateien bekommen, weil sich die Aufteilung der Textur geändert hat.
