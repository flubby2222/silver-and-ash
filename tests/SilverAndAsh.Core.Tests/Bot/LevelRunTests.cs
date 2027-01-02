using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1859: mode "run" plays whole levels, from the start to the stairs. Real rooms (assets/rooms), real worlds, tick
// by tick through the player's input.
public class LevelRunTests
{
    private const int Seed = 4;

    private static readonly LevelZero Zero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    // A run of the standard level takes half a minute and CI minutes cost money. The tests play a small one: Balance.Default
    // with three combat rooms, little on them and a Gorm who falls soon - the same rooms, rules and bot.
    private static readonly Balance Small = Balance.Default with
    {
        Layout = Balance.Default.Layout with { CombatRoomsMin = 3, CombatRoomsMax = 3 },
        Difficulty = Balance.Default.Difficulty with { BudgetNear = 4, BudgetFar = 6 },
        Gorm = Balance.Default.Gorm with { MaxHealth = 500 },
    };

    // The tests that only read a run share it.
    private static readonly Lazy<LevelOutcome> AllRooms = new(() => Play(RunOrder.All).Run);
    private static readonly Lazy<LevelOutcome> Shortest = new(() => Play(RunOrder.Shortest).Run);

    private static (LevelOutcome Run, Report Report) Play(
        RunOrder order, int seed = Seed, int choreTicks = RunBot.ChoreTicks, int tickLimit = 60 * 60 * 30, Balance? balance = null)
    {
        var report = new Report(holdLines: true);
        var settings = new RunSettings(balance ?? Small) { Order = order, ChoreTicks = choreTicks, TickLimit = tickLimit };
        var run = LevelRun.Play(Zero, seed, settings, report);
        Assert.Equal(0, report.Findings);
        return (run, report);
    }

    private static void AssertSame(LevelOutcome first, LevelOutcome second)
    {
        Assert.Equal(first.End, second.End);
        Assert.Equal(first.Place, second.Place);
        Assert.Equal(first.Numbers, second.Numbers);
        Assert.Equal(first.Unreached, second.Unreached);
    }

    [Fact]
    public void TheSameSeed_GivesTheSameRun() => AssertSame(Shortest.Value, Play(RunOrder.Shortest).Run);

    // Three minutes of a run through every room are enough to tell two apart. The small level with a Gorm who does not
    // fall in that time: every room, the chests, the locks and the well come first, then his fight up to the limit.
    [Fact]
    public void TheSameSeed_GivesTheSameRunThroughAllRooms()
    {
        const int minutes = 60 * 60 * 3;
        var lasting = Small with { Gorm = Small.Gorm with { MaxHealth = 100_000 } };
        var first = Play(RunOrder.All, seed: 2, tickLimit: minutes, balance: lasting).Run;

        Assert.Equal(minutes, first.Numbers.Ticks);
        AssertSame(first, Play(RunOrder.All, seed: 2, tickLimit: minutes, balance: lasting).Run);
    }

    // The small level of this seed has a secret room behind a cracked wall (only a charged blow breaks it, and the bot
    // comes back out through it), locks and keys for them, a key to spare, and a well.
    [Fact]
    public void AllRooms_EntersEveryRoom_TakesEverything_AndClimbsTheStairs()
    {
        var level = Zero.Build(Seed, Small);
        Assert.Contains(level.Rooms, room => room.Kind == RoomKind.Secret);
        Assert.Contains(level.Doors, door => door.Kind == DoorKind.Cracked);
        Assert.NotNull(level.Well);

        var run = AllRooms.Value;

        Assert.True(run.Numbers.Locks > 0, "no lock in this level");
        Assert.True(run.Numbers.KeysLeft > 0, "no key to spare in this level");
        Assert.Equal(FightEnd.Won, run.End);
        Assert.Equal(run.Numbers.Rooms, run.Numbers.RoomsEntered);
        Assert.Empty(run.Unreached);
        Assert.Equal(0, run.Numbers.SilverLying);
        Assert.Equal(run.Numbers.Chests, run.Numbers.ChestsOpened);
        Assert.Equal(run.Numbers.Locks, run.Numbers.LocksOpened);
    }

    [Fact]
    public void TheShortestWay_ClimbsTheStairs_AndLeavesRoomsOut()
    {
        var shortest = Shortest.Value;
        var all = AllRooms.Value;

        Assert.Equal(FightEnd.Won, shortest.End);
        Assert.True(shortest.Numbers.RoomsEntered < all.Numbers.RoomsEntered, $"{shortest.Numbers.RoomsEntered} rooms of {all.Numbers.RoomsEntered}");
        Assert.True(shortest.Numbers.Ticks < all.Numbers.Ticks);
        Assert.NotEmpty(shortest.Unreached);
        Assert.All(shortest.Unreached, line => Assert.Contains("cell ", line));
    }

