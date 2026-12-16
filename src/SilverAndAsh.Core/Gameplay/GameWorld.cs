using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Everything that is simulated together: the level, the player, the training dummies and the ghouls.
/// One tick of the world advances all of them and collects their events in one list.
/// <para>
/// The whole game state lives in this object, not in static fields - a requirement for online co-op later
/// (decision record 0003). There is one player for now; the name "Player" may become a list then.
/// </para>
/// </summary>
public sealed partial class GameWorld
{
    private readonly int _restartTicks;
    private readonly int _victoryTicks;
    private int _ticksSinceVictory;
    private readonly List<GameEvent> _events = [];
    private readonly Random _random;
    private readonly Random _lootRandom;

    /// <summary>Only for the spread of pellets: so shooting does not change what the other random rolls give.</summary>
    private readonly Random _shotRandom;

    /// <summary>Only for the luck of a throw into the well: so a throw does not change how the enemies move or what they drop.</summary>
    private readonly Random _wellRandom;
    private int _ticksAllPlayersDead;
    private readonly List<TrainingDummy> _dummies;
    private readonly List<Ghoul> _ghouls;
    private readonly List<Bat> _bats;
    private readonly List<CryptWarden> _wardens;
    private readonly Gorm? _gorm;
    private bool _gormLootDropped;
    private Stairs? _stairs;
    private readonly List<Projectile> _projectiles = [];
    private readonly ThrownKnives _knives = new();
    private readonly List<Pickup> _pickups = [];
    private readonly HashSet<int> _dropsRolled = [];
    private int _nextPickupId;
    private readonly List<Loot> _loot = [];
    private int _nextLootId;
    private readonly List<EquipmentDrop> _equipmentDrops = [];
    private int _nextEquipmentDropId;
    private int _nextProjectileId;
    private readonly Level _levelWithOpenDoors;

    // Issue #590: what Gorm's blows did to the columns, and the level with open doors without the broken ones - the
    // base of Level and LevelAsBuilt. A restart starts again from _levelWithOpenDoors, all columns standing.
    private readonly ColumnWear _columnWear;
    private Level _levelWithStandingColumns;
    private readonly IReadOnlyList<LevelDoor> _doorPlan;
    private readonly List<Door> _doors;
    private readonly IReadOnlyList<PlacedRoom> _roomPlan;
    private readonly List<RoomState> _rooms;
    private readonly Dictionary<(int X, int Z), RoomState> _roomOfCell;
    private readonly HashSet<int> _asleep;

    // Enemies that already gave way once while coming out (issue #987): a second time they come out where they are.
    private readonly HashSet<int> _gaveWay = [];
    private readonly IReadOnlyList<ChestPlan> _chestPlan;
    private readonly List<(int X, int Z)> _safeCells;
    private Level? _enemyPaths;
    private List<(int X, int Z)> _enemyPathWalls = [];
    private Level _enemyLevel;
    private readonly List<Chest> _chests;

    // Issue #974: the loot plan of the run - which chests hold equipment, which combat rooms leave a key for sure -
    // and whether a weapon has dropped yet (Gorm gives one if not).
    private readonly IReadOnlySet<int> _chestsWithEquipment;
    private readonly IReadOnlyDictionary<int, int> _guaranteedKeys;
    private bool _weaponDropped;
    private readonly LootGuarantee _lootGuarantee;
    private readonly IReadOnlyList<TeleporterPlan> _teleporterPlan;
    private readonly List<Teleporter> _teleporters;
    private bool _lossReported;
    private bool _endSummaryTaken;
    private ShowroomExhibits? _showroom;
    private readonly GroundFinds? _finds;
    private readonly bool _isTestWorld;

