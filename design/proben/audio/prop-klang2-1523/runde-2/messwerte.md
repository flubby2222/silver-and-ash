# Hörprobe #1523, Runde 2: Messwerte

Urteil zur Runde 1: „Steintreffer A, Sargstapel A, Strohbett B, Eisentreffer A, Kettenklirren A, Gittertür sollte eher quitschend und metallisch sein - nacharbeiten, Stein mit Klingentreffer A“. **Alles hier ist ungehört:** nur gemessen.

Bauen: `bauen.py` (Gittertür, `wav.sha256`), `streuen.py` (Streuungen, `streuungen.sha256`), `messen.py`, `film.py`.

## Gittertür: Aufbau

| Fassung | Schloss | Schwung |
|---|---|---|
| alt A (Runde 1) | Schlüssel kratzt, Riegel schiebt, dumpfer Stoß | ächzende Angel (24–74 Stöße/s), dumpfer Anschlag |
| neu A | Schlüssel klickt, rostiger Riegel kreischt gleitend (470–930 Stöße/s), metallischer Anschlag, Nachklappern | ein langer Quietscher (350–820 Stöße/s), dann Eisen-Anschlag mit klingenden Stäben und Scheppern |
| neu B | hartes Knacken, Schloss schlägt an die Stäbe und scheppert, Bügel quietscht (860–1330 Stöße/s), kleiner Stoß | drei ruckende, hellere Quietscher (560–1300 Stöße/s), härterer Anschlag, längeres Scheppern |

Quietschen: Haft-Gleit-Stöße, deren Folge die Tonhöhe ist, mit Zittern, unregelmäßiger Stoßhöhe und kurzen Sprüngen auf die halbe Tonhöhe; sie regen die Eigenschwingungen der Stäbe an. Anschlag: die Moden von Eisen A (196/233/317 Hz) plus Stäbe 523/688/874 Hz.

## Grundwerte

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `alt A Schloss (gitter-schloss-a.wav)` | 0.64 | -8.6 | -24.0 | -23.3 | 44 | 55 | 1 | 0.50 | -74 |
| `neu A Schloss (gitter-schloss-a.wav)` | 0.75 | -7.2 | -24.6 | -21.6 | 2 | 93 | 5 | 0.58 | -72 |
| `neu B Schloss (gitter-schloss-b.wav)` | 0.75 | -6.2 | -23.5 | -22.1 | 2 | 96 | 2 | 0.61 | -73 |
| `alt A Schwung (gitter-schwung-a.wav)` | 1.18 | -8.9 | -22.0 | -21.6 | 49 | 51 | 0 | 1.02 | -79 |
| `neu A Schwung (gitter-schwung-a.wav)` | 1.45 | -7.4 | -23.4 | -21.2 | 4 | 92 | 4 | 1.29 | -75 |
| `neu B Schwung (gitter-schwung-b.wav)` | 1.50 | -8.1 | -22.3 | -20.0 | 2 | 93 | 5 | 1.37 | -78 |
| `angenommen: Eisen A (eisen-a.wav)` | 0.42 | -3.9 | -23.0 | -23.5 | 39 | 61 | 0 | 0.25 | -71 |
| `angenommen: Kette A (kette-a.wav)` | 0.94 | -8.2 | -26.1 | -28.0 | 8 | 92 | 0 | 0.76 | -89 |

LUFS −70,0 heißt: kürzer als das 400-ms-Messfenster.

## Metall und Schärfe

*Fenster* = lautestes 100-ms-Fenster. *Ton* = stärkster Einzelton über seiner Umgebung (hoch = klingt tonal; das helle „Ding“ der Ablehnungen lag bei 43–54 dB). Anteile an der Gesamtenergie.

