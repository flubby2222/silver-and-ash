using System.Numerics;
using SilverAndAsh.BotRun;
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
