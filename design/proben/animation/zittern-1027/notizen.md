# Probe #1027: Große Gegner zittern beim Treffer

Stand: 2026-12-24, Branch `chore/zittern-probe-1027`. Probestück, kein Einbau. Der Probe-Code steht in einem eigenen Commit mit
„NICHT FÜR MAIN“ im Titel.

Dateien in `ergebnis/`:
- `vergleich.mp4`: je Fall drei Spalten (heute, A, B), zuerst Echtzeit (zweimal), dann Zeitlupe 1/4.
- `blatt.png`: ab dem Treffer alle 2 Ticks, je eine Zeile heute, A, B.

Nachstellen: Spiel bauen (Debug), dann `sh design/proben/animation/zittern-1027/film.sh tmp/zittern` (setzt je Lauf
`SILVERANDASH_TREMBLE`), danach `vergleich.sh tmp/zittern <Ziel>` und `blatt.sh tmp/zittern <Ziel>`.

Der Probe-Commit macht den Test `MotionSceneTests.Every_clip_the_issue_asks_for_is_there` rot, weil er die Probe-Szenen
anhängt. Der Test ist bewusst nicht angepasst.

## Die zwei Varianten

**A „Beben“:** die ganze Figur springt seitlich hin und her, alle 2 Ticks eine neue Lage, abklingend; in den ersten
4,5 Ticks zusätzlich ein kleiner Ruck nach hinten. Die Haltung selbst ändert sich nicht.

**B „Nachschwingen“:** Füße stehen. Rumpf, dann Kopf, Arme, Unterarme schwingen versetzt nach (Periode 8 Ticks,
7,5 Hz), alles klingt gemeinsam aus.

## Zeiten und Werte

| | A leicht | A schwer | B leicht | B schwer |
|---|---|---|---|---|
| Dauer (Ticks) | 14 | 22 | 18 | 28 |
| Ausschlag Ghul | 7 cm | 13 cm | 70 % von schwer | siehe unten |
| Ausschlag Gorm | 9 cm | 17 cm | 70 % von schwer | siehe unten |

A, Anteil des Ausschlags je 2-Tick-Schritt:
leicht `1 -1 .85 -.65 .45 -.3 .15`, schwer `1 -1 1 -.85 .75 -.65 .5 -.4 .3 -.2 .1`. Ruck nach hinten: 0,6 (bis Tick 2,5),
0,3 (bis Tick 4,5).

B schwer, Winkel in Grad (Start in Ticks nach dem Treffer), Ausschlag `cos(t*pi/4) * (1 - Alter/Dauer)^1,3`:

| Teil | Ghul | Gorm |
|---|---|---|
| Rumpf | Roll 13, Nicken 9 (0) | Roll 8, Nicken 6 (0), Drehen 5 (1) |
| Kopf | Nicken 18, Roll -24 (2) | Nicken 14, Roll -17 (2) |
| Kiefer | auf 26 (1) | auf 26 (1) |
| Oberarme | Roll gegen den Rumpf, +/-10 (3), Nicken -8 (0) | Roll +/-12 (3) |
| Unterarme | Nicken 10 (4/5), dazu 18 * Betrag, damit die Klauen nicht in den Boden graben | Nicken 14 Keule, 17 Kette (4) |
| Keule | - | 10 (5) |

- Während des Ausholens: B-Rumpf und Kopf 60 %, Arme 35 %.
- Keule steckt (`Stuck`): B-Rumpf 15 %, Keulenarm 0; Kopf und Kettenarm schwingen weiter.
- A ist in allen Zuständen gleich.

## Wann gezittert wird

- Jeder Waffentreffer (`TargetHitBy`, ohne die Pulse der Reinigenden Flamme), Nahkampf erst, wenn die Waffe angekommen ist (wie Hit-Stop und Kamera-Wackeln).
  Die Uhr läuft in Echtzeit, das Zittern läuft also **durch** den Hit-Stop.
- Schwer: Keule, Jägeraxt, voll aufgeladen (wie Hit-Stop) **und in der Probe zusätzlich das Gewehr**.
- Gegen Dauerflimmern: ein neuer Treffer startet erst nach 12 Ticks neu, ein schwerer unterbricht einen leichten sofort,
  ein schweres Zittern läuft immer aus. Bei Klinge (alle 24 Ticks) und Pistole zusammen zittert A in grob 60 % der Zeit,
  mit sichtbaren Pausen (aus den Zeiten gerechnet, nicht gemessen). B leicht ist länger und kommt näher an Dauerbewegung.
- Der starke Ghul bekommt das Zittern **statt** des heutigen Zuckens nach hinten, nicht zusätzlich. Aufblitzen bleibt.
  Der gewöhnliche Ghul und der Gruftwächter bleiben unverändert.

## Geprüft

- Ansagen (Ghul holt aus, Gorm holt zum Hammer aus): in Bildern alle 3 Ticks bleiben die Posen in heute, A und B gleich lesbar.
  Die vorhandene Rauchwolke der Pistole verdeckt dabei Gorms Kopf (unabhängig vom Zittern).
- Bodendurchstich (B schwer, Tick 1 bis 27, Netzpunkte gegen die Posen aus `Core` gerechnet): Gorm stehend, ausholend,
  Keule steckt: nichts tiefer als in Ruhe. Starker Ghul: Klauen bis 2,5 cm tiefer (vor der Korrektur 10 cm).
- A verschiebt nur waagrecht (höchstens 17 cm), kein Bodendurchstich möglich.
- Gorm B: Beine bleiben stehen, in den Bildern keine Lücke an der Hüfte.
- `Core`: Position und Trefferkörper werden nirgends geschrieben; alles geschieht beim Zeichnen.

## Schwächen

- Das Aufblitzen (0,15 s, fast weiß) liegt über den ersten 9 Ticks. Man sieht in dieser Zeit den Umriss wackeln, aber
  keine Fläche; der leichte Treffer lebt fast ganz in diesem Fenster.
- A kann technisch wirken („Bildfehler“ statt Körper), besonders bei Gorm aus der Nähe.
- B ist beim starken Ghul aus 9 m kaum zu sehen.
- A nah an einer Wand: die Figur kann bis 17 cm in die Wand ragen, für höchstens 22 Ticks.
- Gewehr als „schwer“ ist eine Entscheidung der Probe. Ohne sie gibt es aus der Ferne nie ein schweres Zittern.

## Hinweise für den Einbau

- Dauer und Ausschlag gehören nach `balance.json` (wie `hitShake`, nur Bild).
- Schild über dem Kopf, Statuszeichen und Flammen folgen dem Zittern nicht (sie hängen an `Core` bzw. `GhoulBody`).
  Bei A ließe sich der Versatz einfach weitergeben.
- Die Reinigende Flamme erzeugt je Puls ein `TargetHitBy` (`Weapon.CleansingFlame`). Die Probe schließt es aus; ohne diesen
  Ausschluss zittert ein brennender Gegner dauernd. Beim Einbau mit einem Test festhalten.
- Abnahmekriterium „Position/Trefferkörper unverändert“: beim Einbau ein Test, der dieselbe Trefferfolge mit und ohne
  Zittern tickt und die Positionen vergleicht.
- Die Schrotflinte meldet je Kugel einen Treffer; die 12-Tick-Sperre fasst sie zusammen.
