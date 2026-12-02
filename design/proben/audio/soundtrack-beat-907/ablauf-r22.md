# Ablauf Runde 22 (Issue #907)

Auftrag: r19-4 ohne Glocken, sonst nichts.

- `stuecke_r22.py` setzt Stueck 4 auf die r19-Konfiguration zurueck (G-Moll, 108 BPM, Chor-Motiv, Bass-Solo, Tick 235 Hz).
- `bauen_r22.py` rendert wie r19-4, kalibriert die Pegel mit der echten Glocke (so liegen Kick, Bass, Chor-Motiv und Chorflaeche wie in r19-4) und setzt danach nur die Glockenspur auf Stille. Keine Harmonie-Korrektur, keine Ausduennung, kein Zuschnitt.
- Lautheit -23,0 LUFS (Ziel -23,10, aus `hub-r15-c-2x.ogg`), Spitze -8,7 dBFS, Mittel -24,0 dB, LRA 2,6 LU, Naht ok, 2 x 106,7 s.
- Pegelverschiebung durch die fehlende Glocke: Nachregelung +0,04 dB gegen -0,05 dB bei r19-4, also etwa 0,1 dB. Nicht nachgeregelt.

Datei: `runde22/ruhig-r22-4-2x.ogg` (Spektrogramm `runde22/ruhig-r22-4-2x-spektrum.png`). Messwerte in `messwerte.md`, Abschnitt Runde 22.
