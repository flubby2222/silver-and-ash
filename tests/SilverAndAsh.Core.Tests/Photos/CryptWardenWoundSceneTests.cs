using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>The clips of the wound on the warden's back (issue #1802) show what their descriptions promise.</summary>
public class CryptWardenWoundSceneTests
{
    // The film, and in how many ticks of it the player stood behind him.
    private static (GameWorld World, List<GameEvent> Events, int Behind, int Ticks) Film(string name)
    {
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var (events, behind, ticks) = (new List<GameEvent>(), 0, 0);
        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            ticks++;
            events.AddRange(setup.World.Events);
            var warden = setup.World.CryptWardens[0];
            behind += Vector3.Dot(Vector3.Normalize(setup.World.Player.Position - warden.Position), warden.Facing) < -0.9f ? 1 : 0;
        });

        Assert.False(setup.World.Player.IsDead);
        return (setup.World, events, behind, ticks);
    }

    [Theory]
    [InlineData("crypt-warden-wound-far")]
    [InlineData("crypt-warden-wound-near")]
    [InlineData("crypt-warden-wound-call")]
    public void He_is_seen_from_behind_all_the_time_and_does_what_he_announces(string name)
    {
        var (_, events, behind, ticks) = Film(name);

        Assert.Equal(ticks, behind);
        Assert.Contains(events, seen => name.EndsWith("call", StringComparison.Ordinal) ? seen is CryptWardenSummoned : seen is CryptWardenStruck);
        Assert.Empty(events.OfType<CryptWardenHit>());
    }

    [Fact]
    public void One_hit_goes_into_the_back_and_two_into_the_wound()
    {
        var (_, events, _, _) = Film("crypt-warden-wound-hits");

        Assert.Equal([false, true, true], events.OfType<CryptWardenHit>().Select(hit => hit.Critical));
        Assert.Empty(events.OfType<HitGuarded>());
    }

    [Fact]
    public void Every_hit_from_the_front_is_warded_off()
    {
        var (_, events, _, _) = Film("crypt-warden-wound-front");

        Assert.Equal(4, events.OfType<CryptWardenHit>().Count());
        Assert.Equal(4, events.OfType<HitGuarded>().Count());
        Assert.DoesNotContain(events, seen => seen is CryptWardenHit { Critical: true });
    }

    [Fact]
    public void The_shot_into_the_wound_kills_him()
    {
        var (world, events, _, _) = Film("crypt-warden-wound-death");

        Assert.True(world.CryptWardens[0].IsDead);
        Assert.True(Assert.Single(events.OfType<CryptWardenHit>()).Critical);
    }
}
