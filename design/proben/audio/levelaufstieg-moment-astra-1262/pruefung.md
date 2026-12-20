# Rückmessung · XP und Skillpunkt

## Kampfgeräusche aus assets/audio

| Datei | Länge s | Spitze dBFS | Mittel (RMS) dBFS | LUFS | <300 Hz % | 300–3000 Hz % | >3000 Hz % | unter −40 dBFS ab s | letzte 50 ms dBFS |
|---|---|---|---|---|---|---|---|---|---|
| `p1-schuss-1.wav` | 0.60 | -1.5 | -19.7 | -19.3 | 12 | 82 | 7 | 0.37 | -56 |
| `p1-treffer-1.wav` | 0.45 | -4.5 | -27.6 | -24.3 | 2 | 40 | 58 | 0.10 | -74 |
| `p1-schwung-1.wav` | 0.50 | -9.0 | -29.5 | -25.7 | 0 | 57 | 43 | 0.26 | -72 |
| `p1-dash.wav` | 0.60 | -11.0 | -30.1 | -26.6 | 0 | 81 | 19 | 0.42 | -55 |
| `armbrust-schuss.wav` | 0.55 | -1.5 | -18.2 | -19.0 | 95 | 5 | 0 | 0.27 | -200 |
| `p1-gorm-treffer-kopf.wav` | 0.40 | -4.5 | -26.1 | -25.7 | 21 | 71 | 8 | 0.13 | -64 |
| `peitsche-schlag.wav` | 0.93 | -6.0 | -22.9 | -19.7 | 1 | 96 | 3 | 0.68 | -200 |

## Verfahren

Pegelbereich aus den ungerundeten RMS-Extremen oben. Anschläge ab −40 dBFS in 220-Sample-Blöcken nach zwei leisen Blöcken oder am Anfang. FFT mit 8192 Punkten und interpoliertem Maximum in 50-ms-Hann-Fenstern alle 20 ms. Pro Einsatz müssen alle Fenster höchstens 40 Cent vom gleichen Ton aus E Fis G A H C D abweichen. Die Frequenzangabe ist der Median.

Musik ab 42 s in Mono bei Originalpegel. Jeweils gleich lange Abschnitte und Addition ohne Kompressor. Die drei Werte je Spur sind RMS in dBFS unter 300 Hz, von 300 bis 3000 Hz und darüber (Butterworth aus messen_ordner). Ein Band mit Effekt ≥ 6 dB über Musik und Mischung ≥ 3 dB über Musik genügt. Die Mischung muss unter Vollaussteuerung bleiben. Die Folgen enthalten die Einzeldateien zweimal, einschließlich der beiden Pausen.

## j1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3 · max. 0.0 Cent | bestanden |
| Dauer 0.8–1.5 s | 0.9600 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -22.00 | bestanden |
| Spitze ≤ −6 dBFS | -10.75 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.08594 | bestanden |
| musik-katakomben.ogg | Effekt -53.2/-22.4/-43.6 · Musik -27.4/-44.7/-79.6 · Mix -27.4/-22.4/-43.6 · Mixspitze -9.2 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -53.2/-22.4/-43.6 · Musik -24.4/-37.9/-50.7 · Mix -24.4/-22.3/-42.9 · Mixspitze -7.1 dBFS | bestanden |

## j2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.4200 s | bestanden |
| Klarer Beginn und mehrere Töne | 2 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.00 | bestanden |
| Spitze ≤ −6 dBFS | -13.38 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.06439 | bestanden |
| musik-katakomben.ogg | Effekt -46.7/-24.6/-47.7 · Musik -30.1/-44.6/-76.2 · Mix -30.0/-24.5/-47.7 · Mixspitze -11.9 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -46.7/-24.6/-47.7 · Musik -24.0/-37.7/-49.5 · Mix -24.0/-24.4/-45.5 · Mixspitze -7.3 dBFS | bestanden |

## satz-j-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8, E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 209920 / 209920 Samples | bestanden |
| Tonfolge zweimal identisch | 16 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 2.3 / 0.1 ms, -25.5 / -200.0 / -19.9 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.88 | bestanden |
| Spitze ≤ −6 dBFS | -10.75 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.08594 | bestanden |
| musik-katakomben.ogg | Effekt -52.4/-25.3/-46.9 · Musik -26.7/-44.8/-85.7 · Mix -26.7/-25.3/-46.9 · Mixspitze -9.2 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -52.4/-25.3/-46.9 · Musik -24.1/-37.5/-50.9 · Mix -24.1/-25.1/-45.4 · Mixspitze -6.2 dBFS | bestanden |

