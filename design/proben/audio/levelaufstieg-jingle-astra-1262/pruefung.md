# Rückmessung der Jingles

## Vergleich aus assets/audio

OGG jeweils erste vier Sekunden mono, WAV vollständig. messen_ordner.py liefert Pegel und Bandanteile. Ergänzt ist der energiegewichtete Schwerpunkt (Hann, 1024 Samples). Grenzen sind die ungerundeten Minima und Maxima je Spalte der vier Spektralwerte.

| Referenz | RMS dBFS | Hz | unter 300 % | 300–3000 % | über 3000 % |
|---|---:|---:|---:|---:|---:|
| ambiente-katakomben.ogg | -38.7 | 35.453 | 99.428 | 0.514 | 0.059 |
| musik-boss-r43.ogg | -28.2 | 116.376 | 89.830 | 10.169 | 0.001 |
| musik-boss.ogg | -23.8 | 104.454 | 93.209 | 6.791 | 0.000 |
| musik-haendler.ogg | -25.4 | 108.191 | 89.113 | 10.887 | 0.000 |
| musik-hauptmenue.ogg | -22.4 | 162.893 | 78.325 | 21.675 | 0.000 |
| musik-katakomben.ogg | -26.3 | 111.459 | 92.037 | 7.962 | 0.000 |
| brunnen-glueck.wav | -18.9 | 358.903 | 30.085 | 69.915 | 0.000 |
| brunnen-wasser.wav | -36.2 | 265.025 | 45.349 | 54.649 | 0.002 |
| brunnen-wurf.wav | -23.6 | 356.322 | 32.652 | 67.347 | 0.001 |
| p1-aufheben-ausruestung.wav | -28.9 | 190.273 | 66.014 | 33.985 | 0.000 |
| p1-aufheben-phiole.wav | -28.3 | 498.943 | 23.444 | 76.550 | 0.006 |
| p1-aufheben-schluessel.wav | -27.1 | 548.974 | 21.129 | 78.849 | 0.021 |
| p1-aufheben-silber.wav | -30.0 | 701.739 | 9.963 | 89.987 | 0.050 |
| p1-aufheben-weihmunition.wav | -31.4 | 601.697 | 15.016 | 84.957 | 0.027 |
| p1-menue-klick.wav | -34.5 | 5649.125 | 3.092 | 55.320 | 41.588 |
| p1-kiste-oeffnen.wav | -28.6 | 928.397 | 16.319 | 81.611 | 2.070 |
| skillpunkt.wav | -23.0 | 191.085 | 69.081 | 30.919 | 0.000 |

## Einzelprüfungen

Einsatz ab −40 dBFS in 5-ms-Blöcken nach mindestens zwei leisen Blöcken oder am Anfang. Tonhöhen aus 50-ms-Hann-Fenstern alle 20 ms, FFT mit 8192 Punkten, interpoliertes Maximum. Angegeben sind Einsatz in ms und Median in Hz. Jedes Fenster muss binnen 40 Cent desselben Skalentons liegen. Intervalle zählen mit Richtung in Halbtönen. Abklingzeit ab gemessenem Einsatz bis dauerhaft unter −40 dBFS im 10-ms-Raster.

### g1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 1–1.8 s | 1.055 | bestanden |
| RMS -23 ±0,3 dBFS | -23.00 | bestanden |
| Anschläge ≥ 4 | 6 · 5 ms H3 246.3 Hz, 130 ms E4 330.9 Hz, 254 ms G4 392.4 Hz, 504 ms Fis4 371.2 Hz, 629 ms H3 246.2 Hz, 753 ms E4 331.0 Hz | bestanden |
| E Fis G A H C D | max. 11.4 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Abklingen ≤ 300 ms | 227 ms | bestanden |
| Schwerpunkt Hz | 418.386 (35.453–5649.125) | bestanden |
| Tief % | 12.540 (3.092–99.428) | bestanden |
| Mitte % | 87.459 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -13.04 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01691 | bestanden |

