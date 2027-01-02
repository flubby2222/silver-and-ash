# Trefferzustände

Was mit einem Gegner (oder dem Spieler) passiert, wenn ein Schlag trifft, abgesehen vom Schaden: betäubt, zurückgeschleudert, herangezogen, ins Taumeln gebracht. Der Entwurf dazu steht in [docs/design/trefferzustaende.md](../design/trefferzustaende.md); diese Seite beschreibt, wie es **heute im Spiel** ist, und trennt davon streng, was nur **geplant** ist.

Stand der Prüfung: 2026-12-14, `main` bei `fe75387f`; Hit-Stop und Kamerawackeln 2026-12-24; Taumeln und Konter 2026-12-26, Bild des Taumelns und Aufprall 2026-12-29; Konterfenster und roter Blitz 2026-12-31. Schreibweise: Werte stehen mit ihrem Schlüssel in [assets/balance.json](../../assets/balance.json) (`balance:…`), nicht mit Zahl; die Zahl ändert sich beim Balancing. Wo eine Zahl steht, ist sie der Stand vom genannten Tag.

## Überblick

| Zustand | Im Spiel? | Auslöser | Wirkt auf |
| --- | --- | --- | --- |
| Stun (Betäubung) | ja | zufälliger Waffeneffekt | Ghul, Fledermaus, Armbrust-Skelett, Gruftwächter; Gorm wird nur langsamer |
| Taumeln | ja (noch ohne Ton) | aufgeladener Nahkampfschlag, Chance = Aufladung | alle Gegner, Gorm kürzer |
| Zurückschleudern | ja | Keule (Aufladung zählt), Konter | alle Gegner außer Gorm; schwere höchstens ein Viertel, Gruftwächter und Armbrust-Skelett nur beim Konter |
| Heranziehen | ja | Peitsche | Ghul, Fledermaus, Ghul-Variante, Armbrust-Skelett; nicht Gorm, nicht Gruftwächter (gleiche Klasse `Knockback`) |
| Spieler wird herangezogen | ja | Gorms Haken | Spieler |
| Konter | ja (Blitz in den Augen, Einschlag und Zoom beim Treffer; noch ohne eigenen Ton) | aufgeladener Nahkampfschlag im kurzen Fenster vor dem Angriff | alle Gegner außer Gorm |
| Aufprall (Wand, Säule, anderer Gegner) | ja | Zurückschleudern durch Keule oder Konter | geschleuderte Gegner und wer im Weg steht |

## Heute im Spiel

### Stun (Betäubung)

- Stun ist ein Statuseffekt (`StatusKind.Stun`) und einer von fünf Effekten, die eine gefundene Waffe tragen kann: [WeaponEffects.cs](../../src/SilverAndAsh.Core/Gameplay/WeaponEffects.cs) (Liste `Choosable`). Die Startwaffen tragen nie einen Effekt.
- Anteil der gefundenen Waffen mit Effekt: `balance:statusEffects.weaponShare` (Stand: 0.3). Die Chance je Treffer hängt von der Güte der Waffe ab: `balance:statusEffects.weaponHitChance.common`, `.rare`, `.epic`, `.legendary`, `.vampiric` (Stand: 0.1, 0.15, 0.2, 0.225 vorläufig, 0.25). Beide Würfe laufen mit eigenen Zufallsströmen aus dem Seed der Welt (`WeaponEffects.RollFind`, `RollHit`).
- Ein Nahkampfschlag ruft zuerst Schaden, dann Zurückschleudern und Heranziehen auf, danach würfelt er den Waffeneffekt für jeden getroffenen, noch lebenden Gegner einzeln (`SetOffWeaponEffect`, `SetOffForEachHit`; trifft ein Schwung drei Ghule, wird dreimal gewürfelt; bei mehreren Treffern auf denselben Gegner, etwa Schrot, wird je Treffer gewürfelt und der Effekt höchstens einmal gesetzt; `Leech` würfelt auch für getötete Gegner): `StrikeWithMelee` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs).
- Dauer: `balance:statusEffects.stun.seconds` (Stand: 1.5 s, vorläufig, höchstens 5). Bei Ghul, Fledermaus, Gruftwächter und Skelett wird ein laufender Stun nie erneuert oder verlängert.
- **Schonzeit** (#1088, vorläufig): `balance:statusEffects.stun.graceSeconds` (Stand: 1.5 s, höchstens 60). So lange nach dem Ende eines Stuns nimmt ein solcher Gegner keinen neuen an ([Stun.cs](../../src/SilverAndAsh.Core/Gameplay/Stun.cs), `BeginGrace`). Treffer in dieser Zeit richten Schaden an wie sonst; gewürfelt wird weiter, der Wurf verpufft. Andere Effekte und das Taumeln sind davon nicht berührt. Gorm hat keine Schonzeit, weil der Stun ihn nur verlangsamt. Messung je Waffe in [docs/balancing.md](../balancing.md).
- Betäubte Gegner stehen still und greifen nicht an:
  - Ghul: ein Ausholen wird abgebrochen (`BeStunned`), der Ghul läuft danach wieder los: [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs).
  - Ghul-Variante: auch der Sprung wird abgebrochen, in jeder Phase; aus der Luft fällt sie zu Boden: [Ghoul.Leap.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.Leap.cs).
  - Fledermaus: Spucken, Kreischen und Sturzflug werden abgebrochen: [Bat.cs](../../src/SilverAndAsh.Core/Gameplay/Bat.cs).
  - Armbrust-Skelett: Spannen und Zielen werden abgebrochen, danach beginnt es von vorn: [CrossbowSkeleton.cs](../../src/SilverAndAsh.Core/Gameplay/CrossbowSkeleton.cs).
  - Gruftwächter: ein Ausholen wird abgebrochen: [CryptWarden.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs).
- Ob Stun auch tote Gegner, den Egel-Effekt (`Leech`) oder Immune trifft, regelt `ApplyStatus` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs): tote Gegner, `Leech` und ein Stun in der Schonzeit bekommen keinen Effekt.
- Darstellung: drei Funken in Plus-Form über dem Gegner ([StunLook.cs](../../src/SilverAndAsh.Core/Presentation/StunLook.cs), gezeichnet in [StatusView.cs](../../src/SilverAndAsh.Game/Rendering/StatusView.cs)).

