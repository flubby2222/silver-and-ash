using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1443: where a crate comes down whose support broke - beside the blow, never on something that stands or falls
/// there already, and not in mid-air if what it was to land on is gone by then.
/// </summary>
public class PropFallTests
{
    // An open room of 7 x 7 cells of 2 m: its floor runs from 2 to 16 both ways.
    private const string Room = """
        #########
        #.......#
        #.......#
        #.......#
        #...P...#
        #.......#
        #.......#
        #.......#
        #########
        """;

    // A dead end one cell wide: walls beside and behind the stack, the player in front of it. A crate has nowhere to go but down.
    private const string DeadEnd = "###\n#P#\n#.#\n###";

    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly float Distance = Balance.Default.Props.FallDistance;

    // For the dead end: 1 m to any side is into a wall or onto the player, however far a crate flies in the game.
    private static readonly Balance FarFall = Balance.Default with { Props = Balance.Default.Props with { FallDistance = 1f } };

    private static readonly HashSet<(int X, int Z)> NoDoors = [];

    // The middle crate is shot away, so the upper one falls straight down. While it is in the air the blade may break what
    // it was to land on.
    [Theory]
    [InlineData(1, false)]      // onto the large crate, which holds
    [InlineData(1, true)]       // the large crate goes: onto the floor
    [InlineData(2, false)]      // onto the upper of two crates, which holds
    [InlineData(2, true)]       // the upper one goes: onto the lower one, not to the floor
    public void A_crate_lands_on_what_is_still_there_when_it_comes_down(int below, bool breakTarget)
    {
        PropKind[] kinds = below == 1
            ? [PropLibrary.LargeCrate, PropLibrary.MediumCrate, PropLibrary.SmallCrate]
            : [PropLibrary.LargeCrate, PropLibrary.LargeCrate, PropLibrary.SmallCrate, PropLibrary.SmallCrate];
        var stack = Stack(new Vector2(3f, 5.3f), kinds);
        var world = new GameWorld(LevelParser.Parse(DeadEnd).WithProps(stack), balance: FarFall);
        world.Player.PlaceAt(new Vector3(3f, 0f, 4f));
        var (target, shot, upper) = (stack[below - 1], stack[below], stack[below + 1]);

        var fall = ShootUntilItFalls(world, Middle(shot));
        Assert.Equal(upper, fall.From);
        Assert.Equal(upper.Centre, fall.To.Centre);
        Assert.Equal(target.Top, fall.To.Foot, 0.001f);
        var times = FarFall.Props;
        Assert.Equal(SimulationClock.SecondsToTicks(times.FallDelay) + SimulationClock.SecondsToTicks(times.FallTime), fall.LandTick - fall.StartTick);

        PhotoStudio.Face(world.Player, Middle(target));
        var falling = Run(world, PlayerInput.None with { Melee = breakTarget }, 1);
        falling.AddRange(Run(world, PlayerInput.None, Second, () => world.Ticks == fall.LandTick - 1));
        Assert.Equal(breakTarget ? [target] : [], falling.OfType<PropBroken>().Select(broken => broken.Prop));
        Assert.Empty(falling.OfType<PropLanded>());

        world.Tick(PlayerInput.None);

        var landed = Assert.Single(world.Events.OfType<PropLanded>());
        var expected = !breakTarget ? target.Top : below == 1 ? 0f : stack[0].Top;
        Assert.Equal(upper.Centre, landed.Prop.Centre);
        Assert.Equal(expected, landed.Prop.Foot, 0.001f);
        Assert.Equal(new Vector3(upper.Centre.X, landed.Prop.Foot, upper.Centre.Y), landed.Place);
        Assert.Equal(landed.Prop, world.Props[landed.PropId].Prop);
        Assert.Contains(landed.Prop, world.Level.Props);
    }

