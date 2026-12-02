# Bestand und Leitlinien, Runde 26 (Issue #907)

Gemessen am 2026-12-02 mit `D:\SilverAsh-Audio-Tmp-R26\messen26.py` (Kopie von `messen25.py`, nimmt Dateipfade; ffmpeg `ebur128`, `volumedetect`, Bandpass je Band, Schwerpunkt grob aus den Bandmitten) und gegen `tools/audio/musik_pruefen.py` abgeglichen. Am Bestand ist nichts geändert.

**Abweichung vom Auftrag:** Im Spiel laufen vier Stücke, nicht zwei: `musik-hauptmenue.ogg`, `musik-katakomben.ogg`, `musik-haendler.ogg`, `musik-boss.ogg` (alle in `assets/audio/`, Erzeuger `tools/audio/musik_erzeugen.py` und `musik_boss_haendler.py`, `assets/HERKUNFT.md` Zeilen 41, 42, 218 bis 222). Alle vier stehen in e-Moll mit derselben Klangwelt (tiefe Glocke, Chor-Pad, Herzschlag-Puls, ein Hall mit RT60 2,8 s, eine PS1-Kette).

## Tabelle

Band-RMS in dBFS (Mono-Mischung). Tempo: Schläge je Minute. Quellen: G Glocke, C Chor, H Herzschlag/Puls, B Bass, K Kick, T Tick, Hh Hi-Hat, Tom.

| Stück | Tonart | Tempo | Länge | Quellen | LUFS | LRA | True Peak | Mittel | Schwerpunkt | 60-120 Hz | 120-250 Hz | 250-500 Hz | 1-2 kHz | 4-8 kHz |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| musik-hauptmenue | e-Moll | 60 | 72 s | G, C, H | -22,3 | 6,1 | -7,8 | -23,5 | 162 Hz | -28,4 | -28,7 | -32,8 | -49,4 | -73,4 |
| musik-katakomben | e-Moll | 60 | 64 s | G, C, H | -22,5 | 2,6 | -10,6 | -24,0 | 145 Hz | -30,5 | -30,4 | -37,0 | -57,9 | -81,9 |
| musik-haendler | e-Moll | frei (Chor-Atem) | 40 s | C, G | -22,6 | 2,9 | -10,7 | -24,0 | 167 Hz | -30,9 | -31,1 | -35,1 | -51,8 | -76,0 |
| musik-boss | e-Moll | 96 | 40 s | B-Puls, C, G | -22,9 | 2,7 | -10,3 | -24,0 | 125 Hz | -28,0 | -30,0 | -36,4 | -56,5 | -80,3 |
| r18-b (Hub, Beat) | e-Moll | 120 | 192 s | C, G, Motiv, K, T, Hh, Tom, B | -23,0 | 3,8 | -6,5 | -24,0 | 151 Hz | -28,9 | -29,7 | -33,4 | -50,1 | -67,3 |
| r21-3 (ohne Motiv) | C-phrygisch | 92 | 208,7 s | C, G, K, T, Hh, Tom, B | -23,0 | 4,6 | -5,8 | -24,0 | 121 Hz | -27,9 | -29,4 | -36,3 | -57,4 | -73,5 |
| r22-4 (ohne Glocke) | g-Moll | 108 | 213,3 s | C, Motiv, K, T, Hh, Tom, B | -23,0 | 2,6 | -8,7 | -24,0 | 150 Hz | -28,3 | -30,0 | -34,0 | -47,4 | -69,7 |
| r25-1 Tiefe | c-Moll | 60 | 192 s | nur C | -25,9 | 1,6 | -15,2 | -27,3 | 134 Hz | -31,4 | -31,8 | -39,6 | -62,6 | -87,3 |
| r25-2 Wiegen | e-Moll | 60 | 192 s | nur C | -26,0 | 1,5 | -15,7 | -27,5 | 149 Hz | -32,3 | -31,7 | -38,6 | -59,9 | -84,3 |
| r25-3 Weite | D-Dur | 60 | 192 s | nur C | -25,9 | 4,9 | -13,2 | -28,0 | 302 Hz | -38,0 | -33,0 | -33,7 | -47,4 | -70,4 |

