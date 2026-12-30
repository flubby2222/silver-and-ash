# Gorm

Gorm, der Gekettete, ist der Boss von Ebene 0 ([ADR 0007](../entscheidungen/0007-boss-gorm-luft-dash.md)). Die Seite beschreibt seinen Kampf, wie er heute im Code abläuft. Werte stehen mit Schlüssel unter `balance:gorm` in [assets/balance.json](../../assets/balance.json), ohne Zahl.

Gelesen wurden [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs), [Gorm.Charge.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.Charge.cs), [Gorm.CrashWave.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.CrashWave.cs) und [Gorm.Rockfall.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.Rockfall.cs). Stand der Prüfung 2026-12-14 (Grundkampf), 2026-12-24 (Phase 2, Sturmangriff, Trefferzonen), 2026-12-25 (Unverwundbarkeit beim Brüllen), 2026-12-30 (Steinschlag nach der letzten Säule).

## Seine Halle (ist so, Issue #1585)

Die Halle ist fest ausgestattet ([Level](level.md)). Im Weg stehen nur Särge, Fässer, große Trümmer und die Konsolen der Feuerschalen (`body`-Zeilen in [great-hall.fittings](../../assets/rooms/boss/great-hall.fittings)), alle an den Wänden; sie zerbrechen nicht, auch nicht im Sturmangriff. Kleines Zeug und Bodenplatten halten niemanden auf. Säulen, Wege und Kampfregeln sind dieselben wie vorher. Unter den Konsolen sind 1,85 m Platz: Ein Spieler steht dort aufrecht und findet keinen Schutz (Issue #1758).

## Verhalten im Überblick (ist so)

Gorm weiß immer, wo die Spieler sind; er hat keine Sichtweite und zielt auf den nächsten lebenden Spieler (`EnemySteering.NearestLiving`). Zustände: `Walking`, `WindingUp`, `Slamming`, `Throwing`, `Swinging`, `Charging`, `Stuck`, `Recovering`, `Roaring`.

- **Gehen:** auf das Ziel zu mit `balance:gorm.speed`, bis `balance:gorm.stopDistance`. Betäubung und Grabeskälte machen nur dieses Gehen langsamer (siehe [Trefferzustände](trefferzustaende.md): `balance:statusEffects.stun.gormSlow`, `balance:statusEffects.graveChill.gormSlow`; zugleich gilt die stärkere); er bleibt davon nie stehen, ein Ausholen, ein Angriff und eine Pause laufen gleich schnell. Nur ein aufgeladener Nahkampfschlag kann ihn im Gehen kurz anhalten (Taumeln: `balance:stagger.boss.seconds`, danach `balance:stagger.boss.graceSeconds` Schonzeit).
- **Auswahl des Angriffs** (`ChooseAttack`): Im Nahbereich (`balance:gorm.nearRange`) Hammer oder Kettenschwung, zufällig, nie derselbe wie zuletzt. Im Fernbereich (`balance:gorm.farRange`) der Haken, wenn er nicht der letzte war und freie Linie zum Ziel besteht. Wer lange verfolgt wird, ohne dass ein Angriff kam, bekommt trotzdem einen Haken (`balance:gorm.chaseThrowTime`, Warnung `chaseWarnTime`; `ChaseThrow`).
- **Pause:** Nach jedem Angriff `balance:gorm.pauseTime`.

### Hammer

Ausholen `balance:gorm.hammerWindUp`, dann läuft eine Druckwelle vom Einschlagpunkt nach außen (`shockwaveSpeed`, bis `shockwaveRadius`). Jeder lebende Spieler, den sie erreicht, wird einmal getroffen (`balance:gorm.hammerDamage`), es sei denn, er ist höher als `balance:gorm.shockwaveHeight` über dem Boden (Sprung) oder hinter einer stehenden Säule. Trifft sie niemanden, steckt die Keule fest (`Stuck`, `balance:gorm.stuckTime`): Alle Treffer auf ihn zählen dann mit `balance:gorm.stuckDamageMultiplier`. Hat sie jemanden getroffen, folgt die normale Pause. Die Welle beschädigt Säulen, der Kettenschwung auch ([Level und Räume](level.md)).

### Kettenschwung

Ausholen `balance:gorm.swingWindUp`, dann streicht die Kette in `balance:gorm.swingTime` einmal von seiner linken über die Vorderseite zur rechten Seite (Bogen `balance:gorm.swingArc`; hinter ihm bist du sicher). Getroffen wird einmal je Schwung (`balance:gorm.swingDamage`), wer innerhalb `swingReach` steht und dessen Körper zwischen `swingLow` und `swingHigh` über Gorms Füßen liegt: Die Kette liegt tief (Standard 1,05 bis 1,2 m): Wer im Scheitel eines Sprungs ist, wenn sie vorbeikommt (Füße über `swingHigh`, ein Fenster von etwa 0,22 s), springt darüber; wer sich im Ausweichen duckt (Körper 1 m, siehe [Spieler](spieler.md): Ausweichen), geht darunter durch; zu früh oder zu spät gesprungen wird man getroffen (#1252, vorläufig). Stehende Säulen decken.

### Haken (Wurf)

Ausholen `balance:gorm.throwWindUp`; in den letzten Momenten davor rastet das Ziel ein (`hookLockTime`): Gorm zielt dorthin, wo der Spieler bei Ankunft des Hakens sein wird, wenn er so weiterläuft (`hookLead`, höchstens `hookLeadMax` voraus), und steht dann starr. Der Haken fliegt geradeaus mit `balance:gorm.hookSpeed`; er trifft den ersten Spieler, den er berührt (`balance:gorm.throwDamage`), und zieht ihn in `pullTime` bis `pullDistance` vor Gorm. Trifft er eine Wand oder Säule oder hat er seine Reichweite (Fernbereich plus drei Meter) erreicht, bleibt er liegen. Wirkung auf den gezogenen Spieler: [Spieler](spieler.md).

### Phase 2

Fällt seine Gesundheit auf `balance:music.tensionHealth` (Anteil der maximalen), beginnt in der Bossmusik der Riser (16 s, Gorm kämpft weiter). In dem Tick, in dem danach der Drop beginnt, unterbricht er alles, was er tut, und brüllt (`balance:gorm.roarTime`), einmal. Solange er brüllt, kommt nichts zu ihm durch (Issue #1584): kein Schaden, keine neuen Effekte, laufende Effekte enden mit dem Brüllen; Schüsse und Messer prallen an ihm ab, Nahkampfschläge ebenso, die Zeit einer Kombo steht so lange ([Waffen](waffen.md), #1618), und über ihm liegt ein kalter, heller Schimmer ([GameWorld.Deflect.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Deflect.cs), `Gorm.Deflects`). Danach kommt der Sturmangriff dazu (siehe unten). Gehen, die Warnungen vor Hammer, Schwung und Haken, die Pausen und der Kettenschwung laufen schneller (`balance:gorm.phase2SpeedUp`), und jeder Hammerschlag lockert Steine (`balance:gorm.stoneCount`) im Umkreis `stoneSpread` um das Ziel, nur auf freiem Boden seines Raums, nicht in Säulen oder Torsteinen. Jeder Stein zeigt seine Einschlagzone als grau-weißen Ring auf dem Boden (Radius `stoneRadius`), in dem sich eine Scheibe bis zum Rand füllt (`stoneWarning`, 1,5 s; Phase 2 verkürzt sie nicht); in den letzten 15 % flackert der Ring. Dann trifft der Stein jeden Spieler im Radius `stoneRadius` mit `balance:gorm.stoneDamage`.

### Sturmangriff (nur Phase 2)

Seine Antwort auf Abstand. Er kommt, wenn seit dem letzten Lauf `balance:gorm.chargeCooldown` vergangen ist, das Ziel in Sicht und höchstens `balance:gorm.chargeRange` entfernt ist und weiter als `balance:gorm.chargeMinDistance` steht. Der erste nach dem Brüllen kommt auch aus der Nähe und warnt `balance:gorm.chargeWindUp` (in Phase 2 nicht verkürzt). Spätere warnen nur `balance:gorm.chargeRepeatWindUp` (Stand: 0, er rennt also aus dem Gehen los).

- **Lauf:** mit `balance:gorm.chargeSpeed`; er dreht höchstens `balance:gorm.chargeTurnRate` Grad je Sekunde mit. Ein Schritt oder Dash zur Seite lässt ihn vorbeilaufen. Grabeskälte und Betäubung bremsen ihn dabei nicht und brechen den Lauf nicht ab.
- **Säulen:** Er läuft durch sie hindurch, jede berührte Säule bricht sofort.
- **Ende auf einem Spieler:** Schaden `balance:gorm.chargeDamage` und ein Stoß von ihm weg (`balance:gorm.chargeKnockback` in `.chargeKnockbackTime`). Getroffen wird vorn mit dem Körper und auf der Keulenseite auch mit den Armen (`balance:gorm.chargeClubReach`).
- **Ende an Wand oder Hindernis:** Eine kleine Druckwelle läuft von ihm aus, bis `balance:gorm.chargeCrashRadius`, mit Tempo, Schaden und Höhe der Hammerwelle; eine stehende Säule deckt.
- **Ende ohne Treffer:** nach `balance:gorm.chargeRunLength`.

Danach steht er in jedem Fall `balance:gorm.chargeRecoverTime` lang still (in Phase 2 nicht verkürzt).

### Steinschlag nach der letzten Säule

Ist die letzte Säule seiner Halle zerbrochen, fallen bis zu seinem Tod dauerhaft Steine (Issue #1804, vorläufig): sofort im selben Tick und dann alle `balance:gorm.rockfallInterval` Sekunden `balance:gorm.rockfallStones` Stück nahe einem lebenden Spieler in seiner Halle – in beiden Phasen, egal was er gerade tut, auch während er brüllt ([Gorm.Rockfall.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.Rockfall.cs)). Streuung, Einschlagzone, Warnzeit, Radius und Schaden sind die der Steine aus Phase 2, und wie dort haben die Steine keinen eigenen Klang; in Phase 2 kommen die Steine des Hammerschlags dazu. Bei mehreren Spielern wird je Fall unter den lebenden Spielern in seiner Halle einer ausgelost, aus einem eigenen Zufallsstrom; ist dort niemand, fällt nichts. Stirbt er, verschwinden auch die Steine, die noch fallen. Säulen außerhalb seiner Halle zählen nicht; in einer Halle, die nie Säulen hatte, fällt nichts.

### Trefferzonen und Schaden an Gorm

Sein Kopf hat immer einen eigenen Kopf-Körper dort, wo er gezeichnet ist, den auch Schüsse und Messer treffen (beim Brüllen: an dem sie abprallen) – im Gehen und Stehen, bei Hammer, Kettenschwung, Hakenwurf, Sturmangriff und Brüllen ([Gorm.Head.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.Head.cs), `HeadBody`; Haltungen in [GormBody.cs](../../src/SilverAndAsh.Core/Gameplay/GormBody.cs) und [GormChargePose.cs](../../src/SilverAndAsh.Core/Gameplay/GormChargePose.cs), Stützwerte in [GormHeadTrack.cs](../../src/SilverAndAsh.Core/Gameplay/GormHeadTrack.cs)). Von vorn und schräg zählt ein Treffer auf den sichtbaren Kopf als Kopftreffer. Genau von der Seite und von hinten verdeckt ihn für die Regel oft der runde Körper: Dann zählt der Treffer als Rumpftreffer, auch wenn man den Kopf sieht (`ZoneAlong`). Ein Messer, das als Kopftreffer zählt, steckt im Kopf, bewegt sich mit ihm und bleibt auch, wenn er wieder geht. Kopftreffer mit Fernkampfwaffen machen den Krit-Schaden des Schützen, Grundwert `balance:player.critDamage` (siehe [Waffen](waffen.md)). Rückstoß gibt es nicht ([Trefferzustände](trefferzustaende.md)). Sein Leben: `balance:gorm.maxHealth` (seit Issue #1803 das Dreifache des ersten Werts, vorläufig). Alles, was daran hängt, rechnet in Anteilen: Der Balken oben zeigt den Anteil und keine Zahl, die Schwelle zur Phase 2 ist `balance:music.tensionHealth`, und Egel heilt je Treffer weiter denselben Anteil des Schadens, über den längeren Kampf also mehr.

## Beute (ist so)

Stirbt Gorm, lässt er einmal fallen (`DropGormsLoot` in [GameWorld.Loot.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Loot.cs)): Silber zwischen `balance:gorm.silverMin` und `.silverMax`, ein Blutfläschchen und ein Ausrüstungsstück aus dem Beute-Vorrat der Stufe Epic oder, mit der Chance `balance:gorm.equipmentVampiricChance`, Vampiric (ohne die Aufwertung, die normale Ziehungen haben). Ob es eine Waffe oder ein Gegenstand ist: eine Waffe, wenn in diesem Lauf noch keine gefallen ist, sonst ein Gegenstand; ein Mindestplan des Levels (`balance:loot.guaranteedWeapons`, `.guaranteedItems`) kann schon beim ersten Stück Waffe oder Gegenstand festlegen und ein zweites Stück bringen. Gibt der Vorrat nichts her, fällt stattdessen `balance:gorm.extraSilver` Silber. Wohin die Stücke fallen, bestimmt [BossLootPlacement.cs](../../src/SilverAndAsh.Core/Gameplay/BossLootPlacement.cs) (siehe unten). Im Tick nach seinem Tod beginnt die Wendeltreppe aufzusteigen und braucht dafür `balance:gorm.stairsRiseTime`; erst wenn sie steht, gewinnt F den Lauf ([Stairs.cs](../../src/SilverAndAsh.Core/Gameplay/Stairs.cs)). Sie steigt zwischen Gorms Platz und dem Tor durch ein gemauertes Loch im Gewölbe ([Level](level.md)). Allgemeines zur Beute: [Beute und Boni](beute.md).

Wo die Beute liegt: Ausrüstung rechts, Silber links neben der Stelle, an der Gorms Füße standen (jenseits seiner ausgestreckten Arme, damit man sie über den Körper hinweg sieht), das Fläschchen `balance:gorm.vialDistance` hinter dem Silber, ein zweites Ausrüstungsstück hinter dem ersten. Ist dort Stein, Säule, Treppe, Körper oder ein anderes Stück, rückt das Stück um die Stelle herum und notfalls weiter hinaus.

## Tod (ist so)

Gorm sinkt auf die Knie und schlägt nach vorn aufs Gesicht; die Keule fliegt ihm zur Linken davon, die Kette bleibt liegen ([GormDeath.cs](../../src/SilverAndAsh.Core/Presentation/GormDeath.cs), Bewegung von Astra). Aus jeder Haltung, auch mitten im Angriff, geht er in den Fall über ([GormDeathPlay.cs](../../src/SilverAndAsh.Core/Presentation/GormDeathPlay.cs)). Die Leiche bedeckt den Boden vor der Stelle, an der er stand; läge sie in Wand, Säule, Treppe oder im Stein des Bosstor-Portals, rutscht sie heraus, wie beim Ghul ([GormCorpse.cs](../../src/SilverAndAsh.Core/Gameplay/GormCorpse.cs)). Wohin, steht im Tick seines Todes einmal fest, solange das Tor noch zu ist; Beute und Darstellung benutzen denselben Wert ([Gorm.Corpse.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.Corpse.cs)). Stirbt er genau dort, wo die Treppe aufsteigt, wächst sie durch ihn hindurch.

## Ungeprüft

- Körperformen von Gorm im Einzelnen ([BodySizes.cs](../../src/SilverAndAsh.Core/BodySizes.cs)).
- Seine Angriffe im Bild (Haltungen und Effekte, etwa beim Brüllen).
- Bossraum-Tür und -Einzug (`balance:doors.bossOpenTime` u. a.).
- Wirkung der Schlagfolge im Verhältnis zu Ausweichen und Ducken in Zahlen.
