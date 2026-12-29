# Axthieb Runde 6 (#1103): nach vorn statt nach innen

Urteil zu Runde 5: „Axthieb ist besser, soll aber eher nach vorne gerichtet sein als nach innen.“ Ablauf, Dauer (33,6 Ticks), Treffer (Tick 8,4), Ruhehaltung, Modelle und gerader Ärmel sind wie in Runde 5. Geändert ist die Richtung, dazu kommt der Schlag ins Leere.

- Film: `vergleich.mp4`. Zuerst Runde 6 allein, dann links Runde 5, rechts Runde 6 (Echtzeit, dann 4x langsamer). Unter jedem Spielbild stehen eine Seitenansicht (vorn ist rechts) und eine Draufsicht (vorn ist oben). Gelb ist der Weg des Axtkopfs, die graue Linie ist die Blickrichtung.
- Seitenansicht und Draufsicht entstehen aus den Matrizen, die das Spiel gezeichnet hat (`skripte/ansicht.py`).
- Bilder: `blatt.jpg`. Haltungswerte: `skripte/haltungen.json`, erzeugt von `skripte/mach.py`.

## Gemessen: Ausholen (Tick 4,2) bis Treffer (Tick 8,4)

`skripte/richtung.py`, Kameraraum, ohne das Schrumpfen zum Auge. Erste Zahl schnell, in Klammern aufgeladen.

| | Runde 5 | Runde 6 |
|---|---|---|
| Axtkopf nach vorn | 21,5 cm (28,4) | 24,1 cm (29,5) |
| Axtkopf nach innen | 17,3 cm (21,0) | 5,0 cm (5,6) |
| Winkel des Kopfwegs zur Blickrichtung | 39 Grad (37) | 12 Grad (11) |
| Faust nach vorn / nach innen | 4,8 / 7,0 cm (7,0 / 9,1) | 8,7 / 3,6 cm (9,3 / 3,9) |
| Axtkopf nach unten | 21,8 cm (22,7) | 20,0 cm (18,9) |
| Schlagebene zur Blickrichtung gedreht | 25 Grad (25) | 4 Grad (4) |
| Schlagebene aus der Senkrechten gekippt | 9 Grad (7) | 3 Grad (3) |
| Schneide im Treffer, Richtung im Grundriss | 84 Grad nach rechts (88) | 24 Grad nach rechts (25) |
| Schneide im Treffer nach unten | 33 Grad (35) | 37 Grad (41) |
| Axtkopf im Bild beim Treffer (854 x 480) | 416, 293 | 384, 285 |

## Warum eine Fassung reicht

Die Axt sitzt links. Mein erster gerader Hieb endete links neben dem Ghul und streifte nur seine Flanke. Mehr Zug nach innen hätte den Treffer gerettet, aber den Weg wieder schräg gemacht (25 Grad). Stattdessen holt die Faust jetzt 2 bis 3 cm weiter rechts aus. Der Weg bleibt gerade, und die Schneide endet im Körper des Gegners am Fadenkreuz. Die zweite Fassung mit Einwärtszug habe ich darum verworfen.

24 Grad der Schneide nach rechts sind Absicht: Bei 0 Grad sieht man das Blatt genau von hinten, und die Axt liest sich als Stock.

## Phasen (Ticks, 60 je Sekunde)

| Phase | Ticks | Verlauf | Stiel nach vorn gekippt, schnell (aufgeladen) |
|---|---|---|---|
| Ausholen | 0–4,2 | abgebremst | -8 (-19) Grad |
| Hieb | 4,2–8,4 | beschleunigt | 40 (44) |
| Treffer-Halt | 7 Bilder bei 8,4, macht das Spiel | steht | 40 (44) |
| Biss | bis 9,8 | abgebremst | 51 (55) |
| Federn | bis 10,9 und bis 12,0 | weich, Kopf steht | 45 / 47 (+4) |
| Hebeln | bis 15,6 | langsam an, Kopf steht | 53 (55) |
| Ruck | bis 17,3 | sofort schnell, abgebremst | 20 |
| Gewicht fangen | bis 19,6 | weich | 31 |
| Zurück | bis 27, setzt sich bis 33,6 | weich | 10, dann Ruhe |