    /// <summary>
    /// Creates the world for <paramref name="level"/>: the player at its start, dummies at their cells.
    /// <paramref name="seed"/> starts the world's random numbers: the same seed always gives the same game.
    /// <paramref name="balance"/> holds all balancing values; every figure of this world gets them (the standard
    /// values if none is given). <paramref name="doors"/> (optional) are the doors of a generated level; they all
    /// start closed. Their cells must be walkable in <paramref name="level"/>. <paramref name="rooms"/> (optional) are
    /// the rooms of a generated level: enemies in combat and boss rooms sleep until a player enters, then the room
    /// becomes an arena (see <see cref="RoomState"/>). <paramref name="chests"/> (optional) are the chests of a generated
    /// level; a combat room's chest rises once its room is cleared. <paramref name="well"/> (optional) is its well,
    /// Sirius' Relief. <paramref name="teleporters"/> (optional) are the teleporters of a generated level; they all start
    /// locked (issue #436). Which ghouls are the stronger variant depends on how far their room is from the start room (issue #336).
    /// </summary>
    public GameWorld(
        Level level, int seed = 0, Balance? balance = null, IReadOnlyList<LevelDoor>? doors = null,
        IReadOnlyList<PlacedRoom>? rooms = null, IReadOnlyList<ChestPlan>? chests = null, WellPlan? well = null,
        IReadOnlyList<TeleporterPlan>? teleporters = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        _doorPlan = doors ?? [];
        _levelWithOpenDoors = WorldBuilder.WithBossPortals(level, _doorPlan);
        _levelWithStandingColumns = _levelWithOpenDoors;
        Balance = balance ?? Balance.Default;
        _columnWear = new ColumnWear(Balance.Columns.HitsToBreak);
        _doors = _doorPlan.Select((plan, index) => new Door(index, plan, level, Balance.Doors, Balance.Grates)).ToList();
        Level = WithClosedDoors();
        LevelAsBuilt = WithUnbrokenWalls();
        Seed = seed;
        _restartTicks = SimulationClock.SecondsToTicks(Balance.RestartDelay);
        _victoryTicks = SimulationClock.SecondsToTicks(Balance.VictoryDelay);
        DamageRules = DamageRules.Standard(Balance);

        // Online co-op rule 3: all chance comes from the seed, each part with a stream of its own (SeedStreams, issue
        // #484). Loot (silver) never shifts what the fights roll - and the fights never shift the loot.
        _random = SeedStreams.Start(SeedStream.World, seed);
        _lootRandom = SeedStreams.Start(SeedStream.Silver, seed);
        _shotRandom = SeedStreams.Start(SeedStream.Shots, seed);
        _wellRandom = SeedStreams.Start(SeedStream.WellGifts, seed);

        // The figures at their start cells (bats and Gorm draw from _random here - before the player does).
        _roomPlan = rooms ?? [];
        var cast = WorldBuilder.Figures(level, seed, Balance, _roomPlan, _random);
        _dummies = cast.Dummies;
        _ghouls = cast.Ghouls;
        _bats = cast.Bats;
        _wardens = cast.Wardens;
        _gorm = cast.Gorm;

        // The player cannot walk through standing dummies or living ghouls; lying or dead ones are stepped over.
        // ... nor through chests that stand (or are rising) - but they can jump onto them - nor through the well.
        Well = well is null ? null : new WellOfSirius(well, level, Balance.Well);
        Player = new Player(
            Level, _random, () => Targets.Where(target => target.IsHittable).Select(target => target.Body).Concat(WellBodies), Balance,
            () => StandingChests.Select(chest => chest.Body), () => PlayersCannotDie);

        // The equipment still to be found, shared by all players. What they start with is not in it (no doubles).
        // It rolls with its own generator, so having it changes no other roll of the world.
        WeaponKind[] startingWeapons = [Player.Melee, .. Player.RangedSlots.OfType<RangedWeapon>().Select(weapon => weapon.Kind)];
        LootPool = new LootPool(seed, Balance.Loot, startingWeapons.Select(Equipment.Of));

        // Issue #505: which found weapon carries a status effect. Its own generators, so no other roll moves.
        WeaponEffects = new WeaponEffects(seed, Balance.StatusEffects, startingWeapons);

        _chestPlan = chests ?? [];
        _chests = _chestPlan.Select((plan, index) => new Chest(index, plan, level)).ToList();

        // Issue #974: planned once for the run, each with a generator of its own, so no other roll moves.
        _chestsWithEquipment = LootPlan.ChestsGivingEquipment(seed, _chestPlan, _roomPlan, _gorm is not null, Balance);
        _lootGuarantee = LootPlan.Guarantee(seed, _chestPlan, _roomPlan, _chestsWithEquipment, Balance);
        _guaranteedKeys = LootPlan.GuaranteedKeys(seed, _chestPlan, _roomPlan, _doorPlan);

        _teleporterPlan = teleporters ?? [];
        _teleporters = _teleporterPlan.Select((plan, index) => new Teleporter(index, plan, level)).ToList();

        _safeCells = WorldBuilder.SafeCells(_roomPlan, _doorPlan);
        _enemyLevel = WithSafeRoomsWalled();
        _rooms = WorldBuilder.Rooms(_roomPlan, _doorPlan);
        _roomOfCell = WorldBuilder.RoomOfCell(_rooms);
        _asleep = WorldBuilder.Settle(Enemies, _roomOfCell, _rooms, Level);
        Music = new WorldMusic(Balance.Music, Ticks);
    }

