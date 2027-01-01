# Props Paket 5 (#1521): Lager, Kapellenreste und Eckstücke

Probestücke außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender** (Katakomben-Texturen, 854 × 480,
70° senkrecht, Nebel und Dithering wie im Spiel), kein Spielbild. Eingebaut ist nichts.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json (-- --nur tonkrug für ein Stück)
    blender --background --python bilder.py    # alle Bilder (-- --nur abnahme,spiel für einzelne)

Bausteine aus `tools/models/` (`prop_bausteine.py`, `prop_formen.py`, `prop_maler.py`, `probe_raum.py`, unverändert von
`chore/props-paket4-1516` übernommen; `bruch_bausteine.py` von `main`). Palette: `palette.json` (Stein, Eisen C,
Rusteisen für die Fassreifen, Prop-Reihen aus #1399, Akzent Rost). `bilder.py` lädt für den Vergleich die angenommenen
Stücke aus Paket 1 und 2, soweit sie im Baum liegen (Paket 2 liegt nur auf `chore/props-paket2-1465`).

## Bilder

| Bild | Zeigt |
|---|---|
| `abnahme.png` | alle acht in einem Raum mit dem Jäger als Maßfigur, darunter alle im selben Maßstab |
| `blaetter/abnahme_spielaufloesung.png` | der Raum in 854 × 480 |
| `blaetter/spiel_*.png` | je Stück aus 2 m und 6 m, Augen 1,6 m, Spiellicht |
| `blaetter/ansicht_*.png` | vorn, Seite, hinten, schräg oben, mit und ohne gebackene Schattierung |
| `blaetter/zerbrochen.png` | Fassstapel und Tonkrug heil gegen zerbrochen, 2 m und 6 m |
| `blaetter/bestand.png` | neben Truhe, Säulenbruch, Wandnische (Spiel) und den angenommenen Probestücken |
| `blaetter/kneiftest.png` | Raum und je Stück auf 1/8 |
| `blaetter/texturen.png` | die zehn Atlanten |

## Kurzauftrag

| Stück | Was | Wo | Wer | Alter | Stimmung, dazu |
|---|---|---|---|---|---|
| Fassstapel | drei liegende Fässer mit Keilen | Lager, Ecke | Kellermeister | dunkles Holz, rostige Reifen | Vorrat, den niemand mehr holt; zerstörbar |
| Kopflose Statue | die Trauernde ohne Kopf, Buch in der Hand, Kopf am Sockel | Kapelle, Gang-Ende | Steinmetz | gebrochen, der Kopf liegt | hier wurde gewütet; nie zerstörbar (Stein) |
| Kerzengruppe | sechs stehende, eine umgefallene Kerze auf Wachslachen | Boden vor Statue oder Altar | wer gebetet hat | heruntergebrannt, verlaufen | jemand war eben noch da |
| Kerzenständer groß | Standleuchter mit Kranz, sechs Kerzen | Kapelle, neben Altar | Schmied | rostiges Eisen | Andacht; Flammen folgen (#1446) |
| Tonkrug | Henkelkrug mit Glasurrand | neben Fässern, Tisch | Töpfer | abgestoßener Rand | Alltag; zerstörbar |
| Schutthaufen | Mauersteine, Mörtel, ein Balken | Ecke, Gang | Einsturz | alt, Mörtelreste | die Decke hält nicht |
| Spinnweben | Netz mit Fetzen und losen Fäden | Raumecke unter der Decke | niemand | zerrissen | lange nicht betreten |
| Laterne | Kettenlaterne mit Spitzdach und Kerzenstumpf | Decke, Gang | Wächter | rostig | Licht folgt |

## Maße, Dreiecke, Textur

Maße B × H × T in m. Richtlinie aus dem Issue: klein 400, mittel 600, groß 1 000.

| Stück | Maße | Dreiecke | Textur, Farben, px/m | Ursprung, Anlage, Ansatzpunkte |
|---|---|---:|---|---|
| fassstapel | 1,42 × 1,25 × 1,02 | 992 (groß) | 256 × 256, 15, 58 | Boden; 2 × 2 m an Wand oder Ecke |
| fassstapel_zerbrochen | 1,42 × 0,58 × 1,02 | 1 804 | 256 × 128, 16, 64 | wie heil, gleiche Knoten |
| statue_kopflos | 1,27 × 2,00 × 0,96 | 536 (mittel) | 256 × 256, 15, 64 | Boden; Wand, 2 × 2 m |
| kerzengruppe | 0,62 × 0,40 × 0,50 | 398 (klein) | 128 × 64, 11, 64 | Boden; `anchor_flame_0` bis `_5` |
| kerzenstaender_gross | 0,81 × 1,89 × 0,81 | 796 (groß) | 128 × 128, 16, 64 | Boden; `anchor_flame_0` bis `_5` |
| tonkrug | 0,42 × 0,49 × 0,36 | 250 (klein) | 128 × 64, 14, 64 | Boden |
| tonkrug_zerbrochen | 0,39 × 0,29 × 0,36 | 588 | 128 × 64, 14, 64 | wie heil |
| schutthaufen | 1,67 × 0,95 × 1,19 | 358 (klein) | 256 × 128, 23, 64 | Boden; Ecke |
| spinnweben | 1,15 × 1,31 × 1,20 | 592 (mittel) | 128 × 128, 14, 64 | Ecke an der Decke (Wand x = 0, z = 0); nur Schmuck, keine Kollision |
| laterne | 0,32 × 1,32 × 0,32 | 590 (mittel) | 128 × 128, 15, 64 | Decke; Unterkante = Raumhöhe − 1,32 m (3,5 m: 2,18 m); `anchor_flame_0` |

Die Teile je Knoten stehen in `modell/kennzahlen.json`.

## Prüfliste

### `neue-gegenstaende.md` (für Einrichtung gelten nur diese Zeilen)

| Nr. | Ergebnis |
|---|---|
| 1 Name | Arbeitsnamen, keine Anleihen bei fremden Werken. |
| 2 bis 4, 7 bis 11, 13, 14, W1 bis W8 | nicht zutreffend (keine Werte, keine Beute, keine Waffe). |
| 5 Modell | Skript `props.py`; `check_closed.py` 10 von 10; `truemmer_pruefen.py`: beide zerbrochenen Stände und alle sechs Bodenstücke ohne schwebendes Teil, Trümmer innerhalb der Zone. |
| 6 Herkunft | erst beim Einbau (`assets/HERKUNFT.md`). |
| 12 Fotos, 15 Doku | erst beim Einbau. |

### Art Bible, „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | Innerhalb der Richtlinie des Issues; Fassstapel knapp (992 von 1 000). Zerbrochene Stände darüber (angenommenes Muster #1418: Fass 1 060 bei 576 heil). |
| P2 Textur | `textur_pruefen.py` 10 von 10 ohne fremde Farbe, 11 bis 23 Farben; unter dem Richtwert 16 liegen die Stücke mit wenig Material. |
| P3 Farben | nur Prop-Palette und Stein; kein Rot, keine Stufenfarbe, kein Messing. |
| P7 geschlossen | keine offene Kante. |
| P10 Zustände | Fassstapel und Tonkrug mit eigenem zerbrochenen Stand, gleiche Knotennamen. |

Angelehnt an Angenommenes: Fass (Form, Bretter, Reifen, Brandzeichen) und Kerze aus Paket 1, Sockel und Gewand der
Trauernden aus Paket 2, Trümmer-Bausteine aus #1418.

## Motiv mit und ohne (Regel 37)

Kein Stück trägt sich über ein neues gemaltes Motiv: Das Brandzeichen kommt vom angenommenen Fass, das Buch der Statue
ist ein Körper. Darum keine Variante ohne.

## Besser als bisher, als Nächstes

- Besser als Paket 4: erst Auflage und Zone gemessen (`truemmer_pruefen.py` auch für heile Bodenstücke), dann
  angesehen; das fand eine schwebende Kerze und 18 schwebende Fassteile, die kein Bild klar zeigte.
- Als Nächstes: Bruchstücke so entwerfen, dass sie aus 2 m als das Ding erkennbar bleiben (große helle Innenflächen).

## Offen

- Tonkrug zerbrochen: aus 2 m nur ein kleiner Scherbenhaufen mit hellen Rändern, aus 6 m kaum zu erkennen.
- Fassstapel zerbrochen: liest als Bretterhaufen; die Reifen gehen vor dem dunklen Holz unter.
- Schutthaufen: Stein vor Steinwand, im Raum schwach; der Balken trägt die Erkennbarkeit, die Brocken wirken kantig.
- Spinnweben: aus 6 m fast unsichtbar; die Fäden sind Körper und dadurch hart, ohne Durchsicht (das Spiel hat keinen
  Alpha-Test für Modelle). Die Schleier lesen aus der Nähe eher als Tuch.
- Laterne und Kerzenständer: dunkles Eisen vor dunkler Decke bzw. Wand; ohne Flamme und Licht zurückhaltend.
- Kerzengruppe: 40 cm hoch, aus 6 m ein kleiner heller Fleck.
- Alle Helligkeits-Urteile stehen unter Vorbehalt des Raumlichts; geprüft ist nur der Nachbau.
