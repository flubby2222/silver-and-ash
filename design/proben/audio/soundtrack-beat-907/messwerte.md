# Messwerte Runde 15 (Issue #907)

Werkzeug: `messen_r14.py` (ffmpeg: loudnorm, astats, Bandfilter), Klangmessung in `bauen_r15.py --klang`. Doppelläufe, ganze Datei. Lautheit der gebauten Stücke gegen `runde14/hub-r14-9b-mix-2x.ogg` (-23.12 LUFS) gestellt. Nachregelung je Stück: a -0.06 dB, b -0.25 dB, c -0.02 dB, d -0.25 dB, ohne -0.28 dB. Nähte aller fünf: ok.

| Datei | LUFS | Mono-Summe LUFS | Spitze dBFS | RMS dBFS | Korrelation | unter 150 Hz | Seite/Mitte dB |
|---|---|---|---|---|---|---|---|
| `runde14/hub-r14-9b-mix-2x.ogg` (Vergleich) | -23.12 | -23.57 | -6.61 | -24.08 | 0.841 | 0.893 | -10.6 |
| `hub-r15-a-2x.ogg` | -23.11 | -23.56 | -6.59 | -24.05 | 0.841 | 0.893 | -10.6 |
| `hub-r15-b-2x.ogg` | -23.11 | -23.53 | -5.92 | -24.24 | 0.842 | 0.887 | -10.6 |
| `hub-r15-c-2x.ogg` | -23.10 | -23.57 | -6.35 | -24.01 | 0.838 | 0.893 | -10.6 |
| `hub-r15-d-2x.ogg` | -23.11 | -23.53 | -5.94 | -24.24 | 0.841 | 0.887 | -10.6 |
| `hub-r15-ohne-2x.ogg` | -23.11 | -23.49 | -5.67 | -24.27 | 0.860 | 0.905 | -11.1 |

Band-Energie (RMS dBFS):

| Datei | <60 Hz | 60-150 | 150-500 | 500-2k | 2-6 kHz | >6 kHz |
|---|---|---|---|---|---|---|
| r14-9b (Vergleich) | -30.5 | -27.8 | -29.0 | -38.9 | -52.1 | -57.6 |
| r15-a | -30.5 | -27.7 | -28.9 | -39.1 | -60.0 | -68.0 |
| r15-b | -31.5 | -27.8 | -28.8 | -38.4 | -58.6 | -67.5 |
| r15-c | -30.3 | -27.6 | -29.1 | -39.2 | -60.0 | -67.8 |
| r15-d | -31.5 | -27.8 | -28.8 | -38.4 | -59.4 | -67.5 |
| r15-ohne | -31.4 | -27.6 | -29.2 | -39.2 | -59.9 | -67.6 |

Auffällig: Alle fünf Stücke haben über 2 kHz 6 bis 10 dB weniger Energie als r14-9b, weil das Rauschen von Snare und Geisterschlag fehlt. Unter 2 kHz bleiben die Bänder innerhalb 1 dB (b und d: Band unter 60 Hz 1 dB tiefer, durch den Lautheitsabgleich).

## Schlagwerk und Kette

Abgleich je Stimme auf den Effektivwert der alten Stimme (Faktor Snare / Geisterschlag): a 0.565 / 0.628, b 0.574 / 0.598, c 0.395 / 0.405, d 0.326 / 0.354. Spitze Schlagwerk r9-b 1.3207, mit Ersatz 1.3208 bis 1.3226 (Korrektur MIX drums höchstens +0.01 dB); "ohne" 1.3212 (+0.00 dB).

Duck des Betts (Snare, Geisterschlag, Toms; Schwelle 0.25):

| Stück | höchstens dB | 95-%-Wert dB | Mittel dB | Anteil der Zeit |
|---|---|---|---|---|
| r14-9b (Vergleich) | 3.6 | 0.7 | 1.2 | 6 % |
| a | 3.8 | 0.8 | 1.2 | 7 % |
| b | 3.3 | 0.5 | 1.0 | 5 % |
| c | 3.8 | 0.3 | 1.2 | 4 % |
| d | 3.8 | 1.0 | 1.2 | 8 % |
| ohne (nur Toms als Auslöser) | 3.8 | 0.0 | 1.5 | 3 % |

Bass-Duck (Kick): in allen Stücken höchstens 3.1 dB, bei "ohne" 2.9 dB, 95-%-Wert 1.7 dB, Mittel 1.8 dB in 10 % der Zeit (gleich). Kompressor auf dem Schlagwerk-Bus (Schwelle -10 dB unter Spitze, Ratio 2): höchstens 3.5 dB in allen; 95-%-Wert a 2.2, b 2.3, c 2.5, d 2.2, ohne 2.5 dB (r14-9b 2.3); Mittel überall 1.8 dB. Trimm des Schlagwerk-Busses (Fensterpegel): a +1.41, b +1.41, c +1.52, d +1.41, ohne +1.56 dB.