    /// <summary>
    /// The music clock of the world (issue #1207): the boss music's grid and plan, by which Gorm's phase change waits for
    /// its beat. Stepped at the end of every running tick.
    /// </summary>
    public WorldMusic Music { get; }

    /// <summary>
    /// The weapons and items still to be found in this run (decision records 0006 and 0008) - one pool for the whole
    /// world, not one per player. Chests and the boss will draw from it (#318).
    /// </summary>
    public LootPool LootPool { get; }

    /// <summary>
    /// Which found weapons carry a status effect, and the rolls whether a hit sets it off (issue #505) - one for the
    /// whole world, like <see cref="LootPool"/>.
    /// </summary>
    public WeaponEffects WeaponEffects { get; }

    /// <summary>Name of the level, shown briefly at the start (e.g. "THE CATACOMBS"), or null for hand-made levels.</summary>
    public string? LevelName { get; init; }

    /// <summary>
    /// Which texture variant each wall, floor and ceiling shows (issue #244) - only how the level looks, never a rule.
    /// Variant A everywhere unless the level was generated (see <see cref="SurfaceVariants.For"/>).
    /// </summary>
    public SurfaceVariants Surfaces { get; init; } = SurfaceVariants.Plain;

    /// <summary>
    /// The exhibits of the showroom (issue #283, see <see cref="ShowroomExhibits"/>), placed when set - or null in a
    /// normal game, which this never changes.
    /// </summary>
    public ShowroomExhibits? Showroom
    {
        get => _showroom;
        init
        {
            _showroom = value;
            if (value is null)
            {
                return;
            }

            if (value.Stairs is { } stairs)
            {
                // It stands from the start: one tick of rising is all it needs.
                _stairs = new Stairs(stairs, 0f);
                _stairs.Tick();
                UpdateLevel();
            }

            Lay(new GroundFinds(value.Loot, value.Consumables, value.Weapons, value.Items));
        }
    }

    /// <summary>
    /// Finds lying on the floor from the start in a normal world, with every rule (the test course, issue #718) - or
    /// null, which this never changes. Unlike <see cref="Showroom"/> it leaves <see cref="IsShowroom"/> false.
    /// </summary>
    public GroundFinds? Finds
    {
        get => _finds;
        init
        {
            _finds = value;
            if (value is not null)
            {
                Lay(value);
            }
        }
    }

    /// <summary>Puts <paramref name="finds"/> on the floor, as loot, pickups and equipment.</summary>
    private void Lay(GroundFinds finds)
    {
        foreach (var loot in finds.Loot)
        {
            _loot.Add(new Loot(_nextLootId++, loot.Kind, loot.Amount, loot.Position));
        }

        foreach (var consumable in finds.Consumables)
        {
            _pickups.Add(new Pickup(_nextPickupId++, consumable.Kind, consumable.Position));
        }

        foreach (var weapon in finds.Weapons)
        {
            _equipmentDrops.Add(new WeaponDrop(_nextEquipmentDropId++, weapon.Kind, weapon.Position));
        }

        foreach (var item in finds.Items)
        {
            _equipmentDrops.Add(new ItemDrop(_nextEquipmentDropId++, item.Kind, item.Position));
        }
    }

    /// <summary>
    /// True in the showroom: enemies are exhibits that neither move, attack nor take damage, and the staircase cannot be
    /// climbed - so nobody dies and the level never changes there.
    /// </summary>
    public bool IsShowroom => _showroom is not null;

