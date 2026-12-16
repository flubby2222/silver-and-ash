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

    // A wave comes out: its enemies wake up and rise out of the floor or sink out of the ceiling. Nothing to hear yet
    // (a new kind of sound needs a listening test first) - only the event, for effects later.
    private void Release(RoomState room, IReadOnlyList<IEnemy> wave)
    {
        KeepAwayFromPlayers(room, wave);
        var emergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);
        foreach (var enemy in wave)
        {
            _asleep.Remove(enemy.Id);
            enemy.Emerge(emergeTicks);
        }

        _events.Add(new WaveEmerged(room.Index, room.WavesReleased - 1, wave.Select(enemy => enemy.Id).ToList()));
    }

    // Issue #445: nobody comes out right in front of a player. The start cells were chosen with the level, before
    // anybody stood in the room; now the players' places are known. An enemy whose start cell is nearer than
    // difficulty.playerDistance to any player comes out on the nearest free cell of the room that keeps that distance
    // to every player and keeps clear of every door (DoorClearance, issue #490: straight in difficulty.doorDistance,
    // beside the door difficulty.sideDoorDistance) - or, if there is none, on the free cell farthest from all players
    // (clear of the doors if possible). No chance involved: the same places give the same cells.
    private void KeepAwayFromPlayers(RoomState room, IReadOnlyList<IEnemy> wave) => MoveAwayFromPlayers(room, wave, requireDistance: false, reach: 0f);

    // Issue #987: the check above holds only for the tick the room seals - a player who then runs toward an enemy that is
    // still coming out (0.8 s) stood right in front of it when it came out. Two steps, every tick, for every player
    // (online co-op), without chance:
    // - GiveWayOnce: a prediction, for the look - the enemy sinks back early and comes out far away.
    // - ComeOutClear: the guarantee - it looks where the players really are in the tick it comes out, so no way of
    //   moving (walking, jumping, dash, dodge, items, whatever comes later) can be left out of a formula.
    private void KeepEmergingAwayFromPlayers()
    {
        foreach (var room in _rooms.Where(room => room.IsSealed && !room.IsCleared))
        {
            GiveWayOnce(room);
            ComeOutClear(room);
        }
    }

    // An enemy that is coming out and has a player nearer than difficulty.playerDistance sinks back where it is and comes
    // out anew on the nearest free cell that keeps the distance to every player (and clear of the doors), preferably one
    // a walking player does not reach before it is out (playerDistance plus top speed times emerge time plus one dash
    // distance). That is only a guess at how fast players are - a faster one is caught by ComeOutClear. It gives way only
    // once: a player who runs after it must not keep it down (it is not hittable while it comes out, and the next wave
    // waits for it). Where the room has no such cell it stays.
    private void GiveWayOnce(RoomState room)
    {
        var coming = room.Enemies.Where(enemy => !enemy.IsDead && !enemy.IsHidden && !enemy.IsOut && !_gaveWay.Contains(enemy.Id)).ToList();
        if (coming.Count == 0)
        {
            return;
        }

        var emergeTicks = SimulationClock.SecondsToTicks(Balance.Difficulty.EmergeTime);
        var reach = (Balance.Player.MaxSpeed * Balance.Difficulty.EmergeTime) + Balance.Player.DashDistance;
        foreach (var enemy in MoveAwayFromPlayers(room, coming, requireDistance: true, reach))
        {
            _gaveWay.Add(enemy.Id);
            enemy.Emerge(emergeTicks);
        }
    }

    // The last look, in the tick an enemy comes out (after the players moved): is a player nearer than
    // difficulty.playerDistance, it comes out in this same tick on the nearest free cell that keeps the distance to every
    // player and clear of the doors - no waiting, so it is still out by the fixed tick, and no guess at how far players
    // get. Where the room has no such cell it comes out where it is (the room must clear).
    private void ComeOutClear(RoomState room)
    {
        var last = room.Enemies.Where(enemy => !enemy.IsDead && enemy.ComesOutThisTick).ToList();
        if (last.Count == 0)
        {
            return;
        }

        foreach (var enemy in MoveAwayFromPlayers(room, last, requireDistance: true, reach: 0f))
        {
            enemy.Emerge(1);
        }
    }

    // Moves the enemies of `wave` that are nearer than difficulty.playerDistance to a player; returns those it moved.
    // With requireDistance an enemy only moves if a cell keeps the distance (and the doors): the farthest-cell fallback
    // is for the tick the room seals only. A cell farther than `reach` from every player is preferred.
    private List<IEnemy> MoveAwayFromPlayers(RoomState room, IReadOnlyList<IEnemy> wave, bool requireDistance, float reach)
    {
        var moved = new List<IEnemy>();
        var difficulty = Balance.Difficulty;
        var players = Players.Select(player => new Vector2(player.Position.X, player.Position.Z)).ToList();
        var doors = room.DoorIds.SelectMany(id => _doors[id].Cells).Select(cell => DoorClearance.Of(cell, room.Cells)).ToList();

        // Metres from a place to the nearest player, and from the middle of a cell.
        static float NearestTo(List<Vector2> places, Vector2 point) =>
            places.Count == 0 ? float.MaxValue : places.Min(place => Vector2.Distance(point, place));
        static float Nearest(List<Vector2> places, (int X, int Z) cell) => NearestTo(places, Middle(cell));

        // Enemies that stay - all others of the room, and those of the wave that are far enough - keep their cells. Where
        // it really stands counts (one pushed out of a doorway is not in the middle of its cell).
        var movers = wave.Where(enemy => NearestTo(players, new Vector2(enemy.Body.Position.X, enemy.Body.Position.Z)) < difficulty.PlayerDistance).ToList();
        if (movers.Count == 0)
        {
            return moved;
        }

        var taken = room.Enemies.Where(enemy => !enemy.IsDead && !movers.Contains(enemy)).Select(CellOf).ToHashSet();
        var cells = room.Cells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ToList();

        foreach (var enemy in movers)
        {
            var start = CellOf(enemy);
            var free = cells.Where(cell => !taken.Contains(cell)).ToList();
            if (free.Count == 0)
            {
                continue;
            }

            var awayFromDoors = free.Where(cell => DoorClearance.Keeps(cell, doors, difficulty)).ToList();
            var allowed = awayFromDoors.Where(cell => Nearest(players, cell) >= difficulty.PlayerDistance).ToList();
            if (requireDistance && allowed.Count == 0)
            {
                continue;
            }

            var unreachable = allowed.Where(cell => Nearest(players, cell) >= difficulty.PlayerDistance + reach).ToList();
            var choice = allowed.Count > 0
                ? (unreachable.Count > 0 ? unreachable : allowed).MinBy(cell => Vector2.Distance(Middle(cell), Middle(start)))
                : (awayFromDoors.Count > 0 ? awayFromDoors : free).MaxBy(cell => Nearest(players, cell));
            taken.Add(choice);
            // Onto the other cell, still hidden there (a bat in that cell's ceiling).
            enemy.HideAt(Level, Level.CellCenter(choice.X, choice.Z));
            moved.Add(enemy);
        }

        return moved;
    }

    private static readonly Vector2 Half = new(Level.CellSize / 2f, Level.CellSize / 2f);

    private static Vector2 Middle((int X, int Z) cell) => (new Vector2(cell.X, cell.Z) * Level.CellSize) + Half;

    private (int X, int Z) CellOf(ITarget enemy) => Level.ToGrid(enemy.Body.Position.X, enemy.Body.Position.Z);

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

    // Issue #436: a living player whose feet come within the radius of a locked teleporter unlocks it - for everyone.
    private void UnlockTeleporters(Player player)
    {
        if (player.IsDead)
        {
            return;
        }

        foreach (var teleporter in _teleporters.Where(teleporter => !teleporter.IsUnlocked && StandsOn(player, teleporter)))
        {
            teleporter.Unlock();
            _events.Add(new TeleporterUnlocked(teleporter.Id, player.Id, teleporter.Position) { Place = teleporter.Position });
        }
    }

    /// <summary>
    /// The unlocked teleporter <paramref name="player"/> stands on and could travel from right now - or null: when they
    /// are dead, stand on none (or only on a locked one), or are in a sealed room (there it rests until the fight ends).
    /// </summary>
    public Teleporter? TeleporterUnder(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsDead || IsInSealedRoom(player))
        {
            return null;
        }

        return _teleporters.FirstOrDefault(teleporter => teleporter.IsUnlocked && StandsOn(player, teleporter));
    }

    /// <summary>
    /// The destinations <paramref name="player"/> can see in the travel choice (issue #480): every unlocked teleporter in
    /// number order, each marked as the one they stand on, ready, or in a sealed room. Locked ones are left out. Empty
    /// when they could not travel at all (see <see cref="TeleporterUnder"/>).
    /// </summary>
    public IReadOnlyList<TravelChoice> TravelChoices(Player player)
    {
        if (TeleporterUnder(player) is not { } from)
        {
            return [];
        }

        return _teleporters
            .Where(teleporter => teleporter.IsUnlocked)
            .Select(teleporter => new TravelChoice(teleporter, TravelStateOf(teleporter, from)))
            .ToList();
    }

    private TravelState TravelStateOf(Teleporter teleporter, Teleporter from) =>
        ReferenceEquals(teleporter, from) ? TravelState.Here
        : IsInSealedRoom(teleporter) ? TravelState.Sealed
        : TravelState.Ready;

    private bool StandsOn(Player player, Teleporter teleporter) =>
        teleporter.Reaches(player.Position, Balance.Teleporters.Radius, Balance.Teleporters.Height);

    private bool IsInSealedRoom(Player player) => SealedRoomOf(player) is not null;

    // Issue #480, trap 3: in co-op another player's fight may have sealed the room a teleporter stands in.
    private bool IsInSealedRoom(Teleporter teleporter) =>
        _roomOfCell.TryGetValue((teleporter.Plan.X, teleporter.Plan.Z), out var room) && room.IsSealed;

    // Issue #480, trap 2: a strike or shot of this tick happens where the player stood; travelling in the same tick
    // would hit from the old place but knock back from the new one. The attack wins, the travel is refused.
    private static bool AttacksThisTick(Player player) =>
        player.Events.Any(e => e is MeleeSwung or ShotFired);

    // Issue #436, input TeleportTo: from the unlocked teleporter the player stands on to another unlocked one. Anything
    // else - no choice, an unknown number, a locked or the same teleporter, not standing on one, a sealed room here or
    // there, an attack in the same tick - does nothing.
    private void Teleport(Player player, int? target)
    {
        if (target is not { } id || id < 0 || id >= _teleporters.Count || TeleporterUnder(player) is not { } from)
        {
            return;
        }

        var to = _teleporters[id];
        if (!to.IsUnlocked || TravelStateOf(to, from) != TravelState.Ready || AttacksThisTick(player))
        {
            return;
        }

        player.TeleportTo(to.Position);
        _events.Add(new PlayerTeleported(player.Id, from.Id, to.Id, from.Position, to.Position) { Place = from.Position });
        _events.Add(new PlayerArrived(player.Id, to.Id) { Place = to.Position });
    }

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

    /// <summary>
    /// What <paramref name="player"/> would use with F right now: the nearest usable thing they look at, within
    /// <see cref="ControlSettings.InteractionReach"/> and not behind a wall - or null. The HUD shows its prompt.
    /// </summary>
    public IInteractable? InteractionTarget(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsDead)
        {
            return null;
        }

        var eye = player.EyePosition;
        var direction = player.View.Forward;
        var reach = ControlSettings.InteractionReach;

        // A closed door is wall in Level, so the wall hit is its own front - a small margin lets it count.
        var wall = Raycast.AgainstLevel(Level, eye, direction, reach)?.Distance ?? float.MaxValue;
        IInteractable? nearest = null;
        var nearestDistance = float.MaxValue;
        foreach (var thing in Interactables.Where(thing => thing.CanInteract))
        {
            if (Raycast.AgainstBox(eye, direction, thing.BoxMin, thing.BoxMax) is { } distance
                && distance <= reach && distance <= wall + 0.01f && distance < nearestDistance)
            {
                nearest = thing;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>Everything that can be used with F: doors, chests, the stairs and equipment on the floor; people later.</summary>
    // The showroom's staircase is only on display: it is never offered (no level change there).
    private IEnumerable<IInteractable> Interactables =>
        _doors.Concat<IInteractable>(_chests).Concat(_equipmentDrops).Concat(_stairs is null || IsShowroom ? [] : [_stairs])
            .Concat(Well is null ? [] : [Well]);

    private void Interact(Player player)
    {
        switch (InteractionTarget(player))
        {
            case Door door when door.OfferFor(player).IsPossible:
                if (door.Kind == DoorKind.Locked)
                {
                    player.UseKey();
                    _events.Add(new DoorUnlocked(door.Id, player.Id));
                }

                OpenDoor(door, player);
                break;
            case Stairs stairs when stairs.CanInteract && !IsWon:
                IsWon = true;
                _events.Add(new StairsClimbed(player.Id));
                _events.Add(new RunWon());
                break;
            case Chest chest when chest.OfferFor(player).IsPossible:
                if (chest.IsLocked)
                {
                    player.UseKey();
                    chest.Unlock();
                    _events.Add(new ChestUnlocked(chest.Id, player.Id));
                }

                OpenChest(chest, player);
                break;
            case EquipmentDrop drop when drop.OfferFor(player).IsPossible:
                Take(drop, player);
                break;
            case WellOfSirius well:
                UseWell(well, player);
                break;
        }
    }

    // Provisional (issue #438): price, what it gives and the most throws are not decided - using the well spends it,
    // and a lucky throw (WellBalance.LuckChance, from the well's own seeded random numbers) is told but hands out nothing
    // yet (issue #815: the sounds hang on these two events). The luck has a generator of its own: a throw must not
    // shift what the fights roll afterwards.
    private void UseWell(WellOfSirius well, Player player)
    {
        if (!well.Use())
        {
            return;
        }

        _events.Add(new WellOfSiriusUsed(player.Id) { Place = well.Position });
        if (_wellRandom.NextDouble() < Balance.Well.LuckChance)
        {
            _events.Add(new WellOfSiriusGave(player.Id) { Place = well.Position });
        }
    }

    // Whoever takes a piece first gets it: it leaves the floor at once, so in online co-op a second player pressing F
    // in the same tick (later in the order of Players) finds nothing there any more. A weapon goes with its magazine into
    // a free ranged place, otherwise into the bag (issue #434); an item needs no place.
    private void Take(EquipmentDrop drop, Player taker)
    {
        if (!Receive(taker, drop.Piece, (drop as WeaponDrop)?.Ranged))
        {
            return;
        }

        _equipmentDrops.Remove(drop);
        _events.Add(new EquipmentTaken(drop.Id, taker.Id, drop.Piece, drop.Position)
        {
            Effect = drop.Piece.Weapon is { } kind ? WeaponEffects.Of(kind) : null,
        });
    }

    // The contents jump out towards the opener and fall to the floor in front of the chest - still in its cell, so
    // never into a wall: silver straight towards them, a blood vial a little to one side, equipment to the other.
    private void OpenChest(Chest chest, Player opener)
    {
        chest.Open();
        _events.Add(new ChestOpened(chest.Id, opener.Id, chest.Tier) { Place = chest.Position });

        var towards = FacingTowards(chest.Position, opener.Position);
        var lid = new Vector3(0f, Chest.Height, 0f);
        const float Out = 0.8f;
        Drop(LootKind.Silver, chest.Plan.Silver, chest.Position + (towards * Out) + lid);
        if (chest.Plan.HasBloodVial)
        {
            var side = Vector3.Transform(towards, Matrix4x4.CreateRotationY(MathF.PI / 5f));
            Drop(ConsumableKind.BloodVial, chest.Position + (side * Out) + lid);
        }

        // Equipment from the loot pool (decision record 0008), at least of the chest's tier - if the loot plan of the
        // run gave this chest some (issue #974). The draw comes from the pool's own generator, so silver, keys and
        // fights roll as before.
        if (_chestsWithEquipment.Contains(chest.Id))
        {
            var side = Vector3.Transform(towards, Matrix4x4.CreateRotationY(-MathF.PI / 5f));
            var kind = _lootGuarantee.ChestKinds.TryGetValue(chest.Id, out var isItem) ? isItem : (bool?)null;
            DropEquipment(LootPool.Draw(chest.Tier.LootTier(), item: kind, exact: kind is not null), chest.Plan.Silver, chest.Position + (side * Out) + lid);
        }
    }

    /// <summary>
    /// Lays <paramref name="piece"/> at <paramref name="place"/> - or, if the loot pool had nothing left
    /// (<paramref name="piece"/> is null), <paramref name="extraSilver"/> instead (decision record 0006).
    /// </summary>
    private void DropEquipment(Equipment? piece, int extraSilver, Vector3 place)
    {
        if (piece is null)
        {
            Drop(LootKind.Silver, extraSilver, place);
            return;
        }

        if (piece.Weapon is { } found)
        {
            WeaponEffects.RollFind(found);
            _weaponDropped = true;
        }

        EquipmentDrop drop = piece.Weapon is { } weapon
            ? new WeaponDrop(_nextEquipmentDropId++, weapon, place)
            : new ItemDrop(_nextEquipmentDropId++, piece.Item!.Value, place);
        _equipmentDrops.Add(drop);
        _events.Add(new EquipmentDropped(drop.Id, piece, place));
    }

    // A cleared combat room lets its chest rise from the floor.
    private void RaiseChestsIn(RoomState room)
    {
        foreach (var chest in _chests.Where(chest => chest.Plan.Room == room.Index && chest.StartRising()))
        {
            _events.Add(new ChestRose(chest.Id));
        }
    }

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

    // A player who stands in a room with the whole body enters it. A combat or boss room with living enemies
    // becomes an arena: grates fall at all its doors and the enemies wake up.
    private void EnterRooms(Player player)
    {
        if (RoomAt(player.Position) is not { } room)
        {
            return;
        }

        // On the map from the first step onto its floor; entered (and maybe sealed) only with the whole body inside.
        room.Discover();
        player.LastRoom = room;
        if (room.IsEntered || TouchesDoorOf(room, player))
        {
            return;
        }

        room.Enter();
        if (!room.IsArena)
        {
            return;
        }

        WakeUp(room);
        if (room.Enemies.All(enemy => enemy.IsDead))
        {
            room.Clear(Ticks);
            _events.Add(new RoomCleared(room.Index));
            CollapseWallsOf(room);
            MaybeDropKeyIn(room);
            RaiseChestsIn(room);
            RaiseStairsIfBoss(room);
            return;
        }

        // Issue #558, decision of the human: the doors shut in this tick - the grates only start to fall, but nobody gets
        // out any more. An enemy in a doorway (one that followed the player) is pushed into the arena. An open boss door
        // only starts to swing shut here and blocks from its hard stop on (issue #566, see TickDoors).
        foreach (var id in room.DoorIds)
        {
            ReportMotion(_doors[id], _doors[id].Bar(), closing: true);
            PushOutOf(_doors[id], room);
        }

        room.Seal();

        UpdateLevel();
        _events.Add(new RoomSealed(room.Index));
        if (room.ReleaseNextWave() is { } wave)
        {
            Release(room, wave);
        }

        if (room.Kind == RoomKind.Boss && _gorm is { IsDead: false })
        {
            _events.Add(new BossFightStarted());
        }
    }

    // When the last enemy of an arena is dead, its grates rise. The door the player came through is open (they walked
    // through it), but it stays shut until its grate hangs above grates.blockHeight again (issue #558); a door without
    // a grate (the boss room) is free at once. The others open with F as before. While a combat room still has a
    // hidden wave, the next one comes out instead once all that came out before are dead (today there is only one).
    private void ClearRooms()
    {
        foreach (var room in _rooms.Where(room => room.IsSealed))
        {
            var released = room.Waves.Take(room.WavesReleased).SelectMany(wave => wave);
            if (room.WavesReleased < room.WaveCount && released.All(enemy => enemy.IsDead))
            {
                Release(room, room.ReleaseNextWave()!);
                continue;
            }

            if (!room.Enemies.All(enemy => enemy.IsDead))
            {
                continue;
            }

            LiftGrates(room);
            room.Clear(Ticks);
            UpdateLevel();
            _events.Add(new RoomCleared(room.Index));
            CollapseWallsOf(room);
            MaybeDropKeyIn(room);
            RaiseChestsIn(room);
            EndBossFightIn(room);
            RaiseStairsIfBoss(room);
        }
    }

    // A sealed boss room that is cleared ends the boss fight (issue #552) - only here, where the fight was on.
    private void EndBossFightIn(RoomState room)
    {
        if (room.Kind == RoomKind.Boss)
        {
            _events.Add(new BossFightEnded());
        }
    }

    // The grates of a room rise - one event per grate that starts to move. (A door shared with a second sealed room
    // cannot occur: it shuts at once, so no player gets through to seal the other room while this one is sealed.)
    private void LiftGrates(RoomState room)
    {
        foreach (var id in room.DoorIds)
        {
            ReportMotion(_doors[id], _doors[id].Lift(), closing: false);
        }
    }

    // One event per door whose grate or boss door (issue #566) started to move.
    private void ReportMotion(Door door, bool started, bool closing)
    {
        if (started)
        {
            _events.Add(MotionStarted(door, closing) with { Place = (door.BoxMin + door.BoxMax) / 2f });
        }
    }

    private static GameEvent MotionStarted(Door door, bool closing) => door.SlamsShut
        ? new DoorSwingStarted(door.Id, closing)
        : new GrateStarted(door.Id, closing);

    // Issue #558: every door runs its own clock. A rising grate frees the way once it hangs high enough - then the
    // level changes for everybody. A boss door that reaches the hard stop of its slam (issue #566) shuts the way.
    private void TickDoors()
    {
        var changed = false;
        foreach (var door in _doors)
        {
            if (door.Tick())
            {
                changed = true;
                ShutBehind(door);
            }
        }

        if (changed)
        {
            UpdateLevel();
        }
    }

    // A door that has just begun to block (the boss door at the hard stop of its slam, issue #566) pushes everybody in
    // its doorway into the sealed room behind it - nobody is caught in it.
    private void ShutBehind(Door door)
    {
        if (door.Blocks && _rooms.FirstOrDefault(room => room.IsSealed && room.DoorIds.Contains(door.Id)) is { } arena)
        {
            PushOutOf(door, arena);
        }
    }

    // The sealed room a player stands in (by the cell under their feet), or null.
    private RoomState? SealedRoomOf(Player player) => RoomAt(player.Position) is { IsSealed: true } room ? room : null;

    // The room whose floor holds the cell under a position (height does not count), or null in no room (issue #484).
    private RoomState? RoomAt(Vector3 position) => _roomOfCell.GetValueOrDefault(Level.ToGrid(position.X, position.Z));

    // Issue #567, decision of the human: whoever is in the boss room when it seals is in - no way back until the fight
    // is won, also not in the ticks before the hard stop of the slam, while the leaves still swing and the door does
    // not block yet (it blocks only from the stop on, issue #566 - for sight, shots and enemies that stays so). A
    // player who stood in a sealed room at the start of the tick and now reaches into one of its doorways that does
    // not block yet is held back on the threshold, as by a wall - walking, jumping or dashing alike. Only a player who
    // was inside is held: one who comes from outside (later in co-op, ADR 0003) is not. Nothing moves a body as far
    // as through a whole door cell (2 m) in one tick - a dash covers well under half a metre - so touching the doorway
    // is caught before passing it. Grated doors block from the sealing tick on, so for them this never does anything.
    private void KeepInSealedRoom(Player player, RoomState? room)
    {
        if (room is null)
        {
            return;
        }

        var radius = BodySizes.Player.Radius;
        foreach (var door in room.DoorIds.Select(id => _doors[id]).Where(door => !door.Blocks && Overlaps(door, player.Position, radius)))
        {
            player.HoldAt(OnThreshold(room, door, player.Position, radius));
        }
    }

    // A door that shuts pushes every enemy in its cell into the arena - nobody is hurt or caught in it. A player who
    // seals the room is out of its doorways (a player enters a room only with the whole body out of them) and is kept
    // out of them until the fight ends (issue #567, KeepInSealedRoom). Every kind of enemy, through the one list of
    // them (issue #572).
    //
    // PROVISIONAL (decision of the lead, issue #572; the human judges it at the play test): this pulls in strangers,
    // too - an enemy from the corridor or the start room that followed a player into the doorway ends up in the arena.
    // It does not count for the arena (not in room.Enemies), so it does not hold up the clearing; but it fights in there.
    // The other way (pushed back to where it came from) would leave it waiting outside the grate.
    //
    // Issue #566: the boss door shuts only at the hard stop of its slam. A player who was inside cannot step back into its
    // doorway (issue #567); every other player there by then is pushed into the boss room the same way (co-op, #584).
    private void PushOutOf(Door door, RoomState arena)
    {
        foreach (var enemy in Enemies.Where(enemy => Overlaps(door, enemy.Body.Position, enemy.Body.Radius)))
        {
            enemy.PlaceAt(PushedInto(arena, door, enemy.Body.Position, enemy.Body.Radius));
        }

        foreach (var player in Players.Where(player => Overlaps(door, player.Position, BodySizes.Player.Radius)))
        {
            player.PlaceAt(PushedInto(arena, door, player.Position, BodySizes.Player.Radius));
        }
    }

    // Just out of the door cell along the passage, into the arena. Across the passage it stays where it was, but inside
    // the doorway's width, so it never ends up in a wall.
    private Vector3 PushedInto(RoomState arena, Door door, Vector3 at, float radius)
    {
        var threshold = OnThreshold(arena, door, at, radius);
        var across = PushedAcross(door, PassesAlongZ(door) ? at.X : at.Z, radius);
        return PassesAlongZ(door) ? threshold with { X = across } : threshold with { Z = across };
    }

    // Across the passage a pushed body stays inside the doorway's width - or, where a boss portal frames the doorway
    // (issue #598), inside its opening, clear of the plinths and buttresses beside it (BossPortal.PushedAcross).
    private float PushedAcross(Door door, float across, float radius)
    {
        var (x, z) = door.Cells[0];
        if (Level.Portals.Where(portal => portal.Frames(x, z)).Cast<BossPortal?>().FirstOrDefault() is { } portal)
        {
            return portal.PushedAcross(across, radius);
        }

        return door.PushedAcross(across, radius);
    }

    /// <summary>
    /// A shutting door pushes a body in its doorway out so far that this gap (metres) lies between the body and the
    /// door's box along the passage (as the bot checks, issue #647).
    /// </summary>
    public const float ThresholdGap = 0.01f;

    // Just out of the door cell along the passage, on the arena's side; across the passage it stays where it was - as a
    // wall stops a body, which slides along it (issue #567: past the edge of the doorway the threshold goes on as wall).
    private static Vector3 OnThreshold(RoomState arena, Door door, Vector3 at, float radius)
    {
        const float Gap = ThresholdGap;
        var towardsB = door.Side is RoomSide.South or RoomSide.East;
        var high = (door.RoomB == arena.Index) == towardsB;
        return PassesAlongZ(door)
            ? at with { Z = high ? door.BoxMax.Z + radius + Gap : door.BoxMin.Z - radius - Gap }
            : at with { X = high ? door.BoxMax.X + radius + Gap : door.BoxMin.X - radius - Gap };
    }

    // True if the passage through the door runs along Z (a door in a north or south wall).
    private static bool PassesAlongZ(Door door) => door.Side is RoomSide.North or RoomSide.South;

    // A cleared boss room lets the spiral staircase rise in its middle (decision record 0007). A room is cleared only
    // once, and there is one boss room - so it rises only once. Climbing it (F) wins the run.
    private void RaiseStairsIfBoss(RoomState room)
    {
        if (room.Kind != RoomKind.Boss)
        {
            return;
        }

        var (cellX, cellZ) = Stairs.CellIn(room.Cells);
        _stairs = new Stairs(Level.CellCenter(cellX, cellZ), Balance.Gorm.StairsRiseTime);
        UpdateLevel();
        _events.Add(new StairsRose());
    }

    private void ReportLoss()
    {
        if (IsLost && !_lossReported)
        {
            _lossReported = true;
            _events.Add(new RunLost());
        }
    }

    // Wakes the enemies of a room that are there - not those still hidden in the floor or the ceiling (they wake when
    // their wave comes out).
    private void WakeUp(RoomState room)
    {
        foreach (var enemy in room.Enemies.Where(enemy => !enemy.IsHidden))
        {
            _asleep.Remove(enemy.Id);
        }
    }

    private bool TouchesDoorOf(RoomState room, Player player) =>
        room.DoorIds.Any(id => Overlaps(_doors[id], player.Position, BodySizes.Player.Radius));

    // Whether a round body of radius at a place reaches into the door's cell (seen from above).
    private static bool Overlaps(Door door, Vector3 at, float radius)
    {
        var dx = at.X - Math.Clamp(at.X, door.BoxMin.X, door.BoxMax.X);
        var dz = at.Z - Math.Clamp(at.Z, door.BoxMin.Z, door.BoxMax.Z);
        return dx * dx + dz * dz < radius * radius;
    }

    public IReadOnlyList<TrainingDummy> Dummies => _dummies;

    /// <summary>The ghouls, dead ones included (until the end of the level).</summary>
    public IReadOnlyList<Ghoul> Ghouls => _ghouls;

    /// <summary>Consumables lying in the level (taken ones are removed after each tick).</summary>
    public IReadOnlyList<Pickup> Pickups => _pickups;

    /// <summary>
    /// Blood vials lying in rooms already discovered - the map shows them, so a vial left behind is easy to find again.
    /// Hand-made levels have no rooms and so no map.
    /// </summary>
    public IEnumerable<Pickup> KnownBloodVials => _pickups.Where(pickup =>
        pickup.Kind == ConsumableKind.BloodVial
        && RoomAt(pickup.Position) is { IsDiscovered: true });

    /// <summary>
    /// Unopened chests in rooms already discovered that are there to see - one that still waits under the floor for
    /// its room to be cleared is not (yet), an opened one no longer. The map shows them with their tier and lock.
    /// </summary>
    public IEnumerable<Chest> KnownChests => _chests.Where(chest =>
        !chest.IsOpen
        && chest.RiseFraction > 0f
        && RoomAt(chest.Position) is { IsDiscovered: true });

    /// <summary>Silver and keys lying in the level (taken ones are removed after each tick).</summary>
    public IReadOnlyList<Loot> Loot => _loot;

    /// <summary>Equipment lying in the level - weapons and items, in the order they came there. Taken with F (#317).</summary>
    public IReadOnlyList<EquipmentDrop> EquipmentDrops => _equipmentDrops;

    /// <summary>The weapons among <see cref="EquipmentDrops"/> - e.g. dropped from an inventory (#193).</summary>
    public IReadOnlyList<WeaponDrop> WeaponDrops => _equipmentDrops.OfType<WeaponDrop>().ToList();

    /// <summary>The silver among <see cref="Loot"/>.</summary>
    public IReadOnlyList<Loot> SilverPiles => _loot.Where(loot => loot.Kind == LootKind.Silver).ToList();

    /// <summary>
    /// Every enemy that died since the last tick gets exactly one chance to drop a consumable (its own chance from
    /// <see cref="DropsBalance"/>, rolled with the world's random generator) and may drop silver
    /// (<see cref="SilverBalance"/>) and a key (<see cref="KeysBalance"/>), both rolled with the loot's own random
    /// generator. Everything appears where it died.
    /// </summary>
    private void DropFromTheDead()
    {
        foreach (var ghoul in _ghouls.Where(ghoul => ghoul.IsDead && _dropsRolled.Add(ghoul.Id)))
        {
            MaybeDrop(Balance.Drops.GhoulChance, ghoul.Position);
            MaybeDropSilver(Balance.Silver.GhoulChance, Balance.Silver.GhoulMin, Balance.Silver.GhoulMax, ghoul.Position);
            MaybeDropKey(ghoul.KeyChance, ghoul.Position);
        }

        // A crypt warden leaves a consumable at most - no silver and no key (issue #335).
        foreach (var warden in _wardens.Where(warden => warden.IsDead && _dropsRolled.Add(warden.Id)))
        {
            MaybeDrop(Balance.Drops.CryptWardenChance, warden.Position);
        }

        foreach (var bat in _bats.Where(bat => bat.IsDead && _dropsRolled.Add(bat.Id)))
        {
            MaybeDrop(Balance.Drops.BatChance, bat.Position);
            MaybeDropSilver(Balance.Silver.BatChance, Balance.Silver.BatMin, Balance.Silver.BatMax, bat.Position);
            MaybeDropKey(Balance.Keys.EnemyChance, bat.Position);
        }
    }

    /// <summary>
    /// Once Gorm is dead: a big silver pile, a blood vial and a piece of equipment (Royal or Vampiric, decision record
    /// 0008) where he fell (decision record 0007).
    /// </summary>
    private void DropGormsLoot()
    {
        if (_gorm is not { IsDead: true } || _gormLootDropped)
        {
            return;
        }

        _gormLootDropped = true;
        var places = BossLootPlacement.Places(Level, BossCells, _gorm.Position, _gorm.Facing, Balance.Gorm.VialDistance);
        Drop(LootKind.Silver, _lootRandom.Next(Balance.Gorm.SilverMin, Balance.Gorm.SilverMax + 1), places.Silver);
        Drop(ConsumableKind.BloodVial, places.Vial);

        // The tier and the draw come from the loot pool's own generator; the tier is already rolled, so no bonus.
        // Issue #974: the kind is not rolled - a weapon if none has dropped in this run yet, else an item.
        var tier = LootPool.Roll(Balance.Gorm.EquipmentVampiricChance) ? ItemTier.Vampiric : ItemTier.Royal;
        DropEquipment(LootPool.Draw(tier, mayRise: false, item: _lootGuarantee.GormItem ?? _weaponDropped, exact: _lootGuarantee.GormItem is not null), Balance.Gorm.ExtraSilver, places.Equipment);
        if (_lootGuarantee.GormSecondItem is { } second)
        {
            // Both kinds missing outside the secret rooms (issue #1042): a second piece, of the other kind.
            DropEquipment(LootPool.Draw(tier, mayRise: false, item: second, exact: true), Balance.Gorm.ExtraSilver, places.SecondEquipment);
        }
    }

    /// <summary>Gap between Gorm's piece and the staircase's box; see <see cref="BossLootPlacement.StairsClearance"/>.</summary>
    public const float StairsClearance = BossLootPlacement.StairsClearance;

    /// <summary>Gap between Gorm's loot and a standing column; see <see cref="BossLootPlacement.ColumnClearance"/>.</summary>
    public const float ColumnClearance = BossLootPlacement.ColumnClearance;

    // The boss room's cells for BossLootPlacement, or null in a level without a boss room.
    private IReadOnlySet<(int X, int Z)>? BossCells => _rooms.FirstOrDefault(room => room.Kind == RoomKind.Boss)?.Cells;

    /// <summary>
    /// With <paramref name="chance"/>, drops a pile worth between <paramref name="min"/> and <paramref name="max"/>
    /// (both included) - nothing for 0.
    /// </summary>
    private void MaybeDropSilver(float chance, int min, int max, Vector3 position)
    {
        if (_lootRandom.NextDouble() >= chance)
        {
            return;
        }

        Drop(LootKind.Silver, _lootRandom.Next(min, max + 1), position);
    }

    /// <summary>With <paramref name="chance"/>, drops one key at <paramref name="position"/>; true if it did.</summary>
    private bool MaybeDropKey(float chance, Vector3 position)
    {
        if (_lootRandom.NextDouble() >= chance)
        {
            return false;
        }

        Drop(LootKind.Key, 1, position);
        return true;
    }

    /// <summary>
    /// The one way silver and keys come into the world (issue #484): the loot is made, laid at <paramref name="place"/>
    /// and announced with its event - nothing for an <paramref name="amount"/> of 0 or less. Loot laid with the level
    /// (<see cref="Lay"/>) is no drop and has no event.
    /// </summary>
    internal void Drop(LootKind kind, int amount, Vector3 place)
    {
        if (amount <= 0)
        {
            return;
        }

        var loot = new Loot(_nextLootId++, kind, amount, place);
        _loot.Add(loot);
        _events.Add(Dropped(loot));
    }

    /// <summary>The event that announces dropped <paramref name="loot"/>: a new kind of loot is one more line here.</summary>
    private static GameEvent Dropped(Loot loot) => loot.Kind switch
    {
        LootKind.Silver => new SilverDropped(loot.Id, loot.Amount, loot.Position),
        LootKind.Key => new KeyDropped(loot.Id, loot.Position),
        _ => throw new ArgumentOutOfRangeException(nameof(loot), loot.Kind, "No event for this kind of loot."),
    };

    /// <summary>
    /// The one way a consumable comes into the world (issue #484): the pickup is made, laid at <paramref name="place"/>
    /// and announced with <see cref="PickupDropped"/>.
    /// </summary>
    private void Drop(ConsumableKind kind, Vector3 place)
    {
        var pickup = new Pickup(_nextPickupId++, kind, place);
        _pickups.Add(pickup);
        _events.Add(new PickupDropped(pickup.Id, kind, place));
    }

    /// <summary>
    /// A cleared room may leave a key, on the floor cell nearest to its middle - and leaves at least as many as the loot
    /// plan holds for it (issue #974). The chance is rolled either way, so the plan shifts no later roll.
    /// </summary>
    private void MaybeDropKeyIn(RoomState room)
    {
        var (x, z) = PlacementMath.MiddleCell(room.Cells);
        var floor = Level.CellCenter(x, z);
        var dropped = MaybeDropKey(Balance.Keys.RoomChance, floor) ? 1 : 0;
        for (var i = dropped; i < _guaranteedKeys.GetValueOrDefault(room.Index); i++)
        {
            Drop(LootKind.Key, 1, floor);
        }
    }

    /// <summary>Loot falls to the floor; a living player who touches it takes it (always - nothing of value is wasted).</summary>
    private void MoveLoot()
    {
        foreach (var loot in _loot)
        {
            if (!FlySilver(loot))
            {
                loot.Fall(Level, Balance.Player.Gravity);
            }

            var taker = Players.FirstOrDefault(player => !player.IsDead && BodiesTouch(player.Body, loot.Body));
            if (taker is null)
            {
                continue;
            }

            loot.IsTaken = true;
            switch (loot.Kind)
            {
                case LootKind.Silver:
                    taker.AddSilver(loot.Amount);
                    _events.Add(new SilverTaken(loot.Id, taker.Id, loot.Amount));
                    break;
                case LootKind.Key:
                    taker.AddKeys(loot.Amount);
                    _events.Add(new KeyTaken(loot.Id, taker.Id));
                    break;
            }
        }

        _loot.RemoveAll(loot => loot.IsTaken);
    }

    /// <summary>
    /// Issue #1041: silver in a cleared room flies to the nearest living player (<see cref="SilverMagnet"/>) once the
    /// delay is over, and keeps flying even when it leaves the room. Returns false when this piece does not fly.
    /// </summary>
    private bool FlySilver(Loot loot)
    {
        var starts = loot.Kind == LootKind.Silver && RoomAt(loot.Position) is { IsCleared: true } room
            && Ticks - room.ClearedAtTick >= SimulationClock.SecondsToTicks(Balance.Silver.CollectDelay);
        if (!loot.IsFlying && !starts)
        {
            return false;
        }

        if (SilverMagnet.Nearest(loot.Position, Players) is not { } target)
        {
            return false;
        }

        loot.FlyTowards(target.Position, Balance.Silver.FlySpeed * SimulationClock.SecondsPerTick);
        return true;
    }

    private void MaybeDrop(float chance, Vector3 position)
    {
        if (_random.NextDouble() >= chance)
        {
            return;
        }

        // Which consumable: a second roll, only for a drop (so a kill without a drop costs one number, as before).
        var kind = _random.NextDouble() < Balance.Drops.ConsecratedAmmoShare ? ConsumableKind.ConsecratedAmmo : ConsumableKind.BloodVial;
        Drop(kind, position);
    }

    /// <summary>
    /// Pickups fall to the floor; a living player who touches one takes it - if it does them any good
    /// (a blood vial stays lying while the player's health is full; consecrated ammunition is always taken).
    /// </summary>
    private void MovePickups()
    {
        foreach (var pickup in _pickups)
        {
            pickup.Fall(Level, Balance.Player.Gravity);
            var taker = Players.FirstOrDefault(player => !player.IsDead && BodiesTouch(player.Body, pickup.Body) && CanUse(player, pickup));
            if (taker is null)
            {
                continue;
            }

            pickup.IsTaken = true;
            _events.Add(new PickupTaken(pickup.Id, taker.Id, pickup.Kind));
            Use(taker, pickup);
        }

        _pickups.RemoveAll(pickup => pickup.IsTaken);
    }

    private static bool CanUse(Player player, Pickup pickup) => pickup.Kind switch
    {
        ConsumableKind.BloodVial => player.Health < player.MaxHealth,
        _ => true,
    };

    private void Use(Player player, Pickup pickup)
    {
        switch (pickup.Kind)
        {
            case ConsumableKind.BloodVial:
                player.Heal(player.VialHeal(Balance.BloodVial.Heal), _events);
                break;
            case ConsumableKind.ConsecratedAmmo:
                player.Consecrate(Balance.ConsecratedAmmo.Duration);
                break;
        }
    }

    /// <summary>Do two upright cylinders touch? (Close enough on the ground and overlapping in height.)</summary>
    private static bool BodiesTouch(CylinderBody a, CylinderBody b) =>
        new Vector2(a.Position.X - b.Position.X, a.Position.Z - b.Position.Z).Length() <= a.Radius + b.Radius
        && a.Position.Y <= b.Position.Y + b.Height
        && b.Position.Y <= a.Position.Y + a.Height;

    /// <summary>The projectiles in flight (gone ones are removed after each tick).</summary>
    public IReadOnlyList<Projectile> Projectiles => _projectiles;

    /// <summary>
    /// Fires a blood bolt (speed, damage, size and lifetime from this world's <see cref="Balance"/>) from
    /// <paramref name="origin"/> in <paramref name="direction"/>. It hits only players, never other enemies or dummies.
    /// </summary>
    public Projectile Fire(Vector3 origin, Vector3 direction)
    {
        var bolt = Balance.BloodBolt;
        return Fire(origin, direction, bolt.Speed, bolt.Damage, bolt.Radius, bolt.LifeTime);
    }

    /// <summary>
    /// Fires a projectile from <paramref name="origin"/> in <paramref name="direction"/> - for enemies (and tests).
    /// It hits only players, never other enemies or dummies.
    /// </summary>
    public Projectile Fire(Vector3 origin, Vector3 direction, float speed, int damage, float radius, float lifeSeconds)
    {
        var projectile = new Projectile(_nextProjectileId++, origin, Vector3.Normalize(direction) * speed, damage, radius, lifeSeconds);
        _projectiles.Add(projectile);
        _events.Add(new ProjectileFired(projectile.Id, origin));
        return projectile;
    }

    /// <summary>
    /// Moves every projectile one tick, in small steps so it cannot jump through a thin target: the first living
    /// player it touches takes its damage; a wall, the floor or the ceiling stops it; its lifetime runs out.
    /// </summary>
    private void MoveProjectiles()
    {
        const float SubStep = 0.05f;
        foreach (var projectile in _projectiles)
        {
            projectile.PreviousPosition = projectile.Position;
            var travel = projectile.Velocity * SimulationClock.SecondsPerTick;
            var steps = Math.Max(1, (int)MathF.Ceiling(travel.Length() / SubStep));
            var lastFree = projectile.Position;

            for (var step = 1; step <= steps && !projectile.IsGone; step++)
            {
                var point = projectile.PreviousPosition + travel * ((float)step / steps);

                var victim = Players.FirstOrDefault(player => !player.IsDead && Touches(point, projectile.Radius, player.Body));
                if (victim is not null)
                {
                    victim.TakeDamage(projectile.Damage, _events);
                    _events.Add(new ProjectileHitPlayer(projectile.Id, victim.Id, point));
                    projectile.Position = point;
                    projectile.IsGone = true;
                }
                else if (LineOfSight.IsInsideGeometry(Level, point))
                {
                    _events.Add(new ProjectileImpact(projectile.Id, lastFree));
                    projectile.Position = lastFree;
                    projectile.IsGone = true;
                }
                else
                {
                    projectile.Position = point;
                    lastFree = point;
                }
            }

            if (!projectile.IsGone && --projectile.TicksLeft <= 0)
            {
                projectile.IsGone = true;
            }
        }

        _projectiles.RemoveAll(projectile => projectile.IsGone);
    }

    /// <summary>The knives a player threw that are still in flight (issue #204).</summary>
    public IReadOnlyList<ThrownKnife> FlyingKnives => _knives.Flying;

    /// <summary>The knives that stick in walls and in targets, oldest first (issue #204).</summary>
    public IReadOnlyList<StuckKnife> StuckKnives => _knives.Stuck;

    /// <summary>
    /// A shot of a weapon that throws (<see cref="Balance.Thrown"/>) hits nothing yet: each of its knives starts to fly,
    /// from the eyes along the view like a bullet. They move from this tick on (<see cref="MoveKnives"/>).
    /// </summary>
    private void Throw(ShotFired shot, Player thrower, RangedBalance values, ThrownBalance flight)
    {
        var forward = Vector3.Normalize(shot.Direction);
        for (var knife = 0; knife < values.Pellets; knife++)
        {
            _knives.Throw(thrower, shot.Weapon, shot.Origin, Spread(forward, values.Spread), flight, values.Range);
        }
    }

    /// <summary>Moves every knife in flight one tick, after the enemies moved: a knife meets them where they are now.</summary>
    private void MoveKnives() => _knives.Move(Level, Targets.ToList(), StrikeWithKnife, _events);

    /// <summary>
    /// A knife in flight met <paramref name="target"/> in <paramref name="zone"/>: the damage of its weapon, for its
    /// thrower, and the weapon's effect as after any other shot. Returns whether the hit counted - if not, the knife
    /// flies on (the showroom's exhibits).
    /// </summary>
    private bool StrikeWithKnife(ThrownKnife knife, ITarget target, HitZone zone)
    {
        var hit = new Hit(Weapons.ForDamage(knife.Weapon), zone, Balance.Ranged(knife.Weapon).Damage);
        if (!Damage(target, hit, knife.Thrower, out var dealt))
        {
            return false;
        }

        var struck = new StruckTargets();
        struck.Add(target, dealt);
        SetOffWeaponEffect(struck, knife.Weapon, knife.Thrower);
        return true;
    }

    /// <summary>Does a ball at <paramref name="centre"/> touch the upright cylinder <paramref name="body"/>?</summary>
    private static bool Touches(Vector3 centre, float radius, CylinderBody body)
    {
        var flat = new Vector2(centre.X - body.Position.X, centre.Z - body.Position.Z).Length();
        return flat <= body.Radius + radius
            && centre.Y + radius >= body.Position.Y
            && centre.Y - radius <= body.Position.Y + body.Height;
    }

    /// <summary>The bats, dead ones included (until the end of the level).</summary>
    public IReadOnlyList<Bat> Bats => _bats;

    /// <summary>The crypt wardens of the level (issue #335): only in the rooms just before Gorm.</summary>
    public IReadOnlyList<CryptWarden> CryptWardens => _wardens;

    /// <summary>Everything the weapons can hit: dummies and ghouls.</summary>
    public IEnumerable<ITarget> Targets => _dummies.Cast<ITarget>().Concat(Enemies);

    // Every enemy of every kind, once (issue #572): a new kind of enemy goes here, and with it into the rooms and out of
    // doorways that shut.
    internal IEnumerable<IEnemy> Enemies => _ghouls.Cast<IEnemy>().Concat(_bats).Concat(_wardens).Concat(_gorm is null ? [] : [_gorm]);

    /// <summary>
    /// The rules that turn a hit into damage (headshots, later items, ...). Part of the world, not static:
    /// adding a rule here changes every following hit.
    /// </summary>
    public DamageRules DamageRules { get; }

    /// <summary>Everything that happened in the latest tick (player and dummies). Read it after every tick.</summary>
    public IReadOnlyList<GameEvent> Events => _events;

    /// <summary>
    /// A swing of <paramref name="attacker"/> hits every target in the weapon's cone (see <see cref="MeleeStrike"/>).
    /// A heavy weapon (the club) also knocks living ghouls and bats back - further when charged; the whip pulls them in
    /// (<see cref="PullIn"/>); Gorm stands firm.
    /// </summary>
    private void StrikeWithMelee(MeleeSwung swing, Player attacker)
    {
        var values = Balance.Melee(swing.Weapon);
        BreakWalls(swing, attacker, values);
        ShatterBolts(swing, attacker, values);

        var struck = new StruckTargets();
        foreach (var target in Targets.Where(target => target.IsHittable).ToList())
        {
            if (MeleeStrike.Hits(Level, swing.Origin, swing.Direction, target.Body, values))
            {
                // A melee weapon hits the whole body at once - it has no hit zone (and so no headshot bonus).
                if (Damage(target, new Hit(Weapons.ForDamage(swing.Weapon), HitZone.Body, values.Damage, swing.Charge), attacker, out var dealt))
                {
                    struck.Add(target, dealt);
                }

                KnockBack(target, attacker, values, swing.Charge);
                PullIn(target, attacker, values, swing.Weapon);
            }
        }

        SetOffWeaponEffect(struck, swing.Weapon, attacker);
    }

    /// <summary>
    /// Blade Parry (issue #196): a swing of <paramref name="attacker"/>, who carries the item, shatters every blood bolt
    /// in its weapon's cone - as it would hit a body there (<see cref="MeleeStrike"/>; the ball counts as a body as tall
    /// and wide as itself). A shattered bolt does no more damage; it is gone at the end of this tick's
    /// <see cref="MoveProjectiles"/>. Without the item a swing passes through bolts as before.
    /// </summary>
    private void ShatterBolts(MeleeSwung swing, Player attacker, MeleeBalance values)
    {
        if (!ItemEffects.ShattersBolts(attacker.Items))
        {
            return;
        }

        foreach (var bolt in _projectiles.Where(bolt => !bolt.IsGone))
        {
            var ball = new CylinderBody(bolt.Position - new Vector3(0f, bolt.Radius, 0f), bolt.Radius, 2f * bolt.Radius);
            if (MeleeStrike.Hits(Level, swing.Origin, swing.Direction, ball, values))
            {
                bolt.IsGone = true;
                _events.Add(new ProjectileParried(bolt.Id, attacker.Id, bolt.Position));
            }
        }
    }

    /// <summary>
    /// After a whole swing or shot of <paramref name="weapon"/>: every enemy in <paramref name="struck"/> that still
    /// lives may catch the weapon's status effect (issue #505), with <paramref name="attacker"/> as its source. Every
    /// hit rolls for itself (issue #887): when n pellets of one blunderbuss shot hit an enemy, n rolls are made, and the
    /// effect takes hold if one of them succeeds. Coming after the hits, the effect never raises the damage of the hit
    /// that set it off; it counts from the next hit on, in this tick or a later one. An effect that acts on the attacker
    /// (Leech, issue #510) rolls for a killed enemy too - the killing hit dealt damage like any other - and heals once
    /// for every roll that succeeds, by the damage of that hit alone.
    /// </summary>
    private void SetOffWeaponEffect(StruckTargets struck, WeaponKind weapon, Player attacker)
    {
        var onTheAttacker = WeaponEffects.Of(weapon) is { } carried && WeaponEffects.ActsOnTheAttacker(carried);
        foreach (var enemy in struck.Targets.OfType<IEnemy>().Where(enemy => onTheAttacker || !enemy.IsDead))
        {
            SetOffForEachHit(struck.HitsOn(enemy), weapon, enemy, attacker);
        }
    }

    /// <summary>
    /// One roll for every hit on <paramref name="enemy"/> (<paramref name="damages"/>, the damage of each): all of them
    /// are rolled, so the number of draws depends on the hits only. An effect on the enemy is put on once, however many
    /// rolls succeed; Leech heals for each success.
    /// </summary>
    private void SetOffForEachHit(IReadOnlyList<int> damages, WeaponKind weapon, IEnemy enemy, Player attacker)
    {
        var put = false;
        foreach (var damage in damages)
        {
            if (WeaponEffects.RollHit(weapon) is not { } effect)
            {
                continue;
            }

            if (!WeaponEffects.ActsOnTheAttacker(effect))
            {
                if (put)
                {
                    continue;
                }

                put = true;
            }

            SetOff(effect, enemy, attacker, damage);
        }
    }

    /// <summary>
    /// A weapon's effect of <paramref name="kind"/> takes hold on a hit of <paramref name="attacker"/> on
    /// <paramref name="enemy"/> that dealt <paramref name="damage"/>: Leech heals the attacker (issue #510), every other
    /// effect goes on the enemy.
    /// </summary>
    private void SetOff(StatusKind kind, IEnemy enemy, Player attacker, int damage)
    {
        if (WeaponEffects.ActsOnTheAttacker(kind))
        {
            attacker.HealByLeech(damage, Balance.StatusEffects.Leech, _events);
            return;
        }

        ApplyStatus(enemy, kind, attacker);
    }

    private static void KnockBack(ITarget target, Player attacker, MeleeBalance values, float charge)
    {
        // How far: the attack's push times the enemy's own factor (issue #1023) - never "the player's".
        var away = target.Body.Position - attacker.Position;
        var knockback = target is IEnemy { IsDead: false } enemy ? enemy.Knockback : null;
        knockback?.Blow(away, values.KnockbackAt(charge), values.KnockbackTime);
    }

    /// <summary>
    /// A weapon that pulls (the whip, issue #202: <see cref="MeleeBalance.PullTo"/> above 0) drags a living ghoul or bat
    /// in towards <paramref name="attacker"/>, over <see cref="MeleeBalance.KnockbackTime"/> - charged or not. Gorm
    /// stands firm. How far: see <see cref="PullPath"/> (a ghoul stops at the edge of a pit, a bat keeps its height).
    /// </summary>
    private void PullIn(ITarget target, Player attacker, MeleeBalance values, WeaponKind weapon)
    {
        if (values.PullTo <= 0f)
        {
            return;
        }

        if (target is not IEnemy { IsDead: false, Knockback: { } knockback } enemy)
        {
            return;
        }

        var body = target.Body;
        var distance = PullPath.Distance(Level, body, enemy.StepHeight, enemy.WalksOnTheFloor, attacker.Position, values.PullTo);
        if (distance <= 0f)
        {
            return;
        }

        knockback.Start(attacker.Position - body.Position, distance, values.KnockbackTime);
        _events.Add(new MeleePulled(target.Id, attacker.Id, weapon, distance) { Place = body.Position });
    }

    /// <summary>
    /// A fully charged swing of any melee weapon breaks the cracked wall it is aimed at, within the weapon's range.
    /// Uncharged swings and shots leave it as it is.
    /// </summary>
    private void BreakWalls(MeleeSwung swing, Player attacker, MeleeBalance values)
    {
        if (swing.Charge < 1f)
        {
            return;
        }

        foreach (var wall in _doors.Where(IsUnbrokenWall).Where(wall => !wall.IsCrumbling))
        {
            if (Raycast.AgainstBox(swing.Origin, swing.Direction, wall.BoxMin, wall.BoxMax) is { } distance
                && distance <= values.Range && SeesWallFace(swing, distance))
            {
                StrikeWall(wall, attacker);
            }
        }
    }

    // Issue #1072: the blow reaches the wall only on a free line - not through a closed door, not through the stone
    // beside the wall. The line ends just in front of the face that was hit (the wall's own cells are solid in Level).
    private bool SeesWallFace(MeleeSwung swing, float distanceToWall)
    {
        const float margin = 0.03f; // m in front of the face; less than LineOfSight.StepLength
        var reach = Math.Max(0f, distanceToWall - margin);
        return LineOfSight.IsClear(Level, swing.Origin, swing.Origin + swing.Direction * reach);
    }

    // Issue #985: a wall of a room that is still fighting crumbles but stays (it falls when the room is cleared, see
    // CollapseWallsOf); any other wall falls at once, as before.
    private void StrikeWall(Door wall, Player attacker)
    {
        if (IsHeldByFight(wall))
        {
            wall.Crumble(attacker.Id);
            _events.Add(new WallCrumbled(wall.Id, attacker.Id));
            return;
        }

        BreakWall(wall, attacker.Id);
    }

    private void BreakWall(Door wall, int playerId)
    {
        wall.Break();
        UpdateLevel();
        LevelAsBuilt = WithUnbrokenWalls();
        _events.Add(new WallBroken(wall.Id, playerId));
    }

    // True while a room of the wall still has living enemies and is not cleared: its fight is not over.
    private bool IsHeldByFight(Door wall) => _rooms.Any(room =>
        !room.IsCleared && room.IsArena && room.DoorIds.Contains(wall.Id) && room.Enemies.Any(enemy => !enemy.IsDead));

    // Issue #985: the room is cleared - every wall of it that crumbled falls now, in the name of the player who struck it.
    private void CollapseWallsOf(RoomState room)
    {
        foreach (var wall in room.DoorIds.Select(id => _doors[id]).Where(wall => wall.IsCrumbling && !IsHeldByFight(wall)))
        {
            BreakWall(wall, wall.CrumbledBy!.Value);
        }
    }

    /// <summary>
    /// A shot hits the first thing on its ray within the weapon's range: a target (damage) or a wall, floor or
    /// ceiling (an impact). A piercing weapon (the rifle, the stake crossbow) goes on through as many more targets as
    /// its <see cref="RangedBalance.Pierce"/> says, each of them once and with the full damage - walls and columns always
    /// stop it. Instant - no flying bullet ("hitscan") - unless the weapon throws: then its knives start to fly instead.
    /// </summary>
    private void FireShot(ShotFired shot, Player attacker)
    {
        var values = Balance.Ranged(shot.Weapon);
        if (Balance.Thrown(shot.Weapon) is { } flight)
        {
            Throw(shot, attacker, values, flight);
            return;
        }

        var forward = Vector3.Normalize(shot.Direction);

        // Every target the shot struck with the damage of each pellet that hit it (issue #887: the effect rolls per pellet).
        var struck = new StruckTargets();
        for (var pellet = 0; pellet < values.Pellets; pellet++)
        {
            FirePellet(shot.Origin, Spread(forward, values.Spread), values, shot.Weapon, attacker, struck);
        }

        SetOffWeaponEffect(struck, shot.Weapon, attacker);
    }

    /// <summary>
    /// A direction in the cone <paramref name="degrees"/> wide around <paramref name="forward"/>, evenly spread over
    /// the cone's cross-section. The roll comes from the seed (coop rule: the same seed gives the same spread).
    /// </summary>
    private Vector3 Spread(Vector3 forward, float degrees)
    {
        if (degrees <= 0f)
        {
            return forward;
        }

        var halfAngle = degrees / 2f * MathF.PI / 180f;
        var tilt = halfAngle * MathF.Sqrt((float)_shotRandom.NextDouble());
        var around = 2f * MathF.PI * (float)_shotRandom.NextDouble();

        // Two directions across the shot: sideways and (roughly) up.
        var helper = MathF.Abs(forward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        var side = Vector3.Normalize(Vector3.Cross(helper, forward));
        var up = Vector3.Cross(forward, side);
        var across = side * MathF.Cos(around) + up * MathF.Sin(around);
        return Vector3.Normalize(forward * MathF.Cos(tilt) + across * MathF.Sin(tilt));
    }

    /// <summary>How far along the ray it meets the nearest of the target's shot bodies, or null if it misses them all.</summary>
    private static float? NearestShotBody(Vector3 origin, Vector3 direction, ITarget target) =>
        target.ShotBodies
            .Select(body => Raycast.AgainstCylinder(origin, direction, body))
            .Min(); // Min of float? skips the nulls, and is null if all are null.

    /// <summary>
    /// One bullet (or pellet) along <paramref name="direction"/>: hits up to 1 + pierce targets before the first wall.
    /// Every target it really struck goes into <paramref name="struck"/>, with the damage it dealt.
    /// </summary>
    private void FirePellet(Vector3 origin, Vector3 direction, RangedBalance values, WeaponKind kind, Player attacker, StruckTargets struck)
    {
        var weapon = Weapons.ForDamage(kind);
        var wall = Raycast.AgainstLevel(Level, origin, direction, values.Range);
        var reach = wall?.Distance ?? values.Range;

        // Every target on the ray before the wall, nearest first; the shot takes the first one and pierces on. Only a hit
        // that counts uses up a place (issue #793: a target that ignores the hit - the showroom's exhibits - does not
        // stop a stake that would pierce on).
        var places = 1 + values.Pierce;
        var counted = 0;
        foreach (var (target, distance) in Targets.Where(candidate => candidate.IsHittable)
            .Select(candidate => (Target: candidate, Distance: NearestShotBody(origin, direction, candidate)))
            .Where(hit => hit.Distance is { } distance && distance <= reach)
            .OrderBy(hit => hit.Distance)
            .ToList())
        {
            var zone = target.ZoneAt(origin + direction * distance!.Value);
            if (Damage(target, new Hit(weapon, zone, values.Damage), attacker, out var dealt))
            {
                struck.Add(target, dealt);
                if (++counted == places)
                {
                    break;
                }
            }
        }

        // Not stopped by enough targets: the bullet ends in the wall.
        if (counted < places && wall is { } impact)
        {
            _events.Add(new BulletImpact(impact.Point, impact.Normal, kind));
        }
    }

    /// <summary>The flat direction from <paramref name="from"/> to <paramref name="to"/> (length 1), or +Z if they are on top of each other.</summary>
    internal static Vector3 FacingTowards(Vector3 from, Vector3 to)
    {
        var flat = (to - from) with { Y = 0f };
        return flat.LengthSquared() > 0.0001f ? Vector3.Normalize(flat) : Vector3.UnitZ;
    }

    // The share of a hit's damage a guarded target lets through from where the attacker stands (a flame's pulse comes from everywhere).
    private static float GuardAgainst(ITarget target, Weapon weapon, Player attacker) =>
        target is IGuarded guarded && weapon != Weapon.CleansingFlame ? guarded.DamageFactorFrom(attacker.Position) : 1f;

    /// <summary>
    /// Turns a hit of <paramref name="attacker"/> into damage with the world's rules and applies it. If it kills an
    /// enemy, the attacker gets that enemy's experience - only the killing hit counts (online co-op: the one who
    /// finishes it off, not everyone who hit it). Returns whether the hit counted (false in the showroom, or for a
    /// target that ignores it), and in <paramref name="dealt"/> the damage it dealt (issue #510: what Leech takes its share of).
    /// </summary>
    private bool Damage(ITarget target, Hit hit, Player attacker, out int dealt)
    {
        dealt = 0;

        // The showroom's enemies are exhibits: hits do nothing to them.
        if (IsShowroom)
        {
            return false;
        }

        var result = DamageRules.Calculate(hit with
        {
            DamageBoons = attacker.BoonCount(Boon.Damage),
            TargetStatus = (target as IEnemy)?.Status,
            AttackerItems = attacker.Items,
            TargetGuard = GuardAgainst(target, hit.Weapon, attacker),
        });
        var wasAlive = target.IsHittable;
        var eventsBefore = _events.Count;
        var taken = target.TakeDamage(result.Amount, _events, result.IsCritical, DamageKinds.Of(hit.Weapon));

        // The target's own hit event does not say what hit it; this one does (issue #267: the blade sound only for the
        // blade). Only if the hit counted - a target that ignores it (already down) reports nothing.
        var counted = _events.Count > eventsBefore;
        if (counted)
        {
            dealt = taken;
            _events.Insert(eventsBefore + 1, new TargetHitBy(target.Id, attacker.Id, hit.Weapon) { Hard = target is TrainingDummy, Charge = hit.Charge });
        }

        // A sleeping enemy that is hit wakes up - together with its whole room (the room is not sealed by that). Since
        // issue #424 this is only the boss room: a combat room's enemies are hidden (not hittable) until it seals.
        if (_asleep.Contains(target.Id))
        {
            foreach (var room in _rooms.Where(room => room.Enemies.Contains(target)))
            {
                WakeUp(room);
            }
        }

        var experience = target is IEnemy { IsDead: true } beaten ? beaten.Experience : 0;
        if (wasAlive && experience > 0)
        {
            attacker.AddExperience(experience, _events);
        }

        // Every kill of an enemy - Gorm, too - heals the one who made it if he carries the Silver Rosary (issue #195).
        if (wasAlive && target is IEnemy { IsDead: true })
        {
            attacker.HealByKill(_events);
        }

        // The item Leech (issue #196) heals by every hit on an enemy with the damage it really dealt - a dummy, like for
        // the weapon effect Leech, gives nothing.
        if (counted && target is IEnemy)
        {
            attacker.HealByLeechItem(dealt, _events);
        }

        return counted;
    }

    /// <summary>
    /// Puts a status effect of <paramref name="kind"/> from <paramref name="source"/> on <paramref name="enemy"/> for its
    /// duration from the balance values (issue #504), refreshing one that already lasts. A dead enemy takes none; then
    /// this returns false - as for an enemy immune to the kind (issue #509: Gorm after a stun) or a kind that acts on the
    /// attacker (issue #510: Leech); none of them reports anything.
    /// Weapons with an effect set it off through here (issue #505); tests may call it directly.
    /// </summary>
    internal bool ApplyStatus(IEnemy enemy, StatusKind kind, Player source)
    {
        if (enemy.IsDead || WeaponEffects.ActsOnTheAttacker(kind))   // Leech (issue #510) is no state on the enemy
        {
            return false;
        }

        var ticks = StatusTicksOn(enemy, kind);
        if (ticks == 0)
        {
            return false;
        }

        enemy.Status.Apply(kind, ticks, source.Id);
        _events.Add(new StatusApplied(enemy.Id, kind, source.Id));
        return true;
    }

    /// <summary>
    /// How many ticks a fresh effect of <paramref name="kind"/> lasts on <paramref name="enemy"/>: the same for every
    /// enemy, but for the cases in this table; 0 if it does not take hold.
    /// </summary>
    private int StatusTicksOn(IEnemy enemy, StatusKind kind) => (enemy, kind) switch
    {
        (Gorm _, StatusKind.Stun) => Stun.LandOnGorm(enemy.Status, Balance.StatusEffects.Stun),
        _ => StatusTicks(kind),
    };

    /// <summary>How many ticks a fresh effect of <paramref name="kind"/> lasts (at least one).</summary>
    private int StatusTicks(StatusKind kind) => kind switch
    {
        StatusKind.Marked => Math.Max(1, SimulationClock.SecondsToTicks(Balance.StatusEffects.Marked.Seconds)),
        StatusKind.CleansingFlame => CleansingFlame.DurationTicks(Balance.StatusEffects.CleansingFlame),
        StatusKind.GraveChill => GraveChill.DurationTicks(Balance.StatusEffects.GraveChill),
        StatusKind.Stun => Stun.DurationTicks(Balance.StatusEffects.Stun),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown status effect."),
    };

    /// <summary>
    /// Counts down the status effects of every enemy by one tick, at the end of a tick (after every hit of it): an
    /// effect of N ticks counts for the hits of N ticks - put on during tick T, of ticks T .. T+N-1; put on between
    /// ticks, of the next N - and ends at the end of the last of them.
    /// </summary>
    private void TickStatusEffects()
    {
        foreach (var enemy in Enemies)
        {
            BurnWithCleansingFlame(enemy);
            enemy.Status.Tick(enemy.Id, _events);
        }
    }

    /// <summary>
    /// Issue #507: an enemy that carries a Cleansing Flame takes its pulse of damage on this tick of the flame (none
    /// between the pulses), through <see cref="Damage"/> like a hit - so a kill counts for the player who set the flame
    /// off (online co-op: a player, by number). A dead enemy burns no more; a flame whose player is no longer in the game
    /// does no damage.
    /// </summary>
    private void BurnWithCleansingFlame(IEnemy enemy)
    {
        if (enemy.IsDead || enemy.Status.Get(StatusKind.CleansingFlame) is not { } flame)
        {
            return;
        }

        var amount = CleansingFlame.DamageOnTick(enemy.Status.AgeOf(StatusKind.CleansingFlame) + 1, Balance.StatusEffects.CleansingFlame);
        var source = Players.FirstOrDefault(player => player.Id == flame.SourcePlayerId);
        if (amount > 0 && source is not null)
        {
            Damage(enemy, new Hit(Weapon.CleansingFlame, HitZone.Body, amount), source, out _);
        }
    }

    /// <summary>
    /// Every Ashen Heart that broke in this tick (issue #196) goes back into the loot pool: it is the one item that can be
    /// found again (decision record 0008).
    /// </summary>
    private void PutBackBrokenHearts()
    {
        foreach (var _ in _events.OfType<AshenHeartBroke>().ToList())
        {
            LootPool.PutBack(Equipment.Of(ItemKind.AshenHeart));
        }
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
