using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1732: a bat among boxes as high as it flies. It pressed against a pillar or a corbel, turned round, pressed against
/// the next one - and never found a player standing still. The room is the test room of the vault pieces (issue #1532): a hall
/// of 16 x 20 m with eight pillars, 3 m high, and corbels on the walls from 2.25 to 3 m.
/// </summary>
public class BatTallBoxesTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly int LongestTurn = SimulationClock.SecondsToTicks(Balance.Default.Bat.TurnRoundMax);

    private static readonly PropKind Pillar = Stone(PropBody.Box(1.25f, 1.25f, 3f));
    private static readonly PropKind Slim = Stone(PropBody.Box(1f, 1f, 3f));
    private static readonly PropKind Corbel = Stone(PropBody.Box(0.8f, 0.45f, 0.75f));

    private static readonly Level Open = Hall();

    private static readonly Level Vault = Open.WithProps(
    [
        new(Pillar, 6f, 6f), new(Pillar, 14f, 6f), new(Pillar, 6f, 10f), new(Pillar, 14f, 10f),
        new(Slim, 6f, 14f), new(Slim, 14f, 14f), new(Slim, 6f, 18f), new(Slim, 14f, 18f),
        new(Corbel, 6f, 2.225f, 2.25f), new(Corbel, 14f, 2.225f, 2.25f),
        new(Corbel, 6f, 21.775f, 2.25f), new(Corbel, 10f, 21.775f, 2.25f), new(Corbel, 14f, 21.775f, 2.25f),
        .. new[] { 6f, 10f, 14f, 18f }.SelectMany(z => new Prop[] { new(Corbel, 2.225f, z, 2.25f, 1), new(Corbel, 17.775f, z, 2.25f, 1) }),
    ]);

    private static readonly Vector3[] Ends = [new(10f, 0f, 6f), new(10f, 0f, 18f)];

    // The player outlasts every run.
    private static Balance Lasting => Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 1_000_000 } };

    // Beside every pillar, on its sides and off its corners: there the stone hides the most.
    private static IEnumerable<Vector3> Spots =>
        from prop in Vault.Props
        where prop.Foot == 0f
        from x in new[] { -1, 0, 1 }
        from z in new[] { -1, 0, 1 }
        where x != 0 || z != 0
        let reach = (prop.Ground.Max.X - prop.Ground.Min.X) / 2f + BodySizes.Player.Radius + 0.02f
        select new Vector3(prop.Centre.X + x * reach, 0f, prop.Centre.Y + z * reach);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void It_finds_a_player_standing_beside_any_pillar(int seed) => AssertFindsEverywhere(seed, PlayerInput.None);

    // They walk straight on until a wall or a pillar stops them, so the bat comes after them through the whole hall.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void It_finds_a_player_who_walks_on(int seed) => AssertFindsEverywhere(seed, new PlayerInput(new Vector2(0f, 1f), Vector2.Zero, false));

    // It hangs still, so its circle never gets it out from behind the pillar: then it looks for a place to dive from, as
    // behind the mirrors of a teleporter - once it has waited as long as it circles one way at most.
    [Fact]
    public void Hidden_by_a_pillar_for_too_long_it_looks_for_a_place_to_dive_from()
    {
        var bat = Behind(new Prop(Pillar, 10f, 12f), out var world);

        for (var tick = 1; tick < LongestTurn; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(bat.SeeksWayIn, $"Tick {tick}");
        }

        world.Tick(PlayerInput.None);
        world.Tick(PlayerInput.None);
        Assert.True(bat.SeeksWayIn);
    }

    // It flies over a low one, so its circle brings it round: it circles on, as behind a column.
    [Fact]
    public void Behind_a_box_not_as_high_as_it_flies_it_circles_on()
    {
        var bat = Behind(new Prop(Stone(PropBody.Box(1.25f, 1.25f, 1.9f)), 10f, 12f), out var world);

        for (var tick = 0; tick < 3 * LongestTurn; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(bat.SeeksWayIn, $"Tick {tick}");
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Its_circle_leads_round_a_pillar_without_stopping_or_turning_back(float direction)
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, direction, 3f);

        var flight = Fly(level, circle, new Vector3(13.5f, 2.2f, 12f - direction * 3.5f), 3 * Second);

        AssertFlowing(flight);
        Assert.All(flight, place => Assert.False(Overlaps(level, place), $"{place}"));
        Assert.True((flight[^1].Z - 12f) * direction > 1f, $"It ends at {flight[^1]}, still before the pillar.");
    }

    // The circle leads through the wall behind the corbel; the bat slides along the wall, and the place it heads for does too.
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Along_a_wall_it_gets_past_a_corbel_without_turning_back(float direction)
    {
        var level = Open.WithProps([new Prop(Corbel, 17.775f, 12f, 2.25f, 1)]);
        var circle = new BatCircle(new Vector3(13.2f, 0f, 12f), 5f, direction, 3f);

        var flight = Fly(level, circle, new Vector3(17.6f, 2.2f, 12f - direction * 2f), 2 * Second);

        AssertFlowing(flight);
        Assert.True((flight[^1].Z - 12f) * direction > 1f, $"It ends at {flight[^1]}, still before the corbel.");
    }

    // The same along the walls of the other axis.
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Along_the_other_wall_it_gets_past_a_corbel_too(float direction)
    {
        var level = Open.WithProps([new Prop(Corbel, 10f, 2.225f, 2.25f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 6.8f), 5f, direction, 3f);

        var flight = Fly(level, circle, new Vector3(10f - direction * 2f, 2.2f, 2.4f), 2 * Second);

        AssertFlowing(flight);
        Assert.True((flight[^1].X - 10f) * direction > 1f, $"It ends at {flight[^1]}, still before the corbel.");
    }

    // Bit by bit as before: rooms without such boxes fly as they always did.
    [Theory]
    [InlineData(0f, 1.9f, 11.5f)]
    [InlineData(3.3f, 0.5f, 11.5f)]
    [InlineData(0f, 3f, 16f)]
    [InlineData(0f, 3f, 7f)]
    public void Without_a_box_close_ahead_it_keeps_to_its_circle(float foot, float height, float z)
    {
        var level = Open.WithProps([new Prop(Stone(PropBody.Box(1f, 1f, height)), 15f, z, foot)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10f);

        Assert.Equal(circle.VelocityAt(place), circle.VelocityPastBoxes(level, place));
    }

    // Wall to wall: there is no place behind it, so it meets it like a wall and turns round there.
    [Fact]
    public void A_box_without_an_end_is_like_a_wall()
    {
        var level = Open.WithProps([new Prop(Stone(PropBody.Box(15.9f, 8f, 3f)), 10f, 17f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 9f), 5f, 1f, 3f);
        var place = new Vector3(14.5f, 2.2f, 12.1f);

        Assert.Equal(circle.VelocityAt(place), circle.VelocityPastBoxes(level, place));
    }

    [Fact]
    public void Past_a_pillar_it_flies_as_fast_as_on_its_circle()
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10.5f);

        var velocity = circle.VelocityPastBoxes(level, place);

        Assert.NotEqual(circle.VelocityAt(place), velocity);
        Assert.Equal(circle.VelocityAt(place).Length(), velocity.Length(), 3);
    }

    // Every bat asks every tick, so it may not make an object (issue #661).
    [Fact]
    public void Looking_for_the_way_past_a_pillar_makes_no_object()
    {
        var circle = new BatCircle(new Vector3(10f, 0f, 10f), 4f, 1f, 3f);
        var place = new Vector3(13.9f, 2.2f, 8.6f);
        Assert.NotEqual(circle.VelocityAt(place), circle.VelocityPastBoxes(Vault, place));

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            circle.VelocityPastBoxes(Vault, place);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void AssertFindsEverywhere(int seed, PlayerInput input)
    {
        var late = new List<string>();
        var tried = 0;
        foreach (var start in Ends)
        {
            foreach (var spot in Spots.Where(spot => EnemySteering.FlatDistance(spot, start) > 4f))
            {
                tried++;
                if (!AttacksWithin(World(Vault, seed, spot, start + new Vector3(0f, 2.2f, 0f)), 20 * Second, input))
                {
                    late.Add($"from {start} to {spot}");
                }
            }
        }

        Assert.True(tried > 100, $"Only {tried} places.");
        Assert.True(late.Count == 0, $"{late.Count} of {tried} times no attack in 20 s: {string.Join("; ", late.Take(5))}");
    }

    private static bool AttacksWithin(GameWorld world, int ticks, PlayerInput input)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input);
            if (world.Events.Any(happened => happened is BatSpitWindUp or BatScreeched))
            {
                return true;
            }
        }

        return false;
    }

    // A bat that hangs still on the far side of the box from the player, awake.
    private static Bat Behind(Prop box, out GameWorld world)
    {
        var still = Lasting with { Bat = Lasting.Bat with { CircleSpeed = 0f, FlySpeed = 0f } };
        world = World(Open.WithProps([box]), 1, new Vector3(10f, 0f, 10.9f), new Vector3(10f, 2.2f, 15f), still);
        Assert.False(LineOfSight.IsClear(world.Level, world.Bats[0].Centre, world.Player.EyePosition), "The box does not hide the player.");
        return world.Bats[0];
    }

    private static GameWorld World(Level level, int seed, Vector3 player, Vector3 bat, Balance? balance = null)
    {
        var world = new GameWorld(level.WithEnemies([], [Level.ToGrid(bat.X, bat.Z)]), seed, balance ?? Lasting);
        world.Player.TeleportTo(player);
        world.Bats[0].PlaceAt(bat);
        world.Bats[0].TakeDamage(1, []);
        return world;
    }

    // The places tick by tick as the bat moves along the circle, always at the same height.
    private static List<Vector3> Fly(Level level, BatCircle circle, Vector3 from, int ticks)
    {
        var flight = new List<Vector3> { from };
        for (var tick = 0; tick < ticks; tick++)
        {
            var (place, _) = CharacterCollision.Move(
                level, flight[^1], circle.VelocityPastBoxes(level, flight[^1]),
                BodySizes.Bat.Radius, SimulationClock.SecondsPerTick, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
            flight.Add(place);
        }

        return flight;
    }

    private static void AssertFlowing(List<Vector3> flight)
    {
        for (var tick = 2; tick < flight.Count; tick++)
        {
            var (before, step) = (flight[tick - 1] - flight[tick - 2], flight[tick] - flight[tick - 1]);
            Assert.True(step.Length() > 0.01f, $"Tick {tick}: it stands at {flight[tick]}.");
            Assert.True(Vector3.Dot(before, step) > 0f, $"Tick {tick}: it turns back at {flight[tick]}.");
        }
    }

    private static bool Overlaps(Level level, Vector3 place) =>
        CharacterCollision.Overlaps(level, place, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);

    private static PropKind Stone(PropBody body) => new("test", "test", body, PropAlignment.Free, PropMaterial.Stone) { Breaks = false };

    private static Level Hall()
    {
        var rows = Enumerable.Range(0, 12).Select(z => z is 0 or 11 ? "##########" : z == 5 ? "#P.......#" : "#........#");
        var high = Cell.Floor with { CeilingHeight = 6f };
        return LevelParser.Parse(string.Join('\n', rows))
            .WithCells(Enumerable.Range(1, 8).SelectMany(x => Enumerable.Range(1, 10).Select(z => (x, z, high))));
    }
}
