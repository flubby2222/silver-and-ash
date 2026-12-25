# Messwerte #1587, Runde 2 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `silber-a-1.wav` | 0.42 | -11.6 | -24.7 | -19.0 | -52.0 | -0.5 | -18.6 | 0.36 | -58 |
| `silber-a-2.wav` | 0.42 | -10.5 | -24.8 | -19.0 | -51.9 | -0.6 | -18.3 | 0.35 | -58 |
| `silber-a-3.wav` | 0.42 | -8.6 | -24.6 | -19.0 | -49.8 | -0.5 | -18.8 | 0.35 | -55 |
| `silber-a2-1.wav` | 0.34 | -4.5 | -24.2 | -19.0 | -25.7 | -0.6 | -19.6 | 0.26 | -58 |
| `silber-a2-2.wav` | 0.34 | -4.7 | -24.2 | -19.0 | -30.3 | -0.5 | -19.0 | 0.25 | -63 |
| `silber-a2-3.wav` | 0.34 | -5.6 | -24.2 | -19.0 | -27.2 | -0.5 | -20.6 | 0.26 | -59 |
| `silber-b-1.wav` | 0.40 | -8.1 | -24.1 | -19.0 | -50.1 | -3.2 | -8.7 | 0.34 | -56 |
| `silber-b-2.wav` | 0.40 | -8.9 | -24.0 | -19.0 | -52.9 | -4.0 | -7.3 | 0.34 | -55 |
| `silber-b-3.wav` | 0.40 | -7.1 | -24.0 | -19.0 | -46.3 | -2.8 | -9.5 | 0.34 | -52 |
| `silber-b2-1.wav` | 0.34 | -4.1 | -24.1 | -19.0 | -25.2 | -2.7 | -9.3 | 0.21 | -63 |
| `silber-b2-2.wav` | 0.34 | -5.8 | -24.1 | -19.0 | -22.5 | -2.4 | -9.1 | 0.25 | -64 |
| `silber-b2-3.wav` | 0.34 | -4.2 | -24.2 | -19.0 | -22.2 | -1.9 | -11.0 | 0.24 | -67 |

**silber-a-1**

![silber-a-1](spektrogramme/silber-a-1.png)

**silber-a-2**

![silber-a-2](spektrogramme/silber-a-2.png)

**silber-a-3**

![silber-a-3](spektrogramme/silber-a-3.png)

**silber-a2-1**

![silber-a2-1](spektrogramme/silber-a2-1.png)

**silber-a2-2**

![silber-a2-2](spektrogramme/silber-a2-2.png)

**silber-a2-3**

![silber-a2-3](spektrogramme/silber-a2-3.png)

**silber-b-1**

![silber-b-1](spektrogramme/silber-b-1.png)

**silber-b-2**

![silber-b-2](spektrogramme/silber-b-2.png)

**silber-b-3**

![silber-b-3](spektrogramme/silber-b-3.png)

**silber-b2-1**

![silber-b2-1](spektrogramme/silber-b2-1.png)

**silber-b2-2**

![silber-b2-2](spektrogramme/silber-b2-2.png)

**silber-b2-3**

![silber-b2-3](spektrogramme/silber-b2-3.png)


## Klangfarbe (je erste Datei)

| Datei | Länge s | <300 Hz | 0,3–1 kHz | 1–3 kHz | >3 kHz | Anschlag >4 kHz | 0,25 s | 0,5 s | 1 s | 2 s | Teiltöne | Spitzigkeit |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `silber-a-1.wav` | 0.42 | -96.4 | -93.5 | -0.0 | -29.7 | -27.8 | -18 | - | - | - | 3 | 1.00 |
| `silber-a2-1.wav` | 0.34 | -68.7 | -21.1 | -0.0 | -36.7 | -26.4 | -34 | - | - | - | 6 | 1.00 |
| `silber-b-1.wav` | 0.40 | -62.7 | -27.1 | -0.3 | -12.4 | -20.9 | -20 | - | - | - | 6 | 0.85 |
| `silber-b2-1.wav` | 0.34 | -37.6 | -10.1 | -0.7 | -12.4 | -21.1 | -35 | - | - | - | 11 | 0.85 |
| `p1-aufheben-silber.wav` | 0.60 | -12.7 | -1.8 | -5.6 | -38.1 | -44.9 | -35 | -55 | - | - | 30 | 0.89 |