### g2-boon-gewaehlt.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.655 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 4 · 5 ms H3 245.6 Hz, 105 ms E4 331.4 Hz, 205 ms G4 391.4 Hz, 354 ms E4 330.9 Hz | bestanden |
| E Fis G A H C D | max. 10.7 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Gemeinsames Intervall | [3, 5] | bestanden |
| Abklingen ≤ 300 ms | 226 ms | bestanden |
| Schwerpunkt Hz | 426.667 (35.453–5649.125) | bestanden |
| Tief % | 11.987 (3.092–99.428) | bestanden |
| Mitte % | 88.012 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -15.19 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01318 | bestanden |

### g3-skillpunkt-vergeben.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.430 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 2 · 5 ms H3 246.3 Hz, 130 ms E4 330.9 Hz | bestanden |
| E Fis G A H C D | max. 9.7 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Gemeinsames Intervall | [5] | bestanden |
| Abklingen ≤ 300 ms | 220 ms | bestanden |
| Schwerpunkt Hz | 405.757 (35.453–5649.125) | bestanden |
| Tief % | 15.918 (3.092–99.428) | bestanden |
| Mitte % | 84.082 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -15.42 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01282 | bestanden |

### satz-g-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Drei geprüfte PCM-Teile identisch, zweimal 1 s Pause | 182575 Samples, 4.140 s | bestanden |
| Schwerpunkt Hz | 417.970 (35.453–5649.125) | bestanden |
| Tief % | 12.936 (3.092–99.428) | bestanden |
| Mitte % | 87.064 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -13.04 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01691 | bestanden |

### h1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 1–1.8 s | 1.105 | bestanden |
| RMS -23 ±0,3 dBFS | -23.00 | bestanden |
| Anschläge ≥ 4 | 6 · 5 ms E4 329.6 Hz, 185 ms D4 293.5 Hz, 294 ms H3 246.9 Hz, 514 ms E4 329.5 Hz, 624 ms G4 392.2 Hz, 803 ms H4 493.8 Hz | bestanden |
| E Fis G A H C D | max. 1.5 Cent | bestanden |
| Schluss E oder H | H | bestanden |
| Abklingen ≤ 300 ms | 217 ms | bestanden |
| Schwerpunkt Hz | 403.651 (35.453–5649.125) | bestanden |
| Tief % | 15.074 (3.092–99.428) | bestanden |
| Mitte % | 84.925 (0.514–89.987) | bestanden |
| Hoch % | 0.001 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -14.39 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01740 | bestanden |

### h2-boon-gewaehlt.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.670 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 4 · 5 ms H3 247.0 Hz, 125 ms E4 329.6 Hz, 224 ms G4 392.2 Hz, 369 ms H4 493.8 Hz | bestanden |
| E Fis G A H C D | max. 1.3 Cent | bestanden |
| Schluss E oder H | H | bestanden |
| Gemeinsames Intervall | [3, 4, 5] | bestanden |
| Abklingen ≤ 300 ms | 211 ms | bestanden |
| Schwerpunkt Hz | 458.440 (35.453–5649.125) | bestanden |
| Tief % | 10.747 (3.092–99.428) | bestanden |
| Mitte % | 89.252 (0.514–89.987) | bestanden |
| Hoch % | 0.001 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -16.23 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01407 | bestanden |

### h3-skillpunkt-vergeben.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.560 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 3 · 5 ms E4 329.5 Hz, 150 ms D4 293.5 Hz, 259 ms H3 246.9 Hz | bestanden |
| E Fis G A H C D | max. 1.1 Cent | bestanden |
| Schluss E oder H | H | bestanden |
| Gemeinsames Intervall | [-3, -2] | bestanden |
| Abklingen ≤ 300 ms | 211 ms | bestanden |
| Schwerpunkt Hz | 311.510 (35.453–5649.125) | bestanden |
| Tief % | 28.979 (3.092–99.428) | bestanden |
| Mitte % | 71.021 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -16.35 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.00775 | bestanden |

