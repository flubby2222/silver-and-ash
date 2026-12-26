# Gegner

Die Gegner im Spiel, wie sie sich heute verhalten und wie sie aussehen. Gorm hat eine eigene Seite: [Gorm](gorm.md). Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json), ohne Zahl; Trefferwirkungen in [Trefferzustände](trefferzustaende.md) und [Statuseffekte](statuseffekte.md), die Lebensbalken im Einzelnen auf der Seite [HUD](hud.md).

Gelesen wurden die Zustandsabläufe in [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs), [Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs), [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs) und [CryptWarden.Ring.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.Ring.cs), [EnemyVariants.cs](../../src/SilverAndAsh.Core/Gameplay/EnemyVariants.cs), das Anlegen der Figuren in [WorldBuilder.cs](../../src/SilverAndAsh.Core/Gameplay/WorldBuilder.cs) und die genannten Darstellungs-Dateien. Stand der Prüfung 2026-12-14 (Verhalten), 2026-12-24 (Klassen, Ring, Darstellung).

## Gemeinsam (ist so)

- Ein Gegner wartet (`Lurking`), bis er einen lebenden Spieler sieht oder getroffen wird; ein Treffer weckt ihn auch, wenn er den Angreifer nie gesehen hat (`_alerted`, gesetzt in `TakeDamage`). Sichtweite: `balance:ghoul.sightRange`, `balance:bat.sightRange`, `balance:cryptWarden.sightRange`; sie reicht weiter als der Blick eines Spielers durch den Nebel (`CameraFrame.FogEnd`), damit kein sichtbarer Gegner untätig herumsteht (#1573). Ghul und Gruftwächter messen sie entlang des Bodens, brauchen aber freie Sicht ([EnemySteering.CanSee](../../src/SilverAndAsh.Core/Gameplay/EnemySteering.cs); die Messung selbst: ungeprüft).
- Stirbt der angepeilte Spieler, kehrt der Gegner in den Wartezustand zurück (der Gruftwächter erst nach seiner Erholung).
- Betäubt (Stun) stehen Ghul und Gruftwächter still; ein Ausholen wird abgebrochen. Bei der Fledermaus werden Kreischen und Sturzflug abgebrochen (siehe [Trefferzustände](trefferzustaende.md)). Ein Taumeln hält jeden Gegner nur kurz an, ein begonnener Angriff läuft weiter. Grabeskälte (GraveChill) verlangsamt den Ghul und den Gruftwächter; bei der Fledermaus bremst sie nur Kreisen und Steigen, nicht den Sturzflug (siehe unten).
- Rückstoß: Ghul, Fledermaus, Armbrust-Skelett und Ghul-Variante haben einen Faktor (`balance:ghoul.knockbackFactor`, `balance:bat.knockbackFactor`, `balance:crossbowSkeleton.knockbackFactor`, `balance:variants.ghoul.knockbackFactor`). Gruftwächter und Gorm haben keinen (`Knockback => null` in [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Leichen bleiben `corpseTime` Sekunden liegen (`balance:ghoul.corpseTime`, `balance:bat.corpseTime`, `balance:cryptWarden.corpseTime`). Der tote Gruftwächter geht im Bild in die Knie, hängt an seinem Stab und fällt am Ende der Liegezeit in Rasterpunkten auseinander ([CryptWardenDeathLook.cs](../../src/SilverAndAsh.Core/Presentation/CryptWardenDeathLook.cs)).
- Erfahrung beim Tod: `balance:experience.ghoul`, `.bat`, `.crossbowSkeleton`, `.cryptWarden` (Näheres in [Beute und Boni](beute.md)).

## Klassen (ist so)

Jeder Gegner hat eine Klasse ([EnemyClass.cs](../../src/SilverAndAsh.Core/Gameplay/EnemyClass.cs)): Ghul und Fledermaus `Normal`, Ghul-Variante und Armbrust-Skelett `Elite`, Gruftwächter `ElitePlus`, Gorm `Boss`. Die Klasse bestimmt den **Lebensbalken** ([HUD](hud.md)), nicht den Kampf.

Die **Gewichtsklasse** (leicht, schwer, Boss) sagt, wie lange ein Gegner taumelt und wie lange er danach sicher ist; welcher Gegner welche hat, steht als Tabelle in [WeightClass.cs](../../src/SilverAndAsh.Core/Gameplay/WeightClass.cs) (siehe [Trefferzustände](trefferzustaende.md)). Mit der Klasse des Lebensbalkens hat sie nichts zu tun. Wie weit ein Gegner fliegt, entscheidet weiter nur sein Rückstoß-Faktor; "leicht" und "schwer" im Text von [docs/balancing.md](../balancing.md) heißt bis Issue #1086 Faktor über oder unter 1.

## Ghul (ist so)

- Abfolge ([Ghoul.Tick](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)): warten, laufen (`Chasing`, mit Wegsuche alle `balance:ghoul.repathTime` Sekunden und sobald das Ziel die Zelle wechselt, `EnemySteering.NextWaypoint`), bei Abstand höchstens `balance:ghoul.attackReach` zum Ziel ausholen (`WindingUp`, Dauer `balance:ghoul.windUpTime`), zuschlagen, ruhen (`balance:ghoul.recoverTime`), dann erneut. Die Richtung des Schlags wird beim Beginn des Ausholens festgelegt: Wer sich seitlich oder zurück bewegt, entgeht ihm.
- Der Schlag trifft, wenn der Spieler im Moment des Zuschlagens höchstens `balance:ghoul.hitReach` entfernt ist, in einem Winkel bis `balance:ghoul.attackHalfAngle` seitlich der Blickrichtung steht, in Sicht ist und auf etwa gleicher Höhe (weniger als Körperhöhe Höhenunterschied) steht. Schaden: `balance:ghoul.attackDamage`.
- Geschwindigkeit `balance:ghoul.speed`, Leben `balance:ghoul.maxHealth`.
- Zonen: Kopf oder Körper; der Kopf ist der Bereich vorn oben ([Ghoul.ZoneAt](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)).

### Wie er aussieht (nur Darstellung)

- **Kriechen:** Er läuft nicht aufrecht, sondern kriecht tief auf Händen und Zehen; die Hände bleiben stehen, solange sie tragen ([GhoulPose.cs](../../src/SilverAndAsh.Core/Presentation/GhoulPose.cs), [GhoulGait.cs](../../src/SilverAndAsh.Core/Presentation/GhoulGait.cs)).
- **Hieb und Erholung:** Er hebt die Arme (oben nach etwa fünf Sechsteln des Ausholens), schlägt herunter und trifft den Boden in dem Tick, in dem der Schaden fällt; dann liegt er während der Ruhe offen und setzt die Hände wieder auf ([GhoulStrike.cs](../../src/SilverAndAsh.Core/Presentation/GhoulStrike.cs)). Bricht die Haltung ab (Betäubung, das Opfer stirbt), gleitet sie in die neue ([GhoulStrikes.cs](../../src/SilverAndAsh.Core/Presentation/GhoulStrikes.cs)).
- **Drei Tode:** Er greift noch nach vorn und fällt auf den Bauch, oder er kippt auf die Seite, oder er richtet den Kopf auf und sackt nach vorn. Nie dreimal derselbe hintereinander ([GhoulDeathChoice.cs](../../src/SilverAndAsh.Core/Presentation/GhoulDeathChoice.cs), [GhoulDeathStyle.cs](../../src/SilverAndAsh.Core/Presentation/GhoulDeathStyle.cs)). Die Leiche wird im Bild von Wänden, Bosstor und Gegenständen weggeschoben, höchstens etwa 1,2 m ([GhoulDeathPlace.cs](../../src/SilverAndAsh.Core/Presentation/GhoulDeathPlace.cs)). Das gilt für die Modelle; ohne ihre Falltabelle sinkt der Platzhalter ([GhoulViews.cs](../../src/SilverAndAsh.Game/Rendering/GhoulViews.cs)).

### Ghul-Variante

Ein Teil der Ghule ist stärker: größer (`balance:variants.ghoul.sizeFactor`, `.bodyFactor`), mehr Leben (`.healthFactor`), mehr Schaden (`.damageFactor`), längere Reichweite (`.reachFactor`), kleinerer Rückstoß, höhere Schlüsselchance (`.keyChance`). Ob ein Ghul eine Variante ist, wird beim Anlegen der Welt gewürfelt, mit einem eigenen Zufallsstrom aus dem Seed: Die Chance wächst mit der Entfernung des Raums vom Startraum (`balance:variants.ghoul.minDistance`, `.chance`, `.chancePerStep`, `.maxChance`; [EnemyVariants.ChanceAt](../../src/SilverAndAsh.Core/Gameplay/EnemyVariants.cs)); im Startraum und in näheren Räumen als `minDistance` gibt es keine.

## Fledermaus (ist so)

- Zustände: `Lurking`, `Circling`, `Screeching`, `Diving`, `Rising` ([Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs)).
- Kreisen: um den Spieler auf einem eigenen Radius zwischen `balance:bat.circleRadiusMin` und `.circleRadiusMax`, Geschwindigkeit `circleSpeed`, höchstens `flySpeed`; die Richtung wechselt nach zufälliger Zeit (`turnRoundMin`..`turnRoundMax`) und wenn sie länger an einer Wand hängt; die Höhe schwankt zwischen `circleHeightMin` und `circleHeightMax` (`bobTime`). Ohne freie Linie zum Spieler folgt sie einem Pfad.
- Spucken: Etwa alle `balance:bat.spitInterval` Sekunden schießt sie, solange sie den Spieler sieht, ein Blutgeschoss; vorher eine Warnung von `spitWindUpTime`. Gezielt wird `balance:bat.spitAimBelowEyes` unter die Augen des Spielers. Das Geschoss selbst: `balance:bloodBolt.speed`, `.damage`, `.radius`, `.lifeTime`. Wie es fliegt und trifft (`GameWorld`, Aufruf bei `BatSpat`): ungeprüft.
- **Warnung im Bild:** Während der Warnung schlägt sie sich in ihre Flügel wie in einen Umhang (schmal und hoch), hebt darin den Kopf und reißt ihn mit dem Schuss weit auf. Bricht die Warnung ab (Betäubung, Tod, Kreischen oder Sturzflug), gleitet die Haltung in die neue ([BatCloakPose.cs](../../src/SilverAndAsh.Core/Presentation/BatCloakPose.cs), [BatMotion.cs](../../src/SilverAndAsh.Core/Presentation/BatMotion.cs)). Nur Darstellung.
- Sturzflug: Alle `balance:bat.diveInterval` Sekunden (nicht gleichzeitig mit einem Spucken und nur, solange sie das Ziel sieht, `Bat.CanSee`) kreischt sie `screechTime` und fliegt dann mit `diveSpeed` auf die Stelle, an der der Spieler beim Kreischen stand (Mitte des Körpers; sie zielt nicht nach). Berührt sie unterwegs einen Spieler, beißt sie (`biteDamage`) und steigt; erreicht sie das Ziel oder stößt an Stein, steigt sie ohne Biss (`BatDiveMissed`). Steigen mit `climbSpeed`.
- Grabeskälte bremst Kreisen und Steigen; der Sturzflug selbst wird nach dem gelesenen Code nicht gebremst (`Dive` benutzt `diveSpeed` ohne `GraveChill.Pace`).

## Gruftwächter (ist so)

- Er geht nur voran (`Advancing`, Geschwindigkeit `balance:cryptWarden.speed`) und holt aus, sobald das Ziel höchstens `balance:cryptWarden.attackReach` entfernt ist (`WindingUp`, immer gleich lang: `windUpTime`); Schlag in einem weiten Bogen (`swingHalfAngle` seitlich, Reichweite `hitReach`, Schaden `swingDamage`), danach Ruhe `recoverTime`, die Zeit zum Zurückschlagen.
- **Lichtring (zweiter Angriff):** Er pflanzt seinen Stab auf, der Ring kündigt sich lange an (`balance:cryptWarden.ringWindUpTime`, immer gleich) und geht dann über den Radius `balance:cryptWarden.ringRadius` aus. Jeder lebende Spieler darin, den er sieht und der nicht höher als `balance:cryptWarden.ringHeight` über ihm ist (ein Sprung rettet), bekommt `balance:cryptWarden.ringDamage`. Jeder andere lebende, aufgetauchte Gegner darin, den er sieht, bekommt `balance:cryptWarden.ringHeal` Leben zurück, nie über das Höchste; Gorm nicht, er selbst auch nicht. Danach die gleiche Ruhe wie nach dem Schlag.
- **Wann der Ring kommt:** Das Ziel ist höchstens `balance:cryptWarden.ringTriggerRange` entfernt, und seit dem letzten Ring (oder dem Aufwachen) sind `balance:cryptWarden.ringInterval` Sekunden vergangen; steht ein verletzter Gegner im Ring, reicht `balance:cryptWarden.ringIntervalHurtAllies`. Er hat Vorrang vor dem Schlag. Betäubung, Tod oder der Tod seines Ziels während der Ankündigung heißt: kein Ring (stirbt er selbst, flackert der angekündigte Kreis im Bild kurz aus, ohne zu schaden).
- Schutz: Von vorn (innerhalb `frontHalfAngle` seitlich seiner Blickrichtung) kommt von einem Treffer nur der Anteil `balance:cryptWarden.frontDamageFactor` durch, mindestens 1 Punkt; von der Seite und von hinten der volle Schaden ([CryptWarden.DamageFactorFrom](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), `GuardBonus` in [Damage.cs](../../src/SilverAndAsh.Core/Gameplay/Damage.cs)). Er hat keine Kopfzone.
- **Im Bild:** Beim Ausholen leuchtet das Auge rot, der Schlag ist ein seitlicher Schwung mit der Laterne ([CryptWardenSwing.cs](../../src/SilverAndAsh.Core/Presentation/CryptWardenSwing.cs)). Ein Waffentreffer lässt ihn kurz aufblitzen und zurückzucken, Brandschaden nicht ([CryptWardenReactions](../../src/SilverAndAsh.Core/Presentation/CryptWardenReactions.cs)). Die Ankündigung des Rings ist ein gestrichelter Kreis am Boden, der heller wird ([CryptWardenRingMarker.cs](../../src/SilverAndAsh.Game/Rendering/CryptWardenRingMarker.cs)); beim Auslösen läuft eine Lichtwelle bis an den Rand. Ansage, Auslösen und Heilen haben eigene Klänge (die Ansage endet, wenn der Ring abbricht), und über jedem Gegner, der wirklich Leben bekommt, steigen Heilzeichen auf ([CryptWardenHealSigns.cs](../../src/SilverAndAsh.Core/Presentation/CryptWardenHealSigns.cs)).
- **Tod:** Seine Beute fällt erst 38 Ticks nach dem Tod (`GameWorld.WardenLootDelayTicks`) vom Gürtel und liegt neben ihm, nicht unter ihm; vorher ist sie nicht da ([CryptWardenLootPlacement.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWardenLootPlacement.cs)). An Wand oder Säule rutscht der fallende Körper so weit ab, dass nichts im Stein steckt (nur im Bild).
- Leben `balance:cryptWarden.maxHealth`. Er erscheint laut Kommentar in balance.json nur in den Räumen kurz vor Gorm (`balance:difficulty.cryptWardenRoomsBeforeBoss`; wie das Level das umsetzt: ungeprüft, siehe [Level und Räume](level.md)).

## Armbrust-Skelett (ist so)

Der Schütze unter den Gegnern (#334): Es hält Abstand, schießt langsame Bolzen und läuft weg, wenn ein Spieler näher kommt ([CrossbowSkeleton.cs](../../src/SilverAndAsh.Core/Gameplay/CrossbowSkeleton.cs)). Klasse `Elite`: goldener Balken mit blauem Stein, wie die Ghul-Variante (Urteil vom 2026-12-25: „es sollte elite sein.“).

- **Abstand:** Sieht es einen lebenden Spieler näher als `balance:crossbowSkeleton.evadeRange`, weicht es aus (`Evading`, `evadeSpeed`), bis alle, die es sieht, mindestens `evadeEndRange` weit weg sind. In dieser Zeit greift es nicht an und spannt nicht weiter; ein begonnener Schuss wird abgebrochen (`BreakingOff`). Mit mehreren Spielern sucht es einen Weg weg von allen ([EscapeRoute.cs](../../src/SilverAndAsh.Core/Gameplay/EscapeRoute.cs)). Gibt es keinen, bleibt es mit dem Rücken zur Wand stehen (`Cornered`) und schießt auch dann nicht: In kleinen Räumen ist es damit leichte Beute.
- **Schuss:** Es spannt und zielt immer gleich lang (`windUpTime`), schießt, erholt sich (`recoverTime`) und wartet (`pauseTime`). Steht der Spieler weiter weg als `approachRange` oder außer Sicht, geht es bis `standRange` heran (`walkSpeed`). In den letzten 20 Ticks folgt es dem Ziel mit der Waffe.
- **Bolzen:** `boltSpeed`, `boltDamage`, `boltRadius`, `boltLifeTime`. Er trifft nur Spieler, bleibt in Wänden und geschlossenen Türen stecken und fliegt durch andere Gegner hindurch ([GameWorld.Skeletons.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Skeletons.cs)).
- **Treffer:** Der Schädel ist die Kopfzone. Ein Treffer unterbricht das Laden nicht (vorläufig); Betäubung bricht es ab, im Rückstoß (`knockbackFactor`) wartet es. Im Taumeln (Gewichtsklasse schwer) steht es, geht und flieht nicht und fängt nicht an zu spannen; ein begonnenes Spannen läuft weiter.
- **Im Bild:** Es setzt den Fuß in den Bügel, zieht die Sehne, legt den Bolzen ein, hebt die Armbrust und zielt; kein rotes Leuchten. Auf der Flucht läuft es gebückt und blickt über die Schulter zurück. Tot fällt es in seine Knochen auseinander, sie liegen `corpseTime` ([CrossbowSkeletonMotion.cs](../../src/SilverAndAsh.Core/Presentation/CrossbowSkeletonMotion.cs), [CrossbowSkeletonEnemyViews.cs](../../src/SilverAndAsh.Game/Rendering/CrossbowSkeletonEnemyViews.cs)). Klänge fehlen noch (#1553).
- Leben `balance:crossbowSkeleton.maxHealth`. Es erscheint ab den mittleren Kampfräumen (`balance:difficulty.crossbowSkeletonFromShare`, `.crossbowSkeletonWeight`, `.crossbowSkeletonCost`), höchstens `.maxCrossbowSkeletonsPerRoom` je Raum ([EnemyPlacement.cs](../../src/SilverAndAsh.Core/World/EnemyPlacement.cs)).

## Trainingspuppe

[TrainingDummy.cs](../../src/SilverAndAsh.Core/Gameplay/TrainingDummy.cs) und `balance:dummy.*` gehören zur Prüfstrecke und zu Testwelten ([docs/pruefstrecke.md](../pruefstrecke.md)); ob sie in einem normalen Lauf vorkommt: ungeprüft.

## Auftauchen und Zahl (ist so, teilweise)

Gegner tauchen beim Betreten eines Kampfraums aus dem Boden oder von der Decke (`Emergence`, `balance:difficulty.emergeTime`; siehe [Level und Räume](level.md)). Wem ein Spieler bis dahin näher als `balance:difficulty.playerDistance` kommen könnte, der taucht in einer anderen Zelle auf; umgesetzt wird er nur, solange er noch ganz verborgen ist ([GameWorld.Rooms.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Rooms.cs)). Wie viele Gegner ein Raum bekommt, regelt ein Budget (`balance:difficulty.budgetNear`, `.budgetFar`, `.ghoulCost`, `.batCost`, `.cryptWardenCost`); die Rechnung dahinter wurde nicht gelesen (ungeprüft).

## Ungeprüft

- Trefferzonen und Körperformen der Fledermaus (`ZoneAt`, `ShotBodies`).
- Flug und Einschlag des Blutgeschosses.
- Budget, Gewichte und Platzierung der Gegner im Raum.
- Wegsuche ([EnemySteering](../../src/SilverAndAsh.Core/Gameplay/EnemySteering.cs)) im Einzelnen.
- Sturz und Leiche der Fledermaus im Bild.
