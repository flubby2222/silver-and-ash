# Props Paket 3 (#1473): die Kerkerzelle

Probestücke außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender**, kein Spielbild.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json (-- --nur teller für ein Stück)
    blender --background --python bilder.py    # alle Bilder (-- --nur abnahme,gitter für einzelne)

Bausteine: `tools/models/prop_formen.py` (neu: Kettenglied, hängende und liegende Kette, Manschette, Eisenring) und
`prop_maler.py`. Palette: `palette.json` (Stein, Eisen = Eisen C des Geländers aus #1401, Prop-Reihen aus #1399, Akzent
Rost).

## Bilder

| Bild | Zeigt |
|---|---|
| `abnahme.png` | eingerichtete Zelle mit allen acht Stücken, 854 × 480 |
| `blick_durchs_gitter.png` | vom Gang durch die geschlossene Tür, Augen 1,6 m |
| `neun_meter.png` | alle Stücke aus 9 m (links Jäger) |
| `groessen.png` | gleicher Maßstab neben Jäger und Gorm aus `assets/models/` |
| `kneiftest.png` | Zelle und je Stück auf 1/8 |
| `blaetter/` | Ansichten, 2/4/9 m, Nahblatt, Bestand, Texturen, mit und ohne Motiv |

## Kurzauftrag

| Stück | Was | Wo | Wer | Alter | Stimmung, dazu |
|---|---|---|---|---|---|
| Wand mit Ketten | Quaderfeld mit Deckstein, zwei Handfesseln, eine Fußkette | Zellenwand | Kerkermeister für Gefangene | alt, Rost, Strichliste | jemand hat hier Tage gezählt |
| Wand mit Ketten (Gorm) | dasselbe in Gorms Maß, seine Glieder | Rückwand | für den einen, den Seile nicht halten | Risse, Krallenspuren | hier war etwas Großes |
| Kerkerkette | Eisenkugel, Kette, offene Fessel | Boden, Mitte | am Fuß getragen | rostig | gerade abgestreift |
| Teller | Holzteller, Brot, Knochen, Tonkrug | nahe der Tür | durchgeschoben | schmutzig | zuletzt versorgt |
| Strohbett | Bohlengestell, Strohbündel, Sack, Wolldecke | Ecke | Gefangener | durchgelegen | zerstörbar (Zustand folgt nach Abnahme) |
| Eisenkäfig | achteckig, Haube, Aufhängering, Riegel | Ecke | zur Schau und Strafe | Rost | leer, Tür zu |
| Hängekette | Deckenplatte, acht Glieder, Haken | Decke | zum Hochziehen | Rost | bedrohlich, still |
| Gittertür | Spitzbogenflügel mit zwei Angeln, Riegel, Schloss | Zelleneingang, 2 m tiefe Wand | Schmied | alt, dicht | verschlossen |

## Maße, Dreiecke, Textur

Maße B × H × T in m. Dreiecks-Richtlinie aus dem Issue: klein 400, mittel 600, groß 1 000.

| Stück | Maße | Dreiecke | Textur, Farben | Ursprung |
|---|---|---:|---|---|
| wand_ketten | 1,80 × 2,36 × 0,51 | 912 (groß) | 256 × 256, 23 | Boden, Wandflucht |
| wand_ketten_gorm | 2,88 × 3,48 × 0,93 | 996 (groß) | 256 × 256, 24 | Boden, Wandflucht |
| kerkerkette | 1,32 × 0,35 × 0,62 | 560 (mittel) | 128 × 64, 10 | Boden |
| teller | 0,66 × 0,27 × 0,42 | 312 (klein) | 128 × 64, 20 | Boden |
| strohbett | 2,24 × 0,56 × 1,22 | 596 (mittel) | 256 × 256, 20 | Boden |
| eisenkaefig | 1,03 × 2,48 × 1,08 | 668 (groß) | 256 × 256, 10 | Boden |
| haengekette | 0,56 × 2,16 × 0,45 | 542 (mittel) | 128 × 128, 18 | Decke |
| gittertuer | 1,82 × 3,20 × 0,27 | 428 (mittel; `leaf` 304, `lock` 124) | 256 × 256, 10 | Angelachse `leaf` (0,73 0 0) |