    /// <summary>
    /// True in a world made for looking and testing, not for playing a run: the test course sets it (issue #718), and
    /// every showroom is one. Its end is never a run - <see cref="RunLog.AppendRun"/> leaves it out of the run log, whose
    /// lines the balancing round counts (docs/balancing.md).
    /// </summary>
    public bool IsTestWorld
    {
        get => _isTestWorld || IsShowroom;
        init => _isTestWorld = value;
    }

    /// <summary>
    /// True for a world of the test course (issue #722, set by <c>TestCourse.NewWorld</c>): it shows a sign over each
    /// station, in the game and on its photos. Not the same as <see cref="IsTestWorld"/>, which every showroom is too.
    /// </summary>
    public bool IsTestCourse { get; init; }

    /// <summary>
    /// True on the test course (issue #718): no player of this world can die (<see cref="Player.CannotDie"/>). A rule of
    /// the world, not of the players who are there at the start - every player it makes asks it at each hit, so one who
    /// joins later cannot die either (issue #722, decision record 0003). It also hides what saves a player from death,
    /// such as the Ashen Heart (docs/pruefstrecke.md).
    /// </summary>
    public bool PlayersCannotDie { get; init; }

    /// <summary>
    /// The level as it was built, all doors open - for drawing - except unbroken cracked walls, which are drawn as
    /// wall. A new object once a wall breaks (so the picture is rebuilt). <see cref="Level"/> is what blocks.
    /// </summary>
    public Level LevelAsBuilt { get; private set; }

    /// <summary>True once a player climbed the spiral staircase that rises after the boss room is cleared: the run is won.</summary>
    public bool IsWon { get; private set; }

    /// <summary>
    /// The ticks the world has run since it was made; paused ticks do not count. A clock for things that move by the
    /// tick alone, such as the showroom's portcullis (issue #540).
    /// </summary>
    public long Ticks { get; private set; }

    /// <summary>True when every player is dead before the run was won.</summary>
    public bool IsLost => !IsWon && Players.All(player => player.IsDead);

    /// <summary>The numbers of this run so far (a new world starts at 0).</summary>
    public RunStatistics Statistics { get; } = new();

    /// <summary>
    /// The summary of the finished run (won or lost) - handed out exactly once, for the end screen and the run log.
    /// Null while the run is still on and every time after it was taken, so a run is never logged twice.
    /// </summary>
    public RunSummary? TakeEndSummary()
    {
        if (_endSummaryTaken || !(IsWon || IsLost))
        {
            return null;
        }

        _endSummaryTaken = true;
        return Summary();
    }

    /// <summary>
    /// The summary of a run that is being left (back to the title, restarted, game closed) and has not been handed out
    /// yet: <see cref="RunOutcome.Aborted"/>, or won / lost if it ended just before and the end screen had not come
    /// (issue #963). Null for a world that never ran a tick, and once any summary was taken.
    /// </summary>
    public RunSummary? TakeLeaveSummary()
    {
        if (_endSummaryTaken || Statistics.Ticks == 0)
        {
            return null;
        }

        _endSummaryTaken = true;
        var summary = Summary();
        return summary.Outcome == RunOutcome.Running ? summary with { Outcome = RunOutcome.Aborted } : summary;
    }

    /// <summary>The run so far in one record - for the end screen and the run log.</summary>
    public RunSummary Summary() => new(
        Seed,
        IsWon ? RunOutcome.Won : IsLost ? RunOutcome.Lost : RunOutcome.Running,
        Statistics.Seconds,
        Statistics.GhoulsKilled,
        Statistics.BatsKilled,
        Statistics.DamageDealt,
        Statistics.DamageTaken,
        Player.Level,
        Statistics.RoomsCleared,
        _rooms.Count(room => room.IsArena),
        Statistics.SilverCollected,
        Statistics.GormSlain,
        Statistics.BossFightSeconds,
        Statistics.Ticks,
        Player.LastRoom?.TemplateName);

    /// <summary>The rooms of a generated level and what happened in them (empty for hand-made levels).</summary>
    public IReadOnlyList<RoomState> Rooms => _rooms;

    /// <summary>True if <paramref name="door"/> belongs to a discovered room - then it shows on the map (a cracked wall only once broken).</summary>
    public bool IsKnown(Door door)
    {
        ArgumentNullException.ThrowIfNull(door);

        // Doors without rooms (a hand-made test level) never show on a map, an unbroken cracked wall neither.
        return _rooms.Count > 0 && !IsUnbrokenWall(door) && (_rooms[door.RoomA].IsDiscovered || _rooms[door.RoomB].IsDiscovered);
    }

