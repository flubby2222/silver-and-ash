# Ablauf Runde 24 (Issue #907): drei Ambience-Flaechen mit mehr Bewegung und mehr Klangfarben

Urteil des Menschen zu r23: alle drei "Richtung stimmt, Nacharbeit", gewaehlt "Mehr Bewegung" und "Mehr Klangfarben", nicht gewaehlt "Dunkler und duesterer", "Lauter oder voller". Tonart, 60-BPM-Raster, Grundcharakter und Lautheit (-26 LUFS) bleiben. Erzeuger `bauen_r24.py`, Konfiguration `stuecke_r24.py`. Die Flaeche steckt weiter in der wiederverwendbaren Funktion `bauen_r24.flaeche(pool, nr, tmp)` (Stereo-Schleife, Laenge `R.N`; jede Schicht ist eine eigene Spur und laesst sich mit `--stems <ordner>` einzeln schreiben).

## Raster und Akkordtabelle (Takt -> Akkord)

Alle drei: 60 BPM, 4/4, Takt 4,0 s, 24 Takte = 96,0 s je Schleife, vier Akkorde je Schleife, Wechsel auf Taktgrenzen (Ueberlappung 0,3 s plus Ein-/Ausklang des Chors), Schleife schliesst am Taktende. Geliefert doppelt (192 s).

| Stueck | Takte | Akkord | Toene (MIDI) |
|---|---|---|---|
| 1 Tiefe, C-Moll | 1-8 | Cm | 36 43 48 51 |
| | 9-12 | Ab/C | 36 44 48 51 |
| | 13-18 | Cm7 | 36 43 46 51 |
| | 19-24 | Fm/C | 36 41 44 48 |
| 2 Wiegen, E-Moll | 1-6 | Em | 40 47 52 55 |
| | 7-12 | C/E | 40 48 52 55 |
| | 13-18 | Em7 | 40 47 50 55 |
| | 19-24 | Esus4 | 40 47 52 57 |
| 3 Weite, D-Dur | 1-6 | Dadd9 | 50 57 64 66 |
| | 7-12 | Gmaj7 | 55 62 66 71 |
| | 13-18 | Bm7 | 59 62 66 69 |
| | 19-24 | A | 57 64 69 73 |

## Bewegung (alle drei)

- Schwellen: jede der vier Chorstimmen hat eine eigene Huellkurve (2 bis 4 ganze Zyklen je Schleife, eigene Phase, Tiefe 0,7: Faktor 0,3 bis 1), sie schwellen also gegeneinander.
- Wandernde Klangfarbe: die Vokalformung u -> o -> u (Zyklen je Schleife wie r23) bekommt eine zweite, langsamere Welle (2 bis 4 Zyklen je Schleife, Anteil 0,5), die Formanten wandern also unregelmaessig statt gleichfoermig.
- Stereo: L/R-Verstaerkung laeuft gegenlaeufig mit 1 bis 3 Zyklen je Schleife (+-30 %).
- Alle Wellen haben ganze Zyklen je Schleife; Naht: ok (siehe `messwerte.md`).
- LRA r23 -> r24: 0,9 -> 5,7 LU (1), 1,0 -> 5,8 LU (2), 5,2 -> 4,2 LU (3).

## Klangfarben (Schichten als eigene Spuren; Pegel = Effektivwert zum Chor, vor der Kette)

Der Chor bleibt das Bett. Keine Glocke, kein Raumgeraeusch, keine Nachahmung echter Instrumente, keine Vokalformanten in den neuen Schichten.

| Schicht | Aufbau | Stueck 1 | Stueck 2 | Stueck 3 | Frequenzband |
|---|---|---|---|---|---|
| Bordun (tiefes Drone-Pad) | Sinus auf Grundton, 2x, 3x, zwei leicht verstimmte Grundtoene (langsames Schweben), 1 bis 2 Schwellungen je Schleife | -9 dB (1 Schwellung) | -14 dB (2) | fehlt | Schwerpunkt 81 / 106 Hz, 20-250 Hz |
| Saegezahn-Pad (gestrichen wirkend, ohne Formanten) | je Akkordton 2 und 3 drei verstimmte Saegen (-7, 0, +6 Cent), Tiefpass 2. Ordnung mit wanderndem Grenzwert, 2 Schwellungen | -15 dB, Tiefpass 300-800 Hz | -10 dB, 450-1100 Hz | -19 dB, 600-1700 Hz | Schwerpunkt 179 / 267 / 518 Hz |
| Schimmer (hoher, leiser Glanz) | Sinuspaare (0,17 Hz Abstand, Schweben) auf Akkordton 2 und 3, 3 bis 4 Oktaven hoeher, Schwellung Tiefe 0,9 (kommt und geht) | -26 dB (3 Schwellungen) | -21 dB (4) | -22 dB (3) | Schwerpunkt 1,96 / 2,56 / 2,94 kHz |

