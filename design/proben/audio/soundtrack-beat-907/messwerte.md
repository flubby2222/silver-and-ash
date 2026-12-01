# Messwerte Runde 3 – `kampf-r3-a` (Issue #907)

Ein Stück, eine Schleife, 120 BPM, 16 Takte = 32,0 s, e-Moll, Schluss auf der Dominante H. Nichts davon ist gehört; alles hier sind Messungen und Aufbau.

**Tempo:** 120 BPM, weil es zwischen dem zu langsamen Marsch der Runde 1 (84) und dem zu hektischen Bruchschlag (140) liegt und ein Takt genau 2,0 s dauert (die Schleife schließt damit auf ganzen Sekunden).

## Datei, Pegel, Naht

| Datei | Länge | Spitze | Mittel (RMS) | Lautheit | < 300 Hz | 300–3000 Hz | > 3000 Hz |
|---|---|---|---|---|---|---|---|
| `kampf-r3-a.ogg` | 32,00 s | -6,3 dBFS | -24,0 dBFS | -23,4 LUFS | -1 dB | -10 dB | -24 dB |

Spektrogramm: `spektrogramme/kampf-r3-a.png`, Stems: `stems/spektrogramme/`.

**Naht:** Sprung 0,00031 gegen 0,03641 (99,9-%-Nachbarn); Datei zweimal hintereinander gespielt: 0,00095 gegen 0,03958, beide ok. Pegel an der Naht -0,8 dB gegen den Mittelwert. (Die interne Prüfung der WAV vor dem OGG-Schnitt: 0,00007 / 0,00065, ok.)
Ausnahme: der Stem `kampf-r3-a-bett.ogg` liegt knapp über der Grenze (0,00244 gegen 0,00238, doubled 0,00140 gegen 0,00226); das ist ein einzelner Chor-Stem, im Gesamtstück ist die Naht ok.

## Pegel je Schicht (Stems, im Endpegel des Stückes)

| Schicht | RMS | Spitze |
|---|---|---|
| Chorbett (Chor, Glocke, Hall) | -29,4 dBFS | -15,9 dBFS |
| Schlagwerk (Bassdrum, Pauken, Snare, Hi-Hat) | -31,6 dBFS | -14,5 dBFS |
| Bass (ohne Hall) | -27,3 dBFS | -15,7 dBFS |
| Motiv (Hochstimme, nach der PS1-Kette) | -33,9 dBFS | -15,6 dBFS |

Schlagwerk gegenüber Runde 1 c: Mischpegel -2,8 dB (Runde 1 c: -5 dB), dafür deutlich kürzere Klänge (Bassdrum fällt auf -40 dB nach 338 ms statt 1174 ms), also im Mittel leiser; Rohmischung der Schicht RMS -22,9 dBFS, Spitze -6,0 dBFS. Ob das die gewünschte „etwas leiser“-Stufe trifft, ist nicht gemessen gegen Runde 1 c im fertigen Stück, sondern nur geschätzt (Hörurteil nötig).

## 1. Warum klangen die Höhen der Runde 2 schräg

Hochton nach Hochton gemessen (`messen_hoehen.py`, ein Einzelton, Hann-Spektrum 16384 Punkte, Abweichung der Teiltöne von ganzzahligen Vielfachen des Grundtons in Cent).

| Ton | Grundton Hz | Teiltöne: Hz (Vielfaches k, Abweichung Cent, Pegel dB) |
|---|---|---|
| Runde 2 Glas E6 | 1318,5 | 1319 (k=1, 0, 0); 1560 (k=1, **+291**, -7); 1986 (k=2, **-491**, -8); 2637 (k=2, 0, -7); 3315 (k=3, **-306**, -13); 3510 (k=3, **-207**, -13); 3970 (k=3, +6, -16); 5493 (k=4, +70, -23) |
| Runde 2 Harfe G6 (FM 1:2) | 1568,0 | 1568 (0, 0); 4704 (k=3, 0, -12); 7840 (k=5, 0, -30) |
| Runde 2 Harfe E6 (FM 1:2) | 1318,5 | 1318 (0, 0); 3956 (k=3, 0, -14); 6593 (k=5, 0, -31) |
| Runde 2 Stimme H5 (±6 Cent, Vibrato) | 987,8 | 991 (+6); 1968 (k=2, -7, -13); 1981 (k=2, +5, -14); 2948 (k=3, -9); 2965 (+1); 2979 (+9, -16); 3932 (k=4, -9); 3943 (-4); 3955 (+2); 3970 (+8, -22) |
| Runde 3 Hochstimme E5 | 659,3 | 659 (0, 0); 1318 (k=2, 0, -8); 1978 (k=3, 0, -14); 2637 (k=4, 0, -22); 3296 (k=5, 0, -33); 3956 (k=6, 0, -35) … bis k=9, alle 0 Cent |
| Runde 3 Hochstimme B5 | 987,8 | 988 (0, 0); 1976 (k=2, 0, -8); 2963 (k=3, 0, -14); 3951 (k=4, 0, -22); 4939 (k=5, 0, -33) … bis k=9, alle 0 Cent |

