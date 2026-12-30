using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>
/// The clips of the call (issue #1567) run to their end and show what their descriptions promise. Where exactly everybody
/// stands in them is not checked: they are a tool for films, no rule of the game.
/// </summary>
public class CryptWardenSummonSceneTests
{
    private static (GameWorld World, List<(int Tick, GameEvent Event)> Events) Film(string name)
    {
        var scene = MotionScenes.Find(name)!;
        var setup = scene.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default));
        var events = new List<(int Tick, GameEvent Event)>();
        var tick = 0;
        setup.Film(scene.FrameEvery, _ => { }, afterTick: () =>
        {
            tick++;
            events.AddRange(setup.World.Events.Select(seen => (tick, seen)));
        });

        Assert.Equal(setup.Ticks, tick);
        Assert.False(setup.World.Player.IsDead);
        return (setup.World, events);
    }

    private static int TickOf<T>(List<(int Tick, GameEvent Event)> events) => events.First(seen => seen.Event is T).Tick;

    [Theory]
    [InlineData("crypt-warden-summon", false)]
    [InlineData("crypt-warden-summon-rising", true)]
    public void The_call_is_seen_from_before_it_until_three_ghouls_have_come_out(string name, bool amongThem)
    {
        var (world, events) = Film(name);

        var began = TickOf<CryptWardenSummonWindUp>(events);
        Assert.InRange(began, 2, SimulationClock.TicksPerSecond * 2);
        Assert.Equal(began + SimulationClock.SecondsToTicks(Balance.Default.CryptWarden.SummonWindUpTime), TickOf<CryptWardenSummoned>(events));
        Assert.Equal(3, world.Ghouls.Count(ghoul => ghoul.IsHittable));
        Assert.DoesNotContain(events, seen => seen.Event is CryptWardenSummonBroken or CryptWardenStruck);

        // The one stands in the ring himself, the other one watches from outside.
        Assert.Equal(amongThem, FlatDistance(world.Player.Position, world.CryptWardens[0].Position) < Balance.Default.CryptWarden.SummonRingMax);
    }

    [Fact]
    public void The_stunned_warden_breaks_off_and_nobody_rises()
    {
        var (world, events) = Film("crypt-warden-summon-stunned");

        var half = SimulationClock.SecondsToTicks(Balance.Default.CryptWarden.SummonWindUpTime) / 2;
        Assert.InRange(TickOf<CryptWardenSummonBroken>(events) - TickOf<CryptWardenSummonWindUp>(events), half - 2, half + 2);
        Assert.Empty(world.Ghouls);
    }

    [Fact]
    public void In_the_fight_the_warden_calls_and_swells_its_ring_and_the_player_strikes_the_ghouls_down()
    {
        var (world, events) = Film("crypt-warden-summon-fight");

        Assert.Contains(events, seen => seen.Event is CryptWardenSummoned { GhoulIds.Count: 3 });
        Assert.Contains(events, seen => seen.Event is CryptWardenRingReleased);
        var ghouls = world.Ghouls.Select(ghoul => ghoul.Id).ToHashSet();
        Assert.Contains(events, seen => seen.Event is GhoulDied dead && ghouls.Contains(dead.GhoulId));
    }
}
