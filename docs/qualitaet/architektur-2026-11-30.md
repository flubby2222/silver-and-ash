# Architektur-Durchsicht SilverAndAsh – 2026-11-30

Erste Durchsicht als Datei (Issue #328). Der Bericht vom 2026-11-20 steht als Kommentar im Issue; hier ist er der Vergleichsstand. Eine frische Sitzung hat nur gelesen und gesucht, **keinen Code geändert**. Stand: `main` b8c050f8.

**Geprüft:** `CLAUDE.md` (Architektur), ADR 0003, `src/SilverAndAsh.Core` und `src/SilverAndAsh.Game` mit Suchen über alle Dateien und gezieltem Lesen der betroffenen Stellen, `tools/` nur grob (Ordnerliste). **Nicht geprüft:** das Verhalten im Spiel; Tests wurden nicht ausgeführt außer dem Lauf für den CRAP-Bericht.

Einstufung: **Fehler** (falsches Verhalten heute), **Risiko Coop** (bricht oder verteuert Online-Coop, ADR 0003), **Aufräumen** (Wartbarkeit). Zuordnung zu den Stufen aus #328: *Risiko Coop* und *Fehler* = „echtes Risiko“ (hier nur latent, nichts davon zeigt heute einen Fehler im Einzelspiel), *Aufräumen* = „Wartbarkeit“; „Geschmack“ vergibt keiner der zehn Befunde als Hauptstufe, nur Teile von Befund 10 (`KindFor`) sind es.

## Rangliste der wichtigsten Befunde

| # | Einstufung | Befund | Stelle |
|--:|---|---|---|
| 1 | Risiko Coop | Die Welt nimmt genau eine Eingabe je Tick und besitzt genau einen Spieler | `GameWorld.cs:620-623`, `:1991`, `:2012-2015`, `:137`; `PlayerInput.cs:38` |
| 2 | Risiko Coop | Spieler-Zustand ist am Tick vorbei änderbar (`public`-Mutatoren) | `Player.cs:208, 263, 334, 406, 462, 494, 527` |
| 3 | Risiko Coop | Der Übergang zum Siegbildschirm hängt an Bildschirmzeit in `Game` | `Program.cs:25`, `:1521-1522` |
| 4 | Risiko Coop | Mehrere Zufallsströme mit demselben Seed, ein Generator für Spieler, Fledermäuse und Gorm | `GameWorld.cs:104`, `LevelGenerator.cs:60`, `EnemyPlacement.cs:28` |
| 5 | Risiko Coop | Treffer und Beute gehen an den ersten Spieler der Liste, nicht an den nächsten | `Bat.cs:465`, `Gorm.cs:843`, `GameWorld.cs:1353, 1399, 1481` |
| 6 | Aufräumen | Spielwerte als Zahlen im Code statt in `balance.json`; eine Prüfregel fehlt | `ControlSettings.cs:18`, `Chest.cs:16`, `GameWorld.cs:764-786`, `Gorm.cs:856`, `BalanceFile.cs:56` |
| 7 | Aufräumen | „Mittelste Zelle eines Raums“ viermal, Fisher-Yates zweimal | `GameWorld.cs:1334-1341`, `Stairs.cs:49-57`, `EnemyPlacement.cs:132-141`, `PhotoStudio.cs:50-58`; `ChestPlacement.cs:96`, `EnemyPlacement.cs:150` |
| 8 | Aufräumen | Beute wird an zehn Stellen angelegt (acht mit Ereignis); Raumsuche und Zellmitte von Hand | `GameWorld.cs:337, 342, 768, 777, 801, 1275, 1280, 1315, 1328, 1385`; `:179, 548, 896, 1061, 1211, 1221` |
| 9 | Aufräumen | `GameWorld` wächst weiter (2113 Zeilen) und kennt Testwelten im Spielablauf | `GameWorld.cs:1842`, `:2049, 2057, 2066`, `:1991-2113` |
| 10 | Aufräumen | Zwei Methoden mit Komplexität über 100: `LaunchOptions.Parse`, `SoundBoard.KindFor` | `LaunchOptions.cs:85-262`, `SoundCues.cs:490-545` |

## Befunde

### 1. Eine Eingabe, ein Spieler (Risiko Coop)

- `GameWorld.Tick(PlayerInput input)` (`GameWorld.cs:1991`) bekommt eine Eingabe und reicht sie an `Player` (`:2012-2015`) und die Teilschritte (Interact, Teleport, Räume, Nahkampf, Schüsse, `:2023-2045`) weiter. `Players` ist `[Player]` (`:623`) und legt bei jedem Aufruf eine neue Liste an.
- `PlayerInput` hat kein Feld für eine Spieler-Nummer (`PlayerInput.cs:38`); `Paused` und `ChooseBoon` gelten für „den“ Spieler (`:1997`, `:2007`).
- Die Teilschritte selbst sind schon auf einen Spieler als Parameter gebaut (`Interact(Player)` `:679`, `StrikeWithMelee(…, Player)` `:1585`, `FireShot(…, Player)` `:1735`, `Teleport(Player, …)` `:558`). Der Umbau ist damit kleiner als am 2026-11-20 (Issue #487, offen).
- **Beleg für „schon erledigt“:** Die Zielwahl der Gegner nimmt jetzt den nächsten lebenden Spieler (`EnemySteering.cs:75-79`, genutzt in `Ghoul.cs:288`, `Bat.cs:275`, `Gorm.cs:361`).

### 2. Mutatoren an der Eingabe vorbei (Risiko Coop)

- `Player` hat öffentliche Methoden, die Zustand ändern: `Consecrate` (`:208`), `AddExperience` (`:263`), `Choose` (`:334`), `Heal` (`:406`), `TakeDamage` (`:462`), `EquipMelee` (`:494`), `Equip` (`:527`). `PlaceAt` ist inzwischen `internal` (`:103`).
- Von außerhalb der Welt aufgerufen: `Photos/` (u. a. 13 × `Equip`, 7 × `EquipMelee`, 5 × `AddExperience`, 3 × `Consecrate`), `Showroom/ShowroomLayout.cs` (u. a. 3 × `Equip`, `:699-701`), `GiveOptions.cs:42,46`. Die dabei entstehenden Ereignisse gehen verloren (`new List<GameEvent>()`, z. B. `PhotoScenes.cs:1283, 1290`).
- `GameWorld.Fire` ist `public` (`:1445, :1455`); in `src` ruft nur `GameWorld` selbst es auf, Tests nutzen es (`tests/…/ProjectileTests.cs`).
- Folge: ADR 0003 Regel 2 ist nur Konvention. Issue #483 (offen). `InternalsVisibleTo` für die Tests besteht (`SilverAndAsh.Core.csproj:10`), `internal` würde die Tests also nicht aussperren.

### 3. Siegbildschirm nach Bildschirmzeit (Risiko Coop)

- `Program.cs:25` setzt `VictoryScreenDelay = 2f`, `:1521-1522` zählt `wonSeconds` mit `Raylib.GetFrameTime()` und öffnet den Endbildschirm. Beim Verlieren zählt dagegen die Welt (`ShouldRestart`, Ticks, `Balance.RestartDelay`, `Balance.cs:230`).
- Folge: Der Zeitpunkt hängt von der Bildrate ab, nicht vom Tick, und die Zahl steht in `Game` statt in `balance.json`. `GameWorld.TakeEndSummary` (`:412`) ändert außerdem Zustand (`_endSummaryTaken`) außerhalb des Ticks; für ein Einzelspiel harmlos.
- Eine Spielregel („zwei Sekunden nach dem Sieg“) steht damit in `Game`, was `CLAUDE.md` ausschließt.

### 4. Zufallsströme (Risiko Coop, gering)

- `new Random(seed)` mit demselben Wert steht in `GameWorld.cs:104`, `LevelGenerator.cs:60` und `EnemyPlacement.cs:28` (`generated.Seed`); `LevelZero.cs:28, 44` reicht denselben `seed` an Generator und Welt. Die übrigen Ströme haben eigene Salze (`GameWorld.cs:105-110`, `ChestPlacement.cs:20`, `WellPlacement.cs:19`, `LootPool.cs:33`, `WeaponEffects.cs:60-61`).
- Der Strom `_random` geht zugleich an `Player`, alle Fledermäuse und Gorm (`GameWorld.cs:125, 131, 138`). Die Reihenfolge der Aufrufe bestimmt damit, welche Zahl wer bekommt.
- Regel 3 (Seed im Zustand) ist erfüllt; es gibt kein `Random.Shared` und kein ungesäes `new Random()` in `Core`. In `Game` stehen `Random.Shared.Next()` nur für die Wahl des Start-Seeds (`Program.cs:348, 1289`). Issue #484 (offen).

### 5. „Der Erste in der Liste“ (Risiko Coop, gering)

- `Players.FirstOrDefault(… berührt …)` entscheidet, wer Beute bekommt (`GameWorld.cs:1353, 1399`), wen ein Geschoss trifft (`:1481`), wen eine Fledermaus beißt (`Bat.cs:465`) und wen Gorms Haken fasst (`Gorm.cs:843`). Bei zwei Spielern an derselben Stelle gewinnt immer der erste. Ob das im Spiel auffällt, ist nicht geprüft.

### 6. Spielwerte im Code (Aufräumen)

| Wert | Stelle |
|---|---|
| Reichweite der Taste F, `InteractionReach = 2f` (unter „not balancing“ abgelegt) | `ControlSettings.cs:18`, genutzt `GameWorld.cs:654` |
| Zeit, in der eine Truhe aufsteigt, `RiseSeconds = 1f` | `Chest.cs:16` |
| Wurfweite der Truhenbeute `Out = 0.8f`, Streuwinkel `MathF.PI / 5f` | `GameWorld.cs:764, 775, 786` |
| Haken-Zuschlag `FarRange + 3f` | `Gorm.cs:856` |
| Verzögerung vor dem Siegbildschirm | `Program.cs:25` (siehe 3) |

- Prüfregel: `well.levelChance` steht in der Liste „Null erlaubt“ (`BalanceFile.cs:56`), hat aber kein Maximum 1, anders als alle übrigen Wahrscheinlichkeiten (`:100-135`; `well.luckChance` steht dort, `well.levelChance` nicht). Ein Wert über 1 würde ohne Meldung wie 1 wirken. Issue #485 (offen).
- Unauffällig: `Balance.cs`-Standardwerte sind durch `BalanceFileTests` an `assets/balance.json` gebunden (Test vorhanden; in diesem Lauf nicht einzeln geprüft).

### 7. Doppelte Bausteine in `World/` und `Gameplay/` (Aufräumen)

- **Mittelste Zelle** (kleinster Abstand zum Mittelwert, dann Z, dann X) steht viermal fast gleich: `GameWorld.cs:1334-1341`, `Stairs.cs:49-57`, `EnemyPlacement.cs:132-141`, `PhotoStudio.cs:50-58`. Sie unterscheiden sich in der Genauigkeit: `GameWorld` und `PhotoStudio` rechnen den Mittelwert als `float`, `Stairs` und `EnemyPlacement` als `double`. Ob das je eine andere Zelle ergibt, ist nicht geprüft; Schlüssel, Treppe und Gegner sollten aber dieselbe Regel meinen.
- **Fisher-Yates `Shuffled`** steht im Rumpf gleich in `ChestPlacement.cs:96-106` und `EnemyPlacement.cs:150-160`.
- Erledigt seit dem 2026-11-20: Gegner-Bausteine (`EnemySteering`, `IEnemy`, Issue #482 geschlossen). Reste: der gleiche Peilwinkel `MathF.Atan2(Dot(offset, Right), Dot(offset, Facing))` zweimal in `Gorm.cs:651, 822`.

### 8. Beute und Raumsuche in `GameWorld` (Aufräumen)

- Beute entsteht an zehn Stellen mit `new Loot`/`new Pickup`: an acht davon legt `GameWorld` Liste und Ereignis von Hand an (`GameWorld.cs:768, 777, 801, 1275, 1280, 1315, 1328, 1385`), die zwei in `Lay` (`:337, :342`) legen ohne Ereignis an. Wird die Beute um ein Ereignis oder eine Eigenschaft erweitert, muss jede Stelle bedacht werden.
- `_roomOfCell.TryGetValue(…)` steht an sechs Stellen (`:179, 548, 896, 1061, 1211, 1221`), teils mit `Level.ToGrid`, teils mit fertiger Zelle.
- Die Zellmitte wird von Hand als `(x + 0.5f) * Level.CellSize` gerechnet (`GameWorld.cs:1343`, `Chest.cs:35`, `Course/CourseRoom.cs:143`, `Course/TestCourse.cs:65`, mehrfach in `Photos/`), obwohl `Level.CellCenter` existiert (`Level.cs:96-102` nutzt sie).
- Issue #484 (offen) deckt Platzierung und Beute ab.

### 9. `GameWorld` und die Testwelten (Aufräumen)

- `GameWorld.cs` hat 2113 Zeilen (am 2026-11-20: 1639, +29 %). `Tick` hat Komplexität 52, der Konstruktor 38, `Damage` 30 (Zweige: CRAP 34,2). Der Ablauf des Ticks steht als eine lange Folge in `:1991-2113`; Issue #486 (offen).
- Testwelten greifen in den Spielablauf ein: `if (IsShowroom) return false;` in `Damage` (`:1842`), `&& !IsShowroom` an drei Gegner-Schleifen im Tick (`:2049, 2057, 2066`), dazu `PlayersCannotDie` (`:385`) und `IsTestCourse` (`:377`). Jeder neue Gegner- oder Schadensweg muss das mitdenken.

### 10. Große Schalter (Aufräumen)

- `LaunchOptions.Parse` (`LaunchOptions.cs:85-262`): Komplexität 112, zehn `case`-Zweige plus Kombinationsprüfungen; zu Beginn lösen `RoomOptions.Extract` und `CourseOptions.Extract` schon Optionen heraus, das ist der bessere Weg und wächst nicht weiter. Neue Optionen sollten ihm folgen.
- `SoundBoard.KindFor` (`SoundCues.cs:490-545`): Komplexität 106, etwa 50 Arme. Neuere Ereignisse stehen bereits in der Tabelle `KindsByEventType` (`:551-578`), sie bremst das Wachstum. Der Wert 106 ist ein Schalter über Ereignisse, kein Verständnisproblem; beobachten.

## Stand der Befunde vom 2026-11-20

| Alt | Thema | Stand |
|--:|---|---|
| 1 | Welt kennt einen Spieler | offen, kleiner geworden (Befund 1, Issue #487) |
| 2 | Zielwahl erster Spieler | **erledigt** (`EnemySteering.ChooseTarget`, `:75-79`) |
| 3 | Mutatoren am Tick vorbei | offen (Befund 2, Issue #483); `PlaceAt` ist `internal` |
| 4 | `--give` in `Game` | **erledigt** (`GiveOptions.cs` liegt in `Core`) |
| 5 | Zahlen im Code | offen (Befund 6, Issue #485) |
| 6 | gleiche Seeds | offen (Befund 4, Issue #484) |
| 7, 8 | Gegner-Bausteine, `IEnemy` | **erledigt** (Issue #482 geschlossen) |
| 9–11 | Beute, Platzieren, Raumsuche | offen (Befunde 7 und 8, Issue #484) |
| 12 | doppelte Hindernisliste, `WeaponKind` zu `Weapon` | **erledigt**: eine Methode `ObstaclesFor` (`GameWorld.cs:584`), eine Tabelle `Weapons.ForDamage` (`Weapons.cs:88`) |
| 13, 14 | `Tick`, `LaunchOptions.Parse` | offen (Befunde 9 und 10, Issue #486) |
| 15 | Prüfregeln getrennt vom Wert (`ZeroAllowed`, `Minimum`, `Maximum`, `Below`, `Ranges`) und Lücke bei `well.levelChance` | offen: die Listen stehen weiter als Zeichenketten in `BalanceFile.cs:43, 73, 85, 155, 163`; die Lücke steht in Befund 6 (Issue #485) |
| 16 | `SoundBoard.KindFor` | in Befund 10 aufgegangen |
| 17 | Sichtprüfung der Gegner uneinheitlich | **erledigt**: `EnemySteering.CanSee` mit `SightMeasure` |
| 18 | Ersatz-Zufall `random ?? new Random(...)` | **gilt weiter**: `Bat.cs:118`, `Gorm.cs:144` (`new Random(id)`), `Player.cs:32` (`new Random(0)`); mit Seed, also regelkonform, aber ein Ersatz neben dem Strom der Welt; beobachten |
| 19 | `Program.cs` groß | **gilt weiter**: 1702 statt 1435 Zeilen; `Game` wird nicht gemessen; beobachten |
| 20 | veränderliche `Dictionary` als `IReadOnlyDictionary` in `static`-Eigenschaften | **gilt weiter**: z. B. `GormPose.cs:100, 106, 117`, eigene Suche fand mindestens zehn Stellen in `Core`. Nichts verändert sie, daher kein Regelverstoß; beobachten |

## Was unauffällig war

- **Raylib in `Core`:** nur in Kommentaren, nicht in Code oder Projektdatei (Suche über alle `.cs`-Dateien und die `.csproj`).
- **Veränderlicher `static`-Zustand in `Core`:** keiner gefunden; die `static`-Felder sind `readonly` oder Eigenschaften mit Rumpf, die Tabellen werden nach dem Anlegen nicht verändert. In `Game` gibt es veränderlichen `static`-Zustand nur für Darstellung: `Input/FullScreenToggle.cs:19-21`, `Rendering/MenuArt.cs:29-32`, `Rendering/PixelText.cs:18-20` – kein Spielzustand.
- **Zufall und Uhrzeit:** in `Core` kein `Random.Shared`, kein `DateTime.Now`, keine Tastatur- oder Mausabfrage; Dateizugriffe dort gehören zu Balance, Leveln, Einstellungen und Logs, nicht zur Simulation.
- **Spielregeln in `Game`:** außer Befund 3 keine gefunden; `Program.cs` ruft `Tick`, `TravelChoices`, `TeleporterUnder`, `InteractionTarget` und `TakeEndSummary` auf, die Gegner-, Schadens- und Beuteregeln liegen in `Core`.
- **Ereignisse:** Die Klangwahl läuft über `SoundBoard.KindFor` aus den Ereignissen der Welt; `Game` ruft sie nach jedem Tick auf (`Program.cs:1508-1510`).
- **`SilverAndAsh.Game` ist ungemessen:** Der CRAP-Bericht erfasst nur `Core`; `Program.cs` hat 1702 Zeilen, ein Maß für ihre Verzweigung liegt nicht vor.

## Vorschläge für Aufräum-Issues

Neue Issues legt diese Durchsicht nicht an. Vorschläge, soweit nicht schon durch #483 bis #487 gedeckt:

1. Siegverzögerung nach `Core` und `balance.json`, auf Ticks umstellen (Befund 3) – klein, ein Test.
2. `Level.CellCenter` und eine gemeinsame „mittelste Zelle“ und `Shuffle` (Befunde 7 und 8) – in #484 aufnehmen.
3. `well.levelChance` mit Maximum 1 (Befund 6) – in #485 aufnehmen.
4. `IsShowroom`-Zweige aus Tick und Damage herausziehen, etwa über eine Eigenschaft der Gegner (Befund 9) – in #486 prüfen.
