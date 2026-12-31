using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.JumpTestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1737: a dash hits every breakable prop in its way once. One that breaks does not slow it, one that holds stops it
/// as before. Every dash is a real one, jump and all, tick by tick; "not slowed" and "as before" are checked against a twin:
/// the same input in a world without the props, or in one whose dashes harm nothing - the same position after every tick.
/// </summary>
public class PropDashStrikeTests
{
    // An open floor from 2 to 24 both ways, the ceiling at 3.5 m; the player looks along +Z.
    private static readonly Level Hall = LevelParser.Parse(string.Join('\n',
        Enumerable.Range(0, 13).Select(z => z is 0 or 12 ? "#############" : z == 4 ? "#.....P.....#" : "#...........#")));

    private const int Second = SimulationClock.TicksPerSecond;

    private static readonly Vector3 Start = new(13f, 0f, 9f);

    private static readonly int DashTicks = SimulationClock.SecondsToTicks(Balance.Default.Player.DashDuration);

    private static readonly Balance Harmless = Balance.Default with { Props = Balance.Default.Props with { DashDamage = 0 } };

    public static TheoryData<string> OneHitKinds => new(PropLibrary.Kinds
        .Where(kind => kind.Breaks && Balance.Default.Props.HitsToBreak.Of(kind) == 1).Select(kind => kind.Name));

    private sealed record Flight(List<Vector3> Path, List<GameEvent> Events);

    [Theory]
    [MemberData(nameof(OneHitKinds))]
    public void A_dash_breaks_what_one_hit_breaks_and_is_not_slowed(string name)
    {
        var prop = Ahead(Kind(name), 1f);
        var world = WorldWith(Balance.Default, prop);

        var flight = Dash(world);

        var broken = Assert.Single(flight.Events.OfType<PropBroken>());
        Assert.Equal((prop, (WeaponKind?)null, world.Player.Id), (broken.Prop, broken.Weapon, broken.PlayerId));
        Assert.Equal(Vector3.UnitZ, broken.Direction);
        Assert.Empty(flight.Events.OfType<PropDamaged>());
        Assert.Empty(world.Level.Props);
        Assert.Equal(Dash(WorldWith(Balance.Default)).Path, flight.Path);
    }

    [Fact]
    public void From_every_distance_the_dash_goes_through_as_if_nothing_stood_there()
    {
        var free = Dash(WorldWith(Balance.Default)).Path;
        for (var distance = 0f; distance < 2f; distance += 0.0137f)
        {
            var flight = Dash(WorldWith(Balance.Default, Ahead(PropLibrary.LargeCrate, BodySizes.Player.Radius + distance)));

            Assert.Single(flight.Events.OfType<PropBroken>());
            Assert.True(free.SequenceEqual(flight.Path), $"Slowed by a crate {distance} m in front of the body.");
        }
    }

    [Fact]
    public void Three_dashes_break_the_table_and_the_first_two_end_at_it_as_before()
    {
        var table = Ahead(PropLibrary.Table, 1f);
        var world = WorldWith(Balance.Default, table);
        var before = Dash(WorldWith(Harmless, table)).Path;

        var first = Dash(world);
        var second = Dash(world);

        // Pressed against it for the rest of the dash, and still one hit.
        Assert.Equal(1, Assert.Single(first.Events.OfType<PropDamaged>()).Hits);
        Assert.Equal(2, Assert.Single(second.Events.OfType<PropDamaged>()).Hits);
        Assert.Empty(first.Events.Concat(second.Events).OfType<PropBroken>());
        Assert.Equal(before, first.Path);
        Assert.Equal(before, second.Path);
        Assert.NotEqual(Dash(WorldWith(Balance.Default)).Path, first.Path);
        Assert.Equal([table], world.Level.Props);

        var third = Dash(world);

        Assert.Equal(table, Assert.Single(third.Events.OfType<PropBroken>()).Prop);
        Assert.Empty(third.Events.OfType<PropDamaged>());
        Assert.Empty(world.Level.Props);
        Assert.Equal(Dash(WorldWith(Balance.Default)).Path, third.Path);
    }

    [Fact]
    public void One_dash_goes_through_several_props_in_a_row()
    {
        Prop[] row = [Ahead(PropLibrary.Barrel, 0.8f), Ahead(PropLibrary.Urn, 1.7f), Ahead(PropLibrary.LargeCrate, 2.3f), Ahead(PropLibrary.Chair, 3.2f)];

        var flight = Dash(WorldWith(Balance.Default, row));

        Assert.Equal(row, flight.Events.OfType<PropBroken>().Select(broken => broken.Prop));
        Assert.Equal(Dash(WorldWith(Balance.Default)).Path, flight.Path);
    }

