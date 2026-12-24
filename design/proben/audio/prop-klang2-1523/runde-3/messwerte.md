# Hörprobe #1523, Runde 3: Gittertür dumpfer, gleichmäßiger, länger

Urteil: „Wir nehmen A, Das quitschen soll aber etwas abgedumpft werden und gleichmäßiger, vllt auch länger, sein.“ **Alles ungehört:** nur gemessen. Bauen: `bauen.py`, `messen.py`, `film.py`.

A1 = Länge wie neu A, A2 = Quietschen 1,9 s statt 0,97 s. Sonst gleich; das Aufschließen ist für beide dieselbe Datei (`gitter-schloss.wav`). Riegel und Anschlag: Seeds und Bausteine wie neu A, gleicher Pegel.

## Vorher und nachher: das Quietschen allein

Gemessen nur im Ausschnitt des Quietschens. *Schwerpunkt* = Frequenzschwerpunkt. *Schwankung* = Standardabweichung des Pegels über 50-ms- und 10-ms-Fenster (kleiner = gleichmäßiger). *Tonschritt* = mittlerer (Median) Sprung der Grundfrequenz von Fenster zu Fenster in Cent (100 = ein Halbton). *Klarheit* = Periodizität (1 = reiner Ton).

| Klang | 2–5 kHz % | über 5 kHz % | Schwerpunkt Hz | Schwankung 50 ms dB | Schwankung 10 ms dB | Tonschritt Cent | Grundton Hz | Klarheit |
|---|---|---|---|---|---|---|---|---|
| neu A Schloss (Runde 2) | 39.0 | 0.1 | 1886 | 1.9 | 2.2 | 1320 | 304–747 | 0.62 |
| A1/A2 Schloss | 13.9 | 0.0 | 1370 | 0.2 | 1.1 | 108 | 531–678 | 0.88 |
| neu A Schwung (Runde 2) | 40.1 | 0.1 | 1713 | 2.9 | 3.3 | 139 | 329–802 | 0.79 |
| A1 Schwung | 17.3 | 0.0 | 1476 | 0.4 | 0.9 | 22 | 507–588 | 0.89 |
| A2 Schwung | 17.4 | 0.0 | 1480 | 0.5 | 1.0 | 21 | 485–588 | 0.89 |

## Ganze Datei

| Klang | Länge s | Spitze dBFS | Fenster Quietschen dBFS | Fenster Anschlag dBFS | 2–5 kHz % | Ton dB (Hz) | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|
| neu A Schloss (Runde 2) | 0.75 | -7.2 | -19.9 | -21.9 | 28.4 | 14 (315) | -62 |
| A1/A2 Schloss | 0.75 | -7.2 | -19.5 | -21.9 | 12.1 | 14 (538) | -62 |
| neu A Schwung (Runde 2) | 1.45 | -7.4 | -18.5 | -19.9 | 33.1 | 13 (1755) | -63 |
| A1 Schwung | 1.45 | -6.0 | -18.4 | -19.9 | 15.4 | 18 (544) | -64 |
| A2 Schwung | 2.38 | -5.9 | -18.5 | -19.9 | 16.5 | 18 (487) | -64 |

## Spektrogramme

Links A1, rechts A2 (Zeitachse 2,6 s).

![Spektrogramme](spektrogramme.png)

## Film

`hoerprobe-gittertuer-r3.mp4`, 22.9 s. Zeitmarken (Beginn und Ende des Tons):

| ab s | bis s | Klang |
|---|---|---|
| 0.7 | 1.5 | neu A Schloss (1.) |
| 1.8 | 3.2 | neu A Schwung (1.) |
| 3.9 | 4.7 | neu A Schloss (2.) |
| 5.0 | 6.4 | neu A Schwung (2.) |
| 7.7 | 8.5 | A1 Schloss (1.) |
| 8.8 | 10.2 | A1 Schwung (1.) |
| 10.9 | 11.7 | A1 Schloss (2.) |
| 12.0 | 13.4 | A1 Schwung (2.) |
| 14.7 | 15.5 | A2 Schloss (1.) |
| 15.8 | 18.1 | A2 Schwung (1.) |
| 18.8 | 19.6 | A2 Schloss (2.) |
| 19.9 | 22.3 | A2 Schwung (2.) |