Die Hörproben (r18-b bis r25) sind Doppelschleifen (zwei Läufe), daher die längeren Zeiten.

## Was die vorhandenen Prüfer messen und was ihnen fehlt

`tools/audio/pruefen.py` und `musik_pruefen.py` messen Länge, Spitze, Mittel, LUFS, Naht, drei grobe Bänder, mittlere Distanz, Tonart-Anteil außerhalb der Leiter und stärkste Tonklasse. Sie liefern nicht: LRA (Dynamik über die Zeit), feine Bänder (hier neun), Schwerpunkt, Hallzeit und Schlagwerk-Abstände. Für den Vergleich oben habe ich daher `messen26.py` benutzt; die Tonart-Prüfung von `musik_pruefen.py` gilt nur für e-Moll und passt nicht auf c-Moll oder D-Dur. Vorschlag: `messen26.py` (Pfade als Argumente) nach dem Soundtrack in `tools/audio/` ablegen und um LRA und Schwerpunkt in `musik_pruefen.py` ergänzen (Leitung entscheidet; nicht in dieser Runde angefasst).

## Leitlinien für ein stimmiges Klangbild

1. **Heimat e-Moll, andere Tonarten bewusst als Nachbarn.** Alle vier Spielstücke und r18-b stehen in e-Moll. r21-3 (c-phrygisch) und r22-4 (g-Moll) wurden trotzdem angenommen. Übernommen: zwei Lieder in e-Moll (Fläche Wiegen). Abweichung, bewusst: zwei Lieder in c-Moll (Fläche Tiefe) und eines in D-Dur (Fläche Weite, hat gegenüber der natürlichen e-Moll-Leiter nur cis statt c). Die Fläche der Hörprobe r25 wird nicht umgebaut; die Tonart folgt ihr.
2. **Klangquelle bleibt der Chor, nichts Neues darüber.** Spielstücke und Hörproben tragen den Chor-Pad mit Glocke oder Puls; oberhalb 2 kHz liegen die Spielstücke bei -61 bis -90 dBFS je Band. Übernommen: die Fläche ist der Chor von r25 unverändert. Abweichung: keine Glocke und kein Motiv (Urteile r22 bis r24); der Beat bringt als einzige neue Höhen Tick und Hi-Hat, und deren 4-8-kHz-Pegel soll nicht über r22-4 (-69,7 dBFS) liegen.
3. **Lautheit und Dynamik gleich.** Spielstücke -22,3 bis -22,9 LUFS (Mittel -23,5 bis -24), Hörproben -23,0 (Mittel -24,0), LRA 2,6 bis 4,6. Übernommen: -23,0 LUFS wie r19 bis r22, Mittel -24 dBFS. Abweichung: keine; die LRA hängt an der Form (Einsatz und Ausklang), Ziel ist höchstens der Wert von r21-3 (4,6).
4. **Register: Schwerpunkt um 120 bis 170 Hz, Last in 60-250 Hz.** Alle Spielstücke und Beat-Hörproben liegen so; nur die Fläche Weite (302 Hz) fällt heraus. Übernommen: Bass auf Grundtönen der Fläche (65 bis 98 Hz), Kick und Toms in der Tonart. Abweichung: das D-Dur-Lied liegt höher, weil seine Fläche höher liegt; der Bass zieht es nach unten (gemessen im Bericht).
5. **Puls auf dem Herzschlag-Raster.** Menü und Katakomben schlagen mit 60/min, der Boss mit 96. Übernommen: 60 BPM ist die Grundlage, die Lieder laufen mit 60, 90 (3:2) und 120 (2:1), damit die Akkordgrenzen der Fläche exakt auf Taktgrenzen fallen. Abweichung: der Beat ist ein Schlagwerk (Kick, Tick) statt eines reinen Puls-Sinus, und der Hall ist der gleiche (RT60 2,8 s, `musik_klang`), aber die Mischung nach r19 bis r22.
