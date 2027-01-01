using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>How one run is played: the values, the order, the weapons and the limits that keep it from running on for ever.</summary>
internal sealed record RunSettings(Balance Balance)
{
    public RunOrder Order { get; init; } = RunOrder.All;

    /// <summary>Null: blade and pistol, changing hands for the combo. Otherwise this one weapon.</summary>
    public WeaponKind? Weapon { get; init; }

    /// <summary>False: the player cannot die, so that every run goes to its end.</summary>
    public bool Mortal { get; init; }

    public int TickLimit { get; init; } = 60 * 60 * 30;

    /// <summary>So many ticks without any change end the run as stuck.</summary>
    public int StuckTicks { get; init; } = 60 * 45;

    /// <summary>So many ticks in one room, all visits together, are a hang: its chores are given up.</summary>
    public int RoomTicks { get; init; } = 60 * 60 * 5;

    public int ChoreTicks { get; init; } = RunBot.ChoreTicks;

    /// <summary>The values of the world: as given, or with a player who cannot die.</summary>
    public Balance World => Mortal ? Balance : Balance with { Player = Balance.Player with { MaxHealth = 1_000_000 } };
}

/// <summary>What one seed of mode "run" came to; <see cref="Numbers"/> are the ones its table adds up.</summary>
internal sealed record LevelOutcome(int Seed, FightEnd End, string Place, RunNumbers Numbers)
{
    /// <summary>What is left lying in the level, one line each, with the room, the cell and why.</summary>
    public IReadOnlyList<string> Unreached { get; init; } = [];
}

/// <summary>The numbers of a run, all as decimals so that a mean of runs is the same record.</summary>
internal sealed record RunNumbers
{
    public double Ticks { get; init; }
    public double RoomsEntered { get; init; }
    public double Rooms { get; init; }
    public double KeysFound { get; init; }
    public double KeysUsed { get; init; }
    public double KeysLeft { get; init; }
    public double LocksOpened { get; init; }
    public double Locks { get; init; }
    public double SilverFound { get; init; }
    public double SilverSpent { get; init; }
    public double SilverLeft { get; init; }
    public double SilverLying { get; init; }
    public double WellThrows { get; init; }
    public double ChestsOpened { get; init; }
    public double Chests { get; init; }
    public TierCounts Found { get; init; } = TierCounts.None;
    public double ItemsTaken { get; init; }
    public double PropsBroken { get; init; }
    public double VialsTaken { get; init; }
    public double Experience { get; init; }
    public double Level { get; init; }
    public double DamageTaken { get; init; }
    public double HealthLeft { get; init; }

    /// <summary>The mean of several runs, number by number.</summary>
    public static RunNumbers Mean(IReadOnlyList<RunNumbers> runs)
    {
        var mean = new RunNumbers();
        foreach (var number in typeof(RunNumbers).GetProperties().Where(each => each.PropertyType == typeof(double)))
        {
            number.SetValue(mean, runs.Count == 0 ? 0 : runs.Average(run => (double)number.GetValue(run)!));
        }

        return mean with { Found = new TierCounts(tier => runs.Count == 0 ? 0 : runs.Average(run => run.Found.Of(tier))) };
    }
}

/// <summary>
/// Equipment per tier of <see cref="ItemTier"/>, in the order of the enum: a new tier has its place and its column by
/// itself. Compares by value, as <see cref="RunNumbers"/> does.
/// </summary>
internal sealed class TierCounts(Func<ItemTier, double> of) : IEquatable<TierCounts>
{
    private static readonly ItemTier[] Order = Enum.GetValues<ItemTier>();
    private readonly double[] _counts = [.. Order.Select(of)];

    public static IReadOnlyList<ItemTier> Tiers => Order;

    public static TierCounts None { get; } = new(_ => 0);

    public double Of(ItemTier tier) => _counts[Array.IndexOf(Order, tier)];

    public double Sum => _counts.Sum();

    public bool Equals(TierCounts? other) => other is not null && _counts.SequenceEqual(other._counts);

    public override bool Equals(object? obj) => Equals(obj as TierCounts);

    public override int GetHashCode() => _counts.Aggregate(0, HashCode.Combine);

    public override string ToString() => string.Join("/", _counts);
}

/// <summary>Counts what the events of a run tell: keys, silver, chests, equipment, vials, props.</summary>
internal sealed class RunTally
{
    private readonly Dictionary<ItemTier, int> _tiers = [];

    public int KeysFound { get; private set; }
    public int DoorsUnlocked { get; private set; }
    public int ChestsUnlocked { get; private set; }
    public int SilverFound { get; private set; }
    public int WellThrows { get; private set; }
    public int ChestsOpened { get; private set; }
    public int ItemsTaken { get; private set; }
    public int PropsBroken { get; private set; }
    public int VialsTaken { get; private set; }

