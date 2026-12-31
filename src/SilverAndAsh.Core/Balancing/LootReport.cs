using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Balancing;

/// <summary>What one source gave in one run: pieces of equipment (weapons and items apart), silver, and the small things.</summary>
/// <param name="Weapons">Weapons found.</param>
/// <param name="Items">Items found.</param>
/// <param name="Silver">Silver in all piles (including the extra silver that comes when the loot pool is empty).</param>
/// <param name="Vials">Blood vials.</param>
/// <param name="Ammo">Consecrated ammunition.</param>
/// <param name="Keys">Keys.</param>
public sealed record LootTotals(int Weapons, int Items, int Silver, int Vials, int Ammo, int Keys)
{
    /// <summary>Nothing found.</summary>
    public static LootTotals None { get; } = new(0, 0, 0, 0, 0, 0);

    /// <summary>The sum of two totals.</summary>
    public LootTotals Plus(LootTotals other) =>
        new(Weapons + other.Weapons, Items + other.Items, Silver + other.Silver, Vials + other.Vials, Ammo + other.Ammo, Keys + other.Keys);
}

/// <summary>One piece of equipment found, with where it came from.</summary>
/// <param name="Source">One of the <see cref="LootReport"/> sources.</param>
/// <param name="Piece">The piece.</param>
/// <param name="Chest">The chest it came from as the level made it (tier of its contents, lock) - null for Gorm.</param>
public sealed record LootPiece(string Source, Equipment Piece, ChestPlan? Chest);

/// <summary>Everything the loot of one run (one seed) gave, by source.</summary>
/// <param name="Seed">The seed of the run.</param>
/// <param name="BySource">Totals for every source of <see cref="LootReport.Sources"/> (zero if it gave nothing).</param>
/// <param name="Pieces">All pieces of equipment in the order they dropped.</param>
/// <param name="Chests">Chests in the level.</param>
/// <param name="ChestsByTier">Chests in the level by the tier of their contents (issues #975, #1306); null for a run made by hand.</param>
/// <param name="LockedChests">Locked chests in the level (issue #1306).</param>
/// <param name="ChestsOpened">Chests the measurement could open (all of them, unless something blocks the way).</param>
/// <param name="TreasureLocks">Locks in treasure rooms: locked doors into one and locked chests in one (issue #974).</param>
/// <param name="Locks">All locks of the level: locked doors and locked chests, wherever they are (issue #1811).</param>
public sealed record LootRun(int Seed, IReadOnlyDictionary<string, LootTotals> BySource, IReadOnlyList<LootPiece> Pieces, int Chests, int ChestsOpened, int TreasureLocks = 0, IReadOnlyDictionary<ItemTier, int>? ChestsByTier = null, int LockedChests = 0, int Locks = 0)
{
    /// <summary>Everything the run gave, all sources together.</summary>
    public LootTotals Total => BySource.Values.Aggregate(LootTotals.None, (sum, totals) => sum.Plus(totals));
}

/// <summary>One figure over many runs: smallest, median, largest value, the mean, and the share of runs with 0 (issue #974).</summary>
public sealed record LootSummary(string Source, string Metric, int Min, double Median, int Max, double Mean, double ZeroShare, double StdDev)
{
    /// <summary>Standard deviation divided by the mean (0 if the mean is 0): how much the figure spreads, comparable between figures.</summary>
    public double Variation => Mean == 0 ? 0 : StdDev / Mean;
}

/// <summary>
/// The loot report (issue #974): what a run really gives in loot, over many seeds. Nothing is worked out with a formula:
/// every seed builds its level with <see cref="LevelZero.NewRun"/> and the world plays the loot rules itself - the
/// enemies are beaten (their drops come from the world's drop rules), every room is entered so that it clears and its
/// chest rises, every chest is opened with F at the chest (key, lid, loot pool), and last Gorm falls. All chance comes
/// from the seed in the world, so the same seeds give the same report.
/// <para>
/// What it does not show: a real run's loot depends on how it is played - which enemies are beaten in which order
/// (the silver rolls share one stream), which chests are opened in which order (the loot pool gives each piece once, so
/// the order changes who gets what) and whether the player gets to all of it. Here every enemy is beaten first (the
/// order of the world's lists), then the rooms are visited in room order with their chests, Gorm comes last, and every
/// chest has a key.
/// </para>
/// </summary>
public static class LootReport
{
    public const string Enemies = "Enemies";
    public const string ClearedRooms = "Cleared rooms (keys)";
    public const string TreasureChests = "Treasure room chests";
    public const string SecretChests = "Secret room chests";
    public const string Gorm = "Gorm";

