# Messwerte Runde 4 – `kampf-r4-a`, `kampf-r4-b` (Issue #907)

Zwei Dateien, 120 BPM, 16 Takte = 32,0 s, wie Runde 3 (Bett, Bass, Schlagwerk-Muster, Form und Tonfolge unverändert; Runde 3 liegt unter `runde3/`). Nichts davon ist gehört; alles hier sind Messungen und Aufbau.

- `kampf-r4-a.ogg`: einzige Änderung gegenüber Runde 3 ist das Motiv (gleiche Tonfolge, eine Oktave tiefer, neues Instrument, leiser, mehr Hall).
- `kampf-r4-b.ogg`: wie r4-a, zusätzlich eine neue Snare (und neuer Geisterschlag). Stems nur zu r4-b: `stems/kampf-r4-b-{bett,schlagwerk,bass,motiv}.ogg`.
- Erzeuger: `bauen_r4.py` (importiert `bauen_r3.py`), Messskripte `messen_vorlagen2.py`, `messen_maskierung.py`, `messen_trommelpegel.py`.

## Datei, Pegel, Naht

| Datei | Länge | Spitze | Mittel (RMS) | Lautheit | < 300 Hz | 300–3000 Hz | > 3000 Hz | Naht |
|---|---|---|---|---|---|---|---|---|
| `kampf-r4-a.ogg` | 32,00 s | -7,9 dBFS | -24,0 dBFS | -23,6 LUFS | -1 dB | -14 dB | -25 dB | 0,00095 ≤ 0,03473; 0,00061 ≤ 0,03491 ok |
| `kampf-r4-b.ogg` | 32,00 s | -7,9 dBFS | -24,0 dBFS | -23,6 LUFS | -1 dB | -14 dB | -26 dB | 0,00162 ≤ 0,03156; 0,00055 ≤ 0,03152 ok |

(Naht: Sprung vom letzten zum ersten Sample gegen das 99,9-%-Nachbarsample, je Kanal; beide ok. Pegel an der Naht -0,6 dB gegen das Mittel.)

Naht der Stems von r4-b (Sprung gegen 99,9-%-Nachbar, links; rechts; auch die doppelte Datei geprüft): Bett 0,00012 ≤ 0,00243 und 0,00071 ≤ 0,00232 ok; Schlagwerk 0,00000 ≤ 0,03296 ok; Bass 0,00007 ≤ 0,00270 ok; Motiv 0,00037 ≤ 0,00854 und 0,00034 ≤ 0,01080 ok. Der Bett-Stem, der in Runde 3 knapp über der Grenze lag (0,00244 gegen 0,00238), liegt jetzt darunter; geändert wurde dafür nichts am Bett, nur der Endfaktor (g 0,566 statt 0,554) ist durch das leisere Motiv ein wenig anders. Das ist also eher Zufall der Skalierung als eine Reparatur; der Stem ist in den Messungen auf beiden Kanälen und in der Doppelung ok.

## Pegel je Schicht (Stems von r4-b im Endpegel) gegen Runde 3

| Schicht | Runde 3 RMS / Spitze | Runde 4 RMS / Spitze |
|---|---|---|
| Chorbett | -29,4 / -15,9 dBFS | -29,3 / -15,7 dBFS |
| Schlagwerk | -31,6 / -14,5 dBFS | -31,2 / -14,2 dBFS |
| Bass | -27,3 / -15,7 dBFS | -27,2 / -15,5 dBFS |
| Motiv | -33,9 / -15,6 dBFS | -36,2 / -22,4 dBFS |

Das Motiv ist im Effektivwert 2,3 dB leiser, in der Spitze 6,8 dB leiser als in Runde 3 (Mischpegel des Motivs -16,0 dB gegen -6,0 dB in Runde 3, weil das neue Instrument bei gleicher Spitze viel mehr Energie hat; Hallsend 0,8 statt 0,5).

## Vergleich mit den Vorlagen (in Zahlen)