    /// <summary>True while <paramref name="enemy"/> sleeps: it waits motionless until its room is entered (or it is hit).</summary>
    public bool IsAsleep(ITarget enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return _asleep.Contains(enemy.Id);
    }

    /// <summary>
    /// The level as everything in the world sees it: closed doors are walls here. Opening a door replaces it
    /// with a new level in which that cell is free.
    /// </summary>
    public Level Level { get; private set; }

    /// <summary>The doors of the level, in the order they were given.</summary>
    public IReadOnlyList<Door> Doors => _doors;

    /// <summary>Gorm, the Chained - the boss of the level ('T'), or null in a level without one.</summary>
    public Gorm? Gorm => _gorm;

    /// <summary>The spiral staircase - null until the boss room is cleared, then rising in its middle.</summary>
    public Stairs? Stairs => _stairs;

    /// <summary>True while the boss room is sealed and Gorm lives: his health bar shows.</summary>
    public bool IsBossFightOn => _gorm is { IsDead: false } && _rooms.Any(room => room.Kind == RoomKind.Boss && room.IsSealed);

    /// <summary>Sirius' Relief of the level, or null if it has none (issue #438).</summary>
    public WellOfSirius? Well { get; }

    // The well's solid circle for players, if the level has one.
    private IEnumerable<CylinderBody> WellBodies => Well is null ? [] : [Well.Body];

    /// <summary>The chests of the level, in the order they were given (hidden ones included).</summary>
    public IReadOnlyList<Chest> Chests => _chests;

    /// <summary>The teleporters of the level, in the order they were given (their number is their place here).</summary>
    public IReadOnlyList<Teleporter> Teleporters => _teleporters;

    // The chests that block the way: standing or rising, not those still waiting under the floor (decision record 0008).
    private IEnumerable<Chest> StandingChests => _chests.Where(chest => chest.RiseFraction > 0f);

    /// <summary>
    /// The bodies an enemy on the floor cannot walk through (issue #482: one list for the ghoul and for Gorm): the
    /// players, every other target that can be hit (living enemies that are out, standing dummies), the standing chests
    /// and the well - not <paramref name="self"/>.
    /// </summary>
    internal IReadOnlyList<CylinderBody> ObstaclesFor(ITarget self) =>
        Players.Select(player => player.Body)
            .Concat(Targets.Where(target => target.IsHittable && !ReferenceEquals(target, self)).Select(target => target.Body))
            .Concat(StandingChests.Select(chest => chest.RoundBody))
            .Concat(WellBodies)
            .ToList();

    // The level ghouls and Gorm find their way in: EnemyLevel with the cells of standing chests (and the well, and the risen
    // staircase - issue #1001) as walls, so they plan
    // a way round a chest instead of pushing against it. Not the cell a player stands in (on a chest) - the way to
    // them must stay findable. Built anew only when those cells change. It is only a map for planning: it has no
    // enemy starts (a chest may stand where an enemy started), and the player's start and the dummies' cells stay open.
    private Level EnemyPaths()
    {
        var open = Players.Select(player => Level.ToGrid(player.Position.X, player.Position.Z))
            .Append((Level.PlayerStartX, Level.PlayerStartZ))
            .Concat(Level.DummyPositions.Select(position => Level.ToGrid(position.X, position.Z)))
            .ToHashSet();
        var walls = StandingChests
            .Select(chest => Level.ToGrid(chest.Position.X, chest.Position.Z))
            .Concat(Well is null ? [] : [(Well.Plan.X, Well.Plan.Z)])
            .Concat(_stairs is null ? [] : [Level.ToGrid(_stairs.Position.X, _stairs.Position.Z)])
            .Where(cell => !open.Contains(cell))
            .ToList();
        if (_enemyPaths is null || !walls.SequenceEqual(_enemyPathWalls))
        {
            _enemyPathWalls = walls;
            _enemyPaths = walls.Count == 0
                ? _enemyLevel
                : _enemyLevel.WithEnemies([], []).WithCells(walls.Select(cell => (cell.X, cell.Z, Cell.Wall)));
        }

        return _enemyPaths;
    }

    /// <summary>All balancing values of this world. They never change while it runs.</summary>
    public Balance Balance { get; }

