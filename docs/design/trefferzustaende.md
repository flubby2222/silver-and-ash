# Trefferzustände: Bestandsaufnahme und Entwurf

Issue [#1033](https://github.com/flubby2222/silver-and-ash/issues/1033), Einordnung: Kampfgefühl-Pfeiler [#1018](https://github.com/flubby2222/silver-and-ash/issues/1018). Stand: 2026-12-09, `main` bei Commit `f9770295`.

**So ist das Dokument gebaut:**

- **Teil A (Abschnitte 1 bis 3) ist im Code belegt.** Jede Aussage nennt die Datei. Was ich nicht gefunden habe, steht als „nicht gefunden“ da.
- **Teil B (Abschnitte 4 bis 6) ist Vorschlag,** soweit der Mensch nicht am 2026-12-09 entschieden hat (Abschnitt „Entscheidungen des Menschen“). Der Rest ist ausdrücklich *Vorschlag der Leitung, vom Menschen nicht bestätigt*. Zahlen darin sind Größenordnungen, keine Balancing-Werte.
- Aus dem Vortrag „Dreamscaper: Killer Combat on an Indie Budget“ (Quelle des Issues) wurde nur die Zusammenfassung im Issue verwendet: Stun, Stagger, Zurückschleudern, Niederwurf, je Zustand Dauer, Unterbrechung und Verhalten beim erneuten Treffer.

Begriffe stehen im [Glossar](../glossar.md) (neu: *Trefferzustand*, *Taumeln*, *Zurückschleudern*, *Schonzeit*).

---

# Teil A – Bestand (aus dem Code belegt)

## 1. Welche Trefferzustände es heute gibt

Ein **Trefferzustand** ist hier alles, was eine Figur nach einem Treffer bremst, unterbricht, wegschiebt, festhält oder schützt. Gewöhnlicher Schaden gehört nicht dazu: Wird ein Ghul, eine Fledermaus, ein Krypta-Wächter oder Gorm getroffen, wird nur das Leben abgezogen und der Gegner „aufgeweckt“ (`_alerted`); sein Ausholen läuft weiter ([`Ghoul.TakeDamage`](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs), [`Bat.TakeDamage`](../../src/SilverAndAsh.Core/Gameplay/Bat.cs), [`CryptWarden.TakeDamage`](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs)). Eine Reaktion auf einen gewöhnlichen Treffer (Zucken, Unterbrechung) gibt es im Spielcode nicht.

| Zustand | Datei und Typ | Dauer (Wert, Schlüssel in `assets/balance.json`) | Wer ihn bekommen kann | Was ihn unterbricht oder beendet | Erneuter Treffer |
| --- | --- | --- | --- | --- | --- |
| **Stun** (Betäubung) | [`StatusKind.Stun`](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs), Regel in [`Stun`](../../src/SilverAndAsh.Core/Gameplay/Stun.cs), Dauer gesetzt in [`GameWorld.StatusTicks`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs) | 0,5 s: `statusEffects.stun.seconds` (laut Kommentar höchstens 5) | Ghul ([`Ghoul.cs`](../../src/SilverAndAsh.Core/Gameplay/Ghoul.cs): `Stun.Holds` vor dem Ablauf, `BeStunned`), Fledermaus ([`Bat.cs`](../../src/SilverAndAsh.Core/Gameplay/Bat.cs): `BeStunned`), Krypta-Wächter ([`CryptWarden.cs`](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs): `BeStunned`). Gorm: siehe nächste Zeile. Ein Spieler: nicht gefunden (`ApplyStatus` nimmt nur `IEnemy`). | Nur der Ablauf der Zeit (`StatusEffects.Tick`, vom Welt-Tick für jeden Gegner gezählt: `GameWorld.TickStatusEffects`) oder der Tod. Ein Zurückschleudern vorher hält die Uhr nicht an: Die Stun-Zeit läuft währenddessen weiter. | `StatusEffects.Apply`: Ist die Restzeit kürzer als die neue Dauer, startet er **neu auf die volle Dauer**; ist sie gleich oder länger, passiert nichts. Da die Dauer immer gleich ist, ist das ein Neustart, kein Stapeln und kein Verlängern über 0,5 s hinaus. Eine Sperre danach gibt es für Ghul, Fledermaus und Wächter **nicht** (nicht gefunden). |
| **Taumeln Gorms** (Stun auf Gorm) | [`Stun.LandOnGorm`](../../src/SilverAndAsh.Core/Gameplay/Stun.cs), gewählt in [`GameWorld.StatusTicksOn`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs), wirkt in [`Gorm.WalkUnlessStaggering`](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs) | 0,2 s: `statusEffects.stun.gormStaggerSeconds` (nicht über `seconds`); danach 5 s Immunität: `statusEffects.stun.gormImmuneSeconds` (höchstens 60), gerechnet ab Ende des Taumelns | Nur Gorm | Wirkt nur im Zustand *Walking*: Er bleibt stehen und beginnt keinen Angriff. Ein laufendes Ausholen, ein Angriff und die Pause gehen unverändert weiter (Kommentar an `WalkUnlessStaggering`). | Während Taumeln und Immunität **ignoriert**: `LandOnGorm` gibt 0 zurück, `ApplyStatus` meldet dann nichts. Die Immunität beginnt schon mit dem Taumeln (`StatusEffects.MakeImmune`), ein zweiter Stun verlängert das Taumeln also nie. |
| **Zurückschleudern** (Knockback) | [`Knockback`](../../src/SilverAndAsh.Core/Gameplay/Knockback.cs) (Datei und Typ), gestartet in [`GameWorld.KnockBack`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs), getragen von `IEnemy.Knockback` | 0,25 s: `club.knockbackTime`; Weg 3 m (`club.knockback`), aufgeladen 6 m (`club.chargedKnockback`), dazwischen linear nach Ladung | Ghul (`Ghoul.Knockback`), Fledermaus (`Bat.Knockback`). Krypta-Wächter und Gorm: `Knockback` ist `null`, sie „stehen fest“ (`CryptWarden.cs`, `Gorm.cs`). Ein Spieler: nicht gefunden. | Der Gegner gleitet durch seine eigene Kollision, Wände stoppen ihn, die Zeit läuft trotzdem ab (`Ghoul.cs`, `Bat.cs`: Zweig `Knockback.IsActive`). Er tut währenddessen nichts. Ein **Ausholen des Ghuls bricht dabei nicht ab**, es wartet und läuft danach weiter; bei einem Stun dagegen bricht es ab (`Ghoul.BeStunned`). Der Knockback-Zweig steht *vor* dem Stun-Zweig. | `Knockback.Start` **überschreibt** Zeit und Geschwindigkeit: Neustart, auch aus einem laufenden Schub heraus. Es gibt keine Sperre. |
| **Heranziehen** (Peitsche) | dieselbe Klasse [`Knockback`](../../src/SilverAndAsh.Core/Gameplay/Knockback.cs), gestartet in [`GameWorld.PullIn`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs) mit Weg zum Schwingenden, Weglänge aus [`PullPath`](../../src/SilverAndAsh.Core/Gameplay/PullPath.cs) | 0,3 s: `whip.knockbackTime`; Ziel 1,5 m vor dem Schwingenden: `whip.pullTo` (ein näherer Gegner bleibt stehen) | Ghul, Fledermaus; Krypta-Wächter und Gorm nicht (`Knockback` ist `null`, `PullIn` kehrt zurück) | wie Zurückschleudern | Neustart (überschreibt), aufgeladen nicht weiter als unaufgeladen. |
| **Gezogen werden** (Spieler, Gorms Kette) | [`Player.PullTo`](../../src/SilverAndAsh.Core/Gameplay/Player.cs), `IsPulled`, Eingaben gesperrt in `Player.LimitInput`; ausgelöst in [`Gorm.FlyHook`](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs) | bis zu 3 m **von Gorm aus** innerhalb von 0,4 s: `Gorm.FlyHook` zieht den Spieler mit `PullTo(Position + away * pullDistance, pullTime)` zu einem Punkt 3 m vor Gorm (`gorm.pullDistance`, `gorm.pullTime`), nicht um 3 m zu ihm hin | Jeder Spieler, den der Haken trifft (`victim` über alle Spieler). Sonst niemand. | Zeit läuft ab; ein Teleporter setzt ihn zurück (`Player.TeleportTo`); Tod gibt keine Eingaben mehr, der Zug selbst läuft laut Code aber weiter: `_pullTicksLeft` wird nur in `TeleportTo` zurückgesetzt, nicht beim Tod (Hinweis des Reviewers; im Spiel nicht erprobt). Gehen, Springen, Dash, Ausweichen gesperrt, Blicken und Kämpfen bleiben möglich (`LimitInput`). | `PullTo` überschreibt (Neustart). Eine Sperre dagegen: nicht gefunden. |
| **Brüllen bei Phase 2** (Gorm) | `GormState.Roaring` in [`Gorm.TakeDamage`](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs) | 1,5 s: `gorm.roarTime` | Nur Gorm, **einmal**, wenn sein Leben `gorm.phase2Health` (0,5) erreicht | Der Treffer bricht Welle, Haken, Kette und Angriff ab. Beendet nur durch Ablauf der Zeit. | Nur einmal (`IsInPhase2`), danach ignoriert. |
| **Keule steckt** (Gorm, Selbstzustand) | `GormState.Stuck` in [`Gorm.cs`](../../src/SilverAndAsh.Core/Gameplay/Gorm.cs) | 2 s: `gorm.stuckTime`; Schaden dann doppelt: `gorm.stuckDamageMultiplier` | Gorm nach einem Hammerschlag, der niemanden traf; kein Zustand durch einen Treffer des Spielers | Ablauf der Zeit | nicht anwendbar (Selbstzustand). Hier nur der Vollständigkeit halber. |
| **Niedergestreckt** (Übungspuppe) | [`TrainingDummy.IsDown`](../../src/SilverAndAsh.Core/Gameplay/TrainingDummy.cs) | 3 s: `dummy.downTime` | Nur die Übungspuppe, bei 0 Leben; sie ist dann nicht treffbar und steht mit vollem Leben auf | Ablauf der Zeit | Treffer werden ignoriert (`IsDown`). Gilt nicht für Spielgegner. |

**Unverwundbarkeit:** Keine Unverwundbarkeit nach einem Treffer, weder für Spieler noch für Gegner: Es gibt keine Schonzeit, `Player.TakeDamage` zieht jedes Mal ab. Ein Treffer kommt aber in einigen Fällen gar nicht erst an: bei versteckten oder noch auftauchenden Gegnern (`IsHittable` verlangt bei Ghul, Fledermaus und Krypta-Wächter `Emergence.IsPresent`), bei der umgefallenen Übungspuppe (`TrainingDummy.IsHittable => !IsDown`) und mit `CannotDie` auf dem Testparcours (`Player.CannotDie`). Sonst ist die einzige Art, einem Treffer zu entgehen, Geometrie: Das Ausweichen verkleinert die Trefferhöhe (`Player.CollisionHeight`, genutzt von Gorms Kettenschwung; den Blutbolzen zielt die Fledermaus laut `bat.spitAimBelowEyes` darüber hinweg), es macht nicht unverwundbar. Ein Aschenherz verhindert einen tödlichen Treffer einmal (`Player.BreakAshenHeart`), ist aber ein Gegenstand, kein Trefferzustand.

**Frontale Abwehr des Krypta-Wächters:** Kein Trefferzustand, aber eine Treffer-Regel: Ein Angriff von vorn (innerhalb `cryptWarden.frontHalfAngle`, 60 Grad) richtet nur `cryptWarden.frontDamageFactor` (0,1) des Schadens an ([`CryptWarden.DamageFactorFrom`](../../src/SilverAndAsh.Core/Gameplay/CryptWarden.cs), angewandt in `GameWorld`, ausgenommen die Reinigende Flamme). Das ist die „Schonung“ des Wächters heute.

**Weitere Zustände auf Gegnern, die nichts „zurücksetzen“:** *Marked*, *Cleansing Flame*, *Grave Chill* und *Leech* ([`StatusEffects.cs`](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs)). Sie ändern Schaden oder Tempo und sind hier nur zur Abgrenzung genannt.

**Gemeinsamer Unterbau:** [`StatusEffects`](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs) hält je Gegner jede Art höchstens einmal, zählt sie im Welt-Tick herunter und meldet das Ende als `StatusEnded`; der Beginn kommt als `StatusApplied` ([`GameEvent.cs`](../../src/SilverAndAsh.Core/Gameplay/GameEvent.cs)). `MakeImmune` ist schon als Sperre je Art vorhanden, wird aber nur für Gorm benutzt. Die Darstellung des Stuns (Funken über dem Kopf) steht in [`StunLook`](../../src/SilverAndAsh.Core/Presentation/StunLook.cs) und [`StatusView`](../../src/SilverAndAsh.Game/Rendering/StatusView.cs).

## 2. Welcher Angriff löst welchen Zustand aus

### Waffen des Spielers

Alle Nahkampfwaffen laufen durch [`GameWorld.StrikeWithMelee`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs): erst Schaden, dann `KnockBack` und `PullIn`, am Ende `SetOffWeaponEffect`. Fernwaffen kennen nur `SetOffWeaponEffect` ([`GameWorld.cs`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs), Schuss und `StrikeWithKnife`); ein Zurückschleudern aus einer Fernwaffe gibt es nicht.

| Waffe | Leicht | Aufgeladen | Zustand aus dem Treffer selbst |
| --- | --- | --- | --- |
| Silberklinge (`blade`) | nichts | nichts | `knockback` 0, `chargedKnockback` 0, `pullTo` 0: nichts |
| Keule (`club`) | Zurückschleudern 3 m in 0,25 s | Zurückschleudern 6 m in 0,25 s (dazwischen linear mit der Ladung) | Nur bei Ghul und Fledermaus; Krypta-Wächter und Gorm: nichts |
| Jägeraxt (`huntersAxe`) | nichts | nichts | alle Werte 0 |
| Peitsche (`whip`) | Heranziehen auf 1,5 m in 0,3 s | genauso (nicht von der Ladung abhängig) | Nur Ghul und Fledermaus |
| Pistole (`pistol`) | nichts | – | |
| Gewehr (`rifle`) | nichts | – | |
| Donnerbüchse (`blunderbuss`) | nichts | – | je Schrot ein Wurf auf den Waffeneffekt, siehe unten |
| Pflock-Armbrust (`stakeCrossbow`) | nichts | – | |
| Wurfmesser (`throwingKnives`) | nichts | – | `StrikeWithKnife` würfelt einmal auf den Waffeneffekt |

**Waffeneffekt Stun (nur über Zufall):** Eine *gefundene* Waffe (nicht Silberklinge, nicht Pistole) trägt mit `statusEffects.weaponShare` = 0,3 einen von fünf gleich wahrscheinlichen Effekten (`WeaponEffects.Choosable`: Marked, Cleansing Flame, Grave Chill, Stun, Leech). Stun hat also bei einer gefundenen Waffe 0,3 × 1/5 = 6 %. Trägt sie ihn, löst er je Treffer mit der Chance ihrer Stufe aus: `statusEffects.weaponHitChance` worn 0,1, forged 0,15, royal 0,2, vampiric 0,25 (`WeaponEffects.RollHit`). Der Stun kommt **nach** dem Schaden des Treffers und wirkt erst vom nächsten Treffer an ([`SetOffWeaponEffect`](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs)). Ein Wurf gilt je Treffer; trifft eine Schrotladung mehrfach, wird der Stun einmal gesetzt.

### Angriffe der Gegner (Wirkung auf einen Spieler)

| Angriff | Schaden (Schlüssel) | Zustand auf dem Spieler |
| --- | --- | --- |
| Ghul, Schlag | 30 (`ghoul.attackDamage`) | nichts (`Ghoul.cs`: nur `TakeDamage`) |
| Fledermaus, Biss im Sturzflug | 20 (`bat.biteDamage`) | nichts (`Bat.cs`) |
| Fledermaus, Blutbolzen | 20 (`bloodBolt.damage`) | nichts (`GameWorld.MoveProjectiles`) |
| Krypta-Wächter, breiter Schlag | 40 (`cryptWarden.swingDamage`) | nichts (`CryptWarden.cs`) |
| Gorm, Hammer mit Schockwelle | 40 (`gorm.hammerDamage`) | nichts; trifft er niemanden, steckt seine Keule 2 s (Zustand Gorms, siehe oben) |
| Gorm, Kettenschwung | 30 (`gorm.swingDamage`) | nichts |
| Gorm, Kettenwurf (Haken) | 20 (`gorm.throwDamage`) | **Gezogen werden**: bis auf 3 m an Gorm heran, innerhalb von 0,4 s, ohne Steuerung (`gorm.pullDistance`, `gorm.pullTime`) |
| Gorm, Steine in Phase 2 | 25 (`gorm.stoneDamage`) | nichts |

Außer dem Haken schiebt, bremst oder betäubt kein Gegnerangriff einen Spieler.

---

## 3. Lücken gegenüber der Liste des Issues

| Zustand aus dem Issue | Heute | Lücke |
| --- | --- | --- |
| **Stun** (leicht aus dem Tritt) | Vorhanden, aber nur als Waffeneffekt mit Zufallswurf (6 % der gefundenen Waffen tragen ihn, dann 10 bis 25 % je Treffer). Kein Angriff löst ihn verlässlich aus. Gleiche Dauer für alles, wie hart der Treffer auch war. Keine Sperre nach dem Ende (außer bei Gorm). | Teilweise: kein gezielter Auslöser, keine Abstufung, kein Schutz vor Dauerbetäubung. |
| **Stagger** (länger, zeigt den Unterschied zwischen Schlägen) | Nicht gefunden. Der Treffer eines schweren Schlags unterscheidet sich von einem leichten nur durch Schaden und beim Club durch den Weg. Das „Taumeln“ Gorms ist ein Stun mit anderer Dauer, kein eigener Zustand. | Fehlt ganz. |
| **Zurückschleudern** (Abstand schaffen, Lage zurücksetzen) | Vorhanden nur für die Keule, nur bei Ghul und Fledermaus. Das Ausholen des Ghuls bricht dabei nicht ab (er „setzt die Lage“ also nicht zurück). Keine Wirkung auf Wächter und Gorm. Nicht für Fernwaffen. | Teilweise. |
| **Niederwurf** | Nicht gefunden (einzige „Down“-Logik: die Übungspuppe). | Vom Menschen abgelehnt am 2026-12-09, kommt nicht. |
| **Je Zustand Dauer, Unterbrechung, erneuter Treffer** | Drei verschiedene Regeln für drei Zustände (Neustart beim Knockback, Neustart auf volle Dauer beim Stun, Ignorieren bei Gorm). Keine gemeinsame Tabelle, keine Schonzeit. | Uneinheitlich. |
| **Spieler** | Nur das Gezogenwerden durch Gorms Haken. Keine Unverwundbarkeit, kein Taumeln, kein Schub. | Vorerst gewollt so (Entscheidung vom 2026-12-09). |


## Betäuben und Taumeln im Vergleich

Die Rückfrage des Menschen („Was ist der Unterschied zwischen Taumeln und Betäuben?“) beantwortet der Code so. **Betäuben** gibt es schon (`StatusKind.Stun`, 0,5 s): Der Gegner steht still, greift nicht an, und ein Ausholen von Ghul, Krypta-Wächter oder Fledermaus bricht ab (`Ghoul.BeStunned`, `CryptWarden.BeStunned`, `Bat.BeStunned`). **Taumeln** gibt es heute nur bei Gorm, und nur als Stun mit kürzerer Dauer (0,2 s): Er bleibt beim Gehen stehen, aber ein angekündigter Angriff läuft ungestört weiter (`Gorm.WalkUnlessStaggering`). Der Unterschied ist also: Betäuben nimmt dem Gegner den Angriff, Taumeln nur das Vorrücken. Ausgelöst wird beides heute nur durch den Zufalls-Waffeneffekt Stun.

---

# Entscheidungen des Menschen

Am 2026-12-09 gegeben, als Kommentar am Issue #1033 festgehalten; hier wörtlich übernommen.

1. **Taumeln.** Frage: „Wann soll ein Gegner taumeln, also kurz aus dem Tritt kommen, ohne dass sein Angriff abbricht? Heute gibt es das nur bei Gorm.“ Antwort: „Nur starke treffer. haben wir bereits einen stunn Effekt? Was ist der unterschied zwischen taumeln und betäuben?“ (Zur Wahl stand: „Nur starke Treffer: Aufgeladener Nahkampf, Keule, nahe Schrotladung. Leichte Klingenschläge bleiben weich, schwere bekommen Gewicht.“) **Deutung der Leitung, nicht nachgefragt:** Die Antwort wählt die Option „Nur starke Treffer“; ob der Mensch nach der Erklärung im Abschnitt „Betäuben und Taumeln im Vergleich“ dabei bleibt, ist offen.
2. **Niederwurf.** Frage: „Soll es einen Niederwurf geben, bei dem ein Gegner etwa eine Sekunde liegt und wieder aufsteht?“ Antwort: „Nein“ (Option: „Betäuben, Taumeln und Zurückschleudern genügen.“). **Vom Menschen abgelehnt am 2026-12-09.**
3. **Spieler.** Frage: „Soll auch ein Spieler bei Treffern reagieren?“ Antwort: „Vorerst nicht (Recommended)“ (Option: „Der Spieler behält immer die Steuerung; der Kampf lebt vom Ausweichen.“). **Entschieden ist nur:** Ein Spieler bekommt vorerst keine neuen Trefferzustände. **Deutung der Leitung, nicht nachgefragt:** Dass Gorms Haken bleibt. Begründung der Leitung: Die Frage nannte den Haken als Bestand („Heute verliert er nur Leben; nur Gorms Haken zieht ihn heran“). Der Widerspruch zum Optionstext ist offen, denn der Haken nimmt einem Spieler die Steuerung (`Player.LimitInput`). Siehe offene Frage 2 in Abschnitt 5.
4. **Schonzeit.** Frage: „Soll ein Gegner nach Betäuben oder Taumeln kurz geschützt sein (Schonzeit)?“ Antwort: „Ja, alle Gegner kurz (Recommended)“ (Option: „Etwa eine halbe Sekunde für alle; Gorm behält seine 5 Sekunden.“).

**Nicht entschieden und deshalb weiter Vorschlag der Leitung:** die genauen Dauern, was überhaupt als „starker Treffer“ zählt (die Beispiele aufgeladener Nahkampf, Keule, nahe Schrotladung stammen aus der Frage der Leitung, nicht vom Menschen), die Gewichtsklassen der Gegner, die Reihenfolge der Stufen.

---

# Teil B – Entwurf (Vorschlag der Leitung, in den Punkten der Entscheidungen angepasst)

Die vier Antworten oben sind eingearbeitet; was darin Deutung der Leitung ist, steht jeweils als solche da. **Alles andere in Teil B ist Vorschlag der Leitung, vom Menschen nicht bestätigt**, und die Zahlen sind Größenordnungen zum Diskutieren, keine Werte für `balance.json`.

## 4. Entwurf als Zustandsmaschine

**Leitgedanke:** so wenige Zustände wie nötig, auf dem Vorhandenen aufbauend. Betäuben (Stun) und Zurückschleudern bleiben, was sie sind. Neu kommen nur *Taumeln* (der Unterschied zwischen Schlägen) und eine allgemeine *Schonzeit*. Ein *Niederwurf* kommt nicht: **vom Menschen abgelehnt am 2026-12-09.**

### Zustände (Gegner)

Alle Trefferzustände sind, wie `Stun`, Einträge in [`StatusKind`](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs) (oder ein Gegenstück mit gleicher Technik) und liegen damit im Spielzustand des Gegners. Zustände mit Bewegung (Schub) nutzen weiter `Knockback`.

| Zustand | Wirkung | Dauer (Größenordnung, Vorschlag) | Löst aus | Unterbrochen durch | Erneuter Treffer |
| --- | --- | --- | --- | --- | --- |
| **Frei** | Normalzustand | – | – | – | – |
| **Taumeln** (neu; Auslöser „nur starke Treffer“ ist Deutung der Leitung, nicht nachgefragt) | Gegner bleibt kurz stehen und beginnt keinen neuen Angriff; ein **laufendes Ausholen geht weiter** (anders als Betäuben) | 0,2 bis 0,3 s (Vorbild: heutiges Taumeln Gorms, 0,2 s) | starke Treffer: aufgeladener Nahkampf, Keule, nahe Schrotladung (Beispiele aus der Frage der Leitung, vom Menschen nicht ausgewählt); weitere Fälle offen | Stun und Zurückschleudern ersetzen es (höhere Stufe); sonst nur Ablauf | solange es läuft kein Neustart (sonst hält ein Schlagwechsel jeden fest); danach Schonzeit |
| **Stun** (besteht) | Gegner steht und greift nicht an, Ausholen bricht ab | 0,5 s (`statusEffects.stun.seconds`) | wie heute der Waffeneffekt; ob zusätzlich gezielte Auslöser: offen | Zurückschleudern ersetzt es | Wie heute: Neustart auf volle Dauer, **danach aber Schonzeit** |
| **Zurückschleudern** (besteht) | Gegner gleitet 3 bis 6 m zurück und tut währenddessen nichts | 0,25 s (`club.knockbackTime`) | Keule wie heute; Wuchtwaffen später als Tabelleneintrag | Wand begrenzt die Strecke, nicht die Zeit | Neustart wie heute, danach Schonzeit |
| **Schonzeit** (neu; entschieden ist „Ja, alle Gegner kurz“) | Kein weiterer Zustand gleicher oder niedrigerer Stufe nimmt Platz | etwa 0,5 s und Gorm 5 s (so im Optionstext der Leitung; die Zahl selbst hat der Mensch nicht genannt) | entsteht beim *Ende* von Taumeln, Stun oder Zurückschleudern | Ablauf | – |

**Reihenfolge der Stufen (Vorschlag):** Taumeln < Stun < Zurückschleudern. Ein höherer Zustand ersetzt einen niedrigeren sofort; ein niedrigerer wird bei einem laufenden höheren ignoriert. Das ersetzt die heutige Mischung (der Schub steht im Code vor dem Stun, die Stun-Uhr läuft aber weiter).

**Schwere Gegner (Vorschlag, nicht entschieden):** Ein Gegner bekommt eine Gewichtsklasse als Tabelleneintrag (nicht als Zweig im Code, nach CLAUDE.md „Neue Fälle nicht anhängen“): *leicht* (Fledermaus) und *mittel* (Ghul) nehmen alle Stufen, *schwer* (Krypta-Wächter) heute Stun, aber keinen Schub, *Boss* (Gorm) nur Taumeln mit langer Schonzeit wie heute (0,2 s und 5 s als Eintrag der Tabelle).

**Spieler:** Entschieden ist nur, dass ein Spieler vorerst keine neuen Trefferzustände bekommt. Dass das bestehende Gezogenwerden durch Gorms Haken bleibt, ist Deutung der Leitung, nicht nachgefragt (offene Frage 2).

### Architektur (nach den Regeln aus CLAUDE.md)

- **Zustand im Spielzustand:** wie `StatusEffects` je Gegner, im Tick gezählt; nichts `static`.
- **Ereignisse für Klang und Effekte:** `StatusApplied` und `StatusEnded` bestehen; neue Zustände melden sich genauso.
- **„Ein Spieler“:** Jeder Zustand trägt wie heute die Quelle (`SourcePlayerId`).
- **Werte in `balance.json`:** je Zustand Dauer und Schonzeit, je Waffe die Stärke ihres Treffers, je Gegner die Gewichtsklasse.
- **Neue Fälle als Tabelleneintrag:** Waffe → Zustand und Gegnerklasse → erlaubte Zustände als Tabellen, nicht als weitere Zweige in `GameWorld.StrikeWithMelee` oder `Ghoul.Act`.
- **Zufall:** Die Auslöser aus Teil B brauchen keinen Zufall (die Stärke des Treffers entscheidet); der Waffeneffekt Stun würfelt weiter über seinen eigenen Strom ([`WeaponEffects`](../../src/SilverAndAsh.Core/Gameplay/WeaponEffects.cs)).

### Übergänge als Diagramm

```mermaid
stateDiagram-v2
    [*] --> Frei
    Frei --> Taumeln: starker Treffer
    Frei --> Stun: Waffeneffekt Stun
    Frei --> Zurueckgeschleudert: Wuchttreffer (Keule)
    Taumeln --> Stun: Stun (hoehere Stufe)
    Taumeln --> Zurueckgeschleudert: Wuchttreffer
    Stun --> Zurueckgeschleudert: Wuchttreffer
    Taumeln --> Schonzeit: Zeit um
    Stun --> Schonzeit: Zeit um
    Zurueckgeschleudert --> Schonzeit: Zeit um
    Schonzeit --> Frei: Zeit um
    Frei --> [*]: Tod (aus jedem Zustand)
```

Lesehilfe: Aus jedem Zustand führt der Tod hinaus (alle Zustände enden dann ohne Ereignis, wie heute für tote Gegner). Ein niedrigerer Auslöser während eines höheren Zustands ändert nichts. Während der *Schonzeit* bleibt ein Auslöser gleicher oder niedrigerer Stufe ohne Wirkung; ein höherer (etwa Schub nach Taumeln) wirkt.

## 5. Offene Fragen an den Menschen

Die vier Fragen der ersten Fassung sind beantwortet (Abschnitt „Entscheidungen des Menschen“). Zwei Punkte bleiben offen:

**1. Bleibt es bei „Nur starke Treffer“?** Der Mensch schrieb „Nur starke treffer.“ und stellte zwei Rückfragen; die Leitung deutete das als Wahl der Option. Ob er nach der Erklärung (Abschnitt „Betäuben und Taumeln im Vergleich“ und Antwort im Chat) dabei bleibt, ist nicht nachgefragt.

**2. Bleibt Gorms Haken für den Spieler?** Der Mensch wählte „Vorerst nicht (Recommended)“ mit dem Optionstext „Der Spieler behält immer die Steuerung; der Kampf lebt vom Ausweichen.“ Gorms Haken nimmt dem Spieler aber die Steuerung (`Player.LimitInput`). Die Leitung nimmt an, dass er als Bestand bleibt (die Frage nannte ihn so); der Widerspruch zum Optionstext ist nicht geklärt.

## 6. Vorschlag für Folge-Issues

Nichts davon ist angelegt; die Zuschnitte erst nach der Bestätigung des Menschen. Der *Niederwurf* steht nicht mehr darin (vom Menschen abgelehnt am 2026-12-09).

1. **Gemeinsame Regel für Trefferzustände (Stufen, Ersetzen, Schonzeit).** Ein Typ, der Stun, Zurückschleudern und das Taumeln Gorms unter eine Tabelle bringt, mit Schonzeit je Art (etwa 0,5 s für alle, 5 s für Gorm). Betrifft [`Stun.cs`](../../src/SilverAndAsh.Core/Gameplay/Stun.cs), [`StatusEffects.cs`](../../src/SilverAndAsh.Core/Gameplay/StatusEffects.cs), [`Knockback.cs`](../../src/SilverAndAsh.Core/Gameplay/Knockback.cs), `GameWorld.cs`, `balance.json`; Tests tickweise gegen die heutigen Werte (der Zustand Gorms muss gleich bleiben).
2. **Taumeln als neuer Zustand.** Auslöser aus Waffenwerten statt Zufall (nur starke Treffer). Betrifft `StatusEffects.cs`, `GameWorld.StrikeWithMelee`, `Ghoul.cs`, `Bat.cs`, `CryptWarden.cs`, `balance.json`.
3. **Zurückschleudern bricht ein Ausholen ab (Ghul; Wächter-Variante prüfen).** Heute wartet das Ausholen. Betrifft `Ghoul.cs`, `Bat.cs`, `Knockback.cs`; Balancing-Runde nötig.
4. **Gewichtsklasse je Gegner als Tabelle.** Welche Zustände ein Gegner annimmt (ersetzt `Knockback => null` und die Sonderfälle bei Gorm). Betrifft `IEnemy.cs`, `GameWorld.StatusTicksOn`, `balance.json`.
5. **Balancing-Runde für Trefferzustände.** Bot-Läufe (Dauerbetäubung möglich? Zeit je Kampf), Werte in `balance.json`, Ergebnis in `docs/balancing.md`.
6. **Darstellung und Klang für das Taumeln.** Vorhandene Art nachziehen ([`StunLook`](../../src/SilverAndAsh.Core/Presentation/StunLook.cs), [`StatusView`](../../src/SilverAndAsh.Game/Rendering/StatusView.cs)); Hörprobe nötig.

---

**Nicht geprüft:** Der GDC-Vortrag selbst (nichts aus dem Netz geladen); das Spiel im Lauf (keine Bot-Läufe, keine Bilder, keine Hörprobe); ob Tests die genannten Verhalten (zum Beispiel „Zurückschleudern lässt das Ausholen warten“) heute einzeln festhalten. Die Angaben in Abschnitt 1 und 2 stammen aus dem Quelltext und `assets/balance.json` des genannten Standes.
