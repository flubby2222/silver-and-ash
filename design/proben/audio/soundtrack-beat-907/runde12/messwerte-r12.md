# Messwerte Runde 12 (Hub-Stück, #907)

Quellen: `bauen_r12.py` (Bau, Pegelabstand, Lautheit, Naht), `messen_r12_toms.py` (Einzelklänge), `messen_r12_stems.py` (Nachweis, Spuren, Stems, Dateien). Ablauf und Begründungen: `ablauf-r12.md`. Runde 11: `runde11/messwerte-r11.md`.

## Dateien

| Fassung | Datei | Dauer | Lautheit | Spektrogramm |
|---|---|---|---|---|
| a (Sinus-Tom) | `hub-r12-a-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r12-a-2x.png` |
| b (FM-Tom) | `hub-r12-b-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r12-b-2x.png` |
| Bezug r9-b | `runde9/hub-r9-b-2x.ogg` | 192,00 s | −23,13 LUFS | |

Schlag-Stems: `stems/hub-r12-{a,b}-schlag.ogg`, Spektrogramme `spektrogramme/hub-r12-{a,b}-schlag.png`. Weitere Stems bett, bass, motiv je Fassung. Prüfsummen der Roh-WAV: `wav-r12.sha256`.

## Pegel (Bau)

| | Mittel | Spitze | Nachregelung auf −23,13 LUFS | MIX drums |
|---|---|---|---|---|
| a | −23,88 dBFS | −6,05 dBFS | +0,12 dB | −0,72 dB |
| b | −23,89 dBFS | −6,11 dBFS | +0,11 dB | −0,53 dB |

Stems im Endpegel (RMS / Spitze dBFS): a bett −27,3 / −13,1, schlag −29,2 / −11,2, bass −31,1 / −18,4, motiv −34,2 / −17,2; b bett −27,3 / −13,1, schlag −29,2 / −11,3, bass −31,1 / −18,4, motiv −34,2 / −17,3.

Pegel je Teil (RMS / Spitze dBFS): a A −24,0 / −6,1, B −23,2 / −6,0, C −25,2 / −7,8, D −24,2 / −7,6, E −23,7 / −7,3, F −23,4 / −6,2; b A −24,0 / −6,1, B −23,2 / −6,1, C −25,2 / −7,8, D −24,2 / −7,7, E −23,7 / −7,3, F −23,4 / −6,2.

## Abstand zur Chorfläche (Fenster Takte 13 bis 16)

| Teil | r9-b | r12-a | r12-b |
|---|---|---|---|
| Kick | −1,4 | −1,4 | −1,4 |
| Snare | −11,5 | −11,5 | −11,5 |
| Toms | −11,7 | −11,7 | −11,8 |
| Hi-Hat | −28,9 | −28,9 | −28,9 |
| Bass | −0,7 | −0,7 | −0,7 |
| Glocke | −3,1 | −3,1 | −3,1 |
| Motiv | −5,6 | −5,6 | −5,6 |

Abgleich je Stimme (Faktor auf den Effektivwert der alten Toms): a Tom E 0,442, Tom B 0,491; b Tom E 0,497, Tom B 0,561 (jeweils ohne die −0,25 dB Trimmung von b). Spitze der Schlagwerk-Gruppe: r9-b 1,3207, a 1,2154, b 1,2424.

## Einzelklänge (trocken)

Siehe `ablauf-r12.md`, Abschnitt 2 (Grundton, Verlauf, Abfall auf −20 dB, Rauschanteil, Obertonanteil). Weitere Werte: Schwerpunkt Tom E / Tom B: r9-b 231 / 230 Hz, a 254 / 208 Hz, b 320 / 242 Hz. Anschlag (Spitze der ersten 10 ms gegen Gesamt-RMS): r9-b 20,7 / 21,7 dB, a 16,0 / 16,6 dB, b 17,9 / 18,4 dB.

## Tom-Spur (trocken, 54 Einsätze)

| Spur | Spitzen 40 bis 200 Hz | Rauschanteil | Flachheit |
|---|---|---|---|
| r9-b | 84,2 / 153,1 Hz | 6,3 % | −47,7 dB |
| r12-a | 84,1 / 197,2 Hz | 3,5 % | −61,4 dB |
| r12-b | 82,6 / 149,3 Hz | 49,0 % (Seitenbänder als Rauschen gezählt, kein Rauschen im Klang) | −60,2 dB |

## Schlag-Stems (Mittel über Fenster zu 8192 Samples)

| | RMS | Spitze | Rauschanteil | Flachheit | über 1,4 kHz | über 3 kHz | stärkste Spitzen 30 bis 1000 Hz | Schwerpunkt |
|---|---|---|---|---|---|---|---|---|
| r9-b | −26,2 | −8,1 | 3,8 % | −20,5 dB | 0,5 % | 0,3 % | 50,3 / 241,2 / 383,8 Hz | 475 Hz |
| r12-a | −26,2 | −8,2 | 3,5 % | −20,4 dB | 0,5 % | 0,3 % | 50,3 / 241,3 / 383,8 Hz | 486 Hz |
| r12-b | −26,2 | −8,2 | 5,5 % | −20,4 dB | 0,5 % | 0,3 % | 50,3 / 241,3 / 383,8 Hz | 477 Hz |

## Nachweis unveränderter Teile

Stimmen, Hi-Hat-Spur, Schlagwerk-Spur außerhalb der Tom-Fenster: exakt 0 Abweichung. Glocke, Chor, Bass, Motiv: dieselben Objekte. Fertige Stems nach Abzug der besten Verstärkung gegen r9-b: bett −32,7 / −33,7 dB (a / b), bass −36,2 / −37,1, motiv −47,4 / −48,2, schlag −18,2 / −14,3. Codec-Boden für inhaltsgleiche Stems (r11-a gegen r11-b): bett −27,4, bass −32,4, motiv −44,8 dB. Details in `ablauf-r12.md`, Abschnitt 5.

## Naht an der Doppelung (96 s)

| | Sprung | 99,9-%-Nachbar | |
|---|---|---|---|
| r9-b | 0,00084 | 0,01775 | ok |
| r12-a | 0,00080 | 0,01782 | ok |
| r12-b | 0,00077 | 0,01778 | ok |

Stem-Nähte: alle ok (Ausgabe `bauen_r12.py`).