| Ton | Energie außerhalb der harmonischen Linien (>50 Cent daneben) | > 11,025 kHz | > 16 kHz | stärkste unharmonische Spitzen |
|---|---|---|---|---|
| Runde 2 Glas E6 | **-4,0 dB** (40 % der Energie) | -120 | -120 | 1560 Hz -7 dB, 1986 Hz -8 dB |
| dasselbe nach PS1-Kette | -4,0 dB | -52,4 dB | -57,1 dB | gleich |
| Runde 2 Harfe G6 | -77,6 dB | -69,7 | -92,2 | – |
| dasselbe nach PS1-Kette | -35,4 dB | -49,3 | -53,0 | – |
| Runde 2 Harfe E6 | -79,4 | -69,7 | -112,8 | – |
| dasselbe nach PS1-Kette | -36,5 | -52,9 | -58,3 | – |
| Runde 2 Stimme H5 | -65,8 | -120 | -120 | – |
| dasselbe nach PS1-Kette | **-31,7** | -45,9 | -51,4 | – |
| Runde 3 Hochstimme E5 | -66,2 | -120 | -120 | – |
| dasselbe nach PS1-Kette | -42,1 | -60,1 | -68,0 | – |
| Runde 3 Hochstimme B5 | -74,4 | -120 | -120 | – |
| dasselbe nach PS1-Kette | -36,0 | -52,5 | -62,7 | – |

Befund:

- **Glas** (Glocken-Baustein `K.bell`): Teiltöne um -491, +291, -306 und -207 Cent neben den Vielfachen, ein Gutteil der Energie liegt auf unharmonischen Linien. Das ist ein Glocken-Spektrum, kein Ton mit klarer Tonhöhe: in der hohen Lage klingt es daneben.
- **Stimme** (Runde 2): Je Teilton ein Paar mit ±6 Cent Verstimmung plus Vibrato; bei 3.–5. Teilton schweben die Paare mit etwa 20–34 Hz, das ist der Rauheits-Bereich.
- **Harfe** (FM 1:2): selbst harmonisch (0 Cent), aber nach der Kette gilt dasselbe wie unten.
- **PS1-Kette (22,05 kHz, 4-Bit-ADPCM, Gauss)**: legt auf jeden Ton ein unharmonisches Rauschen. Außerhalb der Linien steigt die Energie je Ton um 31–43 dB (z. B. Stimme H5: -65,8 auf -31,7 dB), über 11 kHz um 20–45 dB. Bei der neuen Hochstimme ist es mit -36 bis -42 dB niedriger, aber vorhanden.
- **Zwei hohe Töne gleichzeitig**: Große Sekunde (MIDI 83/85: 121 Hz Abstand bei 161 Hz kritischer Bandbreite) liegt im Rauheitsbereich, ebenso 88/90 und 76/78. Die kleine Terz 83/86 (187 Hz) und 88/91 (249 Hz) liegt darüber; bei E5/G5 (125 Hz gegen 129 Hz Band) ist sie knapp darunter. Das Motiv ist deshalb einstimmig geführt; nie zwei Hochtöne gleichzeitig.

**Entscheidung:** Die Hochstimme (Motiv) wird **nach** der PS1-Kette zugemischt (`MOTIV_NACH_KETTE = True`), die Kette selbst bleibt unverändert für Chor, Glocke, Bass und Schlagwerk. Gemessen: Rauschen außerhalb der Linien -66,2 dB (E5) beziehungsweise -74,4 dB (B5) statt -42,1 und -36,0 dB nach der Kette. Die Stimme ist rein additiv aus ganzzahligen Teiltönen 1 bis 9 (Pegel 0, -8, -14, -22, -33 … dB, gemessen bei 0 Cent Abweichung), ohne Vibrato, Verstimmung oder Gleiten, in gleichstufiger Stimmung.

