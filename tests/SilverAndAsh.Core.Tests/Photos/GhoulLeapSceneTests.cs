using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>The clips of the leap of the stronger ghoul (issue #1581) show what they say, and both views show the same ticks.</summary>
public class GhoulLeapSceneTests
{
    private static (List<GameEvent> Events, List<GhoulState> States) Run(string name)
    {
        var setup = MotionScenes.Find(name)!.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var (events, states) = (new List<GameEvent>(), new List<GhoulState>());
        setup.Run(() =>
        {
            events.AddRange(setup.World.Events);
            states.Add(setup.World.Ghouls.Single().State);
        });
        return (events, states);
    }

    [Theory]
    [InlineData("ghoul-leap-hit")]
    [InlineData("ghoul-leap-sidestep")]
    [InlineData("ghoul-leap-counter")]
    [InlineData("ghoul-leap-stagger")]
    [InlineData("ghoul-leap-run")]
    [InlineData("ghoul-leap-away")]
    [InlineData("ghoul-leap-late-stagger")]
    [InlineData("ghoul-leap-wall")]
    public void The_view_from_the_side_shows_the_same_ticks(string name)
    {
        var (player, side) = (Run(name), Run(name + "-side"));
        Assert.Equal(player.States, side.States);
        Assert.Equal(player.Events.Count, side.Events.Count);
    }

    [Fact]
    public void Standing_still_the_player_is_hit_and_walking_aside_not()
    {
        Assert.Contains(Run("ghoul-leap-hit").Events, e => e is GhoulStruck { InLeap: true, Hit: true });
        var (events, _) = Run("ghoul-leap-sidestep");
        Assert.Contains(events, e => e is GhoulStruck { InLeap: true, Hit: false });
        Assert.DoesNotContain(events, e => e is GhoulStruck { InLeap: true, Hit: true });
    }

    [Fact]
    public void The_counter_catches_it_in_the_air()
    {
        var (events, _) = Run("ghoul-leap-counter");
        Assert.True(events.FindIndex(e => e is GhoulLeapt) < events.FindIndex(e => e is EnemyCountered));
        Assert.Contains(events, e => e is GhoulLeapBrokenOff);
    }

    [Fact]
    public void The_stagger_stops_it_before_the_take_off()
    {
        var (events, _) = Run("ghoul-leap-stagger");
        var off = events.FindIndex(e => e is GhoulLeapBrokenOff);
        Assert.True(off >= 0);
        Assert.Contains(events.Take(off + 1), e => e is EnemyStaggered);
        Assert.DoesNotContain(events.Take(off), e => e is GhoulLeapt);
    }

    [Fact]
    public void At_a_player_who_ran_aside_it_leaps_and_hits_and_before_one_who_backed_away_it_lands()
    {
        foreach (var (name, hits) in new[] { ("ghoul-leap-run", true), ("ghoul-leap-away", false) })
        {
            var (events, _) = Run(name);
            Assert.Contains(events, e => e is GhoulLeapt);
            Assert.Equal(hits, events.OfType<GhoulStruck>().First(e => e.InLeap).Hit);
        }
    }

    [Fact]
    public void Struck_after_its_claw_it_lands_and_staggers()
    {
        var (events, _) = Run("ghoul-leap-late-stagger");
        var struck = events.FindIndex(e => e is EnemyStaggered);
        Assert.InRange(struck, events.FindIndex(e => e is GhoulStruck { InLeap: true }), events.FindIndex(e => e is GhoulLeapLanded));
    }

    [Fact]
    public void With_the_wall_behind_the_player_it_strikes_as_ever()
    {
        var (events, states) = Run("ghoul-leap-wall");
        Assert.DoesNotContain(GhoulState.Leaping, states);
        Assert.Contains(events, e => e is GhoulStruck { InLeap: false });
    }
}
