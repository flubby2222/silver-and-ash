# Ablaufplan Hub-Stück, Runde 9 (#907)

Ausgangspunkt ist hub-r8-b (Ordner `runde8/`, dort auch als Vergleich `hub-r8-b-2x.ogg`). Unverändert: Schlagwerk, Bass, Glocke, Fläche, Tonwechsel, 120 BPM, Tonhöhe, sechs Teile (48 Takte = 96 s), Gewichtskurven, Blenden, Schleife, Samen, Anschlag des Motivs. Ablauf und Teile siehe `runde7/ablauf-r7.md`.

## Was geändert wurde

Nur der Pegel des Chor-Motivs (Spitzenpegel in `R.MIX`, "abschwächen" als leiser gedeutet; der Anschlag bleibt):

| | Motiv gegenüber r8-b | Motiv gegenüber r7-b |
|---|---|---|
| Stufe a | 1 dB leiser | +2 dB |
| Stufe b | 2 dB leiser | +1 dB |

Danach wurde die Lautheit auf die von r8-b nachgeregelt (Ziel -23,14 LUFS, gemessen an `runde8/hub-r8-b-2x.ogg`): Stufe a vor der Regelung -23,20 LUFS, Nachregelung +0,06 dB; Stufe b vor der Regelung -23,24 LUFS, Nachregelung +0,10 dB. Beide Dateien messen danach -23,14 LUFS (Abweichung 0,00 LU; mit ebur128 -23,1 wie r8-b). Die Regelung wirkt auf alles gleich, die Abstände unten ändern sich dadurch nicht.

## Pegelabstand je Instrument zur Chorfläche (dB, positiv = lauter als die Fläche)

Messfenster wie in Runde 8 (Takte 14 bis 16, 26 bis 32 s; nach Pan, Hall und Gleichanteil-Filter, vor der Endkette). Fläche -23,1 dB.

| Instrument | r8-b Pegel / Abstand | r9-a Pegel / Abstand | r9-b Pegel / Abstand |
|---|---|---|---|
| Kick | -23,2 / -0,1 | -23,2 / -0,1 | -23,2 / -0,1 |
| Snare | -25,5 / -2,3 | -25,5 / -2,3 | -25,5 / -2,3 |
| Toms | -29,8 / -6,6 | -29,8 / -6,6 | -29,8 / -6,6 |
| Hi-Hat | -26,0 / -2,8 | -26,0 / -2,8 | -26,0 / -2,8 |
| Bass | -23,9 / -0,7 | -23,9 / -0,7 | -23,9 / -0,7 |
| Glocke | -26,3 / -3,1 | -26,3 / -3,1 | -26,3 / -3,1 |
| Chor-Motiv | -26,8 / -3,6 | -27,8 / -4,6 | -28,8 / -5,6 |

Stem-Pegel im Endpegel (RMS dBFS über ein Stück): Motiv r8-b -32,5, r9-a -33,3, r9-b -34,2; Bett r8-b -27,6, r9-a -27,4, r9-b -27,3; Schlagwerk -29,6 / -29,4 / -29,2; Bass -31,5 / -31,3 / -31,2. Die anderen Stems steigen um die Nachregelung (0,2 bis 0,4 dB, weil der Faktor g das Mittel hält und die Lautheit nachgeregelt wurde).

## Lautheit und Naht

| | r8-b | r9-a | r9-b |
|---|---|---|---|
| Lautheit (loudnorm) | -23,14 LUFS | -23,14 LUFS | -23,14 LUFS |
| Lautheit (ebur128) | -23,1 | -23,1 | -23,1 |
| Mittel (dBFS) | -23,99 | -23,93 | -23,89 |
| Spitze (dBFS) | -5,93 | -5,94 | -6,11 |

Naht Takt 48 zu Takt 1 (bei 96 s der 2x-Datei):

| | r8-b | r9-a | r9-b |
|---|---|---|---|
| Sprung Mischung (einfach / doppelt) gegen 99,9-%-Nachbar | 0,00080 / 0,00033 gegen 0,0178 | 0,00084 / 0,00029 gegen 0,0181 | 0,00088 / 0,00025 gegen 0,0184 |
| Letzte Samples links vor der Naht | -0,0073 ... -0,0032 | -0,0089 ... -0,0048 | -0,0075 ... -0,0033 |
| Pegel 1 s vor / nach der Naht (dBFS) | -25,9 / -26,3 | -26,0 / -26,1 | -26,0 / -26,0 |
| Pegel 2 s vor / nach der Naht (dBFS) | -25,7 / -25,9 | -25,7 / -25,7 | -25,7 / -25,6 |
| Mittel Durchlauf 1 / 2 | -23,99 / -23,99 | -23,93 / -23,93 | -23,89 / -23,89 |

Alle Sprungprüfungen (Mischung und vier Stems) sind "ok".

## Vorhersage (keine Hörprobe)

Ich vermute, dass Stufe a trägt. Der Mensch sagte "noch etwas abschwächen" und nahm die Lautstärke sonst an ("b ist gut"). Ein Schritt von 1 dB (Abstand zur Fläche -4,6 dB statt -3,6) ändert wenig am angenommenen Gleichgewicht. Das Risiko von a ist, dass 1 dB zu wenig ist, um als "abgeschwächt" aufzufallen; dann wäre b (2 dB, Abstand -5,6 dB, noch über dem Abstand -6,6 dB des Motivs in r7-b) die Richtung. Das ist eine Vorhersage, kein Hörurteil.
