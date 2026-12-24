# Hoerprobe #1553: Armbrust-Skelett und Tod des Gruftwaechters

Alles per Synthese (`bauen.py`, feste Seeds, zwei Laeufe ergeben dieselben Bytes, `wav.sha256`). Nichts davon ist
gehoert worden; die Zahlen sagen nichts darueber, ob es gut klingt.

Neu bauen: `python bauen.py`, `python messen.py` (schreibt diese Datei und `spektrogramme.png`), `python film.py`
(Aufruf im Kopf der Datei). Die Zeitpunkte kommen aus `zeiten.json` (`zeiten.py`, mit dem Python von Blender).

## Fassungen

| Klang | A | B |
|---|---|---|
| Ansage (1,0 s bis zum Schuss) | Schnarren im Schaedel: Stoesse, die schneller werden (26 auf 52 je Sekunde), und hohle Luft, ein Anschwellen | Brustkorb: tiefes Brummen und Saugen ohne Stoesse, steigt in Tonhoehe und Pegel |
| Schuss | Sehne mit Ton (104 Hz), Holz, Zischen des Bolzens | Holzschlag ohne Ton, Zischen, Knochen ruckeln nach |
| Treffer (3 Streuungen) | Knack mit hohlem Ton | Splittern ohne Ton, Aufbau wie die Prop-Klaenge #1458 |
| Schritt (3 Streuungen) | hartes Aufsetzen, drei kleine Klicks | weicher Tritt, lange rasselnde Knochen |
| Herumfahren zur Flucht | sieben einzelne Rucke | dichte Rasselwolke |
| Tod Skelett | jeder Aufschlag mit eigenem Knochenton (Ticks aus der Bewegung) | trockener Haufen ohne Toene |
| Tod Gruftwaechter | tiefes Ausatmen mit Kehle (74 auf 46 Hz), dazu Stab, Knie, Nachruck, Laterne | ohne Stimme, Eisen und Ruestung, Docht knistert |

Sample 0 jeder Datei ist der Tick des Ereignisses. Gruftwaechter: Stab Tick 26, Knie 32, Nachruck 87, Flackern 100,
Licht aus 117; eine Datei deckt den ganzen Tod ab.

`spektrogramme.png`: links A, rechts B, Achse bis 6 kHz, jede Kachel auf die Laenge ihrer Datei gezogen.
LUFS -70 heisst: zu kurz fuer die Messung.

## Filme

- `film-1-skelett-ab.mp4`: je Szene erst A, dann B (Anlegen und Schuss, Gehen, Flucht, Treffer, Tod vorn und Seite).
- `film-2-waechter-ab.mp4`: Gruftwaechter A und B (nah, Seite, fern).
- `film-3-mit-musik-und-waffen.mp4`: erst alle A, dann alle B, mit Katakomben-Musik und Klaengen des Jaegers.

## Schwaechen

- Ansage B hat oberhalb von 2 kHz fast nichts (Schwerpunkt 178 Hz) und kann auf kleinen Lautsprechern sehr leise sein.
- Neben dem Schuss des Jaegers (`p1-schuss-1`) liegen die Skelett-Klaenge im Band 300-2000 Hz 4 bis 11 dB darunter;
  gleichzeitig abgespielt sind sie teilweise verdeckt, auch die Ansage (A -4 dB, B -9 dB).
- Ansage A ist eine Stossfolge durch Resonanzen und kann als Knarren oder Quietschen gehoert werden.
- Der Tod des Gruftwaechters dauert 2,2 bis 2,3 s und damit laenger als sonst bei Gegnern (unter 1,5 s); eine Datei
  traegt alle Zeitmarken, aendert sich die Bewegung, muss der Klang neu gebaut werden.
- Die Filme rechnen ohne Entfernung und Richtung; die Ticks der Jaeger-Klaenge in Film 3 sind gesetzt, nicht aus
  einem Lauf.
- Fuer den Einbau fehlen in `Core` Ereignisse bzw. Klang-Eintraege (Schritt, Flucht, Treffer, Tod des Skeletts, Tod
  des Gruftwaechters); die Ansage muss bei Abbruch gestoppt werden.