Alle Maße in der Höhe passen in 4,0 m Raumhöhe (Nebenräume 3,5 bis 4,5 m). Die Gittertür passt in die Öffnung der
Türen (`tools/models/door.py`: Kämpfer 2,0 m, Scheitel 3,22 m).

**Gorm** (`BodySizes`, Modell `gorm.glb`): Höhe 3,2 m, Kopfoberkante 3,12 m, Handgelenk-Radius 0,18 m. Ringe auf 3,08 m,
Fesseln Radius 0,215 m (wie seine Handschellen), Glieder 0,30 × 0,19 m wie seine eigene Kette. **Mensch:** Ringe 2,02 m,
Fesseln Radius 0,09 m.

## Prüfliste „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | Alle innerhalb der Richtlinie des Issues; sieben liegen über dem Art-Bible-Richtwert 400 (nur der Teller nicht): Jedes Kettenglied ist ein geschlossener Körper, das ist der lesbare Umriss. |
| P2 Textur | `textur_pruefen.py` 8 von 8 OK, keine fremde Farbe. Drei reine Eisenstücke haben nur 10 Farben (unter 16). `texeldichte.py`: Median 52 bis 74 px/m, Strohbett 52 und Gorm-Wand 50 (Atlas 256). |
| P3 Farben | Lose Einrichtung aus der Prop-Palette; Wandfelder Stein plus Eisen auf kleinen Flächen. Kein Rot, keine Stufenfarbe, kein Messing. |
| P4 Geländer-Eisen | Eisentöne C aus #1401, dunkle Stufen. |
| P5 Formenlehre | Gittertür mit dem Spitzbogen der Türöffnung. |
| P6 Platten am Rahmen | Wandfelder stehen 5 cm vor der Wand, Deckstein 11 cm; nichts ragt in eine Öffnung. |
| P7 geschlossen | `check_closed.py` 8 von 8, keine offene Kante (Wandfelder: 13 bzw. 20 Kanten, an denen sich Teile berühren). |
| P8 Übergänge | Offen: Die Quaderfelder heben sich als hellere Platte von der Kachelwand ab. Gewollt als eigener Stein, im Spiel zu prüfen. |
| P9 Umriss | `neun_meter.png`, `kneiftest.png`; Grenzen siehe unten. |
| P10 Zustände | Nur heil. Das zerbrochene Strohbett folgt nach der Abnahme. Gittertür als ein Modell mit Knoten `leaf` und `lock`. |

**Statik:** Jeder Ring sitzt in einer Ankerplatte auf Stein bzw. an der Decke, Ketten hängen senkrecht, Liegendes liegt auf.
Die Tür hat zwei Angeln, Riegel und Schloss.

## Motiv-Varianten (Regel 37)

`blaetter/motiv_varianten.png`: mit und ohne Strichliste, Krallenspuren und Risse. **Empfehlung: mit Motiv**, weil erst die
Striche die helle Platte als Zelle erzählen und die Risse die Gorm-Wand von der kleinen unterscheiden.

## Offen

- Kein Bild aus dem Spiel; das Licht ist nachgebildet.
- Aus 9 m sind Kerkerkette und Teller nur noch kleine Flecken; die Kugel erkennt man kaum.
- Die Gittertür hebt sich von innen aus 7 m schwach vom dunklen Gang ab; von außen liest sie gut.
- Die Decke des Strohbetts liest eher als graue Platte als als Tuch, einzelne Halme wie Holzspäne.
- Der Haken ist vor der dunklen Decke unauffällig.
- Im Abnahmebild überschneiden sich Käfig und Hängekette um 20 × 47 px.