**Ohne Treffer** ab Tick 8,4: Die Axt läuft bis Tick 11,4 weiter nach unten durch (Stiel 64, aufgeladen 68 Grad), der Arm fängt sie bis Tick 18 und geht dann denselben Weg zurück. Kein Halt, kein Ruck. Der Durchlauf beginnt schon bei 8,4 statt bei 9,8, sonst bliebe die Axt kurz in der Luft stehen.

Ob etwas getroffen wurde, liest die Probe aus `HitStop.IsHolding`: Der Halt beginnt genau beim Auftreffen.

## Geprüft

- `skripte/pruefe.py`, Vierteltick-Schritte, fünf Ladestufen, Treffer und Schlag ins Leere: 0 Durchstiche durch Pistole und Pistolenarm, kein offenes Ärmelende, Reichweite höchstens 0,268 m (Grenze 0,30), Blick in die Stulpe höchstens 20 Bildpunkte (Grenze 100). Die Gegenprobe meldet Durchstiche ab 16 bis 18 cm Verschiebung zur Pistole.
- Im Spiel gedreht und in den Phasen angesehen: schnell, aufgeladen und tödlich, ins Leere, im Laufen, im Sprung, Blick nach oben und unten, dicht vor der Wand, Waffenwechsel im Schlag, starker Ghul, Gorm.
- Ruhehaltung (`waffenhaltung_pruefen.py`): dieselben Werte wie in Runde 5. Regeln 1, 3 und 4 bestanden (62,9 px, 0 px, 61,5 px). Regel 2 (Oberkante y = 115, Grenze 80) und Regel 5 (+6,4 Grad, Grenze -15 bis 0) verletzt; so ist die Haltung abgenommen.
- Debug-Build ohne Warnung. Die Testreihe habe ich nicht laufen lassen.

## Schwächen

- **Der Treffer sitzt links von der Mitte:** Die Schneide liegt im Körper des Gegners, der Axtkopf aber 43 Bildpunkte links vom Fadenkreuz (bei 854 Breite). Bei schmalen Gegnern sieht man das.
- **Das Blatt zeigt sich im Treffer schmaler** als in Runde 5, weil es nach vorn schaut. Das gehört zur Richtung.
- **Die Axt steckt kurz vor dem Gegner statt in ihm,** weil der Ghul in den Bildern nach dem Halt zurückweicht. Am deutlichsten beim starken Ghul und beim Blick nach unten. In Runde 5 war das genauso.
- **Im Laufen und bei einem Ghul direkt vor den Füßen** ist er beim Auftreffen schon unter der Axt. Wie in Runde 5.
- **Hebeln schwächer:** 6 Grad statt 12. Dafür ist die zackige Falte am linken Rand weg.
- **Wand:** Der Schlag gegen eine Wand gilt als Schlag ins Leere, die Axt läuft ohne Abprall durch. Zerbrechliche Gegenstände habe ich nicht gedreht.
- Aufgeladen sind Haken und Stielende oben noch leicht angeschnitten.
- Unverändert aus Runde 5: Lebensbalken und Trefferton kommen 8,4 Ticks zu früh; Krypta-Wächter und Fledermaus leuchten noch bei Schwungbeginn; die Probe verzögert auch Pistolentreffer.

## Einbau, zusätzlich zu `../runde5/notizen.md`

- Die Tabelle aus `skripte/haltungen.json` statt der von Runde 5. Schulterziel jetzt -0,42 / -0,60 / -0,25; Handgelenk (25 / 44 Grad) und Stulpenende (20 / 34 Grad) bleiben.
- Zwei Abläufe je Schlag: `schnell`/`geladen` mit Treffer, `leer_schnell`/`leer_geladen` ohne. Bis Tick 8,4 sind sie gleich. Beim ersten Bild nach dem Auftreffen entscheidet `HitStop`, ob getroffen wurde; ein neuer Schwung setzt das zurück. In der Probe ist das `AxeSwingProbe.Landed`, ein veränderlicher statischer Wert. Beim Einbau gehört er in den Zustand der Waffenansicht.
- `IsHolding` gilt auch für andere gehaltene Ziele. Sauberer ist eine eigene Auskunft von `HitStop` für den laufenden Schwung.
- Tests dazu: Beide Abläufe sind bis Tick 8,4 gleich; ohne Treffer steht der Kopf nie still; der Kopfweg vom Ausholen bis zum Treffer weicht höchstens 15 Grad von der Blickrichtung ab.
