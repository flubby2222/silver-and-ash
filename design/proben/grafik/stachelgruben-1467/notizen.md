# Probestück Stachelgrube und Brücken (#1467)

Nur Probestück: nichts eingebaut, kein PR. Alle Bilder sind in Blender nachgestellt (Licht je Fläche, Laterne, Nebel, 15 Bit und
Punktmuster wie im Spiel), **keine Spielbilder**.

## Was zur Wahl steht

| Wahl | Fassungen | Empfehlung |
|---|---|---|
| Stacheln | A Eisenspieße (gerades Raster, helle Klingen) / B Pfähle (schief, mit oder ohne Knochen) | **A**: die hellen Spitzen im Raster lesen auch aus 9 m als Falle; die dunklen Pfähle verschwinden dort fast. B erzählt mehr und passt als zweite Spielart in alte Räume. |
| Brücke | Stein (Segmentbogen) / Holz (Sprengwerk) | **Stein**: passt zum Mauerwerk, die hellen Bordsteine zeigen den Weg auch aus der Ferne, und sie kommt ganz mit der Hauptpalette aus. |

## Maße (Raster 2 x 2 m je Zelle)

| Was | Maß |
|---|---|
| Grubentiefe | 1,0 m (wie `LevelParser.PitFloorHeight`, Sprung 1,3 m reicht hinaus) |
| Randstein | 31 cm in die Nachbarzelle, 6 cm über dem Levelboden, helle Außenkante |
| Grubenwand | 6 cm hinter der Kante (Schattenfuge), nach unten dunkler |
| Eisenspieße | 25 je Zelle, 0,90 bis 0,97 m hoch, Spitzen unter Bodenhöhe |
| Pfähle | 16 je Zelle (15 mit Knochen), 0,74 bis 0,96 m, 4 bis 18 Grad geneigt |
| Brücken | 2 m breit, 4 m Spannweite (zwei Grubenzellen), Belag bündig mit dem Randstein |
| Unter den Brücken | Sohle ohne Stacheln (`grube_boden_leer`): sonst stächen sie durch Bogen und Sprengwerk; lichte Höhe 0,87 m, dort kommt niemand durch |

## Dreiecke und Texturen

| Teil | Dreiecke | Textur |
|---|---:|---|
| `grube_rand` (2 m Kante) | 136 | 256 x 72 |
| `grube_ecke` | 52 | 24 x 288 |
| `grube_boden_eisen` | 422 | 168 x 152 |
| `grube_boden_pfaehle` (mit Knochen) | 916 | 144 x 352 |
| `grube_boden_pfaehle_ohne` | 324 | 152 x 280 |
| `grube_boden_leer` | 112 | 136 x 168 |
| `bruecke_stein_4` | 676 | 424 x 192 |
| `bruecke_holz_4` | 972 | 416 x 240 |

Alle 64 Pixel je Meter (`tools/models/texeldichte.py`, Median). Die Halle der Bilder (Graben 12 x 4 m, beide Brücken) hat rund
8100 Dreiecke.

**Farben:** Stein-Teile nur Hauptpalette. Dazu die in #1401 angenommenen Reihen „Tür Holz" und „Eisen mitte", zwei
Schnittholz-Töne (129, 107, 87) und (157, 136, 111) und die Klingen als Silber wie im HUD (Reihe Eisen 6 und 7 zu 80 % nach
Grau entsättigt). **Vor einem Einbau in die Palette aufnehmen.** Kein Rot, keine Stufenfarben.

## Prüfungen

- `tools/models/check_closed.py`: alle acht Modelle geschlossen, 0 offene Kanten.
- `tools/models/anschluss_pruefen.py` mit `grube_szenen.py`, Szene `halle`: 0 Flimmerflächen, nichts hängt in der Luft, keine
  Teile ineinander; die drei Gegenproben (Rand angehoben, Sohle verschoben, Brücke abgesenkt) werden erkannt.
- Dieselbe Flimmerprüfung je Modell (jeder Körper gegen jeden): 0. Der Prüfer selbst vergleicht nur verschiedene Teile.

## Bilder

`abnahme.png` (Spielersicht, beide Arten, beide Brücken), `raum.png` (4 m), `neunmeter.png` (9 m, unten vergrößert), `rand.png`,
`bruecken_oben.png`, `bruecken_grube.png`, `ansichten.png` (vorn, Seite, hinten, schräg oben), `vergleich.png` (neben Modellen
aus dem Spiel), `schattierung.png` (ohne/mit), `texturen.png`.

## Schwächen

1. **9 m ist knapp:** Die Grube ist dort nur etwa 20 Pixel hoch (flacher Blick). Randlinie und Eisenspitzen sind zu sehen, die
   Pfähle kaum. Mehr ginge nur mit etwas, das aus dem Boden ragt, oder mit eigenem Licht.
2. **Keine Innenecke:** Nur rechteckige Gruben. L-Formen oder Inseln brauchen ein eigenes Stück, sonst liegen Randsteine
   übereinander.
3. **Nur ein Brückenmaß** (2 x 4 m); andere Grabenbreiten brauchen eigene Stücke.
4. Die Steinbrücke sieht beim Betreten fast aus wie Boden mit Bordsteinen; den Bogen sieht man nur von der Seite und aus der
   Grube.
5. Vier Farbgruppen stehen noch nicht in der Hauptpalette (siehe oben).
6. Die Pfahl-Sohle mit Knochen ist mit 916 Dreiecken teuer; nur vereinzelt setzen.
7. Nichts davon ist im Spiel geprüft (Fackeln, HUD, Bewegung).
8. Kein Treffer-Bild und keine Bewegung: Die Stacheln stehen still.

## Was ein Einbau in `Core` bräuchte

- **Grube:** das Zeichen `_` gibt es schon (1 m tief). Neu: Schaden in Takten, solange ein Spieler auf der Sohle einer
  Stachelzelle steht (Höhe und Takt in `assets/balance.json`), Ereignis für Klang und Treffer-Anzeige.
- **Herauskommen:** Sprung (1,3 m) über 1,0 m Tiefe und 6 cm Rand geht. Ob Dash allein hinausträgt, klärt #1420.
- **Brücke:** Weil unter ihr niemand durchkommt, genügt `Core` eine normale Bodenzelle auf Höhe 0; Grube und Brücke darunter
  zeichnet nur `Game`. Die Emporen-Technik (#1406) wäre erst für begehbare Räume unter Brücken nötig.
- **Gegner:** Gruben meiden, Brücken als Weg (#535, #1407). Offen: Nehmen Gegner in den Stacheln Schaden?
- **Darstellung:** Ränder je Kante, Ecken je Grubenecke, Sohlen je Zelle; die Wände der Grubenzellen zeichnet dann nicht mehr
  der Level-Renderer.

## Gegenüber dem letzten Stück

- Besser: Die Lesbarkeit ist an 9-m-Ausschnitten mehrerer Fassungen nebeneinander entschieden (Randstein 3 oder 6 cm, Tonwert der
  Spitzen), nicht nach Gefühl.
- Als Nächstes: Lesbarkeit auf 9 m schon beim Entwurf über Silhouette und Höhe planen und die Innenecke mitbauen.
