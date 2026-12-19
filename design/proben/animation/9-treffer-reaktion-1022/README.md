# Probe 9: Treffer-Reaktion Ghul (#1022)

Nur Probestück außerhalb des Spiels, kein Spielcode. Ghul-Modell `assets/models/ghoul.glb`, Rig und Haltung als Spiegel von `Rig.cs` / `GhoulPose.cs`.

## Stand heute (Beleg)
- Ghul: `GhoulViews.cs` `OnEvent` setzt bei `GhoulHit{Strike}` sofort `Flash=1`, `Flinch=1` (Tick des Treffers, kein Überblenden). `FlinchSeconds` 0,2 s = 12 Ticks, Gewicht `f*f`. Wirkung nur auf die Ganzfigur: RotX(-12 Grad * f²) und 0,06 m zurück entlang der EIGENEN Blickrichtung. Keine Gliedmaßen, keine Drehung zum Angreifer.
- Fledermaus: `BatViews.cs` nur `Flash`, kein Zucken; Gier immer zum Betrachter.
- Gruftwächter: `CryptWardenViews.cs` keine Ereignisse, weder Blitz noch Zucken.
- Skelett: `CrossbowSkeletonViews.cs` Schaustück, kein Gegner, keine Reaktion.
- Das Ereignis `GhoulHit` kennt den Angreifer nicht; `TargetHitBy(TargetId, PlayerId, Weapon)` (GameWorld.Combat.cs) nennt ihn per PlayerId, ohne Ort.

## Werkzeug
- `ghul_treffer.py` (Blender, `-b`): `--modus messung|bilder`, `--ticks=-4:30`, `--richtungen`, `--varianten`.
- `bauen.sh <Einzelbilder> <Ausgabe>`: Blätter und 4x-langsam-GIFs mit Ticknummern.
- Ergebnis: `ergebnis/blatt_{vorn,seite,hinten}.png` (Zeilen heute, A, B; Spalten Ticks -2,0,1,2,3,4,6,9,12,18,24) und `ergebnis/treffer_{vorn,seite,hinten}.gif` (heute | A | B, 15 Bilder/s = 4x langsam, Tick im Bild).
- Kamera = Angreifer, 1,9 m, Augenhöhe 1,5 m. Der Ghul kriecht auf der Stelle weiter (Phase 5 m/s). Weißer Blitz 9 Ticks wie heute.

## Werte (Winkel = Heben in Grad, Rig.Lift(d) = RotX(-d))
Haltung ersetzt die Kriechhaltung mit Gewicht w: `winkel = basis + (treffer - basis) * w`. w = 1 ab Tick 0, Halten, dann `(1-u)^2` über die Rückkehr (schneller Ruck, weicher Rückweg).

| Teil | A stark | B schwach |
|---|---|---|
| torso | 28 | 15 |
| head | 18 | 9 |
| jaw | -44 | -30 |
| upper_arm_nx / px | 66 / 78 | 34 / 40 |
| forearm_nx / px | -34 / -46 | -18 / -24 |
| Schenkel, Schienen | Kriechhaltung | Kriechhaltung |
| Ganzfigur kippen (RotX nach hinten) | 9 | 7 |
| Schub weg vom Angreifer (m, Welt) | 0,14 | 0,07 |
| Halten (Ticks) | 3 | 2 |
| Rückkehr (Ticks, quadratisch) | 18 | 12 |
| Summe | 21 (0,35 s) | 14 (0,23 s) |
| Drehung zum Angreifer | Gier sofort auf Angreifer (Tick 0), Gewicht wie Haltung, 2 Ticks später beginnend | dito |

heute: kippen 12, Schub 0,06 entlang eigener Blickrichtung, Halten 0, Rückkehr 12 (Gewicht `f²`), keine Drehung.

Drehpunkte kommen aus dem glb (Knotenverschiebung); Elternfolge wie `GhoulPose.Parts`.

## Geprüft
- `messung.json`-Läufe (je Tick, alle 9 Kombinationen): tiefster und höchster Punkt, seitliche und Längsausdehnung. Kein Teil tiefer als heute (y_min A -0,085, B -0,07, heute -0,108, Ruhe -0,055).
- Blätter und GIFs in allen drei Richtungen angesehen: kein Teil durch Rumpf oder Boden zu sehen. Teile gegeneinander nur per Augenschein, nicht gemessen.

## Empfehlung
A. Drehung zum Angreifer ist der größte Gewinn (heute von hinten kaum zu sehen). Aufpassen: ein Ghul, der schon auf den Angreifer blickt (Alarm), dreht nicht; die Rückkehr der Gier muss zur simulierten `Facing` laufen, sonst sieht man bei Treffern von hinten einen langen Rückdreh (Tick 9 bis 14 im hinteren Blatt).
