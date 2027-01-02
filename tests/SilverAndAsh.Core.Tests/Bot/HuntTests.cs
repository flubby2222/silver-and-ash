using System.Globalization;
using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1509: the bot mode "hunt" - the hunt round a teleporter, and what it takes for a finding.
public class HuntTests
{
    private static readonly HuntMode.Outcome Hit = new(300, 0, Vector3.Zero);
    private static readonly HuntMode.Outcome Never = new(null, 0, Vector3.Zero);

    private static (bool Skipped, string? Finding) Verdict(HuntMode.Outcome with, HuntMode.Outcome without, bool countsTurns = true) =>
        HuntMode.Verdict(with, countsTurns, () => without);

    [Fact]
    public void AHitWithoutTurningNeedsNoControl() => Assert.Equal(
        (false, (string?)null), HuntMode.Verdict(Hit, true, () => throw new InvalidOperationException("control asked")));

    [Fact]
    public void AnEnemyThatOnlyFailsWithTheTeleporterIsAFinding() => Assert.Equal(
        "never hits the player in 90 s, without the teleporter after 300 ticks", Verdict(Never, Hit).Finding);

    [Fact]
    public void WhatFailsWithoutTheTeleporterTooIsSkipped() => Assert.Equal((true, (string?)null), Verdict(Never, Never));

    [Fact]
    public void TurningBackAndForthIsAFinding_ButNotForABat()
    {
        var pendulum = Hit with { Turns = 9 };

        Assert.Equal("turned back and forth 9 times", Verdict(pendulum, Hit).Finding);
        Assert.Null(Verdict(pendulum, Hit, countsTurns: false).Finding);
    }

    [Fact]
    public void AtBayItIsNoFinding_UnlessItTurnedBackAndForthBefore()
    {
        var atBay = Never with { AtBay = true };

        Assert.Equal((false, (string?)null), HuntMode.Verdict(atBay, true, () => throw new InvalidOperationException("control asked")));
        Assert.NotNull(Verdict(atBay with { Turns = 9 }, Hit).Finding);
    }

    // Issue #334: in a dead end a crossbow skeleton does not shoot as long as the player stands before it.
    [Fact]
    public void ACrossbowSkeletonInADeadEndIsAtBay()
    {
        var level = LevelParser.Parse("######\n#P...#\n######");
        var world = new GameWorld(level.WithEnemies([], [], null, null, [(4, 1)]), balance: Play.Balance);

        var outcome = HuntMode.Chase(world, new HuntMode.Start(level.CellCenter(1, 1), level.CellCenter(3, 1), false, 5), new Report(), "test");

        Assert.Null(outcome.HitAt);
        Assert.True(outcome.AtBay);
    }

    // Issue #1694: a bat that hangs still in the air, or only spits, hits the player all the same - and is a finding.
    [Theory]
    [InlineData(1200, false, null)]
    [InlineData(1201, false, "hangs still for 1201 ticks, without the teleporter for 0 at most")]
    [InlineData(0, true, "never bites the player in 90 s, without the teleporter it does")]
    public void HangingStillAndNeverBitingAreFindings(int still, bool neverBit, string? finding)
    {
        var outcome = Hit with { Still = still, NeverBit = neverBit };

        Assert.Equal((false, finding), Verdict(outcome, Hit, countsTurns: false));
        Assert.Equal((finding is not null, (string?)null), Verdict(outcome, outcome, countsTurns: false));
    }

    [Fact]
    public void ABatPlaysOnAfterItsFirstHit_AndItsStandstillIsMeasured()
    {
        var level = LevelParser.Parse("##########\n#P.......#\n#........#\n#........#\n#........#\n#........#\n#........#\n##########");
        var start = new HuntMode.Start(level.CellCenter(4, 3), level.CellCenter(7, 3) + new Vector3(0f, 2f, 0f), false, 5);
        HuntMode.Outcome Played(Balance balance) =>
            HuntMode.Chase(new GameWorld(level.WithEnemies([], [(7, 3)]), balance: balance), start, new Report(), "test");

        var flying = Played(Play.Balance);
        var hanging = Played(Play.Balance with { Bat = Play.Balance.Bat with { FlySpeed = 0f, DiveInterval = 1000f } });

        Assert.NotNull(flying.HitAt);
        Assert.False(flying.NeverBit);
        Assert.True(flying.Still < 60, $"{flying.Still}");
        Assert.NotNull(hanging.HitAt);
        Assert.True(hanging.NeverBit);
        Assert.Equal(HuntMode.Seconds * SimulationClock.TicksPerSecond, hanging.Still);
    }

    [Fact]
    public void TheStillCounterTakesTheLongestStretch_AndTremblingIsNoMoving()
    {
        var counter = new StillCounter(Vector3.Zero);
        for (var tick = 0; tick < 5; tick++)
        {
            counter.Step(new Vector3(tick % 2 * 0.09f, tick, 0f));
        }

        counter.Step(Vector3.UnitX);
        counter.Step(Vector3.UnitX);

        Assert.Equal(5, counter.Longest);
    }

