using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issue #1087: the clips of the counter show what their descriptions promise, by the rules of the game.</summary>
public class CounterSceneTests
{
    private static (List<GameEvent> Events, int StarTicks) Run(string name)
    {
        var setup = MotionScenes.Find(name)!.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var (events, starTicks) = (new List<GameEvent>(), 0);
        for (var tick = 0; tick < setup.Ticks; tick++)
        {
            setup.World.Tick(setup.Input?.Invoke(tick) ?? PlayerInput.None);
            events.AddRange(setup.World.Events);
            starTicks += setup.World.Enemies.Any(enemy => CounterStar.Size(enemy.CounterWindow) > 0f) ? 1 : 0;
        }

        return (events, starTicks);
    }

    [Theory]
    [InlineData("counter-ghoul")]
    [InlineData("counter-strong-ghoul")]
    [InlineData("counter-warden")]
    public void One_blow_comes_too_early_and_the_next_one_counters(string name)
    {
        var (events, _) = Run(name);

        var blows = events.OfType<TargetHitBy>().ToList();
        Assert.Equal(2, blows.Count);
        Assert.All(blows, blow => Assert.Equal(1f, blow.Charge));
        var countered = events.IndexOf(Assert.Single(events.OfType<EnemyCountered>()));
        Assert.True(countered > events.IndexOf(blows[1]));
        Assert.True(countered < events.Count - 1);

        // The blow that came too early did not stop the attack.
        Assert.Contains(events.Take(countered), e => e is GhoulStruck or CryptWardenStruck);
    }

    [Theory]
    [InlineData("counter-bat")]
    [InlineData("counter-whip-wall")]
    public void The_whip_hurls_away_and_then_pulls_in(string name)
    {
        var (events, _) = Run(name);

        var countered = events.IndexOf(Assert.Single(events.OfType<EnemyCountered>()));
        var pulled = events.IndexOf(Assert.Single(events.OfType<MeleePulled>()));
        Assert.True(pulled > countered);
    }

    [Theory]
    [InlineData("counter-blade", false)]
    [InlineData("counter-axe", false)]
    [InlineData("counter-club", false)]
    [InlineData("counter-whip", false)]
    [InlineData("counter-blade-strong-ghoul", false)]
    [InlineData("counter-kill-blade", true)]
    [InlineData("counter-kill-whip", true)]
    public void The_one_blow_counters_and_lands_and_kills_only_where_the_clip_says_so(string name, bool kills)
    {
        var (events, _) = Run(name);

        Assert.Equal(1f, Assert.Single(events.OfType<TargetHitBy>()).Charge);
        var countered = events.IndexOf(Assert.Single(events.OfType<EnemyCountered>()));
        Assert.True(events.IndexOf(Assert.Single(events.OfType<CounterLanded>())) > countered);
        Assert.Equal(kills ? 1 : 0, events.Count(e => e is GhoulDied));
    }

    [Theory]
    [InlineData("counter-star-far")]
    [InlineData("counter-star-far-dark")]
    public void The_stars_far_away_flash_and_nobody_strikes(string name)
    {
        var (events, starTicks) = Run(name);

        Assert.True(starTicks >= SimulationClock.SecondsToTicks(Balance.Default.Counter.Window));
        Assert.DoesNotContain(events, e => e is MeleeSwung);
    }
}
