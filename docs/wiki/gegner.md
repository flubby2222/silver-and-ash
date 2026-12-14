# Gegner

Die Gegner im Spiel, wie sie sich heute verhalten. Gorm hat eine eigene Seite: [Gorm](gorm.md). Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json), ohne Zahl; Trefferwirkungen in [Trefferzustände](trefferzustaende.md) und [Statuseffekte](statuseffekte.md).

Gelesen wurden die Zustandsabläufe in [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs), [Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs) und [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), [EnemyVariants.cs](../../src/SilverAndAsh.Core/Gameplay/EnemyVariants.cs) und das Anlegen der Figuren in [WorldBuilder.cs](../../src/SilverAndAsh.Core/Gameplay/WorldBuilder.cs). Stand der Prüfung 2026-12-14.

## Gemeinsam (ist so)

- Ein Gegner wartet (`Lurking`), bis er einen lebenden Spieler sieht oder getroffen wird; ein Treffer weckt ihn auch, wenn er den Angreifer nie gesehen hat (`_alerted`, gesetzt in `TakeDamage`). Sichtweite: `balance:ghoul.sightRange`, `balance:bat.sightRange`, `balance:cryptWarden.sightRange`. Ghul und Gruftwächter messen sie entlang des Bodens, brauchen aber freie Sicht ([EnemySteering.CanSee](../../src/SilverAndAsh.Core/Gameplay/EnemySteering.cs); die Messung selbst: ungeprüft).
- Stirbt der angepeilte Spieler, kehrt der Gegner in den Wartezustand zurück.
- Betäubt (Stun) stehen Ghul und Gruftwächter still; ein Ausholen wird abgebrochen. Bei der Fledermaus werden Kreischen und Sturzflug abgebrochen (siehe [Trefferzustände](trefferzustaende.md)). Grabeskälte (GraveChill) verlangsamt den Ghul und den Gruftwächter; bei der Fledermaus bremst sie nur Kreisen und Steigen, nicht den Sturzflug (siehe unten).
- Rückstoß: Ghul, Fledermaus und Ghul-Variante haben einen Faktor (`balance:ghoul.knockbackFactor`, `balance:bat.knockbackFactor`, `balance:variants.ghoul.knockbackFactor`). Gruftwächter und Gorm haben keinen (`Knockback => null` in [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Leichen bleiben `corpseTime` Sekunden liegen (`balance:ghoul.corpseTime`, `balance:bat.corpseTime`, `balance:cryptWarden.corpseTime`).
- Erfahrung beim Tod: `balance:experience.ghoul`, `.bat`, `.cryptWarden` (Näheres in [Beute und Boni](beute.md)).

**Klassen leicht, schwer, Boss.** Eine Gewichtsklasse gibt es im Code **nicht**. Sie ist ein Vorschlag in [docs/design/trefferzustaende.md](../design/trefferzustaende.md) ("Vorschlag, nicht entschieden"). Heute unterscheidet nur der Rückstoß-Faktor (und `null` bei Gruftwächter und Gorm) die Gegner; "leicht" und "schwer" im Text von [docs/balancing.md](../balancing.md) heißt Faktor über oder unter 1.

## Ghul (ist so)

- Abfolge ([Ghoul.Tick](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)): warten, laufen (`Chasing`, mit Wegsuche alle `balance:ghoul.repathTime` Sekunden und sobald das Ziel die Zelle wechselt, `EnemySteering.NextWaypoint`), bei Abstand höchstens `balance:ghoul.attackReach` zum Ziel ausholen (`WindingUp`, Dauer `balance:ghoul.windUpTime`), zuschlagen, ruhen (`balance:ghoul.recoverTime`), dann erneut. Die Richtung des Schlags wird beim Beginn des Ausholens festgelegt: Wer sich seitlich oder zurück bewegt, entgeht ihm.
- Der Schlag trifft, wenn der Spieler im Moment des Zuschlagens höchstens `balance:ghoul.hitReach` entfernt ist, in einem Winkel bis `balance:ghoul.attackHalfAngle` seitlich der Blickrichtung steht, in Sicht ist und auf etwa gleicher Höhe (weniger als Körperhöhe Höhenunterschied) steht. Schaden: `balance:ghoul.attackDamage`.
- Geschwindigkeit `balance:ghoul.speed`, Leben `balance:ghoul.maxHealth`.
- Zonen: Kopf oder Körper; der Kopf ist der Bereich vorn oben ([Ghoul.ZoneAt](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)).

### Ghul-Variante

Ein Teil der Ghule ist stärker: größer (`balance:variants.ghoul.sizeFactor`, `.bodyFactor`), mehr Leben (`.healthFactor`), mehr Schaden (`.damageFactor`), längere Reichweite (`.reachFactor`), kleinerer Rückstoß, höhere Schlüsselchance (`.keyChance`). Ob ein Ghul eine Variante ist, wird beim Anlegen der Welt gewürfelt, mit einem eigenen Zufallsstrom aus dem Seed: Die Chance wächst mit der Entfernung des Raums vom Startraum (`balance:variants.ghoul.minDistance`, `.chance`, `.chancePerStep`, `.maxChance`; [EnemyVariants.ChanceAt](../../src/SilverAndAsh.Core/Gameplay/EnemyVariants.cs)); im Startraum und in näheren Räumen als `minDistance` gibt es keine.

## Fledermaus (ist so)

- Zustände: `Lurking`, `Circling`, `Screeching`, `Diving`, `Rising` ([Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs)).
- Kreisen: um den Spieler auf einem eigenen Radius zwischen `balance:bat.circleRadiusMin` und `.circleRadiusMax`, Geschwindigkeit `circleSpeed`, höchstens `flySpeed`; die Richtung wechselt nach zufälliger Zeit (`turnRoundMin`..`turnRoundMax`) und wenn sie länger an einer Wand hängt; die Höhe schwankt zwischen `circleHeightMin` und `circleHeightMax` (`bobTime`). Ohne freie Linie zum Spieler folgt sie einem Pfad.
- Spucken: Etwa alle `balance:bat.spitInterval` Sekunden schießt sie, solange sie den Spieler sieht, ein Blutgeschoss; vorher eine Warnung von `spitWindUpTime`. Gezielt wird `balance:bat.spitAimBelowEyes` unter die Augen des Spielers. Das Geschoss selbst: `balance:bloodBolt.speed`, `.damage`, `.radius`, `.lifeTime`. Wie es fliegt und trifft (`GameWorld`, Aufruf bei `BatSpat`): ungeprüft.
- Sturzflug: Alle `balance:bat.diveInterval` Sekunden (nicht gleichzeitig mit einem Spucken und nur, solange sie das Ziel sieht, `Bat.CanSee`) kreischt sie `screechTime` und fliegt dann mit `diveSpeed` auf die Stelle, an der der Spieler beim Kreischen stand (Mitte des Körpers; sie zielt nicht nach). Berührt sie unterwegs einen Spieler, beißt sie (`biteDamage`) und steigt; erreicht sie das Ziel oder stößt an Stein, steigt sie ohne Biss (`BatDiveMissed`). Steigen mit `climbSpeed`.
- Grabeskälte bremst Kreisen und Steigen; der Sturzflug selbst wird nach dem gelesenen Code nicht gebremst (`Dive` benutzt `diveSpeed` ohne `GraveChill.Pace`).

## Gruftwächter (ist so)

- Er geht nur voran (`Advancing`, Geschwindigkeit `balance:cryptWarden.speed`) und holt aus, sobald das Ziel höchstens `balance:cryptWarden.attackReach` entfernt ist (`WindingUp`, immer gleich lang: `windUpTime`); Schlag in einem weiten Bogen (`swingHalfAngle` seitlich, Reichweite `hitReach`, Schaden `swingDamage`), danach Ruhe `recoverTime`, die Zeit zum Zurückschlagen.
- Schutz: Von vorn (innerhalb `frontHalfAngle` seitlich seiner Blickrichtung) kommt von einem Treffer nur der Anteil `balance:cryptWarden.frontDamageFactor` durch, mindestens 1 Punkt; von der Seite und von hinten der volle Schaden ([CryptWarden.DamageFactorFrom](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), `GuardBonus` in [Damage.cs](../../src/SilverAndAsh.Core/Gameplay/Damage.cs)).
- Leben `balance:cryptWarden.maxHealth`. Er erscheint laut Kommentar in balance.json nur in den Räumen kurz vor Gorm (`balance:difficulty.cryptWardenRoomsBeforeBoss`; wie das Level das umsetzt: ungeprüft, siehe [Level und Räume](level.md)).

## Trainingspuppe

[TrainingDummy.cs](../../src/SilverAndAsh.Core/Gameplay/TrainingDummy.cs) und `balance:dummy.*` gehören zur Prüfstrecke und zu Testwelten ([docs/pruefstrecke.md](../pruefstrecke.md)); ob sie in einem normalen Lauf vorkommt: ungeprüft.

## Auftauchen und Zahl (ist so, teilweise)

Gegner tauchen beim Betreten eines Kampfraums aus dem Boden (`Emergence`, `balance:difficulty.emergeTime`; siehe [Level und Räume](level.md)). Wie viele Gegner ein Raum bekommt, regelt ein Budget (`balance:difficulty.budgetNear`, `.budgetFar`, `.ghoulCost`, `.batCost`, `.cryptWardenCost`); die Rechnung dahinter wurde nicht gelesen (ungeprüft).

## Ungeprüft

- Trefferzonen und Körperformen von Fledermaus und Gruftwächter (`ZoneAt`, `ShotBodies`).
- Flug und Einschlag des Blutgeschosses.
- Budget, Gewichte und Platzierung der Gegner im Raum.
- Wegsuche ([EnemySteering](../../src/SilverAndAsh.Core/Gameplay/EnemySteering.cs)) im Einzelnen.