    // The standard level with all its values, on the shortest way only: through every room a run takes too long for a test.
    [Fact]
    public void TheStandardLevel_IsClimbedOnTheShortestWay()
    {
        var run = Play(RunOrder.Shortest, seed: 1, balance: Balance.Default).Run;

        Assert.Equal(FightEnd.Won, run.End);
        Assert.NotEmpty(run.Unreached);
    }

    // What came in and went out adds up: keys against the locks opened, silver against the throws into the well.
    [Fact]
    public void KeysAndSilver_AddUp()
    {
        var numbers = AllRooms.Value.Numbers;

        Assert.True(numbers.KeysFound > 0);
        Assert.Equal(numbers.KeysFound - numbers.KeysUsed, numbers.KeysLeft);
        Assert.True(numbers.WellThrows > 0);
        Assert.True(numbers.SilverFound > 0);
        Assert.Equal(numbers.SilverFound - numbers.SilverSpent, numbers.SilverLeft);
        Assert.True(numbers.Experience > 0);
        Assert.True(numbers.Found.Sum > 0);
    }

    // A chore the bot does not get done in time is given up out loud: with the seed and the place, and the run says why
    // the thing still lies there.
    [Fact]
    public void AChoreGivenUp_IsReportedWithSeedAndPlace()
    {
        var (run, report) = Play(RunOrder.All, choreTicks: 1);

        Assert.Contains(report.Held, line => line.Contains($"HANG seed {Seed}:") && line.Contains("cell ") && line.Contains("gave up"));
        Assert.True(report.Counted("hangs") > 0);
        Assert.Contains(run.Unreached, line => line.Contains("cell ") && line.Contains("gave up"));
    }

    // --parallel plays the seeds side by side and changes nothing: the same table, and what each run reports is taken over
    // in the order of the seeds. A third of a minute of game time is enough to tell the runs apart; both end at that limit.
    [Fact]
    public void Parallel_ChangesNeitherTheTableNorWhatTheRunsReport()
    {
        var one = PlayAndPrint(parallel: 1);
        var two = PlayAndPrint(parallel: 2);

        Assert.Equal(one.Output, two.Output);
        Assert.Equal(one.Report.Held, two.Report.Held);
        Assert.Collection(
            one.Report.Held,
            line => Assert.Contains("HANG seed 2: run: tick limit", line),
            line => Assert.Contains("HANG seed 3: run: tick limit", line));
        Assert.Equal(2, one.Report.Counted("runs tick limit"));
        Assert.Contains("| 2 | tick limit |", one.Output);
        Assert.Contains("| 3 | tick limit |", one.Output);
        Assert.Contains("No mean: none of the 2 run(s) was won. Left out: 2 tick limit.", one.Output);
    }

    private static (string Output, Report Report) PlayAndPrint(int parallel)
    {
        var mode = new RunMode { Balance = Small, Order = RunOrder.Shortest, Parallel = parallel, TickLimit = 60 * 20 };
        var report = new Report(holdLines: true);
        mode.Run(Zero, 2, report);
        mode.Run(Zero, 3, report);
        var output = new StringWriter();
        mode.PlayAndPrint(report, output);
        return (output.ToString(), report);
    }

    [Fact]
    public void ARowOfTheTable_HasAsManyColumnsAsItsHead() => Assert.Equal(
        RunMode.Header.Count(each => each == '|'),
        new RunMode().Row("1", "won", new RunNumbers { Ticks = 600 }, mean: false).Count(each => each == '|'));

    [Theory]
    [InlineData("--order", "shortest", true)]
    [InlineData("--order", "all", true)]
    [InlineData("--order", "1", false)]
    [InlineData("--order", "widest", false)]
    [InlineData("--weapon", "axe", true)]
    [InlineData("--weapon", "club", false)]
    [InlineData("--parallel", "2", true)]
    [InlineData("--parallel", "0", false)]
    public void TheOptions_TakeWhatTheyKnow(string name, string value, bool fits)
    {
        var i = 0;

        Assert.True(RunOptions.Claims("run", name));
        Assert.Equal(fits, RunOptions.Read(new RunMode(), [name, value], ref i) is null);
    }
}