    // The crate goes to the left of the one who shot, whichever way that is.
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0f, -1f)]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    public void It_falls_to_the_left_of_the_one_who_shot(float x, float z)
    {
        var ahead = new Vector2(x, z);
        var stack = Stack(new Vector2(9f, 9f) + (ahead * 1.6f), PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var world = new GameWorld(LevelParser.Parse(Room).WithProps(stack));

        var fall = ShootUntilItFalls(world, Middle(stack[0]));

        AssertAt(stack[1].Centre + (new Vector2(z, -x) * Distance), fall.To);
        Assert.Equal(new Vector3(stack[1].Centre.X, stack[1].Foot, stack[1].Centre.Y), Assert.Single(world.Events.OfType<PropFalling>()).Place);
    }

    [Fact]
    public void Two_that_fall_at_once_come_down_beside_each_other()
    {
        var stack = Stack(new Vector2(9f, 10.6f), PropLibrary.LargeCrate, PropLibrary.MediumCrate, PropLibrary.SmallCrate);
        var world = new GameWorld(LevelParser.Parse(Room).WithProps(stack));

        var events = ShootAndLand(world, Middle(stack[0]));

        var falls = events.OfType<PropFalling>().Select(falling => falling.Fall).ToList();
        Assert.Equal([stack[1], stack[2]], falls.Select(fall => fall.From));
        AssertAt(stack[1].Centre + new Vector2(Distance, 0f), falls[0].To);
        AssertAt(stack[2].Centre - new Vector2(Distance, 0f), falls[1].To);
        Assert.Equal(falls.Select(fall => fall.To), world.Level.Props);
    }

    // Left of the blow something stands already: the crate goes to the right.
    [Theory]
    [InlineData("nothing", 1f)]
    [InlineData("ghoul", -1f)]
    [InlineData("chest", -1f)]
    [InlineData("chest still in the floor", 1f)]
    [InlineData("well", -1f)]
    public void It_does_not_fall_on_an_enemy_a_chest_or_the_well(string what, float side)
    {
        // Shot along +Z from (9, 9.4): the left landing place is the middle of cell (5, 5).
        var stack = Stack(new Vector2(11f - Distance, 11f), PropLibrary.LargeCrate, PropLibrary.SmallCrate);
        var map = what == "ghoul" ? Room.Replace("#...P...#", "#G..P...#", StringComparison.Ordinal) : Room;
        var world = new GameWorld(
            LevelParser.Parse(map).WithProps(stack), balance: Tough,
            chests: what.StartsWith("chest", StringComparison.Ordinal)
                ? [new ChestPlan(5, 5, 0, ItemTier.Common, IsLocked: false, RisesWhenCleared: what != "chest")]
                : null,
            well: what == "well" ? new WellPlan(5, 5, 0) : null);
        world.Player.PlaceAt(new Vector3(stack[0].Centre.X, 0f, 9.4f));
        if (what == "ghoul")
        {
            Assert.Single(world.Ghouls).PlaceAt(new Vector3(11f, 0f, 11f));
        }

        var fall = ShootUntilItFalls(world, Middle(stack[0]));

        AssertAt(stack[1].Centre + new Vector2(side * Distance, 0f), fall.To);
    }

    // The left of the blow in the plane, whatever its length and slope; a blow straight down counts as one along +Z.
    [Theory]
    [InlineData(1f, 0f, 0f, 0f, -1f)]
    [InlineData(-3f, 0f, 0f, 0f, 1f)]
    [InlineData(0f, 0f, -0.5f, -1f, 0f)]
    [InlineData(3f, -7f, 4f, 0.8f, -0.6f)]
    [InlineData(0f, -1f, 0f, 1f, 0f)]
    public void The_way_of_the_fall_is_square_to_the_blow(float x, float y, float z, float leftX, float leftZ)
    {
        var from = new Prop(PropLibrary.SmallCrate, 9f, 11f, 0.7f);

        var to = PropLanding.Of(LevelParser.Parse(Room), from, new Vector3(x, y, z), Distance, [], [], NoDoors);

        AssertAt(from.Centre + (new Vector2(leftX, leftZ) * Distance), to);
    }

    [Fact]
    public void It_keeps_clear_of_what_is_on_its_way_down_already()
    {
        var level = LevelParser.Parse(Room);
        var from = new Prop(PropLibrary.SmallCrate, 9f, 11f, 0.7f);
        static Prop Falling(float x, float z) => new(PropLibrary.SmallCrate, 9f + (x * Distance), 11f + (z * Distance));

        AssertAt(new Vector2(9f - Distance, 11f), PropLanding.Of(level, from, Vector3.UnitZ, Distance, [], [Falling(1f, 0f)], NoDoors));

        // All four ways taken, and one more coming down right below: onto that one.
        Prop[] all = [Falling(1f, 0f), Falling(-1f, 0f), Falling(0f, 1f), Falling(0f, -1f), Falling(0f, 0f)];
        var down = PropLanding.Of(level, from, Vector3.UnitZ, Distance, [], all, NoDoors);
        Assert.Equal(from.Centre, down.Centre);
        Assert.Equal(PropLibrary.SmallCrate.Body.Height, down.Foot, 0.001f);
    }

    // Straight down counts only what lies under its footprint and not above its foot; of that the highest.
    [Fact]
    public void Straight_down_it_lands_on_the_highest_thing_right_below_it()
    {
        var from = new Prop(PropLibrary.SmallCrate, 9f, 11f, 1.31f);
        Prop[] props =
        [
            new(PropLibrary.Bucket, 9f, 11f),
            new(PropLibrary.LargeCrate, 9.3f, 11f),
            new(PropLibrary.Barrel, 10.2f, 11f),        // higher, but beside it
            new(PropLibrary.Urn, 9f, 11f, 1.6f),        // above it
        ];

        var down = PropLanding.StraightDown(LevelParser.Parse(Room).WithProps(props), from, []);

        Assert.Equal(new Prop(from.Kind, 9f, 11f, PropLibrary.LargeCrate.Body.Height), down);

        // What it touches with its foot already still carries it.
        var resting = new Prop(PropLibrary.SmallCrate, 9f, 11f, PropLibrary.LargeCrate.Body.Height);
        Assert.Equal(resting, PropLanding.StraightDown(LevelParser.Parse(Room).WithProps(props), resting, []));
    }

    // The place beside the blow ends exactly at the wall: touching is allowed, on either side.
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void It_may_come_to_lie_against_a_wall(float side)
    {
        var half = PropLibrary.SmallCrate.Body.HalfSize.X;
        var from = new Prop(PropLibrary.SmallCrate, 3f + (side * (1f - half - Distance)), 5f, 0.7f);

        var to = PropLanding.Of(LevelParser.Parse("###\n#P#\n#.#\n#.#\n###"), from, new Vector3(0f, 0f, side), Distance, [], [], NoDoors);

        AssertAt(new Vector2(3f + (side * (1f - half)), 5f), to);
    }

    // One shot of the pistol at this point, up to the tick in which the crate starts to fall.
    private static PropFall ShootUntilItFalls(GameWorld world, Vector3 at)
    {
        PhotoStudio.Face(world.Player, at);
        var events = Run(world, PlayerInput.None with { Shoot = true }, Second, () => world.Props.Any(piece => piece.Fall is not null));
        return Assert.Single(events.OfType<PropFalling>()).Fall;
    }

    private static List<GameEvent> ShootAndLand(GameWorld world, Vector3 at)
    {
        PhotoStudio.Face(world.Player, at);
        var events = Run(world, PlayerInput.None with { Shoot = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 2 * Second));
        return events;
    }

    // These kinds standing on one another here, the first on the floor.
    private static Prop[] Stack(Vector2 centre, params PropKind[] kinds)
    {
        var (stack, foot) = (new List<Prop>(), 0f);
        foreach (var kind in kinds)
        {
            stack.Add(new Prop(kind, centre.X, centre.Y, foot));
            foot = stack[^1].Top;
        }

        return [.. stack];
    }

    private static Vector3 Middle(Prop prop) => new(prop.Centre.X, (prop.Foot + prop.Top) / 2f, prop.Centre.Y);

    private static void AssertAt(Vector2 expected, Prop landed)
    {
        Assert.True(Vector2.Distance(expected, landed.Centre) < 0.01f, $"Comes down at {landed.Centre} instead of {expected}.");
        Assert.Equal(0f, landed.Foot);
    }
}
