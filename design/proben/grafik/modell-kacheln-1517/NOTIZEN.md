# Modell-Kacheln mit echter Tiefe (#1517): Notizen, Maße, Einbau, Prüfliste

Probestücke außerhalb des Spiels. Alle Bilder sind ein **Nachbau** des Spielbilds (`tools/models/raumbild.py`, nach `level.fs`: Laterne, Nebel, 15 Bit, 854 × 480, 70 Grad), kein Spielfoto. Es wurde kein Spiel gestartet.

## Ansehen

| Bild | Inhalt |
| --- | --- |
| `ansichten/abnahme.png` | Raum und Gang mit allen acht Stücken zwischen normalen Feldern |
| `ansichten/vergleich-geheimwand.png` | Eingestürzte Stelle neben der rissigen Geheimwand aus 4 m und 9 m, Raum und Gang |
| `ansichten/vergleich-bestand.png` | Neue Stücke im selben Maßstab neben Nische und Pfeiler aus dem Spiel |
| `ansichten/<stück>.png` | je Stück 3 m und 9 m in Spielauflösung, dazu vorn, Seite, hinten, schräg oben |
| `ansichten/kneiftest.png` | alle acht aus 3 m, auf ein Achtel verkleinert |
| `ansichten/schattierung.png` | ohne und mit gebackener Schattierung (Regel 33) |
| `modell/*.png` | die Texturen (Atlas je Stück) |

## Randprüfung

`bilder.py naht` rendert jede Wandkachel und daneben die glatte Wand mit denselben drei Blicken (frontal, zwei schräg, mit Laterne) und vergleicht am Ausschnittrand Bildpunkt für Bildpunkt, was die Vorderfläche der Kachel zeichnet: **27 165 Randpunkte über alle fünf Wandstücke und drei Wandsorten, 0 abweichend.** Wo Rahmen oder Simse bis an den Rand reichen (Grabfächer, Schädelreihe, Wandgrab), sind sie als gewollte Werksteine zu sehen. Die Bodenstücke haben ihren eigenen Rahmen.

## Wie viel Tiefe möglich ist (Befund aus dem Code)

