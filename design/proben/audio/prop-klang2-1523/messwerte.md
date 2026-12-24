# Hörprobe #1523: Messwerte

Erzeugt mit `bauen.py` (feste Seeds, `wav.sha256`), gemessen mit `messen.py` über `tools/audio/messen_ordner.py`.
**Alles ungehört:** nur gemessen.

Maßstab (`Ref`): die angenommenen Klänge aus #1458, Commit `3cd30d7f`, Fassung 1.

Bauen in dieser Reihenfolge: `bauen.py`, `messen.py`, `film.py` (hängt die Zeitmarken unten an).

## Aufbau der Fassungen

| Klang | A | B |
|---|---|---|
| Stein-Treffer | ein schwerer breitbandiger Stoß, Grieß, drei kleine Krümel | härterer, hellerer Anschlag, acht unregelmäßig fallende Krümel |
| Sargstapel | trocken wie das Fass (Körner ohne Tonhöhe): Bruch, Rutschen (0,19 s), stehender Sarg (0,45 s) | hohle Kästen (gedämpfte Moden 76–171 Hz) in denselben Schüben |
| Stroh | dumpfer Stoß, langes Rascheln, zwei dumpfe Bretter | Bohlen knacken und kippen, leiseres Rascheln |
| Eisen-Treffer | massiv: drei unharmonische Grundmoden (196/233/317 Hz), kurz | Gitterstäbe: acht kurze Anschläge in 0,26 s |
| Kette | Hängekette: vier Schwünge, tiefere Glieder, 0,94 s | Kerkerkette: Ruck der Kugel, dichtes Rasseln, 0,59 s |
| Gittertür Schloss | Schlüssel kratzt, Riegel schiebt und stößt dumpf an | Schloss fällt an die Stäbe, Riegel zieht zurück |
| Gittertür Schwung | ächzende Angeln (Haft-Gleit-Stöße 24–74 je s), dumpfer Anschlag | Eisen schleift auf Stein (wie beim Fallgitter), dumpfer Anschlag |

Steinklang: `ereignis()`/`griess()` aus `saeule-klang-605/r4`. Holz A: Körner nach Astras Fass-Synthese. Raum: zwei frühe Reflexionen und 0,18 bis 0,3 s Hall wie in #1458.

LUFS −70,0 (z. B. `stein-a`) heißt nur: Datei kürzer als das 400-ms-Messfenster von EBU R128. Dort gilt das 100-ms-Fenster.

## Grundwerte

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `Ref ton-1.wav (Urne)` | 0.82 | -5.8 | -24.4 | -27.1 | 46 | 54 | 1 | 0.53 | -103 |
| `Ref holz-gross-1.wav (Fass)` | 0.98 | -4.2 | -23.2 | -25.0 | 54 | 45 | 1 | 0.67 | -200 |
| `Ref holz-klein-1.wav (Eimer/Stuhl)` | 0.67 | -4.8 | -25.0 | -26.8 | 47 | 48 | 5 | 0.56 | -82 |
| `Ref weich-1.wav (Kürbis)` | 0.83 | -5.8 | -21.6 | -22.5 | 70 | 30 | 0 | 0.70 | -83 |
| `stein-a.wav` | 0.32 | -5.6 | -22.5 | -70.0 | 61 | 39 | 0 | 0.18 | -70 |
| `stein-b.wav` | 0.46 | -4.1 | -23.5 | -22.8 | 16 | 83 | 1 | 0.34 | -93 |
| `sargstapel-a.wav` | 0.86 | -4.1 | -20.3 | -21.5 | 63 | 35 | 2 | 0.77 | -75 |
| `sargstapel-b.wav` | 0.95 | -4.8 | -20.4 | -21.5 | 64 | 35 | 1 | 0.81 | -73 |
| `stroh-a.wav` | 0.83 | -6.8 | -23.9 | -24.8 | 48 | 44 | 7 | 0.72 | -97 |
| `stroh-b.wav` | 0.78 | -4.5 | -22.5 | -22.6 | 36 | 61 | 3 | 0.68 | -95 |
| `eisen-a.wav` | 0.42 | -3.9 | -23.0 | -23.5 | 39 | 61 | 0 | 0.25 | -71 |
| `eisen-b.wav` | 0.40 | -7.5 | -22.7 | -23.1 | 12 | 88 | 0 | 0.28 | -83 |
| `kette-a.wav` | 0.94 | -8.2 | -26.1 | -28.0 | 8 | 92 | 0 | 0.76 | -89 |
| `kette-b.wav` | 0.59 | -6.1 | -25.3 | -26.0 | 36 | 63 | 1 | 0.48 | -90 |
| `gitter-schloss-a.wav` | 0.64 | -8.6 | -24.0 | -23.3 | 44 | 55 | 1 | 0.50 | -74 |
| `gitter-schloss-b.wav` | 0.64 | -7.7 | -22.7 | -22.5 | 41 | 58 | 1 | 0.50 | -73 |
| `gitter-schwung-a.wav` | 1.18 | -8.9 | -22.0 | -21.6 | 49 | 51 | 0 | 1.02 | -79 |
| `gitter-schwung-b.wav` | 1.19 | -7.3 | -21.7 | -21.0 | 27 | 73 | 1 | 1.04 | -77 |