    public Player Player { get; }

    /// <summary>All players. One for now - enemies already pick their target from this list (online co-op later).</summary>
    public IReadOnlyList<Player> Players => [Player];

    /// <summary>True when every player is dead and the restart delay has passed: time to start the level again.</summary>
    public bool ShouldRestart => _ticksAllPlayersDead >= _restartTicks;

    /// <summary>
    /// True once the victory is won and the victory delay has passed: time for the end screen (issue #869). Counted in
    /// ticks of the world, so every machine of a co-op game sees it at the same moment. Never true without a victory.
    /// </summary>
    public bool ShouldShowVictory => IsWon && _ticksSinceVictory >= _victoryTicks;

    /// <summary>The start value of this world's random numbers.</summary>
    public int Seed { get; }

    /// <summary>
    /// A fresh world for the same level: full health, every enemy back at its start - but with a new seed (taken
    /// from this one), so the bats fly differently than last time. The balancing values stay the same.
    /// </summary>
    public GameWorld Restarted() => new(_levelWithOpenDoors, SeedStreams.Next(Seed), Balance, _doorPlan, _roomPlan, _chestPlan, Well?.Plan, _teleporterPlan)
    {
        Surfaces = Surfaces,
    };

    private void OpenDoor(Door door, Player player)
    {
        door.Open(player.Position);
        UpdateLevel();
        _events.Add(new DoorOpened(door.Id) { Place = (door.BoxMin + door.BoxMax) / 2f });
        ReportMotion(door, door.SlamsShut, closing: false);
    }

    // After doors changed: a new level in which exactly the blocking doors are walls, for everybody.
    private void UpdateLevel()
    {
        Level = WithClosedDoors();
        _enemyLevel = WithSafeRoomsWalled();
        _enemyPaths = null;
        foreach (var player in Players)
        {
            player.ChangeLevel(Level);
        }
    }

    /// <summary>
    /// The level as enemies know it: <see cref="Level"/>, but the floor and doorways of treasure and secret rooms are
    /// wall. Enemies walk, fly, look and find their way in this one - so they never go into a safe room, nor see (or
    /// spit at) a player inside, however they were woken.
    /// </summary>
    public Level EnemyLevel => _enemyLevel;

    private Level WithSafeRoomsWalled() => _safeCells.Count == 0
        ? Level
        : Level.WithCells(_safeCells.Select(cell => (cell.X, cell.Z, Cell.Wall)));

    private Level WithUnbrokenWalls() => _doors.Any(IsUnbrokenWall)
        ? _levelWithStandingColumns.WithCells(_doors.Where(IsUnbrokenWall).SelectMany(WallCells))
        : _levelWithStandingColumns;

    private static bool IsUnbrokenWall(Door door) => door.Kind == DoorKind.Cracked && !door.IsOpen;

    private Level WithClosedDoors() => WithStairsBody(_doors.Count == 0
        ? _levelWithStandingColumns
        : _levelWithStandingColumns.WithCells(_doors.Where(door => door.Blocks).SelectMany(WallCells)));

    /// <summary>
    /// Issue #1001: once the spiral staircase rises, its body is part of the level everybody plays in - nobody walks,
    /// sees or shoots through it. Not of <see cref="LevelAsBuilt"/>: the staircase draws itself.
    /// </summary>
    private Level WithStairsBody(Level level) => _stairs is null ? level : level.WithStairs([_stairs.Body]);

    /// <summary>
    /// Issue #590: once a column has broken under Gorm's blows, it leaves the level everybody plays in - it no longer
    /// blocks the way, sight or shots, and is no longer drawn (a new <see cref="LevelAsBuilt"/>).
    /// </summary>
    private void RemoveBrokenColumns()
    {
        if (!_levelWithStandingColumns.Columns.Any(_columnWear.IsBroken))
        {
            return;
        }

        _levelWithStandingColumns = _levelWithOpenDoors.WithColumns(
            _levelWithOpenDoors.Columns.Where(column => !_columnWear.IsBroken(column)));
        UpdateLevel();
        LevelAsBuilt = WithUnbrokenWalls();
    }

    // Every cell of a door that blocks is wall (issue #566: the boss door has two).
    private static IEnumerable<(int X, int Z, Cell Cell)> WallCells(Door door) => door.Cells.Select(cell => (cell.X, cell.Z, Cell.Wall));