## Neue Klaenge

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS | lautestes 100 ms dBFS | Schwerpunkt Hz |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `ansage-a.wav` | 1.16 | -7.3 | -22.4 | -23.3 | 34 | 66 | 0 | 1.06 | -73 | -15.0 | 381 |
| `ansage-b.wav` | 1.16 | -8.0 | -20.1 | -21.1 | 76 | 24 | 0 | 1.07 | -72 | -15.0 | 178 |
| `schuss-a.wav` | 0.43 | -3.9 | -20.0 | -20.1 | 53 | 45 | 2 | 0.28 | -74 | -14.0 | 909 |
| `schuss-b.wav` | 0.45 | -4.1 | -20.1 | -20.7 | 74 | 25 | 1 | 0.27 | -77 | -14.0 | 388 |
| `treffer-a-1.wav` | 0.19 | -3.6 | -20.8 | -70.0 | 45 | 54 | 1 | 0.08 | -76 | -18.0 | 404 |
| `treffer-a-2.wav` | 0.18 | -3.7 | -20.5 | -70.0 | 50 | 49 | 1 | 0.08 | -66 | -18.0 | 289 |
| `treffer-a-3.wav` | 0.20 | -4.7 | -21.0 | -70.0 | 40 | 59 | 1 | 0.08 | -81 | -18.0 | 397 |
| `treffer-b-1.wav` | 0.25 | -5.1 | -21.9 | -70.0 | 57 | 39 | 4 | 0.15 | -85 | -18.0 | 1285 |
| `treffer-b-2.wav` | 0.26 | -4.2 | -22.1 | -70.0 | 65 | 32 | 2 | 0.17 | -91 | -18.0 | 770 |
| `treffer-b-3.wav` | 0.26 | -6.8 | -22.1 | -70.0 | 66 | 31 | 3 | 0.16 | -92 | -18.0 | 841 |
| `schritt-a-1.wav` | 0.19 | -5.2 | -26.7 | -70.0 | 16 | 83 | 1 | 0.09 | -87 | -24.0 | 901 |
| `schritt-a-2.wav` | 0.20 | -7.1 | -27.0 | -70.0 | 13 | 87 | 0 | 0.10 | -87 | -24.0 | 1020 |
| `schritt-a-3.wav` | 0.20 | -9.0 | -27.1 | -70.0 | 26 | 74 | 0 | 0.11 | -84 | -24.0 | 1092 |
| `schritt-b-1.wav` | 0.24 | -12.8 | -27.6 | -70.0 | 30 | 69 | 0 | 0.12 | -84 | -24.0 | 884 |
| `schritt-b-2.wav` | 0.22 | -12.0 | -27.3 | -70.0 | 32 | 68 | 0 | 0.12 | -83 | -24.0 | 915 |
| `schritt-b-3.wav` | 0.23 | -11.2 | -27.4 | -70.0 | 25 | 75 | 0 | 0.13 | -87 | -24.0 | 764 |
| `flucht-a.wav` | 0.37 | -9.0 | -25.0 | -70.0 | 5 | 95 | 0 | 0.28 | -79 | -21.0 | 712 |
| `flucht-b.wav` | 0.40 | -8.4 | -24.6 | -24.7 | 11 | 88 | 0 | 0.31 | -81 | -21.0 | 774 |
| `tod-a.wav` | 1.22 | -7.1 | -23.7 | -23.0 | 38 | 62 | 0 | 1.13 | -81 | -16.0 | 382 |
| `tod-b.wav` | 1.19 | -7.2 | -24.7 | -23.7 | 60 | 39 | 1 | 1.09 | -85 | -16.0 | 479 |
| `waechter-tod-a.wav` | 2.24 | -4.3 | -24.3 | -26.0 | 81 | 18 | 0 | 2.07 | -71 | -14.5 | 177 |
| `waechter-tod-b.wav` | 2.33 | -6.4 | -26.7 | -27.5 | 77 | 22 | 1 | 2.08 | -70 | -14.5 | 267 |

