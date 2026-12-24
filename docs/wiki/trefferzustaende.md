# Trefferzustände

Was mit einem Gegner (oder dem Spieler) passiert, wenn ein Schlag trifft, abgesehen vom Schaden: betäubt, zurückgeschleudert, herangezogen, ins Taumeln gebracht. Der Entwurf dazu steht in [docs/design/trefferzustaende.md](../design/trefferzustaende.md); diese Seite beschreibt, wie es **heute im Spiel** ist, und trennt davon streng, was nur **geplant** ist.

Stand der Prüfung: 2026-12-14, `main` bei `fe75387f`; Hit-Stop und Kamerawackeln 2026-12-24. Schreibweise: Werte stehen mit ihrem Schlüssel in [assets/balance.json](../../assets/balance.json) (`balance:…`), nicht mit Zahl; die Zahl ändert sich beim Balancing. Wo eine Zahl steht, ist sie der Stand vom genannten Tag.

## Überblick

| Zustand | Im Spiel? | Auslöser | Wirkt auf |
| --- | --- | --- | --- |
| Stun (Betäubung) | ja | zufälliger Waffeneffekt | Ghul, Fledermaus, Gruftwächter; Gorm nur als kurzes Taumeln |
| Zurückschleudern | ja | Keule (Aufladung zählt) | Ghul, Fledermaus, Ghul-Variante; nicht Gorm, nicht Gruftwächter |
| Heranziehen | ja | Peitsche | wie Zurückschleudern (gleiche Klasse `Knockback`) |
| Spieler wird herangezogen | ja | Gorms Haken | Spieler |
| Taumeln durch Aufladung | **nein, geplant** | Schlag mit Aufladung | alle Gegner (Plan) |
| Konter | **nein, geplant** | Taumeln beim Ausholen | alle Gegner außer Gorm (Plan) |
| Wandschaden beim Schleudern | **nein, geplant** | Aufprall | zurückgeschleuderte Gegner (Plan) |

## Heute im Spiel

### Stun (Betäubung)

- Stun ist ein Statuseffekt (`StatusKind.Stun`) und einer von fünf Effekten, die eine gefundene Waffe tragen kann: [WeaponEffects.cs](../../src/SilverAndAsh.Core/Gameplay/WeaponEffects.cs) (Liste `Choosable`). Die Startwaffen tragen nie einen Effekt.
- Anteil der gefundenen Waffen mit Effekt: `balance:statusEffects.weaponShare` (Stand: 0.3). Die Chance je Treffer hängt von der Güte der Waffe ab: `balance:statusEffects.weaponHitChance.common`, `.rare`, `.epic`, `.legendary`, `.vampiric` (Stand: 0.1, 0.15, 0.2, 0.225 vorläufig, 0.25). Beide Würfe laufen mit eigenen Zufallsströmen aus dem Seed der Welt (`WeaponEffects.RollFind`, `RollHit`).
- Ein Nahkampfschlag ruft zuerst Schaden, dann Zurückschleudern und Heranziehen auf, danach würfelt er den Waffeneffekt für jeden getroffenen, noch lebenden Gegner einzeln (`SetOffWeaponEffect`, `SetOffForEachHit`; trifft ein Schwung drei Ghule, wird dreimal gewürfelt; bei mehreren Treffern auf denselben Gegner, etwa Schrot, wird je Treffer gewürfelt und der Effekt höchstens einmal gesetzt; `Leech` würfelt auch für getötete Gegner): `StrikeWithMelee` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs).
- Dauer: `balance:statusEffects.stun.seconds` (Stand: 0.5 s, höchstens 5). Trifft Stun einen Gegner, der schon betäubt ist, bleibt die längere der beiden Restzeiten ([StatusEffects.cs](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs)); sie addiert sich nicht.
- Betäubte Gegner stehen still und greifen nicht an:
  - Ghul: ein Ausholen wird abgebrochen (`BeStunned`), der Ghul läuft danach wieder los: [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs).
  - Fledermaus: Spucken, Kreischen und Sturzflug werden abgebrochen: [Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs).
  - Gruftwächter: ein Ausholen wird abgebrochen: [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs).
- Ob Stun auch tote Gegner, den Egel-Effekt (`Leech`) oder Immune trifft, regelt `ApplyStatus` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs): tote Gegner, `Leech` und eine Dauer von 0 (Gorm in der Immunität nach dem Taumeln) bekommen keinen Effekt.
- Darstellung: drei Funken in Plus-Form über dem Gegner ([StunLook.cs](../../src/SilverAndAsh.Core/Presentation/StunLook.cs), gezeichnet in [StatusView.cs](../../src/SilverAndAsh.Game/Rendering/StatusView.cs)).

### Gorm: kurzes Taumeln statt Stun

