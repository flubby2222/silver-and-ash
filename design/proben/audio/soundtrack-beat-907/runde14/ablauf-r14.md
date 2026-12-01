# Runde 14: r9-b und r13-a neu abgemischt (Issue #907)

Auftrag: Nur die Mischung ändern. Klangquellen, Noten, Tempo, Aufbau und Schleife bleiben. Erzeuger: `bauen_r14.py` (je Stück ein Lauf, `--stufen 9b` und `--stufen 13a`).

Dateien (Doppelläufe, gleiche Lautheit wie die unveränderten Stücke):

- `hub-r14-9b-mix-2x.ogg` (Vergleich: `runde9/hub-r9-b-2x.ogg`, -23.13 LUFS)
- `hub-r14-13a-mix-2x.ogg` (Vergleich: `runde13/hub-r13-a-2x.ogg`, -23.12 LUFS)

Beide Stücke bekommen dieselben Griffe mit denselben Zahlen; sie unterscheiden sich nur im Schlagwerk-Kit (Snare und Geisterschlag), wie in r9-b und r13-a. Frequenzen stammen aus `analyse_r14.py` (Goertzel-Messung der Rohspuren). Das ist Messung, kein Hörurteil.

## Handgriffe (je Zeile: was, auf welcher Spur, wie viel)

Vorarbeit: Das Schlagwerk wird als vier Spuren geführt (Kick, Snare mit Geisterschlag, Toms, Hi-Hat) mit denselben Einsätzen, Samen und Jitter; Probe: Summe der Spuren weicht von der alten Schlagwerk-Spur um höchstens 1.7e-16 ab. Gefiltert wird mit ffmpeg auf dreifach gekachelter Schleife (Mitte ausgeschnitten), damit an der Naht nichts anläuft.

1. Kick: Hochpass 28 Hz, Senke 61 Hz (Q 1.5, -3 dB), damit der Grundton des Basses frei wird. Kein Hall.
2. Snare und Geisterschlag: Hochpass 130 Hz (Snare-Körper 241 Hz bleibt).
3. Toms: Hochpass 45 Hz (Töne 63/84 Hz bleiben).
4. Hi-Hat: Hochpass 800 Hz.
5. Bass: Hochpass 30 Hz, Senke 48 Hz (Q 1.5, -3 dB) für den Kick-Grundton (42 bis 49 Hz).
6. Bass: Sidechain-Duck durch die Kick (Schwelle 0.35 der Kick-Spitze, Ratio 1.6, Attack 3 ms, Release 110 ms). Gemessen: höchstens 3.1 dB, 95-%-Wert 1.7 dB, im Mittel 1.8 dB in 10 % der Zeit.
7. Bass: leiser Kompressor (Schwelle -9 dB unter Spitze, Ratio 3, Attack 12 ms, Release 180 ms). Gemessen: höchstens 4.4 dB, im Mittel 1.9 dB.
8. Schlagwerk-Summe (ohne Bass): leiser Kompressor (Schwelle -10 dB unter Spitze, Ratio 2, Attack 15 ms, Release 120 ms). Gemessen: höchstens 3.5 dB, 95-%-Wert 2.3 dB, im Mittel 1.8 dB.
9. Chor: Hochpass 80 Hz; Senke 241 Hz (Q 1.2, -1.5 dB) gegen den Snare-Körper; Senke 340 Hz (Q 0.9, -2 dB) gegen das Motiv (332 Hz).
10. Chor: Seitensignal unter 160 Hz entfernt (tiefer Bereich mono) und insgesamt -2 dB. Korrelation der Spur 0.935 auf 0.664 (die 13-ms-Haas-Verzögerung bleibt, also bleibt der Chor breit).
11. Chor und Glocke: Sidechain-Duck durch Snare, Geisterschlag und Toms (Schwelle 0.25, Ratio 1.6, Attack 2 ms, Release 140 ms). Gemessen am Chor: höchstens 3.6 dB, 95-%-Wert 0.7 dB, im Mittel 1.2 dB in 6 % der Zeit (r13-a: 0.6 dB, 1.3 dB, 5 %).
12. Glocke: Hochpass 80 Hz; Senke 330 Hz (Q 2.5, -4 dB) gegen das Motiv.
13. Motiv: Hochpass 150 Hz; leiser Kompressor (Schwelle -10 dB unter Spitze, Ratio 2, Attack 30 ms, Release 250 ms). Gemessen: höchstens 3.3 dB, im Mittel 1.3 dB. Das Bett wird nicht komprimiert (seine Dynamik sind die Aufbaukurven).
14. Hall: ein Raum (gleiche Hallwerte `K.REVERB`, gleiche Sendepegel: Bett 0.5, Schlagwerk 0.10, Motiv 0.5, Wet 0.7), im Rückweg Hochpass 200 Hz und Tiefpass 5000 Hz. Kick und Bass gehen nicht mehr in den Hall (vorher: Bass trocken, Kick im Schlagwerk-Hall).
15. Stereo: Bass und Kick in der Mitte (wie vorher), Bett unter 160 Hz mono (Griff 10).
16. Pegelabstände (Regeln 18 (2), 19 (2), 22 (3)): Nach den Griffen wird jede Spur im Fenster Takt 14 bis 16 (`B8.FENSTER`) auf den Fensterpegel der unbearbeiteten Spur zurückgestellt. Trimm in dB: Kick +1.67, Snare +0.23 (r9-b +0.24), Toms +0.21, Hi-Hat -0.01, Bass +3.86, Chor +4.0, Glocke +2.34, Motiv +0.56, Schlagwerk-Summe nach Kompressor +1.41. Die Abstände zum Bett bleiben damit die von r9-b (Kick -1.4, Snare -11.5, Toms -11.7, Hi-Hat -28.9, Bass -0.7, Glocke -3.1, Motiv -5.6 dB). Die Pegel im Fenster wurden vor dem Hall und vor der PS1-Kette eingestellt; der Hall und die Kette ändern daran noch etwas, siehe Stem-Pegel unten.
17. Spitzenreserve: Spitze -6.61 dBFS (9b) und -6.58 dBFS (13a), also weit unter der Grenze von -1 dBFS (Regel zum Spitzenpegel). Danach dieselbe PS1-Kette (22 kHz plus ADPCM) wie bisher und Nachregelung auf die Lautheit des unveränderten Stücks (-0.09 dB bei 9b, -0.06 dB bei 13a).

