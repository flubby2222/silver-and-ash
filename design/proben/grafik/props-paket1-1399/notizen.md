# Props Paket 1 (#1399): Probestücke und Prop-Palette, erste Fassung

Vom Menschen am 22.12.2026 angenommen („die Props passen.“, Issue #1399); offen bleiben Kerzenflammen, zerbrochene Zustände und die Helligkeit aus 10 m (mit dem Raumlicht, #1409). Alles außerhalb des Spiels. **Alle Raumbilder sind ein Nachbau in Blender** (Katakomben-Texturen, 854 × 480, ohne Filterung, Nebel, 15-Bit-Punktmuster) und kein Spielbild. Das echte Spielbild wird nachgereicht.

## Erzeugen

    blender --background --python props.py     # modell/*.glb, *.png, kennzahlen.json
    blender --background --python bilder.py    # blaetter/*.png

Bausteine: `tools/models/prop_bausteine.py`. Farbabstände: `tools/palette/farbabstand.py` (gleicher Stand wie auf `chore/stufenfarben-probe-1311`).

## Bilder in `blaetter/`

Alle zeigen den angenommenen Stand und sind mit `bilder.py` in Blender entstanden, keines im Spiel.

| Datei | Inhalt |
|---|---|
| `abnahme.png` | alle acht im Katakomben-Raum (854 × 480, doppelt gezeigt) |
| `abnahme_spielaufloesung.png` | dasselbe Bild in 854 × 480 |
| `groessen.png` | Höhen im selben Maßstab neben dem Jäger |
| `palette.png` | Palette, darunter die verbotenen Farben |
| `bestand.png` | neben Truhe und Brunnen aus dem Spiel |
| `umriss_10m.png` | alle acht aus 10 m |
| `ansicht_<stück>.png` | vorn, Seite, hinten, schräg oben; ohne und mit gebackener Schattierung |

`bilder.py` erzeugt außerdem `spiel_<stück>.png` (2, 4 und 10 m aus Augenhöhe 1,6 m) und `texturen.png` (alle Texturen vierfach). Diese Blätter liegen nur auf dem Arbeits-Branch `chore/props-paket1-1399`.

## Palette (`palette.json`)

| Reihe | Art | Stufen (RGB, dunkel nach hell) | Wofür |
|---|---|---|---|
| Altholz | Grund | 22,17,16 · 37,29,23 · 53,42,31 · 71,57,40 · 91,74,51 · 113,94,65 · 134,118,90 · 157,143,114 | Holz |
| Rusteisen | Grund | 20,19,22 · 34,32,35 · 50,47,49 · 69,64,63 · 92,85,80 · 119,111,102 · 148,140,128 | Reifen, Nägel, Ständer |
| Ton | Grund | 42,30,28 · 63,46,39 · 87,66,51 · 112,89,66 · 132,113,91 · 155,138,115 · 178,165,142 | Urne, Krug, Schale |
| Wachsleinen | Grund | 84,74,60 · 115,103,82 · 146,133,106 · 176,163,131 · 204,192,158 · 224,215,185 | Wachs, Papier, Seil |
| Tiefe | Grund | 16,11,20 | Löcher, Brandzeichen |
| Kürbis | Akzent | 34,17,12 · 55,27,13 · 78,39,15 · 101,53,18 · 122,68,22 · 137,80,26 | nur Kürbis |
| Rost | Akzent | 49,32,26 · 72,46,32 · 94,62,40 | Rostflecken, Narben |
| Ranke | Akzent | 28,31,20 · 44,48,28 · 62,66,36 · 83,85,47 · 96,94,60 | Stiel, Blatt |

**Abgrenzung gegen Rot und Stufenfarben:** Bei normalem Sehen liegt jede Stufe mindestens ΔE 16,9 entfernt; unter 18 nur Kürbis 101,53,18 gegen Vampirisch 150,20,30. **Unter simulierter Rot-Grün-Schwäche** liegen mehrere dunkle Braun- und Olivtöne nah an Dunkelrot (bis ΔE 0,8). Das gilt für die Holzreihe der Hauptpalette genauso; die Beutestufen dürfen sich deshalb nie allein über die Farbe unterscheiden.

## Stücke

| Stück | Maße B × H × T (m) | Dreiecke (je Knoten) | Textur | Farben | Drehpunkte (x, y, z) |
|---|---|---|---|---|---|
| Fass | 0,72 × 0,96 × 0,68 | 576 (staves 300, lid 36, hoops 240) | 256 × 128 | 17 | Boden |
| Kürbis | 0,58 × 0,51 × 0,55 | 304 (body 240, stem 64) | 128 × 64 | 15 | stem 0 / 0,37 / 0 |
| Kistenstapel | 1,36 × 1,16 × 0,70 | 1000 (crate_1 288, crate_2 412, crate_3 300) | 128 × 128 | 18 | je Kiste an ihrem Fuß |
| Tisch mit Kram | 1,50 × 1,02 × 0,77 (Platte 0,78) | 604 (top 48, frame 156, clutter 400) | 256 × 128 | 30 | top y 0,75; clutter 0,4 / 0,78 / 0 |
| Stuhl | 0,48 × 1,18 × 0,53 | 264 (seat 36, legs 132, back 96) | 128 × 64 | 14 | seat y 0,45; back 0 / 0,45 / −0,18 |
| Eimer | 0,43 × 0,44 × 0,39 | 378 (staves 172, hoops 120, handle 86) | 128 × 64 | 14 | handle y 0,41 |
| Urne | 0,40 × 0,65 × 0,36 | 372 (body 272, lid 100) | 128 × 64 | 10 | lid y 0,555 |
| Kerzenständer | 0,48 × 1,06 × 0,42 | 366 (stand 252, candles 114) | 64 × 64 | 15 | candles y 0,87 |

Ursprung aller Stücke: Mitte unten, y = 0 ist der Boden. Die Texturen entstehen im Skript, Farbe je Texel aus der Palette, Schattierung eingebacken (Verdeckung, Schlagschatten, Lichtkante, dunkler Saum).

## Prüfliste „Prop“

| Nr. | Ergebnis |
|---|---|
| P1 Dreiecke | Grenzen aus dem Issue: Stuhl, Kürbis, Kerzenständer, Urne, Eimer klein (≤ 400); Fass mittel (≤ 600); Tisch und Kistenstapel groß (≤ 1000). Alle erfüllt, der Stapel genau an der Grenze. |
| P2 Textur | `textur_pruefen.py`: alle acht ohne fremde Farbe. `texeldichte.py`: Median 63 bis 75 px/m. Unter 16 Farben: Urne 10, Stuhl und Eimer 14, Kürbis und Kerzenständer 15 (Richtwert). |
| P3 Stein | entfällt, kein Stein. |
| P4 Tür, Geländer | entfällt. |
| P5 Formenlehre | kein Baustein; keine Spitzbögen (Urnenfries als Zackenband). |
| P6 Platten am Rahmen | entfällt. |
| P7 geschlossen | `check_closed.py`: 8 von 8, keine offene Kante. |
| P8 Übergänge | entfällt, kein Anschluss an Bausteine. |
| P9 Umriss | Aus 10 m: Fass, Kisten, Tisch, Stuhl, Urne am Umriss; Kürbis über Form und Farbton, schwach; Eimer und Kerzenständer schwach. |
| P10 Zustände | zerbrochene Dateien erst nach der Abnahme. Knoten dafür sind getrennt: Dauben, Reifen, Deckel; drei Kisten; Platte, Gestell, Kram; Sitz, Beine, Lehne; Dauben, Reifen, Henkel. Urne und Kürbis brauchen für Scherben ein neu geschnittenes Netz unter denselben Knotennamen. |

## Offen und unsicher

- Aus 10 m ist im Nebel alles sehr dunkel; der Kerzenständer braucht die Flammen (Effektdesigner).
- Die Prop-Palette ist brauner und dunkler als die Truhe im Spiel. Ob das gewollt ist, entscheidet das Urteil.
- Der Kürbis (0,51 m hoch) ist groß.
- Deckung: Der Kistenstapel passt in eine 2 × 2-m-Zone, ist mit 1,16 m aber nur Hüft- bis Brustdeckung.

## Runde 3: gekürzt (2026-12-26, Issue #1443)

Urteil des Menschen auf die Tabelle der Dreieckszahlen: „Kürzen“. Aufruf mit `--runde 3`, Ziel ist `assets/models/`. 

| Stück | vorher | jetzt | gespart an |
|---|---:|---:|---|
| Fass | 576 | 396 | Dauben innen glatt (18 statt 28), Reifen als Blechband (40 statt 60) |
| Kistenstapel | 288 + 412 + 300 | 288 + 400 + 300 | Seilbund mit 7 statt 8 Seiten |
| Tisch mit Geschirr | 604 | 400 | jedes Ding ein Körper, Henkel hängt an der Lippe des Krugs |

Die Bruchbewegung im Spiel sucht Teile nach Dreieckszahl und Lage: Krug 112, Spund 20 bleiben fest, das übrige Geschirr hat je Ding eine eigene Zahl.
