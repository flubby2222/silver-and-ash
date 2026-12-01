# Hörprobe Runde 17 (Issue #907): Tick deutlich lauter

Urteil des Menschen zu Runde 16: „mach mal +6db und +8 verglichen mit +0“. Lesart der Leitung: +0 ist `runde15/hub-r15-c-2x.ogg`. Beim Mischfehler der Runde 15 blieb c; b, d und ohne werden nicht neu gebaut.

## Stücke (Abspielreihenfolge zum Vergleich)

1. `runde15/hub-r15-c-2x.ogg`: Vergleichsstück (+0 dB)
2. `hub-r17-a-2x.ogg`: Snare- und Geisterschlag-Ersatz (Tick) +6 dB gegenüber r15-c
3. `hub-r17-b-2x.ogg`: Tick +8 dB gegenüber r15-c

Nur der Pegel des Ticks ändert sich (Abgleich-Trimm 0 dB bzw. +2 dB statt -6 dB gegen den Effektivwert der alten Stimme). Klang, Länge, Abstand Snare zu Geisterschlag (6 dB), Noten und die Mischkette der Runde 14 sind unverändert; die Lautheit ist auf r15-c (-23,10 LUFS) gestellt. `bauen_r17.py` setzt MIX0 nur einmal und druckt je Stück die benutzten Mischpegel.

## Was wirklich ankommt (Messung, kein Hörurteil)

Tick-Pegel zur Chorfläche (Fensterpegel Takt 14 bis 16 vor der Kette): r15-c -17,5 dB, a -11,5 dB (genau der Pegel der alten Snare r9-b), b -9,5 dB (über der alten Snare, über den Toms mit -11,7 dB, unter Kick -1,4 dB).

Der Schlagwerk-Kompressor (Schwelle 10 dB unter Spitze, Ratio 2) greift an den Tick-Fenstern (137 Ereignisse, 60 ms) mit 0,01 dB (c0), 0,22 dB (a) und 0,53 dB (b). Gemessene Änderung am Tick gegenüber c0 durch Trimm und Bus zusammen: a +5,7 dB, b +7,4 dB statt +6 und +8. Die Nachregelung der Lautheit kostet danach 0,04 bzw. 0,06 dB, für Tick und Bett gleich. Es kommt also etwa 0,3 dB (a) und 0,6 dB (b) weniger an als bestellt; ein Limiter greift nicht (Spitzen -6,46 und -6,66 dBFS).

## Regel 19 (2): Schlagwerk nicht vor dem Bett

Berührt, aber nicht verletzt im Sinn des Pegels: Der Tick bleibt unter der Chorfläche (a 11,5 dB, b 9,5 dB darunter), b liegt aber 2 dB über den Toms und 2 dB über dem Pegel, den die Snare in Runde 9 hatte. Der Bett-Duck wird häufiger: höchstens 3,8 / 3,8 / 3,6 dB (c0 / a / b), 95-%-Wert 0,3 / 1,0 / 1,0 dB, im Mittel 1,2 / 1,5 / 1,6 dB, Anteil der Zeit 4 / 7 / 7 %. Nichts davon habe ich begrenzt.

## Messwerte

Siehe `messwerte.md`. Lautheit je -23,09 LUFS (r15-c -23,10), Spitzen -6,46 (a) und -6,66 dBFS (b), Naht ohne Befund.

## Vorhersage (kein Hörurteil)

Ich erwarte, dass der Mensch `hub-r17-a-2x.ogg` nimmt (+6 dB): Er hat bei Runde 15 „ein ticken lauter“ gesagt und danach ausdrücklich größere Schritte verlangt; a erreicht den Pegel der alten Snare, bleibt aber unter den Toms und dem Bett. b liegt über der alten Snare, die er als nicht passend abgelehnt hat.
