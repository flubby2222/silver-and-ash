# Messwerte #1567: Ruf des Gruftwaechters

Gemessen an den Dateien und in Spielfaktoren; gehoert worden ist nichts, die Zahlen sagen nicht, ob es gut
klingt. Neu bauen: `python -B bauen.py`, `python -B messen.py`. Filme: `film.py` (Aufruf im Kopf).

## Fassungen

| Klang | A: die Stimme | B: das Eisen |
|---|---|---|
| Ankuendigung (2 s) | hohle Kehle wie beim Tod des Waechters, aber steigend (eine Quinte) und mit oeffnendem Mund (u nach a), darunter reissender Boden | unharmonisch singendes Eisen, eine Terz aufwaerts, pulst immer schneller, darunter leises Grollen |
| Schlusspunkt (0,6 s) | Erde bricht auf: dumpfer Stoss und Brocken, ohne Ton | kurzer Eisenschlag auf den Toenen des Endes, etwas Geroell |

Beide steigen ohne zweiten Einsatz bis zu dem Tick an, in dem die Ghule auftauchen, und fallen dann in 0,12 s auf null. Beim Abbruch blendet der Film die Ankuendigung in 0,12 s aus.

## Schwaechen

- Die erste halbe Sekunde liegt unter Schuss, Hieb und Ghul-Klaengen (4 bis 26 dB darunter im Band 300-3000 Hz); erkennbar wird der Ruf im Kampf vor allem in der zweiten Haelfte.
- B hat oberhalb von 1,5 kHz wenig; ihr Schlusspunkt hat abklingende Teiltoene und kann als Glocke oder Blech gehoert werden.
- A ist eine synthetische Stimme und kann als Summen oder Brummen statt als Rufen gehoert werden.
- Die Armhaltung (beide Arme) ist noch nicht auf dem Zweig; die Filme zeigen die bisherige Haltung.
- Im Spiel haelt `SoundPlayer` einen Klang hart an (`StopSound`); das Ausblenden beim Abbruch braucht beim Einbau Code.

## Je Datei

Spiel = lauteste 400 ms in der Datei plus RestVolume 0,631 x MasterVolume 0,7 (-7,1 dB), am Ohr (bis 2 m).

| Datei | Laenge s | Spitze dBFS | Mittel dBFS | LUFS Datei | LUFS Spiel | letzte 50 ms dBFS | Einsaetze bei s |
|---|---|---|---|---|---|---|---|
| a-1-ankuendigung | 2.18 | -6.0 | -20.6 | -15.9 | -23.0 | -104 | 0.07 |
| a-2-auftauchen | 0.62 | -2.3 | -17.7 | -16.5 | -23.6 | -65 | 0.04 |
| b-1-ankuendigung | 2.18 | -5.1 | -19.3 | -15.9 | -23.0 | -97 | 0.06 |
| b-2-auftauchen | 0.62 | -2.3 | -17.8 | -16.5 | -23.6 | -70 | 0.04 |
| lichtring-ankuendigung | 1.45 | -4.0 | -20.9 | -19.8 | -26.9 | -120 | 0.04 |
| lichtring-ausloesung | 1.30 | -5.5 | -19.3 | -16.6 | -23.7 | -79 | 0.04 |
| p1-ghul-ankuendigung | 1.00 | -2.4 | -20.2 | -17.1 | -24.2 | -14 | 0.04, 0.38, 0.59, 0.68, 0.92 |
| p1-gorm-ankuendigung-wurf | 0.80 | -3.5 | -18.5 | -16.6 | -23.7 | -71 | 0.04 |
| p1-schuss-1 | 0.60 | -1.5 | -19.7 | -16.8 | -23.9 | -56 | 0.04 |
| p1-treffer-1 | 0.45 | -4.5 | -27.6 | -24.3 | -31.4 | -74 | 0.04 |
| p1-ghul-sterben | 1.30 | -1.5 | -21.9 | -17.3 | -24.4 | -58 | 0.06 |

Uebersteuerung: kein Sample der neuen Dateien ueber -1,5 dBFS (Spalte Spitze).

## Verlauf der Ankuendigung (Effektivwert je 0,25 s, dBFS in der Datei)

| Datei | 0.00 | 0.25 | 0.50 | 0.75 | 1.00 | 1.25 | 1.50 | 1.75 | 2.00 |
|---|---|---|---|---|---|---|---|---|---|
| a-1-ankuendigung | -35 | -31 | -28 | -25 | -22 | -20 | -18 | -15 | - |
| b-1-ankuendigung | -29 | -26 | -24 | -22 | -20 | -18 | -17 | -15 | - |
| lichtring-ankuendigung | -16 | -31 | -30 | -23 | -18 | - | - | - | - |

## Frequenzverteilung (Anteil am Gesamtpegel, dB)