    [Fact]
    public void What_never_breaks_stops_the_dash_as_before_and_guards_what_stands_beside_it()
    {
        // The body, held by the candle stand, stays 8 cm away from the crate; 15 cm further on it would touch it.
        var stand = Ahead(PropLibrary.CandleStand, 1f);
        var crate = new Prop(PropLibrary.LargeCrate, Start.X + 0.245f + 0.35f, Start.Z + 1.01f + 0.35f);
        var world = WorldWith(Balance.Default, stand, crate);

        var flight = Dash(world);

        Assert.DoesNotContain(flight.Events, told => told is PropBroken or PropDamaged or PropStruck);
        Assert.All(world.Props, piece => Assert.Equal(PropCondition.Intact, piece.Condition));
        Assert.Equal(Dash(WorldWith(Harmless, stand, crate)).Path, flight.Path);
    }

    [Fact]
    public void A_wall_guards_the_crate_beside_it()
    {
        // Pressed flat against the wall (from 12 to 14 across, 10 m away), 5 cm from the crate at its end.
        var level = Hall.WithCells([(6, 5, Cell.Wall)]);
        var crate = new Prop(PropLibrary.LargeCrate, 11.95f - 0.35f, 10.02f + 0.35f);
        var world = new GameWorld(level.WithProps([crate]));

        var flight = Dash(world, start: new Vector3(12.1f, 0f, 9f));

        Assert.Equal(10f - BodySizes.Player.Radius, flight.Path[DashTicks - 1].Z, 0.001f);
        Assert.DoesNotContain(flight.Events, told => told is PropBroken or PropDamaged);
    }

    [Fact]
    public void Of_a_stack_the_lower_crate_breaks_and_the_upper_one_falls_whole()
    {
        var (large, medium) = (new Prop(PropLibrary.LargeCrate, 12.64f, 10.6f), new Prop(PropLibrary.MediumCrate, 13.34f, 10.63f));
        var small = new Prop(PropLibrary.SmallCrate, 12.62f, 10.57f, 0.7f);
        var world = WorldWith(Balance.Default, large, medium, small);

        var flight = Dash(world);

        Assert.Equal([large, medium], flight.Events.OfType<PropBroken>().Select(broken => broken.Prop));
        Assert.Equal(2, Assert.Single(flight.Events.OfType<PropFalling>()).PropId);
        Assert.Equal(PropCondition.Intact, world.Props[2].Condition);
        Assert.Equal([Assert.Single(flight.Events.OfType<PropLanded>()).Prop], world.Level.Props);
    }

    [Fact]
    public void Dashing_down_breaks_the_crate_below_and_goes_on_to_the_floor()
    {
        var crate = Ahead(PropLibrary.LargeCrate, 0.4f);
        var free = Dash(WorldWith(Balance.Default), degreesUp: -50f, ticksInAir: 18);
        Assert.Contains(free.Path.Take(DashTicks), feet => feet.Y == 0f);

        var flight = Dash(WorldWith(Balance.Default, crate), degreesUp: -50f, ticksInAir: 18);
        var harmless = Dash(WorldWith(Harmless, crate), degreesUp: -50f, ticksInAir: 18);

        Assert.Equal(crate, Assert.Single(flight.Events.OfType<PropBroken>()).Prop);
        Assert.Equal(free.Path, flight.Path);
        Assert.Contains(harmless.Path, feet => feet.Y == crate.Top);   // from above, not from the side
    }

    [Fact]
    public void Dashing_down_on_a_table_is_one_hit_and_ends_on_it_as_before()
    {
        var table = new Prop(PropLibrary.Table, Start.X, Start.Z + 0.9f);

        var flight = Dash(WorldWith(Balance.Default, table), degreesUp: -50f, ticksInAir: 18);

        Assert.Equal(1, Assert.Single(flight.Events.OfType<PropDamaged>()).Hits);
        Assert.Contains(flight.Path, feet => feet.Y == table.Top);
        Assert.Equal(Dash(WorldWith(Harmless, table), degreesUp: -50f, ticksInAir: 18).Path, flight.Path);
    }

    [Fact]
    public void Dashing_down_on_a_crate_leaves_the_others_in_the_room_whole()
    {
        var (below, elsewhere) = (Ahead(PropLibrary.LargeCrate, 0.4f), new Prop(PropLibrary.LargeCrate, Start.X + 4f, Start.Z + 4f));
        var world = WorldWith(Balance.Default, elsewhere, below);

        var flight = Dash(world, degreesUp: -50f, ticksInAir: 18);

        Assert.Equal(below, Assert.Single(flight.Events.OfType<PropBroken>()).Prop);
        Assert.Equal([elsewhere], world.Level.Props);
    }

