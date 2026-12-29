# Messwerte #1567, Runde 2: der Ruf als tiefer Chor

Gemessen an den Dateien und in Spielfaktoren; gehoert worden ist nichts, die Zahlen sagen nicht, ob es nach
Maennern klingt oder gut ist. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Filme: `../film.py`.

| Klang | Aufbau |
|---|---|
| C | 12 Kehlen auf E2, H2, E3 (leere Quinte), Vokal u nach o nach a, schwillt an, bricht bei 2,0 s mit Ausatmen ab |
| D | 11 Kehlen: e, g, h (Unter- und Oberoktave), kurze Luecke, bei 2,0 s "HA" auf e mit 13 Kehlen |

## Schwaechen

- Ob die Synthese-Kehlen nach Maennern klingen und nicht nach Orgel oder Flaeche, ist nicht messbar.
- C ist wie der Chor-Riser vor Gorms Phase 2 ein anschwellender Chor; anders sind fester Ton, 2 s und Abbruch.
- C markiert das Auftauchen nur durch das Abbrechen und ein leises Ausatmen.
- D hat beim "HA" bewusst einen zweiten Einsatz (Audio Bible Regel 2 verlangt sonst einen).
- In der ersten halben Sekunde liegen beide unter Schuss, Hieb und Ghul-Klaengen (2 bis 22 dB darunter).

## Je Datei

Spiel = lauteste 400 ms plus RestVolume 0,631 x MasterVolume 0,7, am Ohr. 0,2 s = lautestes 50-ms-Fenster der
ersten 0,2 s gegen das lauteste der Datei. Ueber 200 Hz = Anteil am Gesamtpegel.

| Datei | Laenge s | Spitze dBFS | LUFS Datei | LUFS Spiel | ueber 200 Hz dB | 0,2 s dB | letzte 50 ms dBFS | Einsaetze bei s |
|---|---|---|---|---|---|---|---|---|
| r2-c-ruf | 2.42 | -4.2 | -15.9 | -23.0 | -2.6 | -9 | -78 | 0.07 |
| r2-d-ruf | 2.50 | -2.2 | -15.9 | -23.0 | -1.1 | -13 | -65 | 0.07, 2.05 |
| a-1-ankuendigung | 2.18 | -6.0 | -15.9 | -23.0 | -1.1 | -19 | -104 | 0.07 |
| b-1-ankuendigung | 2.18 | -5.1 | -15.9 | -23.0 | -0.9 | -15 | -97 | 0.06 |
| lichtring-ankuendigung | 1.45 | -4.0 | -19.8 | -26.9 | -7.4 | 0 | -120 | 0.04 |
| p1-ghul-ankuendigung | 1.00 | -2.4 | -17.1 | -24.2 | -3.2 | -28 | -14 | 0.04, 0.38, 0.59, 0.68, 0.92 |
| p1-schuss-1 | 0.60 | -1.5 | -16.8 | -23.9 | -0.6 | 0 | -56 | 0.04 |

## Verlauf (Effektivwert je 0,2 s, dBFS in der Datei; der Ruf taucht bei 2,0 s auf)

| Datei | 0.0 | 0.2 | 0.4 | 0.6 | 0.8 | 1.0 | 1.2 | 1.4 | 1.6 | 1.8 | 2.0 | 2.2 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| r2-c-ruf | -24 | -25 | -24 | -22 | -19 | -19 | -16 | -17 | -16 | -14 | -30 | -60 |
| r2-d-ruf | -26 | -24 | -24 | -30 | -23 | -24 | -23 | -19 | -18 | -19 | -13 | -31 |

Schwebung/Wummern (Audio Bible Regel 6): Abweichung der 50-ms-Pegel vom geraden Anstieg in C zwischen 0,9 und
1,7 s 0.8 dB (unter 300 Hz: 0.4 dB).

## Verdeckung im Spielmix

Band 300-3000 Hz, Fenster 100 ms, Spielfaktoren; Klang minus Stoerer in dB. Musik: Katakomben ueber das ganze
Stueck (Median / 90 %). Kampf: lautestes Fenster des jeweiligen Klangs am Ohr.

| Datei | Abstand | Abschnitt | Musik Median | Musik 90 % | p1-schuss-1 | p1-treffer-1 | p1-ghul-entdecken | p1-ghul-ankuendigung | p1-ghul-sterben |
|---|---|---|---|---|---|---|---|---|---|
| r2-c-ruf | 5 m | 0-0,5 s | +14 | +10 | -18 | -5 | -11 | -14 | -14 |
| r2-c-ruf | 5 m | 0,5-1 s | +19 | +16 | -12 | +0 | -5 | -8 | -9 |
| r2-c-ruf | 5 m | 1-2 s | +25 | +22 | -6 | +6 | +0 | -3 | -3 |
| r2-c-ruf | 5 m | 2,0-2,2 s | +13 | +10 | -18 | -6 | -12 | -15 | -15 |
| r2-c-ruf | 12 m | 0-0,5 s | +9 | +6 | -22 | -9 | -15 | -18 | -19 |
| r2-c-ruf | 12 m | 0,5-1 s | +15 | +12 | -16 | -4 | -10 | -13 | -13 |
| r2-c-ruf | 12 m | 1-2 s | +21 | +17 | -11 | +2 | -4 | -7 | -7 |
| r2-c-ruf | 12 m | 2,0-2,2 s | +9 | +5 | -23 | -10 | -16 | -19 | -19 |
| r2-d-ruf | 5 m | 0-0,5 s | +17 | +13 | -15 | -2 | -8 | -11 | -12 |
| r2-d-ruf | 5 m | 0,5-1 s | +17 | +14 | -14 | -2 | -8 | -10 | -11 |
| r2-d-ruf | 5 m | 1-2 s | +22 | +19 | -9 | +3 | -2 | -5 | -6 |
| r2-d-ruf | 5 m | 2,0-2,2 s | +30 | +27 | -1 | +11 | +6 | +3 | +2 |
| r2-d-ruf | 12 m | 0-0,5 s | +12 | +9 | -19 | -7 | -12 | -15 | -16 |
| r2-d-ruf | 12 m | 0,5-1 s | +13 | +10 | -18 | -6 | -12 | -15 | -15 |
| r2-d-ruf | 12 m | 1-2 s | +18 | +15 | -13 | -1 | -7 | -10 | -10 |
| r2-d-ruf | 12 m | 2,0-2,2 s | +26 | +23 | -5 | +7 | +1 | -2 | -2 |

## Spektrogramme (links C, rechts D, bis 4 kHz)

![C und D](spektrogramme.png)
