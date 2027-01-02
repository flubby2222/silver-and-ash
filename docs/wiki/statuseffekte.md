# Statuseffekte und Waffeneffekte

Fünf Effekte kann eine gefundene Waffe tragen; vier liegen auf dem getroffenen Gegner, einer wirkt auf den Spieler. Betäubung (Stun) steht ausführlich in [Trefferzustände](trefferzustaende.md), hier nur die Stelle im Ablauf. Werte stehen unter `balance:statusEffects` in [assets/balance.json](../../assets/balance.json).

Gelesen wurden [WeaponEffects.cs](../../src/SilverAndAsh.Core/Gameplay/WeaponEffects.cs), [StatusEffects.cs](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs), [CleansingFlame.cs](../../src/SilverAndAsh.Core/Gameplay/CleansingFlame.cs), [GraveChill.cs](../../src/SilverAndAsh.Core/Gameplay/GraveChill.cs), [Leech.cs](../../src/SilverAndAsh.Core/Gameplay/Leech.cs), [Stun.cs](../../src/SilverAndAsh.Core/Gameplay/Stun.cs) und in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs) `SetOffWeaponEffect`, `SetOffForEachHit`, `SetOff`, `ApplyStatus`, `BurnWithCleansingFlame`, `TickStatusEffects`; Gorms Verlangsamung in [GormPace.cs](../../src/SilverAndAsh.Core/Gameplay/GormPace.cs). Stand der Prüfung 2026-12-14, die Darstellung und Gorm 2026-12-24, die Anzeige an der Waffe 2026-12-25.

## Woher ein Effekt kommt (ist so)