- Eine Zelle ist 2 × 2 m. `LevelGenerator` gibt jedem Raum seine Bodenfläche und einen Ring darum: Zwischen zwei begehbaren Zellen steht immer mindestens **eine volle Zelle, also 2 m Mauer**.
- Wände haben schon einen Ausschnitt: `WallCutout(X, Z, Side, From, To, Bottom, Top)`, `Level.WithWallCutouts`. Er ändert nur das Bild, nicht Kollision, Sicht oder Schüsse. Ein Ausschnitt je Wandseite. Vorbild ist die tiefe Nische (#553, 0,30 m).
- **Je Wandseite sind 0,5 m hinter der Wandfläche sicher** (zwei gegenüberliegende Taschen zusammen 1 m von 2 m). Die Kacheln brauchen höchstens 0,50 m (Tasche 0,4375 plus 1/16 Rückwand).
- **Ecken-Regel:** An einer Außenecke teilen sich zwei Wandseiten dieselbe Mauerzelle. Zwei tiefe Stücke an benachbarten Seiten derselben Zelle würden sich kreuzen (Tasche bis 12,5 cm an den Zellrand, Tiefe bis 44 cm). Je Mauerzelle also höchstens eines, oder nie an zwei Seiten, die eine Ecke bilden.
- **Boden und Decke haben keinen Ausschnitt.** Die drei Bodenstücke brauchen beim Einbau in `Core` ein `FloorCutout` (wie `WallCutout`, nur Bild) und in `LevelGeometry` die Aufteilung der Bodenfläche. Ohne das liegen sie unsichtbar unter dem Boden. Nach unten liegt unter dem Boden nichts; die tiefste Kachel (Grabplatte) braucht 0,56 m.

## Maße und Dreiecke

Maße in Metern. „Ausschnitt“ ist das Loch, das Wand oder Boden bekommt; `From`/`To` zählen ab der Zellecke (alle Ausschnitte sind mittig, die Richtung ist also egal).

| Stück | Datei (`modell/`) | Dreiecke | Ausschnitt | From–To | Bottom–Top / Fläche | Tiefe hinter der Fläche | ragt vor |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Grabfächer | `grabfaecher_{a,e,f}` | 708 | Wand 2 × 2,25 | 0–2 | 0–2,25 | 0,44 | 0,06 |
| Schädelreihe | `schaedelreihe_{a,e,f}` | 936 | Wand 2 × 1,25 | 0–2 | 0,75–2,00 | 0,31 | 0,06 |
| Wandgrab mit Figur | `wandgrab_{a,e,f}` | 612 | Wand 2 × 2,25 | 0–2 | 0–2,25 | 0,50 | 0,06 |
| Eingestürzte Stelle | `einsturz_{a,e,f}` | 432 | Wand 2 × 2,25 | 0–2 | 0–2,25 | 0,50 | 0,13 (Schutt am Boden) |
| Wasserspeier | `wasserspeier_{a,e,f}` | 764 | Wand 1 × 2,75 | 0,5–1,5 | 0–2,75 | 0,31 | 0,30 (Kopf, Höhe 1,8 bis 2,5) |
| Runder Abfluss | `abfluss` | 392 | Boden 1 × 1 | frei in der Zelle | eben | 0,44 | 0 |
| Ablaufrinne | `ablaufrinne` | 208 | Boden 2 × 0,625 | ganze Zellbreite | eben | 0,31 | 0 |
| Grabplatte | `grabplatte` | 226 | Boden 1,25 × 2 | ganze Zelllänge | eben | 0,56 | 0 |

Alle unter der Richtlinie „groß bis 1000“. Texturen 64 px je Meter, ungefiltert, 15 bis 31 Farben je Atlas, alle aus Haupt- oder Prop-Palette, Atlas höchstens 256 × 512.

## Einbau

1. **Lage Wandstück:** Ursprung in der Mitte der Wandfläche der Zelle am Boden, Modell `+z` zeigt in den Raum. Drehung um die Hochachse: Nordwand 0°, Südwand 180°, Westwand 90°, Ostwand −90°. Dazu genau ein `WallCutout` mit den Werten oben.
2. **Je Wandsorte eine Datei** (`_a`, `_e`, `_f`): Die Vorderseite trägt die Wandtextur in Weltphase, deshalb gibt es keine sichtbare Kante. Für die Wandsorten b, c, d, g: `kacheln.py -- --wand b` (braucht nur den Eintrag in `WAENDE`). Ändert sich eine Wandtextur, müssen ihre Stücke neu gebaut werden.
3. **Raumhöhe:** Alle Ausschnitte enden unter 2,75 m, passen also in Gänge (3,5 m) und Räume.
4. **Nicht** in Türzellen, nicht auf rissige Wände, nicht dorthin, wo Wandpfeiler oder Wandbänder stehen; Bodenstücke nicht unter Requisiten.
5. **Bodenstücke** haben einen eigenen Werksteinrahmen, führen die Bodentextur also nicht fort: jede Bodensorte passt, Drehung in 90-Grad-Schritten frei. Die Fläche bleibt eben (Gitter und Platte bündig), Kollision ändert sich nicht.
6. **Wasserspeier:** leerer Knoten `spout_anchor` am Maul für einen späteren Effekt. Kein Wasser im Modell.
7. **Schutt und Speierkopf** haben keine Kollision. Der Schutt ist 13 cm vor der Wand; der Spieler kommt nur auf 35 cm heran (`BodySizes.Player.Radius`). Der Speierkopf ragt 30 cm vor, also ebenfalls nicht weiter, als der Spieler herankommt, und sitzt über der Augenhöhe.
8. Nach dem Einbau: Fotos aus dem Spiel (`docs/foto-skript.md`) gegen diese Nachbauten halten, Zeilen in `assets/HERKUNFT.md`, `models.sha256` neu.

## Angewendete Regeln

- Nur Stein der Hauptpalette für Gemäuer; Holz, Eisen, Knochen, Tuch und Ton aus der Prop-Palette (#1399). Kein Rot, keine Farben der Beutestufen.
- Gebackene Schattierung (Verdeckung, Schlagschatten, Lichtkanten) nur in Palettenstufen; auf der Wandfläche selbst nur in ganzen Stufen und nie in den äußeren 3 Texeln, damit kein Rand entsteht.
- Kein schwebendes Teil: Gebein liegt auf, Sturzstein liegt auf Schutt und steckt in der Bruchkante, die gekippte Figur hat eine Rücklage, Flügel sitzen am Bogen.
- Geschlossene Körper (`check_closed.py`: 0 offene Kanten in allen 18 Dateien). Das Skript meldet einige Kanten mit mehr als zwei Flächen (überlappende Stoßstellen, Regel 21).
- Formenlehre Gotik: Spitzbogen nur an Nischenrahmen (Wandgrab, Speier), sonst schlichte Bänder.
- Eingestürzte Stelle ohne Risslinie, Ausbruchfleck und Brösel der Geheimwand: Sie ist ein offenes, dunkles Loch mit Schutt, die Geheimwand bleibt eine glatte Wand mit feinem Riss.

## Prüfliste aus `neue-gegenstaende.md`

| # | Punkt | Stand |
| --- | --- | --- |
| Ablauf 1 | Umfang 1.0 | ja, Portfolio zu #244 |
| Ablauf 2 | Design- und Code-Issue getrennt, Kurzauftrag | ja: nur Design; `KURZAUFTRAG.md`; Einbau wird eigenes Issue |
| Ablauf 3 | Bewegungen als Film | entfällt, nichts bewegt sich |
| Ablauf 4 | vergrößert selbst geprüft | ja, Schwächen unten |
| 1 | Eigener Name (Englisch) | Vorschlag: `loculi`, `skull_shelf`, `wall_tomb`, `collapsed_wall`, `waterspout`, `floor_drain`, `floor_gutter`, `shifted_grave_slab` |
| 2 | Werte in `balance.json` | entfällt, keine Spielwerte |
| 3 | Beute und Seltenheit | entfällt |
| 4 | Wirkung in `Core` | keine; für Boden fehlt `FloorCutout` (nur Bild) |
| 5 | Modell per Blender-Python, keine schwebenden Teile, sichtbare Rückseite | ja; Rückseiten liegen in der Mauer und sind flach dunkel |
| 6 | `HERKUNFT.md`, `models.sha256` | offen bis zum Einbau (nichts unter `assets/`) |
| 7 | Kartenbild | entfällt |
| 8 | Am Boden schwebend mit Schimmer | entfällt |
| 9 | Aus der Truhe, liegendes Modell | entfällt |
| 10 | HUD-Zeichen | entfällt |
| 11 | Klang | entfällt |
| 12 | Fotoszenen | offen bis zum Einbau |
| 13 | Ausstellungsraum | offen, Entscheidung beim Einbau |
| 14 | Tests mit Gegenprobe | offen bis zum Einbau (Platzierung, `FloorCutout`) |
| 15 | Wiki, CHANGELOG, Spieltest-Liste | offen bis zum Einbau |
| W1–W8 | Waffen | entfällt |
| U3 | keine schwebenden Teile, Rückseite | ja, siehe oben |
| U7 | kein Effekt am Modell | ja, Wasserspeier ohne Wasser |

## Kneif-Test (ehrlich)

- Gut lesbar: Einsturz, Wandgrab, Grabfächer, Schädelreihe.
- Lesbar als Form, Einzelheiten weg: Wasserspeier (dunkle Nische mit Klumpen und nassem Streifen), Grabplatte, Abfluss.
- Grenzwertig: **Ablaufrinne**, aus der Ferne nur ein dunkler Strich. Bei 9 m sind alle drei Bodenstücke kaum zu sehen; das liegt am flachen Blickwinkel.

## Wo ich unsicher bin

- **Geheimwand-Vergleich im Gang aus 9 m:** Im flachen Blick entlang der Wand sieht man dort weder Einsturz noch Riss richtig; den Unterschied belegen die Raumbilder und der Gang aus 4 m.

- **Wasserspeier:** Das schwächste Stück. Aus 3 m ein Speier mit Hörnern und Flügeln, ab 6 m nur noch ein heller Klumpen in dunkler Nische. Ein größerer Kopf würde in den Bewegungsraum ragen.
- **Liegefigur:** liest als liegender Mensch mit Kissen und Pflock, das Gesicht sind wenige Pixel. Ein echtes Figurenstück bräuchte mehr Dreiecke und eine eigene Runde.
- Der Nachbau ersetzt kein Spielfoto; besonders Helligkeit und Körnung sollte das erste Foto beim Einbau bestätigen.

## Neu bauen

```
blender --background --python design/proben/grafik/modell-kacheln-1517/kacheln.py
blender --background --python design/proben/grafik/modell-kacheln-1517/kacheln.py -- --wand f --schatten 0
"<Blender>/5.3/python/bin/python.exe" design/proben/grafik/modell-kacheln-1517/bilder.py
```

Gemeinsame Bausteine wurden nicht umgebaut. Neu sind `tools/models/kachel_bausteine.py` und `tools/models/raumbild.py`; `bausteine/prop_formen.py` und `prop_maler.py` sind unveränderte Kopien aus `chore/props-paket3-1473`.