    [Fact]
    public void ABiteEndsTheStretchOfHangingStill()
    {
        var counter = new StillCounter(Vector3.Zero);
        for (var tick = 1; tick <= 9; tick++)
        {
            counter.Step(Vector3.Zero, bit: tick % 4 == 0);
        }

        Assert.Equal(3, counter.Longest);
    }

    // An open hall with the player at (3, 3) and the enemy east of him.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHunterInAnOpenHallHitsThePlayer_StandingOrWalkingOff(bool walking)
    {
        var level = LevelParser.Parse("##########\n#P.......#\n#........#\n#........#\n##########");
        var world = new GameWorld(level.WithEnemies([(8, 1)], []), balance: Play.Balance);
        var start = new HuntMode.Start(level.CellCenter(1, 1), level.CellCenter(6, 2), walking, 5);

        var outcome = HuntMode.Chase(world, start, new Report(), "test");

        Assert.NotNull(outcome.HitAt);
        Assert.True(!walking || outcome.HitAt >= HuntMode.Stroll);
    }

    // Issue #1775: a tick does not read the mouse, so the bot turns the view before it, as the game does. A quarter turn to
    // the right takes the player from +Z towards -X.
    [Fact]
    public void ThePlayerTurnsAsItsInputSays_AndWalksWhereHeLooks()
    {
        var level = LevelParser.Parse("#########\n#.......#\n#.......#\n#.......#\n#...P...#\n#.......#\n#.......#\n#.......#\n#########");
        var world = new GameWorld(level, balance: Play.Balance);
        var play = new Play(world, new Report(), "test");
        var start = world.Player.Position;
        var yaw = world.Player.View.YawRadians;
        var quarter = new Vector2(MathF.PI / 2f / ControlSettings.MouseSensitivity, 0f);

        play.Tick(Play.Forward with { Look = quarter });
        play.Ticks(30, Play.Forward);

        Assert.Equal(yaw - (MathF.PI / 2f), world.Player.View.YawRadians, 3);
        Assert.True(world.Player.Position.X < start.X - 1f, $"he walked to {world.Player.Position}");
        Assert.Equal(start.Z, world.Player.Position.Z, 2);
    }

