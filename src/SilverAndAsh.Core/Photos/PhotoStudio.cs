using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Photos;

/// <summary>
/// The building blocks of the photo scenes: level 0 with a fixed seed, the player put into a room of a kind, a bare
/// arena with one figure at a chosen distance. Everything is built with the normal world - only where the player
/// stands and where they look are chosen. The same studio always builds the same scenes.
/// </summary>
public sealed class PhotoStudio
{
    /// <summary>The seed of every scene on level 0 (the room scenes take the first seed from here that has their room).</summary>
    public const int Seed = 1;

    // Seeds tried for a room of a kind before giving up - the generator places every kind long before that.
    private const int SeedsToTry = 1000;

    // Height above the floor the room scenes look at: a little below the eyes.
    private const float LookHeight = 1f;

    private readonly LevelZero _levelZero;
    private readonly IReadOnlyList<RoomTemplate> _templates;

    /// <summary>A studio for level 0 from <paramref name="templates"/>, with <paramref name="balance"/> (standard values if null).</summary>
    public PhotoStudio(IReadOnlyList<RoomTemplate> templates, Balance? balance = null)
    {
        _levelZero = new LevelZero(templates);
        _templates = templates;
        Balance = balance ?? Balance.Default;
    }

    /// <summary>The balancing values of every world built here.</summary>
    public Balance Balance { get; }

    /// <summary>
    /// The preview of the room template called <paramref name="template"/> (e.g. "combat/t-crossing.txt"), without
    /// enemies (<see cref="RoomPreview"/>): the room as the game builds it, the player in its doorway.
    /// </summary>
    public GameWorld Preview(string template) =>
        new RoomPreview(_templates.Single(room => room.Name == template), withEnemies: false).NewWorld(Seed, Balance);

    /// <summary>
    /// The preview of <paramref name="template"/> as <see cref="Preview"/>, from the first seed in which the prop nearest to
    /// each of <paramref name="places"/> holds silver (issue #1855). It knows no rooms: silver lies where it falls until a
    /// player walks over it, as during a fight.
    /// </summary>
    /// <exception cref="InvalidOperationException">If none of the first <paramref name="seeds"/> seeds gives that.</exception>
    public GameWorld PreviewWithSilver(string template, int seeds, params Vector3[] places)
    {
        var preview = new RoomPreview(_templates.Single(room => room.Name == template), withEnemies: false);
        for (var seed = Seed; seed < Seed + seeds; seed++)
        {
            var world = preview.NewWorld(seed, Balance, withRooms: false);
            if (places.All(place => world.Props.Count > 0
                && world.Props.MinBy(piece => Vector2.DistanceSquared(piece.Prop.Centre, new Vector2(place.X, place.Z)))!.Silver > 0))
            {
                return world;
            }
        }

        throw new InvalidOperationException($"No silver at {string.Join(" and ", places)} of {template} within {seeds} seeds.");
    }

    /// <summary>A run of level 0 as it begins: start room, level name, standard weapons.</summary>
    public GameWorld StartRun() => _levelZero.NewRun(Seed, Balance);

    /// <summary>A run of level 0 as <see cref="StartRun()"/>, but with the highest health of the player <paramref name="maxHealth"/> (issue #972).</summary>
    public GameWorld StartRun(int maxHealth) =>
        _levelZero.NewRun(Seed, Balance with { Player = Balance.Player with { MaxHealth = maxHealth } });

    /// <summary>
    /// A run of level 0 with every room discovered, from the first seed whose level has a wooden door, an iron door and a
    /// locked one: the map shows all three kinds at once (issue #1488).
    /// </summary>
    /// <exception cref="InvalidOperationException">If no seed gives such a level.</exception>
    public GameWorld MappedRun()
    {
        DoorKind[] wanted = [DoorKind.Normal, DoorKind.Iron, DoorKind.Locked];
        for (var seed = Seed; seed < Seed + SeedsToTry; seed++)
        {
            var world = _levelZero.NewRun(seed, Balance);
            if (wanted.All(kind => world.Doors.Any(door => door.Kind == kind)))
            {
                foreach (var room in world.Rooms)
                {
                    room.Discover();
                }

                return world;
            }
        }

        throw new InvalidOperationException($"No level with the doors {string.Join(", ", wanted)} within {SeedsToTry} seeds.");
    }

    /// <summary>
    /// Level 0 with the player in a room of <paramref name="kind"/>: on the floor cell farthest from its middle that
    /// still sees the middle (past pillars and corners), looking there a little downwards, so the floor and what stands
    /// on it show. Arenas seal and wake up on entry, as in the game.
    /// </summary>
    /// <exception cref="InvalidOperationException">If no seed gives such a room.</exception>
    public GameWorld InRoom(RoomKind kind)
    {
        var (generated, room) = FirstRoom(kind);
        var level = generated.Level;
        var (middleX, middleZ) = PlacementMath.MiddleCell(room.FloorCells);
        var middle = level.CellCenter(middleX, middleZ) + new Vector3(0f, LookHeight, 0f);

        var world = World(generated, BestPlace(level, room, middle, cell => -Vector3.Distance(level.CellCenter(cell.X, cell.Z), middle)));
        Face(world.Player, middle);
        return world;
    }