## Aufbau und Trockenheit neben dem Vergleichsklang

*Anstieg* = ms bis zum 10-ms-Pegel 6 dB unter dem Höchstwert. *bis −20 dB* = letzter Zeitpunkt über Höchstwert −20 dB. *nach 200 ms* = Anteil der Energie nach 0,2 s. *Fenster* = lautestes 100-ms-Fenster. *Ton* = stärkster Einzelton über seiner Umgebung (hoch = klingt tonal), dahinter seine Frequenz.

| Klang | Länge s | Anstieg ms | bis −20 dB s | nach 200 ms % | Fenster dBFS | Ton dB (Hz) | Vergleich |
|---|---|---|---|---|---|---|---|
| `Ref ton-1` | 0.82 | 0 | 0.52 | 14 | -16.0 | 14 (770) | – |
| `Ref holz-gross-1` | 0.98 | 0 | 0.51 | 21 | -14.7 | 10 (3332) | – |
| `Ref holz-klein-1` | 0.67 | 0 | 0.51 | 13 | -17.5 | 11 (2740) | – |
| `Ref weich-1` | 0.83 | 0 | 0.70 | 50 | -16.5 | 13 (202) | – |
| `stein-a` | 0.32 | 0 | 0.12 | 0 | -17.5 | 12 (988) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `stein-b` | 0.46 | 0 | 0.26 | 2 | -17.5 | 12 (1768) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `sargstapel-a` | 0.86 | 0 | 0.70 | 48 | -14.5 | 12 (923) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |
| `sargstapel-b` | 0.95 | 0 | 0.81 | 60 | -14.4 | 12 (1841) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |
| `stroh-a` | 0.83 | 0 | 0.63 | 21 | -16.5 | 10 (934) | `Ref weich-1` (0.83 s, -16.5 dBFS) |
| `stroh-b` | 0.78 | 0 | 0.60 | 39 | -16.4 | 14 (151) | `Ref weich-1` (0.83 s, -16.5 dBFS) |
| `eisen-a` | 0.42 | 0 | 0.16 | 0 | -17.0 | 31 (463) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `eisen-b` | 0.40 | 0 | 0.21 | 1 | -17.0 | 18 (374) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `kette-a` | 0.94 | 0 | 0.75 | 28 | -18.5 | 17 (939) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `kette-b` | 0.59 | 0 | 0.48 | 11 | -18.5 | 15 (1381) | `Ref ton-1` (0.82 s, -16.0 dBFS) |
| `gitter-schloss-a` | 0.64 | 351 | 0.47 | 74 | -19.0 | 12 (304) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |
| `gitter-schloss-b` | 0.64 | 0 | 0.48 | 47 | -19.0 | 12 (148) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |
| `gitter-schwung-a` | 1.18 | 209 | 1.01 | 96 | -18.0 | 21 (213) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |
| `gitter-schwung-b` | 1.19 | 276 | 1.01 | 92 | -18.0 | 11 (3505) | `Ref holz-gross-1` (0.98 s, -14.7 dBFS) |

## Neben den Waffenklängen

Fenster-Abstand in dB (Probe minus Waffe). *Summe* = höchste Spitze, wenn beide bei Sample 0 beginnen und mit 0.7 (`SoundBoard.MasterVolume`) gespielt werden. Waffenfenster: Klinge -21.1, Pistole -12.5, Axttreffer -14.7 dBFS.

