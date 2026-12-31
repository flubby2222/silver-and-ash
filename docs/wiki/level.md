# Level und Räume

Wie ein Level aufgebaut ist und was darin passiert. Bewusst kurz: Gelesen wurden die Abschnitte in balance.json, [Teleporter.cs](../../src/SilverAndAsh.Core/Gameplay/Teleporter.cs), [TravelChoice.cs](../../src/SilverAndAsh.Core/Gameplay/TravelChoice.cs), [RoomState.cs](../../src/SilverAndAsh.Core/Gameplay/RoomState.cs) (Kopf), in [GameWorld.Teleporters.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Teleporters.cs) `TravelChoices`, `TravelStateOf`, `Teleport` und in [GameWorld.Rooms.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Rooms.cs) `ClearRooms`, `LiftGrates`, `ReportMotion`. Das Dateiformat der Level beschreibt [docs/level-format.md](../level-format.md). Stand der Prüfung 2026-12-14, dazu 2026-12-24 die rissigen Wände, das Auftauchen, Treppe und Bosstor, 2026-12-29 der Platz des mittleren Teleporters, 2026-12-30 die Einrichtung der Räume.

## Raster (ist so)

Ein Level ist ein Raster aus Zellen von 2 x 2 m mit je einer Boden- und einer Deckenhöhe; Podeste, Gruben und Wände sind Zellen (Tabelle der Zeichen in [level-format.md](../level-format.md)). Stufen bis 0,4 m steigt man hinauf, höhere Kanten blockieren, Gruben sind 1 m tief (alles nach level-format.md; die Physik selbst ist hier nicht gelesen: ungeprüft).

## Der erzeugte Durchlauf (nach balance.json und level-format.md)