Motiv-Instrument: Runde 3 war additiv aus Sinusteiltönen, Pegel 0 / -8 / -14 / -22 / -34 dB für Teilton 1-5, Anstieg 24 ms, Schwerpunkt 805 Hz, Bewegung 0 Cent, bei E5 bis B5 (659-784 Hz). Die gemessenen Vorlagen (Streicher- und Orgelklänge) steigen in 150 ms bis 2,4 s an, haben Teiltöne bei etwa -5 / -8 / -5 / -9 dB (String Machine, Old Strings Low: -6 / -7 / -1 / -11), einen Tonanteil von 92 bis 100 %, einen Schwerpunkt von 300 bis 1500 Hz und eine Bewegung von 13 bis 49 Cent und 4 bis 15 dB im Pegel. Runde 3 war also schmaler (steiler abfallende Teiltöne), schneller im Anstieg, ohne Bewegung und mehr als eine Oktave höher.
Das neue Instrument liegt dazwischen: Anstieg 102 ms, Teiltöne 0 / -6 / -12 / -16 / -19 / -23 dB, Tonanteil 99 bis 100 %, Schwerpunkt 456 bis 489 Hz, Bewegung 12 bis 14 Cent und 11,7 dB, Grundton E4 (330 Hz); am ähnlichsten den Vorlagen Prophet 600 Aged und Old Strings Low. Teiltöne bleiben ganzzahlig (Abweichung höchstens -3 Cent bei Teilton 8-9, das ist Messauflösung): kein Schweben (Regel 17). Die Vorlagen selbst haben Abweichungen von 10 bis 20 Cent in den oberen Teiltönen, die ich bewusst nicht übernehme.

Snare: Runde 3 hatte Körper bei 193 Hz, Körper zu Rauschen +2,8 dB, 27 % der Energie über 3 kHz, Schwerpunkt 2070 Hz, Abfall -20 dB nach 104 ms. Die Snare-Vorlagen haben Körper bei 250 bis 440 Hz, Körper zu Rauschen -4 bis -19 dB (Feldtrommeln und Rahmentrommeln +8 bis +41 dB), 2 bis 27 % über 3 kHz, Abfall -20 dB nach 24 bis 90 ms (nur Titan und Heater lang). Die neue Snare: Körper bei 238 Hz (vier Fellmoden 1 : 1,59 : 2,14 : 2,65), Körper zu Rauschen +6,4 dB, 13 % über 3 kHz, Schwerpunkt 1090 Hz, Abfall -20 dB nach 102 ms, Teppich (> 2 kHz) -20 dB nach 94 ms. Sie ist also deutlich dunkler und körperbetonter als die Runde 3 (Schwerpunkt halb so hoch, Anteil über 3 kHz halb so groß) und näher an den Feldtrommeln, die Dauer bleibt aber länger als bei den meisten Snare-Vorlagen.

Hinweis zur Messung: Bei Cello, den Wavetables und kurzen Vocal-Schüssen liefert der Grundton-Suchlauf zum Teil falsche Oktaven oder große Frequenzschwankungen (Werte wie 8185 Cent, Tonanteil 0 %); diese Zeilen sind Messartefakte und nur als Zahlen der Reihe angegeben.

## Maskierung des Motivs durch das Bett

Je Motivton und Teilton: Energie des Motivs in der kritischen Band um den Teilton gegen die Energie des Bett-Stems in derselben Band (Fenster 0,15 s nach dem Einsatz, `messen_maskierung.py`). Positiv: das Motiv überragt das Bett.

| Lage | Teilton 1 | Teilton 2 | Teilton 3 |
|---|---|---|---|
| Runde 3 (E5), Mittel über 13 Töne | +57,7 dB | +62,6 dB | +61,3 dB |
| Runde 4 (E4), Mittel über 13 Töne | +19,6 dB | +46,9 dB | +45,3 dB |

