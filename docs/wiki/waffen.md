# Waffen und Aufladung

Welche Waffen es gibt, wie ein Schlag oder Schuss abläuft und was Aufladung bewirkt. Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json); die Zahl steht nicht auf der Seite. Was die Waffen an Zuständen auslösen (Betäubung, Zurückschleudern, Statuseffekte), steht in [Trefferzustände](trefferzustaende.md) und [Statuseffekte](statuseffekte.md); woher Waffen kommen, in [Beute und Boni](beute.md).

Gelesen wurden [Weapons.cs](../../src/SilverAndAsh.Core/Gameplay/Weapons.cs), [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs) (`Attack`, `UseBlade`, `UseRanged`), [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs) (`StrikeWithMelee`, `Damage`), [GameWorld.Ranged.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Ranged.cs) (`FireShot`, `FirePellet`), [Damage.cs](../../src/SilverAndAsh.Core/Gameplay/Damage.cs), [MeleeCharge.cs](../../src/SilverAndAsh.Core/Gameplay/MeleeCharge.cs), [MeleeStrike.cs](../../src/SilverAndAsh.Core/Gameplay/MeleeStrike.cs), [Magazine.cs](../../src/SilverAndAsh.Core/Gameplay/Magazine.cs) und [Cooldown.cs](../../src/SilverAndAsh.Core/Gameplay/Cooldown.cs). Stand der Prüfung 2026-12-14, dazu 2026-12-24 die Kombo ([HandCombo.cs](../../src/SilverAndAsh.Core/Gameplay/HandCombo.cs)), der Trefferbereich und die rissige Wand.

## Überblick (ist so)

Der Spieler trägt eine Nahkampfwaffe (linke Maustaste) und bis zu drei Fernkampfwaffen (rechte Maustaste; `Player.RangedSlotCount`). Jede Fernkampfwaffe behält ihre Patronen, wenn sie weggesteckt wird. Jeder Lauf beginnt mit der Silberklinge und der Pistole ([Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs), Konstruktor).

| Waffe | Hand | Güte | Besonderes (nach Code und balance.json) |
| --- | --- | --- | --- |
| Silver Blade | Nahkampf | Common | Startwaffe; Schlüssel `balance:blade.*` |
| Club | Nahkampf | Common | Rückstoß-Werte `balance:club.knockback`, `balance:club.chargedKnockback` |
| Hunting Axe | Nahkampf | Epic | Werte `balance:huntersAxe.*` |
| Whip | Nahkampf | Legendary | zieht Ghule und Fledermäuse heran (`balance:whip.pullTo`) |
| Pistol | Fernkampf | Common | Startwaffe |
| Rifle | Fernkampf | Rare | Durchschlag `balance:rifle.pierce` |
| Blunderbuss | Fernkampf | Rare | `balance:blunderbuss.pellets` Kugeln im Kegel `balance:blunderbuss.spread` |
| Crossbow (`StakeCrossbow`) | Fernkampf | Vampiric | Durchschlag `balance:stakeCrossbow.pierce` |
| Knives (`ThrowingKnives`) | Fernkampf | Vampiric | Messer fliegen und bleiben stecken |

Quelle der Tabelle: `Weapons.Info` (Name, Hand, Güte) und die Abschnitte der Waffen in [balance.json](../../assets/balance.json). Die Namen im Spiel sind die englischen aus `Weapons.Info`.

## Nahkampf (ist so)

**Ablauf.** Die Taste drücken beginnt die Aufladung, Loslassen schlägt zu ([Player.UseBlade](../../src/SilverAndAsh.Core/Gameplay/Player.cs)). Der Schlag geschieht also beim Loslassen, und erst dann beginnt die Wartezeit `cooldown` der Waffe. Ein Druck, der kurz vor Ende der Wartezeit kommt, wird gemerkt (`balance:player.attackBufferWindow`) und beginnt die nächste Aufladung, sobald es geht (`StartsMelee`). Beim Waffenwechsel wird ein gemerkter Druck verworfen (`EquipMelee`). Die Wartezeit läuft auch hier nur in der Hand: Wer eine Nahkampfwaffe wegtauscht und später zurücknimmt, findet den Rest vor, den sie beim Weglegen hatte.

