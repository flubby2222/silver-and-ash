# Props Paket 2 (#1465): Merkzeichen für die Katakomben, Probestücke

Alles außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender** (abgenommene Katakomben-Texturen aus #1400,
854 × 480, ohne Filterung, Nebel, 15-Bit-Punktmuster) und kein Spielbild.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json
    blender --background --python bilder.py    # blaetter/*.png   (-- --nur abnahme,nahblatt für einzelne Blätter)

Bausteine: `tools/models/prop_bausteine.py` (aus Paket 1), neu `tools/models/prop_formen.py` (Quader, Profilstrang,
Ringkörper mit Vertiefungen, Knochen, Schädel) und `tools/models/prop_maler.py` (Stein, Holz, Eisen, Knochen, Schädel,
Spitzbogen).

## Kurzaufträge

| Stück | Was / wo | Wer, wofür | Alter | Stimmung | Gehört dazu |
|---|---|---|---|---|---|
| Sarkophag zu | Steinkasten mit Dachdeckel, frei im Raum oder längs an der Wand | Bruderschaft, Grab eines Ordensmanns | alt, Fugen dunkel, sonst heil | still, schwer | nichts bewegt sich; Deckung |
| Sarkophag offen | derselbe, aufgebrochen | jemand (etwas) ist herausgestiegen oder hat geplündert | frischer Bruch, hell | Warnung | Deckel als eigene Knoten, Brocken |
| Altar | Stufe, Tisch, Aufsatz mit drei Spitzbögen; Stirnwand | Totenmessen | alt, gepflegt gewesen | Mittelpunkt, Ruhe | Buch, zwei Kerzen (ohne Flamme), Messingkreuz |
| Sargstapel | drei liegende, ein lehnender Sarg auf Kanthölzern; Ecke | Totengräber, Zwischenlager | verzogen, Eisenbänder | Seuche, Eile | nichts |
| Kohlebecken | Dreibein mit Kronenrand; frei | Licht und Wärme der Wächter | rostig | letzter Wachposten | Glut als Fläche; Flamme und Licht vom Effektdesigner |
| Trauernde | verhüllte Frau auf Sockel; Wand oder Nische | Grabschmuck des Ordens | abgewaschen, Laufspuren | Trauer | nichts |
| Knochenhaufen | flacher Haufen; Ecke | aus geräumten Gräbern zusammengeworfen | alt | Masse der Toten | nichts |
| Schädelgruppe | vier Schädel, zwei Knochen; Boden | jemand hat sie gestapelt | alt | Ordnung im Grauen | nichts |

## Stücke

| Stück | Maße B × H × T (m) | Dreiecke (je Knoten) | Textur | Farben | Drehpunkte bewegbarer Knoten (x, y, z) |
|---|---|---|---|---|---|
| Sarkophag zu | 2,22 × 1,42 × 1,06 | 244 (base 168, lid 76) | 512 × 256 | 15 | lid 0,0/0,80/0,0 |
| Sarkophag offen | 2,97 × 1,19 × 2,30 | 612 (base 252, remains 256, lid_rest 28, lid_fallen 16, rubble 60) | 512 × 256 | 26 | lid_rest 0,45/0,80/−0,1; lid_fallen −0,6/0/0,9 |
| Altar | 2,24 × 2,60 × 1,18 | 556 (dais 24, mensa 112, retable 140, cross 36, candles 208, book 36) | 512 × 256 | 32 | – |
| Sargstapel | 2,54 × 1,93 × 1,40 | 424 (bearers 24, coffin_1 100, coffin_2 100, coffin_3 100, coffin_4 100) | 512 × 256 | 18 | je Sarg an seinem Boden |
| Kohlebecken | 0,86 × 1,19 × 0,90 | 654 (stand 222, bowl 240, coals 192) | 256 × 128 | 15 | bowl y 0,78; coals y 0,93 |
| Trauernde | 0,79 × 2,27 × 0,81 | 466 (plinth 36, figure 430) | 256 × 256 | 15 | figure y 0,52 |
| Knochenhaufen | 1,56 × 0,54 × 1,05 | 906 (mound 64, bones 518, skulls 324) | 256 × 128 | 16 | – |
| Schädelgruppe | 0,71 × 0,50 × 0,49 | 508 (bones 56, skulls 452) | 128 × 64 | 13 | – |