    [Fact]
    public void Running_into_the_table_and_ending_on_it_in_the_same_dash_is_one_hit()
    {
        var both = 0;
        for (var ticksInAir = 6; ticksInAir <= 24; ticksInAir += 2)
        {
            for (var degreesDown = 5f; degreesDown <= 50f; degreesDown += 5f)
            {
                var table = Ahead(PropLibrary.Table, 0.8f);

                var flight = Dash(WorldWith(Balance.Default, table), -degreesDown, ticksInAir);

                var hits = flight.Events.OfType<PropDamaged>().ToList();
                Assert.True(hits.Count <= 1, $"{hits.Count} hits, dashing {degreesDown} degrees down after {ticksInAir} ticks.");
                var fromTheSide = hits.Exists(hit => hit.Spot.Y < table.Top);
                both += fromTheSide && flight.Path.Take(DashTicks).Any(feet => feet.Y == table.Top) ? 1 : 0;
            }
        }

        Assert.True(both > 0, "No dash ran into the side of the table and then ended on it.");
    }

    [Fact]
    public void Dashing_up_breaks_the_crate_overhead()
    {
        var crate = new Prop(PropLibrary.LargeCrate, Start.X, Start.Z + 0.3f, foot: 2.4f);

        var flight = Dash(WorldWith(Balance.Default, crate), degreesUp: 80f);

        Assert.Equal(crate, Assert.Single(flight.Events.OfType<PropBroken>()).Prop);
        Assert.Equal(Dash(WorldWith(Balance.Default), degreesUp: 80f).Path, flight.Path);
    }

    [Theory]
    [InlineData(0.36f, 0, false)]    // past it, 1 cm of air between
    [InlineData(0.30f, 1, false)]    // the shoulder runs into its corner
    [InlineData(0f, 0, true)]        // over it, the feet above its top
    public void Only_what_is_in_the_way_is_hit(float gapAside, int hits, bool high)
    {
        var crate = high
            ? Ahead(PropLibrary.LargeCrate, 1f)
            : new Prop(PropLibrary.LargeCrate, Start.X + gapAside + 0.35f, Start.Z + 1.5f);

        var flight = Dash(WorldWith(Balance.Default, crate), ticksInAir: high ? 14 : 2);

        Assert.Equal(hits, flight.Events.OfType<PropBroken>().Count());
    }

    [Fact]
    public void Sliding_along_the_side_of_a_table_is_no_hit()
    {
        // Lengthways on both sides, touching the shoulders; the dash turns a fifth of a degree towards one of them.
        const float Beside = 0.35f + 0.385f;
        var world = WorldWith(
            Balance.Default,
            new Prop(PropLibrary.Table, Start.X - Beside, Start.Z + 0.6f, turns: 1),
            new Prop(PropLibrary.Table, Start.X + Beside, Start.Z + 0.6f, turns: 1));

        var flight = Dash(world, degreesAside: 0.2f);

        Assert.Empty(flight.Events.OfType<PropDamaged>());
        Assert.Equal(Start.Z + Balance.Default.Player.DashDistance, flight.Path[DashTicks - 1].Z, 0.01f);
    }

    [Fact]
    public void A_dodge_hits_nothing()
    {
        var crate = Ahead(PropLibrary.LargeCrate, 1f);
        var world = WorldWith(Balance.Default, crate);

        var events = Press(world, ForwardDash).Events;

        Assert.Single(events.OfType<PlayerDodged>());
        Assert.InRange(world.Player.Position.Z, 9.6f, 10f);   // against the crate
        Assert.DoesNotContain(events, told => told is PropBroken or PropDamaged);
        Assert.Equal([crate], world.Level.Props);
    }

    [Fact]
    public void Jumping_against_a_crate_without_a_dash_breaks_nothing()
    {
        var world = WorldWith(Balance.Default, Ahead(PropLibrary.Chair, 0.6f));

        var events = Press(world, ForwardJump).Events;

        Assert.Single(events.OfType<PlayerJumped>());
        Assert.DoesNotContain(events, told => told is PropBroken or PropDamaged);
    }

    // Also after a dash down, whose direction the player still remembers.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Landing_on_a_crate_without_a_dash_breaks_nothing(bool dashedBefore)
    {
        var crate = Ahead(PropLibrary.LargeCrate, 0.5f);
        var world = WorldWith(Balance.Default, crate);
        if (dashedBefore)
        {
            Dash(world, degreesUp: -50f, ticksInAir: 18, start: new Vector3(5f, 0f, 9f));
        }

        world.Player.PlaceAt(Start);
        var flight = Press(world, ForwardJump);

        Assert.Contains(flight.Path, feet => feet.Y == crate.Top);
        Assert.DoesNotContain(flight.Events, told => told is PlayerDashed or PropBroken or PropDamaged);
        Assert.Equal([crate], world.Level.Props);
    }

