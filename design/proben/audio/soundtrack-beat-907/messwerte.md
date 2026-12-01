# Messwerte Runde 16 (Issue #907)

Werkzeug: `messen_r14.py`; Fensterpegel mit `bauen_r16.py --pegel`; Bau-Ausgaben in `ablauf-r16.md`. Doppelläufe, ganze Datei; Lautheit auf `runde15/hub-r15-c-2x.ogg` (-23.10 LUFS) gestellt.

| Datei | LUFS | Mono-Summe LUFS | Spitze dBFS | RMS dBFS | Korrelation | unter 150 Hz | Seite/Mitte dB |
|---|---|---|---|---|---|---|---|
| `runde15/hub-r15-c-2x.ogg` (Vergleich) | -23.10 | -23.57 | -6.35 | -24.01 | 0.838 | 0.893 | -10.6 |
| `hub-r16-a-2x.ogg` | -23.09 | -23.55 | -6.37 | -24.00 | 0.839 | 0.893 | -10.6 |
| `hub-r16-b-2x.ogg` | -23.09 | -23.54 | -6.45 | -24.01 | 0.840 | 0.893 | -10.6 |

Band-Energie (RMS dBFS):

| Datei | <60 Hz | 60-150 | 150-500 | 500-2k | 2-6 kHz | >6 kHz |
|---|---|---|---|---|---|---|
| r15-c | -30.3 | -27.6 | -29.1 | -39.2 | -60.0 | -67.8 |
| r16-a | -30.3 | -27.6 | -29.0 | -39.1 | -60.0 | -67.8 |
| r16-b | -30.4 | -27.6 | -29.0 | -39.1 | -60.0 | -67.9 |

Alle Spitzen unter -1 dBFS, Nähte ok. Pegel des Ticks je Stufe und Wirkung auf Kette: `ablauf-r16.md`. Die Dateien `hub-r16-*.ogg` sind Doppelläufe (2 x 80 s); Spektrogramme in `spektrogramme/`.