Ursprung aller Stücke: Mitte unten, y = 0 ist der Boden.

## Palette (`palette.json`)

Fest Eingebautes (Sarkophage, Altar, Statue) nimmt die Reihe **Stein** der Hauptpalette, nicht die Prop-Palette aus Paket 1:
So verlangen es Regel 9 und P3 der Art Bible; das Issue nennt die Prop-Palette, die Art Bible geht vor. Lose Einrichtung
(Sargstapel, Kohlebecken, Knochen) nimmt die Prop-Palette aus Paket 1. Messing nur am Altar. Glut in den Kürbis-Stufen
(dunkles Orange, kein Rot, keine Stufenfarbe).

## Prüfliste „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | Richtwert 100–400: drin Sarkophag zu (244). Knapp darüber Sargstapel (424), Statue (466). Deutlich darüber Schädelgruppe (508), Altar (556), Sarkophag offen (612), Kohlebecken (654), Knochenhaufen (906). Grund: runde Schädel, Kohlen, Kerzen. |
| P2 Textur | `textur_pruefen.py --max-farben 32`: 8 von 8 OK, keine fremde Farbe. 63–64 px/m, Sargstapel 58. 13–32 Farben; der Altar (Stein, Messing, Wachsleinen, Eisen, Holz) lag bei 38 und wird auf 32 begrenzt (`farben_begrenzen` in `prop_bausteine.py`). |
| P3 Stein | Stein nur aus der Reihe Stein; Akzent Messing nur am Kreuz. Rot und Stufenfarben nicht benutzt. |
| P4 Tür, Geländer | entfällt. |
| P5 Formenlehre | Spitzbögen an Altar, Sarkophagen und Statuensockel; kein Rundbogen. |
| P6 Platten am Rahmen | entfällt. |
| P7 geschlossen | `check_closed.py`: 8 von 8, keine offene Kante. |
| P8 Übergänge | entfällt, kein Anschluss an Bausteine. |
| P9 Umriss | siehe `umriss_10m.png`. |
| P10 Zustände | Sarkophag zu und offen sind zwei Dateien (Unterbau `base` gleich). Zerbrochene Fassungen der übrigen erst nach der Abnahme. |

**Durchdringung** (`durchdringung_pruefen.py`): gewollt sind aufliegende und eingesetzte Teile (Deckel auf Kasten, Buch und
Kerzen auf dem Altar, Gewandsaum am Sockel, Schale auf dem Dreibein, Schädel im Knochenhaufen, Särge auf Kanthölzern,
angelehnter Deckel am Kasten). Der gefallene Deckel schneidet dabei die Sockelkante flach (4 Dreieckspaare).
`dreiecke_zaehlen.py` bestätigt die Zahlen der Tabelle.

## Offen und unsicher

- **Kreuz als Motiv** (Regel 37): Kreuze auf Sarkophagen und Altar tragen die kirchliche Lesart. Eine Fassung ohne Kreuz liegt
  nicht bei.
- Die Trauernde steht in derselben Steinfarbe vor der Steinwand und hebt sich aus 10 m nur schwach ab; frei oder vor einer
  dunklen Nische steht sie besser.
- Das Gesicht der Trauernden hat nur 8 Texel Breite: Aus der Nähe ist es eine Maske mit Lidstrichen.
- Der Knochenhaufen ist niedrig (0,54 m) und gibt keine Deckung. Der Hügel unter den echten Knochen ist bemalt (Gebeine
  und kleine Schädel); streift man ihn von der Seite an, sieht man, dass sie flach sind.
- Kohlebecken und Schädelgruppe verschwinden aus 9 m fast im Nebel (`umriss_10m.png`); als Merkzeichen vom Eingang
  taugen Altar, Statue, Sarkophage und Sargstapel.
- Sarkophag offen braucht mit dem gekippten Deckel rund 3 × 2,2 m, mehr als eine Zelle.
- Kein Bild aus dem Spiel: Farben, Licht und Lesbarkeit dort sind ungeprüft.