    /// <summary>All sources, in the order of the report.</summary>
    public static IReadOnlyList<string> Sources { get; } = [Enemies, ClearedRooms, TreasureChests, SecretChests, Gorm];

    /// <summary>The label of the total over all sources.</summary>
    public const string All = "All together";

    /// <summary>The metrics of a <see cref="LootTotals"/>, in the order of the report.</summary>
    public static IReadOnlyList<(string Name, Func<LootTotals, int> Of)> Metrics { get; } =
    [
        ("Weapons", totals => totals.Weapons),
        ("Items", totals => totals.Items),
        ("Silver", totals => totals.Silver),
        ("Blood vials", totals => totals.Vials),
        ("Ammunition", totals => totals.Ammo),
        ("Keys", totals => totals.Keys),
    ];

    private static readonly PlayerInput Interact = PlayerInput.None with { Interact = true };

    /// <summary>The runs of the seeds <paramref name="first"/> .. <paramref name="last"/> (both included), in seed order.</summary>
    public static IReadOnlyList<LootRun> Run(IReadOnlyList<RoomTemplate> templates, Balance balance, int first, int last)
    {
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(last, first);

        // Every seed has its own world and shares nothing, so they run side by side; AsOrdered keeps the seed order.
        var levelZero = new LevelZero(templates);
        return Enumerable.Range(first, last - first + 1).AsParallel().AsOrdered()
            .Select(seed => Measure(levelZero.NewRun(seed, balance)))
            .ToList();
    }

    /// <summary>Plays the loot of <paramref name="world"/> (a fresh run) as described for the class and reports what dropped.</summary>
    public static LootRun Measure(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var tally = new Tally(world);

        // 1. Everybody but Gorm falls; the world rolls the drops of the dead in its next tick, a warden's appears later (#1546).
        foreach (var enemy in world.Enemies.Where(enemy => !ReferenceEquals(enemy, world.Gorm)).ToList())
        {
            enemy.TakeDamage(1_000_000, new List<GameEvent>());
        }

        tally.Step(Enemies, ticks: GameWorld.WardenLootDelayTicks);

        // 2. Every room in room order: the player stands in it (an arena with all enemies dead clears and drops a key
        //    maybe), then its chests are opened. Gorm's room is not entered: he is still alive.
        foreach (var room in world.Rooms.Where(room => room.Kind != RoomKind.Boss))
        {
            Enter(world, room);
            tally.Step(ClearedRooms, ticks: SimulationClock.SecondsToTicks(Chest.RiseSeconds) + 2);
            foreach (var chest in world.Chests.Where(chest => chest.Plan.Room == room.Index))
            {
                tally.Open(chest, SourceOf(room.Kind));
            }
        }

        // 3. Gorm.
        if (world.Gorm is { } gorm)
        {
            gorm.TakeDamage(1_000_000, new List<GameEvent>());
            tally.Step(Gorm, ticks: 3);
        }

        return tally.ToRun();
    }

    /// <summary>The source a chest or room key of a room of <paramref name="kind"/> belongs to.</summary>
    private static string SourceOf(RoomKind kind) => kind switch
    {
        RoomKind.Treasure => TreasureChests,
        RoomKind.Secret => SecretChests,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only treasure and secret rooms hold chests."),
    };

    // The player stands, at rest, on the floor cell nearest to the middle of the room.
    private static void Enter(GameWorld world, RoomState room)
    {
        var (x, z) = PlacementMath.MiddleCell(room.Cells);
        world.Player.PlaceAt(world.Level.CellCenter(x, z));
    }

    private sealed class Tally(GameWorld world)
    {
        private readonly Dictionary<string, LootTotals> _by = Sources.ToDictionary(source => source, _ => LootTotals.None);
        private readonly List<LootPiece> _pieces = [];
        private int _opened;

