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

## Urteil zur ersten Hoerprobe (1520f4f8) und Runde 2

Urteil des Menschen, 2026-12-24, woertlich: "Die sounds passen so. Spann und lauf sound koennen ruhig ein wenig
leiser (9db)". Eine Fassung (A oder B) ist noch nicht genannt; die Leitung fragt nach.

Runde 2: Ansage (A, B) und alle Schritte (A, B, je drei) genau 9 dB leiser (`SPANN_LAUF_DB` in `bauen.py`), sonst
nichts geaendert. Schuss, Treffer, Herumfahren zur Flucht und beide Tode sind bytegleich. Film 1 und Film 3 neu
gebaut, Film 2 unveraendert.

Was die Zahlen zur Ansage sagen (Tabellen unten; ungehoert, ein Messwert ist kein Verdeckungsurteil):

- Gegen die Musik liegt sie in Film 3 im Band 300-2000 Hz am Anfang darunter (A bis 0,2 s, B bis 0,3 s), ab etwa
  der Haelfte darueber.
- Faellt waehrend der Ansage ein Schuss oder Hieb, liegt sie dort 10 bis 29 dB darunter und ist vermutlich fuer 0,2
  bis 0,4 s nicht zu hoeren; erst das letzte Stueck vor dem Schuss kommt wieder durch.
- Der Film rechnet ohne Entfernung. Im Spiel (`hearing` in `assets/balance.json`) kommen bei 10 m etwa 4 dB, bei
  15 m etwa 8 dB Daempfung dazu; dann liegt auch gegenueber der Musik die erste Haelfte darunter.
- Die Schritte liegen jetzt 4,5 dB unter dem eigenen Schritt des Jaegers (`p1-schritt-l1`); ein Skelett, das man nicht
  sieht, ist auf Entfernung womoeglich nicht mehr zu orten.

## Schwaechen

- Ansage B hat oberhalb von 2 kHz fast nichts (Schwerpunkt 178 Hz) und kann auf kleinen Lautsprechern sehr leise sein.
- Neben dem Schuss des Jaegers (`p1-schuss-1`) liegen die Skelett-Klaenge im Band 300-2000 Hz deutlich darunter und
  sind gleichzeitig abgespielt teilweise verdeckt; die Ansage seit Runde 2 mit A -13 dB und B -18 dB (lautestes
  100-ms-Fenster). Siehe die Tabelle zur Ansage in Film 3.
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
| `ansage-a.wav` | 1.16 | -16.3 | -31.4 | -32.3 | 34 | 66 | 0 | 1.06 | -82 | -24.0 | 381 |
| `ansage-b.wav` | 1.16 | -17.0 | -29.1 | -30.1 | 76 | 24 | 0 | 1.06 | -81 | -24.0 | 178 |
| `schuss-a.wav` | 0.43 | -3.9 | -20.0 | -20.1 | 53 | 45 | 2 | 0.28 | -74 | -14.0 | 909 |
| `schuss-b.wav` | 0.45 | -4.1 | -20.1 | -20.7 | 74 | 25 | 1 | 0.27 | -77 | -14.0 | 388 |
| `treffer-a-1.wav` | 0.19 | -3.6 | -20.8 | -70.0 | 45 | 54 | 1 | 0.08 | -76 | -18.0 | 404 |
| `treffer-a-2.wav` | 0.18 | -3.7 | -20.5 | -70.0 | 50 | 49 | 1 | 0.08 | -66 | -18.0 | 289 |
| `treffer-a-3.wav` | 0.20 | -4.7 | -21.0 | -70.0 | 40 | 59 | 1 | 0.08 | -81 | -18.0 | 397 |
| `treffer-b-1.wav` | 0.25 | -5.1 | -21.9 | -70.0 | 57 | 39 | 4 | 0.15 | -85 | -18.0 | 1285 |
| `treffer-b-2.wav` | 0.26 | -4.2 | -22.1 | -70.0 | 65 | 32 | 2 | 0.17 | -91 | -18.0 | 770 |
| `treffer-b-3.wav` | 0.26 | -6.8 | -22.1 | -70.0 | 66 | 31 | 3 | 0.16 | -92 | -18.0 | 841 |
| `schritt-a-1.wav` | 0.19 | -14.2 | -35.7 | -70.0 | 16 | 83 | 1 | 0.07 | -96 | -33.0 | 901 |
| `schritt-a-2.wav` | 0.20 | -16.1 | -36.0 | -70.0 | 13 | 87 | 0 | 0.07 | -95 | -33.0 | 1020 |
| `schritt-a-3.wav` | 0.20 | -18.0 | -36.1 | -70.0 | 26 | 74 | 0 | 0.10 | -93 | -33.0 | 1092 |
| `schritt-b-1.wav` | 0.24 | -21.8 | -36.6 | -70.0 | 30 | 69 | 0 | 0.11 | -93 | -33.0 | 884 |
| `schritt-b-2.wav` | 0.22 | -21.0 | -36.3 | -70.0 | 32 | 68 | 0 | 0.11 | -92 | -33.0 | 915 |
| `schritt-b-3.wav` | 0.23 | -20.2 | -36.4 | -70.0 | 25 | 75 | 0 | 0.11 | -95 | -33.0 | 764 |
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
| `ansage-a.wav` | 0.05 | -44 -42 -38 -37 -35 -33 -33 -31 -28 -24 -32 -76 |
| `ansage-b.wav` | 0.07 | -38 -36 -35 -34 -33 -29 -28 -27 -25 -24 -31 -78 |
| `p1-ghul-ankuendigung.wav` (im Spiel) | 0.04, 0.38, 0.59, 0.68, 0.92 | -42 -42 -36 -32 -30 -25 -20 -18 -16 -14 |
| `p1-fledermaus-spuck-ankuendigung.wav` (im Spiel) |  | -50 -44 -37 -31 -26 -21 -17 |