## k1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E3 164.8, H3 246.9, D4 293.7, E4 329.6, G4 392.0, E4 329.6 · max. 0.1 Cent | bestanden |
| Dauer 0.8–1.5 s | 1.1700 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 5 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -22.00 | bestanden |
| Spitze ≤ −6 dBFS | -12.87 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.01779 | bestanden |
| musik-katakomben.ogg | Effekt -27.5/-26.5/-71.3 · Musik -27.5/-44.2/-80.4 · Mix -25.5/-26.4/-70.8 · Mixspitze -10.0 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -27.5/-26.5/-71.3 · Musik -24.2/-38.0/-50.1 · Mix -22.5/-26.3/-50.1 · Mixspitze -8.9 dBFS | bestanden |

## k2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | G3 196.0, H3 246.9, E4 329.6 · max. 0.0 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.5800 s | bestanden |
| Klarer Beginn und mehrere Töne | 3 Einsätze, erster bei 5 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.00 | bestanden |
| Spitze ≤ −6 dBFS | -14.93 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.01404 | bestanden |
| musik-katakomben.ogg | Effekt -29.8/-28.6/-73.4 · Musik -29.6/-44.6/-77.5 · Mix -26.7/-28.6/-72.0 · Mixspitze -12.8 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -29.8/-28.6/-73.4 · Musik -24.3/-37.7/-49.5 · Mix -23.1/-28.1/-49.5 · Mixspitze -8.6 dBFS | bestanden |

## satz-k-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E3 164.8, H3 246.9, D4 293.7, E4 329.6, G4 392.0, E4 329.6, G3 196.0, H3 246.9, E4 329.6, E3 164.8, H3 246.9, D4 293.7, E4 329.6, G4 392.0, E4 329.6, G3 196.0, H3 246.9, E4 329.6 · max. 0.1 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 242550 / 242550 Samples | bestanden |
| Tonfolge zweimal identisch | 18 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 6.5 / 8.8 ms, -23.5 / -200.0 / -23.0 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.53 | bestanden |
| Spitze ≤ −6 dBFS | -12.87 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.01779 | bestanden |
| musik-katakomben.ogg | Effekt -30.1/-29.0/-73.8 · Musik -26.4/-44.9/-86.2 · Mix -24.9/-28.9/-73.6 · Mixspitze -9.5 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -30.1/-29.0/-73.8 · Musik -23.9/-37.6/-50.9 · Mix -22.9/-28.5/-50.9 · Mixspitze -7.9 dBFS | bestanden |

## l1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E4 329.6, H4 493.9, G4 392.0, D5 587.3, H4 493.9, E5 659.3 · max. 0.1 Cent | bestanden |
| Dauer 0.8–1.5 s | 1.0750 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -22.00 | bestanden |
| Spitze ≤ −6 dBFS | -13.50 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.06308 | bestanden |
| musik-katakomben.ogg | Effekt -38.8/-23.1/-42.6 · Musik -27.4/-44.6/-80.1 · Mix -27.1/-23.1/-42.6 · Mixspitze -9.4 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -38.8/-23.1/-42.6 · Musik -24.3/-38.0/-49.9 · Mix -24.2/-22.9/-41.9 · Mixspitze -7.4 dBFS | bestanden |

## l2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | G4 392.0, D5 587.3, H4 493.9 · max. 0.1 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.5150 s | bestanden |
| Klarer Beginn und mehrere Töne | 3 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.00 | bestanden |
| Spitze ≤ −6 dBFS | -15.87 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04504 | bestanden |
| musik-katakomben.ogg | Effekt -42.1/-25.1/-45.3 · Musik -30.0/-44.9/-77.0 · Mix -29.7/-25.1/-45.3 · Mixspitze -12.2 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -42.1/-25.1/-45.3 · Musik -24.0/-37.9/-49.3 · Mix -23.9/-25.0/-43.9 · Mixspitze -8.5 dBFS | bestanden |