    // The jump above only brushes the crate on its way up; here the fall ends on it and the player stays there.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Falling_onto_a_crate_and_standing_on_it_without_a_dash_breaks_nothing(bool dashedBefore)
    {
        var crate = Ahead(PropLibrary.LargeCrate, 0.5f);
        var world = WorldWith(Balance.Default, crate);
        if (dashedBefore)
        {
            Dash(world, degreesUp: -50f, ticksInAir: 18, start: new Vector3(5f, 0f, 9f));
        }

        world.Player.PlaceAt(new Vector3(crate.Centre.X, crate.Top + 0.5f, crate.Centre.Y));
        var (path, events) = (new List<Vector3>(), new List<GameEvent>());
        for (var i = 0; i < Second; i++)
        {
            world.Tick(PlayerInput.None);
            path.Add(world.Player.Position);
            events.AddRange(world.Events);
        }

        Assert.True(path[0].Y > crate.Top);
        Assert.All(path.Skip(Second / 2), feet => Assert.Equal(crate.Top, feet.Y));
        Assert.DoesNotContain(events, told => told is PlayerDashed or PropBroken or PropDamaged);
        Assert.Equal([crate], world.Level.Props);
    }

    // On the near side of the prop, halfway up the part of it the body runs into: from the feet to its top, or from its
    // foot to the head. Trace, splinters and sound start there.
    [Theory]
    [InlineData("table", 0f)]
    [InlineData("barrel", 0f)]
    [InlineData("chair", 1.2f)]
    public void The_hit_is_told_where_the_body_meets_the_prop(string name, float foot)
    {
        var kind = Kind(name);
        var prop = new Prop(kind, Start.X, Start.Z + 1f + kind.Body.HalfSize.Y, foot: foot);

        var flight = Dash(WorldWith(Balance.Default, prop));

        var feet = flight.Path[0].Y;   // the same all through a flat dash
        Assert.InRange(feet, 0.05f, 0.3f);
        var (low, high) = foot > 0f ? (foot, feet + BodySizes.Player.Height) : (feet, prop.Top);
        var hit = Assert.Single(flight.Events, told => told is PropBroken or PropDamaged);
        var spot = hit is PropBroken broken ? broken.Spot : ((PropDamaged)hit).Spot;
        Assert.Equal(Start.X, spot.X, 0.001f);
        Assert.Equal(low + ((high - low) / 2f), spot.Y, 0.001f);
        Assert.Equal(Start.Z + 1f, spot.Z, 0.001f);
        Assert.Equal(spot, hit.Place);
    }

    // The player looks along +Z, right of them is -X; backwards with the view tilted the dash goes up or down as well.
    [Theory]
    [InlineData(1f, 0f, 0f, -1f, 0f)]
    [InlineData(-1f, 0f, 0f, 1f, 0f)]
    [InlineData(0f, -1f, 0f, 0f, -1f)]
    [InlineData(0f, -1f, -10f, 0f, -1f)]
    public void The_pieces_fly_the_way_of_the_dash_not_of_the_look(float right, float ahead, float degreesUp, float x, float z)
    {
        var crate = new Prop(PropLibrary.LargeCrate, Start.X + (1.35f * x), Start.Z + (1.35f * z));

        var flight = Dash(WorldWith(Balance.Default, crate), degreesUp, move: new Vector2(right, ahead));

        var direction = Assert.Single(flight.Events.OfType<PropBroken>()).Direction;
        Assert.Equal(x, direction.X, 0.001f);
        Assert.Equal(0f, direction.Y);
        Assert.Equal(z, direction.Z, 0.001f);
    }

