# Messwerte Hub-Stück, Runde 8 (#907)

Erzeugt mit `bauen_r8.py` (Stufen a und b, je zwei Durchläufe = 192 s), Pegel nachgemessen mit ffmpeg (EBU R128) und einer Zählung der Samples (`ffmpeg` nach s16le, RMS je Abschnitt). Die Pegelabstände je Instrument stehen in `ablauf-r8.md`.

| Datei | Länge | Mittel (dBFS) | Spitze (dBFS) | Lautheit (LUFS) | Spektrogramm |
|---|---|---|---|---|---|
| hub-r8-a-2x.ogg | 192,0 s | -24,0 | -6,4 | -23,4 (LRA 3,5 LU) | spektrogramme/hub-r8-a-2x.png |
| hub-r8-b-2x.ogg | 192,0 s | -24,0 | -6,1 | -23,1 (LRA 3,5 LU) | spektrogramme/hub-r8-b-2x.png |
| runde7/hub-r7-b.ogg (Vergleich, ein Durchlauf) | 96,0 s | -24,0 | | -23,8 | runde7/spektrogramme/hub-r7-b.png |

Pegel je Teil (RMS / Spitze, dBFS, Mischung eines Durchlaufs):

| Teil | Takte | Stufe a | Stufe b |
|---|---|---|---|
| A Raum | 1-8 | -24,0 / -6,4 | -24,0 / -6,1 |
| B Einsatz | 9-16 | -23,2 / -6,9 | -23,4 / -6,4 |
| C Chor und Beat | 17-24 | -24,8 / -8,0 | -25,2 / -7,7 |
| D Beat und Bass | 25-32 | -24,2 / -8,1 | -24,5 / -8,0 |
| E Solo | 33-40 | -24,4 / -8,5 | -23,7 / -7,7 |
| F Voll | 41-48 | -23,5 / -6,6 | -23,4 / -6,5 |

Stems im Endpegel (RMS / Spitze, dBFS, ein Durchlauf; Ordner `stems/`):

| Stem | Stufe a | Stufe b |
|---|---|---|
| bett (Fläche und Glocke) | -28,2 / -14,1 | -27,6 / -13,4 |
| schlag | -30,8 / -12,7 | -29,6 / -11,5 |
| bass | -28,7 / -16,0 | -31,5 / -18,8 |
| motiv | -33,7 / -16,8 | -32,5 / -15,6 |

Naht (Takt 48 zu Takt 1, bei 96 s der 2x-Datei): Sprungprüfung für Mischung und alle Stems "ok" (größter Sprung 0,0011 gegen 99,9-%-Nachbarn 0,003 im Bett-Stem, Mischung 0,0008 gegen 0,015). Pegel 1 s vor / nach der Naht: a -26,8 / -27,7 dBFS, b -25,9 / -26,3 dBFS. Prüfsummen der WAV-Quellen: `wav-r8.sha256` (die WAVs liegen nicht im Repository).