        public void Step(string source, int ticks = 1, ChestPlan? chest = null)
        {
            for (var i = 0; i < ticks; i++)
            {
                world.Tick(PlayerInput.None);
                Count(source, chest);
            }
        }

        /// <summary>Opens <paramref name="chest"/> with F, as a player would: stands in front of it, looks at it, has a key.</summary>
        public void Open(Chest chest, string source)
        {
            if (!StandInFront(chest))
            {
                return;
            }

            if (chest.IsLocked)
            {
                world.Player.AddKeys(1);
            }

            world.Tick(Interact);
            if (!chest.IsOpen)
            {
                return;
            }

            _opened++;
            Count(source, chest.Plan);
            // Let the lid open (issue #1338) and the loot fall; nothing more can drop from a chest.
            Step(source, ticks: Chest.TotalOpeningTicks(chest.HadLock), chest.Plan);
        }

        public LootRun ToRun() => new(world.Seed, _by, _pieces, world.Chests.Count, _opened, TreasureLocks(),
            world.Chests.GroupBy(chest => chest.Plan.Tier).ToDictionary(group => group.Key, group => group.Count()),
            world.Chests.Count(chest => chest.Plan.IsLocked), AllLocks());

        // Counted from the world itself, too, so the report checks the key cap (issue #1811) against its own count.
        private int AllLocks() =>
            world.Doors.Count(door => door.Kind == DoorKind.Locked) + world.Chests.Count(chest => chest.Plan.IsLocked);

        // Counted from the world itself, not with the loot plan's rule, so the report checks that rule.
        private int TreasureLocks()
        {
            var treasure = world.Rooms.Where(room => room.Kind == RoomKind.Treasure).Select(room => room.Index).ToHashSet();
            var doors = world.Doors.Count(door => door.Kind == DoorKind.Locked && (treasure.Contains(door.RoomA) || treasure.Contains(door.RoomB)));
            return doors + world.Chests.Count(chest => chest.Plan.IsLocked && treasure.Contains(chest.Plan.Room));
        }

        // Tries the four sides, 0.9 m away (still inside the chest's cell): the first one from which F would use this chest.
        private bool StandInFront(Chest chest)
        {
            foreach (var step in new[] { new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, -0.9f), new Vector3(0.9f, 0f, 0f), new Vector3(-0.9f, 0f, 0f) })
            {
                var player = world.Player;
                player.PlaceAt(chest.Position + step);
                LookAt(player, chest.Position + new Vector3(0f, Chest.Height / 2f, 0f));
                if (ReferenceEquals(world.InteractionTarget(player), chest))
                {
                    return true;
                }
            }

            return false;
        }

        private static void LookAt(Player player, Vector3 point)
        {
            var to = point - player.EyePosition;
            var yaw = MathF.Atan2(to.X, to.Z);
            var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
            var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
            player.Look(PlayerInput.None with { Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity });
        }