## Abstand in dB je Band (<300 / 300-2000 / >2000 Hz), lautestes 100-ms-Fenster

| Datei | gegen p1-schuss-1 | gegen p1-treffer-1 | gegen Musik Katakomben |
|---|---|---|---|
| `ansage-a.wav` | -7 / -13 / -30 | +9 / -0 / -27 | -6 / +11 / +14 |
| `ansage-b.wav` | -3 / -18 / -52 | +13 / -5 / -49 | -2 / +6 / -7 |
| `schuss-a.wav` | +6 / -7 / -8 | +22 / +6 / -5 | +7 / +17 / +37 |
| `schuss-b.wav` | +7 / -7 / -12 | +23 / +6 / -9 | +8 / +17 / +33 |
| `treffer-a-1.wav` | +1 / -6 / -16 | +17 / +7 / -13 | +2 / +18 / +28 |
| `treffer-b-1.wav` | +2 / -11 / -8 | +18 / +2 / -5 | +3 / +13 / +37 |
| `schritt-a-1.wav` | -19 / -19 / -31 | -3 / -6 / -28 | -18 / +5 / +14 |
| `schritt-b-1.wav` | -16 / -20 / -30 | +0 / -7 / -27 | -15 / +4 / +14 |
| `flucht-a.wav` | -11 / -6 / -19 | +5 / +7 / -16 | -10 / +18 / +25 |
| `flucht-b.wav` | -6 / -7 / -19 | +10 / +6 / -16 | -5 / +17 / +26 |
| `tod-a.wav` | +3 / -5 / -24 | +19 / +8 / -21 | +4 / +19 / +21 |
| `tod-b.wav` | +5 / -8 / -13 | +21 / +5 / -10 | +6 / +16 / +32 |
| `waechter-tod-a.wav` | +7 / -11 / -20 | +23 / +2 / -17 | +8 / +13 / +25 |
| `waechter-tod-b.wav` | +7 / -10 / -12 | +23 / +3 / -9 | +8 / +14 / +32 |

## Runde 2: Pegel vorher (1520f4f8) und nachher

Spitze / RMS / lautestes 100-ms-Fenster in dBFS. Rest = groesste Abweichung vom reinen Faktor -9 dB in 16-Bit-Stufen.