    public int Of(ItemTier tier) => _tiers.GetValueOrDefault(tier);

    /// <summary>One more piece of <paramref name="tier"/> has appeared.</summary>
    public void AddFound(ItemTier tier) => _tiers[tier] = Of(tier) + 1;

    public void Add(IEnumerable<GameEvent> events)
    {
        foreach (var gameEvent in events)
        {
            Add(gameEvent);
        }
    }

    // One line per kind of event: a new one is a new line here.
    private void Add(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case KeyTaken: KeysFound++; break;
            case DoorUnlocked: DoorsUnlocked++; break;
            case ChestUnlocked: ChestsUnlocked++; break;
            case SilverTaken taken: SilverFound += taken.Amount; break;
            case WellOfSiriusUsed: WellThrows++; break;
            case ChestOpened: ChestsOpened++; break;
            case EquipmentDropped dropped: AddFound(dropped.Piece.Tier); break;
            case EquipmentTaken: ItemsTaken++; break;
            case PropBroken: PropsBroken++; break;
            case PickupTaken { Kind: ConsumableKind.BloodVial }: VialsTaken++; break;
        }
    }
}

/// <summary>Plays one seed of mode "run" from the start to the stairs, or until it is lost, stuck or out of ticks.</summary>
internal static class LevelRun
{
    // So many ticks in a row without anything the bot could go and do end the run as stuck.
    private const int IdleTicks = 60 * 10;

    public static LevelOutcome Play(LevelZero zero, int seed, RunSettings settings, Report report)
    {
        var balance = settings.World;
        var world = zero.NewRun(seed, balance);
        var weapon = settings.Weapon ?? WeaponKind.SilverBlade;
        FightMode.GiveStartWeapon(world, weapon);
        var play = new Play(world, report, $"seed {seed} run");
        var fight = new FightBot(play, weapon, balance, bothHands: settings.Weapon is null, ranged: WeaponKind.Pistol);
        var bot = new RunBot(play, fight, balance, settings.Order, settings.ChoreTicks);
        bot.OnGiveUp = (chore, reason) => Hang(report, seed, $"{chore.Kind} {chore.Id} in {Place(world, chore.Spot)}: {reason}");
        var tally = new RunTally();
        var rooms = new Dictionary<int, int>();
        var seen = Snapshot(world, bot);
        long changed = 0;
        var idle = 0;
        var end = FightEnd.TickLimit;
        while (true)
        {
            if (world.IsWon)
            {
                end = FightEnd.Won;
                break;
            }

            if (world.Player.IsDead)
            {
                end = FightEnd.Died;
                break;
            }

            if (world.Ticks >= settings.TickLimit)
            {
                Hang(report, seed, $"run: tick limit of {settings.TickLimit / 3600} min in {Place(world, world.Player.Position)}");
                break;
            }

            play.Tick(bot.Next());
            tally.Add(world.Events);
            var now = Snapshot(world, bot);
            if (now != seen)
            {
                (seen, changed) = (now, world.Ticks);
            }

            // Some seconds without a chore are no end yet: the stairs and Gorm's loot take their time to come.
            idle = bot.IsOutOfChores ? idle + 1 : 0;
            if (world.Ticks - changed >= settings.StuckTicks || idle >= IdleTicks)
            {
                var why = idle >= IdleTicks ? "nothing left it can go to" : $"no change for {settings.StuckTicks / 60} s";
                Hang(report, seed, $"run ended stuck in {Place(world, world.Player.Position)}: {why}, at {bot.Current?.Kind.ToString() ?? "no chore"}");
                end = FightEnd.Stuck;
                break;
            }

            if (TooLong(rooms, fight.Room.Index, settings.RoomTicks))
            {
                Hang(report, seed, $"room {fight.Room.Index} ({fight.Room.Kind}): more than {settings.RoomTicks / 60} s in it");
                if (fight.Room.IsArena && !fight.Room.IsCleared)
                {
                    end = FightEnd.Stuck;
                    break;
                }

                bot.GiveUpRoom(fight.Room.Index, "room took too long");
            }
        }

        return new LevelOutcome(seed, end, Place(world, world.Player.Position), Numbers(world, tally, balance))
        {
            Unreached = Leftovers(world, bot),
        };
    }

    private static void Hang(Report report, int seed, string what)
    {
        report.Count("hangs");
        report.Note($"HANG seed {seed}: {what}");
    }

    // True in the very tick a room's time runs out.
    private static bool TooLong(Dictionary<int, int> rooms, int room, int limit)
    {
        var ticks = rooms[room] = rooms.GetValueOrDefault(room) + 1;
        return ticks == limit;
    }

