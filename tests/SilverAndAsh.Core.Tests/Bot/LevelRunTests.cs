using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1859: mode "run" plays whole levels, from the start to the stairs. Real rooms (assets/rooms), real worlds, tick
// by tick through the player's input, with Balance.Default.
public class LevelRunTests
{
    private static readonly LevelZero Zero = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    // Whole runs take a while: the tests that only read one share it.
    private static readonly Lazy<LevelOutcome> AllRooms = new(() => Play(RunOrder.All).Run);
    private static readonly Lazy<LevelOutcome> Shortest = new(() => Play(RunOrder.Shortest).Run);

    private static (LevelOutcome Run, Report Report) Play(
        RunOrder order, int seed = 1, int choreTicks = RunBot.ChoreTicks, int tickLimit = 60 * 60 * 30)
    {
        var report = new Report(holdLines: true);
        var settings = new RunSettings(Balance.Default) { Order = order, ChoreTicks = choreTicks, TickLimit = tickLimit };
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

    // Three minutes of a run through every room are enough to tell two apart.
    [Fact]
    public void TheSameSeed_GivesTheSameRunThroughAllRooms()
    {
        const int minutes = 60 * 60 * 3;
        var first = Play(RunOrder.All, seed: 2, tickLimit: minutes).Run;

        Assert.Equal(minutes, first.Numbers.Ticks);
        AssertSame(first, Play(RunOrder.All, seed: 2, tickLimit: minutes).Run);
    }

    // Seed 1 has a secret room behind a cracked wall (only a charged blow breaks it, and the bot comes back out through
    // it), a locked lock and a key for it.
    [Fact]
    public void AllRooms_EntersEveryRoom_TakesEverything_AndClimbsTheStairs()
    {
        var run = AllRooms.Value;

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
        Assert.True(numbers.Common + numbers.Rare + numbers.Epic + numbers.Vampiric > 0);
    }

    // A chore the bot does not get done in time is given up out loud: with the seed and the place, and the run says why
    // the thing still lies there.
    [Fact]
    public void AChoreGivenUp_IsReportedWithSeedAndPlace()
    {
        var (run, report) = Play(RunOrder.All, choreTicks: 1);

        Assert.Contains(report.Held, line => line.Contains("HANG seed 1:") && line.Contains("cell ") && line.Contains("gave up"));
        Assert.True(report.Counted("hangs") > 0);
        Assert.Contains(run.Unreached, line => line.Contains("cell ") && line.Contains("gave up"));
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
