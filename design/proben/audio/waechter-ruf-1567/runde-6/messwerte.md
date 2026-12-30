# Messwerte #1567, Runde 6: noch dumpfer

Urteil nach L und M: "waechter noch Dumpfer". Gemessen an den Dateien; gehoert worden ist nichts. Neu bauen:
`python -B bauen.py`, `python -B messen.py`; Film: `python -B film.py ...`.

| Fassung | Aufbau |
|---|---|
| heute | D1, `assets/audio/waechter-ruf.wav` |
| M | Runde 5: Hoehen ab 1800 Hz um 15 dB leiser |
| N | derselbe Gesang: Tiefpass 700 Hz (12 dB je Oktave), unter 260 Hz +2,5 dB, dumpfer Gruftraum |
| P | neu gerechneter Chor: a mit 630/1040 statt 680/1120 Hz, weicher Ansatz, weniger Luft, ohne Saengerformant, tiefe Stimmen vorn; Tiefpass 1400 Hz |

## Klangfarbe und Pegel

Schwerpunkt und Anteile ueber 0 bis 3,0 s. Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7.

| Datei | Schwerpunkt Hz | ueber 500 Hz | ueber 1 kHz | ueber 2 kHz | LUFS Datei | LUFS Spiel | Spitze dBFS | Laenge s |
|---|---|---|---|---|---|---|---|---|
| heute | 383 | 26.4 % | 3.7 % | 0.164 % | -15.9 | -23.0 | -4.2 | 3.40 |
| M | 341 | 21.3 % | 1.8 % | 0.012 % | -15.9 | -23.0 | -4.3 | 3.40 |
| N | 242 | 10.3 % | 0.4 % | 0.000 % | -15.9 | -23.0 | -5.2 | 3.40 |
| P | 260 | 13.0 % | 0.4 % | 0.002 % | -15.9 | -23.0 | -4.4 | 3.40 |

## Bleibt es ein "a"?

Dieselbe Messung wie in Runde 5 fuer alle Dateien. Eichung: a 692/1152, o 483/839, u 336/647 Hz. Fenster = 100 ms ab 2,0 s, bis -70 dBFS.
Die Formanten messen, wo die Resonanzen liegen, nicht wie laut sie sind: Ein Tiefpass verschiebt sie nicht. Darum
steht die Farbe daneben (Pegel 900-1300 Hz minus 250-450 Hz), mit demselben Chor auf reinem "o" als Vergleich.

| Datei | F1/F2 bei 1,9 s | 2,4 s | 2,8 s | Fenster a / o / u | Farbe 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s |
|---|---|---|---|---|---|---|---|
| heute | 694/1136 (a) | 720/1165 (a) | 707/1190 (a) | 23 / 0 / 0 | +1 | -0 | +0 |
| M | 694/1130 (a) | 751/1168 (a) | 716/1186 (a) | 23 / 0 / 0 | -1 | -2 | -1 |
| N | 704/1128 (a) | 729/1151 (a) | 714/1154 (a) | 22 / 0 / 0 | -4 | -5 | -5 |
| P | 722/1122 (a) | 666/1094 (a) | 668/1110 (a) | 23 / 0 / 0 | -5 | -5 | -5 |
| Vergleich: Chor nur "o" | 464/829 (o) | - | 459/823 (o) | 0 / 18 / 0 | -11 | -13 | -10 |

## Kommt der Ruf noch durch?

Wie Runde 5: Waechter 5 m entfernt, Stoerbett aus Katakomben-Musik, Schritten und Klingentreffern; Fenster (0 bis
2,4 s), in denen der Ruf ueber dem Bett liegt, und mittlerer Abstand. Kleine Lautsprecher = nur ueber 200 Hz
(Ruf und Bett), Pegel des Rufs darin gegen heute.

| Datei | ganzes Band | 300-3000 Hz | ueber 200 Hz | Pegel ueber 200 Hz gegen heute |
|---|---|---|---|---|
| heute | 19/24, +5 dB | 22/24, +10 dB | 22/24, +6 dB | +0.0 dB |
| M | 20/24, +5 dB | 22/24, +9 dB | 22/24, +6 dB | -0.1 dB |
| N | 23/24, +6 dB | 22/24, +8 dB | 21/24, +5 dB | -1.2 dB |
| P | 22/24, +6 dB | 22/24, +8 dB | 21/24, +5 dB | -0.9 dB |

Erster Angriff der Ghule (fruehestens 3,0 s): Ghul-Ankuendigung minus Ausklang, 300 bis 3000 Hz, je 0,1 s.

| Datei | 3,0 | 3,1 | 3,2 |
|---|---|---|---|
| heute | +7 | +19 | still |
| M | +8 | +20 | still |
| N | +12 | +27 | still |
| P | +9 | +21 | still |

## Zeitverlauf

Pegel je 0,2 s in dB, bezogen auf das lauteste Stueck der Datei (Anschwellen, Spitze bei 2,0 s, Ausklang).

| Datei | 0.0 | 0.2 | 0.4 | 0.6 | 0.8 | 1.0 | 1.2 | 1.4 | 1.6 | 1.8 | 2.0 | 2.2 | 2.4 | 2.6 | 2.8 | 3.0 | 3.2 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| heute | -10 | -10 | -9 | -7 | -4 | -5 | -2 | -2 | -1 | 0 | -4 | -10 | -16 | -22 | -31 | -44 | - |
| M | -9 | -9 | -9 | -7 | -4 | -4 | -1 | -2 | -1 | 0 | -4 | -10 | -16 | -22 | -31 | -44 | - |
| N | -9 | -8 | -8 | -6 | -3 | -3 | -1 | -1 | -0 | 0 | -4 | -10 | -16 | -22 | -32 | -46 | - |
| P | -9 | -9 | -8 | -6 | -3 | -3 | -1 | -1 | -1 | 0 | -4 | -9 | -16 | -22 | -31 | -44 | - |

## Spektrogramme (heute, M, N, P; bis 2 kHz, je 3,5 s)

![heute, M, N, P](spektrogramme.png)

## Schwaechen

- N und P liegen in der Farbe zwischen dem heutigen "a" und einem "o"-Chor; ob das noch als "a" gehoert wird,
  kann nur der Mensch sagen. Die Formantlagen sind die eines "a".
- Auf kleinen Lautsprechern verlieren N und P Pegel, weil mehr davon tief liegt.
- P ist neu gerechnet: Stimmen und Zufall wie D1, der Klang der einzelnen Kehle ist aber anders.
