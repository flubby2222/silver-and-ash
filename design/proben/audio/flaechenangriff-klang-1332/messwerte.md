# Messwerte Flächenangriff Gruftwächter (#1332)

Erzeugt mit `python tools/audio/messen_ordner.py design/proben/audio/flaechenangriff-klang-1332 --bilder bilder` und `python pruefen.py` (Einsätze, Clipping). Spektrogramme: `bilder/<datei>.png`.

## Neue Dateien

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `a-1-ankuendigung.wav` | 1.45 | -7.0 | -23.9 | -26.0 | 80 | 19 | 1 | 1.30 | -200 |
| `a-2-ausloesung.wav` | 1.30 | -8.5 | -22.3 | -24.5 | 88 | 12 | 0 | 0.97 | -82 |
| `a-3-heilung.wav` | 0.80 | -13.0 | -22.0 | -22.9 | 1 | 99 | 0 | 0.65 | -68 |
| `a-folge.wav` | 2.60 | -6.3 | -21.5 | -21.7 | 61 | 38 | 0 | 2.30 | -200 |
| `b-1-ankuendigung.wav` | 1.45 | -7.0 | -26.4 | -27.8 | 53 | 47 | 0 | 1.29 | -200 |
| `b-2-ausloesung.wav` | 1.30 | -7.5 | -24.7 | -25.1 | 58 | 41 | 1 | 0.75 | -99 |
| `b-3-heilung.wav` | 0.80 | -13.0 | -24.2 | -24.5 | 1 | 99 | 0 | 0.61 | -72 |
| `b-folge.wav` | 2.60 | -7.0 | -23.9 | -23.6 | 40 | 59 | 1 | 2.26 | -200 |
| `c-1-ankuendigung.wav` | 1.45 | -7.0 | -25.8 | -28.2 | 80 | 17 | 3 | 1.28 | -200 |
| `c-2-ausloesung.wav` | 1.30 | -7.5 | -23.4 | -23.0 | 55 | 40 | 5 | 0.94 | -91 |
| `c-3-heilung.wav` | 0.80 | -13.0 | -22.5 | -22.7 | 11 | 89 | 0 | 0.67 | -65 |
| `c-folge.wav` | 2.60 | -7.0 | -22.5 | -21.6 | 48 | 49 | 3 | 2.32 | -200 |

## Prüfung (Spitze ≤ −6 dBFS, kein Clipping, letzte 50 ms ≤ −50 dBFS, Einsätze nach Regel 2)

```
a-1-ankuendigung.wav       Einsaetze [0.0]                        Spitze   -7.0  Clipping 0  letzte50ms -200.0 OK
a-2-ausloesung.wav         Einsaetze [0.0]                        Spitze   -8.5  Clipping 0  letzte50ms  -73.4 OK
a-3-heilung.wav            Einsaetze [0.0]                        Spitze  -13.0  Clipping 0  letzte50ms  -57.6 OK
a-folge.wav                Einsaetze [0.0, 1.21, 1.7]             Spitze   -6.3  Clipping 0  letzte50ms -200.0 OK
b-1-ankuendigung.wav       Einsaetze [0.0]                        Spitze   -7.0  Clipping 0  letzte50ms -200.0 OK
b-2-ausloesung.wav         Einsaetze [0.0]                        Spitze   -7.5  Clipping 0  letzte50ms  -84.3 OK
b-3-heilung.wav            Einsaetze [0.0]                        Spitze  -13.0  Clipping 0  letzte50ms  -60.5 OK
b-folge.wav                Einsaetze [0.0, 1.22, 1.7]             Spitze   -7.0  Clipping 0  letzte50ms -200.0 OK
c-1-ankuendigung.wav       Einsaetze [0.0]                        Spitze   -7.0  Clipping 0  letzte50ms -200.0 OK
c-2-ausloesung.wav         Einsaetze [0.0]                        Spitze   -7.5  Clipping 0  letzte50ms  -78.3 OK
c-3-heilung.wav            Einsaetze [0.0]                        Spitze  -13.0  Clipping 0  letzte50ms  -54.3 OK
c-folge.wav                Einsaetze [0.0, 1.2]                   Spitze   -7.0  Clipping 0  letzte50ms -200.0 OK
```

Einsätze: Zeit in s, an der der 10-ms-Pegel binnen 50 ms um mehr als 8 dB steigt (Beginn zählt). Jede Ankündigung hat genau einen (den Stabstoß bei 0 s). In der Folge stehen Ring (bei 1,2 s) und Heilung (bei 1,65 s) als eigene Einsätze; in A und B ist der Ring gemessen als Einsatz erkennbar, in C und die Heilung in A/C nicht (sie liegen auf noch klingendem Material, die Heilung von C setzt mit 140 ms langsam ein).

## Bezug: vorhandene Klänge

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `p1-gorm-ankuendigung-hammer.wav` | 1.00 | -8.2 | -18.2 | -19.1 | 65 | 33 | 2 | 0.99 | -15 |
| `p1-gorm-aufschlag.wav` | 1.00 | -2.5 | -23.1 | -23.2 | 51 | 49 | 0 | 0.24 | -100 |
| `p1-ghul-ankuendigung.wav` | 1.00 | -2.4 | -20.2 | -20.8 | 49 | 49 | 2 | 0.99 | -14 |
| `saeule-bruch.wav` | 2.00 | -5.3 | -21.4 | -23.6 | 97 | 3 | 0 | 1.36 | -200 |
| `p1-aufheben-phiole.wav` | 0.80 | -8.0 | -28.3 | -27.1 | 23 | 77 | 0 | 0.26 | -84 |
