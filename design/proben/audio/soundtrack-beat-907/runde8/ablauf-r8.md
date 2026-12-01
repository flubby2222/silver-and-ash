# Ablaufplan Hub-Stück, Runde 8 (#907)

Ausgangspunkt ist hub-r7-b (Ordner `runde7/`). Unverändert: Tonwechsel (0,11 s / 0,34 s), 120 BPM, Tonhöhe, sechs Teile (A bis F, 48 Takte = 96 s), Gewichtskurven, Blenden, Samen, alle Klänge.
Den Ablauf, die Gewichtskurven und die Tabelle "was in jedem Teil fehlt" siehe `runde7/ablauf-r7.md`; sie gelten unverändert.

## Was geändert wurde

Nur die Lautstärke (Spitzenpegel der Gruppe in `R.MIX`) von Schlagwerk (Kick, Snare, Hi-Hat, Toms), Bass, Glocke und Chor-Motiv gegenüber der Chorfläche. Die Chorfläche selbst bleibt in `R.MIX` unverändert. Danach bringt der Endpegel (Mittel -24 dBFS) die Mischung wieder auf dieselbe mittlere Lautstärke wie r7-b.
Das Chor-Motiv bleibt dabei in beiden Stufen hinter der Fläche, das Schlagwerk steht nicht davor (Regel 18 (2), 19 (2)).

| Gruppe | Richtung | Stufe a (kleiner Schritt) | Stufe b (deutlicherer Schritt) |
|---|---|---|---|
| Schlagwerk (Kick, Snare, Hi-Hat, Toms) | etwas näher an die Fläche | 0,0 dB | +1,0 dB |
| Bass | leiser (lag über der Fläche) | -3,0 dB | -6,0 dB |
| Glocke | lauter | +2,0 dB | +4,0 dB |
| Chor-Motiv | lauter | +2,0 dB | +3,0 dB |

Die Gruppe Schlagwerk lässt sich nur gemeinsam verschieben; Kick, Snare, Hi-Hat und Toms behalten ihr Verhältnis zueinander.

## Pegelabstand je Instrument zur Chorfläche

Messfenster: Takte 14 bis 16 (0-basiert 13 bis 16, 26 bis 32 s), dort sind Fläche, Kick, Snare, Hi-Hat, Bass, Glocke und Motiv alle da. Gemessen nach Pan, Hall und Gleichanteil-Filter, vor der Endkette (gleiche Skala wie die Mischung). Positiv = lauter als die Fläche.

| Instrument | r7-b Pegel / Abstand | r8-a Pegel / Abstand | Änderung a | r8-b Pegel / Abstand | Änderung b |
|---|---|---|---|---|---|
| Chorfläche (Bezug) | -23,1 dB | -23,1 dB / 0,0 | 0,0 | -23,1 dB / 0,0 | 0,0 |
| Kick | -24,2 / -1,1 | -24,2 / -1,1 | 0,0 | -23,2 / -0,1 | +1,0 |
| Snare | -26,5 / -3,3 | -26,5 / -3,3 | 0,0 | -25,5 / -2,3 | +1,0 |
| Toms | -30,8 / -7,6 | -30,8 / -7,6 | 0,0 | -29,8 / -6,6 | +1,0 |
| Hi-Hat | -27,0 / -3,8 | -27,0 / -3,8 | 0,0 | -26,0 / -2,8 | +1,0 |
| Bass | -17,9 / +5,3 | -20,9 / +2,3 | -3,0 | -23,9 / -0,7 | -6,0 |
| Glocke | -30,3 / -7,1 | -28,3 / -5,1 | +2,0 | -26,3 / -3,1 | +4,0 |
| Chor-Motiv | -29,8 / -6,6 | -27,8 / -4,6 | +2,0 | -26,8 / -3,6 | +3,0 |

Zu Stufe b: Die Kick liegt dort 0,1 dB unter der Fläche, steht also nicht davor, aber ganz nah. Das ist die Grenze, die ich nicht überschreiten wollte.

## Endpegel (Stems und Mischung)

| | r7-b | r8-a | r8-b |
|---|---|---|---|
| Mittel der Mischung (dBFS) | -24,0 | -24,0 | -24,0 |
| Lautheit (LUFS, ganzes Stück) | -23,8 | -23,4 | -23,1 |
| Bett (Stem, RMS) | -31,9 (Fenster) | -28,2 | -27,6 |
| Schlagwerk (Stem, RMS) | -31,6 (Fenster) | -30,8 | -29,6 |
| Bass (Stem, RMS) | -24,8 (Fenster) | -28,7 | -31,5 |
| Motiv (Stem, RMS) | -37,2 (Fenster) | -33,7 | -32,5 |

Die Stem-Werte von r7-b gelten für das Fenster 26 bis 32 s, die von r8 für das ganze Stück; sie sind nicht eins zu eins vergleichbar, der Abstand je Instrument oben ist der saubere Vergleich. Das Mittel bleibt bei -24,0 dBFS. Die Lautheit in LUFS liegt in a 0,4 LU und in b 0,7 LU über r7-b, weil der Bass (viel Tiefe, nach der K-Gewichtung leise) leiser wurde und die mittleren Instrumente lauter; das ist eine Messung, kein Hörurteil.

## Die Naht (Datei mit zwei Durchläufen, 192 s)

`hub-r8-a-2x.ogg` und `hub-r8-b-2x.ogg` bestehen aus der Mischung zweimal hintereinander; die Naht liegt bei 96 s (Takt 48 zu Takt 1).

| | Stufe a | Stufe b |
|---|---|---|
| Sprung am Übergang Mischung (einfach / doppelt) | 0,00082 / 0,00032 gegen 99,9-%-Nachbar 0,0154 (ok) | 0,00080 / 0,00033 gegen 0,0178 (ok) |
| Letzte Samples vor der Naht (links) | -0,0045 ... -0,0006, gleichmäßig steigend, kein Sprung | -0,0073 ... -0,0032, gleichmäßig steigend, kein Sprung |
| Pegel 2 s vor / 2 s nach der Naht | -26,5 / -27,0 dBFS | -25,7 / -25,9 dBFS |
| Pegel 1 s vor / 1 s nach der Naht | -26,8 / -27,7 dBFS | -25,9 / -26,3 dBFS |
| Mittel Durchlauf 1 / Durchlauf 2 | -23,99 / -23,99 | -23,99 / -23,99 |

Der Pegel um die Naht liegt rund 3 dB unter dem Stückmittel, weil Takt 48 ausblendet und Takt 1 leer beginnt (Teil A Raum, nur Fläche, Glocke und Motiv). Der Ausblendschwanz und der Anfang unterscheiden sich um 0,2 bis 0,9 dB.

## Meine Vorhersage (keine Hörprobe)

Ich vermute, dass Stufe b am ehesten trägt. Grund: Der Mensch sagte, es solle "alles lautstärketechnisch etwas an die Ambience angepasst" werden, damit nichts heraussticht. In Stufe a liegt der Bass noch 2,3 dB über der Fläche und damit als einziges Instrument davor; in Stufe b liegt er 0,7 dB darunter, die Glocke und das Motiv sind 3 bis 4 dB näher, und nichts steht mehr vor der Fläche. Das Risiko von b: Die Kick liegt fast gleichauf mit der Fläche (-0,1 dB) und der Bass ist 6 dB leiser, was als "zu zurückhaltend" gelten könnte; dann wäre a die Richtung.
