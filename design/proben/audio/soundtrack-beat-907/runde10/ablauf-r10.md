# Ablaufplan Hub-Stück, Runde 10 (#907)

Ausgangspunkt ist hub-r9-b (Ordner `runde9/`, dort auch als Vergleich `hub-r9-b-2x.ogg`). Unverändert: Chor-Motiv, Bass, Glocke, Fläche, Tonwechsel, 120 BPM, Tonhöhe, sechs Teile (48 Takte = 96 s), Gewichtskurven, Blenden, Schleife, Samen. Ablauf und Teile siehe `runde7/ablauf-r7.md`.

## Was geändert wurde

Nur das Schlagwerk als Ganzes (Kick, Snare, Hi-Hat, Toms mit ihrem Hall): ein Tiefpass zweiter Ordnung (12 dB je Oktave, Güte 0,707) auf der Schlagwerk-Schicht, vor der PS1-Kette. "Einen Ticken dumpfer" ist als weniger Höhen gedeutet, nicht als leiser (Deutung der Leitung, vorläufig).

| | Tiefpass | Anteil über 4 kHz im Schlagwerk-Stem (gegen dessen Gesamtenergie) |
|---|---|---|
| r9-b (Vergleich) | keiner | -28,6 dB |
| Stufe a (leicht) | 6 kHz | -30,9 dB (2,3 dB weniger) |
| Stufe b (etwas deutlicher) | 4,5 kHz | -33,3 dB (4,7 dB weniger) |

Der Pegel des Schlagwerks wurde nicht angehoben: Ein Ausgleich würde die Kick vor die Fläche heben (Regel 19 (2)). Danach regelt eine gemeinsame Verstärkung die Lautheit auf die von r9-b nach: Ziel -23,13 LUFS (gemessen an `runde9/hub-r9-b-2x.ogg`), Stufe a vor der Regelung -23,25, Regelung +0,12 dB, danach -23,12 LUFS (Abweichung +0,01 LU); Stufe b vor der Regelung -23,25, Regelung +0,12 dB, danach -23,13 LUFS (Abweichung 0,00 LU). Diese Verstärkung wirkt auf alle Stems gleich.

## Höhenanteil des Schlagwerk-Stems

Gemessen als Energie oberhalb einer Grenzfrequenz in dB gegen die Gesamtenergie des Stems (`messen_hoehenanteil.py`: ffmpeg `highpass`, zwei Stufen hintereinander, zusammen 24 dB je Oktave). Je kleiner (negativer) der Wert, desto dumpfer.

| Grenze | r9-b | r10-a | r10-b |
|---|---|---|---|
| über 2 kHz | -24,7 | -26,0 | -27,5 |
| über 4 kHz | -28,6 | -30,9 | -33,3 |
| über 6 kHz | -33,6 | -37,3 | -40,4 |
| über 8 kHz | -39,2 | -44,3 | -48,0 |

Bett (Vergleich, r9-b): über 4 kHz -64,5 dB; Bass -65,7 dB. Die ganze Mischung (2x-Datei) liegt über 4 kHz bei r9-b -33,9, a -36,3, b -38,7 dB.

## Pegelabstand je Instrument zur Chorfläche (dB, positiv = lauter als die Fläche)

Messfenster wie bisher (Takte 14 bis 16, 26 bis 32 s; nach Pan, Hall und Gleichanteil-Filter, vor der Endkette; Fläche -23,1 dB). Das Fenster-Verhältnis zur Fläche bleibt gleich, weil die Lautheits-Verstärkung alle Instrumente gleich hebt.

**Korrektur eines Messfehlers aus Runde 8 und 9:** Das Messverfahren hat Kick, Snare, Toms und Hi-Hat einzeln auf Spitze 1 gezogen, im Stück bekommen sie aber einen gemeinsamen Faktor (`R.schichten`). Dadurch standen Snare, Toms und Hi-Hat in den Berichten viel zu hoch (Snare -2,3, Toms -6,6, Hi-Hat -2,8, Kick -0,1 bei r9-b). Mit dem richtigen Verfahren (Skript `bauen_r8.py` korrigiert) gilt für r9-b: Kick -1,4, Snare -11,5, Toms -11,7, Hi-Hat -28,9. Bass, Glocke, Motiv und Fläche waren richtig (sie werden im Stück wirklich einzeln normiert). Die hörbare Entscheidung des Menschen für b in Runde 8 und 9 bleibt davon unberührt; die Richtung "nichts steht vor der Fläche" stimmt weiter, die Trommeln liegen aber weiter unter der Fläche, als berichtet. Einschränkung: Die Einzelmessung liegt vor der PS1-Kette und ist nur ein Anhaltswert; ein Vergleich mit den Stems zeigt rund 1 dB Abweichung.

| Instrument | r9-b | r10-a | r10-b |
|---|---|---|---|
| Kick | -1,4 | -1,4 | -1,4 |
| Snare | -11,5 | -11,6 | -11,7 |
| Toms | -11,7 | -11,7 | -11,7 |
| Hi-Hat | -28,9 | -34,4 | -37,6 |
| Bass | -0,7 | -0,7 | -0,7 |
| Glocke | -3,1 | -3,1 | -3,1 |
| Chor-Motiv | -5,6 | -5,6 | -5,6 |

Der Tiefpass senkt vor allem die Hi-Hat (-5,5 dB in a, -8,7 dB in b), die Snare um 0,1 und 0,2 dB, Kick, Toms und alle anderen nicht messbar.

## Naht Takt 48 zu Takt 1 (bei 96 s der 2x-Datei)

| | r9-b | r10-a | r10-b |
|---|---|---|---|
| Sprung links / rechts an der Naht (Nachbar im 99,9-%-Bereich) | nicht neu gemessen | 0,00091 / 0,00041 (0,01487 / 0,01494) | 0,00088 / 0,00025 (0,01231 / 0,01237) |
| Pegel 1 s vor / nach der Naht (dBFS) | -26,00 / -25,99 | -25,99 / -25,97 | -25,99 / -25,97 |
| Pegel 2 s vor / nach der Naht (dBFS) | -25,72 / -25,56 | -25,71 / -25,53 | -25,71 / -25,53 |
| Mittel 2x-Datei (dBFS) | -23,89 | -23,87 | -23,87 |
| Spitze 2x-Datei (dBFS) | -6,11 | -6,01 | -5,99 |

Die letzten Samples links steigen vor der Naht glatt an (a -0,00754 bis -0,00287, b -0,00690 bis -0,00241). Durchlauf 1 und 2 haben denselben Mittelwert.

Alle Sprungprüfungen (Mischung und vier Stems) sind "ok".

## Vorhersage (keine Hörprobe)

Ich vermute, dass Stufe b trägt. In Runde 8 und 9 hat der Mensch bei einer unbezifferten Bitte ("etwas") jeweils die deutlichere Stufe gewählt, und ich lag in Runde 9 mit der kleineren daneben. In b sinkt der Höhenanteil des Schlagwerks um 4,7 dB (a: 2,3 dB), und die Hi-Hat liegt 8,7 dB tiefer; die Kick bleibt gleich. Das Risiko von b ist, dass es mehr als "einen Ticken" ist (Tiefpass 4,5 kHz). Dann wäre a die Richtung. Das ist eine Vorhersage, kein Hörurteil.