Nicht angefasst: Klangquellen, Noten, Tempo, Takte, Aufbau, Schleifenlänge, Höhenanteil (kein Aufhellen, Regel 24 (2)).

## Vorher und nachher

Alle Zahlen mit `messen_r14.py` (Datei insgesamt, Doppellauf).

| Stück | Lautheit LUFS | Spitze dBFS | Mono-Summe gegen Stereo dB | Korrelation gesamt | Korrelation unter 150 Hz | Seite/Mitte dB |
|---|---|---|---|---|---|---|
| r9-b vorher | -23.13 | -6.11 | -1.20 | 0.610 | 0.683 | -6.2 |
| r14-9b nachher | -23.12 | -6.61 | -0.45 | 0.841 | 0.893 | -10.6 |
| r13-a vorher | -23.12 | -6.02 | -1.20 | 0.610 | 0.682 | -6.2 |
| r14-13a nachher | -23.11 | -6.58 | -0.44 | 0.841 | 0.893 | -10.6 |

Energie je Band (RMS dBFS):

| Stück | <60 Hz | 60-150 | 150-500 | 500-2000 | 2-6 kHz | >6 kHz |
|---|---|---|---|---|---|---|
| r9-b | -29.6 | -27.5 | -29.4 | -39.2 | -53.7 | -59.3 |
| r14-9b | -30.5 | -27.8 | -29.0 | -38.9 | -52.1 | -57.6 |
| r13-a | -29.5 | -27.5 | -29.4 | -39.1 | -60.1 | -69.3 |
| r14-13a | -30.5 | -27.7 | -29.0 | -38.8 | -59.5 | -67.9 |

Pegel je Stem (RMS / Spitze dBFS, Stems mit eigenem Hallanteil):

| Stem | r9-b | r14-9b | r13-a | r14-13a |
|---|---|---|---|---|
| Bett | -27.3 / -13.0 | -27.3 / -12.7 | -27.2 / -13.2 | -27.3 / -12.7 |
| Schlag | -29.2 / -11.1 | -29.5 / -10.2 | -29.1 / -11.1 | -29.4 / -10.0 |
| Bass | -31.1 / -18.2 | -31.6 / -16.2 | -31.1 / -18.4 | -31.6 / -16.2 |
| Motiv | -34.1 / -17.2 | -34.1 / -19.0 | -34.1 / -17.2 | -34.1 / -19.0 |

Abstände der Stem-Pegel zum Bett ändern sich um höchstens 0.5 dB (Bass -0.5, Schlag -0.3 dB gegenüber vorher).

Korrelation je Stem: Bett 0.17 auf 0.68, Bass 1.00 und Schlag 1.00 unverändert, Motiv 0.93 auf 0.94. Details und Spektrogramme: `messwerte.md`, `spektrogramme/`.

## Nicht geprüft

- Klang und Eindruck: nichts gehört, nur gemessen.
- Pegelabstände im Fenster Takt 14 bis 16 nach Hall und PS1-Kette: nur über die Stem-Pegel der ganzen Schleife kontrolliert, nicht je einzelner Schlagwerk-Spur im Endstück.
- Die Senken-, Duck- und Kompressor-Werte sind aus der Messung gewählt, nicht erhört; der Duck am Chor greift selten (6 % der Zeit über 0.5 dB).