| Klang | Länge s | Fenster dBFS | Ton dB (Hz) | 2–5 kHz % | über 5 kHz % | letzter Zeitpunkt über −20 dB s |
|---|---|---|---|---|---|---|
| alt A Schloss | 0.64 | -19.0 | 12 (304) | 4.1 | 0.1 | 0.47 |
| neu A Schloss | 0.75 | -19.4 | 14 (315) | 28.4 | 0.1 | 0.58 |
| neu B Schloss | 0.75 | -19.4 | 21 (315) | 16.3 | 0.1 | 0.58 |
| alt A Schwung | 1.18 | -18.0 | 21 (213) | 0.3 | 0.0 | 1.01 |
| neu A Schwung | 1.45 | -18.5 | 13 (1755) | 33.1 | 0.0 | 1.20 |
| neu B Schwung | 1.50 | -18.5 | 15 (966) | 26.1 | 0.1 | 1.27 |
| angenommen: Eisen A | 0.42 | -17.0 | 31 (463) | 1.1 | 0.0 | 0.16 |
| angenommen: Kette A | 0.94 | -18.5 | 17 (939) | 1.3 | 0.0 | 0.75 |

## Gleitet die Tonhöhe?

Grundfrequenz in aufeinander folgenden 46-ms-Fenstern während des Quietschens (Autokorrelation; die Schätzung kann bei Sprüngen auf die halbe Tonhöhe oder zwischen den Rucken danebenliegen). *Quietschen* und *Anschlag* = lautestes 100-ms-Fenster davor und danach. *Pause* = größter Pegeleinbruch vor dem Anschlag.

| Klang | Grundfrequenz Hz | Quietschen dBFS | Anschlag dBFS | Pause dB |
|---|---|---|---|---|
| neu A Schloss | 531 788 668 324 639 774 | -19.9 | -21.9 | 19 |
| neu B Schloss | 1161 1260 1192 1131 1050 | -20.8 | -26.1 | 21 |
| neu A Schwung | 428 479 519 580 573 558 551 525 588 668 735 788 802 774 760 723 621 580 507 455 | -18.5 | -19.9 | 13 |
| neu B Schwung | 700 747 848 959 938 450 919 1002 1131 604 1131 1192 630 621 588 558 980 865 774 668 | -18.5 | -19.9 | 17 |

## Streuungen der angenommenen Fassungen

Stein A, Sargstapel A, Stroh B, Eisen A, Kette A. Fassung 1 ist der angenommene Klang (bytegleich, per Prüfsumme), 2 bis 4 streuen Seed, Einsätze nach dem Treffer (bis 22 ms), Stärke (0,75 bis 1,3) und Tonhöhe. *Abstand* = mittlerer Unterschied der 10-ms-Hüllkurve zu Fassung 1. Nicht eingebaut.

