# Ablauf Runde 18 (Issue #907): Chor-Motiv mehr nach Chor

Urteil des Menschen zu Runde 17: "6db ist es. Eine moeglichkeit den Motiv Chor mehr wie einen Chor klingen zu lassen? Klingt eher wie eine Orgel oder so." Der Tick bleibt bei +6 dB (r17-a). Die Leitung liest "Motiv Chor" als die Melodiestimme (nicht die Chorflaeche); das ist nicht bestaetigt.

Unveraendert gegenueber r17-a: Noten, Tonhoehe, Tempo, Aufbau, Schleife, Chorflaeche, alle anderen Stimmen, Tick, Abmischung Runde 14, Lautheit (-23,10 LUFS). Aenderung nur in `bauen_r18.py`: der Klang der Motivstimme. Jede neue Motivspur ist auf den Fensterpegel (Takte 14 bis 16, vor der Kette) der alten Spur gestellt (Faktoren: a -18,63 dB, b +4,00 dB, c -21,78 dB, nur Pegelanpassung der Spur). Die Stuecke laufen sonst durch dieselbe Kette (Hochpass 150 Hz, Kompressor, Hall, Mix).

## Warum das alte Motiv nach Orgel klingen kann (gemessen, laengste Note: 329,6 Hz, 2,75 s)

| Merkmal | alt (r17-a) | Messwert |
|---|---|---|
| Obertoene | fast reiner Ton: 2. Oberton -14 dB, 3. -21, 4. -42, ab 5. unter -49 dB | Schwerpunkt 348 Hz; 0 bis 0,5 kHz tragen praktisch alles (Bandanteil -0,2 dB), 1 bis 2 kHz -39,9 dB, ueber 4 kHz -75 dB |
| Formanten | feste Bandpaesse 310 -> 450, 870 -> 800, 2250 -> 2830 Hz, unabhaengig von der Tonhoehe (494 bis 784 Hz); der erste liegt unter dem Grundton | die Filter schneiden den Oberton-Reichtum der Quelle fast ganz weg, es bleibt ein fluetenartiger Ton ohne Vokalfarbe |
| Stimmen | drei, bei -7/0/+7 Cent | nur 14 Cent Spreizung, wenige Schwebungen |
| Vibrato | bei allen Stimmen ein regelmaessiger Sinus 4,4 bis 5,0 Hz, +-6,9 Cent | gleichmaessig wie ein Tremulant |
| Einsatz | alle Stimmen gleichzeitig, Kosinus-Hoehe, kein Hauch | 10 bis 90 %: 68 ms |

Vermutung (kein Hoerurteil): fast reiner Ton, gleichmaessiges Vibrato, wenige eng gestimmte Stimmen und gleichzeitiger Einsatz ohne Atemgeraeusch entsprechen eher einer Pfeife als einem Chor.

## Drei Fassungen (jeweils nur das Motiv)

- **a Formanten:** Eine obertonreiche Glottis-Quelle (Ableitung des Stroms, scharfer Schluss) durch einen Vokal "ah" (F1 800 Hz, bei hohen Toenen 1,05 x Grundton, F2 1150, F3 2900 Hz) mit tiefem Anteil; sonst wie alt (3 Stimmen, gleiches Vibrato, gleichzeitiger Einsatz).
- **b Ensemble:** Acht Stimmen mit Streuung der Stimmung (Normalverteilung, 9 Cent, begrenzt auf +-16), je ein unregelmaessiges Vibrato (Rate 4,6 bis 6,0 Hz und Tiefe 5 bis 11 Cent driften, Zittern, Einsatz des Vibratos nach 0,15 s) und eigener Einsatz (bis 25 ms Streuung); Quelle und Filter wie alt, also gleiche Klangfarbe.
- **c Alles zusammen plus Hauch:** Sechs Stimmen (8 Cent), Glottis-Quelle, "ah"-Formanten je Stimme 5 % verschoben, unregelmaessiges Vibrato, Einsatz bis 20 ms gestreut, Hauch (Rauschen durch dieselben Formanten, -17 dB zum Ton) und kurzer Einsatz-Hauch (-10 dB, 35 ms Abklingzeit).

Alle Stimmen sind per Skript synthetisiert (Rauschen, Oszillatoren, Hüllkurven, Filter), nichts Fremdes.

## Messwerte der Motivspur (trocken, laengste Note)

Siehe `messwerte.md`. Kurz: Schwerpunkt alt 348 Hz, a 778 Hz, b 346 Hz, c 819 Hz; Oberton-Pegel 2. bis 4. Oberton: alt -14/-21/-42 dB, a -1/-3/-2 dB, b -15/-20/-39 dB, c 0/-3/-1 dB. b aendert die Klangfarbe also nicht, nur Stimmenzahl, Vibrato und Einsatz.

## Regeln

- Regel 22 (1) (Tonwechsel: 66 ms Anstieg, 201 ms Abfall): Alle Stimmen laufen durch dieselbe Hüllkurve (0,11 s / 0,34 s) wie alt; durch Einsatzstreuung, Schwebungen und Formantklingeln weicht die gemessene Huellkurve ab. Einzelnoten (10-ms-Glättung, 10 bis 90 %): a 40 bis 110 ms / 235 bis 375 ms, b 55 bis 85 ms / 195 bis 285 ms, c 90 bis 135 ms / 500 bis 530 ms (Anstieg/Abfall, MIDI 64 und 76). Die Messung ist wegen der Schwebungen unsicher; c ueberschreitet beim Abfall den Richtwert deutlich, a beim Abfall bei hohen Toenen. Nicht begrenzt.
- Regel 18 (2) und 24 (1) (Motivpegel hinter dem Bett): Abstand Chor-Motiv zur Chorflaeche (Fensterpegel vor der Kette): alt -5,6 dB, a -5,2, b -6,3, c -6,0. Weil das Spektrum von a und c nach oben wandert (mehr Energie ab 1 kHz), kann das Motiv bei gleichem Fensterpegel hoerbar praesenter sein; gemessen ist nur der Pegel. Nicht begrenzt.
- Bett-Duck: unveraendert (hoechstens 3,8 dB, 95-%-Wert 1,0 dB, im Mittel 1,5 dB, 7 % der Zeit).

## Vorhersage (kein Hoerurteil)

Die Fassung, die nach den bisherigen Urteilen am ehesten traegt, ist **c**. Grund: Der Mensch hat "Orgel" gesagt; die gemessene Ursache ist ein fast reiner Ton mit gleichmaessigem Vibrato. Nur c aendert Klangfarbe (Obertoene, Vokal), Stimmenzahl, Vibrato-Unregelmaessigkeit, Einsatz und Hauch zugleich. b aendert die Klangfarbe gar nicht (Schwerpunkt unveraendert) und a laesst das gleichmaessige Vibrato. Frueher hat der Mensch bei mehreren Aenderungen oft die kleinere, dezentere Fassung gewaehlt; c ist die auffaelligste, deshalb ist die Vorhersage nicht sicher.

## Dateien

Stuecke `hub-r18-a-2x.ogg`, `hub-r18-b-2x.ogg`, `hub-r18-c-2x.ogg` (192 s, je -23,10 LUFS, Spitze a -6,84 / b -6,51 / c -6,96 dBFS, Naht ok); Einzelproben in `einzelproben-r18/` (`motiv-allein-r18-alt|a|b|c.ogg`, Takte 3 bis 11, gleicher Gewinn, Spitze -3 dBFS); Runde 17 liegt unter `runde17/` (r17-a bleibt als Vergleich).
