using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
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

    // Issue #1728: whether the rectangle round a whole stack is in the way is asked with the full radius of the walker. With
    // half of it both never arrive in this hall of seed 14635. (The skeleton does not arrive there anyway: issue #1777.)
    [Theory]
    [InlineData("ghoul")]
    [InlineData("warden")]
    public void AWalkerAsWideAsItIsComesPastTheStacksOfThisHall(string name)
    {
        const string Hall =
            "##########\n#P..p....#\n#...k...t#\n#...s....#\n#t...ks..#\n#...k....#\n#...ss...#\n#...u..E.#\n#k.b.....#\n##########";

        var had = new FurnishedMode().Check(14635, Hall, Kind(name), new Report(), out var finding);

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

    // Issue #1728: with --walk the player first walks about; where he ends, and how to play it again, is in the finding.
    [Fact]
    public void WithAWalkThePlayerStandsElsewhere_AndTheReplayNamesIt()
    {
        const string Hall = "########\n#......#\n#..P...#\n#......#\n#.....E#\n########";
        var never = Kind("ghoul") with { HasArrived = (_, _) => false };

        new FurnishedMode().Check(7, Hall, never, new Report(), out var standing);
        new FurnishedMode { WalkSeconds = 2 }.Check(7, Hall, never, new Report(), out var walked);
        new FurnishedMode { WalkSeconds = 2 }.Check(7, Hall, never, new Report(), out var again);

        Assert.Contains("the player at (7.00, 5.00)", standing);
        Assert.EndsWith("replay: furnished --seeds 7", standing);
        Assert.DoesNotContain("the player at (7.00, 5.00)", walked);
        Assert.EndsWith("replay: furnished --seeds 7 --walk 2", walked);
        Assert.Equal(walked, again);
    }

    // A hit during the walk is not the one that counts: the enemy must get to the player who stands.
    [Fact]
    public void WithAWalkOnlyAHitAfterItIsAnArrival()
    {
        var healths = new List<int>();
        var watched = Kind("ghoul") with { HasArrived = (world, before) => { healths.Add(before); return world.Player.Health < before; } };

        new FurnishedMode { WalkSeconds = 20 }.Check(7, "#####\n#P.E#\n#####", watched, new Report(), out var finding);

        Assert.Null(finding);
        Assert.True(healths[0] < Play.Balance.Player.MaxHealth, "the ghoul did not hit during the walk: this test shows nothing");
    }

    // Every seed walks its own way, and turns on it: straight ahead he would stay on the X he starts from, and with one turn
    // at the start he would get as far as his legs carry him.
    [Fact]
    public void OnAWalkThePlayerTurnsAgainAndAgain_AnotherWayForEverySeed()
    {
        const int Walk = 2;
        var hall = string.Join('\n', Enumerable.Range(0, 19).Select(z => string.Concat(Enumerable.Range(0, 19).Select(x =>
            x is 0 or 18 || z is 0 or 18 ? '#' : (x, z) switch { (9, 9) => 'P', (1, 1) => 'E', _ => '.' }))));
        var start = new Vector3(19f, 0f, 19f);

        var ends = Enumerable.Range(1, 4).Select(seed =>
        {
            var end = start;
            var watched = Kind("ghoul") with { HasArrived = (world, _) => { end = world.Player.Position; return true; } };
            new FurnishedMode { WalkSeconds = Walk }.Check(seed, hall, watched, new Report(), out var finding);
            Assert.Null(finding);
            return end;
        }).ToList();

        Assert.Equal(ends.Count, ends.Distinct().Count());
        Assert.All(ends, end => Assert.True(MathF.Abs(end.X - start.X) > 0.1f, $"he walked straight ahead to {end}"));
        Assert.Contains(ends, end => Vector3.Distance(end, start) < 0.7f * Walk * Play.Balance.Player.MaxSpeed);
    }

    // A bolt that was in the air when the player stopped says nothing about the skeleton's way to him: the hit that counts
    // comes from one shot afterwards.
    [Fact]
    public void WithAWalkABoltShotDuringItIsNoArrival()
    {
        const int Walk = 6;
        var skeleton = Kind("skeleton");
        var hitsOfTheWalk = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var hall = FurnishedHalls.Hall(seed);
            var world = FurnishedMode.World(hall, skeleton);
            world.Targets.Single().TakeDamage(1, []);
            FurnishedMode.WalkAbout(new Play(world, new Report(), "the same walk"), seed, Walk);
            var early = world.Projectiles.Select(bolt => bolt.Id).ToHashSet();
            while (world.Projectiles.Any(bolt => early.Contains(bolt.Id)))
            {
                world.Tick(PlayerInput.None);
                hitsOfTheWalk += world.Events.OfType<ProjectileHitPlayer>().Count(hit => early.Contains(hit.ProjectileId));
            }

            var watched = skeleton with
            {
                HasArrived = (now, before) =>
                {
                    if (now.Player.Health < before)
                    {
                        Assert.DoesNotContain(Assert.Single(now.Events.OfType<ProjectileHitPlayer>()).ProjectileId, early);
                    }

                    return skeleton.HasArrived(now, before);
                },
            };
            new FurnishedMode { WalkSeconds = Walk }.Check(seed, hall, watched, new Report(), out _);
        }

        Assert.True(hitsOfTheWalk > 0, "no bolt of the walk hit him after it: this test shows nothing");
    }

    // Issue #1509: what a run finds must reach the report - through PlayAndPrint, as the bot plays it.
    private static Report Played(FurnishedMode furnished, int seeds)
    {
        for (var seed = 1; seed <= seeds; seed++)
        {
            furnished.Run(null!, seed, new Report());
        }

        var report = new Report(holdLines: true);
        report.Section("furnished");
        furnished.PlayAndPrint(report);
        return report;
    }

    [Fact]
    public void AnEnemyThatNeverArrivesReachesTheReport_InTheOrderOfTheSeeds()
    {
        var never = Kind("ghoul") with { HasArrived = (_, _) => false };

        var report = Played(new FurnishedMode { Played = [never], Parallel = 4 }, seeds: 4);

        Assert.Equal(4, report.Findings);
        Assert.Equal(4, report.Held.Count);
        Assert.All(report.Held.Select((line, i) => (line, i)), found =>
            Assert.StartsWith($"FINDING [furnished] seed {found.i + 1}: the ghoul never reaches", found.line));
    }

    // Allowing fewer than no turn at all makes every arrival one that turned too often.
    [Fact]
    public void TurningTooOftenOnTheWayIsAFinding_ButNotForABat()
    {
        var furnished = new FurnishedMode { Played = [Kind("ghoul"), Kind("bat")], AllowedTurns = -1 };

        var report = Played(furnished, seeds: 1);

        Assert.Equal(1, report.Findings);
        Assert.Contains("the ghoul turned back and forth", Assert.Single(report.Held));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(6, 1)]
    public void AKindThatNeverHasAWayMakesTheRunAFinding(int halls, int findings)
    {
        var walledOff = Kind("Gorm") with { Reach = _ => -1f };

        var report = Played(new FurnishedMode { Played = [walledOff] }, halls);

        Assert.Equal(findings, report.Findings);
        Assert.Equal(halls, report.Held.Count(line => line.Contains("no way for the Gorm (skipped)")));
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("1.5")]
    public void ADensityThatIsNoShareIsRefused(string value)
    {
        var at = 0;

        Assert.NotNull(FurnishedOptions.Read(new FurnishedMode(), "furnished", ["--density", value], ref at));
    }

    [Theory]
    [InlineData("12", 12)]
    [InlineData("0", null)]
    [InlineData("601", null)]
    [InlineData("1.5", null)]
    public void AWalkTakesWholeSeconds(string value, int? expected)
    {
        var at = 0;
        var furnished = new FurnishedMode();

        var error = FurnishedOptions.Read(furnished, "furnished", ["--walk", value], ref at);

        Assert.Equal(expected is null, error is not null);
        Assert.Equal(expected ?? 0, furnished.WalkSeconds);
    }

    [Fact]
    public void APropBetweenTheTwoIsNoArrival()
    {
        var level = LevelParser.Parse("#########\n#P......#\n#########");
        level = level.WithProps([new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 2f, 2f) }, 9f, 3f)]);
        var ghoul = Kind("ghoul");

        Assert.False(FurnishedWay.Exists(
            level, level.CellCenter(7, 1), ghoul.Radius, ghoul.Height, level.CellCenter(1, 1), reach: 20f));
    }

    // Every enemy of the game is played: one that comes new makes this red until it has its line.
    [Fact]
    public void EveryKindOfEnemyIsPlayed()
    {
        var enemies = typeof(GameWorld).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IEnemy).IsAssignableFrom(type))
            .Select(type => type.Name).Order().ToList();

        var played = FurnishedMode.Kinds
            .Select(kind => FurnishedMode.World("######\n#P..E#\n######", kind).Targets.Single().GetType().Name).Order().ToList();

        Assert.Equal(enemies, played);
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