Kleinster Wert in Runde 4: +5,1 dB beim ersten Ton der Wendung (Takt 14, E4 über dem H-Dur-Akkord), sonst +16 bis +29 dB im Grundton. Das Motiv bleibt in allen Bändern über dem Bett; **eine Lücke im Bett ist nicht eingebaut** (nach den Zahlen nicht nötig, `KERBEN` in `bauen_r4.py` bleibt leer). Der Abstand ist in der tieferen Lage um 38 dB (Teilton 1) kleiner als in Runde 3; ob das Motiv gegen den Chor hörbar bleibt oder untergeht, ist nicht messbar entschieden.

## Schlagwerkpegel gegen Runde 1 c (Schritt 3, nicht verändert)

Beide im fertigen Stück gemessen (Schicht mit gleichem Endfaktor wie die ganze Mischung, gleiche PS1-Kette): Runde 1 c nur Schlagwerk (Bassdrum, Snare, Geisterschlag, Klang, Hats; ohne Bass) **RMS -28,9 dBFS, Spitze -17,6 dBFS**. Runde 4 (b) Schlagwerk (Bassdrum, Pauken, Snare, Geisterschlag, Hats) **RMS -31,2 dBFS, Spitze -14,2 dBFS**. Das Schlagwerk ist im Effektivwert also **2,3 dB leiser** als in Runde 1 c, in der Spitze 3,4 dB lauter (mehr Anschlag, kürzere Klänge). Runde 3 lag bei -31,6 dBFS; die neue Snare ändert den Pegel um 0,4 dB.

## Messvorlagen, Runde 4 (nur Zahlen, nichts kopiert)

Fünfzig Dateien aus `C:\FL Studio\Sample Packs`, nur lesend mit eigenem Skript (`python -I messen_vorlagen2.py`) gemessen; nichts kopiert, abgespielt, entpackt oder verändert, kein Bild eines Samples. Namen wie im Pfad ohne Hersteller-Zusatz.
Ton: Grundton über Oberwellen-Suche, Anstieg und Abfall aus der 10-ms-Hüllkurve, Teiltöne 1-10 (dB gegen den stärksten), Abweichung in Cent vom ganzzahligen Vielfachen, Tonanteil (Energie innerhalb ±35 Cent der Vielfachen), Schwerpunkt, Anteil über 3 kHz, Bewegung (Spitze-Spitze von Grundton-Frequenz und -Pegel über 1 s nach Abzug des Trends).

### Tonquellen (30)

| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Teiltöne 1-10 (dB gegen den stärksten) | Abweichung Cent (Teiltöne über -30 dB) | Tonanteil | Schwerpunkt Hz / Anteil > 3 kHz | Bewegung 1 s: Frequenz Cent / Pegel dB (Spitze-Spitze) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| INSTR Dracula Organ - C | 6.24 | -6.5 | 1184 | 3386 | 4092 | 131.3 | -23 -6 -9 0 -8 -12 -3 -7 -13 -15 | +0 +23 +3 +12 +2 +6 +4 +8 +3 +7 | 95% | 721 / 0% | 29 / 4.4 |
| INSTR Flute Strike - C | 1.35 | -9.8 | 164 | 248 | 740 | 521.5 | -72 0 -48 -21 -39 -14 -45 -44 -47 -36 | - +5 - +8 - +2 - - - - | 99% | 1143 / 4% | 235 / 10.6 |
| INSTR Harpsichord - C | 10.50 | -7.2 | 58 | 762 | 1766 | 255.0 | -35 0 -43 -7 -43 -19 -43 -28 -51 -34 | - +42 - +16 - +55 - +48 - - | 50% | 697 / 0% | 1051 / 13.8 |
| INSTR String Machine - C | 5.45 | -6.3 | 284 | 3262 | 4168 | 524.4 | 0 -5 -4 -6 -11 -13 -12 -19 -21 -23 | +0 +5 -4 -3 -4 -4 -4 -4 -4 -4 | 99% | 1465 / 11% | 44 / 14.7 |
| INSTR Witch Flute - C | 2.00 | -10.7 | 90 | 884 | 1082 | 267.9 | -46 -4 -42 -7 -44 0 -39 -13 -44 -40 | - -54 - +10 - -8 - -5 - - | 82% | 1390 / 0% | 193 / 12.5 |
| KEYS Short Organ - C | 2.97 | -4.9 | 148 | 696 | 1268 | 526.0 | -2 -18 -7 -21 0 -30 -28 -45 -43 -51 | +0 -15 -2 -19 -2 - -2 - - - | 98% | 1927 / 0% | 20 / 10.1 |
| KEYS Diluted Piano - C | 7.50 | -4.2 | 154 | 938 | 3952 | 259.7 | -17 0 -18 -22 -26 -31 -17 -18 -37 -30 | +0 +6 +3 +3 +12 - +15 +21 - - | 99% | 617 / 0% | 123 / 14.6 |
| PLUCK Hybrid String - C | 1.20 | -3.1 | 18 | 224 | 420 | 260.6 | -7 0 -17 -19 -20 -17 -14 -26 -30 -34 | +0 -2 -2 -22 +15 +16 +11 +2 +1 - | 97% | 666 / 0% | 194 / 27.8 |
| PLUCK Clarity - C | 0.98 | -5.8 | 22 | 330 | 400 | 177.8 | -80 -58 0 -51 -60 -14 -76 -73 -35 -77 | - - -33 - - -30 - - - - | 54% | 542 / 0% | 358 / 7.0 |
| PAD OB-6 - C | 10.50 | -10.1 | 2304 | 5930 | 6220 | 131.1 | -76 0 -76 -20 -86 -26 -85 -28 -86 -36 | - -2 - -5 - -4 - -3 - - | 100% | 271 / 0% | 428 / 12.2 |
| Fantasy - Korg M1 INSTR Old Strings High - C | 9.86 | -7.4 | 7782 | 1762 | 1948 | 260.1 | 0 -5 -8 -2 -9 -10 -19 -19 -20 -23 | +0 +19 +21 +17 +13 +22 +22 +22 +21 +21 | 95% | 741 / 0% | 36 / 15.0 |
| Fantasy - Korg M1 INSTR Old Strings Low - C | 14.46 | -8.7 | 2442 | 9524 | 10354 | 131.5 | 0 -6 -7 -1 -11 -16 -9 -5 -16 -13 | +0 -12 -4 -8 +4 -1 -3 +1 +0 -2 | 96% | 562 / 0% | 13 / 3.7 |
| Fantasy - Oberheim OB-X STRINGS Pulse Saw - C | 10.00 | -1.7 | 2152 | 6116 | 6894 | 260.8 | 0 -1 -2 -1 -7 -13 -12 -12 -14 -16 | +0 +9 +18 +7 +8 +8 +6 +10 +7 +23 | 92% | 1114 / 7% | 49 / 21.8 |
| Fantasy - Prophet 5 LEAD Brass - C | 12.87 | -6.4 | 300 | 11840 | 12252 | 65.2 | -1 0 -23 -16 -20 -16 -19 -16 -23 -21 | +0 +4 -3 +3 -1 +6 -2 +7 -1 -1 | 84% | 186 / 1% | 1 / 0.3 |
| Fantasy - Prophet 5 LEAD Brass Low - C | 15.34 | -5.5 | 1054 | 5282 | 13968 | 65.3 | 0 -9 -25 -14 -26 -26 -20 -30 -25 -22 | +0 -1 -1 +0 +4 +2 +1 -7 +2 -1 | 64% | 110 / 0% | 10 / 0.5 |
| Fantasy - Prophet 5 LEAD Brass High - C | 11.96 | -6.4 | 72 | 11278 | 11606 | 261.3 | -2 0 -44 -16 -16 -17 -19 -15 -45 -23 | +0 +2 - +4 -0 +4 -0 +3 - -1 | 100% | 648 / 3% | 0 / 0.4 |
| Fantasy - Prophet 5 LEAD Magic Low - C | 7.97 | -5.3 | 690 | 7094 | 7210 | 263.2 | 0 -5 -8 -12 -16 -19 -23 -25 -29 -31 | +0 -5 -11 -6 -8 -7 -8 -7 -21 - | 93% | 455 / 0% | 36 / 10.8 |
| Fantasy - Prophet 600 LEAD Aged - C | 7.50 | -1.3 | 274 | 5032 | 6428 | 260.2 | 0 -9 -15 -21 -29 -28 -32 -36 -39 -45 | +0 +2 -0 -7 +10 +1 - - - - | 100% | 306 / 0% | 24 / 10.1 |
| Fantasy - Juno-60 PLUCK Wood - C | 1.00 | -11.9 | 262 | 156 | 348 | 143.2 | -15 -8 -18 -17 -24 -29 -17 -41 0 -41 | -62 -65 +22 -42 -33 -40 +72 - +18 - | 0% | 271 / 0% | 8185 / 35.7 |
| Fantasy - Prophet 5 KEYS Relax High - C | 5.09 | -5.5 | 408 | 1330 | 3668 | 137.8 | -43 -44 -46 0 -50 -62 -58 -43 -67 -65 | - - - -84 - - - - - - | 0% | 520 / 0% | 328 / 13.4 |
| Cello | 11.61 | -2.9 | 2216 | 4484 | - | 43.0 | 0 -5 -14 -18 -12 -36 -21 -25 -19 -24 | +0 +8 -2 -2 +12 - +4 +14 +11 -87 | 9% | 64 / 0% | 476 / 2.2 |
| Solo Strings | 11.80 | 0.0 | 4700 | - | - | 43.2 | 0 -11 -9 -18 -12 -11 -20 -16 -15 -33 | +0 +10 -5 -0 -6 -2 -1 -1 -3 - | 72% | 94 / 0% | 12 / 3.1 |
| Bowing Organ | 0.65 | 0.0 | 192 | - | - | 43.2 | 0 -5 -13 -21 -2 -3 -21 -10 -28 -34 | +0 -11 -10 +3 +7 -8 -3 -8 -6 - | 52% | 117 / 0% | 25 / 0.9 |
| Choral Tonal Ambience - D | 30.80 | -15.9 | 7708 | 17932 | 19552 | 289.3 | -8 0 -2 -10 -12 -27 -41 -32 -21 -21 | +0 +34 +33 +56 +18 +49 - - +33 +31 | 59% | 2929 / 33% | 100 / 15.5 |
| Euphoria Dry One Shot 11 - G | 0.75 | -2.9 | 72 | 286 | 306 | 206.3 | 0 -0 -18 -23 -30 -34 -28 -26 -25 -20 | +0 +0 +4 +4 +3 - +6 +7 +4 +0 | 61% | 635 / 2% | 248 / 75.8 |
| Euphoria Dry One Shot 4 - D | 0.31 | -4.4 | 110 | 74 | 82 | 291.4 | 0 -0 -0 -10 -18 -13 -21 -25 -12 -18 | +0 +8 +10 +9 +10 +9 +9 +10 +19 +17 | 89% | 849 / 2% | 5028 / 53.9 |
| Euphoria Wet One Shot 7 - E | 2.50 | -12.2 | 38 | 302 | 1190 | 327.9 | -12 -1 0 -4 -16 -21 -27 -36 -30 -30 | +0 +23 -2 +13 -16 +27 +21 - - - | 90% | 1000 / 0% | 163 / 16.4 |
| Eternity Bass Guitar 2 - C | 1.66 | -3.0 | 8 | 1158 | 1510 | 65.4 | -4 0 -1 -9 -16 -23 -30 -39 -47 -47 | +0 -1 -2 +1 +0 +0 - - - - | 92% | 152 / 0% | 3 / 3.6 |
| Eternity Bass Guitar 8 - A | 4.27 | -5.3 | 18 | 2504 | 3396 | 55.0 | 0 -18 -9 -17 -17 -21 -24 -27 -32 -34 | +0 -1 -1 -3 -2 -3 -2 -2 - - | 13% | 75 / 0% | 34 / 0.9 |
| San Holo Free Acoustic Guitar Chord 3 - A Maj | 4.95 | -9.8 | 146 | 1304 | 4408 | 72.9 | -16 -7 0 -8 -20 -1 -36 -11 -24 -28 | +0 -1 +20 +18 +4 +18 - +16 +11 +15 | 63% | 376 / 0% | 181 / 3.6 |

