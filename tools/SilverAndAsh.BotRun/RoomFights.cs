using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>The three ways a room is fought (issue #1404).</summary>
internal enum FightWay
{
    /// <summary>The melee weapon alone.</summary>
    Melee,

    /// <summary>The ranged weapon alone.</summary>
    Ranged,

    /// <summary>Both, changing hands for the combo.</summary>
    Both,
}

/// <summary>One fight in one room: what it came to.</summary>
internal sealed record RoomResult(
    string Room, FightWay Way, float Reaction, int Seed, FightEnd End, long Ticks, int DamageTaken, int HighestTier,
    KillExperience Kills, AttackTally Attacks)
{
    /// <summary>How far apart the attacks landed (issue #1403); null if it was not measured.</summary>
    public AttackSpacing? Spacing { get; init; }

    /// <summary>The fight against Gorm (issue #1803); null in a room without him.</summary>
    public BossFightTimes? Boss { get; init; }
}

/// <summary>
/// <c>fight --room</c> (issue #1404): room templates fought one by one, each with the melee weapon alone, the ranged
/// weapon alone and both with the combo, over the same seeds - so the three ways meet the same enemies in the same places.
/// A room is built as the game's own <c>--room</c> builds it (<see cref="RoomPreview"/>): the player comes in through the
/// first door, the enemies come from the budget of level 0. Such a room has no crypt warden.
/// </summary>
internal sealed class RoomFights
{
    /// <summary>A fight ends as unfinished after this many ticks (5 minutes).</summary>
    public const int TickLimit = 60 * 60 * 5;

    // The table of gaps compares with the shipped value, also for a balance without the rule (issue #1403).
    private static readonly float DefaultGap = Balance.Default.AttackTurns.Gap;

    /// <summary>The value of --room; null: no room comparison.</summary>
    public string? Choice { get; set; }

    public bool Active => Choice is not null;

    /// <summary>True once an option was given that means nothing without --room.</summary>
    public bool HasRoomOptions { get; set; }

    public WeaponKind Melee { get; set; } = WeaponKind.SilverBlade;

    public WeaponKind Ranged { get; set; } = WeaponKind.Pistol;

    /// <summary>
    /// --depth: the budget and the mix of enemies of a combat room, from 0 (the nearest combat room of level 0, as the
    /// game's --room) to 1 (the farthest).
    /// </summary>
    public float Depth { get; set; }

    /// <summary>--parallel: how many fights run side by side at most.</summary>
    public int Parallel { get; set; } = 1;

    public IReadOnlyList<RoomTemplate> Templates { get; private set; } = [];

    public List<int> Seeds { get; } = [];

    /// <summary>
    /// Reads the templates <see cref="Choice"/> names from <paramref name="folder"/> (assets/rooms): "all" (every combat
    /// and boss room) or names like "combat/pillars", with commas. Returns null, or the message why it cannot.
    /// </summary>
    public string? Load(string folder)
    {
        if (Choice is null)
        {
            return null;
        }

        var names = Choice.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? [.. new[] { "combat", "boss" }.SelectMany(kind => Directory.GetFiles(Path.Combine(folder, kind), "*.txt")
                .Order(StringComparer.Ordinal).Select(file => $"{kind}/{Path.GetFileName(file)}"))]
            : Choice.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var found = new List<RoomTemplate>();
        foreach (var name in names)
        {
            var file = name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? name : name + ".txt";
            try
            {
                found.Add(RoomPreview.Load(file, folder));
            }
            catch (Exception e) when (e is FileNotFoundException or LevelFormatException)
            {
                return $"--room: {e.Message}";
            }

            if (found[^1].Kind is not (RoomKind.Combat or RoomKind.Boss))
            {
                return $"--room: '{name}' is no fight room - only combat and boss rooms have enemies to beat.";
            }
        }

        Templates = found;
        return found.Count > 0 ? null : "--room names no room.";
    }

    /// <summary>The balancing a room is fought with: <paramref name="balance"/>, deeper by <see cref="Depth"/>.</summary>
    public Balance Deepened(Balance balance)
    {
        var values = balance.Difficulty;
        float Towards(float near, float far) => near + ((far - near) * Depth);
        return balance with
        {
            Difficulty = values with
            {
                BudgetNear = (int)MathF.Round(Towards(values.BudgetNear, values.BudgetFar), MidpointRounding.AwayFromZero),
                GhoulWeightNear = Towards(values.GhoulWeightNear, values.GhoulWeightFar),
                BatWeightNear = Towards(values.BatWeightNear, values.BatWeightFar),

                // A room on its own is the nearest one there is: without this it would never have a crossbow skeleton.
                CrossbowSkeletonFromShare = Depth >= values.CrossbowSkeletonFromShare ? 0f : values.CrossbowSkeletonFromShare,
            },
        };
    }

    /// <summary>One fight: the room of <paramref name="template"/> with the enemies of <paramref name="seed"/>.</summary>
    public RoomResult Fight(RoomTemplate template, FightWay way, float reaction, int seed, Balance balance, Report report)
    {
        var values = Deepened(balance);
        var world = new RoomPreview(template).NewWorld(seed, values);
        var (weapon, both) = way switch
        {
            FightWay.Melee => (Melee, false),
            FightWay.Ranged => (Ranged, false),
            _ => (Melee, true),
        };
        FightMode.GiveStartWeapon(world, weapon);
        if (both)
        {
            FightMode.GiveStartWeapon(world, Ranged);
        }

        var play = new Play(world, report, $"seed {seed} fight {template.Name} {way}");
        var bot = new FightBot(play, weapon, values, both, reaction, Ranged);
        var room = world.Rooms[0];
        var kills = new KillLog(values);
        var attacks = new AttackTally();
        var spacing = new AttackSpacing(values);
        var boss = new BossWatch();
        var progress = new FightMode.Progress(world);
        long enteredAt = 0;
        var tier = 0;
        var end = FightEnd.TickLimit;
        while (true)
        {
            if (world.Player.IsDead)
            {
                end = FightEnd.Died;
                break;
            }

            if (room.IsCleared)
            {
                end = FightEnd.Won;
                break;
            }

            if (world.Ticks >= TickLimit)
            {
                break;
            }

            play.Tick(bot.Next());
            if (world.Events.OfType<RoomSealed>().Any())
            {
                enteredAt = world.Ticks;
            }

            tier = Math.Max(tier, world.Player.Combo.Tier);
            kills.Add(world.Events, world.Player.Combo.Tier);
            attacks.Add(world);
            spacing.Add(world);
            boss.Add(world);
            if (progress.TicksUnchanged(world) >= FightMode.StuckTicks)
            {
                end = FightEnd.Stuck;
                break;
            }
        }

        return new RoomResult(
            Path.ChangeExtension(template.Name, null), way, reaction, seed, end, world.Ticks - enteredAt, world.Statistics.DamageTaken, tier,
            kills.Result, attacks) { Spacing = spacing, Boss = boss.Result(world.Ticks) };
    }

    /// <summary>
    /// Every room, way, reaction time and seed, at most <see cref="Parallel"/> side by side. The results come in that
    /// order, however the fights ran.
    /// </summary>
    public IReadOnlyList<RoomResult> FightAll(Balance balance, IReadOnlyList<float> reactions, Report report)
    {
        var jobs = (from template in Templates
                    from way in Enum.GetValues<FightWay>()
                    from reaction in reactions
                    from seed in Seeds
                    select (template, way, reaction, seed)).ToList();
        var results = new RoomResult?[jobs.Count];
        var own = jobs.Select(_ => new Report()).ToList();
        System.Threading.Tasks.Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallel }, i =>
        {
            var (template, way, reaction, seed) = jobs[i];
            own[i].Section("fight");
            own[i].Try($"seed {seed} fight {template.Name} {way}", () =>
                results[i] = Fight(template, way, reaction, seed, balance, own[i]));
        });
        own.ForEach(report.Absorb);
        return [.. results.OfType<RoomResult>()];
    }

    /// <summary>Plays them all and prints the tables.</summary>
    public void PlayAndPrint(Balance balance, IReadOnlyList<float> reactions, Report report)
    {
        var results = FightAll(balance, reactions, report);
        Console.WriteLine();
        Console.WriteLine(FightMode.NoteFor(reactions.Min()));
        foreach (var later in reactions.Where(each => each > reactions.Min()))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"NOTE in the rows with reaction {later:0.00} s it gets out of the way of a threat only that long after it shows."));
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"ROOMS melee {Melee}, ranged {Ranged}, seeds {Seeds.Count}, depth {Depth:0.##} (budget {Deepened(balance).Difficulty.BudgetNear}), player health {balance.Player.MaxHealth}"));
        foreach (var line in Table(results).Concat(AttackTable(results)).Concat(SpacingTable(results, SimulationClock.SecondsToTicks(DefaultGap))).Concat(BossTable(results)))
        {
            Console.WriteLine(line);
        }
    }

    /// <summary>
    /// One row per room, way and reaction time, then one per way and reaction time over all rooms (with more than one).
    /// Markdown, so it can be pasted into an issue.
    /// </summary>
    public static IEnumerable<string> Table(IReadOnlyList<RoomResult> results)
    {
        yield return "";
        yield return "| room | way | reaction s | survived | cleared | time s | damage taken | longest combo | fights with tier 1/2/3 | kills at tier 0/1/2/3 |";
        yield return "|---|---|---|---|---|---|---|---|---|---|";
        foreach (var (room, way, reaction, group) in Groups(results))
        {
            yield return Row(room, way, reaction, group);
        }
    }

    /// <summary>"announced / hit" by kind of attack, for the same rows as <see cref="Table"/>.</summary>
    public static IEnumerable<string> AttackTable(IReadOnlyList<RoomResult> results)
    {
        yield return "";
        yield return "| room | way | reaction s | attacks announced/hit |";
        yield return "|---|---|---|---|";
        foreach (var (room, way, reaction, group) in Groups(results))
        {
            var sum = new AttackTally();
            foreach (var each in group)
            {
                sum.Add(each.Attacks);
            }

            yield return string.Create(CultureInfo.InvariantCulture, $"| {room} | {Name(way)} | {reaction:0.00} | {sum.Text()} |");
        }
    }

    /// <summary>
    /// How far apart the attacks landed and how long the enemies waited (issue #1403), for the same rows as
    /// <see cref="Table"/>. <paramref name="limit"/>: gaps of fewer ticks are counted as too close.
    /// </summary>
    public static IEnumerable<string> SpacingTable(IReadOnlyList<RoomResult> results, int limit)
    {
        yield return "";
        yield return string.Create(CultureInfo.InvariantCulture,
            $"Gaps in s: least / mean / share under {(float)limit / SimulationClock.TicksPerSecond:0.00} s. Waits in s: mean / longest.");
        yield return "| room | way | reaction s | between attacks landing | between hits taken | ghoul in reach until its blow | bat past due until its spit | skeleton past its pause until it spans |";
        yield return "|---|---|---|---|---|---|---|---|";
        foreach (var (room, way, reaction, group) in Groups(results))
        {
            var all = group.Select(each => each.Spacing).OfType<AttackSpacing>().ToList();
            yield return string.Create(CultureInfo.InvariantCulture,
                $"| {room} | {Name(way)} | {reaction:0.00} | {AttackSpacing.Text(all.SelectMany(each => each.BetweenLandings), limit)} | {AttackSpacing.Text(all.SelectMany(each => each.BetweenHurts), limit)} | {AttackSpacing.Text(all.SelectMany(each => each.GhoulWaits))} | {AttackSpacing.Text(all.SelectMany(each => each.BatWaits))} | {AttackSpacing.Text(all.SelectMany(each => each.SkeletonWaits))} |");
        }
    }

    /// <summary>
    /// The fights against Gorm (issue #1803), for the same rows as <see cref="Table"/>; nothing without one.
    /// </summary>
    public static IEnumerable<string> BossTable(IReadOnlyList<RoomResult> results)
    {
        var against = results.Where(each => each.Boss is not null).ToList();
        if (against.Count == 0)
        {
            yield break;
        }

        yield return "";
        yield return "| room | way | reaction s " + BossFightTimes.Header;
        yield return "|---|---|---" + BossFightTimes.Rule;
        foreach (var (room, way, reaction, group) in Groups(against))
        {
            yield return string.Create(CultureInfo.InvariantCulture,
                $"| {room} | {Name(way)} | {reaction:0.00} {BossFightTimes.Cells(group.Select(each => each.Boss!).ToList())}");
        }
    }

    // The rows of a table, in the order of the results: each room first, then all of them together.
    private static IEnumerable<(string Room, FightWay Way, float Reaction, IReadOnlyList<RoomResult> Fights)> Groups(
        IReadOnlyList<RoomResult> results)
    {
        var rows = results.GroupBy(each => (each.Room, each.Way, each.Reaction))
            .Select(group => (group.Key.Room, group.Key.Way, group.Key.Reaction, (IReadOnlyList<RoomResult>)group.ToList()));
        if (results.Select(each => each.Room).Distinct().Count() < 2)
        {
            return rows;
        }

        return rows.Concat(results.GroupBy(each => (each.Way, each.Reaction))
            .Select(group => ("all rooms", group.Key.Way, group.Key.Reaction, (IReadOnlyList<RoomResult>)group.ToList())));
    }

    private static string Row(string room, FightWay way, float reaction, IReadOnlyList<RoomResult> fights)
    {
        var cleared = fights.Where(each => each.End == FightEnd.Won).ToList();
        var survived = fights.Count(each => each.End != FightEnd.Died);
        var time = cleared.Count == 0 ? "-" : (cleared.Average(each => each.Ticks) / SimulationClock.TicksPerSecond).ToString("0.0", CultureInfo.InvariantCulture);
        var tiers = string.Join('/', Enumerable.Range(1, 3).Select(tier => fights.Count(each => each.HighestTier >= tier)));
        var kills = string.Join('/',
            fights.Sum(each => each.Kills.KillsAtTier.None), fights.Sum(each => each.Kills.KillsAtTier.First),
            fights.Sum(each => each.Kills.KillsAtTier.Second), fights.Sum(each => each.Kills.KillsAtTier.Third));
        return string.Create(CultureInfo.InvariantCulture,
            $"| {room} | {Name(way)} | {reaction:0.00} | {survived}/{fights.Count} ({100.0 * survived / fights.Count:0}%) | {cleared.Count}/{fights.Count} | {time} | {fights.Average(each => each.DamageTaken):0.0} | {fights.Max(each => each.Kills.LongestCombo)} | {tiers} | {kills} |");
    }

    private static string Name(FightWay way) => way.ToString().ToLowerInvariant();
}
