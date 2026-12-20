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

## Nacharbeit A: gedämpfte Fassungen aa, ab, ac (Urteil: „a, darf ebenfalls etwas gedämpfter sein“)

Bau: `python bauen.py --daempfung` (Tabelle `DAMP`, 3 s). Übertragen von J-a/J-b/J-c aus #1262: Obertöne (Oktav-Dopplung des Anschwellens, Teiltöne 2 und 3 der Heilung) auf 70/45/25 %, alle Rausch-, Klick- und Hall-Dämpfungsgrenzen auf 72/53/38 % (J-b: 2800 von 5300 Hz), zusätzlich ein Tiefpass 2. Ordnung auf jedem Klang bei 3800/2800/2000 Hz, Mindest-Anstieg des Stoßes 12/16/22 ms, Spitze 0,5/1/2 dB tiefer. Ac hat das Anschwellen um 1,6 dB angehoben, sonst entstand im Tal bei 0,5 s ein zweiter Einsatz (Regel 2). Satz A, B, C unverändert (Gegenprobe: Dateien bitgleich).

`vergleich-a-aa-ab-ac.wav` (13,4 s): die vier Folgen A, aa, ab, ac, je ca. 2,6 s, getrennt durch 1 s Stille.

Messung mit `tools/audio/vergleich_daempfung.py` (Anstieg = Zeit bis 90 % der Spitze der 1-ms-Hüllkurve, Fenster 200 ms):

|---|---|---|---|---|---|
| `a-1-ankuendigung.wav` | 0.950 | -44.2 | 10 | -23.9 | -7.0 |
| `a-2-ausloesung.wav` | 0.194 | -49.4 | 5 | -22.3 | -8.5 |
| `a-3-heilung.wav` | 0.004 | -66.0 | 46 | -22.0 | -13.0 |
| `a-folge.wav` | 0.380 | -45.7 | 10 | -21.5 | -6.3 |
| `aa-1-ankuendigung.wav` | 0.103 | -55.0 | 11 | -25.1 | -7.5 |
| `aa-2-ausloesung.wav` | 0.020 | -58.8 | 10 | -21.9 | -9.0 |
| `aa-3-heilung.wav` | 0.002 | -69.9 | 47 | -22.1 | -13.5 |
| `aa-folge.wav` | 0.036 | -56.1 | 11 | -21.6 | -6.4 |
| `ab-1-ankuendigung.wav` | 0.021 | -60.4 | 11 | -23.6 | -8.0 |
| `ab-2-ausloesung.wav` | 0.004 | -66.1 | 14 | -22.3 | -9.5 |
| `ab-3-heilung.wav` | 0.001 | -74.3 | 46 | -22.4 | -14.0 |
| `ab-folge.wav` | 0.009 | -61.9 | 11 | -21.4 | -6.2 |
| `ac-1-ankuendigung.wav` | 0.004 | -68.4 | 40 | -24.2 | -9.0 |
| `ac-2-ausloesung.wav` | 0.001 | -74.9 | 46 | -23.1 | -10.5 |
| `ac-3-heilung.wav` | 0.000 | -80.0 | 46 | -23.4 | -15.0 |
| `ac-folge.wav` | 0.002 | -70.0 | 40 | -22.2 | -7.4 |

Prüfung `pruefen.py`: alle OK (Spitze, Clipping, letzte 50 ms <= -50 dBFS, ein Einsatz je Ankündigung). Mit Katakomben-/Bossmusik wurde nicht geprüft, `pruefen.py` sieht das nicht vor.

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
| `aa-1-ankuendigung.wav` | 1.45 | -7.5 | -25.1 | -28.2 | 86 | 13 | 0 | 1.29 | -200 |
| `aa-2-ausloesung.wav` | 1.30 | -9.0 | -21.9 | -24.6 | 92 | 8 | 0 | 0.99 | -81 |
| `aa-3-heilung.wav` | 0.80 | -13.5 | -22.1 | -22.2 | 2 | 98 | 0 | 0.65 | -68 |
| `aa-folge.wav` | 2.60 | -6.4 | -21.6 | -22.1 | 65 | 35 | 0 | 2.30 | -200 |
| `ab-1-ankuendigung.wav` | 1.45 | -8.0 | -23.6 | -26.9 | 90 | 10 | 0 | 1.30 | -200 |
| `ab-2-ausloesung.wav` | 1.30 | -9.5 | -22.3 | -24.5 | 94 | 6 | 0 | 0.97 | -81 |
| `ab-3-heilung.wav` | 0.80 | -14.0 | -22.4 | -22.6 | 2 | 98 | 0 | 0.64 | -69 |
| `ab-folge.wav` | 2.60 | -6.2 | -21.4 | -22.1 | 70 | 30 | 0 | 2.30 | -200 |
| `ac-1-ankuendigung.wav` | 1.45 | -9.0 | -24.2 | -27.2 | 92 | 8 | 0 | 1.30 | -200 |
| `ac-2-ausloesung.wav` | 1.30 | -10.5 | -23.1 | -25.4 | 96 | 4 | 0 | 0.93 | -82 |
| `ac-3-heilung.wav` | 0.80 | -15.0 | -23.4 | -23.6 | 2 | 98 | 0 | 0.63 | -70 |
| `ac-folge.wav` | 2.60 | -7.4 | -22.2 | -22.9 | 72 | 28 | 0 | 2.29 | -200 |
