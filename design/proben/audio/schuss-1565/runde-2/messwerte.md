# Messwerte #1565, Runde 2 (ungehört, alles gemessen)

| Datei | Länge s | Spitze dBFS | RMS dBFS | lautestes 100 ms | <300 Hz | 0,3–3 kHz | >3 kHz | bis −40 dB s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `gewehr-a.wav` | 0.90 | -1.6 | -18.1 | -10.0 | -1.2 | -10.3 | -11.8 | 0.63 | -81 |
| `gewehr-a2.wav` | 0.48 | -1.6 | -16.5 | -10.0 | -1.2 | -10.3 | -10.6 | 0.30 | -90 |
| `gewehr-a3.wav` | 0.90 | -1.5 | -18.8 | -10.0 | -1.8 | -8.6 | -10.0 | 0.71 | -73 |
| `donner-a.wav` | 0.80 | -3.7 | -17.2 | -10.0 | -1.1 | -9.9 | -18.9 | 0.67 | -68 |
| `p1-schuss-1.wav` | 0.60 | -1.5 | -19.7 | -12.5 | -9.3 | -2.2 | -11.8 | 0.51 | -47 |

**gewehr-a**

![gewehr-a](spektrogramme/gewehr-a.png)

**gewehr-a2**

![gewehr-a2](spektrogramme/gewehr-a2.png)

**gewehr-a3**

![gewehr-a3](spektrogramme/gewehr-a3.png)

**donner-a**

![donner-a](spektrogramme/donner-a.png)

**p1-schuss-1**

![p1-schuss-1](spektrogramme/p1-schuss-1.png)


| Datei | Wiederanstiege nach dem Knall |
|---|---|
| `gewehr-a.wav` | 8 |
| `gewehr-a2.wav` | 0 |
| `gewehr-a3.wav` | 0 |

## Ursache und Aufbau

Runde 1 A hatte vier Echos nach 95/190/315/455 ms, jedes aus drei Kopien des ganzen Knalls (0/11/27 ms), das erste nur 3 bis 6 dB leiser als
der Knall selbst. `tools/audio/klanganalyse.py --nachschlaege` zählt Wiederanstiege um mindestens 5 dB nach der lautesten Stelle:
Runde 1 A 8, A2 0, A3 0. Druckwelle (fallender Sinus) und Körper starten mit dem Knall und bilden keinen zweiten Einsatz.

A2 und A3 (`bauen.py`): der trockene Knall aus Runde 1 Abtastwert für Abtastwert (gleicher Zufall), danach ein dichtes Rauschen, dessen
Tiefpass zufährt. A2 kurz (0,48 s), A3 lang und weich (0,90 s, über der vorläufigen Grenze von 0,6 s für Schüsse).

Donnerbüchse A ist abgenommen und unverändert.

Schwächen: A2 hat nach 0,25 s kaum noch Pegel und kann klein wirken; A3 liegt beim Schuss alle 1,4 s zur Hälfte im eigenen Hall.
Vorhersage (kein Hörurteil): A2 - der Mensch hat "wie mehrere" beanstandet, und A2 lässt am wenigsten nach dem Knall übrig.

## Film `hoerprobe-gewehr-r2.mp4`

Spitze der Tonspur -4.6 dBFS.

| von s | bis s | was |
|---|---|---|
| 3.5 | 8.8 | R1 A |
| 8.8 | 10.0 | R1 A Vergleich Pistole |
| 10.0 | 11.1 | R1 A Vergleich Gewehr |
| 11.1 | 12.2 | R1 A Vergleich Donner |
| 12.2 | 17.6 | A2 |
| 17.6 | 18.7 | A2 Vergleich Pistole |
| 18.7 | 19.8 | A2 Vergleich Gewehr |
| 19.8 | 20.9 | A2 Vergleich Donner |
| 20.9 | 26.2 | A3 |
| 26.2 | 27.4 | A3 Vergleich Pistole |
| 27.4 | 28.5 | A3 Vergleich Gewehr |
| 28.5 | 29.6 | A3 Vergleich Donner |

## Gleichlauf (im fertigen mp4 gemessen)

| neuer Klang | bei s | Ton gegen Sollzeit ms | erster Bildwechsel gegen Soll (Bilder) |
|---|---|---|---|
| R1 A (Tick 20) | 3.85 | +0.0 | +0 |
| R1 A (Tick 150) | 6.02 | +0.0 | +0 |
| R1 A (Tick 235) | 7.43 | +0.0 | +0 |
| R1 A Vergleich Gewehr (Tick 20) | 10.12 | +0.0 | +0 |
| R1 A Vergleich Donner (Tick 30) | 11.23 | +0.0 | +0 |
| A2 (Tick 20) | 12.55 | +0.0 | +0 |
| A2 (Tick 150) | 14.72 | +0.0 | +0 |
| A2 (Tick 235) | 16.13 | +0.0 | +0 |
| A2 Vergleich Gewehr (Tick 20) | 18.82 | +0.0 | +0 |
| A2 Vergleich Donner (Tick 30) | 19.93 | +0.0 | +0 |
| A3 (Tick 20) | 21.25 | +0.0 | +0 |
| A3 (Tick 150) | 23.42 | +0.0 | +0 |
| A3 (Tick 235) | 24.83 | +0.0 | +0 |
| A3 Vergleich Gewehr (Tick 20) | 27.52 | +0.0 | +0 |
| A3 Vergleich Donner (Tick 30) | 28.63 | +0.0 | +0 |
