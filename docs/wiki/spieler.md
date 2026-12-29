# Spieler und Bewegung

Wie sich die Spielfigur bewegt: Laufen, Springen, Ausdauer, Ausweichen, Luft-Dash. Die Tasten stehen auf der Seite [Bedienung](bedienung.md). Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json) (`balance:player.…`); die Zahl ist nie auf der Seite, damit sie nicht veraltet.

Gelesen wurde vor allem [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs) und [Stamina.cs](../../src/SilverAndAsh.Core/Gameplay/Stamina.cs); Stand der Prüfung 2026-12-14.

## Laufen und Springen (ist so)

- Lauftempo `balance:player.maxSpeed`, in `balance:player.accelerationTime` Sekunden vom Stand auf volle Geschwindigkeit. Das Hunter's-Boots-Item erhöht das Lauftempo (`Player.WalkSpeed`, Wert `balance:items.huntersBootsSpeed`).
- In der Luft gilt als Höchsttempo `balance:player.airSpeedMultiplier` mal Lauftempo, gelenkt wird mit `balance:player.airControl` ([Player.TopSpeed](../../src/SilverAndAsh.Core/Gameplay/Player.cs)). Wer erschöpft ist (siehe unten), bekommt diesen Luftbonus nicht.
- Ist die Einstellung „Fast walk out of combat“ an (ab Werk aus, [Bedienung](bedienung.md)) und in der Ebene kein Gegner da (alle tot oder noch versteckt), gilt als Lauftempo `balance:player.maxSpeed` mal `balance:player.emptyLevelSpeedFactor` (`Player.CurrentWalkSpeed`); der Charakterbogen zeigt weiter das Grundtempo.
- Sprunghöhe und -dauer: `balance:player.jumpHeight`, `balance:player.jumpDuration`; die Schwerkraft folgt daraus (Kommentar in der Datei). Ein Sprung braucht eine frische Taste und festen Boden unter den Füßen und läuft nicht während Dash oder Ausweichen (`Player.TryJump`).
- **Landen:** Die Augen sinken kurz ab (`balance:player.landingDipPerSpeed`, `balance:player.landingDipMax`, `balance:player.landingDipDuration`) und der Blick kippt leicht (`balance:player.landingTiltPerMetre`). Das ist nur Darstellung.

## Ausdauer (ist so)

Die Ausdauerleiste hat `balance:player.staminaJumps` Segmente. Ein Segment bezahlt einen Sprung oder einen Luft-Dash, das Ausweichen kostet `balance:player.dodgeStaminaSegments` Segmente, und das Aufladen einer Nahkampfwaffe kostet bis zu so viele Segmente, wie ihr Eintrag `chargeStaminaSegments` sagt (Klinge: `balance:blade.chargeStaminaSegments`) ([Stamina.cs](../../src/SilverAndAsh.Core/Gameplay/Stamina.cs), [MeleeCharge.cs](../../src/SilverAndAsh.Core/Gameplay/MeleeCharge.cs)).

**Wann sie sich füllt.** Von leer auf voll dauert es `balance:player.staminaRechargeTime` Sekunden. Gefüllt wird nur, solange alle diese Bedingungen gelten (`Player.TickJumpChain`):

- die Füße stehen länger als `balance:player.perfectJumpWindow` auf dem Boden (eine Sprungkette ist vorbei),
- es läuft kein Ausweichen,
- eine Aufladung des Nahkampfs zahlt gerade nicht (Aufladen zahlt Stück für Stück, ist die Aufladung voll oder hängt sie fest, füllt sich die Leiste wieder).

Der Boon für Ausdauer (`balance:boons.staminaRegen`) füllt die Leiste schneller (`Stamina.RegenMultiplier`).

**Bezahlter und unbezahlter Sprung** (`Player.TryJump`):

- Ein Sprung ohne ausreichende Ausdauer geschieht trotzdem, macht den Spieler aber *erschöpft*: Er ist danach langsamer (`balance:player.exhaustedJumpSpeedPenalty`), bis die Sprungkette endet.
- Ein bezahlter Sprung mit gutem Takt ist ein *perfekter Sprung*: Das Höchsttempo steigt um `balance:player.perfectJumpSpeedBonus`, und der Landungsnicker fällt kleiner aus (`balance:player.perfectJumpDipFactor`). Guter Takt heißt: die Taste kurz vor der Landung gedrückt, kurz nach der Landung gedrückt, oder am Ende bzw. kurz nach einem Ausweichen gedrückt, jeweils innerhalb `balance:player.perfectJumpWindow`.
- Ein normaler bezahlter Sprung ändert Bonus und Erschöpfung nicht.

## Ausweichen am Boden (ist so)