| Datei | unter 300 Hz | 300-1000 Hz | 1-3 kHz | ueber 3 kHz |
|---|---|---|---|---|
| a-1-ankuendigung | -7.0 | -5.5 | -7.9 | -17.3 |
| a-2-auftauchen | -3.0 | -7.8 | -10.4 | -18.6 |
| b-1-ankuendigung | -7.9 | -3.9 | -12.0 | -22.9 |
| b-2-auftauchen | -4.2 | -5.7 | -12.7 | -18.9 |
| lichtring-ankuendigung | -1.0 | -14.1 | -12.5 | -20.2 |
| lichtring-ausloesung | -0.6 | -14.7 | -15.8 | -27.2 |
| p1-ghul-ankuendigung | -3.1 | -6.8 | -13.0 | -17.5 |

## Verdeckung im Spielmix

Band 300-3000 Hz, Fenster 100 ms, in Spielfaktoren. Zahl: Klang minus Stoerer in dB (positiv = Klang darueber).
Klang bei 5 m (-1.5 dB, Abstand im Filmclip) und bei 12 m (-5.8 dB).
Musik: Katakomben ueber das ganze Stueck, Median und das laute Zehntel (90-%-Wert) der Fenster.
Kampf: lautestes 100-ms-Fenster des jeweiligen Klangs am Ohr (schlimmster Fall, dauert nur kurz).

Musik im Band: Median -53 dBFS, 90 % -50 dBFS.

| Datei | Abstand | Abschnitt | gegen Musik Median | gegen Musik 90 % | gegen p1-schuss-1 | gegen p1-treffer-1 | gegen p1-ghul-entdecken | gegen p1-ghul-ankuendigung | gegen p1-ghul-sterben |
|---|---|---|---|---|---|---|---|---|---|
| a-1-ankuendigung | 5 m | 0-0,5 s | +9 | +6 | -22 | -9 | -15 | -18 | -19 |
| a-1-ankuendigung | 5 m | 0,5-1 s | +16 | +13 | -15 | -3 | -8 | -11 | -12 |
| a-1-ankuendigung | 5 m | 1-2 s | +25 | +21 | -7 | +6 | -0 | -3 | -4 |
| a-1-ankuendigung | 12 m | 0-0,5 s | +5 | +2 | -26 | -14 | -20 | -22 | -23 |
| a-1-ankuendigung | 12 m | 0,5-1 s | +12 | +9 | -19 | -7 | -13 | -15 | -16 |
| a-1-ankuendigung | 12 m | 1-2 s | +20 | +17 | -11 | +1 | -4 | -7 | -8 |
| b-1-ankuendigung | 5 m | 0-0,5 s | +15 | +11 | -17 | -4 | -10 | -13 | -13 |
| b-1-ankuendigung | 5 m | 0,5-1 s | +19 | +16 | -12 | +0 | -6 | -8 | -9 |
| b-1-ankuendigung | 5 m | 1-2 s | +26 | +22 | -6 | +7 | +1 | -2 | -2 |
| b-1-ankuendigung | 12 m | 0-0,5 s | +11 | +7 | -21 | -8 | -14 | -17 | -18 |
| b-1-ankuendigung | 12 m | 0,5-1 s | +15 | +12 | -16 | -4 | -10 | -13 | -13 |
| b-1-ankuendigung | 12 m | 1-2 s | +21 | +18 | -10 | +3 | -3 | -6 | -7 |
| lichtring-ankuendigung | 5 m | 0-0,5 s | +6 | +3 | -25 | -13 | -18 | -21 | -22 |
| lichtring-ankuendigung | 5 m | 0,5-1 s | +13 | +10 | -18 | -5 | -11 | -14 | -15 |
| lichtring-ankuendigung | 5 m | 1-2 s | +19 | +16 | -12 | +0 | -6 | -9 | -9 |
| lichtring-ankuendigung | 12 m | 0-0,5 s | +2 | -1 | -29 | -17 | -23 | -26 | -26 |
| lichtring-ankuendigung | 12 m | 0,5-1 s | +9 | +6 | -22 | -10 | -16 | -18 | -19 |
| lichtring-ankuendigung | 12 m | 1-2 s | +15 | +11 | -17 | -4 | -10 | -13 | -13 |
| a-2-auftauchen | 5 m | erste 0,3 s | +26 | +22 | -6 | +7 | +1 | -2 | -3 |
| a-2-auftauchen | 12 m | erste 0,3 s | +21 | +18 | -10 | +2 | -3 | -6 | -7 |
| b-2-auftauchen | 5 m | erste 0,3 s | +26 | +23 | -5 | +7 | +2 | -1 | -2 |
| b-2-auftauchen | 12 m | erste 0,3 s | +22 | +19 | -9 | +3 | -3 | -6 | -6 |

## Spektrogramme (bis 6 kHz, Zeitachse 2,2 s)

### a-1-ankuendigung

![a-1-ankuendigung](spektrogramm-a-1-ankuendigung.png)

### a-2-auftauchen

![a-2-auftauchen](spektrogramm-a-2-auftauchen.png)

### b-1-ankuendigung

![b-1-ankuendigung](spektrogramm-b-1-ankuendigung.png)

### b-2-auftauchen

![b-2-auftauchen](spektrogramm-b-2-auftauchen.png)

### lichtring-ankuendigung

![lichtring-ankuendigung](spektrogramm-lichtring-ankuendigung.png)