    private void ReportLoss()
    {
        if (IsLost && !_lossReported)
        {
            _lossReported = true;
            _events.Add(new RunLost());
        }
    }

    /// <summary>
    /// The rules that turn a hit into damage (headshots, later items, ...). Part of the world, not static:
    /// adding a rule here changes every following hit.
    /// </summary>
    public DamageRules DamageRules { get; }

    /// <summary>Everything that happened in the latest tick (player and dummies). Read it after every tick.</summary>
    public IReadOnlyList<GameEvent> Events => _events;

    /// <summary>The flat direction from <paramref name="from"/> to <paramref name="to"/> (length 1), or +Z if they are on top of each other.</summary>
    internal static Vector3 FacingTowards(Vector3 from, Vector3 to)
    {
        var flat = (to - from) with { Y = 0f };
        return flat.LengthSquared() > 0.0001f ? Vector3.Normalize(flat) : Vector3.UnitZ;
    }

    /// <summary>
    /// Advances the whole world by one simulation tick: one phase after the other, always in this order (issue #486).
    /// The order is part of the rules - a phase reads what the ones before it wrote in the same tick (the blows of the
    /// player's tick, the bolts the bats spat, the dead the hits left). <c>WorldTickTraceTests</c> pins it down.
    /// </summary>
    public void Tick(PlayerInput input)
    {
        _events.Clear();

        // Esc menu: the world stands still while every player has paused (online co-op rule 2: the pause is input
        // like everything else). There is one player for now, so their input decides.
        if (input.Paused)
        {
            return;
        }

        Ticks++;
        ChooseBoon(input);
        MovePlayer(Player, input);
        UseTheWorld(Player, input);
        StrikeAndShoot(Player);
        KeepEmergingAwayFromPlayers();
        TickDummies();
        TickGhouls();
        TickGorm();
        TickBats();
        TickCryptWardens();
        MoveMissiles();
        DropLoot();
        MoveFinds();
        TickFixtures();
        TickStatusEffects();
        PutBackBrokenHearts();
        ClearRooms();
        PaceTheMusic();
        CountTheRun();
    }

    /// <summary>
    /// The music clock goes on by this tick (issue #1207): it reads the tick's events and Gorm's health, plans tension,
    /// drop and outro on the beat - and on the tick of the drop Gorm begins his phase 2. After ClearRooms, so the start
    /// and end of the boss fight of this tick count; before CountTheRun, so the statistics see the roar.
    /// </summary>
    private void PaceTheMusic() => Music.Step(Ticks, _gorm, _events);

    /// <summary>
    /// A level up waits for its bonus - but the world goes on (decision record 0008): the choice comes in as input
    /// whenever a player makes it (online co-op rule 2 - everything that changes the game is tick input). Several level
    /// ups wait in line and are chosen one after the other.
    /// </summary>
    private void ChooseBoon(PlayerInput input)
    {
        if (input.ChooseBoon is { } boon && Players.FirstOrDefault(player => player.PendingBoons > 0) is { } choosing)
        {
            choosing.Choose(boon, _events);
        }
    }

    /// <summary>
    /// The tick of <paramref name="player"/> itself: moving, its weapons and menus. A sealed room keeps them in; a weapon
    /// dropped from the inventory lies where they stood.
    /// </summary>
    private void MovePlayer(Player player, PlayerInput input)
    {
        var sealedIn = SealedRoomOf(player);
        player.Tick(input);
        _events.AddRange(player.Events);
        KeepInSealedRoom(player, sealedIn);

        foreach (var dropped in player.Events.OfType<WeaponDropped>())
        {
            _equipmentDrops.Add(new WeaponDrop(_nextEquipmentDropId++, dropped.Kind, dropped.Position, dropped.Ranged));
        }
    }

    /// <summary>What <paramref name="player"/> does to the world around them: interact, travel, enter rooms, unlock teleporters.</summary>
    private void UseTheWorld(Player player, PlayerInput input)
    {
        if (input.Interact)
        {
            Interact(player);
        }

        Teleport(player, input.TeleportTo);
        EnterRooms(player);
        UnlockTeleporters(player);
    }