    // Issue #1775: the walk of "hunt" turns, so every walk seed goes another way. The ghoul is shut into the corner: nobody
    // gets in the player's way, and where he is at the end is where his walk led him.
    [Fact]
    public void TheWalkOfAHuntTurns_AnotherWayForEveryWalkSeed()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 19).Select(z => string.Concat(Enumerable.Range(0, 19).Select(x =>
            x is 0 or 18 || z is 0 or 18 ? '#' : (x, z) switch { (9, 9) => 'P', (2, 1) or (1, 2) or (2, 2) => '#', _ => '.' })))));
        var start = new HuntMode.Start(level.CellCenter(9, 9), level.CellCenter(1, 1), true, 0);
        Vector3 Walked(int walkSeed)
        {
            var world = new GameWorld(level.WithEnemies([(1, 1)], []), balance: Play.Balance);
            HuntMode.Chase(world, start with { WalkSeed = walkSeed }, new Report(), "test");
            return world.Player.Position;
        }

        var ends = Enumerable.Range(1, 4).Select(Walked).ToList();

        Assert.Equal(ends.Count, ends.Distinct().Count());
        Assert.All(ends, end => Assert.True(MathF.Abs(end.X - start.Player.X) > 0.1f, $"he walked straight ahead to {end}"));
        Assert.Equal(ends[0], Walked(1));
    }

    // Issue #1403: one that waited for its turn beside a teleporter went where the frame hid the player, stepped back and
    // went there again, up to 22 times before its blow. In these levels ghouls and wardens did; with the rooms of issue
    // #1011 they are other seeds (rule 4 there).
    [Theory]
    [InlineData(0)]
    [InlineData(54)]
    [InlineData(55)]
    public void NobodyTurnsBackAndForthByTheTeleporterWhileItWaits(int seed)
    {
        var report = new Report(holdLines: true);
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

        new HuntMode().InLevel(zero.Build(seed, Play.Balance), seed, report);

        Assert.Equal(0, report.Findings);
        Assert.True(report.Counted("ghoul standing: hit the player") > 0);
        Assert.True(report.Counted("warden standing: hit the player") > 0);
    }

    // A level made by hand with a teleporter in the middle of a hall: every hunter is played standing and walking.
    [Fact]
    public void EveryHunterIsPlayedStandingAndWalking()
    {
        var level = LevelParser.Parse(
            "###########\n#P........#\n#.........#\n#.........#\n#.........#\n#.........#\n#.........#\n###########");
        var generated = new GeneratedLevel(1, level, [], [], Teleporters: [new TeleporterPlan(5, 4, 0, TeleporterSite.Midway) { Facing = Vector2.UnitY }]);
        var report = new Report();
        report.Section("hunt");

        new HuntMode { Tries = 1 }.InLevel(generated, 1, report);

        foreach (var hunter in HuntMode.Hunters)
        {
            Assert.Equal(1, report.Counted($"{hunter.Name} standing: hit the player"));
            Assert.Equal(1, report.Counted($"{hunter.Name} walking: hit the player"));
        }
    }

    // Issue #1509: what a hunt finds must reach the report. The chaser answers for itself: never with a teleporter,
    // always without. The first seeds take longest, so lines written as they come would be out of order.
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AFindingReachesTheReport_InTheOrderOfTheSeeds(int parallel)
    {
        var hunt = new HuntMode
        {
            Tries = 1,
            Parallel = parallel,
            Levels = _ => Hall(),
            Chaser = (world, start, _, context) =>
            {
                if (context.StartsWith("seed 1 ", StringComparison.Ordinal))
                {
                    Thread.Sleep(20);
                }

                return world.Teleporters.Count > 0 ? Never : Hit;
            },
        };
        for (var seed = 1; seed <= 3; seed++)
        {
            hunt.Run(null!, seed, new Report());
        }

        var report = new Report(holdLines: true);
        report.Section("hunt");
        hunt.PlayAndPrint(report);

        var each = HuntMode.Hunters.Length * 2;
        Assert.Equal(3 * each, report.Findings);
        Assert.Equal(
            Enumerable.Range(1, 3).SelectMany(seed => Enumerable.Repeat(seed, each)),
            report.Held.Select(line => int.Parse(line.Split(' ')[3], CultureInfo.InvariantCulture)));
    }

    // No teleporter in any level: from six levels on the mode says that it checks nothing - once for each of its five
    // hunters (ghoul, strong ghoul, warden, crossbow skeleton (issue #334), bat).
    [Theory]
    [InlineData(5, 0)]
    [InlineData(6, 5)]
    public void AHunterThatIsNeverCheckedMakesTheRunAFinding(int levels, int findings)
    {
        var hunt = new HuntMode { Levels = _ => Hall() with { Teleporters = [] } };
        for (var seed = 1; seed <= levels; seed++)
        {
            hunt.Run(null!, seed, new Report());
        }

        var report = new Report(holdLines: true);
        report.Section("hunt");
        hunt.PlayAndPrint(report);

        Assert.Equal(findings, report.Findings);
    }

    [Fact]
    public void WhatFailsWithoutTheTeleporterTooIsNamedWithItsSeed()
    {
        var report = new Report(holdLines: true);
        report.Section("hunt");

        new HuntMode { Tries = 1, Chaser = (_, _, _, _) => Never }.InLevel(Hall(), 7, report);

        Assert.Equal(0, report.Findings);
        Assert.Contains("NOTE [hunt] seed 7 hunt ghoul standing try 0: fails without the teleporter too (skipped)", report.Held);
    }

    [Fact]
    public void ASpotBehindAWallIsInTheRoomNextDoor()
    {
        var level = LevelParser.Parse("#########\n#P..#...#\n#.......#\n#########");

        Assert.True(HuntMode.BehindAWall(level, level.CellCenter(2, 1), level.CellCenter(6, 1)));
        Assert.False(HuntMode.BehindAWall(level, level.CellCenter(2, 2), level.CellCenter(6, 2)));
    }

    // Every enemy of the game hunts, but Gorm (he does not fit beside every teleporter).
    [Fact]
    public void EveryKindOfEnemyButGormHunts()
    {
        var enemies = typeof(GameWorld).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IEnemy).IsAssignableFrom(type))
            .Select(type => type.Name).Where(name => name != nameof(Gorm)).Order().ToList();
        var level = LevelParser.Parse("######\n#P...#\n######");

        var hunting = HuntMode.Hunters
            .Select(hunter => new GameWorld(hunter.Enter(level, (4, 1)), balance: Play.Balance).Targets.Single().GetType().Name)
            .Distinct().Order().ToList();

        Assert.Equal(enemies, hunting);
    }

    private static GeneratedLevel Hall()
    {
        var level = LevelParser.Parse(
            "###########\n#P........#\n#.........#\n#.........#\n#.........#\n#.........#\n#.........#\n###########");
        return new GeneratedLevel(1, level, [], [], Teleporters: [new TeleporterPlan(5, 4, 0, TeleporterSite.Midway) { Facing = Vector2.UnitY }]);
    }

    [Fact]
    public void OptionsOfHuntAreRefusedWithAnotherMode_AndASiteMustExist()
    {
        var at = 0;
        Assert.Equal("--tries goes with mode hunt only, not with 'stuck'.", HuntOptions.Read(new HuntMode(), "stuck", ["--tries", "2"], ref at));
        at = 0;
        var hunt = new HuntMode();
        Assert.NotNull(HuntOptions.Read(hunt, "hunt", ["--site", "attic"], ref at));
        at = 0;
        Assert.Null(HuntOptions.Read(hunt, "hunt", ["--site", "bossgate"], ref at));
        Assert.Equal(TeleporterSite.BossGate, hunt.Site);
    }
}
