# Messwerte #1567, Runde 3: Chor C mit neuem Ende

Urteil zu Vorlage 58: "C passt, endet mir aber zu abrupt." Gemessen an den Dateien; gehoert worden ist nichts.
Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py ... r3`.

| Fassung | Ende |
|---|---|
| C (alt) | bricht bei 2,0 s in 50 ms ab, Ausatmen |
| C1 | Ruck um 8 dB, dann lassen die Kehlen einzeln los (a-o-u, Ton sinkt), Stille rund 1 s nach dem Auftauchen |
| C2 | wie C1, laenger gehalten, laengerer Raum, ab 2,35 s dumpf, Stille rund 1,4 s nach dem Auftauchen |

## Bis 2,0 s unveraendert

Die Kehlen, ihr Zufall und alle Pegelfaktoren sind die aus Runde 2; `bauen.py` baut r2-c-ruf.wav zuerst Byte
fuer Byte nach. Vergleich der 16-Bit-Proben gegen r2-c-ruf.wav:

| Datei | Proben vor 2,0 s | davon abweichend | erste Abweichung bei s |
|---|---|---|---|
| r3-c1-ruf | 88200 | 0 | 2.0000 |
| r3-c2-ruf | 88200 | 0 | 2.0000 |

## Je Datei

Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7, am Ohr. Still = ab hier bleibt jedes
50-ms-Fenster unter -55 dBFS (rund 40 dB unter dem Pegel kurz vor 2,0 s).

| Datei | Laenge s | Spitze dBFS | LUFS Datei | LUFS Spiel | still ab s | nach dem Auftauchen s | letzte 50 ms Spitze dBFS | Einsaetze bei s |
|---|---|---|---|---|---|---|---|---|
| r2-c-ruf | 2.42 | -4.2 | -15.9 | -23.0 | 2.25 | 0.25 | -65 | 0.07 |
| r3-c1-ruf | 3.40 | -4.2 | -15.9 | -23.0 | 3.00 | 1.00 | -120 | 0.07 |
| r3-c2-ruf | 3.90 | -4.2 | -15.9 | -23.0 | 3.40 | 1.40 | -120 | 0.07 |

## Ist das Auftauchen bei 2,0 s noch zu erkennen?

Pegel 1,85 bis 2,0 s gegen 2,1 bis 2,25 s (dB). Dazu setzt bei 2,0 s das gemeinsame Ausatmen ein.

| Datei | ganzes Band | ueber 800 Hz |
|---|---|---|
| r2-c-ruf | -33.5 | -30.7 |
| r3-c1-ruf | -6.4 | -6.6 |
| r3-c2-ruf | -6.2 | -5.9 |

## Verlauf (Effektivwert je 0,1 s, dBFS in der Datei)

| Datei | 1.7 | 1.8 | 1.9 | 2.0 | 2.1 | 2.2 | 2.3 | 2.4 | 2.5 | 2.6 | 2.7 | 2.8 | 2.9 | 3.0 | 3.1 | 3.2 | 3.3 | 3.4 | 3.5 | 3.6 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| r2-c-ruf | -16 | -15 | -14 | -27 | -46 | -57 | -67 | - | - | - | - | - | - | - | - | - | - | - | - | - |
| r3-c1-ruf | -16 | -15 | -14 | -17 | -20 | -23 | -28 | -29 | -33 | -38 | -39 | -41 | -48 | -58 | -70 | -93 | - | - | - | - |
| r3-c2-ruf | -16 | -15 | -14 | -17 | -20 | -22 | -24 | -27 | -28 | -30 | -36 | -38 | -40 | -41 | -44 | -48 | -52 | -58 | -66 | -83 |

Glaette des Ausklangs: groesster Wiederanstieg zwischen zwei 50-ms-Fenstern ab 2,1 s, solange der Pegel ueber
-55 dBFS liegt: C1 0.4 dB, C2 1.8 dB.

## Verdeckt der Ausklang den ersten Angriff der Ghule?

Ankuendigung `p1-ghul-ankuendigung` frueheste 3,0 s nach Rufbeginn, gleiches Ohr und gleicher Abstand, Band
300 bis 3000 Hz je 0,1 s. Zahl = Ghul minus Ausklang in dB (positiv: der Ghul ist lauter). Im Spiel stehen die
Ghule meist naeher als der Waechter, dann ist der Abstand groesser.

| Datei | 3,0 | 3,1 | 3,2 | 3,3 | 3,4 | 3,5 |
|---|---|---|---|---|---|---|
| r3-c1-ruf | +17 | +35 | still | still | still | still |
| r3-c2-ruf | -1 | +3 | +15 | +25 | +30 | still |

## Abbruch durch Betaeubung

Das Spiel blendet linear aus (SoundFades). Vorschlag fuer den Einbau: **0,25 s** statt 0,12 s.

| Ausblenden | -6 dB nach ms | -20 dB nach ms | Vergleich |
|---|---|---|---|
| 0,12 s | 60 | 108 | so kurz wie der alte Abbruch, den er zu abrupt fand |
| 0,25 s | 125 | 225 | endet innerhalb der 0,37 s, in denen der Waechter die Arme sinken laesst |

## Schwaechen

- Ob das Ende jetzt weich genug ist, kann nur der Mensch hoeren.
- C2 ist in den ersten 0,1 s eines fruehesten Ghul-Angriffs etwa so laut wie dessen leiser Beginn.
- Der Ruck bei 2,0 s ist viel kleiner als der alte Abbruch: Das Auftauchen ist weniger scharf markiert.

## Spektrogramme (C alt, C1, C2; bis 4 kHz, je 4 s)

![C alt, C1, C2](spektrogramme.png)
