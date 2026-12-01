# Messwerte Runde 14 (Issue #907)

Werkzeug: `messen_r14.py` (ffmpeg: loudnorm, astats, Bandfilter mit 2 Polen; Korrelation aus den f32-Kanälen). Doppelläufe, ganze Datei. Lautheit der gebauten Stücke mit `bauen_r14.py` gegen `B9._lufs_datei` auf -23.13 (9b) und -23.12 LUFS (13a) gestellt; `messen_r14.py` zeigt -23.12 und -23.11 (Abweichung 0.01 dB durch das andere Messverfahren).

| Datei | LUFS | Mono-Summe LUFS | Spitze dBFS | RMS dBFS | Korrelation | unter 150 Hz | Seite/Mitte dB | Länge |
|---|---|---|---|---|---|---|---|---|
| `runde9/hub-r9-b-2x.ogg` | -23.13 | -24.33 | -6.11 | -23.89 | 0.610 | 0.683 | -6.2 | Doppellauf, wie Vergleichsstück |
| `hub-r14-9b-mix-2x.ogg` | -23.12 | -23.57 | -6.61 | -24.08 | 0.841 | 0.893 | -10.6 | gleiche Schleife |
| `runde13/hub-r13-a-2x.ogg` | -23.12 | -24.32 | -6.02 | -23.86 | 0.610 | 0.682 | -6.2 | |
| `hub-r14-13a-mix-2x.ogg` | -23.11 | -23.55 | -6.58 | -24.05 | 0.841 | 0.893 | -10.6 | |

Band-Energie (RMS dBFS), siehe `ablauf-r14.md`. Pegel je Teil (Schleife, RMS / Spitze dBFS):

| Teil | Takte | r14-9b | r14-13a |
|---|---|---|---|
| A Raum | 1-8 | -24.0 / -7.9 | -23.9 / -7.9 |
| B Einsatz | 9-16 | -23.4 / -7.6 | -23.4 / -7.6 |
| C Chor und Beat | 17-24 | -25.7 / -8.9 | -25.7 / -8.9 |
| D Beat und Bass | 25-32 | -24.4 / -7.8 | -24.3 / -7.8 |
| E Solo | 33-40 | -23.9 / -7.2 | -23.9 / -7.2 |
| F Voll | 41-48 | -23.5 / -6.6 | -23.5 / -6.6 |

Nahtprüfung (`R.naht`): alle Dateien und Stems "ok" (größter Sprung 0.0020 gegen 0.022 beim 99,9-%-Nachbarn).

Stem-Pegel nachher (Endpegel, mit eigenem Hallanteil): 9b Bett -27.4, Schlag -29.5, Bass -31.7, Motiv -34.2 dBFS RMS; 13a Bett -27.3, Schlag -29.5, Bass -31.6, Motiv -34.1.

Spektrogramme: `spektrogramme/hub-r14-9b-mix-2x.png`, `spektrogramme/hub-r14-13a-mix-2x.png` (`showspectrumpic`, 1000x360). SHA-256 der Roh-WAVs (nicht im Repository): `wav-r14.sha256`.

Die Stems der Runde 14 liegen nicht im Repository (nur in den Arbeitsordnern).