Gorm reagiert auf Stun anders ([GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs), `StatusTicksOn` ruft `Stun.LandOnGorm`; [Stun.cs](../../src/SilverAndAsh.Core/Gameplay/Stun.cs)):

- Er bleibt nur `balance:statusEffects.stun.gormStaggerSeconds` stehen (Stand: 0.2 s) und beginnt in der Zeit keinen neuen Angriff; ein schon begonnenes Ausholen, ein Angriff und eine Pause laufen weiter, als wäre nichts geschehen (`WalkUnlessStaggering` in [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Danach ist er `balance:statusEffects.stun.gormImmuneSeconds` lang immun gegen neue Betäubung (Stand: 5 s).
- Er hat kein Zurückschleudern (`Knockback => null` in [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).

Das ist das einzige Taumeln im Spiel. Ein Taumeln als eigener Zustand für alle Gegner gibt es noch nicht.

### Zurückschleudern

- Klasse `Knockback` ([Knockback.cs](../../src/SilverAndAsh.Core/Gameplay/Knockback.cs)): Der Gegner gleitet vom Angreifer weg (Richtung vom Angreifer zum Gegner, `KnockBack` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)) und tut währenddessen nichts anderes. Ein Ausholen des Ghuls wartet währenddessen nur und wird nicht abgebrochen ([Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)).
- Die Strecke ist die der Waffe mal ein Faktor je Gegner. Nur die Keule schleudert: `balance:club.knockback` (ohne Aufladung) und `balance:club.chargedKnockback` (voll aufgeladen), Dauer `balance:club.knockbackTime`; dazwischen wird nach Aufladung linear gemischt (`KnockbackAt` in [Balance.cs](../../src/SilverAndAsh.Core/Balance.cs)). Stand: 1.5 m, 6 m, 0.25 s. Klinge und Jagdaxt haben 0 (`balance:blade.knockback`, `balance:huntersAxe.knockback`), die Peitsche schleudert nicht, sondern zieht heran.
- Faktor je Gegner: `balance:ghoul.knockbackFactor` (Stand: 1), `balance:bat.knockbackFactor` (Stand: 1.5, die Fledermaus fliegt weiter), `balance:variants.ghoul.knockbackFactor` (Stand: 0.25, die schwere Ghul-Variante). Der Faktor der Variante wird mit dem des Ghuls malgenommen (1 mal 0.25; [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)); ändert sich der Ghul-Faktor, ändert sich auch der der Variante.
- Ohne Zurückschleudern (`Knockback => null`): Gorm ([Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)) und Gruftwächter ([CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs)).
- Die Spielwelt ruft es aus `StrikeWithMelee` heraus auf (`KnockBack` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)).

### Heranziehen (Peitsche)

Die Peitsche zieht Gegner (ohne den Faktor je Gegner: die schwere Variante wird voll herangezogen, `PullIn` nutzt `Knockback.Start`, nicht `Blow`) bis `balance:whip.pullTo` vor den Schwinger (Stand: 1.5 m; wer näher steht, bleibt), in `balance:whip.knockbackTime` (Stand: 0.3 s). Dieselbe Klasse `Knockback` trägt die Bewegung; der Weg wird in `PullIn` und `PullPath` berechnet ([GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)), das Ereignis heißt `MeleePulled` (Klang: [SoundCues.cs](../../src/SilverAndAsh.Core/Audio/SoundCues.cs)).

### Spieler wird gezogen und Gorms Zustände

- Gorms Haken zieht den Spieler auf einen Punkt `balance:gorm.pullDistance` vor Gorm (Stand: 3 m; kein Zugweg: wer 12 m entfernt steht, wird 9 m weit gezogen, wer 2 m entfernt steht, 1 m weggeschoben) innerhalb von `balance:gorm.pullTime` (Stand: 0.4 s), ohne Kontrolle; `IsPulled` in [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs), ausgelöst in `FlyHook` ([Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Brüllen mit dem Drop der Bossmusik, 16 s Riser nach der Schwelle `balance:music.tensionHealth` (Stand: 0.67), `balance:gorm.roarTime` (Stand: 2.0 s, kein Angriff währenddessen).
- Keule steckt: nach dem Hammerschlag, dessen Schockwelle niemanden traf (`_waveHit` in [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)), `balance:gorm.stuckTime` (Stand: 2 s) mit `balance:gorm.stuckDamageMultiplier` (Stand: 2) fachem Schaden.
- Übungspuppe: liegt nach dem Treffer `balance:dummy.downTime` am Boden (Stand: 3 s), [TrainingDummy.cs](../../src/SilverAndAsh.Core/Gameplay/TrainingDummy.cs).
- Gruftwächter: ein Treffer von vorn macht nur den Bruchteil `balance:cryptWarden.frontDamageFactor` (Stand: 0.1), "vorn" ist `balance:cryptWarden.frontHalfAngle` Grad zur Seite (Stand: 60). Das ist Schadensminderung, kein Trefferzustand, steht hier nur wegen der Verwechslung mit Standfestigkeit.

### Klingen-Parade ist etwas anderes

Das Ausrüstungsstück Parry Shield (im Code `BladeParry`, Issue #196) löst keinen Trefferzustand aus: Ein Schwung mit ihm zerschlägt Blutbolzen im Kegel der Waffe ([ItemEffects.cs](../../src/SilverAndAsh.Core/Gameplay/ItemEffects.cs)). Es hat mit der geplanten Parade/dem Konter nichts zu tun.

### Nur Darstellung: Hit-Stop

Bei einem Nahkampftreffer (Klinge, Keule, Jagdaxt, Peitsche; nicht bei Fernwaffen, `HitStopSettings.IsMelee`) hält das Bild kurz an: die Waffe, beim Ghul Haltung und Platz, beim Gruftwächter seine Zuck-Reaktion. Das ist nur Darstellung, die Spielzeit läuft weiter: [HitStop.cs](../../src/SilverAndAsh.Core/Presentation/HitStop.cs). Die Zeiten (`HitStopSettings`) stehen im Code, nicht in `balance.json`; ob sie später in `balance.json` wandern sollen, ist nicht entschieden (ungeprüft: kein Beleg dafür oder dagegen).

### Nur Darstellung: Kamerawackeln nach Trefferklasse

Jeder Treffer, den ein Spieler landet (`TargetHitBy`, auch Fernwaffen) oder erleidet (`PlayerHit`), lässt die Kamera dieses Spielers kurz wackeln und abklingen: [HitShake.cs](../../src/SilverAndAsh.Core/Presentation/HitShake.cs) (Issue #1021, alle Werte vorläufig). Die Einteilung ist dieselbe wie beim Hit-Stop: schwer sind Keule, Jagdaxt und voll aufgeladene Schläge (`HitStopSettings.IsHeavy`); ein erlittener Treffer ist schwer ab `heavyDamage` Schaden. Der Schlag einer Nahkampfwaffe wackelt erst, wenn er sein Ziel erreicht (wie der Hit-Stop). Die Werte stehen in `balance.json` unter `hitShake` (Drehung der Kamera in Bogenmaß, Dauer in Sekunden):

| Treffer | leicht | schwer |
|---|---|---|
| ausgeteilt | 0,012 rad, 0,12 s | 0,024 rad, 0,2 s |
| erlitten | 0,005 rad, 0,12 s | 0,01 rad, 0,2 s |

Erlittene Treffer wackeln viel schwächer als ausgeteilte, weil es dort besonders stört. Die Einstellung „Camera shake“ (0 bis 100 %, `cameraShake` in `settings.json`) skaliert das Wackeln der Treffer, das Beben von Gorms Brüllen und das Beben, wenn ein fallender Stein aufschlägt oder eine rissige Wand bricht ([CameraShake.cs](../../src/SilverAndAsh.Core/Presentation/CameraShake.cs), [GroundQuake.cs](../../src/SilverAndAsh.Core/Presentation/GroundQuake.cs)); bei 0 steht die Kamera still. Gedreht wird nur die Blickrichtung beim Zeichnen: Zielen, Trefferprüfung und Simulation kennen das Wackeln nicht. Das Ruckeln der Kamera bei einem erlittenen Treffer in `DamageFeedback` (feste 0,035 rad) ist dafür weggefallen.

### Nur Darstellung: Zittern der großen Gegner

Gorm und der starke Ghul beben bei jedem Waffentreffer (`TargetHitBy`, die ganze Figur springt kurz zur Seite und klingt ab, am Anfang dazu ein kleiner Ruck nach hinten): [EnemyTremble.cs](../../src/SilverAndAsh.Core/Presentation/EnemyTremble.cs) (Issue #1529, Werte vorläufig). Position und Trefferkörper bleiben, wo sie sind. Lebensbalken, Statuszeichen, Flammen und Reif auf dem Gegner wandern mit, die Frostscheibe am Boden nicht ([TrembleOverlays.cs](../../src/SilverAndAsh.Core/Presentation/TrembleOverlays.cs)). Die Werte stehen in `balance.json` unter `tremble` (Dauer in Ticks, Ausschlag zur Seite in Metern; 0 schaltet ab):

| Treffer | Dauer | starker Ghul | Gorm |
|---|---|---|---|
| leicht | 14 Ticks | 7 cm | 9 cm |
| schwer (Keule, Jagdaxt, voll aufgeladen, Gewehr) | 22 Ticks | 13 cm | 17 cm |

- Die Pulse der Reinigenden Flamme lösen kein Zittern aus; ein brennender Gegner zittert also nicht dauernd.
- Schnelle Treffer flackern nicht: ein leichtes Zittern beginnt frühestens nach 12 Ticks neu, ein schwerer Treffer unterbricht ein leichtes sofort und läuft immer aus.
- Ein Nahkampftreffer zittert erst, wenn die Waffe angekommen ist. Das Zittern läuft während des Hit-Stops weiter.
- Zusammen mit der Treffer-Reaktion des Ghuls (#1022): Die Reaktion dreht und beugt die Figur, das Zittern verschiebt sie nur. Wo die Reaktion den Treffer annimmt (lauern, verfolgen), entfällt der Ruck nach hinten, damit sich die beiden Stöße nicht addieren. Das alte Zucken entfällt beim starken Ghul.
- Der gewöhnliche Ghul, die Fledermaus und der Gruftwächter zittern nicht.

## Geplant, nicht im Spiel

Quelle: Ergebnis-Kommentar des Grillings "Cluster A (Trefferzustände)", 2026-12-14, an [Issue #1086](https://github.com/flubby2222/silver-and-ash/issues/1086). Alles vorläufig bis zum Spieltest; alle Zeiten und Strecken sollen in `balance.json` stehen und später verstellbar sein. Es ist **nichts davon im Code nachweisbar** (kein Treffer für ein Taumeln durch Aufladung, keinen Konter, keinen Wandschaden in `src/`).

- **Taumeln durch Aufladung** (Issue #1086): Die Chance ist die Aufladung des Schlags (0 % ohne, 100 % voll, linear), gewürfelt mit dem Seed im Spielzustand. Gleiche Regel für Klinge, Keule, Axt und Peitsche; Fernwaffen lösen kein Taumeln aus. Der Gegner steht kurz (vorläufig 0,2 bis 0,3 s). Danach gilt eine Schonzeit ohne neues Taumeln: 1,5 s für normale Gegner, 5 s für Gorm; in der Schonzeit gibt es auch keinen Konter. "Schonzeit" ist der geplante Begriff; was Gorm heute hat, heißt im Code Immunität (`gormImmuneSeconds`).
- **Konter** (Issue #1087, ersetzt die Parade aus Issue #1085): Wer einen Gegner beim Ausholen (rote Augen) ins Taumeln bringt, bricht den Angriff ab und schleudert ihn zurück. Strecke: ein eigener Wert für alle Nahkampfwaffen, vorläufig 3 m beim Ghul; die Gegner-Faktoren gelten; bei der voll aufgeladenen Keule gilt der größere der beiden Werte. Schwere Gegner fliegen verkürzt (vorläufig ein Viertel; Deutung der Leitung, vom Menschen mit "Stimmt so" bestätigt). Gorm taumelt nur, sein Angriff läuft weiter. Zurückschleudern allein bricht keinen Angriff ab.
- **Gegnerklassen laut Plan**: leicht (Ghul, Fledermaus): Taumeln, Stun, Zurückschleudern, Konter. Schwer (Gruftwächter, großer Ghul, Armbrust-Skelett): Taumeln, Stun, Konter, verkürztes Zurückschleudern. Boss (Gorm): nur Taumeln.
- **Wandschaden und Mitreißen** (Issue #1035): fester kleiner Schaden beim Aufprall auf Wand oder Säule; trifft der Gegner einen anderen, nehmen beide Schaden, ohne Kettenreaktion.
- **Stun bleibt** als Statuseffekt mit dem zufälligen Waffeneffekt, unverändert.
- **Reihenfolge laut Plan**: #1086, #1087, #1089 (Bild für das Taumeln), #1035, #1088 (Werte prüfen), danach ein Video.

Ungeprüft:

- Ein **Armbrust-Skelett als Gegner** gibt es im Spiel nicht. Im Code kommt es nur als Darstellung und Schaustück vor ([CrossbowSkeletonLook.cs](../../src/SilverAndAsh.Core/Presentation/CrossbowSkeletonLook.cs), [ShowroomExhibits.cs](../../src/SilverAndAsh.Core/Gameplay/ShowroomExhibits.cs)); der Gegner dazu ist Issue #334 (offen). Die Einstufung "schwer" gilt laut Leitung (Nachtrag an #1086) als Tabelleneintrag, sobald #334 gebaut ist.
- Ein "großer Ghul" als eigener Gegner: im Code ist die Ghul-Variante `variants.ghoul` mit `knockbackFactor` 0.25 belegt; ob sie der "große Ghul" des Plans ist, ist ungeprüft (Deutung der Leitung laut Nachtrag an #1086: ja; die Code-Sitzung prüft es beim Bau).
