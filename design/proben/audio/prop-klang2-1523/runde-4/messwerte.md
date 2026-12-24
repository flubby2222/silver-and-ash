# Hörprobe #1523, Runde 4: Gittertür auf die Ticks der Öffnungsbewegung (Fassung A)

Urteil zur Runde 3: „länge des quitschens sollte an die öffnungsanimation angepasst sein.“ **Alles ungehört:** nur gemessen. Bauen: `bauen.py`, `messen.py`, `film.py`.

Schloss und Anschlag sind für A und B dieselbe Datei; A und B unterscheiden sich nur im Verlauf des Quietschens. A: Tonhöhe 420–585 Hz, Pegel schnell da. B: knarrt tief an (240 Hz), zieht mit der Geschwindigkeit bis 620 Hz hoch und sackt gegen den Halt wieder ab (rund 500 Hz), Pegel wächst mit.

## Beginn und Ende gegen die Ticks

Tick = Druck auf F + n/60 s. Beginn und Ende: erster und letzter 5-ms-Abschnitt über (lautester Abschnitt − 30 dB). Ablage = Tick, an dem das Spiel die Datei auslöst.

| Datei | Ablage | Länge Ticks | Beginn Tick (Soll) | Ende Tick (Soll) |
|---|---|---|---|---|
| `gitter-schloss.wav` | 6 | 39.0 | 6.0 (6) | 41.3 (42) |
| `gitter-quietschen-a.wav` | 42 | 80.0 | 42.3 (42) | 122.0 (122) |
| `gitter-quietschen-b.wav` | 42 | 80.0 | 42.2 (42) | 122.0 (122) |
| `gitter-anschlag.wav` | 122 | 25.0 | 122.0 (122) | 142.2 (142) |

Einzelne Schläge darin (Tick des stärksten Pegelsprungs, gesucht ±4 Ticks um das Soll):

| Ereignis | Soll | gemessen | Sprung dB |
|---|---|---|---|
| Riegel schlägt an | 26 | 26.0 | 22 |
| Schloss fällt auf den Boden | 36 | 36.0 | 55 |
| zweiter, leiser Anschlag | 134 | 134.0 | 17 |

Zweiter Anschlag 7 dB leiser als der erste (RMS der ersten 100 ms je Schlag).

## Folgt das Quietschen der Geschwindigkeit?

Je Tick von 43 bis 120: Pegel (RMS, dB) und Grundfrequenz (46-ms-Fenster) gegen die Geschwindigkeit aus `tempo-a.csv`. r = Korrelation (1 = folgt genau).

| Fassung | r Pegel | r Tonhöhe | Pegel Tick 43–50 / 66–90 / 105–120 dBFS | Grundton Hz bei Tick 46 / 54 / 66 / 90 / 118 |
|---|---|---|---|---|
| A | 0.92 | 1.00 | -28 / -19 / -20 | 432 / 501 / 588 / 573 / 565 |
| B | 0.97 | 0.94 | -33 / -19 / -20 | 242 / 337 / 621 / 573 / 513 |

Mittlerer Unterschied der 10-ms-Hüllkurven A gegen B: 1.8 dB.

## Klangfarbe gegen Runde 3

| Klang | 2–5 kHz % | über 5 kHz % | Schwerpunkt Hz |
|---|---|---|---|
| Runde 3, A1 (nur Quietschen) | 17.3 | 0.0 | 1476 |
| Quietschen A | 17.8 | 0.0 | 1491 |
| Quietschen B | 16.2 | 0.0 | 1433 |

## Pegel gegen die angenommenen Klänge aus #1458

Lautestes 100-ms-Fenster, ungedämpft (im Spiel und im Film alles mit Faktor 0,7).

| Klang | Länge s | Spitze dBFS | Fenster dBFS | letzte 50 ms dBFS |
|---|---|---|---|---|
| Schloss | 0.65 | -3.2 | -19.4 | -54 |
| Quietschen A | 1.33 | -6.3 | -18.3 | -8 |
| Quietschen B | 1.33 | -6.7 | -18.3 | -9 |
| Anschlag | 0.42 | -6.8 | -19.9 | -54 |
| Mischung A | 2.50 | -3.2 | -18.3 | -200 |
| Mischung B | 2.50 | -3.2 | -18.3 | -200 |
| #1458 Urne (`ton-1`) | 0.82 | -5.8 | -16.0 | -84 |
| #1458 Fass (`holz-gross-1`) | 0.98 | -4.2 | -14.7 | -200 |
| #1458 Eimer/Stuhl (`holz-klein-1`) | 0.67 | -4.8 | -17.5 | -62 |
| #1458 Kürbis (`weich-1`) | 0.83 | -5.8 | -16.5 | -73 |

Das Quietschen endet absichtlich ohne stillen Ausklang (Regel 7): Der Flügel wird im Tick 122 hart angehalten, die Datei blendet in den letzten 24 ms aus, der Anschlag setzt im selben Tick ein.

## Spektrogramme

Links Mischung A, rechts Mischung B (Zeitachse 2,5 s ab Tick 0).

![Spektrogramme](spektrogramme.png)

## Film

`hoerprobe-gittertuer-r4.mp4`, 22.3 s. Bild: `spielersicht-echtzeit.mp4` aus #1539, linke Hälfte (Bewegung A). Die Tick-Anzeige oben ist neu beschriftet (Klang A/B statt Bewegung A).

| ab s | Stelle |
|---|---|
| 1.70 | Klang A, 1. Mal (Tick 0) |
| 5.65 | Klang A, 2. Mal (Tick 0) |
| 11.10 | Klang B, 1. Mal (Tick 0) |
| 15.05 | Klang B, 2. Mal (Tick 0) |
| 19.30 | Vergleich Urne, 1. Mal |
| 20.80 | Vergleich Urne, 2. Mal |

Im fertigen Film nachgemessen (Tick ab dem Druck auf F im Bild; Schloss: erster Ton über −45 dBFS, sonst stärkster Pegelsprung):

| Stelle | Schloss (6) | Riegel (26) | Boden (36) | Anschlag (122) | zweiter (134) |
|---|---|---|---|---|---|
| Klang A, 1. Mal | 5.9 | 26.0 | 36.0 | 122.0 | 134.0 |
| Klang A, 2. Mal | 5.9 | 26.0 | 36.0 | 122.0 | 134.0 |
| Klang B, 1. Mal | 5.9 | 26.0 | 35.9 | 122.0 | 134.0 |
| Klang B, 2. Mal | 5.9 | 26.0 | 36.0 | 122.0 | 134.0 |

Schwarze Abschnitte: 0. Spuren: h264,yuv420p und aac. Spitze der Tonspur -6.3 dBFS.