## 2. Messvorlagen (nur Zahlen, nur gelesen)

Zehn Dateien aus zwei Sample-Paketen, mit eigenem Python-Skript (`python -I messen_vorlagen.py`) nur lesend gemessen; nichts kopiert, nichts abgespielt, nichts im Repository. Die Hüllkurve nutzt 10-ms-RMS-Fenster (2 ms Raster), Anstieg von -20 dB bis zur Spitze, Abfall von der Spitze bis -20 / -40 dB; Teiltöne aus dem Spektrum 40 ms nach der Spitze (Körper); Schwerpunkt/Anteil > 3 kHz für Anschlag (2048 Punkte ab 2 ms vor der Spitze) und Körper. Gewählt wurden Rahmentrommeln und Conga (für Pauken), Bass, Glocke, Tasten, Pads (für Chor/Bett und Hochstimme); die beiden 808-Stücke (Bassdrum, Snare) nur als Zahlenvergleich für Anschlag und Abfall, im Klang nicht übernommen (kein Trap- oder Hip-Hop-Klang).

| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Teiltöne (Hz, Verhältnis, dB) | Schwerpunkt Hz Anschlag / Körper | Anteil > 3 kHz Anschlag / Körper |
|---|---|---|---|---|---|---|---|---|---|
| Frame Drum Large 1 | 4,50 | -1,2 | 2 | 94 | 2814 | 52,1 | 52 (x1,00, 0 dB); 95 (x1,82, -6); 143 (x2,75, -4); 190 (x3,66, -12); 295 (x5,67, -23); 343 (x6,59, -25) | 95 / 92 | 0 % / 0 % |
| Frame Drum Medium 1 | 2,93 | -1,4 | 2 | 170 | 920 | 92,8 | 93 (x1,00); 164 (x1,77, -21); 281 (x3,03, -27); 385 (x4,15, -30); 398 (x4,29, -23); 572 (x6,17, -30) | 139 / 99 | 0 % / 0 % |
| Conga 1 | 0,80 | -3,1 | 2 | 222 | 460 | 59,6 | 60 (x1,00, -6); 144 (x2,42, 0); 221 (x3,70, -11); 233 (x3,91, -15); 306 (x5,13, -18); 322 (x5,40, -19) | 171 / 140 | 0 % / 0 % |
| 808 Mob Kick 1 F# | 0,29 | -1,0 | 6 | 118 | 162 | 36,2 | 36 (x1,00); 67 (x1,86, -28); 122 (x3,36, -23); 147 (x4,05, -33); 174 (x4,80, -38) | 91 / 38 | 0 % / 0 % |
| 808 Mob Snare 1 D# | 0,43 | -1,5 | 0 | 46 | 52 | 48,8 | 49 (x1,00); 61 (x1,25, -2); 79 (x1,62, -5); 89 (x1,83, -5); 110 (x2,26, -5); 131 (x2,69, -6) | 2504 / 2445 | 32 % / 31 % |
| Apex BASS Deep C | 1,06 | -4,5 | 110 | 440 | 714 | 65,5 | 33 (x0,50, -13); 65 (x1,00, -9); 98 (x1,50, 0); 131 (x1,99, -16); 226 (x3,46, -25); 261 (x3,98, -26) | 100 / 94 | 0 % / 0 % |
| Apex BELL Glock C | 6,36 | -3,2 | 10 | 526 | 3144 | 527,1 | 499 (x0,95, -20); 527 (x1,00, 0); 542 (x1,03, -23); 555 (x1,05, -18); 1447 (x2,75, -12); 2830 (x5,37, -8) | 2031 / 1059 | 1 % / 0 % |
| Apex KEYS Lullaby C | 3,14 | -5,1 | 28 | 596 | 1860 | 523,4 | 459 (x0,88, -28); 481 (x0,92, -20); 493 (x0,94, -18); 523 (x1,00, 0); 561 (x1,07, -31); 1565 (x2,99, -15) | 541 / 575 | 0 % / 0 % |
| Apex PAD Dark Dreams C | 5,47 | -9,1 | 716 | 2530 | 3754 | 257,6 | 258 (x1,00); 518 (x2,01, -4); 774 (x3,01, -11); 786 (x3,05, -8); 995 (x3,86, -12); 1286 (x4,99, -13) | 598 / 600 | 0 % / 0 % |
| Apex PAD Haunted C | 9,46 | -10,3 | 6628 | 2444 | 2758 | 259,8 | 260 (x1,00); 275 (x1,06, -19); 519 (x2,00, -2); 543 (x2,09, -14); 779 (x3,00, 0); 794 (x3,05, -4) | 679 / 570 | 0 % / 0 % |