| Klang | zu Klinge | zu Pistole | zu Axttreffer | Summe mit Klinge dBFS | mit Pistole | mit Axt |
|---|---|---|---|---|---|---|
| `stein-a` | +3.6 | -5.0 | -2.8 | -3.6 | -4.0 | -4.2 |
| `stein-b` | +3.6 | -5.0 | -2.8 | -3.2 | -2.4 | -2.8 |
| `sargstapel-a` | +6.6 | -2.0 | +0.2 | -4.7 | -0.9 | -4.1 |
| `sargstapel-b` | +6.7 | -1.9 | +0.3 | -3.6 | -3.4 | -3.2 |
| `stroh-a` | +4.6 | -3.9 | -1.8 | -3.1 | -2.8 | -3.2 |
| `stroh-b` | +4.7 | -3.9 | -1.7 | -5.5 | -3.5 | -3.0 |
| `eisen-a` | +4.1 | -4.5 | -2.3 | -4.0 | -2.2 | -1.6 |
| `eisen-b` | +4.1 | -4.5 | -2.3 | -5.5 | -3.1 | -3.1 |
| `kette-a` | +2.6 | -6.0 | -3.8 | -5.9 | -3.9 | -3.9 |
| `kette-b` | +2.6 | -6.0 | -3.8 | -4.8 | -4.4 | -4.1 |
| `gitter-schloss-a` | +2.1 | -6.5 | -4.3 | -7.9 | -4.0 | -6.9 |
| `gitter-schloss-b` | +2.1 | -6.5 | -4.3 | -4.4 | -4.3 | -4.7 |
| `gitter-schwung-a` | +3.1 | -5.4 | -3.3 | -7.2 | -4.6 | -7.4 |
| `gitter-schwung-b` | +3.1 | -5.4 | -3.3 | -7.6 | -4.5 | -7.6 |

## Spektrogramme

### stein-a

![stein-a](bilder/stein-a.png)

### stein-b

![stein-b](bilder/stein-b.png)

### sargstapel-a

![sargstapel-a](bilder/sargstapel-a.png)

### sargstapel-b

![sargstapel-b](bilder/sargstapel-b.png)

### stroh-a

![stroh-a](bilder/stroh-a.png)

### stroh-b

![stroh-b](bilder/stroh-b.png)

### eisen-a

![eisen-a](bilder/eisen-a.png)

### eisen-b

![eisen-b](bilder/eisen-b.png)

### kette-a

![kette-a](bilder/kette-a.png)

### kette-b

![kette-b](bilder/kette-b.png)

### gitter-schloss-a

![gitter-schloss-a](bilder/gitter-schloss-a.png)

### gitter-schloss-b

![gitter-schloss-b](bilder/gitter-schloss-b.png)

### gitter-schwung-a

![gitter-schwung-a](bilder/gitter-schwung-a.png)

### gitter-schwung-b

![gitter-schwung-b](bilder/gitter-schwung-b.png)

## Film

`hoerprobe-prop-klang2.mp4`, 53.8 s. Zeitmarken (Beginn des Tons):

| ab s | Dauer s | Klang |
|---|---|---|
| 0.7 | 0.82 | Vergleich Urne zerbricht |
| 3.1 | 0.32 | stein-a |
| 5.1 | 0.46 | stein-b |
| 7.2 | 0.98 | Vergleich Fass zerbricht |
| 9.8 | 0.86 | sargstapel-a |
| 12.3 | 0.95 | sargstapel-b |
| 14.8 | 0.83 | Vergleich Kürbis zerplatzt |
| 17.3 | 0.83 | stroh-a |
| 19.7 | 0.78 | stroh-b |
| 22.1 | 0.82 | Vergleich Urne zerbricht |
| 24.5 | 0.42 | eisen-a |
| 26.6 | 0.40 | eisen-b |
| 28.6 | 0.82 | Vergleich Urne zerbricht |
| 31.0 | 0.94 | kette-a |
| 33.6 | 0.59 | kette-b |
| 35.8 | 0.98 | Vergleich Fass zerbricht |
| 38.4 | 0.64 | gitter-schloss-a |
| 39.5 | 1.18 | gitter-schwung-a |
| 42.3 | 0.64 | gitter-schloss-b |
| 43.4 | 1.19 | gitter-schwung-b |
| 46.2 | 0.45 | stein-a + Klinge |
| 48.3 | 0.46 | stein-b + Klinge |
| 50.3 | 0.45 | eisen-a + Klinge |
| 52.4 | 0.45 | eisen-b + Klinge |
