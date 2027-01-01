using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1856: the crate on a broken one may find no free place and drop straight down, onto the silver that has just
/// fallen out. The silver then lies on top of it, in sight and within a jump - not inside it.
/// </summary>
public class PropSilverUnderCrateTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly Balance Full = Balance.Default with
    {
        Props = Balance.Default.Props with { SilverChances = SilverChanceOfEveryKind(1f) with { SmallCrate = 0f } },
    };

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    // A passage one cell wide with the stack at (3, 3): walls left, right and ahead, the player behind it. No way for the
    // upper crate to fly aside.
    private static (GameWorld World, Prop Small) Passage()
    {
        var large = new Prop(PropLibrary.LargeCrate, 3f, 3f);
        var small = new Prop(PropLibrary.SmallCrate, 3f, 3f, large.Top);
        var world = new GameWorld(LevelParser.Parse("###\n#.#\n#.#\n#P#\n###").WithProps([large, small]), 1, Full);
        world.Player.PlaceAt(new Vector3(3f, 0f, 4.3f));
        PhotoStudio.Face(world.Player, new Vector3(3f, 0.35f, 3f));
        return (world, small);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Silver_under_a_crate_that_dropped_straight_down_lies_on_it_and_is_had_with_a_jump(bool blow)
    {
        var (world, small) = Passage();

        var events = Run(world, blow ? PlayerInput.None with { Melee = true } : PlayerInput.None with { Shoot = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, Second));

        var broken = Assert.Single(events.OfType<PropBroken>());
        Assert.Equal(PropLibrary.LargeCrate, broken.Prop.Kind);
        var landed = Assert.Single(events.OfType<PropLanded>()).Prop;
        Assert.Equal((small.Centre, 0f), (landed.Centre, landed.Foot));
        var pile = Assert.Single(events.OfType<SilverDropped>());
        Assert.Equal(new Vector3(3f, 0f, 3f), pile.Position);
        Assert.Empty(events.OfType<SilverTaken>());
        Assert.Equal(new Vector3(3f, landed.Top, 3f), Assert.Single(world.SilverPiles).Position);

        // It stays there: it does not sink into the crate again.
        Run(world, PlayerInput.None, Second);
        Assert.Equal(landed.Top, Assert.Single(world.SilverPiles).Position.Y);

        // Up to the crate with a jump, and no farther: behind it is room to come down again.
        var jump = Run(world, Forward with { Jump = true }, 1);
        for (var tick = 0; tick < Second && world.Player.Position.Z > landed.Centre.Y + 0.2f; tick++)
        {
            jump.AddRange(Run(world, Forward, 1));
        }

        jump.AddRange(Run(world, PlayerInput.None, Second));

        Assert.Equal(pile.Amount, Assert.Single(jump.OfType<SilverTaken>()).Amount);
    }

    [Fact]
    public void Silver_on_a_crate_comes_down_to_the_floor_when_that_one_is_broken_too()
    {
        var (world, _) = Passage();
        Run(world, PlayerInput.None with { Melee = true }, 1);
        Run(world, PlayerInput.None, 2 * Second);
        var small = Assert.Single(world.Props, piece => piece.IsStanding);

        world.HitAtOnce(small, small.HitsToBreak, -Vector3.UnitZ);
        Run(world, PlayerInput.None, Second);

        Assert.Equal(0f, Assert.Single(world.SilverPiles).Position.Y);
    }
}
