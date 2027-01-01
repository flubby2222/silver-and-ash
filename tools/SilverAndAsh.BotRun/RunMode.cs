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
    public const string ReadingNote = "NOTE run bot: fights as the fight bot does (never dashes in the air, cannot use the club); knows the whole map and what lies in it; walks (no teleporters); takes items but no weapons; breaks every breakable prop a blow reaches; strikes secret walls in --order all; spends a key where it comes to the first lock; picks the first boon; throws its silver into Sirius' Relief when it is in that room, and before Gorm once nothing else is left. Unless --mortal the player cannot die (damage taken says what a real one would need).";

    private readonly List<int> _seeds = [];
    private LevelZero? _zero;

    /// <summary>The balancing as assets/balance.json gives it (<see cref="RunSettings"/> makes the player immortal).</summary>
    public Balance Balance { get; set; } = Balance.Default;

    public RunOrder Order { get; set; } = RunOrder.All;

    public WeaponKind? Weapon { get; set; }

    public bool Mortal { get; set; }

    public int Parallel { get; set; } = 1;

    public RunSettings Settings => new(Balance) { Order = Order, Weapon = Weapon, Mortal = Mortal };

    public void Run(LevelZero zero, int seed, Report report)
    {
        _zero = zero;
        _seeds.Add(seed);
    }

    /// <summary>After the last seed: plays every run and prints what is left lying and the table, in the order of the seeds.</summary>
    public void PlayAndPrint(Report report)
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
        Console.WriteLine(ReadingNote);
        for (var i = 0; i < runs.Length; i++)
        {
            report.Absorb(own[i]);
            if (runs[i] is { } run)
            {
                foreach (var line in run.Unreached)
                {
                    Console.WriteLine($"UNREACHED seed {run.Seed}: {line}");
                    report.Count("stacks or chests left");
                }

                report.Count($"runs {Outcome(run.End)}");
            }
        }

        var done = runs.OfType<LevelOutcome>().ToList();
        Console.WriteLine();
        Console.WriteLine($"Order {Order}, weapons {(Weapon is { } weapon ? weapon.ToString() : "SilverBlade and Pistol")}, player {(Mortal ? "mortal" : "cannot die")}.");
        Console.WriteLine(Header);
        Console.WriteLine(Rule);
        foreach (var run in done)
        {
            Console.WriteLine(Row(run.Seed.ToString(CultureInfo.InvariantCulture), Outcome(run.End), run.Numbers, mean: false));
        }

        Console.WriteLine(Row("mean", $"{done.Count(run => run.End == FightEnd.Won)}/{done.Count} won", RunNumbers.Mean([.. done.Select(run => run.Numbers)]), mean: true));
    }

    public const string Header = "| seed | end | time | rooms | keys found/used/left | locks opened/all | silver found/spent/left/lying | well throws | chests opened/all | found C/R/E/V | items taken | props broken | vials | experience | level | damage taken | health left |";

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
        return $"| {seed} | {end} | {FightResult.Clock((long)run.Ticks)} | {N(run.RoomsEntered)}/{N(run.Rooms)} | {N(run.KeysFound)}/{N(run.KeysUsed)}/{N(run.KeysLeft)} | {N(run.LocksOpened)}/{N(run.Locks)} | {N(run.SilverFound)}/{N(run.SilverSpent)}/{N(run.SilverLeft)}/{N(run.SilverLying)} | {N(run.WellThrows)} | {N(run.ChestsOpened)}/{N(run.Chests)} | {N(run.Common)}/{N(run.Rare)}/{N(run.Epic)}/{N(run.Vampiric)} | {N(run.ItemsTaken)} | {N(run.PropsBroken)} | {N(run.VialsTaken)} | {N(run.Experience)} | {N(run.Level)} | {N(run.DamageTaken)} | {health} |";
    }
}