Das Bett wird also bei "ohne" nur selten und nur von den Toms abgesenkt (97 % der Zeit bleibt das Bett unberührt); der Bus-Kompressor arbeitet gleich stark (Kicks und Toms bestimmen ihn). Bett-Duck bei c: seltener (4 %), weil der Tick kurz ist.

## Klangmessung der Stimmen (trocken, einzeln)

Raster 200 Stufen 40 bis 8000 Hz (Goertzel), Hüllkurve in 2-ms-Fenstern, Flachheit = geometrisches durch arithmetisches Mittel der Leistung zwischen 100 und 6000 Hz (0 = reiner Ton, 1 = Rauschen).

| Klang | Länge ms | Spitze dBFS | Crest dB | Anstieg ms | -20 dB nach ms | -40 dB nach ms | Schwerpunkt Hz | Spitze im Spektrum Hz | Energie 200-270 Hz | Anteil über 3 kHz | Flachheit |
|---|---|---|---|---|---|---|---|---|---|---|---|
| r9-b Snare | 400 | -4.8 | 16.1 | 6 | 68 | 138 | 285 | 238 | 82 % | 0.42 % | 0.048 |
| r13-a Snare | 400 | -1.2 | 16.8 | 2 | 74 | 144 | 269 | 238 | 72 % | 0.00 % | 0.003 |
| r13-b Snare | 400 | -1.1 | 16.0 | 2 | 66 | 126 | 370 | 238 | 78 % | 0.67 % | 0.110 |
| r15-a Snare | 450 | -6.8 | 14.6 | 12 | 122 | 250 | 236 | 238 | 98 % | 0.00 % | 0.000 |
| r15-b Snare | 350 | -5.4 | 14.8 | 2 | 96 | 194 | 253 | 238 | 88 % | 0.00 % | 0.001 |
| r15-c Snare | 40 | -9.6 | 7.2 | 16 | 16 | 18 | 234 | 238 | 99 % | 0.00 % | 0.000 |
| r15-d Snare | 450 | -5.4 | 15.9 | 8 | 116 | 320 | 267 | 238 | 75 % | 0.00 % | 0.000 |
| r9-b Geisterschlag | 200 | -5.0 | 15.1 | 6 | 46 | 102 | 286 | 238 | 79 % | 0.41 % | 0.051 |
| r13-a Geisterschlag | 200 | -1.8 | 15.6 | 2 | 50 | 98 | 276 | 251 | 63 % | 0.00 % | 0.004 |
| r13-b Geisterschlag | 200 | -1.5 | 14.7 | 2 | 48 | 92 | 432 | 238 | 69 % | 1.08 % | 0.168 |
| r15-a Geisterschlag | 300 | -7.7 | 14.1 | 12 | 88 | 168 | 237 | 238 | 97 % | 0.00 % | 0.000 |
| r15-b Geisterschlag | 250 | -6.3 | 14.7 | 2 | 66 | 134 | 254 | 238 | 86 % | 0.00 % | 0.001 |
| r15-c Geisterschlag | 30 | -10.6 | 7.3 | 10 | 14 | nan (nie 40 dB erreicht) | 233 | 238 | 92 % | 0.00 % | 0.000 |
| r15-d Geisterschlag | 300 | -6.1 | 15.7 | 8 | 80 | 226 | 268 | 238 | 74 % | 0.00 % | 0.000 |

Die Spitze im Spektrum liegt wegen des Rasters bei 238 Hz (Soll 235 Hz); alle vier haben ihren Grundton bei 235 Hz.

Die Spitzenpegel dieser Tabelle sind die der Stimmen im Kit (nach Effektivwert-Abgleich), nicht die der Einzelproben-Dateien.

## Einzelproben (`einzelproben-r15/`)

Trocken, ohne Hall, jede Stimme einzeln auf Spitze -3 dBFS gebracht (die Lautstärkeunterschiede zwischen den Fassungen sind in diesen Dateien also aufgehoben), mono, 50 ms Stille am Ende. `sammel-a-bis-d.ogg`: je Fassung Snare, Geisterschlag, Snare mit 0,7 s Pause, zwischen den Fassungen 0,8 s Pause. Im Stück liegt über jeder Stimme der Hall des Schlagwerks (`R.DRUM_SEND` 0,10).
