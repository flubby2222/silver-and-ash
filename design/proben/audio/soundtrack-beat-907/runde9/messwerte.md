# Messwerte Hub-Stück, Runde 9 (#907)

Erzeugt mit `bauen_r9.py` (Stufen a und b, je zwei Durchläufe = 192 s), nachgemessen mit ffmpeg (EBU R128 und loudnorm) und einer Zählung der Samples. Pegelabstände je Instrument und Naht stehen in `ablauf-r9.md`.

| Datei | Länge | Mittel (dBFS) | Spitze (dBFS) | Lautheit (LUFS) | Spektrogramm |
|---|---|---|---|---|---|
| hub-r9-a-2x.ogg | 192,0 s | -23,93 | -5,94 | -23,14 (ebur128 -23,1, LRA 3,4 LU) | spektrogramme/hub-r9-a-2x.png |
| hub-r9-b-2x.ogg | 192,0 s | -23,89 | -6,11 | -23,14 (ebur128 -23,1, LRA 3,3 LU) | spektrogramme/hub-r9-b-2x.png |
| runde8/hub-r8-b-2x.ogg (Vergleich) | 192,0 s | -23,99 | -5,93 | -23,14 (ebur128 -23,1) | runde8/spektrogramme/hub-r8-b-2x.png |

Pegel je Teil (RMS / Spitze, dBFS, ein Durchlauf):

| Teil | Takte | Stufe a | Stufe b |
|---|---|---|---|
| A Raum | 1-8 | -24,0 / -6,1 | -24,0 / -6,2 |
| B Einsatz | 9-16 | -23,3 / -6,2 | -23,2 / -6,1 |
| C Chor und Beat | 17-24 | -25,2 / -7,7 | -25,3 / -7,8 |
| D Beat und Bass | 25-32 | -24,3 / -7,8 | -24,2 / -7,7 |
| E Solo | 33-40 | -23,7 / -7,5 | -23,7 / -7,4 |
| F Voll | 41-48 | -23,4 / -6,3 | -23,4 / -6,2 |

Stems im Endpegel (RMS / Spitze, dBFS; Ordner `stems/`):

| Stem | Stufe a | Stufe b |
|---|---|---|
| bett | -27,4 / -13,2 | -27,3 / -13,1 |
| schlag | -29,4 / -11,3 | -29,2 / -11,2 |
| bass | -31,3 / -18,6 | -31,2 / -18,4 |
| motiv | -33,3 / -16,4 | -34,2 / -17,3 |

Prüfsummen der WAV-Quellen: `wav-r9.sha256` (die WAVs liegen nicht im Repository).