    // What a run that gets on changes: where the player is and everything achieved in the level. A chore given up is a
    // change too: the next one gets its own time.
    private static ((int X, int Z) Cell, Achieved Done, int GivenUp) Snapshot(GameWorld world, RunBot bot) =>
        (BotRun.Play.Cell(world.Player.Position), Achieved.In(world), bot.GivenUp.Count);

    /// <summary>The numbers of a run as the world and the tally of its events have them.</summary>
    public static RunNumbers Numbers(GameWorld world, RunTally tally, Balance balance)
    {
        var player = world.Player;
        var spent = tally.WellThrows * (world.Well?.Price ?? 0);
        return new RunNumbers
        {
            Ticks = world.Ticks,
            RoomsEntered = world.Rooms.Count(room => room.IsEntered),
            Rooms = world.Rooms.Count,
            KeysFound = tally.KeysFound,
            KeysUsed = tally.DoorsUnlocked + tally.ChestsUnlocked,
            KeysLeft = player.Keys,
            LocksOpened = tally.DoorsUnlocked + tally.ChestsUnlocked,
            Locks = world.Doors.Count(door => door.Kind == DoorKind.Locked) + world.Chests.Count(chest => chest.Plan.IsLocked),
            SilverFound = tally.SilverFound,
            SilverSpent = spent,
            SilverLeft = player.Silver,
            SilverLying = world.SilverPiles.Sum(each => each.Amount),
            WellThrows = tally.WellThrows,
            ChestsOpened = tally.ChestsOpened,
            Chests = world.Chests.Count,
            Found = new TierCounts(tier => tally.Of(tier)),
            ItemsTaken = tally.ItemsTaken,
            PropsBroken = tally.PropsBroken,
            VialsTaken = tally.VialsTaken,
            Experience = Enumerable.Range(0, player.Level).Sum(level => balance.Experience.CostFrom(level)) + player.Experience,
            Level = player.Level,
            DamageTaken = world.Statistics.DamageTaken,
            HealthLeft = balance.Player.MaxHealth < 1_000_000 ? player.Health : 0,
        };
    }

    private static string Place(GameWorld world, System.Numerics.Vector3 spot)
    {
        var (x, z) = BotRun.Play.Cell(spot);
        var room = RunBot.RoomOf(world, spot);
        var where = room < 0 ? "no room" : $"room {room} ({world.Rooms[room].Kind})";
        return string.Create(CultureInfo.InvariantCulture, $"{where} cell {x},{z}");
    }

    // Everything still lying there or shut: silver, keys, vials, ammunition, items and chests - each with why.
    public static List<string> Leftovers(GameWorld world, RunBot bot)
    {
        string Why(ChoreKind kind, int id, System.Numerics.Vector3 spot, string otherwise)
        {
            var room = RunBot.RoomOf(world, spot);
            return bot.GivenUp.TryGetValue((kind, id), out var reason) ? reason
                : room >= 0 && !bot.Plan.Contains(room) ? "room not on the way"
                : otherwise;
        }

        var lines = new List<string>();
        lines.AddRange(world.Loot.Select(loot => loot.Kind == LootKind.Key
            ? $"key | {Place(world, loot.Position)} | {Why(ChoreKind.Key, loot.Id, loot.Position, "not reached")}"
            : $"silver {loot.Amount} | {Place(world, loot.Position)} | {Why(ChoreKind.Silver, loot.Id, loot.Position, "not reached")}"));
        lines.AddRange(world.Pickups
            .Where(pickup => pickup.Kind != ConsumableKind.BloodVial || bot.GivenUp.ContainsKey((ChoreKind.Vial, pickup.Id)))
            .Select(pickup => pickup.Kind == ConsumableKind.BloodVial
                ? $"blood vial | {Place(world, pickup.Position)} | {Why(ChoreKind.Vial, pickup.Id, pickup.Position, "not reached")}"
                : $"ammunition | {Place(world, pickup.Position)} | {Why(ChoreKind.Ammo, pickup.Id, pickup.Position, "not reached")}"));
        lines.AddRange(world.EquipmentDrops.OfType<ItemDrop>().Select(drop =>
            $"item {drop.Piece.Name} | {Place(world, drop.Position)} | {Why(ChoreKind.Item, drop.Id, drop.Position, "not reached")}"));
        lines.AddRange(world.Chests.Where(chest => !chest.IsOpen).Select(chest =>
            $"chest{(chest.IsLocked ? " (locked)" : "")} | {Place(world, chest.Position)} | {Why(ChoreKind.Chest, chest.Id, chest.Position, chest.IsLocked && world.Player.Keys == 0 ? "no key" : "not reached")}"));
        return lines;
    }
}
