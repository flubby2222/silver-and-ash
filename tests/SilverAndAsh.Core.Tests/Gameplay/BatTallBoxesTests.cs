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
    [InlineData(0)]
    [InlineData(2)]
    public void It_finds_a_player_standing_beside_any_pillar(int seed) => AssertFindsEverywhere(seed, PlayerInput.None);

    // They walk straight on until a wall or a pillar stops them, so the bat comes after them through the whole hall.
    [Fact]
    public void It_finds_a_player_who_walks_on() => AssertFindsEverywhere(2, new PlayerInput(new Vector2(0f, 1f), Vector2.Zero, false));

    // Pressed against something it turns round before its time. Pillars on all four sides of its circle do not do that to it.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Pillars_on_its_circle_do_not_make_it_turn_round(int seed)
    {
        var level = Open.WithProps([new(Pillar, 5f, 12f), new(Pillar, 15f, 12f), new(Pillar, 10f, 7f), new(Pillar, 10f, 17f)]);
        var world = World(level, seed, new Vector3(10f, 0f, 12f), new Vector3(13f, 2.2f, 9f));
        var bat = world.Bats[0];
        var circled = 0;
        var turns = new List<int>();

        for (var tick = 0; tick < 60 * Second; tick++)
        {
            var (circling, direction) = (bat.State == BatState.Circling, bat.CircleDirection);
            world.Tick(PlayerInput.None);
            circled += circling ? 1 : 0;
            if (bat.CircleDirection != direction)
            {
                turns.Add(circled);
                circled = 0;
            }
        }

        Assert.True(turns.Count > 8, $"It turned round {turns.Count} times.");
        Assert.All(turns.Skip(1), ticks => Assert.True(ticks >= SimulationClock.SecondsToTicks(Balance.Default.Bat.TurnRoundMin), $"It turned round after {ticks} ticks."));
    }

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

    // The circle leads through the wall behind the corbel, so the bat is pulled at the wall. Looking anew in every tick, it
    // trembled in front of the corbel; heading for a place in the wall, it pressed against the wall and turned round.
    [Theory]
    [InlineData(1f, 14.5f, 13f, 5f)]
    [InlineData(-1f, 14.5f, 11f, 5f)]
    [InlineData(1f, 13f, 13f, 6f)]
    [InlineData(-1f, 13f, 11f, 6f)]
    public void Along_a_wall_it_gets_past_a_corbel(float direction, float middleX, float middleZ, float radius)
    {
        var level = Open.WithProps([new Prop(Corbel, 17.775f, 12f, 2.25f, 1)]);
        var circle = new BatCircle(new Vector3(middleX, 0f, middleZ), radius, direction, 3f);

        var flight = Fly(level, circle, new Vector3(17.6f, 2.2f, 12f - direction), 2 * Second);

        AssertGetsPast(flight, place => (place.Z - 12f) * direction);
    }

    // The same along the walls of the other axis.
    [Theory]
    [InlineData(1f, 9f, 5.5f, 5f)]
    [InlineData(-1f, 11f, 5.5f, 5f)]
    [InlineData(1f, 9f, 7f, 6f)]
    [InlineData(-1f, 11f, 7f, 6f)]
    public void Along_the_other_wall_it_gets_past_a_corbel_too(float direction, float middleX, float middleZ, float radius)
    {
        var level = Open.WithProps([new Prop(Corbel, 10f, 2.225f, 2.25f)]);
        var circle = new BatCircle(new Vector3(middleX, 0f, middleZ), radius, direction, 3f);

        var flight = Fly(level, circle, new Vector3(10f - direction, 2.2f, 2.4f), 2 * Second);

        AssertGetsPast(flight, place => (place.X - 10f) * direction);
    }

    // Round a target at (10, 12), 5 m away from it: too close it is pulled out, too far in.
    [Theory]
    [InlineData(1f, 13f, 12f, 4f, 3f)]
    [InlineData(-1f, 13f, 12f, 4f, -3f)]
    [InlineData(1f, 10f, 18f, -3f, -2f)]
    [InlineData(1f, 10f, 12f, 10f, 3f)]
    public void Its_circle_leads_along_and_back_to_its_radius(float direction, float x, float z, float velocityX, float velocityZ)
    {
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, direction, 3f);

        Assert.Equal(new Vector3(velocityX, 0f, velocityZ), circle.VelocityAt(new Vector3(x, 2.2f, z)));
    }

    // The box stands in the cell beside the one the bat flies in and in no other, so only the edge of its body reaches over: once on every side.
    [Theory]
    [InlineData(8.8f, 13f, 13.383f, 11f)]
    [InlineData(21.2f, 13f, 16.617f, 15f)]
    [InlineData(15f, 6.8f, 17f, 11.383f)]
    [InlineData(15f, 19.2f, 13f, 14.617f)]
    public void It_sees_a_box_in_the_cell_beside_it(float middleX, float middleZ, float x, float z)
    {
        var level = Open.WithProps([new Prop(Stone(PropBody.Box(1.9f, 1.9f, 3f)), 15f, 13f)]);
        var circle = new BatCircle(new Vector3(middleX, 0f, middleZ), 5f, 1f, 3f);
        var place = new Vector3(x, 2.2f, z);

        Assert.NotEqual(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    // The pillar comes 1.25 m ahead on its circle, not sooner.
    [Fact]
    public void It_looks_five_steps_ahead()
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.545f, 2.2f, 9.916f);

        Assert.NotEqual(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    // Between this corbel and the end of the hall there is no room for a bat, so no place behind it either.
    [Fact]
    public void Behind_a_corbel_in_a_corner_there_is_no_place()
    {
        var level = Open.WithProps([new Prop(Corbel, 17.775f, 21.4f, 2.25f, 1)]);
        var circle = new BatCircle(new Vector3(13f, 0f, 20f), 6f, 1f, 3f);
        var place = new Vector3(17.6f, 2.2f, 20.3f);

        Assert.Equal(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    // The place behind the first pillar lies beside the next one. It looks anew when it gets there - and not just because the way
    // there is straight, for then it would see the box again in the next tick.
    [Theory]
    [InlineData(1f, 16f, 1.9f, 17f, 10f, 4.5f)]
    [InlineData(-1f, 16f, 1.9f, 17f, 14f, 4.5f)]
    [InlineData(1f, 16.6f, 1.5f, 13.5f, 11f, 4f)]
    [InlineData(-1f, 16.6f, 1.5f, 13.5f, 13f, 4f)]
    public void Between_two_pillars_it_does_not_tremble(
        float direction, float secondX, float further, float middleX, float middleZ, float radius)
    {
        var level = Open.WithProps([new Prop(Pillar, 16.6f, 12f), new Prop(Pillar, secondX, 12f + direction * further)]);
        var circle = new BatCircle(new Vector3(middleX, 0f, middleZ), radius, direction, 3f);

        var flight = Fly(level, circle, new Vector3(17.6f, 2.2f, 12f - direction), 2 * Second);

        var turns = Enumerable.Range(2, flight.Count - 2)
            .Count(tick => Vector3.Dot(flight[tick - 1] - flight[tick - 2], flight[tick] - flight[tick - 1]) < 0f);
        Assert.True(turns <= 3, $"It turned back {turns} times.");
    }

    // It keeps the place behind the pillar it heads for - until its circle is another one.
    [Theory]
    [InlineData(1f, 0.4f, true)]
    [InlineData(1f, 0.6f, false)]
    [InlineData(-1f, 0f, false)]
    public void It_keeps_its_place_behind_a_pillar_until_its_circle_changes(float direction, float walked, bool keeps)
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var boxes = new BatBoxes();
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10.5f);
        boxes.VelocityAlong(circle, level, place);

        // From further back the pillar is not close ahead: whoever looks anew there sees nothing in its way.
        var back = new Vector3(14.5f, 2.2f, 8.5f);
        var now = circle with { Direction = direction, Middle = circle.Middle + new Vector3(-walked, 0f, 0f) };
        Assert.Equal(now.VelocityAt(back), new BatBoxes().VelocityAlong(now, level, back));

        Assert.Equal(!keeps, now.VelocityAt(back) == boxes.VelocityAlong(now, level, back));
    }

    [Fact]
    public void Once_behind_the_pillar_it_keeps_to_its_circle_again()
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var boxes = new BatBoxes();
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10.5f);
        var passed = 0;

        for (var tick = 0; tick < 3 * Second; tick++)
        {
            var velocity = boxes.VelocityAlong(circle, level, place);
            passed = place.Z > 12f && velocity == circle.VelocityAt(place) ? passed + 1 : 0;
            (place, _) = CharacterCollision.Move(
                level, place, velocity, BodySizes.Bat.Radius, SimulationClock.SecondsPerTick, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
        }

        Assert.True(passed > Second, $"Only the last {passed} ticks were on its circle.");
    }

    // Bit by bit as before: rooms without such boxes fly as they always did.
    [Theory]
    [InlineData(0f, 1.9f, 11.5f)]
    [InlineData(3.3f, 0.5f, 11.5f)]
    [InlineData(0f, 3f, 12.4f)]
    [InlineData(0f, 3f, 7f)]
    public void Without_a_box_close_ahead_it_keeps_to_its_circle(float foot, float height, float z)
    {
        var level = Open.WithProps([new Prop(Stone(PropBody.Box(1f, 1f, height)), 15f, z, foot)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10f);

        Assert.Equal(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    // Columns are no boxes: it slides along them, as before.
    [Fact]
    public void A_column_on_its_circle_changes_nothing()
    {
        var level = Open.WithColumns([new Column(15f, 12f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10.8f);

        Assert.Equal(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    // Wall to wall: there is no place behind it, so it meets it like a wall and turns round there.
    [Fact]
    public void A_box_without_an_end_is_like_a_wall()
    {
        var level = Open.WithProps([new Prop(Stone(PropBody.Box(15.9f, 8f, 3f)), 10f, 17f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 9f), 5f, 1f, 3f);
        var place = new Vector3(14.5f, 2.2f, 12.1f);

        Assert.Equal(circle.VelocityAt(place), new BatBoxes().VelocityAlong(circle, level, place));
    }

    [Fact]
    public void Past_a_pillar_it_flies_as_fast_as_on_its_circle()
    {
        var level = Open.WithProps([new Prop(Pillar, 15f, 12f)]);
        var circle = new BatCircle(new Vector3(10f, 0f, 12f), 5f, 1f, 3f);
        var place = new Vector3(14.9f, 2.2f, 10.5f);

        var velocity = new BatBoxes().VelocityAlong(circle, level, place);

        Assert.NotEqual(circle.VelocityAt(place), velocity);
        Assert.Equal(circle.VelocityAt(place).Length(), velocity.Length(), 3);
    }

    // Every bat asks every tick, so it may not make an object (issue #661) - neither looking anew nor on its way.
    [Fact]
    public void Looking_for_the_way_past_a_pillar_makes_no_object()
    {
        var circle = new BatCircle(new Vector3(10f, 0f, 10f), 4f, 1f, 3f);
        var place = new Vector3(13.9f, 2.2f, 8.6f);
        var boxes = new BatBoxes();
        Assert.NotEqual(circle.VelocityAt(place), boxes.VelocityAlong(circle, Vault, place));

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 20; i++)
        {
            boxes.VelocityAlong(circle with { Direction = i / 2 % 2 == 0 ? 1f : -1f }, Vault, place);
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
        var boxes = new BatBoxes();
        var flight = new List<Vector3> { from };
        for (var tick = 0; tick < ticks; tick++)
        {
            var (place, _) = CharacterCollision.Move(
                level, flight[^1], boxes.VelocityAlong(circle, level, flight[^1]),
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

    // Past the corbel, hardly ever turning back on the way, and never pressed for so long that it would turn round.
    private static void AssertGetsPast(List<Vector3> flight, Func<Vector3, float> ahead)
    {
        var (turns, pressed) = (0, 0);
        for (var tick = 2; tick < flight.Count && ahead(flight[tick]) < 0.8f; tick++)
        {
            var (before, step) = (flight[tick - 1] - flight[tick - 2], flight[tick] - flight[tick - 1]);
            turns += Vector3.Dot(before, step) < 0f ? 1 : 0;
            pressed = step.Length() < 0.025f ? pressed + 1 : 0;
            Assert.True(pressed < SimulationClock.SecondsToTicks(0.25f), $"Tick {tick}: it is pressed against stone at {flight[tick]}.");
        }

        Assert.True(turns <= 2, $"It turned back {turns} times.");
        Assert.True(flight.Any(place => ahead(place) >= 0.8f), $"It ends at {flight[^1]}, still before the corbel.");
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
