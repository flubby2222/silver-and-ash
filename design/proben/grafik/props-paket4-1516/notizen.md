# Props Paket 4 (#1516): Kaminraum und Kapelle

Probestücke außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender** (Katakomben-Texturen, 854 × 480,
70° senkrecht, Nebel und Dithering wie im Spiel), kein Spielbild. Eingebaut ist nichts.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json (-- --nur regal für ein Stück)
    blender --background --python bilder.py    # alle Bilder (-- --nur abnahme,kneif für einzelne)

Bausteine: `tools/models/prop_formen.py`, `prop_maler.py` und `prop_bausteine.py`, unverändert von
`chore/props-paket3-1473` übernommen. Neu ist nur `tools/models/probe_raum.py` (Raum, Kamera, Nebel, Kneif-Test,
Überdeckungs-Prüfung für Probebilder; wiederverwendbar für jedes weitere Paket). Palette: `palette.json` (Stein, Eisen C,
Prop-Reihen aus #1399, Ranke, Akzent Rost).

## Bilder

| Bild | Zeigt |
|---|---|
| `abnahme.png` | alle acht Stücke in einem Raum, 854 × 480 |
| `neun_meter.png` | alle Stücke aus 9 m |
| `groessen.png` | gleicher Maßstab neben dem Jäger (1,8 m) aus `assets/models/` |
| `kneiftest.png` | Raum und je Stück auf 1/8 |
| `blaetter/ansicht_*.png` | vorn, Seite, hinten, schräg oben, mit und ohne gebackene Schattierung |
| `blaetter/spiel_*.png` | je Stück aus 3 m und 9 m, Augen 1,6 m |
| `blaetter/bestand.png` | neben Türrahmen, Wandnische und Truhe aus `assets/models/` |
| `blaetter/variante_grabkreuz.png` | Kreuz gegen Stele ohne Kreuz (Regel 37) |
| `blaetter/texturen.png` | die acht Atlanten |

Die hier genannten Bilder liegen auf dem Branch `chore/props-paket4-1516`; nach `main` kommt davon nur `abnahme.png`.

## Kurzauftrag

| Stück | Was | Wo | Wer | Alter | Stimmung, dazu |
|---|---|---|---|---|---|
| Kamin | Steinkamin mit Spitzbogen, Säulchen, Rauchfang, Kessel am Schwenker | Stirnwand eines Nebenraums | Hausherr, später Jäger auf Rast | rußig, Asche kalt | hier hat jemand gewohnt; Feuer folgt (#1409) |
| Karren | zweirädriger Handkarren mit Säcken und Spaten | Gang, Ecke | Totengräber | grau, Eisenreifen rostig | stehen gelassen; zerstörbar |
| Kronleuchter | Eisenreif mit acht Kerzen an Stangen und Kette | Decke | Schmied, für die Halle | Rost, Wachs | Kerzen aus; Flammen folgen |
| Alter Teppich | Borte, Spitzen, Vierpass, abgetreten, eine Ecke umgeschlagen | Boden | aus besseren Zeiten | fadenscheinig, Wasserfleck | verlorener Wohlstand |
| Regal | Seitenwangen mit Fialen, Giebel mit Dreipass, Bücher, Krüge, Schädel | Wand | Gelehrter | dunkles Holz | gesammelt und vergessen; zerstörbar |
| Betbank | Wangen mit Poppyhead und Blendmaßwerk, Kniebrett, Gesangbuch | Kapelle | Gemeinde | speckig, dunkel | jemand hat zuletzt hier gebetet; zerstörbar |
| Bücherstapel | zwei Stapel, ein offenes, ein angelehntes Buch | Boden, neben Regal | Gelehrter | staubig | mitten in der Arbeit verlassen |
| Grabkreuz | Steinkreuz mit Ring und Kleeblatt-Enden, Sockel, Hügel | Gruft, Friedhofsecke | Steinmetz | schief, bemoost | niemand pflegt es |

## Maße, Dreiecke, Textur

Maße B × H × T in m. Richtlinie aus dem Issue: klein 400, mittel 600, groß 1 000.

| Stück | Maße | Dreiecke | Textur, Farben, px/m | Ursprung, Ansatzpunkte |
|---|---|---:|---|---|
| kamin | 2,28 × 3,46 × 0,78 | 834 (groß) | 256 × 256, 31, 47 | Boden, Wandflucht; `anchor_fire` (0 0,46 0,28) |
| karren | 1,36 × 1,58 × 2,62 | 976 (groß) | 256 × 256, 23, 64 | Boden |
| kronleuchter | 1,50 × 1,62 × 1,49 | 964 (groß; `chain` 228, `crown` 736) | 256 × 128, 16, 64 | Decke; `anchor_flame_0` bis `_7` |
| teppich | 2,77 × 0,03 × 1,64 | 192 (klein) | 256 × 128, 13, 64 | Boden |
| regal | 1,54 × 2,45 × 0,47 | 796 (groß) | 256 × 256, 32, 52 | Boden |
| betbank | 1,88 × 1,30 × 0,82 | 364 (klein) | 256 × 256, 19, 64 | Boden |
| buecherstapel | 0,92 × 0,89 × 0,58 | 484 (mittel) | 256 × 128, 27, 64 | Boden |
| grabkreuz | 1,18 × 1,73 × 0,98 | 360 (klein) | 256 × 128, 24, 64 | Boden |

- **Höhe des Kronleuchters:** Er hängt 1,62 m tief. Unterkante über dem Boden = Raumhöhe − 1,62 m: im Nachbau
  (4,25 m) 2,63 m, bei 3,5 m nur 1,88 m (knapp über dem Jäger). Für Räume ab 3,8 m gedacht; die Kette ist ein eigener
  Knoten und lässt sich für niedrigere Räume weglassen.
- **Teppich:** Oberseite 1,8 cm, Unterseite 2 mm über dem Boden, keine gemeinsame Ebene mit dem Boden (kein Flimmern),
  schräger Rand. Kollision soll er beim Einbau keine bekommen.

## Prüfliste

### `neue-gegenstaende.md`

Die Liste ist für Gegenstände und Waffen geschrieben. Für Einrichtung gelten nur diese Zeilen:

| Nr. | Ergebnis |
|---|---|
| 1 Name | Arbeitsnamen (deutsch), keine Anleihen bei fremden Werken; Spielnamen braucht Einrichtung nicht. |
| 2 bis 4, 7 bis 11, 13, 14, W1 bis W8 | nicht zutreffend (keine Werte, keine Beute, keine Waffe). |
| 5 Modell | Skript `props.py`; keine schwebenden Teile, Rückseiten gebaut; `check_closed.py` 8 von 8. `durchdringung_check.py` nicht gelaufen: Teile stecken hier absichtlich ineinander. |
| 6 Herkunft | erst beim Einbau (`assets/HERKUNFT.md`, `models.sha256`). |
| 12 Fotos, 15 Doku | erst beim Einbau. |

### Art Bible, „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | Innerhalb der Richtlinie des Issues; fünf Stücke liegen über dem Art-Bible-Richtwert 400 (Kamin, Karren, Kronleuchter, Regal, Bücherstapel). |
| P2 Textur | `textur_pruefen.py` 8 von 8 ohne fremde Farbe. Teppich 13 Farben (unter 16). `texeldichte.py`: Median 64 px/m, Kamin 47 und Regal 52 (große Flächen im 256er-Atlas). |
| P3 Farben | nur Prop-Palette und Stein; kein Rot, keine Stufenfarbe, kein Messing. |
| P5 Formenlehre | Kamin, Betbank und Regal mit Spitzbogen, Maßwerk nur als Textur. |
| P6 bündig | Kamin schließt mit der Rückseite an der Wandflucht ab. |
| P7 geschlossen | `check_closed.py` 8 von 8, keine offene Kante (Kanten, an denen sich Teile berühren: Kamin 76, Grabkreuz 48, Betbank 4). |
| P9 Umriss | Kneif-Test: alle acht erkennbar, Kamin und Grabkreuz am schwächsten (Stein vor Steinwand). |
| P10 Zustände | zerbrochene Stände für Karren, Regal, Betbank folgen nach der Abnahme. |

## Motiv mit und ohne (Regel 37)

Nur das Grabkreuz trägt sein Stück über ein Motiv. Variante: Stele mit Inschrift ohne Kreuz
(`variante_grabkreuz.png`). **Empfehlung: Kreuz** – die Stele liest sich aus 9 m nur als heller Klotz.

## Gegenüber Paket 3 besser, als Nächstes

- Besser: Jedes Stück wurde aus 3 m und 9 m geprüft und danach umgebaut (Bücherstapel von 0,62 auf 0,89 m mit hellen
  Schnittkanten; Grabkreuz dunkel mit heller Fase statt hell vor hellem Stein; Gesims und Rauchfang mit Kontur).
- Als Nächstes: Stoff mit echter Form. Die Säcke auf dem Karren sind noch kantige Körper.

## Offen

- Karren: Die Säcke lesen sich aus der Nähe eher als Bündel oder Steine denn als Säcke.
- Grabkreuz: vor einer Steinwand aus 9 m nur schwach; braucht im Raum Licht oder einen dunklen Hintergrund.
- Kamin: ohne Feuer an Bogen, Gesims, Rauchfang und Kessel erkennbar, aber farbgleich mit der Wand.
- Alle Urteile über Helligkeit stehen unter Vorbehalt des Raumlichts (#1409); geprüft ist nur der Nachbau.
