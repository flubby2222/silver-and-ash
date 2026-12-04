# Messwerte Runde 17 (Issue #907)

Alle Stücke sind Doppelläufe (Ausgabe 2 x 96 s). c0 = Nachbau von r15-c im selben Cache (Gegenprobe, nicht abgegeben).

| Stück | Tick vs r15-c | LUFS | Spitze dBFS | Mittel dBFS | Korrelation | Mono-Summe |
|---|---|---|---|---|---|---|
| hub-r17-a-2x.ogg | +6 dB | -23,09 | -6,46 | -24,03 | 0,841 | -0,44 dB |
| hub-r17-b-2x.ogg | +8 dB | -23,09 | -6,66 | -24,05 | 0,844 | -0,44 dB |
| c0 (Nachbau) | 0 | -23,09 | -6,35 | -23,99 | 0,838 | -0,46 dB |
| runde15/hub-r15-c-2x.ogg | 0 | -23,10 | -6,35 | -24,01 | 0,838 | -0,47 dB |

Bänder (RMS dBFS; unter 60 / 60-150 / 150-500 / 500-2000 / 2-6k / über 6k): a -30,4 / -27,7 / -28,9 / -39,1 / -60,0 / -68,0; b -30,5 / -27,8 / -28,8 / -39,1 / -60,1 / -68,1; r15-c -30,3 / -27,6 / -29,1 / -39,2 / -60,0 / -67,8.

## Abstand zur Chorfläche (Fensterpegel vor der Kette)

| Instrument | r9-b | r15-c (c0) | r17-a | r17-b |
|---|---|---|---|---|
| Snare / Tick | -11,5 | -17,5 | -11,5 | -9,5 |
| Toms | -11,7 | -11,7 | -11,7 | -11,7 |
| Kick | -1,4 | -1,4 | -1,4 | -1,4 |
| Hi-Hat | -28,9 | -28,9 | -28,9 | -28,9 |
| Bass / Glocke / Motiv | -0,7 / -3,1 / -5,6 | gleich | gleich | gleich |

## Kette (je Stück)

| | c0 | a | b |
|---|---|---|---|
| Snare-Spur an den Tick-Fenstern dBFS | -30,26 | -24,26 | -22,26 |
| Bus-Kompressor am Tick dB | 0,01 | 0,22 | 0,53 |
| Bus-Trimm dB | +1,52 | +1,43 | +1,42 |
| Änderung am Tick durch den Bus dB | +1,50 | +1,21 | +0,89 |
| Wirkliche Änderung gegenüber c0 dB | 0 | +5,71 | +7,39 |
| Bett-Duck höchstens / 95 % / Mittel dB, Zeitanteil | 3,8 / 0,3 / 1,2, 4 % | 3,8 / 1,0 / 1,5, 7 % | 3,6 / 1,0 / 1,6, 7 % |
| Bass-Duck höchstens dB | 3,1 | 3,1 | 3,1 |
| Schlagwerk-Bus höchstens / 95 % / Mittel dB | 3,5 / 2,5 / 1,8 | 3,5 / 2,5 / 1,8 | 3,5 / 2,5 / 1,6 |
| Lautheit vor Nachregelung LUFS, Nachregelung dB | -23,10, 0,00 | -23,06, -0,04 | -23,04, -0,06 |
| Naht | ok | ok | ok |

Benutzte Mischpegel (R.MIX, einmal gesetzt, je Stück gleich): bell -6,0, choir -1,0, bass -11,0, drums -1,8 (Korrektur 0,00 dB), motiv -10,0.

Spektrogramme: `spektrogramme/hub-r17-a-2x.png`, `spektrogramme/hub-r17-b-2x.png`.
