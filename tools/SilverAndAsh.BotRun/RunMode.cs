using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Mode "run" (issue #1859): the bot plays whole levels, from the start over the chosen rooms to Gorm and the stairs, and
/// says what a run gives: keys and locks, silver and what the well took, chests, equipment by tier, experience, time and
/// the state at the end - per seed and as the mean. The seeds are only collected while the run goes;
/// <see cref="PlayAndPrint"/> plays them, <see cref="Parallel"/> side by side.
/// </summary>
internal sealed class RunMode
{
    public const string ReadingNote = "NOTE run bot: fights as the fight bot does (never dashes in the air, cannot use the club); turns its view to its target at once, not through the input; knows the whole map and what lies in it; walks (no teleporters); takes items but no weapons; breaks every breakable prop a blow reaches; strikes secret walls in --order all; spends a key where it comes to the first lock; picks the first boon; throws its silver into Sirius' Relief when it is in that room, and before Gorm once nothing else is left. Unless --mortal the player cannot die (damage taken says what a real one would need) and, with health above boons.healthCap, is never offered the boon Health.";

    private readonly List<int> _seeds = [];
    private LevelZero? _zero;

    /// <summary>The balancing as assets/balance.json gives it (<see cref="RunSettings"/> makes the player immortal).</summary>
    public Balance Balance { get; set; } = Balance.Default;

    public RunOrder Order { get; set; } = RunOrder.All;

    public WeaponKind? Weapon { get; set; }

    public bool Mortal { get; set; }

    public int Parallel { get; set; } = 1;

    /// <summary>So many ticks end a run that has not climbed the stairs.</summary>
    public int TickLimit { get; set; } = 60 * 60 * 30;

    public RunSettings Settings => new(Balance) { Order = Order, Weapon = Weapon, Mortal = Mortal, TickLimit = TickLimit };

    public void Run(LevelZero zero, int seed, Report report)
    {
        _zero = zero;
        _seeds.Add(seed);
    }

    /// <summary>After the last seed: plays every run and prints what is left lying and the table, in the order of the seeds.</summary>
    public void PlayAndPrint(Report report) => PlayAndPrint(report, Console.Out);

    /// <summary>As <see cref="PlayAndPrint(Report)"/>, with the lines and the table written to <paramref name="output"/>.</summary>
    public void PlayAndPrint(Report report, TextWriter output)
    {
        if (_zero is not { } zero)
        {
            return;
        }

        var settings = Settings;
        var own = _seeds.Select(_ => new Report(holdLines: true)).ToList();
        var runs = new LevelOutcome?[_seeds.Count];
        System.Threading.Tasks.Parallel.For(0, _seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallel }, i =>
        {
            own[i].Section("run");
            own[i].Try($"seed {_seeds[i]} run", () => runs[i] = LevelRun.Play(zero, _seeds[i], settings, own[i]));
        });
        output.WriteLine(ReadingNote);
        for (var i = 0; i < runs.Length; i++)
        {
            report.Absorb(own[i]);
            if (runs[i] is { } run)
            {
                foreach (var line in run.Unreached)
                {
                    output.WriteLine($"UNREACHED seed {run.Seed}: {line}");
                    report.Count("stacks or chests left");
                }

                report.Count($"runs {Outcome(run.End)}");
            }
        }

        output.WriteLine();
        output.WriteLine($"Order {Order}, weapons {(Weapon is { } weapon ? weapon.ToString() : "SilverBlade and Pistol")}, player {(Mortal ? "mortal" : "cannot die")}.");
        foreach (var line in Table([.. runs.OfType<LevelOutcome>()], runs.Length))
        {
            output.WriteLine(line);
        }
    }

    /// <summary>
    /// The table of <paramref name="runs"/> in the order given and, under it, what its mean counts: only the runs that
    /// were won, out of the <paramref name="played"/> ones, and why the others are not in it.
    /// </summary>
    public IReadOnlyList<string> Table(IReadOnlyList<LevelOutcome> runs, int played)
    {
        var lines = new List<string> { Header, Rule };
        lines.AddRange(runs.Select(run => Row(run.Seed.ToString(CultureInfo.InvariantCulture), Outcome(run.End), run.Numbers, mean: false)));
        var won = runs.Where(run => run.End == FightEnd.Won).Select(run => run.Numbers).ToList();
        if (won.Count > 0)
        {
            lines.Add(Row("mean", $"{won.Count} of {played} won", RunNumbers.Mean(won), mean: true));
        }

        lines.Add("");
        lines.Add(MeanNote(runs, won.Count, played));
        return lines;
    }

    // What the mean counts, and which runs it leaves out and why.
    private static string MeanNote(IReadOnlyList<LevelOutcome> runs, int won, int played)
    {
        if (won == played)
        {
            return $"The mean counts all {played} run(s): every one was won.";
        }

        var why = runs.Where(run => run.End != FightEnd.Won).GroupBy(run => run.End).OrderBy(group => group.Key)
            .Select(group => $"{group.Count()} {Outcome(group.Key)}").ToList();
        if (played > runs.Count)
        {
            why.Add($"{played - runs.Count} failed with an exception");
        }

        var left = $"Left out: {string.Join(", ", why)}.";
        return won == 0
            ? $"No mean: none of the {played} run(s) was won. {left}"
            : $"The mean counts only the {won} won run(s) of {played}. {left}";
    }

    public static string Header { get; } = "| seed | end | time | rooms | keys found/used/left | locks opened/all | silver found/spent/left/lying | well throws | chests opened/all | found "
        + string.Join("/", TierCounts.Tiers.Select(tier => tier.ToString()[0]))
        + " | items taken | props broken | vials | experience | level | damage taken | health left |";

    private static string Rule => "|" + string.Concat(Enumerable.Repeat("---|", Header.Count(each => each == '|') - 1));

    private static string Outcome(FightEnd end) => end switch
    {
        FightEnd.Won => "won",
        FightEnd.Died => "died",
        FightEnd.Stuck => "stuck",
        _ => "tick limit",
    };

    /// <summary>One row of the table; a mean shows one decimal.</summary>
    public string Row(string seed, string end, RunNumbers run, bool mean)
    {
        string N(double value) => value.ToString(mean ? "0.0" : "0", CultureInfo.InvariantCulture);
        var health = Mortal ? N(run.HealthLeft) : "-";
        return $"| {seed} | {end} | {FightResult.Clock((long)run.Ticks)} | {N(run.RoomsEntered)}/{N(run.Rooms)} | {N(run.KeysFound)}/{N(run.KeysUsed)}/{N(run.KeysLeft)} | {N(run.LocksOpened)}/{N(run.Locks)} | {N(run.SilverFound)}/{N(run.SilverSpent)}/{N(run.SilverLeft)}/{N(run.SilverLying)} | {N(run.WellThrows)} | {N(run.ChestsOpened)}/{N(run.Chests)} | {string.Join("/", TierCounts.Tiers.Select(tier => N(run.Found.Of(tier))))} | {N(run.ItemsTaken)} | {N(run.PropsBroken)} | {N(run.VialsTaken)} | {N(run.Experience)} | {N(run.Level)} | {N(run.DamageTaken)} | {health} |";
    }
}
