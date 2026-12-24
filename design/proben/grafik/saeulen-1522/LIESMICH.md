# Probestück Säulen und Wandstützen (Issue #1522)

Alles in Blender nachgestellt, keine Spielbilder (Licht, Nebel, 15 Bit und Punktmuster aus `tools/models/psx.py`). Nichts davon ist im Spiel.

## Was schon da war (nicht neu gebaut)

| Listenpunkt | abgedeckt durch |
|---|---|
| Rundsäule | `saeule_rund_2/3/5` aus #1401 (angenommen); die Säule im Spiel (`column_intact`) hat dasselbe Profil, ist aber **12-eckig**, nicht achteckig wie in der Formenlehre beschrieben |
| Bündelpfeiler | `saeule_buendel_2/3/5` aus #1401 (angenommen, für besondere Räume) |
| Halbsäule | `halbsaeule_2/3/5` aus #1401 |

Der **zerbrochene Zustand** der Säule im Spiel (`column_broken`, Stumpf bis 0,85 m mit Schutt, aus #594) ist ein Kampfschaden, kein Raumstück. Der neue Säulenstumpf ist deshalb ein anderes Stück (abgebrochener Bündelpfeiler) und steht im Abnahmebild neben dem zerbrochenen Zustand; ob es beide braucht, entscheidet die Leitung.

## Neu

| Modell | Maße (m) | Höhe / Kämpfer | Trefferkörper (Vorschlag) | Dreiecke | Farben |
|---|---|---|---|---:|---:|
| `saeule_gedrungen_3` | Schaft 1,125 Ø; Plinthe und Deckplatte 1,25 × 1,25 | 3,0 / 3,0 | Rechteck 1,25 × 1,25 | 504 | 13 |
| `pfeiler_eckig_3` | Schaft 0,75 × 0,75 (Fase 0,125); Sockel und Kämpfergesims 1,0 × 1,0 | 3,0 / 3,0 | Rechteck 1,0 × 1,0 | 180 | 14 |
| `pfeiler_eckig_5` | wie oben, für den 8-m-Raum | 5,0 / 5,0 | Rechteck 1,0 × 1,0 | 180 | 14 |
| `stumpf_buendel` | Sockel achteckig 1,0 über die Flächen (1,08 über die Ecken); Schutt bis 0,8 m um die Achse, höchstens 0,17 hoch | 1,9 / trägt nichts | Zylinder r 0,56, Höhe 1,9 (Schutt ohne Körper, unter der Stufenhöhe 0,4) | 246 | 14 |
| `konsole_kelch` | 1,0 breit, 0,5 vor der Wand, 0,125 eingebunden; 1,125 hoch unter dem Kämpfer | Oberkante = Kämpfer (3,0 oder 5,0) | keiner (Unterkante 1,875 m beim Kämpfer 3,0) | 286 | 12 |
| `konsole_neidkopf` | wie oben, 0,875 hoch | Oberkante = Kämpfer | keiner (Unterkante 2,125 m) | 282 | 14 |

Zum Vergleich aus #1401: Rundsäule Ø 0,875 (Sockel 1,0), Höhe 2/3/5, Kreis 0,5 (`Column.Radius`), 284 Dreiecke; Bündelpfeiler Sockel 1,0 über die Flächen (Ecken 1,08), 452 Dreiecke; Halbsäule 1,0 × 0,5, 212 Dreiecke.

**Ursprung:** Säulen und Pfeiler auf dem Boden in der Achse. Konsolen an der Wand (z = 0), y = 0 in der Kämpferebene, wie das Gewölbefeld; dieselbe Datei passt bei 3,0 und 5,0 m.

**Texeldichte:** Median 64 px/m bei allen (Regel 36). Nur Farben der Reihe Stein, alle Netze geschlossen (`check_closed.py`, `textur_pruefen.py`).

**Aufstellregeln:** Der Stumpf trägt nichts und steht nur im Inneren eines Feldes, nie an einer Feldecke. Gedrungene Säule nur im 6-m-Raum (Kämpfer 3,0). Konsolen ersetzen die Halbsäule, wo ein Gurt oder eine Rippe an der Wand endet.

**Core:** Als Level-Körper (Sicht und Geschosse) kennt `Core` heute Kreise (`Column`, `StairsBody`) und das Portal. Rechtecke (gedrungene Säule, eckiger Pfeiler) und ein Kreis mit begrenzter Höhe (Stumpf) brauchen beim Einbau eine kleine Erweiterung.

**Geprüft:** `anschluss_pruefen.py` für `krypta`, `pfeilerraum`, `hoch8` ohne Fehler (Auflagerluft 0, keine Flimmerflächen); in `krypta` und `pfeilerraum` werden alle Gegenproben erkannt.

## Empfehlung Konsole

**Neidkopf.** Eine ruhige Wandstütze gibt es schon (Halbsäule aus #1401); die Konsole soll bringen, was fehlt, nämlich Charakter, und der Kopf ist aus 3 m das, was man sich merkt. Er gehört an einzelne Stellen, nicht unter jeden Gurt eines Raums.

## Bilder (`ansichten/`)

- `abnahme.png`: alle Stücke im selben Maßstab neben der Säule im Spiel mit Maßfigur (Jäger 1,88 m).
- `gewoelbe_krypta.png`, `gewoelbe_pfeiler.png`, `gewoelbe_hoch8.png`: unter dem Kreuzrippengewölbe aus #1401, 854 × 480, Augenhöhe 1,6 m.
- `nah.png`: Anschlüsse aus der Nähe. `ansichten_neu.png`: vorn, Seite, hinten, schräg oben, schräg unten.

## Nachbauen

```
blender -b -t 2 --python-exit-code 1 --python design/proben/grafik/saeulen-1522/modelle_bauen.py
blender -b -t 2 --python-exit-code 1 --python design/proben/grafik/saeulen-1522/bilder.py -- <Zielordner>
blender -b -t 2 --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- design/proben/grafik/saeulen-1522/szenen_1522.py <Ordner> krypta pfeilerraum hoch8 [--gegenprobe]
```

Für die Prüfung liegen die neuen Modelle und `gewoelbefeld_4`, `gurtbogen_4` aus #1401 zusammen in `<Ordner>`. Formen: `tools/models/saeulen_bausteine.py`.

## Schwächen

- Spitzbogenblenden und das Schild am Würfelkapitell sind nur gemalt, keine Geometrie; schräg und nah wirken sie flach.
- Die gedrungene Säule ist romanisch (Würfelkapitell, Eckzehen) als älteste Bauschicht der Katakomben; das weicht von der reinen Gotik der Formenlehre ab.
- Der Neidkopf ist aus 5 m und mehr nur noch als dunkles Gesicht lesbar; die Kelchkonsole ist schlicht.
- Die Säule und der Wandpfeiler im Spiel haben grobes Mauerwerk (`catacomb_wall`), die Teile aus #1401 und #1522 glatte Trommeln; nebeneinander sieht man den Unterschied.
- Am 5-m-Pfeiler sind die Blenden sehr lang und schmal und wirken eher wie Rillen.
- Nichts davon ist im Spiel geprüft (kein Einbau, keine Spielbilder).
