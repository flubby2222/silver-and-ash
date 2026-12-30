# Messwerte #1567, Runde 5: der Ruf etwas dumpfer

Urteil nach dem Einbau: "Actually kann der ruf etwas dumpfer". Gemessen an den Dateien; gehoert worden ist
nichts. Neu bauen: `python -B bauen.py`, `python -B messen.py`; Film: `python -B film.py ...`.

| Fassung | Aenderung |
|---|---|
| heute | D1, `assets/audio/waechter-ruf.wav` |
| L | Hoehen ab 2200 Hz um 7 dB leiser |
| M | Hoehen ab 1800 Hz um 15 dB leiser |

## Klangfarbe und Pegel

Schwerpunkt und Anteile ueber den ganzen Ruf (0 bis 3,0 s). Spiel = lauteste 400 ms plus RestVolume 0,631 x
MasterVolume 0,7, am Ohr; alle drei sind auf dieselbe Lautheit gebracht.

| Datei | Schwerpunkt Hz | ueber 1 kHz | ueber 2 kHz | ueber 2 kHz dB | LUFS Datei | LUFS Spiel | LUFS ueber alles | Spitze dBFS | Laenge s |
|---|---|---|---|---|---|---|---|---|---|
| heute | 383 | 3.7 % | 0.16 % | -27.8 | -15.9 | -23.0 | -19.3 | -4.2 | 3.40 |
| L | 370 | 3.1 % | 0.05 % | -32.8 | -15.9 | -23.0 | -19.3 | -4.3 | 3.40 |
| M | 341 | 1.8 % | 0.01 % | -39.1 | -15.9 | -23.0 | -19.1 | -4.3 | 3.40 |

## Bleibt es ein "a"?

LPC-Formanten wie in Runde 4, geeicht an demselben Chor mit festem a, o, u: a 692/1152, o 483/839, u 336/647 Hz. Gezaehlt sind die 100-ms-Fenster ab
2,0 s (Schritt 50 ms, bis -70 dBFS). Anders als in Runde 4 zaehlen nur Pole unter 300 Hz Breite (fuer alle gleich).
Farbe = Pegel 900 bis 1300 Hz (F2 von a) minus 250 bis 450 Hz (F1 von u).

| Datei | F1/F2 bei 1,9 s | 2,4 s | 2,8 s | Fenster a / o / u | Farbe 1,8-2,0 s | 2,2-2,4 s | 2,6-2,8 s |
|---|---|---|---|---|---|---|---|
| heute | 694/1136 (a) | 720/1165 (a) | 707/1190 (a) | 23 / 0 / 0 | +1 | -0 | +0 |
| L | 695/1134 (a) | 732/1169 (a) | 709/1188 (a) | 23 / 0 / 0 | +0 | -1 | -0 |
| M | 694/1130 (a) | 751/1168 (a) | 716/1186 (a) | 23 / 0 / 0 | -1 | -2 | -1 |

## Kommt der Ruf noch durch?

Waechter 5 m entfernt. Stoerbett: Katakomben-Musik, Schritte alle 0,4 s, Klingentreffer alle 0,7 s (im Spiel-
pegel am Ohr). Anteil der 100-ms-Fenster von 0 bis 2,4 s, in denen der Ruf ueber dem Bett liegt, und der mittlere
Abstand dazu; je Band.

| Datei | ganzes Band | 300-3000 Hz | 2000-5000 Hz |
|---|---|---|---|
| heute | 19/24, +5 dB | 22/24, +10 dB | 10/24, -11 dB |
| L | 19/24, +5 dB | 22/24, +10 dB | 10/24, -14 dB |
| M | 20/24, +5 dB | 22/24, +9 dB | 10/24, -17 dB |

Dazu der erste Angriff der Ghule (fruehestens 3,0 s): Ghul-Ankuendigung minus Ausklang, 300 bis 3000 Hz, je 0,1 s.

| Datei | 3,0 | 3,1 | 3,2 |
|---|---|---|---|
| heute | +7 | +19 | still |
| L | +7 | +19 | still |
| M | +8 | +20 | still |

## Spektrogramme (heute, L, M; bis 4 kHz, je 3,5 s)

![heute, L, M](spektrogramme.png)

## Schwaechen

- Ob L oder M das gemeinte "etwas" trifft und ob M noch wie ein offenes "a" klingt, kann nur der Mensch hoeren.
- Geaendert ist nur eine Hoehenabsenkung am fertigen Klang; Stimmen und Raum sind nicht neu gerechnet.