- Standard ist ein erzeugtes Level aus Raum-Vorlagen, bei jedem Start mit neuem Seed (`--seed` für einen festen Grundriss, siehe [Bedienung](bedienung.md)).
- Umfang (`balance:layout`): `combatRoomsMin` bis `combatRoomsMax` Kampfräume, `corridorChance` für Räume mit Gang statt gemeinsamer Wand, `maxLoops` zusätzliche Verbindungen, `treasureRooms` Schatzräume, jeder hinter einer Eisentür, die mit der Chance `balance:layout.treasureDoorLockedChance` verschlossen ist (vorläufig; dann braucht sie einen Schlüssel), und `secretRooms` geheime Räume hinter einer rissigen Wand eines Kampfraums.
- Gegner je Kampfraum nach einem Punkte-Budget (`balance:difficulty`): nahe am Start `budgetNear`, am weitesten `budgetFar`, dazwischen gleichmäßig; Kosten und Gewichte je Art; Gruftwächter nur in den letzten `cryptWardenRoomsBeforeBoss` Schritten vor dem Bossraum, höchstens `cryptWardensPerLevelMax` je Ebene, Armbrust-Skelette erst ab dem Anteil `crossbowSkeletonFromShare` des Weges zum fernsten Kampfraum und höchstens `maxCrossbowSkeletonsPerRoom` je Raum. Ein Gruftwächter bekommt seinen Platz und seine Punkte vor allen anderen. Mehr bei den [Gegnern](gegner.md).
- Der Bossraum hat Gorm ([Gorm](gorm.md)) und sechs Säulen in zwei Reihen entlang des Wegs von der Tür zu Gorm (`balance:columns.bossRoomPerSide`, `balance:columns.bossRoomSpacing`, `balance:columns.bossRoomRows`, `balance:columns.bossRoomRowSpacing`); Säulen brechen nach `balance:columns.hitsToBreak` Treffern von Gorms Hammerwelle oder Kettenschwung; sein Sturmangriff bricht sie sofort ([Gorm](gorm.md)).
- Der Bossraum hat eine feste Ausstattung (Issue #1585): Bodenmuster, Nischen, Wandgräber, Einsturz, Kettenwand, Gewölbe, das Loch für die Treppe, Feuerschalen, Kerzen, Moos, Ruß und feuchte Flecken stehen in jedem Lauf an derselben Stelle der Vorlage und drehen und spiegeln sich mit ihr ([great-hall.fittings](../../assets/rooms/boss/great-hall.fittings), [RoomFittingsPlacement.cs](../../src/SilverAndAsh.Core/World/RoomFittingsPlacement.cs), Format: [Level-Format](../level-format.md)). Zufällige Wandstücke gibt es dort nicht.

## Einrichtung der Räume (ist so)

- Die Raum-Vorlagen setzen Möbel und Kram an feste Plätze (Zeichen in [level-format.md](../level-format.md)). Große Stücke stehen in jedem Lauf, Kürbisse, Eimer und Urnen nur mit der Häufigkeit `balance:props.smallChance`.
- In den Kampf- und Schatzräumen stehen sie in Gruppen an Wand oder Ecke, dazwischen bleibt Boden frei (Issue #1815): ein Lager aus Kisten, Fässern und Kerze, je nach Raum ein Wachplatz mit Tisch, Stuhl und Kerze oder Urnen mit Kerze. Kein kleines Stück steht vor einer Tür oder frei im Raum.
- Die Gruft (`treasure/crypt`) hat vier Särge in einer Reihe an der Wand gegenüber der Tür, an jedem Ende eine Kerze. Die Särge sind stufenhoch, man steigt darüber, und sie zerbrechen nicht ([crypt.fittings](../../assets/rooms/treasure/crypt.fittings)).
- Feste Ausstattung aus einer `.fittings`-Datei haben die Bosshalle, die kleine Geheimkammer (`secret/nook`, Issue #1416) und die Gruft. In diesen Räumen gibt es keine zufälligen Wandstücke.

## Kampfräume, Türen, Gitter (ist so, soweit gelesen)

- Ein Kampfraum kann zur Arena werden: `RoomState.IsSealed` heißt, alle seine Türen sind versperrt, bis die Gegner tot sind. Beim Versiegeln kommen die Gegner aus Boden oder Decke (`balance:difficulty.emergeTime`).
- Sind alle Gegner tot (und gibt es keine weitere Welle), wird der Raum geräumt (`ClearRooms`): die Gitter heben sich, ein Schlüssel kann in der Mitte liegen, und im Bossraum endet der Kampf und die Treppe fährt aus ([Beute](beute.md)). Das Versiegeln selbst (wann es auslöst) ist ungeprüft.
- Ein Gegner, dem ein Spieler während des Auftauchens näher als `balance:difficulty.playerDistance` kommen könnte (schnellster Laufweg eingerechnet: zwei Dashes, der Rest im Sprung), taucht in einer anderen Zelle auf, möglichst mit `balance:difficulty.spacing` zu den anderen Gegnern. Umgesetzt wird er nur im Tick des Verriegelns, solange er noch ganz verborgen ist; danach bleibt er, wo er auftaucht, #1573 ([GameWorld.Rooms.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Rooms.cs), `KeepAwayFromPlayers`).
- Türen (`balance:doors`): Holztüren, Eisentüren (mit oder ohne Schloss) und die Bossraum-Tür haben eigene Öffnungszeiten; die Zeiten betreffen nach dem Kommentar nur das Bild, der Weg ist sofort frei. Die Bossraum-Tür schlägt zu (`bossCloseTicks`, `bossShutTick`). Gitter vor Arena-Türen (`balance:grates`): Fallzeit `fallTicks`, Hebezeit `liftTicks`, ein steigendes Gitter blockiert, bis es über `blockHeight` ist.

## Rissige Wände (ist so)

Nur ein voll aufgeladener Nahkampfschlag mit freier Schlaglinie bricht eine rissige Wand ([Waffen](waffen.md)). Gehört die Wand zu einer Arena, in der noch Gegner leben, bröckelt sie nur und fällt erst, wenn der Raum geräumt ist; sonst fällt sie sofort ([GameWorld.Combat.cs](../../src/SilverAndAsh.Core/Gameplay/GameWorld.Combat.cs), `BreakWalls`, `CollapseWallsOf`). Dahinter liegt ein geheimer Raum.

## Feste Hindernisse (ist so)

- In Gorms Halle steigt die Wendeltreppe an einem festen Platz auf (Issue #1813): eine Zeile `stairs` der Ausstattung nennt eine Ecke von vier Bodenfeldern, über der das Gewölbe ein gemauertes Loch hat. Der Platz dreht und spiegelt sich mit der Halle; Säulen, Beute und Gorms Leiche weichen ihm aus (`Stairs.PlaceIn` in [Stairs.cs](../../src/SilverAndAsh.Core/Gameplay/Stairs.cs)). Ein Bossraum ohne diese Zeile lässt sie im Feld nahe der Raummitte aufsteigen, unter geschlossener Decke. Für Kampf und Schüsse ist die Decke auch über dem Loch 6 m hoch.
- Die Wendeltreppe ist massiv, sobald sie aufzusteigen beginnt: Sie hält jede Figur, Sicht und Schüsse in jeder Höhe auf ([StairsBody.cs](../../src/SilverAndAsh.Core/World/StairsBody.cs)).
- Auch der Stein des Bosstors ist fest ([BossPortal.cs](../../src/SilverAndAsh.Core/World/BossPortal.cs)).

## Wandstücke mit Tiefe (ist so)

- Einzelne Wandfelder sind statt der glatten Wand ein Stück mit echter Tiefe: Fächerturm, Wandgrab, Einsturz, betende Steinfigur, vermauertes Fenster und Schädelfries in hohen Räumen, Fächerstapel, niedriges Wandgrab und niedriger Einsturz unter niedrigen Decken ([WallTile.cs](../../src/SilverAndAsh.Core/World/WallTile.cs), `WallTileShape`).
- Wo welches Stück steht, folgt aus dem Seed: wenige je Raum, jedes höchstens einmal, nicht an Türen, Truhen, Teleportern, Treppe, Brunnen oder neben einem festen Licht ([WallTilePlacement.cs](../../src/SilverAndAsh.Core/World/WallTilePlacement.cs)).
- Die Stücke sind nur Bild: Die Wand hält Figuren, Sicht und Schüsse wie vorher auf ([WallTileLook.cs](../../src/SilverAndAsh.Core/Presentation/WallTileLook.cs), `WithHoles`). Keines bringt ein Licht mit.

## Gitter-Reise (Teleporter) (ist so)

- Jede Ebene hat drei Teleporter: im Startraum in der Ecke rechts vom Ausgang, vor der Bosstür und auf halbem Weg zwischen diesen beiden, in einem Kampfraum, durch den der kürzeste Weg vom Start zum Bosstor führt ([Level-Format](../level-format.md), [TeleporterPlacement.cs](../../src/SilverAndAsh.Core/World/TeleporterPlacement.cs)).
- Ein Teleporter wird freigeschaltet (`Teleporter.IsUnlocked`, wie: ungeprüft). Steht ein Spieler mit den Füßen darauf (`balance:teleporters.radius`, `balance:teleporters.height`), zeigt `TravelChoices` alle freigeschalteten Teleporter mit Zustand: `Here` (dieser), `Ready` (Reise möglich), `Sealed` (liegt in einem versiegelten Raum).
- Die Reise vom Teleporter aus (`Teleport`, Eingabe `TeleportTo`) geschieht nur von einem freigeschalteten Teleporter zu einem anderen freigeschalteten, bereiten; nicht, wenn der Spieler im selben Tick schlägt oder schießt, und nicht in oder aus einem versiegelten Raum. Alles andere tut nichts. Im Spiel wählt man das Ziel mit T ([Bedienung](bedienung.md)).
- Die Reise von der Karte aus (Eingabe `TravelFromMapTo`, Issue #980, Regel vorläufig) geht von überall zu einem freigeschalteten, bereiten Teleporter, auf dem der Spieler nicht schon steht; nicht tot, nicht beim Schlagen oder Schießen im selben Tick, nicht in oder aus einem versiegelten Raum und nicht, solange ein wacher, lebender Gegner den Spieler entdeckt hat (`GameWorld.MapTravelBlockOf`). Im Spiel: Tab, Ziel wählen, Enter.
- **Aussehen** (Issue #1575): ein Kreis aus drei Silberspiegeln um eine runde Platte, auf jedem eine Feuerschale. Drei Zustände (`GameWorld.StateOf`): **ruhend** (nicht freigeschaltet: blindes Silber, Asche in den Schalen, kein Licht), **aktiv** (kalte Flammen in den Schalen, Widerschein im Glas) und **im Gebrauch** (ein Spieler steht darauf und könnte reisen: die Flammen stehen hoch, in jedem Spiegel öffnet sich derselbe Gang). In einem versiegelten Raum bleibt er aktiv. Modelle: [TeleporterLook.cs](../../src/SilverAndAsh.Core/Presentation/TeleporterLook.cs), Flammen: [TeleporterFlames.cs](../../src/SilverAndAsh.Core/Presentation/TeleporterFlames.cs).
- **Übergang zwischen den Zuständen** (Issue #1808): Der Zustand wechselt von einem Tick zum nächsten, das Bild folgt. Blindes Silber klärt sich in 0,15 s von oben, dann öffnet sich der Gang in 0,45 s von der Tür in der Mitte nach außen, mit hellem Rand; die Flammen wachsen mit. Zurück läuft es ebenso, eine Unterbrechung kehrt vom erreichten Stand um ([TeleporterOpenings.cs](../../src/SilverAndAsh.Core/Presentation/TeleporterOpenings.cs), [TeleporterOpeningLook.cs](../../src/SilverAndAsh.Core/Presentation/TeleporterOpeningLook.cs)).
- **Durchgang beim Reisen** (Issue #1808): 0,75 s zieht eine Spiegelscheibe durch das Bild des Reisenden. Hinter ihrer ersten Kante steht der alte Ort als silbernes Spiegelbild, hinter der zweiten (ab 0,4 s) das Ziel. Die Hände bleiben davor. Die Welt läuft dabei weiter, auch für Gegner am Ziel ([TravelPane.cs](../../src/SilverAndAsh.Core/Presentation/TravelPane.cs), `assets/shaders/travel_pane.fs`).
- **Ausrichtung:** Im Startraum steht er diagonal in der Ecke, vor der Bosstür schaut er zur Raummitte, in der Mitte der Ebene zum Eingang des Raums. Die drei Spiegel sind fest: Niemand läuft durch sie hindurch, Kugeln, Bolzen und Messer treffen sie, so hoch wie ihr Rahmen reicht. Zwischen ihnen sind drei Seiten offen, eine davon vorne; dort kommt man ohne Sprung auf die Platte und wieder herunter. Im Startraum und vor der Bosstür steht er in der Ecke: Dort führt nur die vordere Seite ins Freie, die beiden anderen enden an der Wand. Ein Ghul passt durch eine offene Seite; der große Ghul und der Gruftwächter passen nicht und beginnen nie auf der Platte, sondern davor.

## Brunnen (ist so)

Ein Level hat mit der Chance `balance:well.levelChance` einen Brunnen, sofern ein erlaubter Raum Platz für ihn hat (vorläufig: jedes solche Level); man wirft Silber ein und bekommt mit Glück ein Ausrüstungsstück ([Beute](beute.md#brunnen-ist-so)). Nie steht er im Startraum (Issue #1571), auch Kampf-, Boss- und Vorraum scheiden aus, und zu festen Stücken wie einem Sarg hält er `balance:well.fittingGap` Abstand (Issue #1815, vorläufig); ohne Platz in den übrigen Räumen hat das Level keinen.

## Ungeprüft

Raumerzeugung ([WorldBuilder.cs](../../src/SilverAndAsh.Core/Gameplay/WorldBuilder.cs)), Auslöser des Versiegelns, Freischalten der Teleporter, das Ausfahren der Treppe ([Stairs.cs](../../src/SilverAndAsh.Core/Gameplay/Stairs.cs)), der Bau der geheimen Räume und der Verschleiß der Säulen ([ColumnWear.cs](../../src/SilverAndAsh.Core/Gameplay/ColumnWear.cs)). Die Karte steht auf der Seite [HUD](hud.md).
