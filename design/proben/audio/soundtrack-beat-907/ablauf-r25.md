# Ablauf Runde 25 (Issue #907): r23 mit mehr Akkordstufen

Urteil zu r24: alle drei abgelehnt, "Lass die zusaetzlichen Instrumente weg. Sind alle viel zu hoch in der Note. Mach r23, aber mit etwas mehr Abwechslung in den Stufen." Lesart der Leitung: Bordun, Saege und Schimmer entfallen; "Stufen" = Akkordstufen.

## Was gleich bleibt (exakt r23)

Nur die Chorflaeche von r18-b (Ensemble `B6._chor_note`, Vokalformung u -> o -> u mit den Formantgewichten und Zyklenzahlen von r23), gleiche Kette (Hochpass, Senken, Seite schmal, Hall, PS1, Lautheit -26 LUFS), 60 BPM, 24 Takte = 96,0 s. Keine Zusatzschicht, keine Schwellung je Stimme, keine Formantwelle, kein Stereo-Pendeln aus r24. `bauen_r25.py` ist `bauen_r23.py` mit Dateinamen r25 (sed), sonst Zeile fuer Zeile gleich. Einzige Aenderung: `stuecke_r25.py` (Akkordplan).

## Akkordtabelle (Takt -> Akkord, Stufe, Toene als MIDI)

Fuenf Akkorde je Schleife, Wechsel auf Taktgrenzen, weich ueberlappt wie r23 (Notenlaenge = Abschnitt + 0,3 s, Chor-Einsatz 1,6 s, Ausklang 1,8 s), ungleich lange Abschnitte.

| Stueck | Takte | Akkord | Stufe | Toene |
|---|---|---|---|---|
| 1 Tiefe, C-Moll | 1-7 | Cm | i | 36 43 48 51 |
| | 8-11 | Ab/C | VI | 36 44 48 51 |
| | 12-15 | Fm/C | iv | 36 41 44 48 |
| | 16-19 | Eb | III | 39 43 46 51 |
| | 20-24 | Bb | VII | 34 41 46 50 |
| 2 Wiegen, E-Moll | 1-6 | Em | i | 40 47 52 55 |
| | 7-10 | C/E | VI | 40 48 52 55 |
| | 11-14 | Am/E | iv | 40 45 48 52 |
| | 15-18 | G | III | 43 47 50 55 |
| | 19-24 | D | VII | 38 45 50 54 |
| 3 Weite, D-Dur | 1-5 | Dadd9 | I | 50 57 64 66 |
| | 6-10 | Bm7 | vi | 59 62 66 69 |
| | 11-15 | Gmaj7 | IV | 55 62 66 71 |
| | 16-19 | Em7 | ii | 52 59 62 67 |
| | 20-24 | A | V | 57 64 69 73 |

Schleife schliesst harmonisch: Stueck 1 und 2 enden auf VII (Bb bzw. D) und fuehren zu i (Cm bzw. Em); Stueck 3 endet auf V (A) und fuehrt zu I (Dadd9). Gemeinsame Toene an den Wechseln (Stimmfuehrung): z. B. Stueck 1 Cm -> Ab/C haelt C, Eb und C-Pedal; Stueck 3 Gmaj7 -> Em7 haelt B und G.

## Hoechster Ton je Stueck (Lage wie r23, nichts darueber)

| Stueck | r23 | r25 |
|---|---|---|
| 1 | 51 (Eb3) | 51 (Eb3, in Cm, Ab/C, Eb) |
| 2 | 55 (G3) | 55 (G3, in Em, C/E, G) |
| 3 | 73 (C#5) | 73 (C#5, nur im A-Akkord wie in r23) |

Tiefster Ton: Stueck 1 34 (Bb1, r23: 36), Stueck 2 38 (D2, r23: 40), Stueck 3 50 (unveraendert). Die ein bis zwei Halbtoene tiefer liegen nur in der VII.-Stufe, wo der Bass auf den Akkordgrundton geht; oben aendert sich nichts.

## Pedal

Stueck 1 und 2: Der Pedalton (C bzw. E) bleibt, solange er Akkordton ist (i, VI, iv: Grundton, Terz, Quinte), und geht bei III und VII auf den Akkordgrundton (Eb/Bb bzw. G/D); sonst wuerde das Pedal nur dieselbe Umfaerbung (Cm7) erzeugen oder als Fremdton reiben. Stueck 3 hat wie r23 kein Pedal, der tiefste Ton folgt dem Akkord.

## Messwerte r23 -> r25 (Zahlen in `messwerte.md`)

Lautheit -25,9 / -26,0 / -25,9 LUFS, True Peak -15,2 / -15,7 / -13,2 dBFS (r23: -15,3 / -15,3 / -14,2), LRA 0,9 -> 1,6, 1,0 -> 1,5, 5,2 -> 4,9 LU, Schwerpunkt grob 142 -> 134, 146 -> 149, 295 -> 302 Hz. Alle Baender weichen unter 1 dB ab (ausser 4-8 kHz in Stueck 1, -1,8 dB bei -87 dBFS); Baender ueber 1 kHz und Schwerpunkt bleiben bei r23. Naht ok. Platz fuer Kick, Bass und Mittelstimme: wie r23.

## Vorhersage (kein Hoerurteil, geringe Sicherheit; meine Vorhersagen lagen bisher daneben)

Ich erwarte, dass **Stueck 2 (Wiegen)** am ehesten traegt. Grund: Es ist das Stueck, dessen r23-Fassung dem Urteil "Richtung stimmt" am naechsten lag und dessen Lage (Tonumfang bis G3) sich am wenigsten aendert; die Abwechslung bleibt dort ueber Akkorde der selben Tonart mit gemeinsamem E im Bass (i, VI, iv) beim sanftesten Wechsel. Gegenrisiko: die r23-Urteile galten allen drei, und Stueck 3 hat schon in r23 die meisten Akkorde, so dass sich dort am wenigsten aendert; bei Stueck 1 koennte die Bewegung der tiefsten Note (Eb, Bb) als Pedalbruch stoeren.

## Besser als zuletzt / als Naechstes

Besser: Ich habe nur die eine verlangte Groesse geaendert (der Plan) und alles andere unveraendert gelassen; die Gleichheit zu r23 belegen die Baender (unter 1 dB) statt Behauptung. Hoechster Ton je Stueck ist als Regel gemessen, nicht geschaetzt. Als Naechstes: bei Nacharbeit vom angenommenen Kern moeglichst wenig entfernen und zuerst an den Wortlaut ("Instrumente", "zu hoch") denken, nicht an die Auslegung "mehr Klangfarben".
