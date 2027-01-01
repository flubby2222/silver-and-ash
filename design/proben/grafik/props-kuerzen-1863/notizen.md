# Props-Paket 4 gekürzt (#1863): Kamin, Karren, Kronleuchter, Regal, Bücherstapel

Probestücke außerhalb des Spiels. **Alle Bilder sind ein Nachbau in Blender** (854 × 480, 70° senkrecht, Augen 1,6 m,
Nebel und Punktmuster wie im Spiel), kein Spielbild. Eingebaut ist nichts; der Einbau kommt nach dem Urteil des Menschen.

## Erzeugen

    python tools/blender-start.py --temp tmp/t design/proben/grafik/props-kuerzen-1863/kuerzen.py

Schreibt nach `modell/`. Vorlage sind die Erzeuger in `../props-paket4-1516/props.py`: gleiche Maße, Knoten,
Ansatzpunkte, Maler und Palette. Der Vergleich mit den abgenommenen Stücken steht in `bilder.py` (Aufruf im Kopf der Datei).

## Dreiecke

| Stück | abgenommen | gekürzt | Richtwert |
|---|---:|---:|---:|
| Kamin | 834 | 398 | 400 |
| Karren | 976 | 396 | 400 |
| Karren angeschlagen | 1052 | 394 | 400 |
| Karren zerbrochen | 1044 | 524 | 600 |
| Kronleuchter | 964 | 398 | 400 |
| Regal | 796 | 394 | 400 |
| Regal angeschlagen | 880 | 398 | 400 |
| Regal zerbrochen | 492 | 386 | 600 |
| Bücherstapel | 484 | 392 | 400 |
| Bücherstapel zerbrochen | gab es nicht | 322 | 600 |

Die fünf heilen Stücke zusammen: 4054 vorher, 1978 jetzt.

## Wo gespart ist

- **Kamin:** Front und Feuernische sind ein Körper, der Bogenstein ist gemalt, die Wandseite ist glatt und einfarbig.
- **Karren:** Radreifen als schräges Band mit 12 Feldern, Speichen und Rungen aus je 4 Dreiecken (`tetrastab`), der Kasten
  ist ein Trog statt einzelner Bretter, die Deichseln sind gerade.
- **Kronleuchter:** weniger Ecken an Kerzen, Tropfschalen und Kettengliedern; Zahl und Ort der Kerzen sind gleich.
- **Regal:** Krüge und Flaschen sind hinten flach, stehende Bücher laufen hinten spitz zu, die fünf Schriftrollen sind ein
  Körper, zwei dünne Bände nebeneinander sind ein Körper mit gemalter Fuge.
- **Bücherstapel:** bei sieben der elf liegenden Bände ist der untere Deckel auf den Block gemalt.

Jeder Körper ist weiter rundum geschlossen (Art Bible, Regel 21).

## Geprüft

- Zweimal gebaut, alle Dateien gleich. `check_closed.py`: 0 offene Kanten an allen zehn Modellen.
- `textur_pruefen.py` mit der Palette aus Paket 4, höchstens 32 Farben: zehnmal OK. Texeldichte im Median 45 bis 65 px/m.
- `truemmer_pruefen.py`: an den fünf beschädigten Zuständen schwebt nichts, nichts ragt über die Maße des heilen Stücks.
- `ebenen_pruefen.py`: kein Flimmern, außer an der Wandseite des Kamins. Die war auch in der abgenommenen Fassung so und
  steht an der Wand.

## Bilder

In `blaetter/`: je Stück und Zustand ein Blatt (links abgenommen, rechts gekürzt, aus 2 m und 5 m), `ansicht_*.png` mit den
Blickwinkeln, `uebersicht.png`, `bestand.png` (neben Stücken aus dem Spiel) und `texturen.png`.

## Offen für den Einbau

- Kein Stück bringt ein eigenes Leuchten mit. Flammen und Glut brauchen die Ansatzpunkte `anchor_fire` und
  `anchor_flame_0` bis `_7`; sie sitzen wie in der Vorlage (Regel 47).
- Der Kronleuchter hängt 1,62 m tief und braucht Räume ab 3,8 m Höhe.