## Ursache und Aufbau

Gemessen an Runde 1 (`tools/audio/klanganalyse.py`): A bestand aus 3 Tönen ab 1,3 kHz, darunter fast nichts (0,3–1 kHz -93 dB, erste 20 ms
300–1200 Hz -19 dB): kein Körper, ein hohl singender Einzelton mit 0,13 s Abfall. B hatte einen unharmonischen Ton bei 4,2 kHz, der so lang
klang wie der Grundton, und einen Unterton bei 1,3 kHz, der am längsten klang: blechern und hohl. Keine der beiden lief durch eine
PS1-Kette, und es gibt keinen Kammfilter und keinen Hall in den Dateien.

A2/B2 (`bauen.py`): derselbe Ton und derselbe Aufbau, dazu 11 ms Mitten (430–1580 Hz) und ein Stoß Rauschen bei 1,5 kHz als Masse im
Anschlag (erste 20 ms 300–1200 Hz: A2 -5, B2 -3 dB), dichter Körper aus 8 Teiltönen, Abfall 0,05 statt 0,13 s (B2: 0,055 statt 0,085 s).

Schwächen: Durch die Masse kann das Pling weniger klar wirken als in Runde 1; bei 50 ms Abstand füllen die Mitten die Reihe stärker.
Vorhersage (kein Hörurteil): A2 - "Silbermünze klein und massiv": A2 hat nur 6 Teiltöne, die unharmonischen darunter liegen 21 bis 27 dB
unter dem Grundton und klingen nach 0,03 s ab; B2 hat zwei Anschläge und 24 dB mehr Anteil über 3 kHz, das liegt näher an Blech.
Offen: Unter 1 kHz liegt A2 über die ganze Länge bei -21 dB; die Masse ist nur ein kurzer Schlag am Anfang.

## Film `hoerprobe-silber-r2.mp4`

Spitze der Tonspur -6.2 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.5 | 5.7 | a allein |
| 5.7 | 11.1 | a im Spiel |
| 11.1 | 13.2 | a2 allein |
| 13.2 | 18.6 | a2 im Spiel |
| 18.6 | 20.8 | b allein |
| 20.8 | 26.1 | b im Spiel |
| 26.1 | 28.4 | b2 allein |
| 28.4 | 33.7 | b2 im Spiel |

## Gleichlauf (im fertigen mp4 gemessen)

| neuer Klang | bei s | Ton gegen Sollzeit ms | erster Bildwechsel gegen Soll (Bilder) |
|---|---|---|---|
| a eine | 3.70 | +0.0 | - |
| a Reihe 0 | 4.50 | +0.0 | - |
| a Reihe 1 | 4.55 | +0.0 | - |
| a Reihe 2 | 4.60 | +0.0 | - |
| a Reihe 3 | 4.65 | +0.0 | - |
| a Reihe 4 | 4.70 | +2.9 | - |
| a Reihe 5 | 4.75 | +0.0 | - |
| a Reihe 6 | 4.80 | +0.0 | - |
| a Reihe 7 | 4.85 | +2.9 | - |
| a Reihe 8 | 4.90 | +0.0 | - |
| a Reihe 9 | 4.95 | +0.0 | - |
| a Reihe 10 | 5.00 | +2.9 | - |
| a Reihe 11 | 5.05 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 6.65 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 6.88 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.12 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.35 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.72 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.77 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.82 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.88 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.93 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 7.98 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.03 | +2.9 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.08 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.15 | +9.9 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.20 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.25 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.30 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.35 | +0.0 | - |
| a im Spiel: p1-aufheben-silber.wav | 8.42 | +0.0 | - |
| a2 eine | 11.25 | +0.0 | - |
| a2 Reihe 0 | 12.05 | +0.0 | - |
| a2 Reihe 1 | 12.10 | +0.0 | - |
| a2 Reihe 2 | 12.15 | +0.0 | - |
| a2 Reihe 3 | 12.20 | +0.0 | - |
| a2 Reihe 4 | 12.25 | +0.0 | - |
| a2 Reihe 5 | 12.30 | +0.0 | - |
| a2 Reihe 6 | 12.35 | +0.0 | - |
| a2 Reihe 7 | 12.40 | +0.0 | - |