    [Theory]
    [InlineData(0f, 0f, 2)]
    [InlineData(30f, 0f, 2)]
    [InlineData(-45f, -20f, 8)]
    [InlineData(60f, -10f, 8)]
    [InlineData(0f, 10f, 8)]
    public void Stairs_and_walls_carry_the_dash_as_they_do_a_player_who_strikes_nothing(float degreesAside, float degreesUp, int ticksInAir)
    {
        // The steps of #1420, a solid each: 0.25 m up every 0.3125 m. A lone player has no world that strikes for them.
        var step = new PropKind("step", "step", PropBody.Box(20f, 0.3125f, 0.25f), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
        var level = Hall.WithProps(Enumerable.Range(0, 6).Select(i =>
            new Prop(step with { Body = PropBody.Box(20f, 0.3125f, (i + 1) * 0.25f) }, 13f, 10.5f + (i * 0.3125f))));
        for (var i = 0; i < 40; i++)
        {
            var start = new Vector3(i % 2 == 0 ? 13f : 2f + BodySizes.Player.Radius, 0f, 9f + (i * 0.0271f));
            var world = new GameWorld(level);
            var alone = new Player(level, new Random(0));

            var path = Dash(world, degreesUp, ticksInAir, degreesAside, start).Path;

            Assert.Equal(PathOf(alone, () => alone.Position, alone.Tick, degreesUp, ticksInAir, degreesAside, start), path);
        }
    }

    [Theory]
    [InlineData("bucket", false)]        // low enough to step onto it from the air, but for the ceiling
    [InlineData("bucket", true)]
    [InlineData("large crate", false)]
    [InlineData("large crate", true)]
    public void After_a_break_the_dash_goes_on_to_a_step_without_headroom_as_if_nothing_had_stood_there(string name, bool stepIsSolid)
    {
        var kind = Kind(name);
        var level = BeforeALowStep(stepIsSolid);
        var prop = new Prop(kind, Start.X, StepEdge - 0.01f - kind.Body.HalfSize.Y);
        for (var from = 7.9f; from < StepEdge - 0.01f - (2f * kind.Body.HalfSize.Y) - BodySizes.Player.Radius; from += 0.0137f)
        {
            var start = Start with { Z = from };

            var flight = Dash(new GameWorld(level.WithProps([.. level.Props, prop])), start: start);

            Assert.Equal(prop, Assert.Single(flight.Events.OfType<PropBroken>()).Prop);
            Assert.True(Dash(new GameWorld(level), start: start).Path.SequenceEqual(flight.Path), $"Another way from {from}.");
            Assert.Equal(StepEdge - BodySizes.Player.Radius, flight.Path[DashTicks - 1].Z, 0.001f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_step_without_headroom_guards_the_crate_on_it_as_a_wall_does(bool stepIsSolid)
    {
        var level = BeforeALowStep(stepIsSolid);
        var crate = new Prop(PropLibrary.LargeCrate, Start.X, StepEdge + 0.01f + 0.35f, foot: StepRise);
        for (var from = 7.9f; from < StepEdge - BodySizes.Player.Radius; from += 0.0137f)
        {
            var start = Start with { Z = from };

            var flight = Dash(new GameWorld(level.WithProps([.. level.Props, crate])), start: start);

            Assert.False(flight.Events.Exists(told => told is PropBroken or PropDamaged), $"Hit through the step from {from}.");
            Assert.Equal(StepEdge - BodySizes.Player.Radius, flight.Path[DashTicks - 1].Z, 0.001f);
        }
    }

    [Theory]
    [InlineData("table", false)]
    [InlineData("table", true)]
    [InlineData("large crate", false)]
    [InlineData("large crate", true)]
    public void Sliding_along_a_step_without_headroom_into_a_prop_is_one_hit(string name, bool stepIsSolid)
    {
        // In the corner between step and prop the body is pushed out of both, tick after tick.
        const float Side = 13.9f;
        var kind = Kind(name);
        var level = BeforeALowStep(stepIsSolid);
        var prop = new Prop(kind, Side + kind.Body.HalfSize.X, StepEdge - 0.01f - kind.Body.HalfSize.Y);
        var world = new GameWorld(level.WithProps([.. level.Props, prop]));
        var harmless = new GameWorld(level.WithProps([.. level.Props, prop]), balance: Harmless);

        var flight = Dash(world, degreesAside: -45f);
        var before = Dash(harmless, degreesAside: -45f);

        var corner = before.Path[DashTicks - 1];
        Assert.Equal((Side - BodySizes.Player.Radius, StepEdge - BodySizes.Player.Radius), (corner.X, corner.Z));
        if (kind == PropLibrary.Table)
        {
            Assert.Equal(1, Assert.Single(flight.Events.OfType<PropDamaged>()).Hits);
            Assert.Equal(before.Path, flight.Path);
        }
        else
        {
            Assert.Single(flight.Events.OfType<PropBroken>());
            Assert.Equal(Dash(new GameWorld(level), degreesAside: -45f).Path, flight.Path);
        }
    }

    // A crate whose near side lies behind that of a table: the table holds and keeps the dash off it, as a column does.
    [Theory]
    [InlineData(0.02f)]
    [InlineData(0.05f)]
    [InlineData(0.1f)]
    [InlineData(0.14f)]
    [InlineData(0.2f)]
    public void What_stands_behind_one_that_holds_is_not_hit(float behind)
    {
        for (var distance = 0.5f; distance < 1.5f; distance += 0.05f)
        {
            var table = Ahead(PropLibrary.Table, distance);
            var crate = new Prop(
                PropLibrary.SmallCrate, table.Ground.Max.X + PropLibrary.SmallCrate.Body.HalfSize.X + 0.01f,
                table.Ground.Min.Y + behind + PropLibrary.SmallCrate.Body.HalfSize.Y);
            var start = Start with { X = table.Ground.Max.X - 0.1f };

            var flight = Dash(WorldWith(Balance.Default, crate, table), start: start);

            Assert.Equal(table, Assert.Single(flight.Events.OfType<PropDamaged>()).Prop);
            Assert.Empty(flight.Events.OfType<PropBroken>());
        }
    }

    // One input after the other from where the player stands: a shot breaks the large crate, the small one falls ahead into
    // the corridor. The dash passes the spot it has just left and meets it where it comes down, still in the same dash.
    [Fact]
    public void A_crate_that_comes_down_ahead_of_the_running_dash_breaks_there()
    {
        const int DashAt = 30;
        var corridor = LevelParser.Parse("###\n#P#\n#.#\n#.#\n#.#\n#.#\n###");
        var stack = CrateOnCrate(3f, 6f);

        Flight Play(params Prop[] props) => ShotThenDash(
            new GameWorld(corridor.WithProps(props)), new Vector3(3f, 0f, 3f), stack[0], Vector3.UnitZ, DashAt, Vector3.UnitZ,
            tick => PlayerInput.None with { Jump = tick == DashAt - 2 });

        IsHitWhereItCameDown(Play(stack), stack[1], Play(stack[0]));
    }

    // Two stacks side by side: the shot takes the first one apart. From the floor beside them up over the crates and steeply
    // down: the small crate of the other stack stops the dash at the height of the one that is falling, breaks, and the
    // dash goes on - to where the falling one comes down.
    [Fact]
    public void A_dash_down_beside_the_old_place_of_a_falling_crate_breaks_it_where_it_comes_down()
    {
        const int DashAt = 34;
        var stack = CrateOnCrate(Start.X, 13f);
        var other = CrateOnCrate(Start.X, 13.72f);

        Flight Play(params Prop[] props) => ShotThenDash(
            WorldWith(Balance.Default, props), new Vector3(Start.X - 1.2f, 0f, 13.36f), stack[0], Vector3.UnitX, DashAt,
            new Vector3(0f, -MathF.Sqrt(3f), -1f),
            tick => (tick >= DashAt - 12 ? Forward : PlayerInput.None) with { Jump = tick == DashAt - 22 });

        var flight = Play([.. stack, .. other]);

        var hits = flight.Events.OfType<PropBroken>().Where(told => told.Weapon is null).Select(told => told.Prop).ToList();
        Assert.Equal(other[1], hits[0]);
        IsHitWhereItCameDown(flight, stack[1], Play([stack[0], .. other]));
    }

    private static Prop[] CrateOnCrate(float x, float z) =>
        [new(PropLibrary.LargeCrate, x, z), new(PropLibrary.SmallCrate, x, z, PropLibrary.LargeCrate.Body.Height)];

    // The upper crate landed beside its old place during the dash, the same dash broke it there, and nothing slowed it.
    private static void IsHitWhereItCameDown(Flight flight, Prop upper, Flight without)
    {
        var landed = Assert.Single(flight.Events.OfType<PropLanded>());
        Assert.True(Vector2.Distance(upper.Centre, landed.Prop.Centre) > 0.5f, $"Came down at {landed.Prop.Centre}, where it had stood.");
        Assert.True(flight.Events.IndexOf(landed) > flight.Events.FindIndex(told => told is PlayerDashed), "Came down before the dash.");
        var broken = Assert.Single(flight.Events.OfType<PropBroken>(), told => told.PropId == landed.PropId);
        Assert.Equal((landed.Prop, (WeaponKind?)null), (broken.Prop, broken.Weapon));
        Assert.Equal(without.Path, flight.Path);
    }

    // From the start: a shot at `target`, the look `across`, `before` until the dash along `way` with
    // forward held, and a second of rest. Nobody is put anywhere on the way.
    private static Flight ShotThenDash(
        GameWorld world, Vector3 start, Prop target, Vector3 across, int dashAt, Vector3 way, Func<int, PlayerInput> before)
    {
        var (player, path, events) = (world.Player, new List<Vector3>(), new List<GameEvent>());
        player.PlaceAt(start);
        PhotoStudio.Face(player, new Vector3(target.Centre.X, target.Top / 2f, target.Centre.Y));
        for (var tick = 0; tick < dashAt + DashTicks + Second; tick++)
        {
            if (tick == 1)
            {
                PhotoStudio.Face(player, player.EyePosition + across);
            }

            if (tick == dashAt)
            {
                PhotoStudio.Face(player, player.EyePosition + way);
            }

            world.Tick(tick == 0 ? PlayerInput.None with { Shoot = true }
                : tick < dashAt ? before(tick)
                : tick == dashAt ? ForwardDash
                : tick < dashAt + DashTicks ? Forward
                : PlayerInput.None);
            path.Add(player.Position);
            events.AddRange(world.Events);
        }

        Assert.Single(events.OfType<PlayerDashed>());
        return new Flight(path, events);
    }

    // Issue #334: a crossbow skeleton right beside the crate or behind it feels nothing of the dash that breaks it, and is
    // in the way of the dash no more and no less than without the crate.
    [Theory]
    [InlineData(1.2f, 1.4f)]
    [InlineData(0f, 2.4f)]
    public void A_crossbow_skeleton_beside_the_crate_is_left_alone(float aside, float ahead)
    {
        var crate = Ahead(PropLibrary.LargeCrate, 1f);
        var hall = Hall.WithEnemies([], [], null, null, [(8, 8)]);
        var world = new GameWorld(hall.WithProps([crate]), balance: Balance.Default);
        var twin = new GameWorld(hall, balance: Balance.Default);
        var broken = new List<PropBroken>();
        foreach (var each in new[] { world, twin })
        {
            each.Player.PlaceAt(Start);
            each.CrossbowSkeletons[0].PlaceAt(Start + new Vector3(aside, 0f, ahead));
        }

        for (var tick = 0; tick < DashTicks + 2; tick++)
        {
            var press = tick switch { 0 => PlayerInput.None with { Jump = true }, 1 => PlayerInput.None, 2 => ForwardDash, _ => Forward };
            var skeleton = world.CrossbowSkeletons[0];
            var (before, health) = (skeleton.Position, skeleton.Health);
            world.Tick(press);
            twin.Tick(press);
            broken.AddRange(world.Events.OfType<PropBroken>());
            Assert.Equal(twin.Player.Position, world.Player.Position);
            Assert.Equal(health, skeleton.Health);
            Assert.False(skeleton.Stagger.IsActive);

            // It walks around a crate that stands, so the twin says nothing about its place - but no push is this slow.
            var ownStep = Balance.Default.CrossbowSkeleton.EvadeSpeed / Second;
            Assert.InRange(Vector3.Distance(before, skeleton.Position), 0f, ownStep + 0.001f);
            Assert.DoesNotContain(world.Events, told => told is CrossbowSkeletonHit);
        }

        Assert.Equal((crate, (WeaponKind?)null), (Assert.Single(broken).Prop, broken[0].Weapon));
        Assert.Equal(aside > 0f, world.Player.Position.Z > Start.Z + ahead);     // past the one beside, not through the one behind
    }

    [Fact]
    public void The_break_is_told_after_the_dash_and_gives_the_silver()
    {
        var sure = Balance.Default with { Props = Balance.Default.Props with { SilverChances = TestKit.SilverChanceOfEveryKind(1f) } };
        var world = WorldWith(sure, Ahead(PropLibrary.Barrel, BodySizes.Player.Radius + 0.01f));

        var events = Dash(world).Events;

        var dashed = events.FindIndex(told => told is PlayerDashed);
        Assert.InRange(events.FindIndex(told => told is PropBroken), dashed + 1, dashed + 3);
        Assert.Single(events.OfType<SilverDropped>());
    }

    [Theory]
    [InlineData("barrel")]
    [InlineData("urn")]
    [InlineData("chair")]
    public void A_dash_gets_the_same_silver_out_of_a_prop_as_a_blow(string name)
    {
        // Amounts far apart, so a shifted draw shows (issue #1814).
        var luck = Balance.Default with
        {
            Props = Balance.Default.Props with { SilverChances = TestKit.SilverChanceOfEveryKind(1f), SilverMin = 1, SilverMax = 1000 },
        };
        var prop = Ahead(Kind(name), 1f);
        var (byDash, byBlow) = (WorldWith(luck, prop), WorldWith(luck, prop));
        byBlow.Player.PlaceAt(Start);
        PhotoStudio.Face(byBlow.Player, new Vector3(prop.Centre.X, prop.Top / 2f, prop.Centre.Y));

        var dashed = Assert.Single(Dash(byDash).Events.OfType<SilverDropped>());
        var blow = TestKit.Run(byBlow, PlayerInput.None with { Melee = true }, 1);
        blow.AddRange(TestKit.Run(byBlow, PlayerInput.None, Second));

        Assert.Equal(Assert.Single(blow.OfType<SilverDropped>()).Amount, dashed.Amount);
    }

    [Theory]
    [InlineData("table", SoundKind.PropBreakSmallWood)]
    [InlineData("barrel", SoundKind.PropBreakLargeWood)]
    [InlineData("urn", SoundKind.PropBreakClay)]
    public void The_hit_is_heard_in_the_tick_of_the_dash_that_deals_it(string name, SoundKind expected)
    {
        var world = WorldWith(Balance.Default, Ahead(Kind(name), 1f));
        var cues = new SoundCues(1);
        var (hits, heard) = (new List<long>(), new List<long>());

        PathOf(world.Player, () => world.Player.Position, input =>
        {
            world.Tick(input);
            hits.AddRange(world.Events.Where(told => told is PropBroken or PropDamaged).Select(_ => world.Ticks));
            heard.AddRange(cues.For(world.Events, SoundPack.Pack1).Where(cue => cue.Kind == expected).Select(_ => world.Ticks));
        }, degreesUp: 0f, ticksInAir: 2, degreesAside: 0f, Start);

        Assert.Single(hits);
        Assert.Equal(hits, heard);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void The_balance_says_how_many_hits_a_dash_counts_as(int damage, int hits)
    {
        var file = BalanceFile.Parse($$"""{ "props": { "dashDamage": {{damage}} } }""");
        Assert.Empty(file.Warnings);
        var world = WorldWith(file.Balance, Ahead(PropLibrary.Table, 1f));

        Dash(world);

        Assert.Equal(hits, world.Props[0].Hits);
    }

    private static GameWorld WorldWith(Balance balance, params Prop[] props) => new(Hall.WithProps(props), balance: balance);

    // The step of #1709 across the hall: under a ceiling at 1.95 m the body fits on the floor, but not on the step. One of
    // cells has the open sky above it - such a cell stops nobody by itself, only the ceiling before it keeps the body off.
    private const float StepEdge = 10f;
    private const float StepRise = 0.25f;

    private static Level BeforeALowStep(bool stepIsSolid)
    {
        const float Underside = 1.95f;
        var level = Hall.WithCells(
            from x in Enumerable.Range(1, 11)
            from z in Enumerable.Range(1, 11)
            let isStep = !stepIsSolid && z * Level.CellSize >= StepEdge
            select (x, z, isStep ? new Cell(false, StepRise, Cell.DefaultCeilingHeight) : new Cell(false, 0f, Underside)));
        var step = new PropKind("step", "step", PropBody.Box(22f, 14f, StepRise), PropAlignment.Free, PropMaterial.Stone) { Breaks = false };
        return stepIsSolid ? level.WithProps([new Prop(step, 13f, StepEdge + 7f)]) : level;
    }

    private static PropKind Kind(string name) => PropLibrary.Kinds.Single(kind => kind.Name == name);

    // A prop of this kind on the way of the player, its near side `distance` m from the middle of their body.
    private static Prop Ahead(PropKind kind, float distance) => new(kind, Start.X, Start.Z + distance + kind.Body.HalfSize.Y);

    // From the start: jump on the spot, dash forward after `ticksInAir` ticks, and stand still for a second afterwards.
    private static Flight Dash(
        GameWorld world, float degreesUp = 0f, int ticksInAir = 2, float degreesAside = 0f, Vector3? start = null, Vector2? move = null)
    {
        var events = new List<GameEvent>();
        var path = PathOf(world.Player, () => world.Player.Position, input =>
        {
            world.Tick(input);
            events.AddRange(world.Events);
        }, degreesUp, ticksInAir, degreesAside, start ?? Start, move);
        Assert.Single(events.OfType<PlayerDashed>());
        return new Flight(path, events);
    }

    // The positions after every tick from the one that starts the dash. A second of rest comes first: a dash before is over.
    private static List<Vector3> PathOf(
        Player player, Func<Vector3> position, Action<PlayerInput> tick, float degreesUp, int ticksInAir, float degreesAside, Vector3 start,
        Vector2? move = null)
    {
        var going = PlayerInput.None with { Move = move ?? Forward.Move };
        player.PlaceAt(start);
        for (var i = 0; i < Second; i++)
        {
            tick(PlayerInput.None);
        }

        player.PlaceAt(start);
        player.Look(PlayerInput.None with { Look = new Vector2(degreesAside, -degreesUp) * (MathF.PI / 180f / ControlSettings.MouseSensitivity) });

        for (var i = 0; i < ticksInAir; i++)
        {
            tick(PlayerInput.None with { Jump = i == 0 });
        }

        var path = new List<Vector3>();
        for (var i = 0; i < DashTicks + Second; i++)
        {
            tick(i == 0 ? going with { Dash = true } : i < DashTicks ? going : PlayerInput.None);
            path.Add(position());
        }

        return path;
    }

    // One press on the ground, then forward for a second.
    private static Flight Press(GameWorld world, PlayerInput press)
    {
        var (path, events) = (new List<Vector3>(), new List<GameEvent>());
        for (var i = 0; i < Second; i++)
        {
            world.Tick(i == 0 ? press : Forward);
            events.AddRange(world.Events);
            path.Add(world.Player.Position);
        }

        return new Flight(path, events);
    }
}
