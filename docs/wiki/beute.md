# Beute und Boni

Was Gegner und Truhen hergeben und wie Erfahrung, Boni und Gegenstände wirken. Werte stehen mit Schlüssel in [assets/balance.json](../../assets/balance.json), ohne Zahl. Hintergründe: [ADR 0004](../entscheidungen/0004-fortschritt-stufen-beute-skills.md), [ADR 0006](../entscheidungen/0006-kisten-beute-rarity.md), [ADR 0008](../entscheidungen/0008-ausruestung-haendler-waffenkammer.md).

Gelesen wurden in [GameWorld.Loot.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Loot.cs) `DropFromTheDead`, `MaybeDrop`, `MaybeDropSilver`, `MaybeDropKey`, `MaybeDropKeyIn`, `MovePickups`, `Use`, `DropGormsLoot`, `DropEquipment`, in [GameWorld.Interaction.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Interaction.cs) `OpenChest`, in [Player.cs](../../src/SilverAndAsh.Core/Gameplay/Player.cs) `AddExperience`, `GainSkillPointAt`, [Chest.cs](../../src/SilverAndAsh.Core/Gameplay/Chest.cs), [Items.cs](../../src/SilverAndAsh.Core/Gameplay/Items.cs), [Boon.cs](../../src/SilverAndAsh.Core/Gameplay/Boon.cs) und die Abschnitte der Beute in balance.json. Stand der Prüfung 2026-12-20 (nach #1304: Beute von Gegnern, Kisten ohne Silber und Fläschchen), 2026-12-24 das Öffnen im Bild.

## Was Gegner fallen lassen (ist so)

Ein toter Gegner würfelt genau einmal (`_dropsRolled`): Beim Gruftwächter wird im Todestick gewürfelt, die Beute erscheint aber erst 38 Ticks später vom Gürtel fallend neben ihm, an freien Plätzen vorne links ([GameWorld.WardenLoot.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.WardenLoot.cs), [CryptWardenLootPlacement.cs](../../src/SilverAndAsh.Core/Gameplay/CryptWardenLootPlacement.cs); Issue #1546).

| Gegner | Verbrauchsgegenstand | Silber | Schlüssel |
| --- | --- | --- | --- |
| Ghul | `balance:drops.ghoulChance` | `balance:silver.ghoulChance`, Menge `balance:silver.ghoulMin` bis `.ghoulMax` | normaler Ghul `balance:keys.enemyChance` (0, also nie); Ghul-Variante (Elite) `balance:variants.ghoul.keyChance` |
| Fledermaus | `balance:drops.batChance` | `balance:silver.batChance`, `balance:silver.batMin` bis `.batMax` | `balance:keys.enemyChance` (0) |
| Armbrust-Skelett (Elite) | `balance:drops.crossbowSkeletonChance` | nie | `balance:keys.crossbowSkeletonChance` |
| Gruftwächter (Elite+) | immer genau ein Blutfläschchen (`balance:drops.cryptWardenVialsMin` bis `.cryptWardenVialsMax`) | immer `balance:silver.cryptWardenMin` bis `.cryptWardenMax` | `balance:keys.cryptWardenChance` |

- Verbrauchsgegenstand: Fläschchen oder geweihte Munition; der Anteil geweihter Munition an allen Drops ist `balance:drops.consecratedAmmoShare`, der Rest Blutfläschchen (`MaybeDrop`).
- Blutfläschchen: wird nur aufgenommen, wenn der Spieler nicht volles Leben hat (`CanUse`); heilt `balance:bloodVial.heal` (nicht über das Maximum; Iron Flask erhöht es, `balance:items.ironFlaskHeal`).
- Geweihte Munition: beschleunigt Fernkampfwaffen, siehe [Waffen](waffen.md): `balance:consecratedAmmo.fireRateMultiplier`, `balance:consecratedAmmo.duration`.
- Silber im geräumten Raum fliegt zum nächsten lebenden Spieler (`balance:silver.flySpeed`, nach `balance:silver.collectDelay`; Kommentar in balance.json, der Flug selbst `FlySilver`: ungeprüft). Ausgeben kann man Silber am [Brunnen](#brunnen-ist-so); einen Händler gibt es noch nicht.
- Schlüssel: jeder passt in jedes Schloss und wird verbraucht (Kommentar in balance.json; `Chest.OfferFor`, Spieler `UseKey`). Ein geräumter Kampfraum lässt mit `balance:keys.roomChance` (5 %) einen Schlüssel in der Mitte liegen; zusätzlich sind Schlüssel gesichert, verteilt auf die Kampfräume: einer je Schloss an und in Schatzräumen und einer je verschlossener Kiste außerhalb davon, die die versprochene Waffe oder den versprochenen Gegenstand hält ([LootPlan.GuaranteedKeys](../../src/SilverAndAsh.Core/Gameplay/LootPlan.cs), `MaybeDropKeyIn`). Ein gewürfelter Raumschlüssel zählt auf die gesicherte Zahl an.
- **Obergrenze** (#1811, vorläufig): Eine Ebene gibt höchstens so viele Schlüssel her, wie sie Schlösser hat (verschlossene Türen und Truhen), plus `balance:keys.maxAboveLocks`. Gezählt wird alles, was sie bisher hergegeben hat (liegend, aufgehoben, verbraucht), plus die gesicherten, die noch kommen; ein Zufalls-Schlüssel verdrängt also nie einen gesicherten. Ist die Grenze erreicht, wird weiter gewürfelt, der Schlüssel bleibt aber weg; übrige Beute und Zufallsfolge ändern sich nicht. Schlüssel, die ein Spieler mitbringt, zählen nicht; die Zählung gilt für die Ebene, nicht je Spieler, und die nächste Ebene zählt neu (`MayGiveChanceKey` in [GameWorld.Keys.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Keys.cs)). Schlösser in geheimen Räumen haben keinen gesicherten Schlüssel: Ihre Schlüssel kommen aus Zufall und reichen nicht in jeder Ebene.

Beute liegt als Modell am Boden, schwebt, dreht sich und leuchtet; Waffen zeigen dabei mit Spitze bzw. Lauf nach oben (art-bible Regel 39); Waffen und Gegenstände glimmen in der Farbe ihrer Stufe ([LootModels.cs](../../src/SilverAndAsh.Game/Rendering/LootModels.cs), [ItemLoot.cs](../../src/SilverAndAsh.Core/Presentation/ItemLoot.cs), [WeaponLoot.cs](../../src/SilverAndAsh.Core/Presentation/WeaponLoot.cs)).

## Erfahrung, Stufen, Boni (ist so)

- Ein Kill gibt dem Töter Erfahrung (`balance:experience.ghoul`, `.bat`, `.crossbowSkeleton`, `.cryptWarden`), vervielfacht mit `1 + Anzahl * balance:boons.experience` (Anzahl = gewählte Erfahrungs-Boni, nicht verzinst) ([Player.ExperienceMultiplier](../../src/SilverAndAsh.Core/Gameplay/Player.cs)), gerundet.
- Mehrfach-Kill (#1015): Tötet ein Angriff (ein Hieb, ein Peitschenschlag oder ein Schuss mit allen Kugeln und Messern) mehrere Gegner, gibt es für alle zusammen mehr Erfahrung: zwei `balance:experience.doubleKillBonus`, drei oder vier `balance:experience.tripleKillBonus`, ab fünf `balance:experience.multiKillBonus` ([AttackKills.cs](../../src/SilverAndAsh.Core/Gameplay/AttackKills.cs)). Jeder Tod zahlt sofort, was der gewachsenen Gruppe noch zusteht. Die Reinigende Flamme zählt nicht mit; wer beim Tod seiner Opfer selbst tot ist, bekommt nichts.
- Combo (#1593): Sie gibt mehr Schaden und keine Erfahrung (#1797). Nur wenn der Schalter auf Erfahrung steht, geben Treffer mit beiden Händen im Wechsel je Kill mehr davon, in drei Stufen ([Waffen](waffen.md#kombo-beider-hände-ist-so)); Combo und Mehrfach-Kill werden dann nicht addiert, der höhere Bonus gilt; sind beide gleich, meldet das Spiel den Mehrfach-Kill.
- Stufenaufstieg: Der Überschuss bleibt erhalten; mehrere Stufen auf einmal sind möglich. Die Kosten je Stufe stehen in `balance:experience.levelCosts` (je Eintrag gilt ab seiner Stufe, bis der nächste beginnt).
- Jeder Aufstieg legt ein Angebot von `balance:boons.offered` verschiedenen Boni an; im Spiel öffnet man es mit X (siehe [Bedienung](bedienung.md)); die Welt läuft währenddessen weiter ([GameWorld.Tick](../../src/SilverAndAsh.Core/Gameplay/GameWorld.cs), Kommentar vor `ChooseBoon` in [GameWorld.Tick.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Tick.cs)).
- Die sechs Boni (`Boon`): Ausdauer-Auffüllung (`balance:boons.staminaRegen`), Leben (`balance:boons.health`, sofort geheilt, nicht über `balance:boons.healthCap`), Schaden (`balance:boons.damage`, gezählt am Angreifer bei jedem Treffer über `DamageRules`, additiv je Wahl), Erfahrung (`balance:boons.experience`), Krit-Schaden (`balance:boons.critDamage` je Wahl auf den Grundwert `balance:player.critDamage`, wirkt nur auf Kopftreffer; im Spiel „Precision“) und Taumel-Chance (`balance:boons.stagger` je Wahl auf die Chance eines Nahkampftreffers, höchstens 100 %; im Spiel „Impact“, siehe [Trefferzustände](trefferzustaende.md)). Die Zahl bezieht sich auf den Grundwert, nicht verzinst (Kommentar in balance.json: 3 x 5 % = 15 %).
- Fertigkeitspunkte: ein Punkt je `balance:skills.levelsPerPoint` Stufen (`GainSkillPointAt`). Wofür man sie ausgibt: ungeprüft.

## Truhen (ist so)

- Truhen stehen nur in Schatzräumen und geheimen Räumen (seit Issue #1568), nie in Kampfräumen und nie im Start-, Händler- oder Bossraum ([ChestPlacement.cs](../../src/SilverAndAsh.Core/World/ChestPlacement.cs)): je Schatzraum `balance:chests.treasureChestsMin` bis `.treasureChestsMax`, je geheimem Raum eine (wie die Räume gebaut werden, steht unter [Level und Räume](level.md): ungeprüft).
- Eine Truhenart (seit Issue #1306): Jede Truhe sieht gleich aus, egal was drin ist; nur ein Schloss zeigt, dass sie verschlossen ist. Beim Platzieren würfelt sie zuerst ihr Schloss (`balance:chests.<ort>.lockedChance`, Ort `treasure` oder `secret`), dann die Stufe ihres Inhalts aus den Anteilen ihres Orts und Schlosses (`balance:chests.<ort>.open` oder `.locked`, je Stufe; [ChestPlacement.cs](../../src/SilverAndAsh.Core/World/ChestPlacement.cs)). Geheimraum besser als Schatzraum; verschlossen deutlich besser. **Vampiric nur aus verschlossenen Truhen:** Die höchste Stufe einer unverschlossenen Truhe ist Legendary (`ChestPlan.HighestTier`), beim Platzieren wie beim Öffnen (`LootPool.Draw(..., highestTier:)`); `balance:chests.*.open.vampiric` muss 0 sein. Die Chance auf ein Ausrüstungsstück steht je Stufe des Inhalts in `balance:chests.equipmentChance`. Jede Truhe schaut zum Eingang ihres Raums; steht davor etwas im Weg, in die nächstbeste freie Richtung ([ChestFacing.cs](../../src/SilverAndAsh.Core/World/ChestFacing.cs)). Höchstens `balance:chests.goodChestsMax` Truhen über Common je Level; was darüber läge, bekommt Common und behält sein Schloss. Bis #1306 gab es vier Truhenarten (Beggar, Guard, King, Vampire).
- Öffnen mit F ([Bedienung](bedienung.md)); eine verschlossene Truhe verbraucht einen Schlüssel (`GameWorld`, Interaktion `Chest`). Der Inhalt springt zum Öffner: nur ein Ausrüstungsstück, wenn der Plan es vorsieht (`OpenChest`); mit den Standardwerten sieht er es bei jeder Truhe vor (Issue #1568). Truhen geben weder Silber noch Blutfläschchen (Issue #1304); Silber und Fläschchen kommen von Gegnern, Silber auch aus zerschlagenen Behältern und Möbeln (siehe [unten](#silber-aus-behältern-und-möbeln-ist-so)). Gibt der Beute-Vorrat kein Stück ab der Stufe des Inhalts bis zur höchsten Stufe der Truhe her, kommt eins aus der nächsten Stufe darunter (`LootPool.Draw`, `orLower`); nur wenn der Vorrat bis zur höchsten Stufe der Truhe ganz leer ist, bleibt die Truhe offen und leer, ohne Ersatz (Issue #1568, #1304).

### Wie sich der Inhalt zeigt (ist so)

- Eine verschlossene Truhe entriegelt zuerst: Das Schloss schwingt zur Seite und fällt ab, dann springt der Deckel auf; eine unverschlossene öffnet nur den Deckel ([ChestOpening.cs](../../src/SilverAndAsh.Core/Presentation/ChestOpening.cs)). Die Enthüllung hat je Stufe einen eigenen Klang ([SoundCues.cs](../../src/SilverAndAsh.Core/Audio/SoundCues.cs)).
- Ist der Deckel offen, steigt ein Ausrüstungsstück in einer Folge von Schlägen auf: je Stufe einer (Common 1 bis Vampiric 5), in den Farben Grün, Blau, Lila, Orange, Rot; höhere Stufen laufen erst durch alle niedrigeren. Das Licht in der Truhe ist schon vor dem ersten Schlag grün. Vor dem ersten Schlag blitzen mögliche Stücke über der Truhe auf ([ChestReveal.cs](../../src/SilverAndAsh.Core/Presentation/ChestReveal.cs)). Vor jedem Schlag holt die Truhe Atem: Ein Kegel aus Pixelstrahlen und zwei Spuren aus Punkten ziehen in sie hinein, die Strahlen des vorigen Schlags werden vorher eingezogen, und im Klang schwillt ein Balgzug an (Issue #1801). Der Atem wird von Schlag zu Schlag länger und ist vor dem aufdeckenden Schlag am längsten ([ChestBreath.cs](../../src/SilverAndAsh.Core/Presentation/ChestBreath.cs)).
- Erst mit dem Ende der Folge schwebt das Stück über der Truhe und kann genommen werden; die Welt läuft dabei weiter. Die Zeiten sind eine Regel in Core ([ChestRevealTiming.cs](../../src/SilverAndAsh.Core/Gameplay/ChestRevealTiming.cs)).
- **Erstfund:** Ein Stück, das über alle Läufe noch nie gefunden wurde, steigt schwarz auf, bekommt Risse, und kurz vor dem Schweben zerspringt die Hülle in neun Splitter ([ChestShatter.cs](../../src/SilverAndAsh.Core/Presentation/ChestShatter.cs)). Gemerkt wird das in `discovered.json` neben `settings.json` ([DiscoveredPiecesFile.cs](../../src/SilverAndAsh.Core/Discovery/DiscoveredPiecesFile.cs), [PieceDiscovery.cs](../../src/SilverAndAsh.Core/Discovery/PieceDiscovery.cs)); auch Stücke, die man anders in die Hand bekommt, gelten als entdeckt. An den Regeln ändert es nichts.
- Was beim Ansehen eines Stücks erscheint (Karte und Werte), steht auf der Seite [HUD](hud.md).

## Silber aus Behältern und Möbeln (ist so)

Beim Bau der Welt wird für jeden zerbrechlichen Prop gewürfelt, ob Silber darin liegt: mit der Chance seiner Art (`balance:props.silverChances.barrel`, je Art ein Schlüssel; Behälter höher als Möbel, vorläufig, Issue #1814), dann `balance:props.silverMin` bis `.silverMax` Stück ([GameWorld.Props.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Props.cs) `PlanProps`, eigener Zufallsstrom). Das Silber liegt da, wo der Prop zerbricht, gleich ob durch Hieb, Schuss, Wurfmesser, Dash oder den Sturz auf einen Körper. Gegner zerschlagen nichts, auch nicht, wenn ein Angriff sie dagegen wirft.

| Ding | Silber | Grund |
| --- | --- | --- |
| Fass | ja | Behälter, zerbricht (`balance:props.silverChances.barrel`) |
| Kisten des Stapels (groß, mittel, klein, jede für sich) | ja | Behälter, zerbrechen (`balance:props.silverChances.largeCrate`, `.mediumCrate`, `.smallCrate`) |
| Eimer | ja | Behälter, zerbricht (`balance:props.silverChances.bucket`) |
| Urne | ja | Behälter, zerbricht (`balance:props.silverChances.urn`) |
| Tonkrug | ja | Behälter, zerbricht (`balance:props.silverChances.jug`) |
| Kürbis | ja | zählt als Behälter, zerbricht (`balance:props.silverChances.pumpkin`) |
| Tisch, Stuhl, Betbank | ja, seltener | Möbel, zerbrechen (`balance:props.silverChances.table`, `.chair`, `.pew`) |
| Strohbett | nein | zerbricht noch nicht (Bruchmodell fehlt, #1533) |
| Kerzenständer, Wand mit Ketten, Kerkerkette mit Kugel, Eisenkäfig, Hängekette, Gittertür | nein | Eisen oder Stein, zerbricht nie |
| Fässer, Eimer, Urne und Tonkrug in Gorms Halle | ja | Behälter wie überall (`breakable`-Zeilen in [great-hall.fittings](../../assets/rooms/boss/great-hall.fittings), Issues #1855, #1867) |
| Särge (Krypta-Schatzraum, Bossraum) | nein | feste Ausstattung des Raums, kein Prop, zerbricht nie |
| Zerbrochener Stuhl, Kerzen, Gebeine und Kugelkette im Bossraum | nein | feste Ausstattung des Raums, kein Prop: zerbricht nie |
| Regale (Wandnischen mit Bord: Flaschen, Kerzen, Schädel) | nein | Teil der Wand, ohne Trefferkörper |
| Truhen-Nischen (die Buchten der Schatzräume) | nein | Mauerwerk; die Truhe darin gibt Ausrüstung |
| Truhen | nein | geben Ausrüstung, kein Silber (vorläufig, Issue #1814) |

Im Testraum (`--level props`) stehen auch Props, die noch in keinem Raum eines Laufs stehen (darunter die Betbank); was dort zerbricht, gibt Silber nach denselben Regeln.

Kommt eine herabfallende Kiste dort herunter, wo Beute liegt (Silber, Schlüssel, Blutfläschchen, geweihte Munition, Waffen oder Gegenstände), liegt die Beute oben auf ihr; zerbricht auch sie, fällt die Beute auf den Boden (Issue #1856). Was man durch Berühren aufnimmt, holt man mit einem Sprung, Waffen und Gegenstände wie immer mit F.

## Ausrüstung und Beute-Vorrat (ist so, soweit gelesen)

Jede Waffe und jeder Gegenstand liegt genau einmal im Vorrat eines Laufs; eine Ziehung nimmt das Stück heraus ([balance.json](../../assets/balance.json), Kommentar bei `balance:loot`; Code: `LootPool.Draw`, nicht selbst gelesen). Eine Ziehung liefert mindestens die verlangte Güte (nur eine Truhe, deren Stufe samt allem darüber leer ist, bekommt ein Stück von darunter, Issue #1568); mit `balance:loot.higherTierChance` eine höhere; `balance:loot.itemShare` der Ziehungen sind Gegenstände. Ein Level hat `balance:loot.piecesPerLevelMin` bis `.piecesPerLevelMax` Stücke in Truhen und bei Gorm zusammen, mindestens `balance:loot.guaranteedWeapons` Waffen und `balance:loot.guaranteedItems` Gegenstände aus Truhen außerhalb geheimer Räume. Das ist Beschreibung aus balance.json und aus `OpenChest`, `DropGormsLoot`; der Plan selbst ([LootPlan.cs](../../src/SilverAndAsh.Core/Gameplay/LootPlan.cs)) wurde nicht gelesen.

### Seltenheitsstufen (ist so, seit Issue #1305)

Jedes Ausrüstungsstück hat eine von fünf Stufen (`ItemTier` in [Weapons.cs](../../src/SilverAndAsh.Core/Gameplay/Weapons.cs)), von unten nach oben: Common (grün), Rare (blau), Epic (lila), Legendary (orange), Vampiric (rot, pulsierend). Die Farben stehen in [TierLooks.cs](../../src/SilverAndAsh.Core/Presentation/TierLooks.cs) und in der Hauptpalette (`STUFENFARBEN` in `tools/palette/hauptpalette.py`); sie färben Leuchten und Bodenschein am Boden, Karte, Inventar, Waffenbild im HUD, das Licht in der sich öffnenden Truhe und die Steine der Lebensbalken. Vor Issue #1305 hießen die Stufen Worn, Forged, Royal und Vampiric.

- **Legendary und leere Stufen (seit Issue #1799):** Jede Stufe hat Ausrüstung; Legendary genau zwei Stücke, die Peitsche und den Red Thread (Issue #1830). Leer ist eine Stufe deshalb erst, wenn ein Lauf alle ihre Stücke gezogen hat (`ItemTiers.Filled` zählt nur, was es im Spiel gibt); eine Ziehung ab dieser Stufe geht dann zur nächsten darüber. Würfelt eine Ziehung eine Stufe höher (`balance:loot.higherTierChance`), gibt es aus Epic ein Legendary – nach der gewürfelten Art die Peitsche oder den Red Thread, ist diese Art weg, das andere Stück; sind beide weg, bleibt es bei Epic – der Bonus verfällt und springt nicht weiter zu Vampiric. In den Anteilen aller Truhen steht Legendary mit 0: Legendary kommt über diese Bonusstufe, aus dem Brunnen, als Gorms Stück und als garantiertes Stück, wenn in Epic von seiner Art nichts mehr liegt. Seit es das zweite Stück gibt, teilen sich beide diese Quellen: Ein Lauf bringt die Peitsche in 7,9 % statt 14,9 % (mit Brunnen 9,9 % statt 18,8 %), den Red Thread in 9,0 % (12,2 %), irgendein Legendary in 16,8 % statt 14,9 % (21,1 % statt 18,8 %). Gorm gibt die Peitsche weiterhin, wenn er eine Waffe schuldet und das Jagdbeil schon weg ist (Issue #1799; dazu braucht es den Brunnen, 0,4 % der Läufe). Die früheren 3,3 % ohne Brunnen kamen davon, dass er einen Gegenstand schuldete, in Epic nichts mehr lag und die Peitsche das einzige Legendary war; dann gibt er jetzt den Red Thread. Gemessen mit `tools/loot-tiers.cs --seeds 1000` auf dem Stand vor und nach dem Gegenstand; [die Messung zur Peitsche allein](../balancing.md) gilt für den Stand davor.
- Die Trefferchance für Statuseffekte steht je Stufe in `balance:statusEffects.weaponHitChance` (`common`, `rare`, `epic`, `legendary`, `vampiric`); der Wert für Legendary (die Peitsche) liegt in der Mitte zwischen Epic und Vampiric ([Messung](../balancing.md)). Eine Balancing-Datei mit den alten Schlüsseln (`worn`, `forged`, `royal`) meldet „Unknown name“ und nimmt für diese Stufen den Standard.

Wird eine Waffe gefunden, würfelt sie zugleich, ob sie einen Effekt trägt ([Statuseffekte](statuseffekte.md)).

### Gegenstände

Neun Gegenstände ([Items.cs](../../src/SilverAndAsh.Core/Gameplay/Items.cs), Wirkungstexte im Code; Zahlen stehen in `balance:items`):

| Gegenstand | Güte | Wirkung (Quelle: Text in Items.cs und balance.json) |
| --- | --- | --- |
| Hunter's Boots | Common | schneller laufen, `balance:items.huntersBootsSpeed` |
| Iron Flask | Common | Blutfläschchen heilen mehr, `balance:items.ironFlaskHeal` |
| Silver Rosary | Rare | ein Kill des Trägers heilt (`Player.HealByKill`), `balance:items.silverRosaryHeal` |
| Quickdraw Holster | Rare | Nachladen kürzer, `balance:items.quickdrawHolsterReload` |
| Parry Shield | Epic | Nahkampfschläge zerschlagen Blutgeschosse (kein Wert) |
| Hunter's Eye | Epic | Mehr Krit-Schaden bei Kopftreffern, `balance:items.huntersEyeCritDamage` |
| Red Thread | Legendary | dieselbe Hand zweimal: die Combo fällt um eine Stufe, statt zu enden ([Kombo](waffen.md#kombo-beider-hände-ist-so); Stufen aus `balance:combo`, #1830) |
| Leech | Vampiric | Anteil des Schadens heilt, `balance:items.leech.share` |
| Ashen Heart | Vampiric | einmal statt zu sterben mit `balance:items.ashenHeartHealth` weiter, dann zerbricht es und kommt zurück in den Vorrat (`PutBackBrokenHearts`) |

Die Texte in `Items.Info` rechnen ihre Zahlen aus den Werten in balance.json (`ItemsBalance`), wie die Bonus-Texte (`BoonTexts.Effect`); ändert man dort eine Zahl, folgt die Ausrüstungskarte (`EquipmentCardText.Effect`). Ohne Angabe nimmt `Items.Info` die Werte von `Balance.Default`; das Spiel übergibt die Werte seiner laufenden Welt.

## Brunnen (ist so)

Am Brunnen ([Level](level.md)) wirft ein Spieler mit F Silber ein und bekommt mit Glück ein Ausrüstungsstück (Issue #438; [WellOfSirius.cs](../../src/SilverAndAsh.Core/Gameplay/WellOfSirius.cs), `GameWorld.ThrowIntoWell`).

- **Preis:** Jeder Wurf kostet `balance:well.price` Silber des Spielers, der wirft. Reicht es nicht, steht am Brunnen „Not enough silver“ und es passiert nichts.
- **Glück:** Jeder Wurf trifft mit `balance:well.hitChance`, auch der letzte; eine Garantie gibt es nicht.
- **Höchstens `balance:well.maxThrows` Würfe je Brunnen.** Nach einem Treffer oder dem letzten Wurf ist er trocken. Der Zähler gehört dem Brunnen, alle Spieler teilen ihn.
- **Stufe:** nach den Anteilen `balance:well.shares`, gewürfelt je Wurf. Hat die Stufe kein Stück mehr im Vorrat (etwa Legendary, wenn Peitsche und Red Thread schon gezogen sind), gilt die nächstniedrigere; gibt es darunter keines, die niedrigste darüber. Waffe oder Gegenstand nach `balance:loot.itemShare`.
- **Vorrat:** Das Stück kommt aus dem Beute-Vorrat des Laufs, zusätzlich zu den Stücken der Truhen und Gorms. Deren Beute bleibt bei gleichem Seed dieselbe, außer sie hätten genau das Stück aus dem Brunnen gegeben. Als erste Waffe des Laufs (Gorms Regel, #974) zählt es nicht. Ist der Vorrat leer, nimmt der Brunnen kein Silber („Sirius' Relief has nothing left to give“).
- **Zufall:** Der Brunnen hat einen eigenen Zufallsstrom (`SeedStream.WellGifts`); ein Wurf verschiebt sonst nichts.
- **Ein Wurf dauert** (Zeiten in Ticks ab dem Wurf, [WellThrowTiming.cs](../../src/SilverAndAsh.Core/Gameplay/WellThrowTiming.cs)): Die Münzen schlagen nach 22 ins Wasser. Ob der Wurf trifft, steht schon im Tick des Wurfs fest.
  - **Niete:** zwei Ringe, der Glanz des Silbers versinkt; ab 80 nimmt der Brunnen den nächsten Wurf, vorher keinen, auch nicht von einem zweiten Spieler.
  - **Treffer:** Die Speier reißen bei 40 ab, das Wasser steht und die Schleife endet. Im Becken steht ein Licht und klettert Stufe für Stufe bis zur Stufe des Stücks, mit einem Ring je Stufe. Dann steigt das Stück aus dem Wasser und gleitet an den Rand. **Erst dort ist es mit F zu nehmen** (Common nach 136, Vampiric nach 192).
  - **Trocken** gilt der Brunnen erst, wenn das Becken leergelaufen ist; nach der dritten Niete bei 122.
  - Die Zeiten hängen am Brunnen, nicht am Spieler: Stirbt er oder geht er weg, läuft der Wurf weiter und das Stück wartet am Rand.
- **Nie gefundenes Stück:** Es kommt schwarz aus dem Wasser und bricht kurz vor dem Rand frei, wie an der Truhe (Issue #1312).

## Waffenplätze und Tausch (ist so)

Ein Spieler trägt eine Nahkampfwaffe und bis zu drei Fernwaffen, sonst keine Waffen; einen Beutel gibt es nicht (#1665). Aufgehoben wird mit F ([Inventory.cs](../../src/SilverAndAsh.Core/Gameplay/Inventory.cs)):

- Eine Fernwaffe kommt auf einen freien Fernkampfplatz; die Waffe in der Hand bleibt.
- Sind alle drei belegt, tauscht sie mit der Fernwaffe in der Hand. Eine Nahkampfwaffe tauscht immer mit der in der Hand. Der Hinweis am Stück nennt, welche man hergibt („[F] Swap Pistol for Rifle (Rare)“).
- Die weggetauschte Waffe liegt, wo die neue lag, mit Magazin und Restwartezeit (#1576); man kann zurücktauschen.
- Gegenstände haben keine Platzgrenze und werden nie abgelegt.

`--give` folgt derselben Regel; die dabei weggetauschte Waffe liegt zu Füßen des Spielers.

## Ungeprüft

- `LootPool`, `LootPlan`.
- Fertigkeiten und was Silber kauft.
- Der Flug des Silbers und der Magnet ([SilverMagnet.cs](../../src/SilverAndAsh.Core/Gameplay/SilverMagnet.cs)).
