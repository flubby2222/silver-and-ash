using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "gorm" (issue #1877): can a player stand in front of Gorm and just keep the combo going? The same seeds are
/// fought in several ways (<see cref="GormWay"/>), weapon pairs and reaction times, each once by a mortal player (who
/// wins?) and once by one who cannot die (what does the whole fight look like?). A measurement, not a check - not part
/// of "all".
/// </summary>
internal sealed class GormMode
{
    /// <summary>The boss room it fights in.</summary>
    public const string Room = "boss/great-hall.txt";

    public IReadOnlyList<GormWay> Ways { get; set; } = Enum.GetValues<GormWay>();

    public IReadOnlyList<GormSet> Sets { get; set; } =
    [
        new(WeaponKind.SilverBlade, WeaponKind.Pistol), new(WeaponKind.HuntersAxe, WeaponKind.Pistol),
        new(WeaponKind.Whip, WeaponKind.Pistol), new(WeaponKind.SilverBlade, WeaponKind.StakeCrossbow),
    ];

    public IReadOnlyList<float> Reactions { get; set; } = [0f, 0.25f, 0.4f];

    public int Parallel { get; set; } = 1;

    /// <summary>Print what happens tick by tick in the first fight (first way, pair, reaction and seed; cannot die).</summary>
    public bool Trace { get; set; }

    public Balance Balance { get; set; } = Balance.Default;

    public RoomTemplate? Template { get; private set; }

    public List<int> Seeds { get; } = [];

    public void Load(string folder) => Template = RoomPreview.Load(Room, folder);

    public void Run(LevelZero zero, int seed, Report report) => Seeds.Add(seed);

    /// <summary>
    /// All fights, at most <see cref="Parallel"/> side by side, in the order way, pair, reaction, seed. A player who does
    /// not evade has no reaction time: it is fought once, with the first one.
    /// </summary>
    public IReadOnlyList<GormResult> FightAll(Report report)
    {
        var jobs = (from way in Ways
                    from set in Sets
                    from reaction in way == GormWay.Stand ? Reactions.Take(1) : Reactions
                    from seed in Seeds
                    from mortal in new[] { true, false }
                    select (way, set, reaction, seed, mortal)).ToList();
        var results = new GormResult[jobs.Count];
        var reports = new Report[jobs.Count];
        System.Threading.Tasks.Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallel }, i =>
        {
            var (way, set, reaction, seed, mortal) = jobs[i];
            reports[i] = new Report(holdLines: true);
            reports[i].Section("gorm");
            results[i] = GormFight.Play(Template!, way, set, reaction, seed, mortal, Balance, reports[i]);
        });
        foreach (var each in reports)
        {
            report.Absorb(each);
        }

        return results;
    }

    public void PlayAndPrint(Report report)
    {
        if (Trace)
        {
            GormFight.Play(Template!, Ways[0], Sets[0], Reactions[0], Seeds[0], mortal: false, Balance, report, Console.WriteLine);
        }

        foreach (var line in Table(FightAll(report)))
        {
            Console.WriteLine(line);
        }
    }

    /// <summary>
    /// Two tables with one row per way, pair and reaction time: the fight, and the stuck club. Then the damage by source
    /// and one line per fight that ended in neither a win nor a death.
    /// </summary>
    public static IEnumerable<string> Table(IReadOnlyList<GormResult> results)
    {
        var groups = results.GroupBy(each => (each.Way, each.Set, each.Reaction)).ToList();
        yield return "| way | weapons | reaction s | mortal: won | mortal: dies after s | fight s | phase 1 s | phase 2 s | damage taken (phase 1 + 2) | highest tier (mean) | mean tier (phase 1 / 2) | time at tier 3 (phase 1 / 2) |";
        yield return "|---|---|---|---|---|---|---|---|---|---|---|---|";
        foreach (var group in groups)
        {
            var mortal = group.Where(each => each.Mortal).ToList();
            var whole = group.Where(each => !each.Mortal).ToList();
            var dead = mortal.Where(each => each.End == FightEnd.Died).ToList();
            yield return Row(
                group.Key,
                $"{mortal.Count(each => each.End == FightEnd.Won)}/{mortal.Count}",
                dead.Count == 0 ? "-" : Number(dead.Average(each => Seconds(each.Whole.Ticks))),
                Number(whole.Average(each => Seconds(each.Whole.Ticks))),
                Number(whole.Average(each => Seconds(each.Phase1.Ticks))),
                Number(whole.Average(each => Seconds(each.Phase2.Ticks))),
                $"{Number(whole.Average(each => each.Whole.Taken), "0")} ({Number(whole.Average(each => each.Phase1.Taken), "0")} + {Number(whole.Average(each => each.Phase2.Taken), "0")})",
                $"{whole.Max(each => each.MaxTier)} ({Number(whole.Average(each => each.MaxTier))})",
                $"{Share(whole, each => each.Phase1.TierSum, each => each.Phase1.Ticks, "0.00", 1)} / {Share(whole, each => each.Phase2.TierSum, each => each.Phase2.Ticks, "0.00", 1)}",
                $"{Share(whole, each => each.Phase1.TopTierTicks, each => each.Phase1.Ticks)}% / {Share(whole, each => each.Phase2.TopTierTicks, each => each.Phase2.Ticks)}%");
        }

        yield return "";
        yield return "| way | weapons | reaction s | club stuck per fight (phase 1 + 2) | damage into the stuck club per stuck | share of the damage dealt while stuck (phase 1 / 2) | damage per second (phase 1 / 2) | cannot die: Gorm fell |";
        yield return "|---|---|---|---|---|---|---|---|";
        foreach (var group in groups)
        {
            var whole = group.Where(each => !each.Mortal).ToList();
            var stucks = whole.Sum(each => each.Whole.Stucks);
            yield return Row(
                group.Key,
                $"{Number(whole.Average(each => each.Whole.Stucks))} ({Number(whole.Average(each => each.Phase1.Stucks))} + {Number(whole.Average(each => each.Phase2.Stucks))})",
                stucks == 0 ? "-" : Number(whole.Sum(each => each.Whole.StuckDealt) / (double)stucks, "0"),
                $"{Share(whole, each => each.Phase1.StuckDealt, each => each.Phase1.Dealt)}% / {Share(whole, each => each.Phase2.StuckDealt, each => each.Phase2.Dealt)}%",
                $"{Share(whole, each => each.Phase1.Dealt, each => each.Phase1.Ticks, "0", SimulationClock.TicksPerSecond)} / {Share(whole, each => each.Phase2.Dealt, each => each.Phase2.Ticks, "0", SimulationClock.TicksPerSecond)}",
                $"{whole.Count(each => each.End == FightEnd.Won)}/{whole.Count}");
        }

        yield return "";
        yield return "| way | weapons | reaction s | damage taken by source, per fight |";
        yield return "|---|---|---|---|";
        foreach (var group in groups)
        {
            var whole = group.Where(each => !each.Mortal).ToList();
            var sources = whole
                .SelectMany(each => each.Taken.Split(';', StringSplitOptions.RemoveEmptyEntries))
                .Select(each => each.Split('='))
                .GroupBy(each => each[0], each => int.Parse(each[1], CultureInfo.InvariantCulture))
                .OrderByDescending(each => each.Sum())
                .Select(each => $"{each.Key} {Number(each.Sum() / (double)whole.Count, "0")}");
            yield return Row(group.Key, string.Join(", ", sources));
        }

        foreach (var each in results.Where(each => each.End is FightEnd.Stuck or FightEnd.TickLimit))
        {
            yield return $"UNFINISHED: {each.Way} {each.Set.Name} reaction {Number(each.Reaction, "0.##")} seed {each.Seed} mortal {each.Mortal}: {each.End} after {Number(Seconds(each.Whole.Ticks))} s";
        }
    }

    private static string Row((GormWay Way, GormSet Set, float Reaction) key, params string[] cells) =>
        $"| {key.Way} | {key.Set.Name} | {(key.Way == GormWay.Stand ? "-" : Number(key.Reaction, "0.##"))} | {string.Join(" | ", cells)} |";

    private static double Seconds(long ticks) => ticks / (double)SimulationClock.TicksPerSecond;

    private static string Number(double value, string format = "0.0") => value.ToString(format, CultureInfo.InvariantCulture);

    // The sum of one value over the sum of another, over all fights of a row; "-" without any of the other.
    private static string Share(
        IReadOnlyList<GormResult> fights, Func<GormResult, long> part, Func<GormResult, long> whole, string format = "0", double scale = 100)
    {
        var total = fights.Sum(whole);
        return total == 0 ? "-" : Number(scale * fights.Sum(part) / total, format);
    }
}