## satz-l-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E4 329.6, H4 493.9, G4 392.0, D5 587.3, H4 493.9, E5 659.3, G4 392.0, D5 587.3, H4 493.9, E4 329.6, H4 493.9, G4 392.0, D5 587.3, H4 493.9, E5 659.3, G4 392.0, D5 587.3, H4 493.9 · max. 0.1 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 228438 / 228438 Samples | bestanden |
| Tonfolge zweimal identisch | 18 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 1.8 / 0.6 ms, -22.6 / -200.0 / -22.3 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.67 | bestanden |
| Spitze ≤ −6 dBFS | -13.50 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.06308 | bestanden |
| musik-katakomben.ogg | Effekt -41.7/-25.8/-45.4 · Musik -26.6/-44.9/-86.0 · Mix -26.5/-25.7/-45.4 · Mixspitze -9.1 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -41.7/-25.8/-45.4 · Musik -23.9/-37.5/-50.8 · Mix -23.8/-25.5/-44.3 · Mixspitze -7.4 dBFS | bestanden |

## Grenzen

Das Verfahren misst dominante Töne und Pegel. Der Sprungtest erkennt grobe Diskontinuitäten, kann Knacken nicht sicher ausschließen. Die zwei Musikausschnitte bilden weder alle Spielphasen noch gleichzeitige Treffer, die tatsächliche Spielmischung oder Lautsprecher ab. Ob der Reset als Belohnung wirkt und der zweite Einsatz als eigener Punktgewinn verstanden wird, kann nur eine Hörprobe klären. Nichts wurde abgespielt.

## Gedämpfte Fassungen von J: ja, jb, jc

Gleiche Kriterien wie oben, Musik wie oben.
## ja1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3 · max. 0.0 Cent | bestanden |
| Dauer 0.8–1.5 s | 0.9600 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -22.50 | bestanden |
| Spitze ≤ −6 dBFS | -11.99 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04880 | bestanden |
| musik-katakomben.ogg | Effekt -53.3/-22.8/-49.2 · Musik -27.4/-44.7/-79.6 · Mix -27.4/-22.8/-49.2 · Mixspitze -9.7 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -53.3/-22.8/-49.2 · Musik -24.4/-37.9/-50.7 · Mix -24.4/-22.7/-46.9 · Mixspitze -7.5 dBFS | bestanden |

## ja2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.4200 s | bestanden |
| Klarer Beginn und mehrere Töne | 2 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.50 | bestanden |
| Spitze ≤ −6 dBFS | -14.70 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04242 | bestanden |
| musik-katakomben.ogg | Effekt -46.9/-25.1/-53.2 · Musik -30.1/-44.6/-76.2 · Mix -30.0/-25.0/-53.2 · Mixspitze -12.8 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -46.9/-25.1/-53.2 · Musik -24.0/-37.7/-49.5 · Mix -24.0/-24.9/-47.9 · Mixspitze -7.6 dBFS | bestanden |

## satz-ja-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8, E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 209920 / 209920 Samples | bestanden |
| Tonfolge zweimal identisch | 16 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 2.3 / 0.1 ms, -25.6 / -200.0 / -20.5 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -25.38 | bestanden |
| Spitze ≤ −6 dBFS | -11.99 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04880 | bestanden |
| musik-katakomben.ogg | Effekt -52.6/-25.8/-52.5 · Musik -26.7/-44.8/-85.7 · Mix -26.7/-25.7/-52.5 · Mixspitze -9.7 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -52.6/-25.8/-52.5 · Musik -24.1/-37.5/-50.9 · Mix -24.1/-25.5/-48.6 · Mixspitze -7.5 dBFS | bestanden |

## jb1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3 · max. 0.0 Cent | bestanden |
| Dauer 0.8–1.5 s | 0.9600 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -23.00 | bestanden |
| Spitze ≤ −6 dBFS | -12.93 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04001 | bestanden |
| musik-katakomben.ogg | Effekt -53.6/-23.3/-54.9 · Musik -27.4/-44.7/-79.6 · Mix -27.4/-23.3/-54.8 · Mixspitze -9.9 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -53.6/-23.3/-54.9 · Musik -24.4/-37.9/-50.7 · Mix -24.4/-23.1/-49.3 · Mixspitze -7.5 dBFS | bestanden |

## jb2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.4200 s | bestanden |
| Klarer Beginn und mehrere Töne | 2 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -25.00 | bestanden |
| Spitze ≤ −6 dBFS | -15.52 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.02838 | bestanden |
| musik-katakomben.ogg | Effekt -47.1/-25.6/-61.4 · Musik -30.1/-44.6/-76.2 · Mix -30.0/-25.5/-61.3 · Mixspitze -13.2 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -47.1/-25.6/-61.4 · Musik -24.0/-37.7/-49.5 · Mix -24.0/-25.3/-49.2 · Mixspitze -7.7 dBFS | bestanden |

