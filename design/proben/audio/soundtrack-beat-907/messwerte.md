# Messwerte Runde 13 (Hub-Stück, #907)

Quellen: `bauen_r13.py` (Bau, Pegelabstand, Lautheit, Naht), `messen_r13.py` (Einzelklänge), `messen_r13_stems.py` (Nachweis, Spuren, Stems, Dateien), `bauen_einzelproben_r13.py`. Ablauf und Begründungen: `ablauf-r13.md`. Runde 12: `runde12/messwerte-r12.md`.

## Dateien

| Fassung | Datei | Dauer | Lautheit | Spektrogramm |
|---|---|---|---|---|
| a (tonaler Synth-Schlag) | `hub-r13-a-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r13-a-2x.png` |
| b (FM-Schlag mit Klick) | `hub-r13-b-2x.ogg` | 192,00 s | −23,12 LUFS | `spektrogramme/hub-r13-b-2x.png` |
| Bezug r9-b | `runde9/hub-r9-b-2x.ogg` | 192,00 s | −23,13 LUFS | |

Schlag-Stems: `stems/hub-r13-{a,b}-schlag.ogg`, Spektrogramme `spektrogramme/hub-r13-{a,b}-schlag.png`. Weitere Stems bett, bass, motiv je Fassung. Prüfsummen der Roh-WAV: `wav-r13.sha256`.

Einzelproben (vier Schläge, −20 LUFS): `einzelproben-r13/{a,b}-{snare,geisterschlag}.ogg`. Verstärkung a Snare −2,15, a Geist −0,35, b Snare −4,25, b Geist −2,85 dB; Spitze −5,15 / −3,35 / −7,25 / −5,85 dBFS; Schwerpunkt der Datei 292 / 298 / 881 / 1047 Hz.

## Pegel (Bau)

| | Mittel | Spitze | Nachregelung auf −23,13 LUFS | MIX drums |
|---|---|---|---|---|
| a | −23,87 dBFS | −6,03 dBFS | +0,13 dB | 0,00 dB |
| b | −23,91 dBFS | −6,07 dBFS | +0,09 dB | 0,00 dB |

Stems im Endpegel (RMS / Spitze dBFS): a bett −27,3 / −13,1, schlag −29,2 / −11,1, bass −31,1 / −18,4, motiv −34,2 / −17,2; b bett −27,3 / −13,1, schlag −29,3 / −11,2, bass −31,2 / −18,5, motiv −34,2 / −17,3.

Pegel je Teil (RMS / Spitze dBFS): a A −23,9 / −6,1, B −23,1 / −6,0, C −25,2 / −7,8, D −24,2 / −7,6, E −23,7 / −7,4, F −23,4 / −6,2; b A −24,0 / −6,2, B −23,2 / −6,1, C −25,3 / −7,8, D −24,2 / −7,7, E −23,7 / −7,4, F −23,4 / −6,3.

## Abstand zur Chorfläche (Fenster Takte 13 bis 16)

Kick −1,4, Snare −11,5, Toms −11,7, Hi-Hat −28,9, Bass −0,7, Glocke −3,1, Motiv −5,6: in r9-b, r13-a und r13-b gleich (auf 0,1 dB). Abgleich je Stimme: a Snare 0,717, Geist 0,734; b 0,650 / 0,642. Spitze der Schlagwerk-Gruppe: r9-b 1,3207, a 1,3207, b 1,3208.

## Einzelklänge (trocken)

| Klang | Grundton | Abfall −20 dB | Rauschanteil | Obertonanteil | Schwerpunkt | Anschlag/RMS | Energie > 1,4 kHz |
|---|---|---|---|---|---|---|---|
| Snare r9-b | 235,5 Hz | 72 ms | 10,1 % | 11,9 % | 566 Hz | 16,1 dB | 6,9 % |
| Snare a | 235,3 Hz | 73 ms | 4,3 % | 0,9 % | 239 Hz | 16,8 dB | 0,0 % |
| Snare b | 235,3 Hz | 70 ms | 3,9 % | 2,3 % | 249 Hz | 16,0 dB | 0,0 % |
| Geist r9-b | 236,2 Hz | 51 ms | 16,2 % | 18,0 % | 846 Hz | 15,1 dB | 13,0 % |
| Geist a | 235,8 Hz | 47 ms | 4,3 % | 1,3 % | 240 Hz | 15,6 dB | 0,0 % |
| Geist b | 235,7 Hz | 51 ms | 4,0 % | 3,2 % | 254 Hz | 14,7 dB | 0,1 % |

## Schlag-Stem und Spur

Schlag-Stem: Schwerpunkt r9-b 475, a 296, b 752 Hz; Energie über 1,4 kHz 0,5 / 0,0 / 1,6 %; über 3 kHz 0,3 / 0,0 / 0,4 %; RMS −26,2 / −26,1 / −26,2 dBFS; Rauschanteil 3,8 / 3,6 / 5,7 %. Snare-Spur (nur Snare und Geisterschlag, trocken): stärkste Spitze 240,8 / 243,2 / 237,5 Hz, Rauschanteil 18,6 / 6,2 / 30,9 % (b: FM-Seitenbänder zählen im Maß als Rauschen).

## Nachweis und Nähte

Schlagwerk-Spur außerhalb der Snare-/Geisterschlag-Fenster: Abweichung exakt 0 (a und b); Hi-Hat-Spur 0; Glocke, Chor, Bass, Motiv identische Objekte. Stems gegen r9-b (Rest gegen Stem): bett −32,3 / −32,6 dB, bass −36,2 / −37,4, motiv −47,1 / −48,4, schlag −8,1 / −11,7 (a / b). Naht der Doppeldateien: Sprung 0,00089 / 0,00084 gegen 99,9-%-Nachbar 0,0070 / 0,0284: ok. Stem-Nähte: alle ok.
