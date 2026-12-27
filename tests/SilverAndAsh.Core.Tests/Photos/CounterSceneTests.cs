using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issue #1087: the clips of the counter show what their descriptions promise, by the rules of the game.</summary>
public class CounterSceneTests
{
    private static PhotoSetup Build(string name) =>
        MotionScenes.Find(name)!.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));

    private static (List<GameEvent> Events, int StarTicks) Run(string name)
    {
        var setup = Build(name);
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
    [InlineData("counter-whip-crossbow-skeleton")] // issue #334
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
    [InlineData("counter-kill-axe", true)]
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

    [Fact]
    public void The_impact_on_a_bat_the_counter_kills_sits_where_it_was_struck_though_its_body_falls_already()
    {
        var setup = Build("counter-kill-bat");
        var bat = setup.World.Bats.Single();
        var (sparks, alive, landed) = (new CounterSparks(), bat.Body, 0);
        for (var tick = 0; tick < setup.Ticks && landed == 0; tick++)
        {
            setup.World.Tick(setup.Input?.Invoke(tick) ?? PlayerInput.None);
            alive = bat.IsDead ? alive : bat.Body;
            foreach (var gameEvent in setup.World.Events)
            {
                sparks.OnEvent(gameEvent, setup.World);
                landed += gameEvent is CounterLanded ? 1 : 0;
            }
        }

        Assert.Equal(1, landed);
        Assert.True(bat.IsDead);
        sparks.FlashLayer(0, 0, stackalloc System.Numerics.Vector2[CounterSparks.FlashCorners], out var place);
        Assert.InRange(place.Y, alive.Position.Y, alive.Position.Y + alive.Height);

        // Else this proves nothing: by the rules the body has dropped out of that place.
        Assert.True(bat.Body.Position.Y + (bat.Body.Height * 0.9f) < place.Y);
    }

    /// <summary>Issue #334: the crossbow skeleton breaks its shot off; seen without a blow, it flashes and then shoots.</summary>
    [Theory]
    [InlineData("counter-whip-crossbow-skeleton", true)]
    [InlineData("counter-eyes-crossbow-skeleton", false)]
    public void The_crossbow_skeleton_shoots_only_where_nobody_counters_it(string name, bool countered)
    {
        var (events, starTicks) = Run(name);

        Assert.True(starTicks > 0);
        Assert.Equal(countered ? 1 : 0, events.Count(e => e is CounterLanded));
        Assert.Equal(countered ? 1 : 0, events.Count(e => e is CrossbowSkeletonBrokeOff));
        Assert.Equal(countered ? 0 : 1, events.Count(e => e is CrossbowSkeletonShot));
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