        // Adds what this tick's events say dropped. Silver, keys and consumables of a source are what its events say.
        private void Count(string source, ChestPlan? chest)
        {
            foreach (var found in world.Events)
            {
                var add = found switch
                {
                    SilverDropped silver => new LootTotals(0, 0, silver.Amount, 0, 0, 0),
                    KeyDropped => new LootTotals(0, 0, 0, 0, 0, 1),
                    PickupDropped { Kind: ConsumableKind.BloodVial } => new LootTotals(0, 0, 0, 1, 0, 0),
                    PickupDropped { Kind: ConsumableKind.ConsecratedAmmo } => new LootTotals(0, 0, 0, 0, 1, 0),
                    EquipmentDropped { Piece.IsWeapon: true } => new LootTotals(1, 0, 0, 0, 0, 0),
                    EquipmentDropped => new LootTotals(0, 1, 0, 0, 0, 0),
                    _ => null,
                };
                if (add is null)
                {
                    continue;
                }

                // What drops while the room clears or the lid opens belongs to the source that is being played.
                _by[source] = _by[source].Plus(add);
                if (found is EquipmentDropped piece)
                {
                    _pieces.Add(new LootPiece(source, piece.Piece, chest));
                }
            }
        }
    }

    /// <summary>
    /// The summary of every metric for every source and for all together, over <paramref name="runs"/> (nothing for an empty list).
    /// The median of an even number of runs is the mean of the two middle ones.
    /// </summary>
    public static IReadOnlyList<LootSummary> Summarize(IReadOnlyList<LootRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var rows = new List<LootSummary>();
        if (runs.Count == 0)
        {
            return rows;
        }

        foreach (var source in Sources.Append(All))
        {
            foreach (var (name, of) in Metrics)
            {
                var values = runs.Select(run => of(source == All ? run.Total : run.BySource[source])).Order().ToList();
                var middle = values.Count / 2;
                var mean = values.Average();
                var median = values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2.0;
                rows.Add(new LootSummary(source, name, values[0], median, values[^1], mean, values.Count(value => value == 0) / (double)values.Count, Math.Sqrt(values.Average(value => Math.Pow(value - mean, 2)))));
            }
        }

        return rows;
    }

    /// <summary>The runs as CSV: one line per seed and source, the metrics as columns (plus the line "All together").</summary>
    public static string ToCsv(IReadOnlyList<LootRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var culture = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.Append("seed,source,").AppendJoin(',', Metrics.Select(metric => metric.Name.Replace(' ', '_').ToLowerInvariant())).AppendLine();
        foreach (var run in runs)
        {
            foreach (var source in Sources.Append(All))
            {
                var totals = source == All ? run.Total : run.BySource[source];
                text.Append(run.Seed.ToString(culture)).Append(',').Append(source).Append(',')
                    .AppendJoin(',', Metrics.Select(metric => metric.Of(totals).ToString(culture))).AppendLine();
            }
        }

        return text.ToString();
    }

    /// <summary>The summary as Markdown tables, one per source (plus all together), and the pieces by where they came from.</summary>
    public static string ToMarkdown(IReadOnlyList<LootRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        var culture = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        var summary = Summarize(runs);
        foreach (var source in Sources.Append(All))
        {
            text.Append("**").Append(source).AppendLine("**").AppendLine();
            text.AppendLine("| Value (sum per run) | Min | Median | Max | Mean | Std dev | Variation | Runs with 0 |").AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
            foreach (var row in summary.Where(row => row.Source == source))
            {
                text.AppendLine(string.Create(culture, $"| {row.Metric} | {row.Min} | {row.Median:0.#} | {row.Max} | {row.Mean:0.0#} | {row.StdDev:0.0#} | {row.Variation:0.00} | {row.ZeroShare:P0} |"));
            }

            text.AppendLine();
        }

        AppendExtras(text, runs);
        return text.ToString();
    }

    /// <summary>The pieces of equipment per run (how many runs had how many), the tier of the pieces by where they came from, the chests, and the seeds at both ends.</summary>
    private static void AppendExtras(StringBuilder text, IReadOnlyList<LootRun> runs)
    {
        var culture = CultureInfo.InvariantCulture;
        int Pieces(LootRun run) => run.Total.Weapons + run.Total.Items;

        text.AppendLine("**Equipment per run (weapons and items together)**").AppendLine();
        text.AppendLine("| Pieces | Runs |").AppendLine("|---:|---:|");
        foreach (var group in runs.GroupBy(Pieces).OrderBy(group => group.Key))
        {
            text.AppendLine(string.Create(culture, $"| {group.Key} | {group.Count()} |"));
        }

        var tiers = Enum.GetValues<ItemTier>();
        text.AppendLine().AppendLine("**Tier of the pieces found, by origin** (all runs together)").AppendLine();
        text.Append("| Origin | ").AppendJoin(" | ", tiers).AppendLine(" |");
        text.Append("|---|").Append(string.Concat(tiers.Select(_ => "---:|"))).AppendLine();
        var pieces = runs.SelectMany(run => run.Pieces).ToList();
        // Issue #1306: the place and the lock decide the tier of a chest's contents - one row for each.
        var origins = new[] { TreasureChests, SecretChests }
            .SelectMany(source => new[] { false, true }.Select(locked => (
                Name: $"{source}, {(locked ? "locked" : "unlocked")}",
                Takes: (Func<LootPiece, bool>)(piece => piece.Source == source && piece.Chest is { } chest && chest.IsLocked == locked))))
            .Append((Name: Gorm, Takes: piece => piece.Chest is null && piece.Source == Gorm));
        foreach (var origin in origins)
        {
            var from = pieces.Where(origin.Takes).ToList();
            text.Append("| ").Append(origin.Name).Append(" | ")
                .AppendJoin(" | ", tiers.Select(tier => from.Count(piece => piece.Piece.Tier == tier).ToString(culture))).AppendLine(" |");
        }

        var chests = runs.Select(run => run.Chests).Order().ToList();
        text.AppendLine().AppendLine(string.Create(culture, $"Chests per run: min {chests[0]}, median {chests[chests.Count / 2]}, max {chests[^1]}; opened {runs.Sum(run => run.ChestsOpened)} of {runs.Sum(run => run.Chests)}.")).AppendLine();
        // Issue #1568: a chest that gave nothing, and a level without any chest.
        var empty = runs.Sum(run => run.ChestsOpened - run.Pieces.Count(piece => piece.Chest is not null));
        text.AppendLine(string.Create(culture, $"Opened chests without equipment: {empty}; runs without any chest: {runs.Count(run => run.Chests == 0)} of {runs.Count}; mean chests per run {chests.Average():0.00}, mean pieces per run {runs.Average(Pieces):0.00}.")).AppendLine();

        foreach (var tier in tiers)
        {
            var byTier = runs.Where(run => run.ChestsByTier is not null).Select(run => run.ChestsByTier!.GetValueOrDefault(tier)).Order().ToList();
            if (byTier.Count > 0 && byTier[^1] > 0)
            {
                text.AppendLine(string.Create(culture, $"Chests with {tier} contents per run: min {byTier[0]}, median {byTier[byTier.Count / 2]}, max {byTier[^1]}, mean {byTier.Average():0.00}.")).AppendLine();
            }
        }

        var lockedChests = runs.Select(run => run.LockedChests).Order().ToList();
        text.AppendLine(string.Create(culture, $"Locked chests per run: min {lockedChests[0]}, median {lockedChests[lockedChests.Count / 2]}, max {lockedChests[^1]}, mean {lockedChests.Average():0.00}.")).AppendLine();

        // Issue #974: are there as many keys as locks in the treasure rooms (their locked doors and locked chests)?
        var locks = runs.Select(run => run.TreasureLocks).Order().ToList();
        var shortOfKeys = runs.Count(run => run.Total.Keys < run.TreasureLocks);
        text.AppendLine(string.Create(culture, $"Locks in treasure rooms per run: min {locks[0]}, median {locks[locks.Count / 2]}, max {locks[^1]}; runs with fewer keys than these locks: {shortOfKeys} of {runs.Count}.")).AppendLine();

        // Issue #1811: the same against every lock of the level, and how far the keys go beyond the locks or stay below them.
        var all = runs.Select(run => run.Locks).Order().ToList();
        var spare = runs.Select(run => run.Total.Keys - run.Locks).Order().ToList();
        text.AppendLine(string.Create(culture, $"Locks per run (all doors and chests): min {all[0]}, median {all[all.Count / 2]}, max {all[^1]}, mean {all.Average():0.00}; runs with fewer keys than locks: {spare.Count(value => value < 0)} of {runs.Count}.")).AppendLine();
        text.AppendLine(string.Create(culture, $"Keys minus locks per run: min {spare[0]}, median {spare[spare.Count / 2]}, max {spare[^1]}, mean {spare.Average():0.00}.")).AppendLine();

        text.AppendLine("**Outliers** (seed and value)").AppendLine();
        text.AppendLine("| Measure | Lowest | Highest |").AppendLine("|---|---|---|");
        foreach (var (name, of) in new (string, Func<LootRun, int>)[] { ("Pieces of equipment", Pieces), ("Silver", run => run.Total.Silver), ("Weapons", run => run.Total.Weapons) })
        {
            string Seeds(IEnumerable<LootRun> ordered) => string.Join(", ", ordered.Take(3).Select(run => string.Create(culture, $"{run.Seed} ({of(run)})")));
            text.Append("| ").Append(name).Append(" | ").Append(Seeds(runs.OrderBy(of).ThenBy(run => run.Seed)))
                .Append(" | ").Append(Seeds(runs.OrderByDescending(of).ThenBy(run => run.Seed))).AppendLine(" |");
        }
    }
}