## satz-jb-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8, E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 209920 / 209920 Samples | bestanden |
| Tonfolge zweimal identisch | 16 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 2.3 / 0.1 ms, -25.6 / -200.0 / -20.9 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -25.88 | bestanden |
| Spitze ≤ −6 dBFS | -12.93 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.04001 | bestanden |
| musik-katakomben.ogg | Effekt -52.8/-26.3/-58.4 · Musik -26.7/-44.8/-85.7 · Mix -26.7/-26.2/-58.4 · Mixspitze -9.9 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -52.8/-26.3/-58.4 · Musik -24.1/-37.5/-50.9 · Mix -24.1/-25.9/-50.2 · Mixspitze -7.5 dBFS | bestanden |

## jc1-levelaufstieg.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3 · max. 0.0 Cent | bestanden |
| Dauer 0.8–1.5 s | 0.9600 s | bestanden |
| Klarer Beginn und mehrere Töne | 6 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -24.00 | bestanden |
| Spitze ≤ −6 dBFS | -13.95 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.03122 | bestanden |
| musik-katakomben.ogg | Effekt -54.6/-24.3/-59.4 · Musik -27.4/-44.7/-79.6 · Mix -27.4/-24.3/-59.4 · Mixspitze -10.3 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -54.6/-24.3/-59.4 · Musik -24.4/-37.9/-50.7 · Mix -24.4/-24.1/-50.1 · Mixspitze -8.0 dBFS | bestanden |

## jc2-skillpunkt-erhalten.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer 0.3–0.7 s | 0.4200 s | bestanden |
| Klarer Beginn und mehrere Töne | 2 Einsätze, erster bei 0 ms | bestanden |
| RMS -30.1 bis -18.2 dBFS | -26.00 | bestanden |
| Spitze ≤ −6 dBFS | -16.65 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.02255 | bestanden |
| musik-katakomben.ogg | Effekt -48.3/-26.5/-65.7 · Musik -30.1/-44.6/-76.2 · Mix -30.0/-26.4/-65.3 · Mixspitze -13.7 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -48.3/-26.5/-65.7 · Musik -24.0/-37.7/-49.5 · Mix -24.0/-26.2/-49.4 · Mixspitze -8.3 dBFS | bestanden |

## satz-jc-folge.wav

| Kriterium | Messung | Ergebnis |
|---|---|---|
| Mono, 16 Bit, 44100 Hz | (1, 2, 44100) | bestanden |
| Tonvorrat e-Moll · Hz | E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8, E5 659.3, G5 784.0, H5 987.8, D6 1174.7, E6 1318.5, E5 659.3, H4 493.9, H5 987.8 · max. 0.0 Cent | bestanden |
| Dauer und PCM inklusive 2 × 1 s Pause | 209920 / 209920 Samples | bestanden |
| Tonfolge zweimal identisch | 16 Töne | bestanden |
| Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, beidseits über −35 dBFS | 2.3 / 0.1 ms, -26.3 / -200.0 / -22.4 dBFS | bestanden |
| RMS -30.1 bis -18.2 dBFS | -26.88 | bestanden |
| Spitze ≤ −6 dBFS | -13.95 | bestanden |
| Kein Clipping | 0 Vollaussteuerungen | bestanden |
| Stille letzte 50 ms | Spitze -200.0 dBFS | bestanden |
| Knacktest · Randwerte null, Samplesprung < 0,10 FS | 0.0, 0.0, Δ 0.03122 | bestanden |
| musik-katakomben.ogg | Effekt -54.0/-27.2/-62.9 · Musik -26.7/-44.8/-85.7 · Mix -26.7/-27.2/-62.9 · Mixspitze -10.3 dBFS | bestanden |
| musik-boss-r43.ogg | Effekt -54.0/-27.2/-62.9 · Musik -24.1/-37.5/-50.9 · Mix -24.1/-26.8/-50.6 · Mixspitze -8.0 dBFS | bestanden |


## Dämpfung gegenüber J (Aufstieg, Klang 1)

| Datei | Anteil >3000 Hz in % der Energie | >3000 Hz dBFS | Anstieg bis 90 % der ersten Spitze ms | RMS dBFS |
|---|---|---|---|---|
| `j1-levelaufstieg.wav` | 0.689 | -43.6 | 9 | -22.0 |
| `ja1-levelaufstieg.wav` | 0.212 | -49.2 | 10 | -22.5 |
| `jb1-levelaufstieg.wav` | 0.065 | -54.9 | 15 | -23.0 |
| `jc1-levelaufstieg.wav` | 0.029 | -59.4 | 19 | -24.0 |