Gewichtung: Stueck 1 tief und dunkel (Bordun vorn, Schimmer kaum hoerbar), Stueck 2 Saege vorn mit Bordun und Schimmer dazu (mittlerer, gestrichener Charakter), Stueck 3 ohne Bordun (unten frei), Saege und Schimmer leise. Die Schichten kommen und gehen durch die Schwellungen; nie sind alle auf vollem Pegel (Phasen 0,0 / 0,33 / 0,66 usw. gegeneinander versetzt).

Hinweis zum ersten Lauf von Stueck 3: Saege -17 dB und Schimmer -13 dB trugen 1 bis 8 kHz so stark (LRA 9,0 LU, Schwerpunkt 1448 Hz), dass das Stueck heller und lauter-wirkend geworden waere; das widerspricht dem Urteil "Stimmung und Pegel bleiben". Verworfen, Werte auf -19 / -22 dB gesenkt.

## Platz im Frequenzbild (Band-RMS dBFS r23 -> r24, Zahlen in `messwerte.md`)

Unter 120 Hz: Stueck 1 +- 3 dB (Bordun), Stueck 2 -2 dB, Stueck 3 -5 dB (sogar leerer): Platz fuer Kick und Bass bleibt. 120-500 Hz: etwa wie r23 (Stueck 2 bei 250-500 Hz +1 dB). 500 Hz-2 kHz (Mittelstimme): bei Stueck 1 +3 / +15 dB, bei Stueck 2 +4 / +14 dB hoeher als r23, bei Stueck 3 gleich bzw. +4 dB; sie liegen bei Stueck 1 und 2 mit -44 bis -48 dBFS 11 bis 15 dB unter dem lautesten Band, bei Stueck 3 (-39 bis -43 dBFS) nur 4 bis 9 dB darunter. Das ist der Preis der neuen Schichten: eine Mittelstimme hat dort weniger freien Raum als bei r23, vor allem in Stueck 2 (Saege 250-1000 Hz). Ueber 2 kHz sitzt der Schimmer (-43 bis -48 dBFS in 2-4 kHz).

## Lautheit

Alle drei -26,0 / -26,0 / -25,9 LUFS (ffmpeg), wie r23. Nachregelung der Kette r23 -> r24: -3,39 -> -3,12 dB, -3,45 -> -4,02 dB, -4,06 -> -4,90 dB. Spitzen (True Peak) -12,8 / -11,6 / -13,1 dBFS (r23: -15,3 / -15,3 / -14,2), also 1 bis 4 dB hoeher durch die lebendigeren Spitzen der Schwellungen.

## Vorhersage (kein Hoerurteil, nur Annahme)

Ich erwarte, dass **Stueck 3 (Weite)** am ehesten traegt, mit geringer Sicherheit (meine Vorhersagen lagen in r19 bis r23 jedes Mal daneben). Grund: Es veraendert sich gegenueber r23 am wenigsten im Charakter (LRA 5,2 -> 4,2 LU, zwei leise Schichten, kein Bordun, 4 Akkorde), ist also das einfachste und am wenigsten ueberladene der drei; "zu chaotisch" und "keep it simple" sind die Urteile, die mehrfach zurueckkamen. Gegenrisiko: Schimmer und Saege machen es im Schwerpunkt heller (295 -> 622 Hz); der Mensch hat "dunkler" nicht gewaehlt, aber auch nicht "heller". Stueck 1 und 2 haben mit LRA 5,7 / 5,8 LU jetzt viel mehr Bewegung als r23 (etwa das Sechsfache) und koennten als zu bewegt oder zu bunt gelten.

## Besser als zuletzt / als Naechstes

Besser: Schichten und Bewegung sind getrennte Spuren mit eigenem, gemessenem Pegel zum Chor (statt Pegel nach Gefuehl), und ich habe einen eigenen Fehlgriff (Stueck 3, erster Lauf zu hell) an den Messwerten erkannt und vor der Abgabe zurueckgenommen. Als Naechstes: das Urteil "kommt und geht, nicht alles zugleich" an den Stems pruefen (Pegelverlauf je Schicht ueber die Takte, nicht nur Gesamtmittel), und die Mittenbaender (500 Hz-2 kHz) fuer die spaetere Mittelstimme gezielt freihalten.
