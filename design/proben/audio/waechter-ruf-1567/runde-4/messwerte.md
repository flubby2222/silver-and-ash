# Messwerte #1567, Runde 4: das Ende auf "a"

Urteil zu C1/C2: "Der chor sollte auf dem A enden", Nachtrag: "nicht auf O". Gemessen an den Dateien; gehoert
worden ist nichts. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py ... r4`.

| Fassung | Ende |
|---|---|
| C1, C2 (Runde 3) | Stimmen lassen einzeln los, Mund a-o-u, Ton sinkt |
| D1, D2 | dieselben Loslass-Zeiten, aber Mund bleibt auf a, Ton gehalten, Raum nach 2,0 s hell, keine Dumpfung |

D2 ist ab 2,45 s zusaetzlich bis zu 7 dB leiser als C2: Ohne Dumpfung laege der helle Rest sonst ueber dem
ersten Ghul-Angriff. D1/D2 haben mit der Fassung D aus Runde 2 nichts zu tun.

## Schwaechen

- Ob es nach einem offenen "a" klingt, kann nur der Mensch hoeren; gemessen sind die Formanten.
- Vor 2,0 s geht der Mund wie in C von u ueber o nach a (das blieb unveraendert).
- D2 ist in den ersten 0,1 s eines fruehesten Ghul-Angriffs lauter als dessen leiser Beginn (3 dB).
- D1 und D2 halten die Helligkeit: Sie wirken im Ausklang praesenter als C1 und C2.

## Vokal (F1/F2 in Hz je 100-ms-Fenster, in Klammern der naechste Vokal der Eichung)

Eichung, derselbe Chor mit festem Vokal: a 692/1152, o 483/839, u 336/647.
Ein Strich heisst: unter -70 dBFS oder keine zwei Formanten.

| Datei | 1.9 s | 2.1 s | 2.2 s | 2.4 s | 2.6 s | 2.8 s | 3.0 s | 3.2 s | 3.4 s |
|---|---|---|---|---|---|---|---|---|---|
| r3-c1-ruf | 694/1136 (a) | 639/1157 (a) | 670/1147 (a) | 515/965 (o) | 452/821 (o) | 357/715 (u) | 352/729 (u) | - | - |
| r3-c2-ruf | 694/1136 (a) | 636/1157 (a) | 678/1162 (a) | 635/1118 (a) | 483/702 (o) | 479/820 (o) | 386/638 (u) | 266/483 (u) | 315/646 (u) |
| r4-d1-ruf | 694/1136 (a) | 639/1156 (a) | 691/1157 (a) | 720/1165 (a) | 724/1168 (a) | 707/1190 (a) | 714/1132 (a) | - | - |
| r4-d2-ruf | 694/1136 (a) | 637/1155 (a) | 695/1151 (a) | 706/1161 (a) | 724/1158 (a) | 730/1179 (a) | 732/1163 (a) | 740/1208 (a) | 712/1157 (a) |

Alle Fenster ab 2,0 s in Schritten von 50 ms, solange der Pegel ueber -70 dBFS liegt (bis ins Raumende):

| Datei | Fenster | a | o | u | ohne zwei Formanten | leisestes a bei s |
|---|---|---|---|---|---|---|
| r3-c1-ruf | 22 | 6 | 8 | 8 | 0 | 2.30 |
| r3-c2-ruf | 31 | 9 | 8 | 14 | 0 | 2.50 |
| r4-d1-ruf | 23 | 23 | 0 | 0 | 0 | 3.15 |
| r4-d2-ruf | 31 | 31 | 0 | 0 | 0 | 3.55 |

Farbe im Ausklang: Pegel 900 bis 1300 Hz (F2 von a) minus 250 bis 450 Hz (F1 von u), dB; kleiner heisst dunkler.

| Datei | 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s | 2,9-3,1 s |
|---|---|---|---|---|
| r3-c1-ruf | +1 | -3 | -13 | -24 |
| r3-c2-ruf | +1 | -2 | -12 | -23 |
| r4-d1-ruf | +1 | -0 | +0 | +4 |
| r4-d2-ruf | +1 | -0 | +1 | +2 |

## Tonhoehe

Staerkster Teilton bei E2 (82,4 Hz) im Fenster 2,0-2,4 s und 2,4-2,8 s. Eingestellt ist fuer D ein Nachgeben je
Kehle um 5 bis 15 Cent (C: 40 bis 170).

| Datei | 2,0-2,4 s | 2,4-2,8 s |
|---|---|---|
| r3-c1-ruf | 82.50 Hz | 81.75 Hz |
| r3-c2-ruf | 82.75 Hz | 82.00 Hz |
| r4-d1-ruf | 82.50 Hz | 82.25 Hz |
| r4-d2-ruf | 82.75 Hz | 82.50 Hz |

## Bis 2,0 s unveraendert

| Datei | Proben vor 2,0 s | davon abweichend von r2-c-ruf |
|---|---|---|
| r4-d1-ruf | 88200 | 0 |
| r4-d2-ruf | 88200 | 0 |

## Je Datei

Still = ab hier bleibt jedes 50-ms-Fenster unter -55 dBFS. Groesster Abfall = zwischen zwei 50-ms-Fenstern
ab 2,1 s, solange der Pegel ueber der Grenze liegt (C aus Runde 2, das zu abrupte Ende: als Vergleich).

| Datei | Laenge s | Spitze dBFS | LUFS Spiel | still nach dem Auftauchen s | groesster Abfall je 50 ms dB | letzte 50 ms Spitze dBFS |
|---|---|---|---|---|---|---|
| r2-c-ruf | 2.42 | -4.2 | -23.0 | 0.25 | 10 | -65 |
| r3-c1-ruf | 3.40 | -4.2 | -23.0 | 1.00 | 5 | -120 |
| r3-c2-ruf | 3.90 | -4.2 | -23.0 | 1.40 | 5 | -120 |
| r4-d1-ruf | 3.40 | -4.2 | -23.0 | 1.05 | 5 | -120 |
| r4-d2-ruf | 3.90 | -4.2 | -23.0 | 1.35 | 3 | -120 |

## Verlauf (Effektivwert je 0,1 s, dBFS in der Datei)

| Datei | 1.9 | 2.0 | 2.1 | 2.2 | 2.3 | 2.4 | 2.5 | 2.6 | 2.7 | 2.8 | 2.9 | 3.0 | 3.1 | 3.2 | 3.3 | 3.4 | 3.5 | 3.6 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| r3-c1-ruf | -14 | -17 | -20 | -23 | -28 | -29 | -33 | -38 | -39 | -41 | -48 | -58 | -70 | -93 | - | - | - | - |
| r3-c2-ruf | -14 | -17 | -20 | -22 | -24 | -27 | -28 | -30 | -36 | -38 | -40 | -41 | -44 | -48 | -52 | -58 | -66 | -83 |
| r4-d1-ruf | -14 | -17 | -20 | -23 | -28 | -29 | -32 | -35 | -39 | -43 | -48 | -56 | -66 | -87 | - | - | - | - |
| r4-d2-ruf | -14 | -17 | -20 | -23 | -25 | -26 | -31 | -34 | -36 | -41 | -45 | -46 | -50 | -53 | -55 | -61 | -68 | -79 |

## Erster Angriff der Ghule (fruehestens 3,0 s)

Ghul-Ankuendigung minus Ausklang in dB, gleiches Ohr und gleicher Abstand, 300 bis 3000 Hz je 0,1 s ab 3,0 s
(positiv: der Ghul ist lauter).

| Datei | 3,0 | 3,1 | 3,2 | 3,3 | 3,4 | 3,5 |
|---|---|---|---|---|---|---|
| r3-c1-ruf | +17 | +35 | still | still | still | still |
| r3-c2-ruf | -1 | +3 | +15 | +25 | +30 | still |
| r4-d1-ruf | +7 | +19 | still | still | still | still |
| r4-d2-ruf | -3 | +3 | +12 | +18 | +27 | still |

## Spektrogramme (C2, D1, D2; bis 2 kHz, je 4 s)

![C2, D1, D2](spektrogramme.png)