    /// <summary>
    /// Level 0 with the player in the doorway of the antechamber (issue #565), looking at the middle of the room: the boss
    /// door on one side, the boss-gate teleporter (found, so its mirrors glow and their fire bowls burn) in the far corner.
    /// </summary>
    public GameWorld AtAntechamberEntrance()
    {
        var (generated, room) = FirstRoom(RoomKind.Antechamber);
        var level = generated.Level;
        var entrance = generated.Doors.Single(door => door.Kind != DoorKind.Boss && door.Joins(room.Index));
        var middle = new Vector3(
            ((float)room.FloorCells.Average(cell => cell.X) + 0.5f) * Level.CellSize,
            level[room.FloorCells[0].X, room.FloorCells[0].Z].FloorHeight + LookHeight,
            ((float)room.FloorCells.Average(cell => cell.Z) + 0.5f) * Level.CellSize);

        var world = new GameWorld(level, generated.Seed, Balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well, generated.Teleporters)
        {
            LevelName = LevelZero.Name,
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
        foreach (var teleporter in world.Teleporters)
        {
            teleporter.Unlock();
        }

        world.Player.PlaceAt(level.CellCenter(entrance.X, entrance.Z));
        Face(world.Player, middle);
        return world;
    }

    /// <summary>
    /// Level 0 with the player <paramref name="metres"/> straight out from the middle of the boss portal (issue #568) -
    /// in the antechamber, or with <paramref name="fromBossRoom"/> in the boss room - looking at the portal's middle at
    /// <see cref="PortalLookHeight"/>. <paramref name="open"/>: opened before, as in the game - from the antechamber with F,
    /// then the leaves swing all the way into the boss room. In the boss room the room seals on the first tick of the scene
    /// as in the game: a closed portal is barred at once, an open one begins to slam shut. <paramref name="gormInDoorway"/>:
    /// Gorm stands asleep 2 m behind the portal in the boss room (for the size).
    /// </summary>
    public GameWorld BeforeBossPortal(float metres, bool fromBossRoom = false, bool open = false, bool gormInDoorway = false)
    {
        var (generated, antechamber) = FirstRoom(RoomKind.Antechamber);
        var level = generated.Level;
        var world = new GameWorld(level, generated.Seed, Balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well, generated.Teleporters)
        {
            LevelName = LevelZero.Name,
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
        var door = world.Doors.Single(door => door.Kind == DoorKind.Boss);
        var middle = ((door.BoxMin + door.BoxMax) / 2f) with { Y = door.BoxMin.Y };

        // Out of the portal towards the antechamber: along the passage, to the side of the antechamber's floor.
        var along = door.Side is RoomSide.North or RoomSide.South ? Vector3.UnitZ : Vector3.UnitX;
        var roomMiddle = new Vector3(
            ((float)antechamber.FloorCells.Average(cell => cell.X) + 0.5f) * Level.CellSize,
            0f,
            ((float)antechamber.FloorCells.Average(cell => cell.Z) + 0.5f) * Level.CellSize);
        var towardsAntechamber = Vector3.Dot(roomMiddle - middle, along) > 0f ? along : -along;

        var look = middle + new Vector3(0f, PortalLookHeight, 0f);
        if (open)
        {
            world.Player.PlaceAt(middle + (towardsAntechamber * Level.CellSize));
            Face(world.Player, look);
            world.Tick(PlayerInput.None with { Interact = true });
            for (var tick = 0; tick < SimulationClock.SecondsToTicks(Balance.Doors.BossOpenTime) && door.OpenFraction < 1f; tick++)
            {
                world.Tick(PlayerInput.None);
            }

            if (door.OpenFraction < 1f)
            {
                throw new InvalidOperationException("The boss portal did not swing open on F.");
            }
        }

        if (gormInDoorway)
        {
            var gorm = world.Gorm ?? throw new InvalidOperationException("Level 0 has no Gorm.");
            ((IEnemy)gorm).PlaceAt(middle - (towardsAntechamber * Level.CellSize));
        }

        world.Player.PlaceAt(middle + ((fromBossRoom ? -towardsAntechamber : towardsAntechamber) * metres));
        Face(world.Player, look);
        return world;
    }

    /// <summary>The height above the floor the boss portal scenes look at: between the leaves' top fitting and the arch.</summary>
    public const float PortalLookHeight = 2.4f;

    /// <summary>
    /// Level 0 with the player in the boss room, on the floor cell nearest to <paramref name="metres"/> from Gorm that
    /// sees him, looking at him.
    /// </summary>
    public GameWorld BeforeGorm(float metres) => BeforeGorm(metres, Balance);

    /// <summary>As <see cref="BeforeGorm(float)"/>, but with the highest health of the player <paramref name="maxHealth"/> (issue #973).</summary>
    public GameWorld BeforeGorm(float metres, int maxHealth) =>
        BeforeGorm(metres, Balance with { Player = Balance.Player with { MaxHealth = maxHealth } });

    private GameWorld BeforeGorm(float metres, Balance balance)
    {
        var (generated, room) = FirstRoom(RoomKind.Boss);
        var level = generated.Level;
        var gorm = level.BossPositions.Single();
        var head = gorm + new Vector3(0f, LookHeight, 0f);
        var cell = BestPlace(level, room, head, cell => MathF.Abs(Vector3.Distance(level.CellCenter(cell.X, cell.Z), gorm) - metres));

        var world = World(generated, cell, balance);
        Face(world.Player, Middle(world.Gorm!.Body));
        return world;
    }

    /// <summary>
    /// Level 0 with the player in the boss room after the fight (issue #300): Gorm is dead before the first tick, so the
    /// room is cleared on the first tick and the spiral staircase begins to rise, as in the game. The
    /// player stands on the floor cell nearest to <paramref name="metres"/> from the foot of the staircase that sees its
    /// middle, looking there (half its height above the floor). <paramref name="ceiling"/>: the ceiling of the boss room
    /// instead of its template's (issue #1405).
    /// </summary>
    public GameWorld AfterGorm(float metres) => AfterGorm(metres, Balance);

    /// <summary>As <see cref="AfterGorm(float)"/>, under a boss room ceiling at <paramref name="ceiling"/>.</summary>
    public GameWorld AfterGorm(float metres, float ceiling) => AfterGorm(metres, Balance, ceiling);

    /// <summary>As <see cref="AfterGorm(float)"/>, in a world with other balancing values.</summary>
    public GameWorld AfterGorm(float metres, Balance balance, float ceiling = RoomTemplate.RoomCeilingHeight)
    {
        var (generated, room) = FirstRoom(RoomKind.Boss);
        generated = generated with
        {
            Level = generated.Level.WithCells(room.FloorCells.Select(cell => (cell.X, cell.Z, generated.Level[cell.X, cell.Z] with { CeilingHeight = ceiling }))),
        };
        var level = generated.Level;
        var foot = Stairs.PlaceIn(level, room.FloorCells);
        var middle = foot + new Vector3(0f, ceiling / 2f, 0f);
        var cell = BestPlace(level, room, middle, cell => MathF.Abs(Vector3.Distance(level.CellCenter(cell.X, cell.Z), foot) - metres));

        var world = World(generated, cell, balance);
        world.Gorm!.TakeDamage(world.Gorm.Health, new List<GameEvent>());
        Face(world.Player, middle);
        return world;
    }

    /// <summary>
    /// A bare hall (hand-made, so its enemies are awake) with one figure - 'G' ghoul, 'B' bat, 'T' Gorm, 'D' dummy -
    /// <paramref name="metres"/> in front of the player (a multiple of 2, the cell size), looking at it. The ceiling
    /// lies at <paramref name="ceiling"/> (default: as high as a corridor; Gorm's boss room: <see cref="RoomTemplate.RoomCeilingHeight"/>).
    /// The floor shows texture <paramref name="floor"/> (default A, like every hand-made level); walls and ceiling stay A.
    /// <paramref name="balance"/>: other balancing values than the studio's for this one world - for a picture of
    /// something the game's values no longer show by themselves (a knife in the first wall it meets, issue #822).
    /// </summary>
    public GameWorld Arena(char figure, int metres, float ceiling = Cell.DefaultCeilingHeight, TextureVariant floor = TextureVariant.A, Balance? balance = null) =>
        ArenaOf(HallText(metres, x => x == HallWidth / 2 ? figure : null), ceiling, floor, balance ?? Balance);

    /// <summary>
    /// The bare hall of <see cref="Arena"/> with a crypt warden <paramref name="metres"/> in front of the player (issue #335);
    /// the warden has no symbol in a map, so it is set into the level by its cell.
    /// </summary>
    public GameWorld ArenaCryptWarden(int metres, float ceiling = Cell.DefaultCeilingHeight) =>
        ArenaOf(HallText(metres, _ => null), ceiling, TextureVariant.A, Balance, [(HallWidth / 2, 2 + (metres / (int)Level.CellSize))]);

    /// <summary>
    /// A warden that only casts its light ring (issue #1566) - no blow, hardly a step - with the player
    /// <paramref name="metres"/> in front of it, looking at it.
    /// </summary>
    public GameWorld ArenaCryptWardenRing(float metres)
    {
        var values = Balance with { CryptWarden = Balance.CryptWarden with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f } };
        var world = ArenaOf(HallText(4, _ => null), Cell.DefaultCeilingHeight, TextureVariant.A, values, [(HallWidth / 2, 4)]);
        var warden = world.CryptWardens[0];
        world.Player.PlaceAt(warden.Position + (Vector3.Normalize(world.Player.Position - warden.Position) * metres));
        Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.4f, 0f));
        return world;
    }

    /// <summary>
    /// The warden of <see cref="ArenaCryptWardenRing"/> with <paramref name="hurt"/> (1 to 3) wounded ghouls in its ring that
    /// stand still and do no harm (issue #1608): the ring heals them. The player stands 4.8 m in front of the warden. With
    /// <paramref name="secondWarden"/> a wounded warden stands behind it as well, too far from the player to ring itself.
    /// </summary>
    public GameWorld ArenaCryptWardenRingHeal(int hurt, bool secondWarden = false)
    {
        var values = Balance with
        {
            CryptWarden = Balance.CryptWarden with { AttackReach = 0.1f, HitReach = 0.1f, Speed = 0.01f },
            Ghoul = Balance.Ghoul with { Speed = 0.01f, AttackDamage = 0 },
        };
        (int X, int Z)[] cells = [((HallWidth / 2) - 1, 3), ((HallWidth / 2) + 1, 3), ((HallWidth / 2) + 1, 4)];
        (int X, int Z)[] wardens = [(HallWidth / 2, 4), ((HallWidth / 2) + 1, 5)];
        var level = LevelParser.Parse(HallText(4, _ => null))
            .WithEnemies(cells.Take(hurt), [], null, wardens.Take(secondWarden ? 2 : 1));
        var world = new GameWorld(level, Seed, values);
        foreach (var ghoul in world.Ghouls)
        {
            ghoul.TakeDamage(ghoul.MaxHealth / 2, []);
        }

        foreach (var other in world.CryptWardens.Skip(1))
        {
            other.TakeDamage(other.MaxHealth / 2, []);
        }

        var warden = world.CryptWardens[0];
        world.Player.PlaceAt(warden.Position + (Vector3.Normalize(world.Player.Position - warden.Position) * 4.8f));
        Face(world.Player, warden.Position + new Vector3(0f, CryptWardenLook.Height * 0.3f, 0f));
        return world;
    }

    /// <summary>
    /// The bare hall of <see cref="Arena"/>, with a step (issue #785): every column beyond the figure's (larger x) is a
    /// platform of 0.25 m. The figure stands on the step's edge, its middle <paramref name="overhang"/> metres out over the
    /// lower floor - where it still stands on the step - and the player looks at it.
    /// </summary>
    public GameWorld ArenaAtStep(char figure, int metres, float overhang, float ceiling = Cell.DefaultCeilingHeight)
    {
        var text = HallText(metres, x => x == HallWidth / 2 ? figure : null);
        var stepped = string.Join('\n', text.Split('\n').Select(row =>
            new string(row.Select((symbol, x) => x > HallWidth / 2 && symbol == '.' ? '1' : symbol).ToArray())));
        var world = ArenaOf(stepped, ceiling, TextureVariant.A, Balance);

        var enemy = world.Enemies.Single();
        var edge = ((HallWidth / 2) + 1) * Level.CellSize;
        var step = world.Level[(HallWidth / 2) + 1, Level.ToGrid(0f, enemy.Body.Position.Z).Z].FloorHeight;
        enemy.PlaceAt(new Vector3(edge - overhang, step, enemy.Body.Position.Z));
        Face(world.Player, Middle(enemy.Body));
        return world;
    }

    /// <summary>
    /// A bare hall of 7 by 9 cells whose surfaces all show <paramref name="look"/> (issue #891): the player stands near one
    /// end and looks at the far wall (<paramref name="where"/> = Wall), at the floor in front of them or at the ceiling over
    /// the middle of the hall - to see one texture the way the game draws it.
    /// </summary>
    public GameWorld TextureHall(RoomLook look, SurfaceKind where)
    {
        const int Width = 7;
        const int Depth = 9;
        var text = new StringBuilder();
        for (var z = 0; z < Depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                text.Append(x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == 1 ? 'P' : '.');
            }

            text.Append((char)10);
        }

        var level = LevelParser.Parse(text.ToString());
        var world = new GameWorld(level, Seed, Balance)
        {
            Surfaces = SurfaceVariants.Of(
                [look],
                (from x in Enumerable.Range(0, level.Width) from z in Enumerable.Range(0, level.Depth) select (x, z)).ToDictionary(cell => cell, _ => 0)),
        };
        var eye = world.Player.EyePosition;
        var target = where switch
        {
            SurfaceKind.Wall => new Vector3(eye.X, eye.Y, (Depth - 1) * Level.CellSize),
            SurfaceKind.Floor => new Vector3(eye.X, 0f, eye.Z + 3.5f),
            SurfaceKind.Ceiling => new Vector3(eye.X, Cell.DefaultCeilingHeight, eye.Z + 3f),
            _ => throw new ArgumentOutOfRangeException(nameof(where), where, null),
        };
        Face(world.Player, target);
        return world;
    }

    private GameWorld ArenaOf(string text, float ceiling, TextureVariant floor, Balance balance, IEnumerable<(int X, int Z)>? wardenCells = null)
    {
        var level = LevelParser.Parse(text);
        if (wardenCells is not null)
        {
            level = level.WithEnemies([], [], null, wardenCells);
        }

        if (ceiling != Cell.DefaultCeilingHeight)
        {
            level = level.WithCells(
                from x in Enumerable.Range(0, level.Width)
                from z in Enumerable.Range(0, level.Depth)
                where !level[x, z].IsSolid
                select (x, z, level[x, z] with { CeilingHeight = ceiling }));
        }

        var world = new GameWorld(level, Seed, balance)
        {
            Surfaces = floor == TextureVariant.A ? SurfaceVariants.Plain : SurfaceVariants.Of(
                [new RoomLook(TextureVariant.A, floor, TextureVariant.A)],
                (from x in Enumerable.Range(0, level.Width) from z in Enumerable.Range(0, level.Depth) select (x, z)).ToDictionary(cell => cell, _ => 0)),
        };
        var target = world.Targets.Single();
        Face(world.Player, Middle(target.Body));
        return world;
    }

    /// <summary>
    /// The bare hall of <see cref="Arena"/> with two figures of <paramref name="figure"/> side by side, 4 m apart (one cell
    /// left and right of the middle), <paramref name="metres"/> in front of the player, who looks between them - to
    /// compare two of a kind (issue #509: a chilled and a stunned ghoul).
    /// </summary>
    public GameWorld ArenaPair(char figure, int metres, Balance? balance = null)
    {
        var level = LevelParser.Parse(HallText(metres, x => Math.Abs(x - (HallWidth / 2)) == 2 ? figure : null));
        var world = new GameWorld(level, Seed, balance ?? Balance) { Surfaces = SurfaceVariants.Plain };
        var middles = world.Targets.Select(target => Middle(target.Body)).ToList();
        Face(world.Player, (middles[0] + middles[1]) / 2f);
        return world;
    }

    /// <summary>
    /// The bare hall of <see cref="Arena"/> with three figures of <paramref name="figure"/> side by side, as far apart as in
    /// <see cref="ArenaPair"/> (the middle one and one on each side of it), <paramref name="metres"/> in front of the player, who looks at the
    /// middle one - to compare three statuses at once (issue #889: frost, sparks and flames at 8 m). The first figure of
    /// the world (smaller x) stands on the player's right.
    /// </summary>
    public GameWorld ArenaTriple(char figure, int metres)
    {
        var level = LevelParser.Parse(HallText(metres, x => Math.Abs(x - (HallWidth / 2)) is 0 or 2 ? figure : null));
        var world = new GameWorld(level, Seed, Balance) { Surfaces = SurfaceVariants.Plain };
        var middles = world.Targets.Select(target => Middle(target.Body)).ToList();
        Face(world.Player, (middles[0] + middles[^1]) / 2f);
        return world;
    }

    /// <summary>
    /// The bare hall of <see cref="ArenaTriple"/> with three ghouls of which exactly one is the stronger variant (an elite,
    /// issue #1315): to see the health bars of the classes side by side. Which one it is, is rolled with the studio's seed;
    /// the chances below are tried until the roll gives exactly one variant.
    /// </summary>
    public GameWorld ArenaTripleOneElite(int metres)
    {
        foreach (var chance in new[] { 0.5f, 0.3f, 0.7f, 0.2f, 0.8f, 0.1f, 0.9f })
        {
            var level = LevelParser.Parse(HallText(metres, x => Math.Abs(x - (HallWidth / 2)) is 0 or 2 ? 'G' : null));
            var world = new GameWorld(level, Seed, WithStrongGhouls(chance)) { Surfaces = SurfaceVariants.Plain };
            if (world.Ghouls.Count(ghoul => ghoul.IsVariant) == 1)
            {
                var middles = world.Targets.Select(target => Middle(target.Body)).ToList();
                Face(world.Player, (middles[0] + middles[^1]) / 2f);
                return world;
            }
        }

        throw new InvalidOperationException("No chance gives exactly one stronger ghoul out of three with this seed.");
    }

    /// <summary>
    /// The bare hall of <see cref="Arena"/> with five figures of <paramref name="figure"/> side by side, one cell (2 m) apart,
    /// <paramref name="metres"/> in front of the player, who looks at the middle one - to compare five statuses at once
    /// (issue #890: frost, sparks, flames, mark and leech at 8 m). The first figure of the world (smaller x) stands on the
    /// player's right.
    /// </summary>
    public GameWorld ArenaFive(char figure, int metres)
    {
        var level = LevelParser.Parse(HallText(metres, x => Math.Abs(x - (HallWidth / 2)) <= 2 ? figure : null));
        var world = new GameWorld(level, Seed, Balance) { Surfaces = SurfaceVariants.Plain };
        var middles = world.Targets.Select(target => Middle(target.Body)).ToList();
        Face(world.Player, (middles[0] + middles[^1]) / 2f);
        return world;
    }

    /// <summary>The studio's balancing with every ghoul the stronger variant (issue #851), wherever it stands.</summary>
    public Balance WithStrongGhouls(float chance = 1f)
    {
        var variant = Balance.Variants.Ghoul with { MinDistance = 0, Chance = chance, ChancePerStep = 0f, MaxChance = chance };
        return Balance with { Variants = Balance.Variants with { Ghoul = variant } };
    }

    /// <summary>The bare hall of <see cref="Arena"/> with one ghoul, the stronger variant (issue #851).</summary>
    public GameWorld ArenaStrongGhoul(int metres) => Arena('G', metres, balance: WithStrongGhouls());

    /// <summary>
    /// The bare hall of <see cref="ArenaPair"/> with two ghouls: the stronger variant on the player's right (the first
    /// ghoul of the world, smaller x) and an ordinary one on the left, to compare the two (issue #851). Which of them is
    /// the variant is rolled with the studio's seed; the chances below are tried until the roll gives this pair.
    /// </summary>
    public GameWorld ArenaStrongAndOrdinaryGhoul(int metres)
    {
        foreach (var chance in new[] { 0.5f, 0.3f, 0.7f, 0.2f, 0.8f, 0.1f, 0.9f })
        {
            var world = ArenaPair('G', metres, WithStrongGhouls(chance));
            if (world.Ghouls[0].IsVariant && !world.Ghouls[1].IsVariant)
            {
                return world;
            }
        }

        throw new InvalidOperationException("No chance gives a stronger ghoul on the right and an ordinary one on the left with this seed.");
    }

    // Width of the bare hall of Arena and ArenaPair, in cells.
    private const int HallWidth = 9;

    // The map of that hall: the player in the middle of row 2, a figure in the row metres in front of them on every
    // column figureAt gives one for. Room to all sides: the walls stay out of the way of the figures, and the fog shows
    // how far the light reaches.
    private static string HallText(int metres, Func<int, char?> figureAt)
    {
        if (metres <= 0 || metres % (int)Level.CellSize != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(metres), metres, "The distance must be a positive multiple of the cell size (2 m).");
        }

        const int PlayerRow = 2;
        var figureRow = PlayerRow + (metres / (int)Level.CellSize);
        var depth = figureRow + 4;
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < HallWidth; x++)
            {
                var wall = x == 0 || z == 0 || x == HallWidth - 1 || z == depth - 1;
                text.Append(wall ? '#'
                    : x == HallWidth / 2 && z == PlayerRow ? 'P'
                    : z == figureRow && figureAt(x) is { } figure ? figure
                    : '.');
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// A bare hall with five chests side by side, 4 m in front of the player, their fronts towards them: there is one kind
    /// of chest (issue #1306), so they differ only by the lock - locked and unlocked by turns, the first one unlocked and
    /// open (issue #249).
    /// </summary>
    public GameWorld ChestRow()
    {
        const int Width = 9;
        const int Depth = 8;
        const int PlayerRow = 2;
        const int ChestRow = PlayerRow + 2;
        var text = new StringBuilder();
        for (var z = 0; z < Depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                var wall = x == 0 || z == 0 || x == Width - 1 || z == Depth - 1;
                text.Append(wall ? '#' : x == Width / 2 && z == PlayerRow ? 'P' : '.');
            }

            text.Append('\n');
        }

        // Looking towards +z, +x lies on the left: the open one stands rightmost, then locked and unlocked by turns.
        bool[] locks = [true, false, true, false, true];
        var chests = locks
            .Select((locked, index) => new ChestPlan(2 + index, ChestRow, 0, ItemTier.Common, locked,
                RisesWhenCleared: false, ChestFront.MinusZ))
            .ToList();
        var world = new GameWorld(LevelParser.Parse(text.ToString()), Seed, Balance, chests: chests);
        var open = world.Chests[0];
        open.Unlock();
        open.OpenAtOnce();
        Face(world.Player, world.Chests[2].Position + new Vector3(0f, Chest.Height / 2f, 0f));
        return world;
    }

    /// <summary>
    /// A bare hall with two chests side by side, a little over 3 m in front of the player, their fronts towards them (issue
    /// #1338): on the left a locked one, on the right an unlocked one. <paramref name="lockedTicks"/> and
    /// <paramref name="unlockedTicks"/> say how far each is in its opening (see <see cref="ChestOpening"/>): below 0 it
    /// stays closed, otherwise F was pressed that many ticks ago; <paramref name="openRight"/> instead sets the right one
    /// open with its lid at the end.
    /// </summary>
    public GameWorld ChestPair(int lockedTicks, int unlockedTicks, bool openRight)
    {
        const int Width = 9;
        const int Depth = 8;
        const int ChestRow = 4;
        var text = new StringBuilder();
        for (var z = 0; z < Depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                text.Append(x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == 2 ? 'P' : '.');
            }

            text.Append('\n');
        }

        // Looking towards +z, +x lies on the left: the locked chest (x = 5) is on the left, the unlocked one (x = 3) on the right.
        var chests = new List<ChestPlan>
        {
            new(5, ChestRow, 0, ItemTier.Common, true, RisesWhenCleared: false, ChestFront.MinusZ),
            new(3, ChestRow, 0, ItemTier.Common, false, RisesWhenCleared: false, ChestFront.MinusZ),
        };
        var world = new GameWorld(LevelParser.Parse(text.ToString()), Seed, Balance, chests: chests);
        var player = world.Player;
        player.PlaceAt(new Vector3(Width / 2f * Level.CellSize, 0f, (ChestRow + 0.5f) * Level.CellSize - 3.2f));
        var locked = world.Chests[0];
        var unlocked = world.Chests[1];
        if (openRight)
        {
            unlocked.OpenAtOnce();
        }

        // The one further in its opening starts first; the world runs until both have their ticks.
        var starts = new[] { (Chest: locked, Ticks: lockedTicks), (Chest: unlocked, Ticks: openRight ? -1 : unlockedTicks) }
            .Where(start => start.Ticks >= 0).ToList();
        for (var left = starts.Count > 0 ? starts.Max(start => start.Ticks) : 0; left >= 0; left--)
        {
            foreach (var start in starts.Where(start => start.Ticks == left))
            {
                start.Chest.Unlock();
                start.Chest.Open(player.Position);
            }

            if (left > 0)
            {
                world.Tick(PlayerInput.None);
            }
        }

        Face(world.Player, new Vector3(Width / 2f * Level.CellSize, Chest.Height / 2f, (ChestRow + 0.5f) * Level.CellSize));
        return world;
    }

    private static bool HasLyingModel(Equipment piece) =>
        (piece.Weapon is { } kind && WeaponLoot.WithModel.Contains(kind)) || (piece.Item is { } item && ItemLoot.WithModel.Contains(item));

    /// <summary>
    /// A bare hall with one unlocked chest 2.4 m in front of the player, its front towards them, in the middle of the reveal
    /// of its contents (issue #1339, <see cref="ChestReveal"/>): <paramref name="tick"/> ticks after the lid was open. It holds
    /// <paramref name="piece"/> if one is named, otherwise a piece of <paramref name="tier"/> that lies as a model (a weapon or an
    /// item with one; before issue #1312 only weapons counted, so Epic got an axe as a plain bar) - so its reveal is that of the tier.
    /// The world has run tick by tick up to there.
    /// </summary>
    public GameWorld ChestRevealing(ItemTier tier, int tick, Equipment? piece = null)
    {
        const int Width = 9;
        const int Depth = 8;
        const int ChestRow = 4;
        var text = new StringBuilder();
        for (var z = 0; z < Depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                text.Append(x == 0 || z == 0 || x == Width - 1 || z == Depth - 1 ? '#' : x == Width / 2 && z == 2 ? 'P' : '.');
            }

            text.Append('\n');
        }

        var plan = new ChestPlan(Width / 2, ChestRow, 0, tier, false, RisesWhenCleared: false, ChestFront.MinusZ);
        var world = new GameWorld(LevelParser.Parse(text.ToString()), Seed, Balance, chests: [plan]);
        var player = world.Player;
        player.PlaceAt(new Vector3((Width / 2 + 0.5f) * Level.CellSize, 0f, (ChestRow + 0.5f) * Level.CellSize - 2.4f));
        var chest = world.Chests[0];
        world.FillChest(chest, piece ?? Equipment.All.Where(candidate => candidate.Tier == tier)
            .OrderByDescending(HasLyingModel).First());
        chest.Open(player.Position);
        for (var ticks = 0; ticks < Chest.TotalOpeningTicks(false) + tick; ticks++)
        {
            world.Tick(PlayerInput.None);
        }

        Face(world.Player, new Vector3(player.Position.X, 0.9f, (ChestRow + 0.5f) * Level.CellSize));
        return world;
    }

    /// <summary>
    /// A bare hall with Sirius' Relief in its middle, <paramref name="cells"/> cells (2 m each) in front of the player, who
    /// looks at its middle (issues #438, #716). <paramref name="spent"/>: it has been used already and stands dry. The
    /// player carries <paramref name="silver"/> silver; with less than a throw costs the hint says so.
    /// </summary>
    public GameWorld Well(bool spent, int cells = 2, int silver = 0) => WellHall(Balance, spent, cells, silver);

    internal GameWorld WellHall(Balance balance, bool spent, int cells, int silver)
    {
        const int Width = 9;
        const int PlayerRow = 2;
        var wellRow = PlayerRow + cells;
        var depth = Math.Max(8, wellRow + 3);
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                var wall = x == 0 || z == 0 || x == Width - 1 || z == depth - 1;
                text.Append(wall ? '#' : x == Width / 2 && z == PlayerRow ? 'P' : '.');
            }

            text.Append('\n');
        }

        var world = new GameWorld(LevelParser.Parse(text.ToString()), Seed, balance, well: new WellPlan(Width / 2, wellRow, 0));
        world.Player.AddSilver(silver);
        if (spent)
        {
            world.Well!.RunDry();
        }

        Face(world.Player, world.Well!.Position + new Vector3(0f, WellOfSirius.Height / 2f, 0f));
        return world;
    }

    /// <summary>
    /// The same hall after a throw that hit (issue #438), played out: the player stands 2 m from the dry well, the piece
    /// rests at its rim and is offered with F.
    /// </summary>
    public GameWorld WellGift()
    {
        var sure = Balance with { Well = Balance.Well with { HitChance = 1f } };
        var world = WellHall(sure, spent: false, cells: 1, silver: sure.Well.Price);
        world.Tick(PlayerInput.None with { Interact = true });
        var drop = world.EquipmentDrops[^1];
        for (var tick = 0; !world.Well!.IsDry && tick < WellThrowTiming.DryTick(hit: true, drop.Piece.Tier); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Face(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        return world;
    }

    /// <summary>
    /// A long bare hall with a teleporter <paramref name="metres"/> in front of the player, its show side towards the
    /// player, who looks at its mirrors (issues #480, #1575). <paramref name="unlocked"/>: it has been found already.
    /// </summary>
    public GameWorld TeleporterHall(float metres, bool unlocked)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(metres, 2f);
        var cells = (int)MathF.Ceiling(metres / Level.CellSize);
        const int Width = 9;
        const int PlayerRow = 2;
        var depth = PlayerRow + cells + 3;
        var text = new StringBuilder();
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < Width; x++)
            {
                var wall = x == 0 || z == 0 || x == Width - 1 || z == depth - 1;
                text.Append(wall ? '#' : x == Width / 2 && z == PlayerRow ? 'P' : '.');
            }

            text.Append('\n');
        }

        var world = new GameWorld(LevelParser.Parse(text.ToString()), Seed, Balance,
            teleporters: [new TeleporterPlan(Width / 2, PlayerRow + cells, 0, TeleporterSite.Start) { Facing = new Vector2(0f, -1f) }]);
        var teleporter = world.Teleporters[0];
        if (unlocked)
        {
            teleporter.Unlock();
        }

        // The player's cell is the nearest whole one; the last bit forward makes the distance exact.
        world.Player.PlaceAt(teleporter.Position - new Vector3(0f, 0f, metres));
        Face(world.Player, teleporter.Position + new Vector3(0f, TeleporterLook.LookHeight, 0f));
        return world;
    }

    /// <summary>
    /// The player on a teleporter of the bare hall, a step from its middle towards the open side, looking at the tall mirror
    /// behind it (issue #1575): the teleporter is in use.
    /// </summary>
    public GameWorld OnTeleporter()
    {
        var world = TeleporterHall(2f, unlocked: true);
        var teleporter = world.Teleporters[0];
        world.Player.PlaceAt(teleporter.Position + (teleporter.Facing * 0.6f));
        Face(world.Player, teleporter.Position - (teleporter.Facing * 0.8f) + new Vector3(0f, TeleporterLook.LookHeight, 0f));
        return world;
    }

    /// <summary>
    /// <see cref="AtStartTeleporter"/> with the player a step from the middle of the plate towards its open side, looking
    /// at the tall mirror (issue #1808: a travel as a player would see it).
    /// </summary>
    public GameWorld BeforeTheStartMirror()
    {
        var world = AtStartTeleporter(sealBossGate: false);
        var teleporter = world.TeleporterUnder(world.Player)!;
        world.Player.PlaceAt(teleporter.Position + (teleporter.Facing * 0.6f));
        Face(world.Player, teleporter.Position - (teleporter.Facing * 0.8f) + new Vector3(0f, TeleporterLook.LookHeight, 0f));
        return world;
    }

    /// <summary>
    /// Level 0 with every room on the map and every teleporter found, the player on the one in the start hall (issue
    /// #480: the destination choice). <paramref name="sealBossGate"/>: the boss-gate teleporter stands in a combat room,
    /// that room sealed with its enemies alive, as if another player fought there (co-op) - so the picture shows a sealed
    /// destination (see <see cref="WithBossGateInCombatRoom"/>).
    /// </summary>
    public GameWorld AtStartTeleporter(bool sealBossGate)
    {
        var world = sealBossGate
            ? Enumerable.Range(Seed, SeedsToTry).Select(WithBossGateInCombatRoom).FirstOrDefault(world => world is not null && BossGateInCombatRoom(world))
                ?? throw new InvalidOperationException("No seed has a combat room with enemies in front of the antechamber.")
            : StartRun();
        OnStartTeleporterWithAllFound(world);
        if (sealBossGate)
        {
            BossGateRoom(world)!.Seal();
        }

        return world;
    }

    /// <summary>
    /// As <see cref="AtStartTeleporter"/> with nothing sealed, on the level of <paramref name="seed"/>: seeds whose
    /// teleporters stand so that their names once covered each other or the legend (issue #1606).
    /// </summary>
    public GameWorld AtStartTeleporterOfSeed(int seed)
    {
        var world = _levelZero.NewRun(seed, Balance);
        OnStartTeleporterWithAllFound(world);
        return world;
    }

    // Every room on the map, every teleporter found, the player on the one in the start hall.
    private static void OnStartTeleporterWithAllFound(GameWorld world)
    {
        foreach (var room in world.Rooms)
        {
            room.Discover();
        }

        foreach (var teleporter in world.Teleporters)
        {
            teleporter.Unlock();
        }

        world.Player.PlaceAt(world.Teleporters.First(teleporter => teleporter.Plan.Site == TeleporterSite.Start).Position);
    }

    private static bool BossGateInCombatRoom(GameWorld world) => BossGateRoom(world) is { Kind: RoomKind.Combat, WaveCount: > 0 };

    /// <summary>
    /// The run of <paramref name="seed"/> with its boss-gate teleporter in the combat room in front of the antechamber, at
    /// that room's floor cell nearest to the antechamber's door that keeps two cells from every door - or null if a
    /// corridor lies in front of the antechamber. Since issue #565 the teleporter stands in the antechamber, which never
    /// seals; a sealed destination needs a teleporter in an arena, so the scene sets it where it stood before #565.
    /// </summary>
    private GameWorld? WithBossGateInCombatRoom(int seed)
    {
        var generated = _levelZero.Build(seed, Balance);
        var antechamber = generated.Rooms.Single(room => room.Kind == RoomKind.Antechamber);
        var entrance = generated.Doors.Single(door => door.Kind != DoorKind.Boss && door.Joins(antechamber.Index));
        var before = generated.Rooms[entrance.Beyond(antechamber.Index)];
        if (before.Kind != RoomKind.Combat)
        {
            return null;
        }

        var doors = generated.Doors.Where(door => door.Joins(before.Index)).ToList();
        var (x, z) = before.FloorCells
            .Where(cell => doors.All(door => Math.Max(Math.Abs(cell.X - door.X), Math.Abs(cell.Z - door.Z)) >= 2))
            .OrderBy(cell => ((cell.X - entrance.X) * (cell.X - entrance.X)) + ((cell.Z - entrance.Z) * (cell.Z - entrance.Z)))
            .ThenBy(cell => cell.Z)
            .ThenBy(cell => cell.X)
            .First();
        var teleporters = generated.Teleporters!
            .Select(plan => plan.Site == TeleporterSite.BossGate ? new TeleporterPlan(x, z, before.Index, TeleporterSite.BossGate) : plan)
            .ToList();
        return new GameWorld(generated.Level, seed, Balance, generated.Doors, generated.Rooms, generated.Chests, generated.Well, teleporters)
        {
            LevelName = LevelZero.Name,
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
    }

    private static RoomState? BossGateRoom(GameWorld world) =>
        world.Teleporters.FirstOrDefault(teleporter => teleporter.Plan.Site == TeleporterSite.BossGate) is { } gate
            ? world.Rooms.FirstOrDefault(room => room.Cells.Contains((gate.Plan.X, gate.Plan.Z)))
            : null;

    /// <summary>
    /// A bare hall cut in two by a wall with one door of <paramref name="kind"/> in it, <paramref name="cells"/> cells
    /// (2 m each, so 6 m by default, at most 5 cells) in front of the player, who looks at its middle (issue #245).
    /// <paramref name="sideways"/>: the wall runs North/South and the passage along X (the door model turned a quarter).
    /// <paramref name="open"/>: the door is opened by the player before the first tick - its leaves swing away from them
    /// while the scene's ticks run. <paramref name="fromBehind"/>: seen from the room behind the door, 4 m from it - for
    /// an iron door the treasure room (issue #1574); it is still opened from the front.
    /// <paramref name="ceilings"/>: the ceiling before the door and behind it (issue #1405); the doorway keeps its own.
    /// </summary>
    public GameWorld DoorHall(
        DoorKind kind, bool sideways = false, bool open = false, int cells = 3, bool grate = false, bool fromBehind = false,
        (float Near, float Far)? ceilings = null)
    {
        const int Width = 9;
        const int Depth = 10;
        const int Middle = Width / 2;
        const int DoorRow = 6;
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cells, DoorRow - 1);
        var playerRow = DoorRow - cells;
        // The doorway is as wide as the door's model (the boss portal, issue #568: two cells, east of the middle).
        var doorColumns = Enumerable.Range(Middle, DoorFrameLook.CellsWide(kind)).ToList();
        var text = new StringBuilder();
        for (var row = 0; row < Depth; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                // Built along Z; sideways the map is mirrored on its diagonal afterwards (rows become columns).
                var outer = row == 0 || column == 0 || row == Depth - 1 || column == Width - 1;
                var wall = outer || (row == DoorRow && !doorColumns.Contains(column));
                text.Append(wall ? '#' : row == playerRow && column == Middle ? 'P' : '.');
            }

            text.Append('\n');
        }

        var map = sideways ? Transposed(text.ToString()) : text.ToString();
        var doorCells = doorColumns.Select(column => sideways ? (X: DoorRow, Z: column) : (X: column, Z: DoorRow)).ToList();
        LevelDoor[] doors =
        [
            new(doorCells[0].X, doorCells[0].Z, 0, 1, sideways ? RoomSide.East : RoomSide.South, kind) { MoreCells = doorCells.Skip(1).ToList(), HasGrate = grate },
        ];

        // The hall is as high as the door's frame (6 m for the boss portal), so no ceiling cuts into it.
        var parsed = LevelParser.Parse(map);
        var high = DoorFrameLook.Height(kind);
        var level = parsed.WithCells(Enumerable.Range(0, parsed.Width)
            .SelectMany(cx => Enumerable.Range(0, parsed.Depth).Select(cz => (X: cx, Z: cz)))
            .Where(cell => !parsed[cell.X, cell.Z].IsSolid && parsed[cell.X, cell.Z].CeilingHeight < high)
            .Select(cell => (cell.X, cell.Z, parsed[cell.X, cell.Z] with { CeilingHeight = high })));
        if (ceilings is { } two)
        {
            level = level.WithCells(
                from cx in Enumerable.Range(0, level.Width)
                from cz in Enumerable.Range(0, level.Depth)
                let row = sideways ? cx : cz
                where !level[cx, cz].IsSolid && row != DoorRow
                select (cx, cz, level[cx, cz] with { CeilingHeight = row < DoorRow ? two.Near : two.Far }));
        }

        var world = new GameWorld(level, Seed, Balance, doors);
        var door = world.Doors[0];
        var doorMiddle = (door.BoxMin + door.BoxMax) / 2f;
        if (open)
        {
            // The regular way, as in the game: one cell before the door, a key in hand for a locked one, F for one
            // tick - so the level, the events and the key are exactly as after a real opening. Then back to the start.
            var start = world.Player.Position;
            var (beforeX, beforeZ) = sideways ? (DoorRow - 1, Middle) : (Middle, DoorRow - 1);
            world.Player.PlaceAt(world.Level.CellCenter(beforeX, beforeZ));
            Face(world.Player, doorMiddle);
            if (kind == DoorKind.Locked)
            {
                world.Player.AddKeys(1);
            }

            world.Tick(PlayerInput.None with { Interact = true });
            if (!door.IsOpen)
            {
                throw new InvalidOperationException($"The {kind} door of the door hall did not open on F.");
            }

            world.Player.PlaceAt(start);
        }

        if (fromBehind)
        {
            var (behindX, behindZ) = sideways ? (DoorRow + 2, Middle) : (Middle, DoorRow + 2);
            world.Player.PlaceAt(world.Level.CellCenter(behindX, behindZ));
        }

        Face(world.Player, doorMiddle);
        return world;
    }

    /// <summary>
    /// Level 0 from <paramref name="seed"/> with the player before its first door of <paramref name="kind"/>, on the
    /// floor cell 4 to 6 m in front of it (along its passage) that sees it, looking at it - a door as the generator
    /// placed it, between its rooms (issue #245).
    /// </summary>
    /// <exception cref="InvalidOperationException">If the level has no such door or no place before it.</exception>
    public GameWorld BeforeDoor(int seed, DoorKind kind)
    {
        var generated = _levelZero.Build(seed, Balance);
        var plan = generated.Doors.FirstOrDefault(door => door.Kind == kind)
            ?? throw new InvalidOperationException($"Level 0 with seed {seed} has no {kind} door.");
        var place = PlaceBefore(generated, plan, [2, 3, -2, -3])
            ?? throw new InvalidOperationException($"No place before the first {kind} door of level 0 with seed {seed}.");
        return LookingAt(generated, plan, place);
    }

    /// <summary>
    /// Level 0 with the player before an iron door without a padlock as the generator placed it (issue #1574): the first
    /// one without a grate, from seed <see cref="Seed"/> on, with a place 4 to 6 m away on both sides. The player stands in the corridor,
    /// or in the treasure room behind the door with <paramref name="fromTreasureRoom"/>, and has opened it with
    /// <paramref name="open"/> (its leaf still has to swing).
    /// </summary>
    /// <exception cref="InvalidOperationException">If no seed gives such a door.</exception>
    public GameWorld BeforeIronDoor(bool fromTreasureRoom, bool open)
    {
        for (var seed = Seed; seed < Seed + SeedsToTry; seed++)
        {
            var generated = _levelZero.Build(seed, Balance);
            foreach (var plan in generated.Doors.Where(door => door.Kind == DoorKind.Iron && !door.HasGrate))
            {
                // Side points to the room behind the door, for an iron door the treasure room.
                var into = plan.Side is RoomSide.East or RoomSide.South ? 1 : -1;
                if (PlaceBefore(generated, plan, [-2 * into, -3 * into]) is { } corridor && PlaceBefore(generated, plan, [2 * into, 3 * into]) is { } treasure)
                {
                    var world = LookingAt(generated, plan, fromTreasureRoom ? treasure : corridor);
                    if (open)
                    {
                        world.Doors.First(door => door.X == plan.X && door.Z == plan.Z).Open(world.Player.Position);
                    }

                    return world;
                }
            }
        }

        throw new InvalidOperationException($"No iron door with a place on both sides in {SeedsToTry} seeds.");
    }

    // The first floor cell, `steps` cells along the passage of the door, that sees it.
    private static (int X, int Z)? PlaceBefore(GeneratedLevel generated, LevelDoor plan, int[] steps)
    {
        var level = generated.Level;
        var target = level.CellCenter(plan.X, plan.Z) + new Vector3(0f, LookHeight, 0f);
        var alongX = plan.Side is RoomSide.East or RoomSide.West;
        var eye = new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
        return steps
            .Select(step => alongX ? (X: plan.X + step, Z: plan.Z) : (X: plan.X, Z: plan.Z + step))
            .Where(cell => cell.X >= 0 && cell.Z >= 0 && cell.X < level.Width && cell.Z < level.Depth && !level[cell.X, cell.Z].IsSolid)
            .Where(cell => !generated.Doors.Any(door => door.Cells.Contains((cell.X, cell.Z))))
            .Where(cell => LineOfSight.IsClear(level, level.CellCenter(cell.X, cell.Z) + eye, target))
            .Select(cell => ((int X, int Z)?)cell)
            .FirstOrDefault();
    }

    private GameWorld LookingAt(GeneratedLevel generated, LevelDoor plan, (int X, int Z) place)
    {
        var world = World(generated, place);
        var door = world.Doors.First(door => door.X == plan.X && door.Z == plan.Z);
        Face(world.Player, (door.BoxMin + door.BoxMax) / 2f);
        return world;
    }

    /// <summary>
    /// Level 0 with the player before a cracked wall as the generator placed it (issue #246): the first one, from seed
    /// <see cref="Seed"/> on, that fits. The player stands <paramref name="cells"/> cells (2 m each) straight out from the
    /// wall's middle and <paramref name="along"/> cells along it (a flat angle onto the face), on the side away from the
    /// secret room - or inside it with <paramref name="fromSecretRoom"/> - and looks at the middle of the face before them.
    /// <paramref name="variant"/>: only a face of that wall variant. <paramref name="sideways"/>: only a wall of an
    /// East/West door (its plates turned a quarter).
    /// </summary>
    /// <exception cref="InvalidOperationException">If no seed gives such a wall with such a place before it.</exception>
    public GameWorld BeforeCrackedWall(
        int cells, int along = 0, bool fromSecretRoom = false, TextureVariant? variant = null, bool sideways = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 1);
        for (var seed = Seed; seed < Seed + SeedsToTry; seed++)
        {
            var generated = _levelZero.Build(seed, Balance);
            var surfaces = SurfaceVariants.For(generated);
            var secretCells = generated.Rooms.Where(room => room.Kind == RoomKind.Secret).SelectMany(room => room.FloorCells).ToHashSet();
            foreach (var plan in generated.Doors.Where(door => door.Kind == DoorKind.Cracked))
            {
                if (sideways != (plan.Side is RoomSide.East or RoomSide.West))
                {
                    continue;
                }

                var (front, back) = CrackedWallLook.FaceCells(plan.X, plan.Z, plan.Side);
                var (frontVariant, backVariant) = CrackedWallLook.Variants(surfaces, plan.X, plan.Z, plan.Side);
                var faceFront = secretCells.Contains(front) == fromSecretRoom;
                var (face, faceVariant) = faceFront ? (front, frontVariant) : (back, backVariant);
                if (variant is { } wanted && faceVariant != wanted)
                {
                    continue;
                }

                if (Place(generated, plan, face, cells, along) is { } place)
                {
                    var world = World(generated, place.Cell);
                    Face(world.Player, place.Target);
                    return world;
                }
            }
        }

        throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
            $"No level 0 with seeds {Seed} to {Seed + SeedsToTry - 1} has a cracked wall with a place {cells} cells before it and {along} along it."));
    }

    // The cell `cells` out from the cracked wall `plan` on the side of its face cell `face` and `along` cells along the
    // wall, and the middle of that face at look height - if the cell is floor, no door, and sees the face.
    private static ((int X, int Z) Cell, Vector3 Target)? Place(GeneratedLevel generated, LevelDoor plan, (int X, int Z) face, int cells, int along)
    {
        var level = generated.Level;
        var (outX, outZ) = (face.X - plan.X, face.Z - plan.Z);
        var cell = (X: plan.X + (outX * cells) + (outZ * along), Z: plan.Z + (outZ * cells) + (outX * along));
        if (cell.X < 0 || cell.Z < 0 || cell.X >= level.Width || cell.Z >= level.Depth || level[cell.X, cell.Z].IsSolid
            || generated.Doors.Any(door => door.Cells.Contains((cell.X, cell.Z))))
        {
            return null;
        }

        // A hand's breadth in front of the face, so the line of sight does not end inside the wall.
        var target = level.CellCenter(plan.X, plan.Z) + (new Vector3(outX, 0f, outZ) * ((Level.CellSize / 2f) + 0.1f))
            + new Vector3(0f, LookHeight, 0f);
        var eye = level.CellCenter(cell.X, cell.Z) + new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
        return LineOfSight.IsClear(level, eye, target) ? (cell, target) : null;
    }

    // The map with rows and columns swapped.
    private static string Transposed(string map)
    {
        var lines = map.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var text = new StringBuilder();
        for (var column = 0; column < lines[0].Length; column++)
        {
            text.Append(string.Concat(lines.Select(line => line[column]))).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// Level 0 with a secret room of earth (issue #1416), the wall before it broken long ago and nobody left alive: the
    /// player's feet at <paramref name="feet"/>, their eyes on <paramref name="target"/>. Both in the metres of the room's
    /// plan (<see cref="RoomPlan"/>), so every scene shows the same however the room lies; z below 0 is outside the wall.
    /// <paramref name="earth"/>: how the earth lies on the walls. <paramref name="broken"/> false: the wall still stands.
    /// <paramref name="masonry"/>: only a room behind walls of that variant. <paramref name="mirrored"/>: a room that lies mirrored;
    /// by default one that does not, so that the pictures lie side by side with those of the sample.
    /// </summary>
    /// <exception cref="InvalidOperationException">If no seed gives such a room with 6 m of free floor before its wall.</exception>
    public GameWorld AtEarthRoom(
        Vector3 feet, Vector3 target, EarthLayout earth = EarthLayout.Mirrored, bool broken = true, TextureVariant? masonry = null, bool mirrored = false)
    {
        var (generated, plan, wall) = FirstEarthRoom(masonry, mirrored);
        // Without the rooms' state no fight can begin; the pictures are about the walls.
        var world = new GameWorld(
            generated.Level.WithEnemies([], []), generated.Seed, Balance, generated.Doors, rooms: null, generated.Chests)
        {
            Surfaces = SurfaceVariants.For(generated).WithEarth(earth),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
        if (broken)
        {
            BreakFromInside(world, plan, wall);
        }

        world.Player.PlaceAt(plan.PointInLevel(feet));
        Face(world.Player, plan.PointInLevel(target));
        return world;
    }

    // The regular way, as in the game: a fully charged blow from 2 m inside the room, then two seconds for the dust.
    private static void BreakFromInside(GameWorld world, RoomPlan plan, LevelDoor wall)
    {
        const int DustTicks = 2 * SimulationClock.TicksPerSecond;
        const int MostTicks = 10 * SimulationClock.TicksPerSecond;
        var middle = world.Level.CellCenter(wall.X, wall.Z);
        var inPlan = plan.PointInPlan(middle);
        world.Player.PlaceAt(plan.PointInLevel(inPlan with { Y = 0f, Z = 1.2f }));
        Face(world.Player, middle + new Vector3(0f, LookHeight, 0f));
        var door = world.Doors.Single(each => each.Kind == DoorKind.Cracked && each.Cells.Contains((wall.X, wall.Z)));
        var released = false;
        for (var tick = 0; tick < MostTicks && !door.IsOpen; tick++)
        {
            released |= world.Player.MeleeCharge is { IsCharging: true, Fraction: >= 1f };
            world.Tick(PlayerInput.None with { Melee = !released });
        }

        if (!door.IsOpen)
        {
            throw new InvalidOperationException("The wall of the earth room did not break.");
        }

        for (var tick = 0; tick < DustTicks; tick++)
        {
            world.Tick(PlayerInput.None);
        }
    }

    private (GeneratedLevel Level, RoomPlan Plan, LevelDoor Wall) FirstEarthRoom(TextureVariant? masonry, bool mirrored)
    {
        for (var seed = Seed; seed < Seed + SeedsToTry; seed++)
        {
            var generated = _levelZero.Build(seed, Balance);
            foreach (var room in generated.Rooms.Where(room => room.Kind == RoomKind.Secret && room.Fittings?.Plan is not null))
            {
                var plan = room.Fittings!.Plan!.Moved(FittingMove.By(room.X, room.Z));
                var wall = generated.Doors.Single(door => door.Joins(room.Index));
                var before = plan.PointInPlan(generated.Level.CellCenter(wall.X, wall.Z));
                var free = new[] { 1, 2, 3 }.All(cells => IsBareFloor(
                    generated, plan.PointInLevel(before - new Vector3(0f, 0f, cells * Level.CellSize))));

                if (free && plan.IsMirrored == mirrored
                    && (masonry is null || CrackedWallLook.Variants(SurfaceVariants.For(generated), wall.X, wall.Z, wall.Side).Front == masonry))
                {
                    return (generated, plan, wall);
                }
            }
        }

        throw new InvalidOperationException(string.Create(
            CultureInfo.InvariantCulture, $"No level 0 with seeds {Seed} to {Seed + SeedsToTry - 1} has a secret room of earth with free floor before it."));
    }

    // Floor with nothing on it: no door, no prop.
    private static bool IsBareFloor(GeneratedLevel generated, Vector3 place)
    {
        var (x, z) = Level.ToGrid(place.X, place.Z);
        return !generated.Level[x, z].IsSolid && !generated.Doors.Any(door => door.Cells.Contains((x, z)))
            && !generated.Rooms.Any(room => room.HasPropPlace((x, z)));
    }

    /// <summary>
    /// Turns <paramref name="player"/> to look at <paramref name="point"/> - through the normal look input (as if the
    /// mouse had moved exactly so far).
    /// </summary>
    public static void Face(Player player, Vector3 point)
    {
        ArgumentNullException.ThrowIfNull(player);
        var to = point - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
        var nod = player.View.PitchRadians - pitch;
        player.Look(new PlayerInput(Vector2.Zero, new Vector2(turn, nod) / ControlSettings.MouseSensitivity, false));
    }

    private static Vector3 Middle(CylinderBody body) => body.Position + new Vector3(0f, body.Height / 2f, 0f);

    // A run of level 0 on this level (without the level name banner), the player moved onto cell `cell` before the
    // first tick. Moved, not started there: treasure and secret rooms are wall for enemies, so no level may start a
    // player inside them.
    private GameWorld World(GeneratedLevel generated, (int X, int Z) cell, Balance? balance = null)
    {
        var world = new GameWorld(generated.Level, generated.Seed, balance ?? Balance, generated.Doors, generated.Rooms, generated.Chests)
        {
            Surfaces = SurfaceVariants.For(generated),
            WallTiles = WallTilePlacement.Place(generated),
            Fittings = generated.Fittings,
        };
        world.Player.PlaceAt(generated.Level.CellCenter(cell.X, cell.Z));
        return world;
    }

    // The floor cell of `room` with the lowest `cost` from whose eye height `target` is in sight (ties: north, then
    // west first) - or simply the cheapest if none sees it.
    private static (int X, int Z) BestPlace(Level level, PlacedRoom room, Vector3 target, Func<(int X, int Z), float> cost)
    {
        var places = room.FloorCells.OrderBy(cost).ThenBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();
        var eye = new Vector3(0f, BodySizes.Player.EyeHeight, 0f);
        return places.FirstOrDefault(cell => LineOfSight.IsClear(level, level.CellCenter(cell.X, cell.Z) + eye, target), places[0]);
    }

    private (GeneratedLevel Level, PlacedRoom Room) FirstRoom(RoomKind kind)
    {
        for (var seed = Seed; seed < Seed + SeedsToTry; seed++)
        {
            var generated = _levelZero.Build(seed, Balance);
            if (generated.Rooms.FirstOrDefault(room => room.Kind == kind) is { } room)
            {
                return (generated, room);
            }
        }

        throw new InvalidOperationException(string.Create(
            CultureInfo.InvariantCulture, $"No level 0 with seeds {Seed} to {Seed + SeedsToTry - 1} has a {kind} room."));
    }
}