| Datei | vorher | nachher | Aenderung RMS dB | Rest | Ergebnis |
|---|---|---|---|---|---|
| `ansage-a.wav` | -7.26 / -22.36 / -15.00 | -16.26 / -31.36 / -24.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `ansage-b.wav` | -7.98 / -20.11 / -15.00 | -16.98 / -29.11 / -24.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `flucht-a.wav` | -8.97 / -25.05 / -21.00 | -8.97 / -25.05 / -21.00 | +0.00 | - | bytegleich |
| `flucht-b.wav` | -8.43 / -24.64 / -21.00 | -8.43 / -24.64 / -21.00 | +0.00 | - | bytegleich |
| `schritt-a-1.wav` | -5.17 / -26.74 / -24.00 | -14.17 / -35.74 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schritt-a-2.wav` | -7.14 / -26.98 / -24.00 | -16.14 / -35.98 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schritt-a-3.wav` | -8.98 / -27.07 / -24.00 | -17.98 / -36.07 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schritt-b-1.wav` | -12.76 / -27.58 / -24.00 | -21.76 / -36.58 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schritt-b-2.wav` | -12.02 / -27.28 / -24.00 | -21.02 / -36.28 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schritt-b-3.wav` | -11.25 / -27.40 / -24.00 | -20.25 / -36.40 / -33.00 | -9.00 | 0.7 | -9 dB (+-0,2), gleiche Laenge |
| `schuss-a.wav` | -3.86 / -20.02 / -14.00 | -3.86 / -20.02 / -14.00 | +0.00 | - | bytegleich |
| `schuss-b.wav` | -4.11 / -20.08 / -14.00 | -4.11 / -20.08 / -14.00 | +0.00 | - | bytegleich |
| `tod-a.wav` | -7.09 / -23.69 / -16.00 | -7.09 / -23.69 / -16.00 | +0.00 | - | bytegleich |
| `tod-b.wav` | -7.19 / -24.71 / -16.00 | -7.19 / -24.71 / -16.00 | +0.00 | - | bytegleich |
| `treffer-a-1.wav` | -3.64 / -20.79 / -18.00 | -3.64 / -20.79 / -18.00 | +0.00 | - | bytegleich |
| `treffer-a-2.wav` | -3.73 / -20.49 / -18.00 | -3.73 / -20.49 / -18.00 | +0.00 | - | bytegleich |
| `treffer-a-3.wav` | -4.73 / -20.96 / -18.00 | -4.73 / -20.96 / -18.00 | +0.00 | - | bytegleich |
| `treffer-b-1.wav` | -5.08 / -21.87 / -18.00 | -5.08 / -21.87 / -18.00 | +0.00 | - | bytegleich |
| `treffer-b-2.wav` | -4.18 / -22.09 / -18.00 | -4.18 / -22.09 / -18.00 | +0.00 | - | bytegleich |
| `treffer-b-3.wav` | -6.79 / -22.07 / -18.00 | -6.79 / -22.07 / -18.00 | +0.00 | - | bytegleich |
| `waechter-tod-a.wav` | -4.26 / -24.29 / -14.50 | -4.26 / -24.29 / -14.50 | +0.00 | - | bytegleich |
| `waechter-tod-b.wav` | -6.39 / -26.74 / -14.50 | -6.39 / -26.74 / -14.50 | +0.00 | - | bytegleich |

## Runde 2: Ansage in Film 3, Band 300-2000 Hz

Je 100 ms von Beginn der Ansage bis zum Schuss (10 Werte): Ansage minus Musik und minus Waffen/Gegner, die gleichzeitig laufen (`-` = dort laeuft nichts). Negativ = leiser als der andere Klang.

| Ansage (Szene) | Stand | minus Musik dB | minus uebrige Klaenge dB |
|---|---|---|---|
| `ansage-a` (Anlegen und Schuss) | Runde 1 | +5 +8 +9 +10 +13 +16 +17 +22 +23 +24 | - - - - - -9 -11 +0 +13 +23 |
| `ansage-a` (Anlegen und Schuss) | Runde 2 | -4 -1 -0 +1 +4 +7 +8 +13 +14 +15 | - - - - - -18 -20 -9 +4 +14 |
| `ansage-a` (Treffer) | Runde 1 | +2 +4 +10 +10 +14 +17 +15 +17 +26 +25 | - - - -16 -14 -1 +8 +18 +29 - |
| `ansage-a` (Treffer) | Runde 2 | -7 -5 +1 +1 +5 +8 +6 +8 +17 +16 | - - - -25 -23 -10 -1 +9 +20 - |
| `ansage-b` (Anlegen und Schuss) | Runde 1 | -4 +6 +6 +11 +9 +8 +12 +17 +20 +23 | - - - - - -14 -15 -4 +9 +18 |
| `ansage-b` (Anlegen und Schuss) | Runde 2 | -13 -3 -3 +2 -0 -1 +3 +8 +11 +14 | - - - - - -23 -24 -13 -0 +9 |
| `ansage-b` (Treffer) | Runde 1 | -3 +3 +8 +11 +13 +12 +11 +15 +26 +26 | - - - -20 -20 -6 +4 +14 +25 - |
| `ansage-b` (Treffer) | Runde 2 | -12 -6 -1 +2 +4 +3 +2 +6 +17 +17 | - - - -29 -29 -15 -5 +5 +16 - |
