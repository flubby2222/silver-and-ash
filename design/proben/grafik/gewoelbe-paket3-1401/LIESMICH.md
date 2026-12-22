# Gewölbe, Säulen, Treppe, Geländer, Emporen (Probestück zu #1401)

Erzeugt mit `modelle_bauen.py` (Blender 5.3, Aufruf im Kopf des Skripts, etwa 3 Minuten) aus den neuen Bausteinen `tools/models/gewoelbe_bausteine.py` (Formen) und `tools/models/bauteil_kit.py` (Atlas, gebackene Schattierung). **Nichts im Spiel integriert.**

**Alle Bilder in `ansichten/` sind in Blender nachgestellt, keine Spielbilder.** Augenhöhe 1,6 m, 854 × 480, vorhandene Katakomben-Texturen ungefiltert, Laterne, Nebel, Farbtiefe und Punktmuster wie im Spiel (`psx.compose`), aber ohne Fackeln, Effekte und HUD. Die echten Spielbilder werden nachgereicht, sobald auf dem Rechner wieder gebaut werden darf. Wofür jedes Teil gedacht ist, steht in [KURZAUFTRAG.md](KURZAUFTRAG.md).

## Fassungen

Endhöhe 6 m im Kampfraum (Säule 3 m, Gewölbe 3 m), 8 m in der Halle mit Empore. Maße im 1/16-m-Raster.

| Gruppe | Modell | Dreiecke | Gedacht für |
|---|---|---|---|
| Gewölbe | `gewoelbefeld_4` + `gurtbogen_4` | 570 + 176 | Feld 4 × 4 m, Spitzbogen |
| Gewölbe | `gewoelbefeld_8` + `gurtbogen_8` | 786 + 248 | Feld 8 × 8 m, flacher Bogen, eine Säule je Ecke |
| Säule A (**Empfehlung**) | `saeule_rund_*`, `halbsaeule_*`, `trommel`, `trommel_halb` | 284, 212, 44, 32 | freistehend, an der Wand, Zwischenstück auf Höhe der Empore |
| Säule B | `saeule_buendel_*` | 452 | Räume mit Rang |
| Steinempore A (**Empfehlung**) | `empore_stein_gewoelbe` + `gurtbogen_empore` | 600 + 176 | breite Bühne auf Säulen |
| Steinempore B | `empore_stein_kragstein` | 96 | schmaler Laufgang an der Wand, 2 m tief |
| Holzempore A (**Empfehlung**) | `empore_holz_unterzug` | 232 | Unterzug von Säule zu Säule, unten frei |
| Holzempore B | `empore_holz_staender` | 352 | eigene Ständer mit Kopfbändern |
| Holzempore C | `empore_holz_streben` | 212 | schmaler Laufgang auf Wandstreben |
| Treppe | `treppe_stein`, `treppe_holz` | 132, 184 | 12 Steigungen zu 0,25 m, 2 m breit |
| Geländer Stein (**Empfehlung**) | `gelaender_stein_1`, `_2`, `_treppe` | 140, 244, 480 | Kante und Aufgang |
| Geländer Eisen | `gelaender_eisen_1`, `_2`, `_treppe` | 164, 308, 616 | zur Holzempore |
| Endstücke | `endpfosten_*`, `treppenpfosten_*` | Stein 36, Eisen 64 | wo das Geländer endet oder abbiegt |

**Warum diese Empfehlungen:** Säule A setzt die vorhandene Rundsäule fort. Steinempore A zeigt ihr Tragwerk schon von der Tür aus. Holzempore A lässt den Platz darunter zum Kämpfen frei. Das Steingeländer bleibt im Dunkeln lesbar, wo das Eisen fast verschwindet.

## Gewählte Lösungen für offene Punkte