**Trefferbereich** ([MeleeStrike.Hits](../../src/SilverAndAsh.Core/Gameplay/MeleeStrike.cs)): ein Kegel vor den Augen mit `range` (gemessen bis zur Oberfläche des Körpers), `angle` (volle Breite) und der Spitze `coneStartBehind` hinter den Augen, also schon nah am Spieler breit. Er gilt nach oben und unten wie zur Seite. Was ganz hinter dem Rücken liegt (hinter der Ebene durch die Augen), trifft er nicht, auch hinter einer Wand nicht (Sichtlinie von den Augen zur Körperoberfläche). Alle Ziele im Kegel werden getroffen, nicht nur das nächste (`StrikeWithMelee`). Ein Nahkampfschlag trifft immer den ganzen Körper, es gibt keine Kopfzone und keinen Kopftreffer-Bonus.

**Aufladung** ([MeleeCharge](../../src/SilverAndAsh.Core/Gameplay/MeleeCharge.cs)):

- Sie wächst linear von 0 bis 1 in `chargeTime` Sekunden und kostet linear bis zu `chargeStaminaSegments` Segmente Ausdauer. Der Preis wird Tick für Tick bezahlt, aufgerundet; wer nicht mehr zahlen kann, behält die erreichte Aufladung ("stalled") und zahlt nichts mehr; sie hängt dann fest, bis die Taste losgelassen wird.
- Der Schaden steigt linear mit der Aufladung auf `chargeMaxMultiplier`: Faktor `1 + Aufladung * (chargeMaxMultiplier - 1)` ([ChargeBonus](../../src/SilverAndAsh.Core/Gameplay/MeleeCharge.cs), je Nahkampfwaffe eine eigene Regel in `DamageRules.Standard`).
- Die Aufladung bestimmt außerdem, wie weit zurückgeschleudert wird: `KnockbackAt(charge)` ist `knockback` plus Aufladung mal Differenz zu `chargedKnockback` (`GameWorld.KnockBack`), gilt für jede Nahkampfwaffe, hat aber heute nur bei der Keule Werte über 0 (`balance:club.knockback`, `balance:club.chargedKnockback`; die Peitsche hat dort 0). Die Peitsche schleudert nicht zurück, sondern zieht immer mit `pullTo`, aufgeladen oder nicht (`PullIn`). Wer gegen Stein oder in einen anderen Gegner geschleudert wird, nimmt zusätzlich Schaden (#1035, [Aufprall](trefferzustaende.md#aufprall-wand-säule-und-andere-gegner)).
- Ein voll aufgeladener Schlag (Aufladung 1) mit irgendeiner Nahkampfwaffe bricht außerdem eine rissige Wand, auf die er gerichtet ist, innerhalb der Reichweite der Waffe (`BreakWalls`; die Schlaglinie muss frei sein, nicht durch Türen oder Stein daneben). Ungeladene Schläge und Schüsse lassen sie ganz. Was danach mit der Wand geschieht, steht auf der Seite [Level und Räume](level.md).

**Die Nahkampfwaffen im Einzelnen.** Jede hat einen eigenen Abschnitt in `balance.json` mit gleichem Schema (`cooldown`, `damage`, `nearDamage`, `farDamage`, `chargeTime`, `chargeMaxMultiplier`, `chargeStaminaSegments`, `range`, `angle`, `coneStartBehind`, `knockback`, `chargedKnockback`, `knockbackTime`, `pullTo`); Unterschiede in der Wirkung kommen nur aus diesen Werten.

- Silver Blade: `balance:blade.damage`, `balance:blade.cooldown`, `balance:blade.range`, `balance:blade.angle`. Im Bild sticht sie nach vorn, statt zu schwingen ([BladeThrust.cs](../../src/SilverAndAsh.Core/Presentation/BladeThrust.cs)); beim Aufladen geht die Hand bis an die Hüfte zurück, und der Stich beginnt von dort. Der Treffer wird wie bei der Hunting Axe erst gezeigt, wenn die Spitze im Bild ankommt (`BladeThrust.ImpactProgress` des Stichs, 9 Ticks nach dem Loslassen).
- Club: `balance:club.damage`; Rückstoß siehe [Trefferzustände](trefferzustaende.md).
- Hunting Axe: `balance:huntersAxe.damage`, `balance:huntersAxe.angle`. Im Bild spaltet sie von oben nach vorn ([AxeStrike.cs](../../src/SilverAndAsh.Core/Presentation/AxeStrike.cs)): Trifft sie, bleibt sie kurz stecken und wird losgehebelt; geht sie ins Leere oder gegen eine Wand, läuft sie durch, ohne abzuprallen. Der Schaden fällt wie bei jeder Nahkampfwaffe im Tick des Schlags; gezeigt wird er erst, wenn die Axt im Bild ankommt, `AxeStrike.ImpactTick` Ticks später: Aufleuchten, Zucken, Trefferton, Lebensbalken und Umfallen warten so lange ([HeldBlows.cs](../../src/SilverAndAsh.Core/Presentation/HeldBlows.cs)). Ein Gegner, den der Hieb tötet, ist in den Regeln sofort tot, steht im Bild aber bis dahin mit seinem Balken auf dem Stand vor dem Treffer; eine Fledermaus hängt in ihrer Lage und fällt dann erst ([BatMotion.cs](../../src/SilverAndAsh.Core/Presentation/BatMotion.cs)). Nur Gorm fällt sofort (#1558). In einem Menü steht der Hieb still. Prallt sie am brüllenden Gorm ab, kommen Funken und Klang ebenso erst mit der Schneide (#1618). Treffer anderer Waffen in dieser Zeit erscheinen sofort.
- Whip: `balance:whip.range`, `balance:whip.angle`, `balance:whip.pullTo`; ihr Schaden hängt vom Abstand ab (#1044, vorläufig): nah `balance:whip.nearDamage` mal `balance:whip.damage`, gleichmäßig steigend bis `balance:whip.farDamage` am Ende der Reichweite, gemessen wie die Reichweite von den Augen bis zur Oberfläche des getroffenen Körpers (`MeleeStrike.DistanceFactor`; Aufladung und Boons rechnen darauf, gerundet wird einmal). Karte, Charakterbogen und Menüs zeigen den Grundwert 45, ein kurzer Schlag macht je nach Abstand etwa 34 bis 56. Sie zieht Ghule und Fledermäuse bis `pullTo` Meter vor den Spieler heran, ein schon näherer Gegner bleibt stehen (`PullIn`). Beim Konter schleudert sie ihn erst weg und zieht ihn heran, sobald der Flug vorbei ist (`PullTheHurled`, siehe [Trefferzustände](trefferzustaende.md)).

Das Item Parry Shield zerschlägt Blutgeschosse im Kegel der Waffe (`GameWorld.ShatterBolts`; es hat keinen eigenen Wert, Kommentar in [balance.json](../../assets/balance.json)). Sie hat nichts mit dem Konter zu tun (siehe [Trefferzustände](trefferzustaende.md)).

## Fernkampf (ist so)

**Ablauf** ([Player.UseRanged](../../src/SilverAndAsh.Core/Gameplay/Player.cs)): Ein Schuss braucht einen frischen Druck, eine abgelaufene Wartezeit (`cooldown`) und eine Patrone im Magazin. Ist das Magazin leer, löst der Druck das Nachladen aus; mit R lädt man jederzeit nach. Das Nachladen dauert `reloadTime` und füllt das Magazin ganz (`Magazine`). Der Vorrat ist unbegrenzt (Kommentar bei `balance:pistol.reloadTime` in [balance.json](../../assets/balance.json)). Das Item Quickdraw Holster verkürzt das Nachladen (`ItemEffects.ReloadTicks`, Wert `balance:items.quickdrawHolsterReload`).

**Waffenwechsel.** Die Tasten 1 bis 3 wählen den Platz, das Mausrad geht der Reihe nach über belegte Plätze. Beim Wegstecken bricht ein Nachladen ab (die Patronen bleiben; ein Dash oder Ausweichen kurz vor Ende des Nachladens bricht es nicht ab, `balance:player.reloadDashBuffer`, siehe [Spieler](spieler.md)); die Wartezeit läuft nur in der Hand: Ist beim Wegstecken höchstens der Anteil `balance:player.rangedPutAwayBuffer` der Wartezeit übrig, gilt sie beim nächsten Ziehen als vorbei, sonst beginnt sie von vorn (`Cooldown.PutAway`).

**Treffer.** Ein Schuss ist sofort (kein fliegendes Geschoss) und trifft das erste Ziel auf seiner Linie innerhalb `range`; eine Wand, Boden oder Decke stoppt ihn ([GameWorld.FirePellet](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Ranged.cs)). Mit `pierce` größer 0 geht er durch so viele weitere Ziele, jedes einmal und mit vollem Schaden; Wände und Säulen stoppen ihn immer. Nur ein Treffer, der zählt, verbraucht einen Durchschlag. `pellets` Kugeln fliegen je Schuss, jede in einer eigenen Richtung im Kegel `spread` (volle Breite); die Richtungen kommen aus dem Zufallsstrom der Welt (`Spread`). Jede Kugel würfelt für sich, ob ein Waffeneffekt greift (siehe [Statuseffekte](statuseffekte.md)).

**Zwei Radien** (#1028, Werte vorläufig): Jede Fernkampfwaffe hat in `balance:shotWidths.*` einen Radius gegen Gegner (`enemies`) und einen gegen die Umgebung (`world`, nie größer). Unter den Gegnern geht vor, wen die Linie des Schusses genau trifft. Erst danach zählen Gegner, an denen sie höchstens `enemies` Meter vorbeigeht: immer als Körpertreffer (nie Kopf oder Wunde) und nur an einer Stelle, die auch ein genauer Schuss vom Schützen aus hätte treffen können. Wer hinter einer Wand, Säule oder Gittertür steht, wird also nicht getroffen ([WideShot.cs](../../src/SilverAndAsh.Core/Physics/WideShot.cs)). Für Zerbrechliches gilt der Vorrang nicht: Streift der Schuss einen Gegner, der vor einem genau getroffenen Fass steht, bekommt der Gegner den Körpertreffer und das Fass bleibt ganz, weil der Schuss zuerst am Gegner vorbeikommt; nur eine Waffe mit `pierce` trifft danach auch das Fass. Mit `world` 0 endet ein Schuss erst im Stein, wenn seine Mitte ihn trifft, und bleibt nicht an Kanten hängen. Ein Messer trifft einen Gegner, an dem es vorbeifliegt, dort, wo es ihm am nächsten kommt, es sei denn, auf seiner Linie steht noch jemand. Das gilt je gerade Strecke bis zum nächsten Stein: Streift es vor einem Abpraller jemanden, steckt es dort, auch wenn es nach dem Abpraller einen anderen genau getroffen hätte.

**Kopftreffer und Krit-Schaden** (#1551, Werte vorläufig). Die Trefferzone kommt vom getroffenen Ziel. Ein Treffer auf den Kopf – auch auf Gorms – ist kritisch und macht den Krit-Schaden des angreifenden Spielers, gleich mit welcher Waffe: Grundwert `balance:player.critDamage` (1,5 = 150 %), plus `balance:boons.critDamage` je gewähltem Boon, plus `balance:items.huntersEyeCritDamage` mit Hunter's Eye, alles addiert und einmal angewandt. Eigene Kopf-Faktoren je Waffe gibt es nicht mehr. Nahkampf und Flamme kennen keinen Kopf und sind nie kritisch. Gorms Kopf zählt dort, wo er gezeichnet ist, im Gehen wie in jedem Angriff (`Gorm.Head.cs`); genau von der Seite und von hinten nicht immer ([Gorm](gorm.md)). Die Wunde am Rücken des Gruftwächters zählt genauso (#1802, [Gegner](gegner.md)).

**Die Fernkampfwaffen im Einzelnen** (Schema je Waffe: `damage`, `range`, `cooldown`, `magazineSize`, `reloadTime`, `pierce`, `pellets`, `spread`):

- Pistol: `balance:pistol.*`.
- Rifle: `balance:rifle.*`.
- Blunderbuss: `balance:blunderbuss.*`; `balance:blunderbuss.damage` gilt je Kugel.
- Crossbow: `balance:stakeCrossbow.*`.
- Knives: `balance:throwingKnives.*` und `balance:knifeFlight.*`. Ein Wurf macht keinen Sofort-Treffer: Jedes Messer fliegt (`GameWorld.Throw`, [ThrownKnife.cs](../../src/SilverAndAsh.Core/Gameplay/ThrownKnife.cs)) mit `balance:knifeFlight.speed` geradeaus, ein bewegtes Ziel muss also vorgehalten werden. Das Messer bleibt im ersten Ziel stecken (`pierce` muss 0 bleiben, Kommentar in der Datei). Vom Stein prallt es bis zu `balance:knifeFlight.ricochets` Mal ab, danach bleibt es stecken; höchstens `balance:knifeFlight.stuckMax` Messer bleiben stecken, bei einem weiteren verschwindet das älteste.

**Geweihte Munition** (Drop, siehe [Beute und Boni](beute.md)): Die Wartezeit der Fernkampfwaffe in der Hand wird kürzer (im Code für jede Fernkampfwaffe, `Player.UseRanged`) (`balance:consecratedAmmo.fireRateMultiplier`), der Schaden bleibt; sie wirkt `balance:consecratedAmmo.duration` Sekunden ab Aufnahme. Im Code: `Cooldown.TryUse(speed)` mit dem Faktor, solange der Spieler "consecrated" ist (`Player.UseRanged`). 

## Kombo beider Hände (ist so)

Jeder Treffer mit der **anderen** Hand (Nah- oder Fernkampf) zählt die Kombo eines Spielers um eins hoch, über alle Gegner hinweg ([HandCombo.cs](../../src/SilverAndAsh.Core/Gameplay/HandCombo.cs), #1593). Sie gibt mehr Erfahrung je Kill, keinen Schaden und keine kritischen Treffer.

- **Was zählt:** ein Angriff einmal, egal wie viele Gegner er trifft (Hieb, Peitschenschlag, Wurf, Schuss mit allen Kugeln oder Bolzen). Beim Messer zählt der Einschlag, nicht der Wurf; von einem Wurf mehrerer Messer der erste. Puppen, Kisten, die Flamme von Cleansing Flame und was am brüllenden Gorm abprallt zählen nicht.
- **Ende:** zweimal dieselbe Hand (dieser Treffer ist der erste der nächsten Kombo), abgelaufene Zeit, Tod. Ein Fehlschlag oder eingesteckter Schaden beendet nichts.
- **Zeit bis zum nächsten Treffer:** Wartezeit der Nahkampfwaffe + Wartezeit der Fernkampfwaffe in der Hand + `balance:combo.extraTime`, neu gesetzt bei jedem gezählten Treffer.
- **Nachladen:** Sein Beginn gibt seine Dauer dazu, je gezähltem Treffer einmal. Ein Treffer während des Nachladens rechnet den Rest dazu. Wird es abgebrochen (Waffenwechsel, Ausweichen, Dash), entfällt der ganze Aufschlag; war nur noch er übrig, endet die Kombo.
- **Aufladen:** Solange ein Schlag auflädt, steht die Zeit, je gezähltem Treffer einmal, längstens bis er voll ist oder die Ausdauer fehlt.
- **Gorm brüllt** (#1618): Solange er brüllt und alles an ihm abprallt ([Gorm](gorm.md)), steht die Zeit der Kombo jedes Spielers; danach läuft sie mit genau dem Rest weiter. Der Stand bleibt, auch wenn dieselbe Hand zweimal gegen ihn schlägt. Nachladen ändert in dieser Zeit nichts: Ein schon gegebener Aufschlag bleibt auch bei Abbruch, und ein im Brüllen begonnenes Nachladen gibt erst danach, was dann noch übrig ist. Ein Aufladen, das im Brüllen beginnt und endet, ist nicht verbraucht (`HandCombo.HoldTime`).
- **Bonus je Kill:** ab `balance:combo.firstTierHits` Treffern `balance:combo.firstTierBonus` mehr Erfahrung, ab `balance:combo.secondTierHits` `balance:combo.secondTierBonus`, ab `balance:combo.thirdTierHits` `balance:combo.thirdTierBonus`. Der tödliche Treffer zählt zuerst (oder bricht ab), dann gilt die Stufe. Ein Kill durch die Flamme bekommt die Stufe, die gerade läuft. Mit einem Mehrfach-Kill zusammen gilt nur der höhere der beiden Boni ([Beute und Boni](beute.md)).
- **Für die Anzeige:** Ereignisse `ComboCounted` (mit der nächsten Hand), `ComboTierReached`, `ComboEnded`, `ComboKill`; Zustand in `Player.Combo`. Der Bogen am Fadenkreuz und die Meldung beim Kill stehen unter [HUD](hud.md) (#1017).

## Schadensrechnung (ist so)

`DamageRules.Standard` multipliziert für jeden Treffer diese Regeln, in dieser Liste (Reihenfolge für das Ergebnis unerheblich, da alles Multiplikation ist): Aufladung (nur Nahkampf, je Waffe), Abstand (`DistanceBonus`: heute nur die Peitsche, `MeleeStrike.DistanceFactor`, #1044), Schadens-Boon (`balance:boons.damage` je gewähltem Boon, addiert: dreimal gewählt ist +15 %, nicht 1,05 hoch 3), Markiert (`balance:statusEffects.marked.bonus`), Krit-Schaden bei Kopftreffern und Treffern in die Wunde des Gruftwächters (Spielerwert samt Boons und Hunter's Eye), und der Schutz des Gruftwächters von vorn (`balance:cryptWarden.frontDamageFactor`). Das Ergebnis wird gerundet (halbe Punkte nach oben) und ist, wenn überhaupt Schaden vorgesehen war, mindestens 1 ([DamageRules.Calculate](../../src/SilverAndAsh.Core/Gameplay/Damage.cs)). Die Flamme des Statuseffekts Cleansing Flame läuft durch dieselbe Rechnung, ohne Krit- und Aufladungsbonus und ohne den Schutz des Gruftwächters ([GameWorld.GuardAgainst](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)).

## Taumeln durch Aufladung (ist so)

Je weiter ein Nahkampfschlag aufgeladen ist, desto wahrscheinlicher bringt er den Getroffenen kurz ins Taumeln: Die Chance ist die Aufladung selbst, für Klinge, Keule, Jagdaxt und Peitsche gleich. Fernwaffen lösen es nie aus. Dauer und Schonzeit: [Trefferzustände](trefferzustaende.md).

## Ungeprüft

- Wie die übrigen Waffen (außer Silberklinge und Jagdaxt) in der Ich-Sicht im Einzelnen animiert und vertont sind (Schlagfolgen, Nachladen, Mündungsfeuer), wurde nicht gelesen.
- Die Fernkampf-Wartezeit nach einem Wechsel (`Cooldown.PutAway`) wurde gelesen; ihr Verhalten im Zusammenspiel mit geweihter Munition nicht.
- Ob Messer in Gegnern, die sterben, im Körper bleiben oder verschwinden (`StuckKnife` mit Ziel), wurde nicht verfolgt.
- Dass Waffen-Aufladungs-Werte von Keule, Axt und Peitsche in `DamageRules` je eigene `ChargeBonus`-Regeln haben, ist gelesen; eine Anzeige der Aufladung hat das HUD nicht ([HUD](hud.md)).