    /// <summary>Every blow and every shot <paramref name="player"/> made in this tick hits what it hits.</summary>
    private void StrikeAndShoot(Player player)
    {
        foreach (var swing in player.Events.OfType<MeleeSwung>())
        {
            StrikeWithMelee(swing, player);
        }

        foreach (var shot in player.Events.OfType<ShotFired>())
        {
            FireShot(shot, player);
        }
    }

    private void TickDummies()
    {
        foreach (var dummy in _dummies)
        {
            dummy.Tick(_events);
        }
    }

    /// <summary>Every ghoul that is awake and out acts (not in the showroom); all of them tick.</summary>
    private void TickGhouls()
    {
        foreach (var ghoul in _ghouls)
        {
            if (!_asleep.Contains(ghoul.Id) && ((IEnemy)ghoul).IsOut && !IsShowroom)
            {
                ghoul.Act(_enemyLevel, Players, ObstaclesFor(ghoul), _events, EnemyPaths());
            }

            ghoul.Tick(_events);
        }
    }

    /// <summary>Every crypt warden that is awake and out acts (not in the showroom); all of them tick.</summary>
    private void TickCryptWardens()
    {
        foreach (var warden in _wardens)
        {
            if (!_asleep.Contains(warden.Id) && ((IEnemy)warden).IsOut && !IsShowroom)
            {
                warden.Act(_enemyLevel, Players, ObstaclesFor(warden), _events, EnemyPaths());
            }

            warden.Tick(_events);
        }
    }

    /// <summary>Gorm acts once awake (not in the showroom); a column his blows broke falls.</summary>
    private void TickGorm()
    {
        if (_gorm is not null && !_asleep.Contains(_gorm.Id) && !IsShowroom)
        {
            _gorm.Act(_enemyLevel, Players, ObstaclesFor(_gorm), _events, EnemyPaths(), _columnWear);
            RemoveBrokenColumns();
        }
    }

    /// <summary>Every bat that is awake and out acts (not in the showroom); all of them tick. Every spit of this tick becomes a blood bolt.</summary>
    private void TickBats()
    {
        var batEventsFrom = _events.Count;
        foreach (var bat in _bats)
        {
            if (!_asleep.Contains(bat.Id) && ((IEnemy)bat).IsOut && !IsShowroom)
            {
                bat.Act(_enemyLevel, Players, _events);
            }

            bat.Tick(_enemyLevel, _events);
        }

        foreach (var spit in _events.Skip(batEventsFrom).OfType<BatSpat>().ToList())
        {
            Fire(spit.Origin, spit.Direction);
        }
    }

    /// <summary>Bolts and bullets fly, thrown knives fly or stick.</summary>
    private void MoveMissiles()
    {
        MoveProjectiles();
        MoveKnives();
    }

    /// <summary>The dead of this tick drop what they carry; Gorm drops his loot.</summary>
    private void DropLoot()
    {
        DropFromTheDead();
        DropGormsLoot();
    }

    /// <summary>What lies or falls: pickups, loot and dropped equipment.</summary>
    private void MoveFinds()
    {
        MovePickups();
        MoveLoot();
        foreach (var drop in _equipmentDrops)
        {
            drop.Fall(Level, Balance.Player.Gravity);
        }
    }

    /// <summary>What belongs to the level and moves on its own: chests, doors and the stairs.</summary>
    private void TickFixtures()
    {
        foreach (var chest in _chests)
        {
            chest.Tick();
        }

        TickDoors();
        _stairs?.Tick();
    }

    /// <summary>
    /// The end of the tick: a lost run is reported, the statistics count this tick's events, the run's clock goes on
    /// (it stops with victory or defeat; that tick still counts), and the waits for a restart and the end screen count.
    /// </summary>
    private void CountTheRun()
    {
        var wasOver = IsWon || _lossReported;
        ReportLoss();
        Statistics.Count(_events);
        if (!wasOver)
        {
            Statistics.AddTick();
        }

        _ticksAllPlayersDead = Players.All(player => player.IsDead) ? _ticksAllPlayersDead + 1 : 0;
        CountTicksSinceVictory();
    }

    /// <summary>Counts the ticks since the victory (the tick of the victory itself is the first); stands still before it.</summary>
    private void CountTicksSinceVictory()
    {
        if (IsWon)
        {
            _ticksSinceVictory++;
        }
    }
}