- Beim Fund einer Waffe wird gewürfelt, ob sie einen Effekt trägt (`balance:statusEffects.weaponShare`) und welchen (gleichverteilt aus `WeaponEffects.Choosable`: Marked, CleansingFlame, GraveChill, Stun, Leech). Der Wurf bleibt für die Waffe in diesem Lauf bestehen; die Startwaffen (Klinge, Pistole) tragen nie einen ([WeaponEffects.RollFind](../../src/SilverAndAsh.Core/Gameplay/WeaponEffects.cs)).
- Bei jedem Treffer würfelt eine Waffe mit Effekt einmal mit der Chance ihrer Güte (`balance:statusEffects.weaponHitChance.common`, `.rare`, `.epic`, `.legendary`, `.vampiric`; `RollHit`). Bei Schrot und mehreren Treffern auf denselben Gegner würfelt jeder Treffer; ein Effekt auf dem Gegner wird dabei höchstens einmal gesetzt, Leech heilt für jeden Erfolg (`SetOffForEachHit`).
- Einen Effekt auf dem Gegner bekommt nur ein lebender Gegner; Leech greift auch, wenn der Treffer tötet (`SetOffWeaponEffect`).
- Setzt man einen Effekt, der schon läuft, bleibt der mit der längeren Restzeit; Restzeiten addieren sich nicht. Ausnahme ist der Stun bei jedem Gegner außer Gorm: Er wird nie erneuert (#1088, Zeile Stun unten) ([StatusEffects.Apply](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs)).
- Mit `--give <waffe>:<effekt>` lässt sich der Effekt im Debug-Build festlegen (siehe [Bedienung](bedienung.md)).

## Die Effekte (ist so)

| Effekt | Wirkung | Werte |
| --- | --- | --- |
| Marked | Jeder Treffer auf den markierten Gegner macht mehr Schaden (Faktor `1 + bonus` in `DamageRules.Standard`) | `balance:statusEffects.marked.bonus`, `balance:statusEffects.marked.seconds` |
| CleansingFlame | Schaden in Stößen: Alle `tickSeconds` bekommt der Gegner den bis dahin aufgelaufenen Schaden als Treffer (`CleansingFlame.DamageOnTick`, über `Damage`); ein Kill zählt für den, der die Flamme gesetzt hat | `balance:statusEffects.cleansingFlame.seconds`, `.damagePerSecond`, `.tickSeconds` |
| GraveChill | Der Gegner geht und fliegt langsamer, Faktor `1 - slow` ([GraveChill.Pace](../../src/SilverAndAsh.Core/Gameplay/GraveChill.cs), angewandt in Ghoul und CryptWarden; bei der Fledermaus beim Kreisen und Steigen); Gorm geht nur um `gormSlow` langsamer; die Dauer der Angriffe ändert sich nicht | `balance:statusEffects.graveChill.slow`, `.gormSlow`, `.seconds` |
| Stun | Der Gegner steht still und greift nicht an; Gorm bleibt nicht stehen, er geht nur um `gormSlow` langsamer und hat keine Schonzeit. Bei allen anderen wird ein laufender Stun nie erneuert, und `graceSeconds` lang danach nehmen sie keinen neuen an (#1088). Bei Gorm addieren sich Stun und Grabeskälte nicht, die stärkere Verlangsamung gilt ([GormPace.cs](../../src/SilverAndAsh.Core/Gameplay/GormPace.cs)) | `balance:statusEffects.stun.seconds`, `.gormSlow`, `.graceSeconds`; Einzelheiten in [Trefferzustände](trefferzustaende.md) |
| Leech | Wirkt auf den Spieler, nicht auf den Gegner: Er bekommt sofort den Anteil `share` des Trefferschadens als Leben, Bruchteile werden gesammelt | `balance:statusEffects.leech.share` |

Der Wert hinter Leech als **Item** ist ein anderer: `balance:items.leech.share`. Gleicher Name, getrennte Werte (`HealByLeechItem`, [Player.Items.cs](../../src/SilverAndAsh.Core/Gameplay/Player.Items.cs)).

Welcher Effekt auf welche Gegnerart wirkt, steht je Art unter `balance:resistances` (#1036, [Resistances.cs](../../src/SilverAndAsh.Core/Gameplay/Resistances.cs)); ausgeliefert wirkt jeder wie oben beschrieben.

Während Gorm in Phase 2 brüllt, nimmt er keinen dieser Effekte an, und seine laufenden enden mit dem Brüllen ([Gorm](gorm.md), Issue #1584).

## Wie man sie sieht (ist so)

**An der Waffe** (#1580, vorläufig): Jeder Effekt hat eine Farbe – Marked Koralle, Cleansing Flame („Flame“) Zitronengelb, Grave Chill („Chill“) Eisblau, Stun Gelbgrün, Leech Rosa. In ihr steht sein Name: auf der Karte (im Titel und im Effektblock), im Aufheben-Hinweis, in der Meldung „Picked up …“, im Inventar und in den Wertetafeln ([EffectMarks.cs](../../src/SilverAndAsh.Core/Presentation/EffectMarks.cs), [WeaponEffectLooks.cs](../../src/SilverAndAsh.Core/Presentation/WeaponEffectLooks.cs)). Auf dem Bild der Waffe läuft er zudem hinter der Waffe mit – auf der Karte, im Inventar und in den Waffenrahmen unten rechts: Marked ein Visier, das einrastet, Flame Flammen von unten, Chill Reif aus den Ecken mit Flocken, Stun Funken im Ring, Leech eine tropfende Kante ([WeaponEffectPicture.cs](../../src/SilverAndAsh.Core/Presentation/WeaponEffectPicture.cs), gezeichnet in [WeaponEffectPainter.cs](../../src/SilverAndAsh.Game/Rendering/WeaponEffectPainter.cs)). Waffen ohne Effekt sehen aus wie zuvor. Die Karte nennt außerdem die Chance je Treffer (bei Schrot je Kugel) – dieselbe Zahl, gegen die gewürfelt wird – und was der Effekt tut ([GearCards.cs](../../src/SilverAndAsh.Core/Presentation/GearCards.cs)).

**Am Gegner:** Die Farben dort sind andere als an der Waffe. Über einem lebenden Gegner mit Effekten stehen höchstens drei Zeilen mit der Restzeit ([EnemyStatusReadout.cs](../../src/SilverAndAsh.Core/Presentation/EnemyStatusReadout.cs)). Am Körper hat jeder Effekt eine eigene Form ([StatusLooks.cs](../../src/SilverAndAsh.Core/Presentation/StatusLooks.cs), gezeichnet in [StatusView.cs](../../src/SilverAndAsh.Game/Rendering/StatusView.cs)):

- Marked: ein Umriss um die Figur ([StatusOutlineView.cs](../../src/SilverAndAsh.Game/Rendering/StatusOutlineView.cs)).
- Cleansing Flame: Flammen auf dem Körper, auch am größeren Ghul an seiner Größe ausgerichtet.
- Grave Chill: Reif auf dem Körper und eine Frostscheibe am Boden.
- Stun: Funken über dem Kopf.
- Leech: keine Zeile, denn es liegt nicht auf dem Gegner (`ApplyStatus` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs) setzt es nie auf ihn).

## Geplant (nicht im Spiel)

Siehe [docs/design/trefferzustaende.md](../design/trefferzustaende.md); Einzelheiten und Abgrenzung in [Trefferzustände](trefferzustaende.md).

## Ungeprüft

- Farben und Bewegung der Effekte im Einzelnen.
- Was mit laufenden Effekten beim Tod eines Gegners geschieht.
- Gelesen für die Fledermaus: Chill bremst Kreisen und Steigen, nicht den Sturzflug (`Bat.Dive`).