Was daraus für die eigenen Klänge folgt:

- Die Rahmentrommel hat Teiltöne 1 : 1,82 : 2,75 : 3,66 : 5,67 (Pegel 0, -6, -4, -12, -23 dB) und einen Anstieg von 2 ms, das Pad-Material dagegen harmonische Vielfache (x2,00, x3,00). Pauken (`tom3`) bekamen deshalb diese Fell-Teiltöne und zwei Abfallstufen (Anschlag, Körper); die Vielfachen der Pads gelten für die Hochstimme (rein harmonisch, 1 bis 9).
- Alle Trommeln haben praktisch nichts über 3 kHz im Körper (0 %), die Höhen kommen nur im Anschlag (Snare: 32 %). Daher: Klick tief gefiltert (Bassdrum: Rauschen unter 900 Hz, Pauke unter 1,2 kHz), Höhen der Snare in eigener Schicht mit eigenem, kürzerem Abfall.
- Abfall der Bassdrum: Vorlage -20 dB nach 118 ms, -40 dB nach 162 ms; Runde-1-c-Bassdrum 624 / 1174 ms (zu lang, matschig im Bass), jetzt 146 / 338 ms.

### Vorher / Nachher der eigenen Klänge (Runde 1 c gegen Runde 3, gleiche Messung, `messen_vorher_nachher.py`)

| Klang | Runde | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Schwerpunkt Hz Anschlag / Körper | Anteil > 3 kHz Anschlag / Körper |
|---|---|---|---|---|---|---|---|---|---|
| Bassdrum | 1 c | 1,44 | 0,3 | 26 | 624 | 1174 | 52,3 | 89 / 52 | 0 % / 0 % |
| Bassdrum | 3 | 0,90 | 1,1 | 10 | 146 | 338 | 41,9 | 59 / 42 | 0 % / 0 % |
| Snare | 1 c | 0,50 | -0,2 | 2 | 310 | – | 210,0 | 467 / 663 | 4 % / 7 % |
| Snare | 3 | 0,40 | -0,1 | 2 | 104 | 198 | 190,0 | 1757 / 3752 | 21 % / 52 % |
| Geisterschlag | 1 c | 0,25 | -0,7 | 2 | 128 | 238 | 210,0 | 420 / 434 | 3 % / 4 % |
| Geisterschlag | 3 | 0,20 | -0,2 | 0 | 58 | 108 | 190,1 | 1262 / 3298 | 15 % / 46 % |
| Hi-Hat | 1 c | 0,10 | -5,3 | 0 | 44 | 84 | 9303 | 8378 / 8349 | 99 % / 99 % |
| Hi-Hat | 3 | 0,10 | -5,3 | 0 | 44 | 84 | 9303 | gleicher Klang | – |
| Pauke H1 (neu) | 3 | 0,80 | -2,0 | 0 | 100 | 296 | 61,8 | 100 / 74 | 0 % / 0 % |
| Pauke E2 (neu) | 3 | 0,80 | -3,2 | 0 | 104 | 312 | 82,4 | 133 / 99 | 0 % / 0 % |

Die Pauken haben die Fell-Teiltöne 62 / 112 / 170 / 226 Hz (x1,00 / 1,82 / 2,75 / 3,66; 0 / -10 / -11 / -25 dB). Die Snare trägt nach der Messung viel Höhe (52 % über 3 kHz im Körper, die 808-Snare der Vorlage 31 %): sie ist heller geworden als Runde 1 c, eine Stelle, die der Mensch beurteilen muss.

## Abweichungen von der Audio Bible

Keine bewussten; der Chor und die Kette sind unverändert aus Runde 1 c. Die Hochstimme läuft nach der Kette (siehe oben), das ist die einzige Abweichung im Signalweg.