### Gorm: langsamer statt stehen

Gorm bleibt vom Stun nicht stehen (Issue #1594; [GormPace.cs](../../src/SilverAndAsh.Core/Gameplay/GormPace.cs), aufgerufen in `Walk` von [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)):

- Er geht für die Dauer des Stuns um `balance:statusEffects.stun.gormSlow` langsamer (Stand: 20 %). Ausholen, Angriffe, Pausen und der Sturmangriff bleiben gleich schnell.
- Grabeskälte bremst ihn um `balance:statusEffects.graveChill.gormSlow` (Stand: 20 %). Beides zugleich addiert sich nicht, die stärkere Verlangsamung gilt.
- Er hat keine Schonzeit gegen neue Betäubung (ein neuer Treffer setzt die Zeit neu) und kein Zurückschleudern (`Knockback => null` in [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).

Kurz anhalten kann ihn nur das Taumeln.

### Taumeln (aufgeladene Schläge)

Issue #1086, alle Werte vorläufig. Regel in [Stagger.cs](../../src/SilverAndAsh.Core/Gameplay/Stagger.cs), gewürfelt in `Staggers`, begonnen in `StartStaggers` von [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs).

- **Auslöser:** ein Nahkampfschlag mit Klinge, Keule, Jagdaxt oder Peitsche. Die Chance ist die Aufladung des Schlags: 0 % ohne, 100 % voll, dazwischen linear, plus der Boon „Impact“ (nächster Punkt). Gewürfelt wird mit einem eigenen Zufallsstrom (`SeedStream.Stagger`), genau einmal je getroffenem, noch lebendem Gegner. Fernwaffen, Waffeneffekte und die Combo lösen kein Taumeln aus.
- **Boon „Impact“** (#1595, Wert vorläufig): Jede Wahl legt `balance:boons.stagger` (Stand: 3 Prozentpunkte, nach zehn Wahlen also 30 %) auf die Chance, additiv, höchstens 100 % (`StaggerChance` in [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs), ein Wert des angreifenden Spielers). Damit können auch leichte Schläge taumeln lassen; voll aufgeladene taten es schon immer. Schonzeit und Konter bleiben, wie sie sind: Die Schwelle des Konters kennt den Boon nicht.
- **Wirkung:** Der Gegner steht und beginnt nichts Neues, weder einen Angriff noch den Lichtring. Was er schon begonnen hat (Ausholen, Lichtring, Spucken, Kreischen und Sturzflug, Gorms Angriffe und Pausen), hält das Taumeln selbst nicht auf; einen angekündigten Angriff bricht der *Konter* ab (nächster Abschnitt). Die Fledermaus hängt still in der Luft, auch beim Steigen nach einem Sturzflug. Das Armbrust-Skelett geht und flieht nicht und fängt nicht an zu spannen; ein begonnenes Spannen läuft bis zum Schuss weiter. Kommt ihm ein Spieler zu nahe, nimmt es die Armbrust wie sonst herunter, rennt aber erst nach dem Taumeln los ([CrossbowSkeleton.cs](../../src/SilverAndAsh.Core/Gameplay/CrossbowSkeleton.cs)).
- **Ausnahme Sprung der Ghul-Variante (#1581):** Taumeln bricht ihn in der Ansage und im Auslauf ab. Im Flug hält es sie nicht auf: Es wartet und gilt nach der Landung in voller Länge, egal wann im Flug der Schlag kam (`IEnemy.StaggerWaits`).
- **Dauer und Schonzeit** je Gewichtsklasse. In der Schonzeit und während des Taumelns löst nichts ein neues aus, außer einem *Konter*; sie beginnt, wenn das Taumeln endet.

| Klasse | Gegner | Dauer | Schonzeit |
| --- | --- | --- | --- |
| leicht (`Light`) | Ghul, Fledermaus | `balance:stagger.light.seconds` (Stand: 0.3 s) | `balance:stagger.light.graceSeconds` (Stand: 1.5 s) |
| schwer (`Heavy`) | Ghul-Variante (der „große Ghul“), Armbrust-Skelett, Gruftwächter | `balance:stagger.heavy.seconds` (Stand: 0.3 s) | `balance:stagger.heavy.graceSeconds` (Stand: 1.5 s) |
| Boss (`Boss`) | Gorm | `balance:stagger.boss.seconds` (Stand: 0.2 s) | `balance:stagger.boss.graceSeconds` (Stand: 5 s) |

- **Welcher Gegner welche Klasse hat,** steht in einer Tabelle: [WeightClass.cs](../../src/SilverAndAsh.Core/Gameplay/WeightClass.cs). Ein neuer Gegner ist dort eine Zeile.
- **Mit Schub oder Zug:** Schleudert die Keule den Gegner oder zieht die Peitsche ihn heran, gleitet er zuerst und steht danach die volle Dauer. Sonst wäre das Taumeln bei der Peitsche unsichtbar (ihr Zug dauert selbst 0,3 s).
- **Neben dem Stun:** Beide sind unabhängig. Ein Stun hält weiter seine volle Zeit und bricht ein Ausholen ab, auch bei einem taumelnden Gegner.
- **Ereignis:** `EnemyStaggered` (Gegner, Spieler, Waffe, Ort), einmal je Taumeln. Der Ton hängt noch nicht daran. **Bild (Issue #1089, 2026-12-29):** Ghul und starker Ghul werden herumgerissen (`GhoulStaggers`, `GhoulStaggerPose`); wie lange, wie weit und wohin, lesen sie aus `Stagger`. Holt der Ghul gerade aus oder erholt er sich von seinem Hieb, sieht man davon nichts: Sein Angriff läuft weiter. Die übrigen Gegner zeigen beim Taumeln ihre gewöhnliche Treffer-Reaktion.

### Konter (Schlag im letzten Augenblick)

Issue #1087, alle Werte vorläufig. Was einen Schlag zum Konter macht, steht in genau einer Methode: `Counters` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs). Abgebrochen wird über `BreakOffAttack` in [IEnemy.cs](../../src/SilverAndAsh.Core/Gameplay/IEnemy.cs); was danach geschieht, steht in [GameWorld.Counter.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Counter.cs).

- **Fenster:** die letzten `balance:counter.window` Sekunden (Stand: 0.4 s, #1798; bis dahin 0.3 s) vor dem angekündigten Angriff ([CounterWindow.cs](../../src/SilverAndAsh.Core/Gameplay/CounterWindow.cs)). Ist die Ankündigung kürzer, ist das Fenster so lang wie sie: Bei der Fledermaus (Spucken: 0.4 s) ist es die ganze Ankündigung. Der letzte Schlag, der zählt, kommt im selben Tick wie der Angriff. Davor und danach ist ein Treffer ein gewöhnlicher Treffer und bricht nichts ab.
- **Aufladung:** ab `balance:counter.minCharge` (Stand: die Hälfte) gelingt der Konter im Fenster immer, darunter nie. Gewürfelt wird nicht. Nur Nahkampf; Fernwaffen und die Combo kontern nicht.
- **Keine Wartezeit:** Ein Konter gelingt auch in der Schonzeit eines früheren Taumelns und mehrmals hintereinander, sobald der Gegner neu ankündigt.
- **Blitz in den Augen:** Genau wenn das Fenster öffnet, blitzt es in jedem Auge des Gegners einzeln auf, beim Gruftwächter in seinem einen ([CounterStar.cs](../../src/SilverAndAsh.Core/Presentation/CounterStar.cs) sagt wann, [CounterStarShape.cs](../../src/SilverAndAsh.Core/Presentation/CounterStarShape.cs) die Form, [EnemyEyes.cs](../../src/SilverAndAsh.Core/Presentation/EnemyEyes.cs) wo die Augen sitzen, gezeichnet von [CounterStarView.cs](../../src/SilverAndAsh.Game/Rendering/CounterStarView.cs)). Der Blitz ist ganz rot (#1798): Kern und Rand aus der Reihe Blutrot der Hauptpalette, der Kern ein helleres Rot. Er dauert unabhängig von der Länge des Fensters gleich lang (10 Ticks, eine sechstel Sekunde); danach bleibt nur ein Punkt je Auge, bis das Fenster schließt. Bild und Regel fragen dasselbe `CounterWindow` ab. Ältere Fassungen: rotes Leuchten ([Archiv](../../design/archiv/code/konter-augen-1087/LIESMICH.md)), ein großer Stern ([Archiv](../../design/archiv/code/konter-stern-1087/LIESMICH.md)).
- **Bild des Treffers:** In dem Tick, in dem die Waffe ankommt (`CounterLanded`), leuchtet der Gegner auf, am Treffpunkt sitzt ein kleiner Einschlag mit acht Funken in Silber und Gold ([CounterSparks.cs](../../src/SilverAndAsh.Core/Presentation/CounterSparks.cs)), und die Kamera des Spielers, der gekontert hat, zoomt kurz hinein: 12 % größer, 0,05 s auf, 0,07 s halten, 0,28 s zurück ([CounterZoom.cs](../../src/SilverAndAsh.Core/Presentation/CounterZoom.cs)). Alles auch, wenn der Konter den Gegner tötet. Das Aufleuchten wartet beim Konter mit jeder Waffe auf ihr Ankommen, bei gewöhnlichen Treffern nur mit Jagdaxt und Silberklinge. Der Zoom ist nur Darstellung: Zielen und Trefferprüfung kennen ihn nicht, und die Waffe in der Hand bleibt gleich groß. Die Einstellung „Camera shake“ regelt ihn mit; bei 0 gibt es keinen Zoom, Aufleuchten und Einschlag bleiben.
- **Wirkung:** Das Loslassen entscheidet: In diesem Tick bricht der Angriff ab und kommt nicht mehr. Der Gegner steht, bis die Waffe im Bild ankommt (`SwingTiming`, dieselbe Quelle wie im Bild; Stand: Keule 4, Jagdaxt 8, Silberklinge 9, Peitsche 15 Ticks). Bis dahin verletzen ihn andere Treffer, verschieben ihn aber nicht; stirbt er vorher an etwas anderem, fliegt er nicht, und `CounterLanded` entfällt. Dann fliegt er vom Angreifer weg und taumelt nach der Landung seine volle Zeit. Danach kündigt er neu an, mit voller Vorwarnzeit.

| Gegner | Was abbricht | Flug (Stand) |
| --- | --- | --- |
| Ghul | Ausholen | 3 m |
| Ghul-Variante | Ausholen und Sprung; in der Luft gekontert, fällt sie erst und wird dann geschleudert | 0.75 m |
| Fledermaus | die Ankündigung des Spuckens; Kreischen und Sturzflug laufen weiter und zeigen keinen Blitz (vorläufig) | 4.5 m |
| Armbrust-Skelett | Spannen und Zielen (`CrossbowSkeletonBrokeOff`) | 0.75 m, mit der voll aufgeladenen Keule 1.5 m |
| Gruftwächter | Ausholen, Lichtring (`CryptWardenRingBroken`) und Ruf (`CryptWardenSummonBroken`) | 0.75 m, mit der voll aufgeladenen Keule 1.5 m |
| Gorm | nichts: Er taumelt nur, sein Angriff läuft weiter, kein Blitz | keiner |

- **Weite:** `balance:counter.knockback` (Stand: 3 m) in `balance:counter.knockbackTime` (Stand: 0.25 s), für alle Nahkampfwaffen gleich, mal Faktor des Gegners. Stößt die Waffe selbst weiter (die voll aufgeladene Keule: 6 m), gilt ihr Wert mit ihrer Dauer; beides addiert sich nicht. Wände halten den Flug auf.
- **Peitsche:** Beim Konter schleudert sie den Gegner erst weg und zieht ihn heran, sobald der Flug vorbei ist (`PullTheHurled`); `MeleePulled` kommt dann erst in diesem Tick. Wen sie sonst nicht zieht (Gruftwächter), den schleudert sie nur.
- **Tödlicher Konter:** Ob das Fenster offen ist und die Aufladung reicht, zählt vor dem Schaden. Stirbt der Gegner an diesem Schlag, kommen beide Ereignisse trotzdem: `EnemyCountered` nach Treffer und Tod, ohne `EnemyStaggered`, und `CounterLanded`, wenn die Waffe ankommt. Es gibt dann keinen Flug, kein Taumeln und kein Heranziehen.
- **Ereignisse:** `EnemyCountered` (Gegner, Spieler, Waffe, Ort) beim Loslassen, einmal je Konter, direkt nach `EnemyStaggered`. `CounterLanded` (dazu Treffpunkt und Flugrichtung) in dem Tick, in dem die Waffe ankommt und der Flug beginnt.

### Zurückschleudern

- Klasse `Knockback` ([Knockback.cs](../../src/SilverAndAsh.Core/Gameplay/Knockback.cs)): Der Gegner gleitet vom Angreifer weg (Richtung vom Angreifer zum Gegner, `KnockBack` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)) und tut währenddessen nichts anderes. Ein Schub allein bricht keinen Angriff ab: Das Ausholen des Ghuls wartet währenddessen ([Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)).
- Die Strecke ist die der Waffe mal ein Faktor je Gegner. Von selbst schleudert nur die Keule (jede Nahkampfwaffe beim Konter, siehe oben): `balance:club.knockback` (ohne Aufladung) und `balance:club.chargedKnockback` (voll aufgeladen), Dauer `balance:club.knockbackTime`; dazwischen wird nach Aufladung linear gemischt (`KnockbackAt` in [Balance.cs](../../src/SilverAndAsh.Core/Balance.cs)). Stand: 1.5 m, 6 m, 0.25 s. Klinge und Jagdaxt haben 0 (`balance:blade.knockback`, `balance:huntersAxe.knockback`), die Peitsche schleudert nicht, sondern zieht heran.
- Faktor je Gegner: `balance:ghoul.knockbackFactor` (Stand: 1), `balance:bat.knockbackFactor` (Stand: 1.5, die Fledermaus fliegt weiter), `balance:variants.ghoul.knockbackFactor` (Stand: 0.25, die schwere Ghul-Variante), `balance:crossbowSkeleton.knockbackFactor` (Stand: 1). Der Faktor der Variante wird mit dem des Ghuls malgenommen (1 mal 0.25; [Ghoul.cs](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs)); ändert sich der Ghul-Faktor, ändert sich auch der der Variante. Gruftwächter: `balance:cryptWarden.knockbackFactor` (Stand: 1); er und das Skelett sind begrenzt durch die nächste Regel.
- **Schwere Gegner** (`Heavy` in [WeightClass.cs](../../src/SilverAndAsh.Core/Gameplay/WeightClass.cs)) nehmen von jedem Schub höchstens den Anteil `balance:weight.heavyKnockbackMax` (Stand: 0.25), egal welchen Faktor sie selbst haben (`WeightBalance.KnockbackMax` in [Balance.cs](../../src/SilverAndAsh.Core/Balance.cs)). Ein neuer schwerer Gegner fliegt damit von selbst kurz.
- **Gruftwächter und Armbrust-Skelett:** Nur ein Konter schiebt sie (vorläufig; `OnlyCountersMoveIt` in [IEnemy.cs](../../src/SilverAndAsh.Core/Gameplay/IEnemy.cs)). Ohne Konter stehen sie fest, auch gegen die voll aufgeladene Keule. Das Skelett zieht die Peitsche trotzdem immer heran (`CanBePulled` ebenda): Es flieht und schießt aus der Ferne, das Heranziehen ist die Antwort darauf.
- Ohne Zurückschleudern (`Knockback => null`): Gorm ([Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Die Spielwelt ruft es aus `StrikeWithMelee` heraus auf (`KnockBack` in [GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)).

### Aufprall: Wand, Säule und andere Gegner

Issue #1035, alle Werte vorläufig. Regel in [GameWorld.Impact.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Impact.cs), Geometrie und Flug in [Hurl.cs](../../src/SilverAndAsh.Core/Gameplay/Hurl.cs).

- **Auslöser:** nur ein Schub durch einen Schlag (`KnockBack`): die Keule und jeder Konter. Nicht der Zug der Peitsche, nicht der Stoß, den ein angestoßener Gegner bekommt, und nicht das Zucken bei einem Treffer. Ein neuer Schub, ein Zug oder das Halten beim Konter beendet den Flug.
- **Stein:** Hält eine Wand, eine geschlossene Tür, eine Säule oder der Pfosten eines Boss-Portals den Flug auf, gibt es `balance:impact.wallDamage` (Stand: 10), einmal je Flug. Props, Truhen, Brunnen, Spiegel und die unsichtbare Wand eines Schatzraums zählen nicht. Der Stein muss den Flug selbst aufhalten: Hält ein Prop oder ein Gegner ihn auf und die Wand wird dabei nur gestreift, zählt sie nicht.
- **Anderer Gegner:** Fliegt der Gegner in einen anderen, bekommen beide `balance:impact.enemyDamage` (Stand: 10), je Paar einmal je Flug und jeder höchstens einmal je Tick. Nur auf gleicher Höhe: Eine Fledermaus fliegt über einen Ghul hinweg. Der Angestoßene wird `balance:impact.shove` (Stand: 1 m) weit in `balance:impact.shoveTime` (Stand: 0.15 s) weggeschoben, mal seinem Faktor, Schwere höchstens den Anteil `balance:weight.heavyKnockbackMax`; auch Gruftwächter und Armbrust-Skelett. Er bleibt an Wänden und Körpern stehen. Wer selbst fliegt, gezogen oder für einen Konter gehalten wird, wird nicht geschoben. **Keine Kettenreaktion:** Der Stoß richtet selbst keinen Schaden an. **Zwei vom selben Schlag Getroffene** nehmen untereinander nie Zusammenstoß-Schaden, auch wenn die Wand den vorderen aufhält und der hintere in ihn prallt, oder wenn einer von beiden gar nicht geschleudert wird (etwa der Gruftwächter vor der Keule); wer stillsteht, wird trotzdem verschoben.
- **Mindestrest:** Schaden gibt es nur, wenn vom Schub noch `balance:impact.minPathLeft` (Stand: 0.5 m) in Richtung des Hindernisses übrig waren. Ein Streifen an der Wand entlang und das letzte Stück eines Flugs tun nichts. Wer an der Wand lehnt und hart getroffen wird, hat den ganzen Weg übrig und nimmt Schaden; ein Schub unter dem Mindestweg tut ihm nichts.
- **Fester Schaden:** kein kritischer Treffer, kein Boon, keine Markierung, keine Deckung des Gruftwächters, kein Treffer für die Combo, kein Taumeln, kein Waffeneffekt. Ein Tod zählt wie bei passivem Schaden für den Spieler, der geschleudert hat: Erfahrung und Beute, nie als Multikill (mit dem Erfahrungs-Bonus seiner Combo nur, wenn sie auf Erfahrung umgestellt ist). Den Schadens-Bonus der Combo (#1797) bekommt der Zusammenstoß nie.
- **Gorm** fliegt nicht; was in ihn fliegt, verletzt ihn, verschiebt ihn aber nicht. Solange er brüllt, nimmt er nichts.
- **Ereignis:** `EnemyImpact` (Gegner, Spieler, Stein oder Gegner, Ort), direkt vor dem Treffer-Ereignis des Gegners mit dem Schaden. Es gibt kein eigenes Bild und keinen eigenen Ton; die Schadenszahl erscheint wie bei jedem Treffer, wenn sie eingeschaltet ist.

### Heranziehen (Peitsche)

Die Peitsche zieht Gegner (ohne den Faktor je Gegner: die schwere Variante wird voll herangezogen, `PullIn` nutzt `Knockback.Start`, nicht `Blow`) bis `balance:whip.pullTo` vor den Schwinger (Stand: 1.5 m; wer näher steht, bleibt), in `balance:whip.knockbackTime` (Stand: 0.3 s). Dieselbe Klasse `Knockback` trägt die Bewegung; der Weg wird in `PullIn` und `PullPath` berechnet ([GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs)), der Gruftwächter bleibt stehen (`OnlyCountersMoveIt` in [IEnemy.cs](../../src/SilverAndAsh.Core/Gameplay/IEnemy.cs)); das Ereignis heißt `MeleePulled` (Klang: [SoundCues.cs](../../src/SilverAndAsh.Core/Audio/SoundCues.cs)).

### Spieler wird gezogen und Gorms Zustände

- Gorms Haken zieht den Spieler auf einen Punkt `balance:gorm.pullDistance` vor Gorm (Stand: 3 m; kein Zugweg: wer 12 m entfernt steht, wird 9 m weit gezogen, wer 2 m entfernt steht, 1 m weggeschoben) innerhalb von `balance:gorm.pullTime` (Stand: 0.4 s), ohne Kontrolle; `IsPulled` in [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs), ausgelöst in `FlyHook` ([Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)).
- Brüllen mit dem Drop der Bossmusik, 16 s Riser nach der Schwelle `balance:music.tensionHealth` (Stand: 0.67), `balance:gorm.roarTime` (Stand: 2.0 s, kein Angriff währenddessen). Solange er brüllt, ist er unverwundbar und nimmt keine Effekte an; seine Effekte enden beim Brüllen (Issue #1584).
- Keule steckt: nach dem Hammerschlag, dessen Schockwelle niemanden traf (`_waveHit` in [Gorm.cs](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs)), `balance:gorm.stuckTime` (Stand: 2 s) mit `balance:gorm.stuckDamageMultiplier` (Stand: 2) fachem Schaden.
- Übungspuppe: liegt nach dem Treffer `balance:dummy.downTime` am Boden (Stand: 3 s), [TrainingDummy.cs](../../src/SilverAndAsh.Core/Gameplay/TrainingDummy.cs).
- Gruftwächter: ein Treffer von vorn macht nur den Bruchteil `balance:cryptWarden.frontDamageFactor` (Stand: 0.1), "vorn" ist `balance:cryptWarden.frontHalfAngle` Grad zur Seite (Stand: 60). Das ist Schadensminderung, kein Trefferzustand, steht hier nur wegen der Verwechslung mit Standfestigkeit.

### Klingen-Parade ist etwas anderes

Das Ausrüstungsstück Parry Shield (im Code `BladeParry`, Issue #196) löst keinen Trefferzustand aus: Ein Schwung mit ihm zerschlägt Blutbolzen im Kegel der Waffe ([ItemEffects.cs](../../src/SilverAndAsh.Core/Gameplay/ItemEffects.cs)). Es hat mit dem Konter nichts zu tun.

### Nur Darstellung: Hit-Stop

Bei einem Nahkampftreffer (Klinge, Keule, Jagdaxt, Peitsche; nicht bei Fernwaffen, `HitStopSettings.IsMelee`) hält das Bild kurz an: die Waffe, beim Ghul Haltung und Platz, beim Gruftwächter seine Treffer-Reaktion. Das ist nur Darstellung, die Spielzeit läuft weiter: [HitStop.cs](../../src/SilverAndAsh.Core/Presentation/HitStop.cs). Die Zeiten (`HitStopSettings`) stehen im Code, nicht in `balance.json`; ob sie später in `balance.json` wandern sollen, ist nicht entschieden (ungeprüft: kein Beleg dafür oder dagegen). Die Einstellung „Hit-stop“ (0 bis 100 %, `hitStop` in `settings.json`, ab Werk 100 %) skaliert diese Haltezeiten; bei 0 hält das Bild nie an (Issue #1030). Dass Treffer von Axt und Klinge erst mit dem Einschlag der Waffe erscheinen ([HeldBlows.cs](../../src/SilverAndAsh.Core/Presentation/HeldBlows.cs)), ist keine Haltezeit und bleibt bei jedem Wert gleich.

### Nur Darstellung: Kamerawackeln nach Trefferklasse

Jeder Treffer, den ein Spieler landet (`TargetHitBy`, auch Fernwaffen) oder erleidet (`PlayerHit`), lässt die Kamera dieses Spielers kurz wackeln und abklingen: [HitShake.cs](../../src/SilverAndAsh.Core/Presentation/HitShake.cs) (Issue #1021, alle Werte vorläufig). Die Einteilung ist dieselbe wie beim Hit-Stop: schwer sind Keule, Jagdaxt und voll aufgeladene Schläge (`HitStopSettings.IsHeavy`); ein erlittener Treffer ist schwer ab `heavyDamage` Schaden. Der Schlag einer Nahkampfwaffe wackelt erst, wenn er sein Ziel erreicht (wie der Hit-Stop). Die Werte stehen in `balance.json` unter `hitShake` (Drehung der Kamera in Bogenmaß, Dauer in Sekunden):

| Treffer | leicht | schwer |
|---|---|---|
| ausgeteilt | 0,012 rad, 0,12 s | 0,024 rad, 0,2 s |
| erlitten | 0,005 rad, 0,12 s | 0,01 rad, 0,2 s |

Erlittene Treffer wackeln viel schwächer als ausgeteilte, weil es dort besonders stört. Die Einstellung „Camera shake“ (0 bis 100 %, `cameraShake` in `settings.json`) skaliert das Wackeln der Treffer, das Beben von Gorms Brüllen und das Beben, wenn ein fallender Stein aufschlägt oder eine rissige Wand bricht, dazu den Zoom beim Konter ([CameraShake.cs](../../src/SilverAndAsh.Core/Presentation/CameraShake.cs), [GroundQuake.cs](../../src/SilverAndAsh.Core/Presentation/GroundQuake.cs)); bei 0 steht die Kamera still und zoomt nicht. Gedreht wird nur die Blickrichtung beim Zeichnen: Zielen, Trefferprüfung und Simulation kennen das Wackeln nicht. Das Ruckeln der Kamera bei einem erlittenen Treffer in `DamageFeedback` (feste 0,035 rad) ist dafür weggefallen.

### Nur Darstellung: Zittern der großen Gegner

Gorm, der starke Ghul und das Armbrust-Skelett (#334) beben bei jedem Waffentreffer (`TargetHitBy`, die ganze Figur springt kurz zur Seite und klingt ab, am Anfang dazu ein kleiner Ruck nach hinten; beim Skelett ohne den Ruck, weil es Brust und Schädel selbst zurückwirft): [EnemyTremble.cs](../../src/SilverAndAsh.Core/Presentation/EnemyTremble.cs) (Issue #1529, Werte vorläufig). Position und Trefferkörper bleiben, wo sie sind. Lebensbalken, Statuszeichen, Flammen und Reif auf dem Gegner wandern mit, die Frostscheibe am Boden nicht ([TrembleOverlays.cs](../../src/SilverAndAsh.Core/Presentation/TrembleOverlays.cs)); steckende Wurfmesser sitzen in dem Körperteil, das sie getroffen haben, und gehen mit ihm mit ([StuckKnifeSeats.cs](../../src/SilverAndAsh.Core/Presentation/StuckKnifeSeats.cs), Issue #1875). Die Werte stehen in `balance.json` unter `tremble` (Dauer in Ticks, Ausschlag zur Seite in Metern; 0 schaltet ab):

| Treffer | Dauer | starker Ghul | Armbrust-Skelett | Gorm |
|---|---|---|---|---|
| leicht | 14 Ticks | 7 cm | 7 cm | 9 cm |
| schwer (Keule, Jagdaxt, voll aufgeladen, Gewehr) | 22 Ticks | 13 cm | 13 cm | 17 cm |

- Die Pulse der Reinigenden Flamme lösen kein Zittern aus; ein brennender Gegner zittert also nicht dauernd.
- Schnelle Treffer derselben Waffe flackern nicht: ein leichtes Zittern beginnt frühestens nach 12 Ticks neu, ein schwerer Treffer unterbricht ein leichtes sofort und läuft aus.
- Eine andere Waffe lässt den Gegner bei ihrem Aufprall neu zittern, mit ihrer eigenen Stärke, auch wenn noch ein schwereres Zittern läuft. Bis zum Aufprall eines Schlags läuft das bisherige weiter.
- Ein Nahkampftreffer zittert erst, wenn die Waffe angekommen ist. Das Zittern läuft während des Hit-Stops weiter.
- Zusammen mit der Treffer-Reaktion des Ghuls (#1022): Die Reaktion dreht und beugt die Figur, das Zittern verschiebt sie nur. Wo die Reaktion den Treffer annimmt (lauern, verfolgen), entfällt der Ruck nach hinten, damit sich die beiden Stöße nicht addieren. Das alte Zucken entfällt beim starken Ghul.
- Der gewöhnliche Ghul, die Fledermaus und der Gruftwächter zittern nicht.

## Geplant, nicht im Spiel

Quelle: Ergebnis-Kommentar des Grillings "Cluster A (Trefferzustände)", 2026-12-14, an [Issue #1086](https://github.com/flubby2222/silver-and-ash/issues/1086). Alles vorläufig bis zum Spieltest; alle Zeiten und Strecken sollen in `balance.json` stehen und später verstellbar sein. Das Taumeln (#1086), der Konter (#1087, ersetzt die Parade aus #1085) und der Aufprall (#1035) aus demselben Plan sind im Spiel, siehe oben.

- **Gegnerklassen laut Plan**: leicht (Ghul, Fledermaus): Taumeln, Stun, Zurückschleudern, Konter. Schwer (Gruftwächter, großer Ghul, Armbrust-Skelett): Taumeln, Stun, Konter, verkürztes Zurückschleudern. Boss (Gorm): Taumeln; der Stun verlangsamt ihn nur (seit #1594 im Spiel).
- **Stun bleibt** als Statuseffekt mit dem zufälligen Waffeneffekt; seit Issue #1594 dauert er 1,5 s und verlangsamt Gorm nur, statt ihn anzuhalten.
- **Nicht aus der Combo:** Abwechselnde Treffer lösen kein Taumeln aus. Die Chance erhöht der Boon „Impact“ (siehe Taumeln, Issue #1595).
- **Reihenfolge laut Plan**: #1086, #1087, #1089 (Bild für das Taumeln), #1035, #1088 (Werte prüfen), danach ein Video.
