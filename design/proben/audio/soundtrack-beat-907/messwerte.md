# Messwerte Runde 5 (Hörprobe Soundtrack mit Beat, #907)

Zwei Dateien, 120 BPM, 16 Takte = 32,0 s, Bett, Bass, Schlagwerk-Aufbau, Form und Tonfolge wie r4-b (Runde 4 liegt unter `runde4/`). Nichts davon ist gehört; alles hier sind Messungen und Aufbau.

- `kampf-r5-a.ogg`: das gestrichene Instrument entfällt, **der Chor singt das Motiv** (gleiche Tonfolge E G F# E H / E G F# D E, gleiche Lage wie r4, also E4 bis H3). Die Snare ist zurückgenommen (Spitze, Anschlag, Abfall). Stems: `stems/kampf-r5-a-{bett,schlagwerk,bass,motiv}.ogg`.
- `kampf-r5-b.ogg`: wie r5-a, aber die Snare unverändert aus r4-b.

Erzeuger: `bauen_r5.py --aus . [--motiv-db -11]` (Chorbett wird in `SILVERASH_MUSIK_CACHE` zwischengespeichert). Prüfsummen der Roh-WAV: `wav.sha256`. Für die Maskierung entstanden Bett- und Motiv-Stem kurz als WAV in einem Temp-Ordner (nicht im Repository).

## Dateien und Naht

| Datei | Länge | Spitze | Mittel | Lautheit | Naht (Sprung gegen 99,9-%-Nachbar, links; rechts; ogg dekodiert) |
|---|---|---|---|---|---|
| `kampf-r5-a.ogg` | 32,00 s | -7,6 dBFS | -24,0 dBFS | -23,9 LUFS | 0,00012 ≤ 0,01355; 0,00433 ≤ 0,01370 ok |
| `kampf-r5-b.ogg` | 32,00 s | -7,8 dBFS | -24,0 dBFS | -23,7 LUFS | 0,00027 ≤ 0,03180; 0,00320 ≤ 0,03189 ok |

Naht je Datei vor der Kodierung (Roh-WAV, einfach und doppelt gelegt, links / rechts): r5-a 0,00069 ≤ 0,01411 und 0,00115 ≤ 0,01424 ok; r5-b 0,00070 ≤ 0,03306 und 0,00111 ≤ 0,03319 ok.
Naht der Stems von r5-a (Roh-WAV, einfach und doppelt): Bett 0,00013 ≤ 0,00252 und 0,00072 ≤ 0,00241 ok; Schlagwerk 0,00000 ≤ 0,01406 ok; Bass 0,00007 ≤ 0,00280 ok; Motiv 0,00062 ≤ 0,00318 und 0,00047 ≤ 0,00413 ok. Alle ok.

## Pegel je Schicht (Stems im Endpegel, Effektivwert / Spitze) gegen Runde 4

| Schicht | r4-b | r5-a | r5-b |
|---|---|---|---|
| Chorbett | -29,3 / -15,7 | -28,9 / -15,4 | -29,1 / -15,6 |
| Schlagwerk | -31,2 / -14,2 | -32,0 / -14,0 | -31,1 / -14,1 |
| Bass | -27,2 / -15,5 | -26,8 / -15,2 | -27,0 / -15,4 |
| Motiv | -36,2 / -22,4 | -38,4 / -20,8 | -38,6 / -21,0 |

(Endfaktor g ist wegen des anderen Motivs und der leiseren Snare leicht verschieden, deshalb bewegen sich auch Bett und Bass um 0,2 bis 0,5 dB.)

## Das Motiv als Chorstimme

Aufbau: derselbe Erzeuger wie das Bett (`musik_klang.choir_raw`: drei Impulszug-Stimmen, -7 / 0 / +7 Cent, Vibrato 4,4 bis 5 Hz, Tiefe 0,4 %) und dieselbe Vokalformung (`choir_post`, u über o zurück zu u über die Schleife, gleiche Formantpegel), aber Einsatz 0,16 s statt 1,6 s und Ausklang 0,5 s statt 1,8 s, damit Töne einzeln erkennbar sind. Kein Tiefanteil (`LOW` = 0), gleicher Hall wie das Bett (Send 0,5). Die Teiltöne sind ganzzahlige Vielfache (Regel 17 (1)); das ±7-Cent-Verstimmen erzeugt ein langsames Schweben wie im Bett (bei Teilton 1 von E4 etwa 1,3 Hz, bei höheren Teiltönen schneller, aber diese liegen unter -23 dB).

| Klang | Dauer s | Spitze | Anstieg ms | Grundton Hz | Teiltöne 1-10 (dB gegen den stärksten) | Tonanteil | Schwerpunkt Hz / Anteil > 3 kHz | Bewegung 1 s (Cent / dB Spitze-Spitze) |
|---|---|---|---|---|---|---|---|---|
| r5 Chorstimme E4 (geformt, 1,4 s) | 1,90 | -23,2 | 200 | 329,6 (fest vorgegeben) | 0 -23 -26 -48 -58 -68 -74 -62 -86 -73 | 98 % | 336 / 0 % | 45 / 13,4 |
| r4 gestrichen E4 (0,75 s) | 0,89 | -6,9 | 102 | 329,6 | 0 -6 -12 -16 -19 -23 -25 -28 -31 -33 | 100 % | 456 / 0 % | 12 / 11,7 |
| Bett Chor E3 (3 s, geformt) | 4,80 | -14,4 | 462 | 164,8 (fest vorgegeben) | 0 -30 -38 -65 -50 -58 -73 -73 -93 -80 | 89 % | 165 / 0 % | 85 / 16,6 |

Gegenüber dem gestrichenen Instrument ist die Chorstimme dunkler (Teilton 2 bei -23 statt -6 dB, Schwerpunkt 336 statt 456 Hz, nichts über 3 kHz), hat den Klang des Bettes (derselbe Erzeuger) und einen langsameren Einsatz (200 ms gegen 102 ms). Hinweis zur Messung: Die automatische Grundtonsuche liefert bei den formantgeformten Chorstimmen falsche Werte (Oktav- und Quintfehler durch das Vibrato und die geformten Teiltöne); darum ist der Grundton hier fest vorgegeben (329,63 Hz für E4). Die Bewegung von 45 Cent ist ein Messwert des 4096er-Fensters bei drei verstimmten, vibrierenden Stimmen und kein eingestelltes Vibrato (das ist ±7 Cent).

### Abstand zum Bett

Effektivwert des Motiv-Stems gegen den Bett-Stem: -9,5 dB (r4-b: -6,9 dB). In der Spitze 5,4 dB tiefer (r4-b: 6,7 dB). Mischpegel des Motivs -11,0 dB (Roh-Spitze, nach Peak-Normalisierung; bei -6,0 dB lagen die Teiltöne im Mittel um 5 dB höher, dort war das Motiv im Effektivwert 4,5 dB unter dem Bett). Hallsend 0,5 wie das Bett.

Maskierung (Energie des Motivs in der kritischen Band um den Teilton gegen die Energie des Bett-Stems in derselben Band, 0,15 s nach dem Einsatz, 13 Motivtöne, `messen_maskierung.py`; positiv = das Motiv überragt das Bett):

| | Teilton 1 | Teilton 2 | Teilton 3 |
|---|---|---|---|
| Mittel r5-a | +17,3 dB | +34,9 dB | +29,8 dB |
| kleinster / größter Wert | +9,7 / +25,0 | +30,4 / +43,5 | +20,9 / +37,5 |
| Mittel r4-b (zum Vergleich) | +19,6 dB | +46,9 dB | +45,3 dB |

Das Motiv bleibt in allen Bändern und bei allen Tönen über dem Bett (kleinster Wert +9,7 dB gegen +5,1 dB in Runde 4), liegt im Mittel aber 2,3 dB (Teilton 1) bis 15 dB (Teilton 3) näher am Bett als r4-b, weil der Chor weniger obere Teiltöne hat. Lücke im Bett: keine (nicht nötig nach diesen Zahlen). Ob eine Chorstimme vor dem Chorbett hörbar bleibt oder verschwimmt, ist nicht messbar entschieden.

## Snare vorher / nachher (trocken, einzeln, Messung am Klang)

| Merkmal | r3 | r4 (= r4-b, r5-b) | r5-a |
|---|---|---|---|
| Spitze des Klangs | -0,1 dBFS | -0,2 dBFS | **-4,8 dBFS** (-4,6 dB) |
| Spitze in den ersten 3 ms (Stockanschlag) | | -1,3 dBFS | **-9,5 dBFS** (-8,2 dB) |
| Effektivwert der ersten 30 ms | | -4,9 dBFS | **-10,6 dBFS** (-5,7 dB) |
| Anstieg bis zur Spitze | 2 ms | 4 ms | 4 ms (Fell setzt in 4 ms ein statt in 1,2 ms; Stock-Rauschstoß halb so laut) |
| Abfall -20 dB / -40 dB | 104 / 198 ms | 102 / 192 ms | **74 / 144 ms** |
| Teppich (> 2 kHz) Abfall -20 / -40 dB | 120 / 228 ms | 94 / 174 ms | 60 / 116 ms |
| Körper-Grundton | 193 Hz | 238 Hz | 238 Hz |
| Körper zu Rauschen (60-500 Hz gegen > 1 kHz, 80 ms) | 2,8 dB | 6,4 dB | 8,9 dB |
| Anteil > 3 kHz / Schwerpunkt | 27 % / 2070 Hz | 13 % / 1090 Hz | 8 % / 773 Hz |
| Geisterschlag, Spitze | | -0,2 dBFS | -5,0 dBFS |

Was geändert wurde (Beschluss nach dem Hinweis, dass „dominant“ eher die Spitze und den Anschlag meint): Pegel -4,5 dB (`SNARE_GAIN` 0,596), Stockanschlag von 0,55 auf 0,28, Einschwingen des Fells 4 ms statt 1,2 ms, Abfall kürzer (Fell tau 0,030 s statt 0,040 s, Teppich 0,022 s statt 0,035 s, Geisterschlag 0,022 / 0,020 s statt 0,030 / 0,030 s). Der Mischpegel der anderen Trommeln ist nicht verändert.

### Schlagwerk im Mix gegen Runde 1 c

| | Effektivwert | Spitze |
|---|---|---|
| Runde 1 c | -28,9 dBFS | -17,6 dBFS |
| r4-b | -31,2 dBFS | -14,2 dBFS |
| r5-a | -32,0 dBFS | -14,0 dBFS |
| r5-b | -31,1 dBFS | -14,1 dBFS |

Die Spitze der Schlagwerk-Schicht setzt die **große Trommel** (Kick), nicht die Snare; deshalb ändert die leisere Snare die Spitze der Schicht nicht (die Schicht wird auf eine feste Spitze skaliert, die Kick bestimmt sie). Die Snare allein lag in r4-b etwa bei -17,5 dBFS im Stem und liegt in r5-a rechnerisch (Klangspitze -4,6 dB) bei etwa -22 dBFS, also 4 bis 5 dB unter der Spitze von Runde 1 c. Die Forderung „Spitze der ganzen Schicht nicht über -17,6 dBFS“ ist mit diesem Aufbau nicht erfüllt (+3,6 dB, der Kick wegen); sie zu erfüllen hieße, die ganze Schicht um 3,6 dB zu senken (Effektivwert dann etwa -35,6 dBFS gegen -28,9 in Runde 1 c) oder den Kick-Anschlag zu mildern.