## Vorhandene Klaenge (assets/audio)

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS | lautestes 100 ms dBFS | Schwerpunkt Hz |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `p1-schuss-1.wav` | 0.60 | -1.5 | -19.7 | -19.3 | 12 | 82 | 7 | 0.37 | -56 | -12.6 | 1507 |
| `pistole.wav` | 0.40 | -1.5 | -18.2 | -20.0 | 80 | 19 | 1 | 0.20 | -75 | -12.2 | 304 |
| `armbrust-schuss.wav` | 0.55 | -1.5 | -18.2 | -19.0 | 95 | 5 | 0 | 0.27 | -200 | -10.9 | 151 |
| `p1-schwung-1.wav` | 0.50 | -9.0 | -29.5 | -25.7 | 0 | 57 | 43 | 0.26 | -72 | -22.9 | 4042 |
| `p1-treffer-1.wav` | 0.45 | -4.5 | -27.6 | -24.3 | 2 | 40 | 58 | 0.10 | -74 | -21.1 | 4989 |
| `p1-gorm-ankuendigung-wurf.wav` | 0.80 | -1.5 | -21.8 | -22.7 | 53 | 47 | 0 | 0.25 | -85 | -13.0 | 234 |
| `armbrust-treffer-fleisch.wav` | 0.36 | -7.2 | -22.1 | -70.0 | 93 | 7 | 0 | 0.20 | -200 | -16.7 | 114 |
| `p1-ghul-ankuendigung.wav` | 1.00 | -2.4 | -20.2 | -20.8 | 49 | 49 | 2 | 0.99 | -14 | -14.1 | 531 |
| `p1-fledermaus-spuck-ankuendigung.wav` | 0.70 | -6.8 | -23.5 | -21.4 | 0 | 71 | 29 | 0.69 | -17 | -17.3 | 3287 |
| `p1-ghul-sterben.wav` | 1.30 | -1.5 | -21.9 | -21.1 | 21 | 74 | 5 | 1.09 | -58 | -14.8 | 1063 |
| `p1-gorm-sterben.wav` | 1.50 | -1.5 | -18.7 | -18.7 | 41 | 58 | 0 | 1.44 | -53 | -13.3 | 396 |
| `p1-schritt-l1.wav` | 0.28 | -12.0 | -33.0 | -70.0 | 21 | 79 | 0 | 0.03 | -60 | -28.5 | 933 |

## Ansage: eine Uhr? (Regel 2)

| Datei | Einsaetze (s) | Pegel je 100 ms dBFS |
|---|---|---|
| `ansage-a.wav` | 0.05 | -35 -33 -29 -28 -26 -24 -24 -22 -19 -15 -23 -67 |
| `ansage-b.wav` | 0.07 | -29 -27 -26 -25 -24 -20 -19 -18 -16 -15 -22 -69 |
| `p1-ghul-ankuendigung.wav` (im Spiel) | 0.04, 0.38, 0.59, 0.68, 0.92 | -42 -42 -36 -32 -30 -25 -20 -18 -16 -14 |
| `p1-fledermaus-spuck-ankuendigung.wav` (im Spiel) |  | -50 -44 -37 -31 -26 -21 -17 |

## Abstand in dB je Band (<300 / 300-2000 / >2000 Hz), lautestes 100-ms-Fenster

| Datei | gegen p1-schuss-1 | gegen p1-treffer-1 | gegen Musik Katakomben |
|---|---|---|---|
| `ansage-a.wav` | +2 / -4 / -21 | +18 / +9 / -18 | +3 / +20 / +23 |
| `ansage-b.wav` | +6 / -9 / -43 | +22 / +4 / -40 | +7 / +15 / +2 |
| `schuss-a.wav` | +6 / -7 / -8 | +22 / +6 / -5 | +7 / +17 / +37 |
| `schuss-b.wav` | +7 / -7 / -12 | +23 / +6 / -9 | +8 / +17 / +33 |
| `treffer-a-1.wav` | +1 / -6 / -16 | +17 / +7 / -13 | +2 / +18 / +28 |
| `treffer-b-1.wav` | +2 / -11 / -8 | +18 / +2 / -5 | +3 / +13 / +37 |
| `schritt-a-1.wav` | -10 / -10 / -22 | +6 / +3 / -19 | -9 / +14 / +23 |
| `schritt-b-1.wav` | -7 / -11 / -21 | +9 / +2 / -18 | -6 / +13 / +23 |
| `flucht-a.wav` | -11 / -6 / -19 | +5 / +7 / -16 | -10 / +18 / +25 |
| `flucht-b.wav` | -6 / -7 / -19 | +10 / +6 / -16 | -5 / +17 / +26 |
| `tod-a.wav` | +3 / -5 / -24 | +19 / +8 / -21 | +4 / +19 / +21 |
| `tod-b.wav` | +5 / -8 / -13 | +21 / +5 / -10 | +6 / +16 / +32 |
| `waechter-tod-a.wav` | +7 / -11 / -20 | +23 / +2 / -17 | +8 / +13 / +25 |
| `waechter-tod-b.wav` | +7 / -10 / -12 | +23 / +3 / -9 | +8 / +14 / +32 |
