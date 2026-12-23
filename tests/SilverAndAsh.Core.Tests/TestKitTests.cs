using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// The helpers that drive a world tick by tick: when they stop (issue #747). Many tests rely on it - a helper that
/// ticks once too often or gives up silently would leave them green.
/// </summary>
public class TestKitTests
{
    private static GameWorld World() => new(LevelParser.Parse("P"));

    [Fact]
    public void RunTicks_stops_before_the_tick_once_until_holds()
    {
        var world = World();

        RunTicks(world, PlayerInput.None, 10, () => world.Ticks == 3);

        Assert.Equal(3, world.Ticks);
    }

    [Fact]
    public void RunTicks_does_not_tick_when_until_already_holds()
    {
        var world = World();

        RunTicks(world, PlayerInput.None, 10, () => true);

        Assert.Equal(0, world.Ticks);
    }

    [Fact]
    public void Run_stops_before_the_tick_once_until_holds()
    {
        var world = World();

        Run(world, PlayerInput.None, 10, () => world.Ticks == 3);

        Assert.Equal(3, world.Ticks);
    }

    [Fact]
    public void Run_does_not_tick_when_until_already_holds()
    {
        var world = World();

        Run(world, PlayerInput.None, 10, () => true);

        Assert.Equal(0, world.Ticks);
    }

    [Fact]
    public void RunUntil_gives_up_after_the_most_ticks_and_says_so()
    {
        var world = World();

        var held = RunUntil(world, PlayerInput.None, 5, _ => false);

        Assert.False(held);
        Assert.Equal(5, world.Ticks);
    }

    [Fact]
    public void RunUntil_stops_in_the_tick_after_which_the_condition_holds()
    {
        var world = World();

        var held = RunUntil(world, PlayerInput.None, 5, w => w.Ticks == 3);

        Assert.True(held);
        Assert.Equal(3, world.Ticks);
    }

    [Fact]
    public void RunUntil_still_succeeds_in_the_last_tick()
    {
        var world = World();

        var held = RunUntil(world, PlayerInput.None, 5, w => w.Ticks == 5);

        Assert.True(held);
    }

    [Fact]
    public void RunUntil_asks_only_after_a_tick()
    {
        var world = World();

        var held = RunUntil(world, PlayerInput.None, 5, _ => true);

        Assert.True(held);
        Assert.Equal(1, world.Ticks);
    }
}