### Trommeln, Snares, Claps, Rimshots (20)

Körper-Grundton im stärksten Maximum 60-500 Hz der ersten 80 ms nach der Spitze; Körper zu Rauschen: Energie 60-500 Hz gegen Energie über 1 kHz in dB; Teppich: Abfall des Anteils über 2 kHz auf -20 / -40 dB.

| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Körper-Grundton Hz | Körper zu Rauschen dB (60-500 Hz gegen > 1 kHz, erste 80 ms) | Anteil > 3 kHz (erste 80 ms) | Schwerpunkt Hz | Teppich (> 2 kHz): Abfall -20 / -40 dB ms |
|---|---|---|---|---|---|---|---|---|---|---|
| Frame Drum Large 2 | 6.21 | -1.9 | 4 | 320 | 972 | 55 | 21.0 | 0% | 150 | 136 / 506 |
| Frame Drum Medium 2 | 3.72 | -4.9 | 4 | 532 | 1358 | 92 | 41.5 | 0% | 96 | 116 / 908 |
| Frame Drum Small | 1.85 | -2.5 | 2 | 100 | 678 | 136 | 25.7 | 0% | 168 | 42 / 138 |
| Djembe 1 | 1.34 | -4.2 | 6 | 300 | 570 | 71 | 33.6 | 0% | 81 | 50 / 218 |
| Djembe 3 | 0.43 | -9.8 | 4 | 156 | 330 | 70 | 22.9 | 0% | 167 | 90 / 252 |
| Djembe Junior | 0.69 | -2.6 | 0 | 54 | 190 | 177 | 8.2 | 0% | 553 | 30 / 84 |
| Bongos 1 | 0.52 | -5.0 | 2 | 90 | 284 | 249 | 31.2 | 0% | 291 | 48 / 170 |
| Eterniity Snare 1 - C | 0.80 | -4.1 | 2 | 76 | 126 | 336 | -19.2 | 2% | 1555 | 76 / 126 |
| Eterniity Snare 5 - D# | 0.75 | -2.2 | 2 | 60 | 154 | 439 | -10.0 | 27% | 2816 | 52 / 146 |
| Eterniity Snare 8 - G | 1.61 | -2.0 | 4 | 56 | 154 | 413 | -12.4 | 4% | 1606 | 48 / 158 |
| Eternity Rimshot 1 | 0.12 | -0.3 | 2 | 40 | 68 | 427 | -15.0 | 8% | 1707 | 42 / 74 |
| Eternity Rimshot 4 | 0.17 | -4.3 | 6 | 38 | 60 | 282 | -8.8 | 8% | 1388 | 44 / 66 |
| Eternity Clap 3 | 0.44 | -0.4 | 14 | 62 | 114 | 434 | -17.3 | 11% | 1643 | 64 / 112 |
| Classic Boombap Snare - D# | 0.17 | -0.3 | 6 | 74 | 124 | 398 | -3.9 | 21% | 2011 | 90 / 158 |
| Dreams Lofi Snare 2 | 0.75 | -3.0 | 18 | 24 | 84 | 434 | 4.4 | 0% | 672 | 26 / 92 |
| Dreams Rimshot | 0.59 | -1.5 | 2 | 30 | 124 | 351 | -12.7 | 12% | 1830 | 30 / 124 |
| San Holo Free Snare 1 - C | 0.44 | 0.0 | 4 | 72 | 166 | 345 | -9.8 | 55% | 3328 | 56 / 138 |
| San Holo Free Snare 4 - E | 0.87 | -2.2 | 2 | 80 | 296 | 280 | -31.1 | 68% | 4044 | 84 / 320 |
| Heater Snare 2 | 0.78 | -1.0 | 2 | 186 | 298 | 247 | -1.9 | 26% | 2651 | 200 / 308 |
| Titan Snare 1 - C | 0.52 | -1.5 | 4 | 280 | 416 | 311 | -13.8 | 18% | 2178 | 228 / 404 |