### satz-h-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Drei geprüfte PCM-Teile identisch, zweimal 1 s Pause | 191173 Samples, 4.335 s | bestanden |
| Schwerpunkt Hz | 398.260 (35.453–5649.125) | bestanden |
| Tief % | 16.714 (3.092–99.428) | bestanden |
| Mitte % | 83.286 (0.514–89.987) | bestanden |
| Hoch % | 0.001 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -14.39 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01740 | bestanden |

### i1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 1–1.8 s | 1.185 | bestanden |
| RMS -23 ±0,3 dBFS | -23.00 | bestanden |
| Anschläge ≥ 4 | 7 · 5 ms G3 195.4 Hz, 130 ms H3 247.1 Hz, 254 ms E4 329.3 Hz, 449 ms G3 195.4 Hz, 574 ms H3 247.1 Hz, 693 ms A4 439.6 Hz, 888 ms E4 329.3 Hz | bestanden |
| E Fis G A H C D | max. 6.4 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Abklingen ≤ 300 ms | 222 ms | bestanden |
| Schwerpunkt Hz | 363.302 (35.453–5649.125) | bestanden |
| Tief % | 19.112 (3.092–99.428) | bestanden |
| Mitte % | 80.888 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -13.32 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01379 | bestanden |

### i2-boon-gewaehlt.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.555 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 3 · 10 ms G3 195.4 Hz, 135 ms H3 247.1 Hz, 254 ms E4 329.3 Hz | bestanden |
| E Fis G A H C D | max. 6.4 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Gemeinsames Intervall | [4, 5] | bestanden |
| Abklingen ≤ 300 ms | 216 ms | bestanden |
| Schwerpunkt Hz | 342.575 (35.453–5649.125) | bestanden |
| Tief % | 21.818 (3.092–99.428) | bestanden |
| Mitte % | 78.181 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -15.82 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.00903 | bestanden |

### i3-skillpunkt-vergeben.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Dauer 0.3–0.7 s | 0.485 | bestanden |
| RMS -25 ±0,3 dBFS | -25.00 | bestanden |
| Anschläge ≥ 2 | 2 · 5 ms A4 439.6 Hz, 185 ms E4 329.3 Hz | bestanden |
| E Fis G A H C D | max. 3.9 Cent | bestanden |
| Schluss E oder H | E | bestanden |
| Gemeinsames Intervall | [-5] | bestanden |
| Abklingen ≤ 300 ms | 215 ms | bestanden |
| Schwerpunkt Hz | 384.287 (35.453–5649.125) | bestanden |
| Tief % | 12.005 (3.092–99.428) | bestanden |
| Mitte % | 87.995 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -16.66 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.00919 | bestanden |

### satz-i-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Drei geprüfte PCM-Teile identisch, zweimal 1 s Pause | 186322 Samples, 4.225 s | bestanden |
| Schwerpunkt Hz | 362.787 (35.453–5649.125) | bestanden |
| Tief % | 18.445 (3.092–99.428) | bestanden |
| Mitte % | 81.554 (0.514–89.987) | bestanden |
| Hoch % | 0.000 (0.000–41.588) | bestanden |
| Spitze ≤ −6 dBFS | -13.32 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Randwerte null, größter Samplesprung < 0,08 FS | 0.0, 0.0, Δ 0.01379 | bestanden |

## Grenzen

Die Messung erfasst die dominante Melodie einstimmiger Dateien. Sie erkennt keine verdeckten Nebenstimmen zuverlässig. Der Sprungtest sucht auffällige Diskontinuitäten, garantiert aber keine subjektive Knackfreiheit. Die Vergleichsspanne beschreibt getrennte Merkmale und keine klangliche Übereinstimmung. Eingängigkeit, metallischer Eindruck, Stimmung und Wirkung über laufender Musik bleiben der Hörprobe vorbehalten. Es wurde nichts abgespielt.