| Datei | Länge s | Spitze dBFS | Fenster dBFS | letzte 50 ms dBFS | Ton dB (Hz) | Tonhöhe | Abstand dB |
|---|---|---|---|---|---|---|---|
| `stein-1.wav` | 0.32 | -5.6 | -17.5 | -57 | 12 (988) | 1,00 | - |
| `stein-2.wav` | 0.36 | -7.1 | -17.5 | -67 | 12 (1755) | 0,94 | 5.3 |
| `stein-3.wav` | 0.36 | -6.3 | -17.5 | -68 | 11 (519) | 1,06 | 5.4 |
| `stein-4.wav` | 0.38 | -5.9 | -17.5 | -61 | 12 (2134) | 0,97 | 5.1 |
| `sargstapel-1.wav` | 0.86 | -4.1 | -14.5 | -60 | 12 (923) | 1,00 | - |
| `sargstapel-2.wav` | 0.89 | -4.9 | -14.5 | -63 | 10 (3373) | 0,94 | 6.3 |
| `sargstapel-3.wav` | 0.89 | -3.7 | -14.4 | -66 | 12 (934) | 1,06 | 5.4 |
| `sargstapel-4.wav` | 0.88 | -3.9 | -14.5 | -67 | 11 (369) | 0,97 | 5.4 |
| `stroh-1.wav` | 0.78 | -4.5 | -16.4 | -78 | 14 (151) | 1,00 | - |
| `stroh-2.wav` | 0.79 | -4.6 | -16.5 | -84 | 10 (3305) | 0,94 | 3.9 |
| `stroh-3.wav` | 0.79 | -5.7 | -16.5 | -81 | 12 (619) | 1,06 | 4.6 |
| `stroh-4.wav` | 0.77 | -4.7 | -16.5 | -78 | 11 (681) | 0,97 | 4.0 |
| `eisen-1.wav` | 0.42 | -3.9 | -17.0 | -62 | 31 (463) | 1,00 | - |
| `eisen-2.wav` | 0.38 | -4.3 | -17.0 | -57 | 27 (622) | 0,94 | 3.2 |
| `eisen-3.wav` | 0.41 | -4.3 | -17.0 | -58 | 33 (210) | 1,06 | 3.3 |
| `eisen-4.wav` | 0.37 | -3.5 | -17.0 | -57 | 27 (307) | 0,97 | 3.6 |
| `kette-1.wav` | 0.94 | -8.2 | -18.5 | -76 | 17 (939) | 1,00 | - |
| `kette-2.wav` | 0.90 | -8.1 | -18.5 | -72 | 18 (826) | 0,94 | 5.6 |
| `kette-3.wav` | 0.93 | -6.6 | -18.5 | -73 | 17 (377) | 1,06 | 7.5 |
| `kette-4.wav` | 0.89 | -5.5 | -18.5 | -84 | 17 (824) | 0,97 | 7.4 |

## Spektrogramme

Neue Gittertür: links A, rechts B; oben Schloss, unten Schwung (Zeitachse 1,6 s; der Schwung ist 1,45 bis 1,5 s lang).

![Spektrogramme](spektrogramme.png)

## Film

`hoerprobe-gittertuer-r2.mp4`, 46.3 s. Zeitmarken (Beginn und Ende des Tons):

| ab s | bis s | Klang |
|---|---|---|
| 0.7 | 1.3 | alt A Schloss (1.) |
| 1.6 | 2.8 | alt A Schwung (1.) |
| 3.5 | 4.2 | alt A Schloss (2.) |
| 4.5 | 5.6 | alt A Schwung (2.) |
| 7.0 | 7.7 | neu A Schloss (1.) |
| 8.0 | 9.5 | neu A Schwung (1.) |
| 10.2 | 10.9 | neu A Schloss (2.) |
| 11.2 | 12.7 | neu A Schwung (2.) |
| 14.0 | 14.7 | neu B Schloss (1.) |
| 15.0 | 16.5 | neu B Schwung (1.) |
| 17.2 | 18.0 | neu B Schloss (2.) |
| 18.3 | 19.8 | neu B Schwung (2.) |
| 21.1 | 21.4 | stein-1 |
| 21.8 | 22.2 | stein-2 |
| 22.6 | 22.9 | stein-3 |
| 23.3 | 23.7 | stein-4 |
| 25.0 | 25.9 | sargstapel-1 |
| 26.3 | 27.2 | sargstapel-2 |
| 27.6 | 28.5 | sargstapel-3 |
| 28.9 | 29.8 | sargstapel-4 |
| 31.1 | 31.8 | stroh-1 |
| 32.2 | 33.0 | stroh-2 |
| 33.4 | 34.2 | stroh-3 |
| 34.6 | 35.4 | stroh-4 |
| 36.7 | 37.1 | eisen-1 |
| 37.5 | 37.9 | eisen-2 |
| 38.3 | 38.7 | eisen-3 |
| 39.1 | 39.5 | eisen-4 |
| 40.8 | 41.7 | kette-1 |
| 42.1 | 43.0 | kette-2 |
| 43.4 | 44.4 | kette-3 |
| 44.8 | 45.7 | kette-4 |
