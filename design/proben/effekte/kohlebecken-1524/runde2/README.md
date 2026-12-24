# Kohlebecken, Runde 2 (#1524): Fassung A mit aufliegenden Kohlen und neuer Glut

Urteil zu Runde 1: „Wir nehmen A. Die Textur müsste aber nochmal überarbeitet werden. da schwebt glut in der luft.“
Alles Probe, nichts davon ist im Spiel. „alt“ ist in allen Bildern Fassung A aus Runde 1, „neu“ diese Runde.

## Dateien

| Datei | Inhalt |
|---|---|
| `vergleich_2m.mp4`, `vergleich_8m.mp4` | alt neben neu, 6 s |
| `clip_2m.gif`, `streifen_neu.png` | eine Schleife als GIF; 10 Bilder aus 1 s (oben 2 m, unten 8 m) |
| `nah.png` | die Glut aus etwa 1,3 m |
| `seite.png`, `vergleich_seite.mp4` | von der Seite im Spiel |
| `seite_schnitt.png`, `auflage.txt` | Schnitt ohne Schale und Messung der Auflage (alt: grün = ohne Auflage) |
| `ghul.png`, `vergleich_ghul.mp4` | mit einem Ghul davor |
| `messwerte.txt` | Ausgabe der Probe und Zählungen im Bild |
| `modell/` | neues `kohlebecken.glb/png`, Flammen- und Funkenpunkte, Kennzahlen |

Neu erzeugen: `python -I erzeugen.py` (braucht den Probe-Code dieses Branchs, den Commit `59d0be7f` aus Props-Paket 2, Blender, .NET, ffmpeg).
`glut.py` färbt, `kohlen.py` baut Modell und Texturen, `pruefen.py` misst die Auflage.

## Was geändert ist

- **Kohlen:** Schale und Gestell sind unverändert (dieselbe Funktion aus Props-Paket 2). Das Glutbett hat 13 eckige
  Brocken, die nacheinander herabgelassen werden, bis sie aufsetzen, und dann 30 % ihres Radius einsinken.
  Messung: alt 7 von 11 Stücken ohne Auflage (Luft bis 23 mm), **neu 0 von 14**; eingesunken 13 bis 28 mm. Gegenprobe:
  ein um 6 cm angehobener Brocken wird gemeldet.
- **Glut:** schwarze Kruste mit eingebackenem Oberlicht und wenig Asche; Rot-Orange nur in den Fugen (abhängig vom Abstand
  zur Nachbarkohle), an Unterkanten und im Bett; heller Kern auf 9 % der Kohle-Texel. Flecken aus Raumrauschen statt
  Zellgrenzen, keine Streifen. Schlitze und Innenwand der Schale in denselben Tönen. 16 Bilder, 2 s (120 Ticks).
- **Flammen und Funken:** Flammenfüße in Lücken zwischen den Brocken, 12 mm unter der Glut; ein Fünftel größer, weil sie
  tiefer beginnen. Funken starten auf der Glut, steigen halb so hoch und enden orange statt Gold.
- **Flackern:** Lichtfaktor 0,79 bis 1,22 (vorher 0,89 bis 1,11), 8 statt 10 Schritte je 2 s (15 Ticks je Schritt).

## Messwerte

| | alt | neu |
|---|---|---|
| Lichtfaktor | 0,89 bis 1,11 | 0,79 bis 1,22 |
| Helligkeit der Wand hinter dem Becken (2 m, 6 s) | 114,6 bis 121,8 | 111,8 bis 124,5 |
| Flammen bei 2 m, Breite x Höhe | 15–31 x 25–51 px | 17–36 x 29–60 px |
| Flammen bei 8 m | 9 x 15 px | 9 x 15 px |
| Funken bei 2 m | 2 x 2–5 px | 2 x 2–5 px |
| Rot-orange Pixel im Becken (2 m, Mittel) | 8 105 | 8 528 |
| Helles Gold im Becken, mit Flammen (Mittel) | 515 | 452 |
| Blutrot (Farbwinkel unter 6 Grad) | 0 | 0 |
| Dreiecke Becken | 398 | 498 |
| Atlas | 256 x 128 | 256 x 256 (Median 73 px/m, 18 Farben) |

## Neue Farbtöne (Vorschlag)

Die Hauptpalette hat kein Orange außer Messing und Gold. Vorschlag Reihe „Glut“, dunkel nach hell:
(48,18,14), (80,24,14), (124,32,12), (172,50,12), (214,80,16), (242,124,30), (255,190,92).
Die Kruste nutzt Rusteisen aus der Prop-Palette.

## Offen und Schwächen

- **Art Bible:** „Feuer und Glut sind Gold und Messing, nicht Rot“ passt nicht mehr; die Regel braucht einen Eintrag.
- (242,124,30) liegt nahe am Beute-Orange „Legendär“ (214,120,40).
- Die Flammen sind weiter Messing-Gelb (Machart der angenommenen Fassung) und wirken über der roten Glut gelber.
- 498 Dreiecke, Richtwert für Requisiten 400. Die Brocken sehen aus der Nähe kantig aus.
- Der Ghul kriecht; er steht vor dem Becken, verdeckt die Schale aber nicht.
- Geprüft sind Einzelbilder, nicht die Wirkung in Bewegung; nur im leeren Testraum, Licht ohne Schattenwurf.
