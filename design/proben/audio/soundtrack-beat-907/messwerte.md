# Messwerte Runde 11 (Hub-Stück, #907)

Quellen: `bauen_r11.py` (Bau, Pegelabstand, Lautheit, Naht), `messen_r11.py` und `messen_r11_ersatz.py` (Einzelklänge), `messen_r11_stems.py` (Stems und Dateien). Rundenablauf und Begründungen: `ablauf-r11.md`. Die Zahlen der Runde 10 stehen in `runde10/messwerte-r10.md`.

## Dateien

| Fassung | Datei | Dauer | Lautheit | Spektrogramm |
|---|---|---|---|---|
| a (Snare, Ghost, Hi-Hat ersetzt) | `hub-r11-a-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r11-a-2x.png` |
| b (ganzes Schlagwerk ersetzt) | `hub-r11-b-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r11-b-2x.png` |
| Bezug r9-b | `runde9/hub-r9-b-2x.ogg` | 192,00 s | −23,13 LUFS | |

Schlag-Stems mit Spektrogramm: `stems/hub-r11-a-schlag.ogg`, `stems/hub-r11-b-schlag.ogg`, `spektrogramme/hub-r11-{a,b}-schlag.png`. Weitere Stems: bett, bass, motiv je Fassung. Prüfsummen der Roh-WAV: `wav-r11.sha256`.

## Pegel der Mischung (Zeilen des Baus)

| | Mittel | Spitze | Nachregelung auf −23,13 LUFS |
|---|---|---|---|
| a | −23,88 dBFS | −6,06 dBFS | +0,12 dB |
| b | −23,51 dBFS | −7,99 dBFS | +0,49 dB |

Stems im Endpegel (RMS, Spitze, dBFS): a bett −27,3 / −13,1, schlag −29,2 / −11,2, bass −31,1 / −18,4, motiv −34,2 / −17,3; b bett −26,9 / −12,8, schlag −29,5 / −14,4, bass −30,8 / −18,1, motiv −33,9 / −16,9. Hinweis: Weil b um 0,49 dB nachgeregelt wird, liegen dort alle Spuren um etwa 0,4 dB höher als in a; die Abstände zwischen den Spuren stehen unten.

Pegel je Teil der Mischung (RMS, Spitze dBFS):

| Teil | Takte | a | b |
|---|---|---|---|
| A Raum | 1-8 | −24,0 / −6,1 | −23,5 / −8,9 |
| B Einsatz | 9-16 | −23,2 / −6,1 | −22,9 / −9,5 |
| C Chor und Beat | 17-24 | −25,2 / −7,7 | −24,8 / −10,3 |
| D Beat und Bass | 25-32 | −24,2 / −7,6 | −23,7 / −9,6 |
| E Solo | 33-40 | −23,7 / −7,4 | −23,4 / −8,0 |
| F Voll | 41-48 | −23,4 / −6,2 | −22,9 / −8,5 |

## Abstand der Teile zur Chorfläche (korrigierte Messung)

| Teil | r9-b | r11-a | r11-b |
|---|---|---|---|
| Kick | −1,4 | −1,4 | −2,1 |
| Snare | −11,5 | −11,5 | −11,5 |
| Toms | −11,7 | −11,7 | −11,8 |
| Hi-Hat | −28,9 | −28,9 | −28,9 |
| Chorfläche (Pegel −23,1 dB) | 0,0 | 0,0 | 0,0 |
| Bass | −0,7 | −0,7 | −0,7 |
| Glocke | −3,1 | −3,1 | −3,1 |
| Motiv | −5,6 | −5,6 | −5,6 |

Abgleich je Ersatzstimme (Faktor auf den Effektivwert der ersetzten Stimme): Snare 0,533, Ghost 0,540, Hi-Hat 0,511, Kick 0,769, Tom E 0,462, Tom B 0,465. Spitze der Schlagwerk-Gruppe: r9-b 1,3207, a 1,3222, b 0,8128 (Korrektur `MIX["drums"]` a +0,01 dB, b −4,22 dB).

## Schlag-Stems (Mittel über Fenster zu 8192 Samples)

| | RMS | Spitze | Rauschanteil | Flachheit | Energie über 1,4 kHz | über 3 kHz | stärkste Spitzen 30-1000 Hz | Schwerpunkt |
|---|---|---|---|---|---|---|---|---|
| r9-b | −26,2 dBFS | −8,1 dBFS | 3,8 % | −20,5 dB | 0,5 % | 0,3 % | 50,3 / 241,2 / 383,8 Hz | 475 Hz |
| r11-a | −26,2 dBFS | −8,1 dBFS | 3,4 % | −39,0 dB | 0,2 % | 0,1 % | 50,3 / 235,6 / 471,3 Hz | 392 Hz |
| r11-b | −26,4 dBFS | −11,5 dBFS | 3,7 % | −35,8 dB | 0,2 % | 0,1 % | 42,1 / 235,6 / 471,3 Hz | 402 Hz |

Das Rauschmaß im Stem ändert sich kaum, weil Kick und Toms den Stem dominieren (siehe `ablauf-r11.md`, Abschnitt 7). Deutlich ist der Einzelklang: Snare 10,1 auf 2,3 %, Ghost 16,2 auf 2,6 %, Hi-Hat 95,8 auf 3,5 %.

## Naht an der Doppelung (96 s)

| | Pegel ±1 s um die Naht | Sprung | 99,9-%-Nachbar | |
|---|---|---|---|---|
| r9-b | −26,3 dBFS | 0,00084 | 0,01775 | ok |
| r11-a | −26,3 dBFS | 0,00087 | 0,00878 | ok |
| r11-b | −26,0 dBFS | 0,00087 | 0,00903 | ok |

Beim Bau zusätzlich je Stem: alle Nähte ok (Sprünge ab 0,00000 bis 0,00116, Nachbarn 0,0018 bis 0,0097).

## Regel 20 (2), Snare-Einzelklang

| | Spitze | Abfall auf −20 dB | Schwerpunkt | Anteil über 3 kHz |
|---|---|---|---|---|
| r4-b (Vorlage) | −0,2 dB | 102 ms | 1090 Hz | 13,4 % |
| r9-b (Kit von r5-a, 235 Hz) | −4,8 dB | 74 ms | 773 Hz | 8,5 % |
| Ghost r9-b | −5,0 dB | 54 ms | 903 Hz | 10,5 % |
| r11-Ersatz Snare (ungeregelt) | +1,2 dB | 198 ms | 359 Hz | 2,4 % |
| r11-Ersatz Ghost (ungeregelt) | +0,5 dB | 116 ms | 329 Hz | 0,5 % |