Dieselbe Taste (Shift) macht am Boden ein Ausweichen und in der Luft einen Dash; es zählt nur ein frischer Tastendruck ([Player.StartEvade](../../src/SilverAndAsh.Core/Gameplay/Player.cs)).

- Kosten: `balance:player.dodgeStaminaSegments` Segmente. Reicht die Ausdauer nicht, geschieht nichts (`Player.TryStartDodge`).
- Dauer `balance:player.dodgeDuration`, Tempo `balance:player.dodgeSpeed`. Gelenkt wird jederzeit mit den Laufrichtungstasten; ohne Taste läuft das Ausweichen in der letzten Richtung, am Anfang nach vorn.
- Der Spieler duckt sich dabei: Die Körperhöhe sinkt auf 1 m (`BodySizes.Player.DodgeHeight` in [BodySizes.cs](../../src/SilverAndAsh.Core/BodySizes.cs)) und die Augen sinken. Ducken gibt es nur durch das Ausweichen (`Player.IsDucked`); eine eigene Ducken-Taste gibt es nicht. Dauer des Duckübergangs: `balance:player.crouchTransitionTime`.
- Aufgerichtet wird nur, wo über dem Kopf Platz für 1,8 m ist (`Player.StandUpWhereThereIsRoom`, #1758). Unter einer niedrigen Decke bleibt der Spieler nach dem Ausweichen geduckt: Körper und Augen bleiben unten, er läuft, springt und weicht aus wie sonst, die Ausdauer füllt sich, und im ersten Tick mit Platz steht er auf. Eine Stufe zählt für den geduckten Körper mit 1 m Höhe; wo er hineinkommt, kommt er deshalb auch wieder heraus.
- Während des Ausweichens gibt es keinen Sprung. Eine am Ende gedrückte Sprungtaste löst nach dem Ausweichen einen getakteten Sprung aus.
- Es füllt sich dabei keine Ausdauer.
- Es bricht die Erholung eines Nahkampfschlags und ein Nachladen ab (Tabelle [ActionPriority.cs](../../src/SilverAndAsh.Core/Gameplay/ActionPriority.cs)); die Wartezeit zwischen zwei Schüssen bleibt. Fehlen dem Nachladen beim Start höchstens `balance:player.reloadDashBuffer` Sekunden bis zum Ende, bricht es nicht ab, sondern läuft während der Bewegung zu Ende (`Player.ReloadRunsOn`, vorläufig).
- Läuft das Ausweichen über eine Kante, zählt der Luft-Dash als verbraucht (`_airDashUsed`).
- Gorms Kettenschwung trifft nur Körper zwischen `balance:gorm.swingLow` und `balance:gorm.swingHigh` über seinen Füßen ([Gorm](gorm.md)); der Ausweich-Körper (1 m) geht darunter durch, ein Sprung im Scheitel darüber (Standardwerte, `GormSwingJumpTests`, #1252). Bei den Blutgeschossen der Fledermaus ([Gegner](gegner.md)) ist es ebenfalls ungeprüft.

## Dash in der Luft (ist so)

- Nur in der Luft, nur einmal je Aufenthalt in der Luft, und nur wenn die Ausdauer ein Segment bezahlen kann (`Player.TryStartDash`). Auf dem Boden steht der Dash wieder zur Verfügung, aber nicht während eines Dashs oder Ausweichens.
- Strecke `balance:player.dashDistance` in `balance:player.dashDuration` Sekunden; während des Dashs wirkt keine Schwerkraft.
- Richtung: nur W gehalten = Blickrichtung, auch nach oben oder unten; nur S gehalten = genau entgegengesetzt; sonst waagerecht in Laufrichtung, ohne Taste nach vorn (`Player.AirDashDirection`).
- Ein Dash bricht, wie das Ausweichen, die Erholung eines Nahkampfschlags und ein Nachladen ab; ein Nachladen, dem höchstens `balance:player.reloadDashBuffer` Sekunden fehlen, läuft zu Ende (siehe Ausweichen). Ein Waffenwechsel bricht es immer ab.

## Gorms Haken

Während Gorms Kette den Spieler zieht, kann er weder laufen noch springen, dashen oder ausweichen; Umsehen und Kämpfen gehen weiter (Kommentar zu `Player` bei "pulled"). Einzelheiten: [Trefferzustände](trefferzustaende.md).

## Leben

Start- und Höchstleben `balance:player.maxHealth`. Blutphiole und Boons erhöhen oder heilen es, siehe [Beute und Boni](beute.md).

## Ungeprüft

- Wie die Fertigkeits-Punkte (`balance:skills.levelsPerPoint`) im Spiel ausgegeben werden, wurde nicht gelesen.
- Die Farben des Ausdauerbalkens; wo er steht und dass er in Segmenten ohne Zahl zählt, steht auf der Seite [HUD](hud.md).
