# Messwerte Taumeln (#1089)

Erzeugt von `taumeln.py --modus messung`, jeder Tick einzeln. Ghul: Seite s = -1 und +1, Einstieg aus dem Kriechen (15 Ticks: alle 18 Stuetzstellen, 12 und 18 Ticks: jede dritte), dazu der Konter.

Vergleichswerte aus dem Spiel: tiefste Ecke in Ruhe -2.0 cm, beim Kriechen -0.9 cm; Kriechen springt je Tick bis 39 Grad am Gelenk und 18 cm an einer Ecke.

- Gleiten: waagrechter Weg des Auflagepunkts, wenn Hand bzw. Fuss in zwei Ticks nacheinander den Boden beruehrt (tiefste Ecke < 1,2 cm).
- IK-Rest: waagrechter Abstand zwischen gewolltem und erreichtem Auflagepunkt tragender Glieder.
- Sprung Tick 0: der Schlag selbst (beginnt im Trefferbild, gewollt hart); Sprung ab Tick 1: der Rest.
- Beugung falsch: Ticks, in denen Ellbogen oder Knie auf der falschen Seite liegen (Regel 34).
- Ecken im Rumpf/Kopf: Ecken von Haenden, Unterarmen, Fuessen und Unterschenkeln, die in Rumpf oder Kopf stecken (schlimmster Tick; Kriechen im Spiel: 0). Nur Ecken geprueft, keine Flaechenschnitte.

| Ghul | Gleiten mm | IK-Rest mm | tiefste Ecke cm | Sprung gesamt Grad | Sprung ab Tick 1 Grad | Eckenweg cm | Beugung falsch | Ecken im Rumpf/Kopf |
|---|---|---|---|---|---|---|---|---|
| A Treffer 12 Ticks | 0.4 | 0.1 | -1.8 | 53 | 36 | 27 | 0 | 0 |
| A Treffer 15 Ticks | 0.1 | 0.1 | -1.8 | 53 | 34 | 27 | 0 | 0 |
| A Treffer 18 Ticks | 7.6 | 0.1 | -1.8 | 53 | 32 | 27 | 0 | 0 |
| A Konter 15+12 Ticks | 0.1 | 0.1 | -2.1 | 23 | 23 | 29 | 0 | 0 |
| A Konter 15+15 Ticks | 0.1 | 0.1 | -2.1 | 21 | 21 | 29 | 0 | 0 |
| A Konter 15+18 Ticks | 0.1 | 0.1 | -2.1 | 21 | 19 | 29 | 0 | 0 |
| B Treffer 12 Ticks | 0.1 | 0.1 | -1.3 | 63 | 63 | 50 | 0 | 0 |
| B Treffer 15 Ticks | 1.3 | 1.3 | -1.3 | 67 | 67 | 50 | 0 | 0 |
| B Treffer 18 Ticks | 1.0 | 0.9 | -1.3 | 63 | 63 | 50 | 0 | 0 |
| B Konter 15+12 Ticks | 0.4 | 0.1 | -2.0 | 21 | 19 | 30 | 0 | 0 |
| B Konter 15+15 Ticks | 0.0 | 0.1 | -2.0 | 21 | 19 | 27 | 0 | 0 |
| B Konter 15+18 Ticks | 0.0 | 0.1 | -2.0 | 21 | 19 | 26 | 0 | 0 |

Gegenprobe (absichtlich kaputt: Haende schieben ueber den Boden, Rumpf 22 cm tiefer, ein Knie nach hinten durchgeknickt, Schnappen in einem Tick). Die Messung muss hier ausschlagen:

| Ghul | Gleiten mm | IK-Rest mm | tiefste Ecke cm | Sprung gesamt Grad | Sprung ab Tick 1 Grad | Eckenweg cm | Beugung falsch | Ecken im Rumpf/Kopf |
|---|---|---|---|---|---|---|---|---|
| A kaputt 15 Ticks | 233.2 | 119.6 | -13.3 | 121 | 121 | 81 | 15 | 11 |
| B kaputt 15 Ticks | 226.9 | 14.4 | -9.3 | 121 | 121 | 77 | 15 | 0 |

Verlauf je Tick, Treffer 15 Ticks aus Phase 3:

| Tick | A Gleiten | A tief cm | A Sprung | B Gleiten | B tief cm | B Sprung |
|---|---|---|---|---|---|---|
| -1 | 0.0 | -0.9 | 0 | 0.0 | -0.9 | 0 |
| 0 | 0.0 | 0.4 | 43 | 0.0 | 0.4 | 25 |
| 1 | 0.0 | 0.5 | 16 | 0.0 | 0.4 | 12 |
| 2 | 0.0 | -0.5 | 17 | 0.0 | -0.4 | 22 |
| 3 | 0.1 | -1.0 | 8 | 0.0 | -1.0 | 11 |
| 4 | 0.0 | -1.3 | 8 | 0.0 | -1.2 | 12 |
| 5 | 0.0 | -1.3 | 1 | 0.0 | -1.2 | 1 |
| 6 | 0.0 | -1.3 | 1 | 0.0 | -1.2 | 1 |
| 7 | 0.0 | -1.3 | 1 | 0.0 | -1.2 | 1 |
| 8 | 0.0 | -1.3 | 0 | 0.0 | -1.2 | 0 |
| 9 | 0.0 | -0.8 | 8 | 0.0 | -0.8 | 18 |
| 10 | 0.0 | -0.3 | 8 | 0.0 | -0.3 | 7 |
| 11 | 0.0 | 0.3 | 10 | 0.0 | 0.4 | 9 |
| 12 | 0.0 | 0.4 | 10 | 0.0 | 0.4 | 10 |
| 13 | 0.0 | 0.4 | 8 | 0.0 | 0.4 | 9 |
| 14 | 0.0 | 0.4 | 9 | 0.0 | 0.4 | 8 |
| 15 | 0.0 | -0.9 | 34 | 0.0 | -0.9 | 26 |

## Armbrust-Skelett (nur ganze Figur und Armbrust, das Modell hat keine Gelenke)

Gleiten: Weg der Punkte, auf denen die Figur kippt (beim Konter erst nach der Landung).

| Skelett | Gleiten mm | tiefste Ecke cm | Eckenweg cm |
|---|---|---|---|
| A Treffer 12 | 0.0 | 2.5 | 30 |
| A Treffer 18 | 0.0 | 2.5 | 30 |
| A Konter 15 | 0.0 | 2.5 | 19 |
| A kaputt 15 | 120.0 | -5.5 | 61 |
| B Treffer 12 | 0.0 | 2.5 | 37 |
| B Treffer 18 | 0.0 | 2.5 | 37 |
| B Konter 15 | 0.0 | 2.5 | 25 |
| B kaputt 15 | 120.0 | -4.3 | 99 |
