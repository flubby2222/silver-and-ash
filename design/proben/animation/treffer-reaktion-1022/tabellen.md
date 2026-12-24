# Haltungs- und Tick-Tabellen zur Probe #1022

60 Ticks je Sekunde. Tick 0 ist der Treffer (bei Nahkampf beginnt die Uhr erst, wenn der Hieb das Ziel erreicht; bis dahin steht die Pose und der Hit-Stop friert sie ein). Keine Überblendung beim Einsetzen.

## Zwei Kanäle

- **Körper:** Hüllkurve e (1 im Treffertick). Ein Folgetreffer startet sie erst neu, wenn sie mindestens 6 Ticks läuft, dann mit 0,75 der Stärke.
- **Ruck:** Nur bei Folgetreffern, k = (1 - t/7)² über 7 Ticks, mit jedem Treffer die Seite wechselnd. Deshalb steht bei schnellen Treffern nichts still.

## Hüllkurve e je Tick

| Tick | 0 | 1 | 2 | 3 | 4 | 6 | 8 | 9 | 10 | 12 | 13 | 14 | 15 | 16 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| A | 1 | 1 | 1 | 1 | 0,98 | 0,82 | 0,57 | 0,43 | 0,30 | -0,01 | -0,10 | -0,10 | -0,06 | 0 |
| B (Rumpf) | 1 | 1 | 1 | 0,73 | 0,51 | 0,18 | 0,02 | 0 | -0,22 | 0 | 0 | 0 | 0 | 0 |
| B (Kopf, 3 Ticks später) | 1 | 1 | 1 | 1 | 1 | 0,73 | 0,33 | 0,18 | 0,08 | 0 | -0,16 | -0,22 | -0,16 | 0 |

A: 4 Ticks halten, weich zurück, kleiner Nachschwung (16 Ticks = 0,27 s). B: 3 Ticks halten, scharf zurück, Rückschlag (15 Ticks = 0,25 s).

## Ghul: Ausschlag bei e = 1

p ist die Stoßrichtung vom Angreifer weg, im Raum der Figur: p.x seitlich, p.z vorn (-1 = Treffer von vorn). Grad, „Heben“ wie `Rig.Lift` (+ = vorn hoch). Alles kommt auf die Haltung, die der Ghul sowieso hat.

| Teil | A „Wegducken“ | B „Kopf fliegt zurück“ |
|---|---|---|
| Rumpf Heben | -13 - 7·max(0, p.z) | von vorn +9, von hinten -11 |
| Rumpf Rollen / Gieren | -12·p.x / 5·p.x | -10·p.x / 6·p.x |
| Hüfte | -5 cm (seitlich halb) | +0,5 cm |
| Kopf Heben (Ruck) | -20 (-14) | +32 (+16) |
| Kopf Gieren / Rollen (Ruck) | 16·p.x (14) / -18·p.x (8) | 22·p.x (16) / -10·p.x (10) |
| Kiefer (Ruck) | +12 (zu) | -28 (-14) (auf) |
| Ganze Figur weg | 9 cm (seitlich 6) | 6 cm |

Arme und Beine werden nicht gesetzt, sondern gerechnet: Ellbogen und Knie beugen, bis Kralle und Zeh dort liegen, wo sie ohne Treffer lägen, das Glied schwenkt auf kürzestem Weg dorthin (`GhoulRecoilPose.Reach`, geschlossen gelöst, kein Umklappen). Das Kriechen läuft darunter weiter.

## Fledermaus: Ausschlag bei e = 1

Winkelsatz `BatAngles` in Grad (Rumpf, Kopf, Kiefer, Innenflügel hoch, Außenflügel hoch, Innenflügel zurück, Außenflügel zurück), gemischt mit dem laufenden Flügelschlag.

| | A „Schirm klappt um“ | B „halbe Rolle“ |
|---|---|---|
| Flügel | beide nach (35, 25, -35, 55, -60, 15, 10): Nase hoch, Innenflügel hoch, Spitzen umgeschlagen | Seite der Rolle gefaltet (10, -10, -25, -45, -55, 35, 30), andere weit (10, -10, -25, 50, 15, -5, 0) |
| Ruck | InnerUp +20, Kopf +15 | InnerUp +14 |
| Rollen | -25·p.x + 18·Seite·Ruck | -45·Weg - 14·Weg·Ruck (Weg: Vorzeichen p.x, sonst abwechselnd) |
| Versatz | 7 cm weg, 4 cm (+3 Ruck) tiefer | 6 cm weg, 8 cm (+2 Ruck) tiefer |

## Drehung zum Angreifer (nur Darstellung)

Ab 30 Grad Unterschied: 3 Ticks in alter Richtung stehen (der Treffer zuerst), dann in 6 + Winkel/180·6 Ticks herum (90 Grad: 9, 180 Grad: 12), mit kleinem Sprung (Körper +10 cm, Krallen +8 cm), dann in 8 Ticks zurück auf die Blickrichtung aus `Core`.

## Wann es keine Reaktion gibt

Tot; Ghul nicht in „lauert“ oder „jagt“ (Ausholen, Erholung: die Ansage bleibt unberührt); Fledermaus beim Kreischen, Spucken, Sturzflug. Beginnt das Ausholen mitten in der Reaktion, bricht sie sofort ab. Heiliges Feuer (CleansingFlame) löst nichts aus.