- **Statik:** Kappe liegt auf Rippe und Gurt, beide stehen auf dem Kapitell, das Kapitell auf dem Schaft, der Schaft auf dem Boden. In der Halle sitzt zwischen unterer und oberer Säule eine Trommel in Höhe der Empore, damit die Last durchläuft.
- **Holz im Steinbau:** Balken liegen auf Kragsteinen, nie auf blanker Wand; Ständer auf Steinfüßen.
- **Lücke zum Herunterspringen:** Zwei Endpfosten rahmen sie, die Plattenkante bleibt frei.
- **Schüsse:** Am Steingeländer sind 48 % der Fläche frei, am Eisen 67 %.
- **Palette:** Es sind Bauteile, also nicht die Prop-Palette. Stein und Eisen aus der Hauptpalette, Holz aus der Reihe Treibholz der angenommenen Truhe (#1307); sie steht noch nicht in `assets/palette/`.
- **Wände im Nachbau:** überall `catacomb_wall_b.png`, weil ein Raum im Spiel genau eine Wandsorte hat.

## Prüfungen

- `tools/models/anschluss_pruefen.py` mit `szenen.py`: acht Zusammenstellungen (Kampfraum, 16-m-Raum mit vier 8-m-Feldern, Halle mit allen Emporen-Varianten), überall 0 Luft unter den Auflagern, 0 flimmernde Flächenpaare, keine unerlaubte Überschneidung; die Wege über die Treppen enden auf 3,0 m mit höchstens 0,25 m je Stufe. Gegenprobe: neun absichtlich verschobene Teile, alle neun erkannt.
- `check_closed.py`: keine offenen Kanten. Holzemporen und Steingeländer haben Kanten mit mehr als zwei Flächen, weil dort geschlossene Körper aneinanderstoßen.
- `texeldichte.py`: Median 64 bis 69 Pixel je Meter. `textur_pruefen.py`: keine fremde Farbe (Treibholz per `--extra`), höchstens 16 Farben je Atlas.
- Kneif-Test (`kneiftest_raum6.png`, `kneiftest_raum8.png`, auf 1/8 verkleinert): Säulen, Bögen, Treppen, Empore und die Lücke im Geländer bleiben erkennbar, kein Raster fällt auf.

## Bilder

`abnahme_raum6.png` und `abnahme_raum8.png` (Abnahme), `raumbild_6.png`, `raumbild_8.png` (ganzer Raum, etwa 10 m), `raum6_feld8.png`, `varianten_emporen.png`, `varianten_saeulen.png`, `gelaender_im_licht.png`, `uebersicht.png`, `vergleich_bestand.png` (gleicher Maßstab wie Modelle im Spiel), `ansichten_*.png` (je fünf Blickwinkel), `schattierung.png` (ohne und mit), `texturen.png`.

Aufruf: `bilder.py -- <Ausgabeordner> [Bildnamen]`. Für `schattierung.png` vorher `modelle_bauen.py -- --ohne <Ordner> <Namen>` laufen lassen und den Ordner in der Umgebungsvariable `OHNE` nennen.

## Bekannte Schwächen und offene Fragen

- **Eisengeländer:** Von unten vor dunklem Grund kaum zu sehen, dazu recht blau (dieselbe Reihe wie an der Wendeltreppe).
- **Holz** kippt in der Farbtiefe des Spiels leicht ins Gelbgrüne.
- **Feld 8 × 8:** Der Raum verschwindet hinten im Dunkel, das Gewölbe wirkt dort leer. Das hängt am Raumlicht (#1409).
- **Treppe im Raster:** Sie steht auf der Mitte eines 4-m-Feldes, also eine halbe Zelle neben dem 2-m-Raster; daneben bleibt etwa 1 m bis zur Wand. Soll sie stattdessen an die Wand rücken?
- **Emporenkante** ragt 0,25 m über die Rasterlinie. Der Festkörper aus #1406 müsste das mittragen, sonst steht man am Rand auf Luft.
- **Kopfhöhe** unter der Steinempore A: in der Feldmitte über 2 m, direkt an den Säulen niedriger.
- **Holzboden:** Farbregel 3 der Art Bible erlaubt Holz nur als kleinen Akzent, nie als Boden. Die Holzemporen haben einen Dielenboden von 4 m Tiefe. Der Auftrag verlangt sie; die Regel bräuchte dafür eine Ausnahme.
