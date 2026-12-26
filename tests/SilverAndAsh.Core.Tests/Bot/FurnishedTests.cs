using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1509: the bot mode "furnished" - its halls, what it takes for a way, and what it reports.
public class FurnishedTests
{
    // The hall of seed 1963 as pull request #1507 printed it (E: the enemy, P: the player).
    private const string Hall1963 =
        "#########\n#...t...#\n#.b.kbE.#\n#....b..#\n#.k.P.up#\n#...p...#\n#.......#\n#...b...#\n#########";

    private const string Hall1706 =
        "##############\n#......c...p.#\n#.......k....#\n#b......t....#\n#..........u.#\n#...P...c.e..#\n#..........s.#\n"
        + "#t...........#\n#...b........#\n#....s.......#\n#.......eb...#\n#s...........#\n#Ee.b......k.#\n##############";

    private static FurnishedMode.Kind Kind(string name) => FurnishedMode.Kinds.Single(kind => kind.Name == name);

    [Theory]
    [InlineData(1963, Hall1963)]
    [InlineData(1706, Hall1706)]
    public void ASeedNamedInAPullRequestGivesTheSameHall(int seed, string hall) => Assert.Equal(hall, FurnishedHalls.Hall(seed));

    [Fact]
    public void ADensityChangesTheProps_NotTheSize()
    {
        var bare = FurnishedHalls.Hall(1963, density: 0.0).Split('\n');

        Assert.Equal(9, bare.Length);
        Assert.All(bare, row => Assert.Equal(9, row.Length));
        Assert.Equal("#.EP".Order(), bare.SelectMany(row => row).Distinct().Order());
    }

    // A corridor one cell (2 m) wide with a barrel against its wall leaves 1.26 m: room for a ghoul, not for Gorm.
    [Theory]
    [InlineData("ghoul", true)]
    [InlineData("Gorm", false)]
    public void AWayIsAGapTheBodyFitsThrough(string name, bool expected)
    {
        var level = LevelParser.Parse("#########\n#P..b...#\n#########");

        Assert.Equal(expected, WayAlong(level, Kind(name)));
    }

    [Fact]
    public void APropAcrossTheWholeCorridorIsNoWay()
    {
        var level = LevelParser.Parse("#########\n#P......#\n#########");
        level = level.WithProps([new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 2f, 2f) }, 9f, 3f)]);

        Assert.False(WayAlong(level, Kind("ghoul")));
    }

    // From the far end of the corridor to the player in its first cell.
    private static bool WayAlong(Level level, FurnishedMode.Kind kind) => FurnishedWay.Exists(
        level, level.CellCenter(7, 1), kind.Radius, kind.Height, level.CellCenter(1, 1), kind.Radius + 0.65f);

    [Fact]
    public void AHallWithoutAWayIsCounted_NotReported()
    {
        var report = new Report();

        var had = new FurnishedMode().Check(1, "#########\n#P..b..E#\n#########", Kind("Gorm"), report, out var finding);

        Assert.False(had);
        Assert.Null(finding);
        Assert.Equal(0, report.Findings);
    }

    [Fact]
    public void AnEnemyThatComesThroughIsNoFinding()
    {
        var had = new FurnishedMode().Check(1, "#########\n#P..b..E#\n#########", Kind("ghoul"), new Report(), out var finding);

        Assert.True(had);
        Assert.Null(finding);
    }

    [Fact]
    public void AnEnemyThatNeverArrives_IsReportedWithSeedHallAndReplay()
    {
        var never = Kind("ghoul") with { HasArrived = (_, _) => false };

        new FurnishedMode { Density = 0.2 }.Check(7, "######\n#P..E#\n######", never, new Report(), out var finding);

        Assert.NotNull(finding);
        Assert.Contains("seed 7: the ghoul never reaches the player", finding);
        Assert.Contains("hall ######/#P..E#/######", finding);
        Assert.EndsWith("replay: furnished --seeds 7 --density 0.2", finding);
    }

    [Fact]
    public void ToAndFroCountsAsTurns_StraightOnAndATrembleUnderAMillimetreDoNot()
    {
        var walker = new TurnCounter(Vector3.Zero);
        foreach (var x in (float[])[0.1f, 0.2f, 0.3f, 0.3005f, 0.3f])
        {
            walker.Step(new Vector3(x, 0f, 0f));
        }

        Assert.Equal(0, walker.Turns);

        walker.Step(new Vector3(0.2f, 0f, 0f));
        walker.Step(new Vector3(0.3f, 0f, 0f));

        Assert.Equal(2, walker.Turns);
    }

    [Fact]
    public void OptionsOfFurnishedAreRefusedWithAnotherMode()
    {
        var at = 0;

        var error = FurnishedOptions.Read(new FurnishedMode(), "stuck", ["--density", "0.1"], ref at);

        Assert.Equal("--density goes with mode furnished only, not with 'stuck'.", error);
    }

    [Theory]
    [InlineData("furnished", true)]
    [InlineData("fight", false)]
    public void ParallelBelongsToTheModeGiven(string mode, bool claimed) =>
        Assert.Equal(claimed, FurnishedOptions.Claims(mode, "--parallel"));
}
