using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.GhoulLeapTests;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The way of the ghoul's leap (issue #1581) tick by tick: how far it gets in each part of it, and what a push, a chill, a stop and somebody in
/// its way do to that. The hall lies two metres up, so that nothing holds only at height zero.
/// </summary>
public class GhoulLeapCourseTests
{
    private const float FloorAt = 2f;
    private const float Dt = SimulationClock.SecondsPerTick;
    private const int Middle = 8;

    /// <summary>A tick in the announcement, the landing and the bow back: there it is on the floor.</summary>
    public static TheoryData<int> OnTheFloor => [20, 75, 97];

    private static (GameWorld World, Ghoul Ghoul) Hall(Func<int, int, float>? ceiling = null, int row = 12)
    {
        var level = Arena(row: row).World.Level;
        var cells = from x in Enumerable.Range(0, level.Width)
                    from z in Enumerable.Range(0, level.Depth)
                    select (x, z, new Cell(false, FloorAt, FloorAt + (ceiling?.Invoke(x, z) ?? 6f)));
        var world = new GameWorld(level.WithCells(cells), 1, Leaping);
        Assert.Equal(FloorAt, world.Player.Position.Y, 3);
        return (world, world.Ghouls.Single());
    }

    private static (GameWorld World, Ghoul Ghoul) At(int tick)
    {
        var (world, ghoul) = Hall();
        ToTick(world, ghoul, tick);
        return (world, ghoul);
    }

    private static float YawOf(Vector3 way) => MathF.Atan2(way.X, way.Z);

    private static float Between(float a, float b) => MathF.IEEERemainder(a - b, MathF.Tau);

    private static float Moved(GameWorld world, Ghoul ghoul)
    {
        var before = ghoul.Position;
        Tick(world, ghoul);
        return FlatDistance(before, ghoul.Position);
    }

    // ---- Undisturbed ---------------------------------------------------------------------------------------------------

    [Fact]
    public void In_every_part_of_the_leap_it_gets_as_far_as_its_movement_says()
    {
        var (world, ghoul) = At(0);
        var leap = ghoul.Leap!;
        var crawl = Leaping.Ghoul.Speed;
        var line = GhoulLeap.LinePast(ghoul.Position, world.Player.Position, leap.IsMirrored)!.Value.Yaw;
        var turned = Between(YawOf(ghoul.Facing), line);
        Assert.True(MathF.Abs(turned) > 0.05f, "It faced its line already: nothing was tested.");
        var flight = 0f;
        for (var i = 0; ghoul.State == GhoulState.Leaping; i++)
        {
            Assert.True(i < 300, "The leap has no end.");
            var (before, stride) = (ghoul.Position, leap.Stride);
            var events = Tick(world, ghoul);
            var moved = FlatDistance(before, ghoul.Position);
            Assert.All(events.Where(e => e is GhoulLeapt or GhoulStruck or GhoulLeapLanded), e => Assert.Equal(ghoul.Position, e.Place!.Value));
            if (leap.Ticks < GhoulLeapMotion.TakesOffAt)
            {
                Assert.Equal(float.Lerp(GhoulLeapMotion.NearSteps[leap.Ticks], GhoulLeapMotion.FarSteps[leap.Ticks], leap.Far), moved, 0.002f);
                line = GhoulLeap.LinePast(before, world.Player.Position, leap.IsMirrored)!.Value.Yaw;
                Assert.Equal(turned * GhoulLeapMotion.TurnLeft[leap.Ticks], Between(YawOf(ghoul.Facing), line), 0.002f);
                Assert.Equal(0f, leap.Rise);
                Assert.Equal(GhoulLeapMotion.StrikesAt - leap.Ticks, leap.TicksToStrike);
            }
            else if (leap.Ticks == GhoulLeapMotion.TakesOffAt + 1)
            {
                flight = moved;
            }
            else if (leap.Ticks is > GhoulLeapMotion.TakesOffAt and < GhoulLeapMotion.StrikesAt)
            {
                Assert.Equal(flight, moved, 0.002f);
                Assert.Equal(FloorAt + leap.Rise, ghoul.Position.Y, 0.002f);
            }
            else if (leap.Ticks is > GhoulLeapMotion.LandsAt and <= GhoulLeapMotion.EndsAt)
            {
                // It has hit: that takes some of its speed, and what the flight gave it runs out.
                Assert.True(leap.HasHit);
                var run = (crawl * Dt) + ((flight - (crawl * Dt)) * GhoulLeapMotion.Carry[leap.Ticks - GhoulLeapMotion.LandsAt]);
                Assert.Equal(run * GhoulLeapMotion.PaceAfterHit[leap.Ticks - GhoulLeapMotion.StrikesAt], moved, 0.002f);
                Assert.Equal(MathF.Max(moved / GhoulLeapMotion.StrideAfterLanding, crawl * Dt / GhoulCrawlTable.StrideMetres), leap.Stride - stride, 0.002f);
            }
            else if (leap.Ticks > GhoulLeapMotion.EndsAt && FlatDistance(ghoul.Position, world.Player.Position) > 1f)
            {
                Assert.Equal(crawl * Dt, moved, 0.002f);
                Assert.Equal(moved / GhoulCrawlTable.StrideMetres, leap.Stride - stride, 0.002f);
            }

            if (leap.Ticks >= GhoulLeapMotion.StrikesAt)
            {
                Assert.False(leap.IsAnnounced);
                Assert.Equal(0, leap.TicksToStrike);
            }
        }

        // It has bowed back to where the player stands.
        Assert.True(MathF.Abs(Between(YawOf(ghoul.Facing), YawOf(world.Player.Position - ghoul.Position))) < 0.2f, "It faces another way.");
    }

    [Fact]
    public void Having_missed_it_runs_out_without_losing_speed()
    {
        var (world, ghoul) = At(GhoulLeapMotion.TakesOffAt);
        var flight = Moved(world, ghoul);
        RunTo(world, ghoul, () => ghoul.Leap!.Ticks == GhoulLeapMotion.StrikesAt - 1, new Vector2(1f, 0f));
        for (var tick = GhoulLeapMotion.StrikesAt; tick <= GhoulLeapMotion.LandsAt; tick++)
        {
            Assert.Equal(flight, Moved(world, ghoul), 0.002f);
        }

        Assert.False(ghoul.Leap!.HasHit);
        var crawl = Leaping.Ghoul.Speed * Dt;
        for (var after = 1; after <= GhoulLeapMotion.EndsAt - GhoulLeapMotion.LandsAt; after++)
        {
            Assert.Equal(crawl + ((flight - crawl) * GhoulLeapMotion.Carry[after]), Moved(world, ghoul), 0.002f);
        }
    }

    [Fact]
    public void Before_its_first_leap_nothing_is_announced()
    {
        var (world, ghoul) = Hall();
        Tick(world, ghoul);
        Assert.False(ghoul.Leap!.IsAnnounced);
        Assert.Equal(0, ghoul.Leap.TicksToStrike);
        Assert.False(((IEnemy)ghoul).BreakOffAttack([]));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(65, true)]
    [InlineData(66, false)]
    [InlineData(80, false)]
    public void Only_until_it_strikes_an_attack_is_broken_off(int tick, bool announced)
    {
        var (_, ghoul) = At(tick);
        var events = new List<GameEvent>();
        Assert.Equal(announced, ((IEnemy)ghoul).BreakOffAttack(events));
        Assert.Equal(announced ? [ghoul.Position] : [], events.OfType<GhoulLeapBrokenOff>().Select(e => e.Place!.Value));
        Assert.False(((IEnemy)ghoul).BreakOffAttack(events));
    }

    // ---- Its measures -------------------------------------------------------------------------------------------------

    [Fact]
    public void It_lands_beside_its_prey_an_arm_away_on_the_side_of_its_stride()
    {
        var sides = new HashSet<bool>();
        for (var row = 11; row <= 14; row++)
        {
            for (var seed = 1; seed <= 4; seed++)
            {
                var (world, ghoul) = Arena(seed: seed, row: row);
                RunTo(world, ghoul, () => ghoul.Leap!.Phase == GhoulLeapPhase.Landing);
                var beside = world.Player.Position - ghoul.Position;
                var right = Vector3.Cross(ghoul.Facing, Vector3.UnitY);
                var side = ghoul.Leap!.IsMirrored ? -1f : 1f;
                Assert.Equal(side * GhoulLeapMotion.PassesAt, Vector3.Dot(beside, right), 0.02f);

                // The picture goes on in its stride where the leap lands in it.
                var phase = GhoulLeapMotion.LandsInPhase + (ghoul.Leap.IsMirrored ? 0.5f : 0f);
                Assert.Equal(phase, ghoul.Leap.Stride - MathF.Floor(ghoul.Leap.Stride), 0.001f);
                sides.Add(ghoul.Leap.IsMirrored);
            }
        }

        Assert.Equal(2, sides.Count);
    }

    [Fact]
    public void Whom_it_already_touches_it_cannot_pass()
    {
        var aim = new Vector3(3f, FloorAt, 4f);
        Vector3 From(float distance) => aim + new Vector3(0f, 1f, distance);
        Assert.Null(GhoulLeap.LinePast(aim, aim, false));
        Assert.Null(GhoulLeap.LinePast(From(GhoulLeapMotion.PassesAt), aim, false));
        Assert.Null(GhoulLeap.LinePast(From(GhoulLeapMotion.PassesAt + 0.005f), aim, true));
        foreach (var distance in new[] { GhoulLeapMotion.PassesAt + 0.02f, 2f, 5f })
        {
            foreach (var mirrored in new[] { false, true })
            {
                // From the end of the line it is an arm to the aim, at a right angle to the line.
                var line = GhoulLeap.LinePast(From(distance), aim, mirrored)!.Value;
                var way = new Vector3(MathF.Sin(line.Yaw), 0f, MathF.Cos(line.Yaw));
                var rest = (aim - (From(distance) + (way * line.Length))) with { Y = 0f };
                Assert.Equal(GhoulLeapMotion.PassesAt, rest.Length(), 0.001f);
                Assert.Equal(0f, Vector3.Dot(rest, way), 0.001f);
                Assert.Equal(mirrored ? -1f : 1f, MathF.Sign(Vector3.Dot(rest, Vector3.Cross(way, Vector3.UnitY))));
            }
        }
    }

    [Fact]
    public void How_far_it_comes_before_and_after_the_flight_is_known_beforehand()
    {
        // It gathers itself, but never goes backwards.
        float Way(float far) => GhoulLeapMotion.NearSteps.Zip(GhoulLeapMotion.FarSteps, (near, farther) => MathF.Max(0f, float.Lerp(near, farther, far))).Sum();
        foreach (var far in new[] { 0f, 0.5f, 1f })
        {
            Assert.Equal(Way(far), GhoulLeap.Approach(float.Lerp(GhoulLeapMotion.Near, GhoulLeapMotion.Far, far)), 0.0005f);
        }

        // At the speed of its crawl it runs on for as many ticks as there are; what the flight gives beyond that runs out.
        const float Crawl = 5f;
        var ticks = GhoulLeapMotion.Carry.Length - 1;
        Assert.Equal(Crawl * ticks * Dt, GhoulLeap.RunOut(Crawl, Crawl), 0.001f);
        Assert.Equal(((Crawl * ticks) + (3f * GhoulLeapMotion.Carry.Skip(1).Sum())) * Dt, GhoulLeap.RunOut(Crawl + 3f, Crawl), 0.001f);
    }

    [Fact]
    public void It_leaps_from_the_least_to_the_most_distance_and_flight_and_no_farther()
    {
        var values = Leaping.GhoulLeap;
        var leap = new GhoulLeap(values, 1);
        Assert.True(leap.Wants(values.MinDistance));
        Assert.True(leap.Wants(values.MaxDistance));
        Assert.False(leap.Wants(values.MinDistance - 0.01f));
        Assert.False(leap.Wants(values.MaxDistance + 0.01f));
        Assert.True(leap.CanFly(values.MinFlight));
        Assert.True(leap.CanFly(values.MaxFlight));
        Assert.False(leap.CanFly(values.MinFlight - 0.01f));
        Assert.False(leap.CanFly(values.MaxFlight + 0.01f));
        leap.Announce(GhoulLeapMotion.Near, 0f);
        Assert.Equal(0f, leap.Far);
        leap.Announce(GhoulLeapMotion.Far, 0f);
        Assert.Equal(1f, leap.Far);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void It_bows_back_softly_to_either_side(float side)
    {
        var leap = new GhoulLeap(Leaping.GhoulLeap, 1);
        const float Most = GhoulLeap.MostTurn;
        for (var tick = 1; tick <= 15; tick++)
        {
            Assert.Equal(side * Most * MathF.Min(1f, tick / 10f), leap.Turn(side * 3f), 0.0001f);
        }

        // Nearly round it turns ever less, by a tenth of the most a tick, down to a share of what is left.
        Assert.Equal(side * Most * 0.9f, leap.Turn(side * 0.1f), 0.0001f);
        for (var tick = 0; tick < 10; tick++)
        {
            leap.Turn(side * 0.1f);
        }

        Assert.Equal(side * 0.012f, leap.Turn(side * 0.1f), 0.0001f);
    }

    [Fact]
    public void It_has_turned_back_when_it_faces_its_way_or_has_bowed_for_long_enough()
    {
        const float Degree = MathF.PI / 180f;
        var leap = new GhoulLeap(Leaping.GhoulLeap, 1);
        Assert.True(leap.HasTurnedBack(2.9f * Degree));
        Assert.True(leap.HasTurnedBack(-2.9f * Degree));
        Assert.False(leap.HasTurnedBack(3.1f * Degree));
        Assert.False(leap.HasTurnedBack(-3.1f * Degree));
        for (var tick = 0; tick < GhoulLeapMotion.EndsAt + 75; tick++)
        {
            leap.Step();
        }

        Assert.False(leap.HasTurnedBack(1f));
        leap.Step();
        Assert.True(leap.HasTurnedBack(1f));
    }

    [Fact]
    public void It_may_leap_only_as_it_sets_down_a_hand()
    {
        var leap = new GhoulLeap(Leaping.GhoulLeap, 1);
        var times = 0;
        for (var i = 0; i < 300; i++)
        {
            var before = leap.Stride;
            var may = leap.Moves(5f);
            bool Between(float phase) => Enumerable.Range(0, 20).Any(whole => before < whole + phase && whole + phase <= leap.Stride);
            Assert.Equal(Between(GhoulLeapMotion.StartsInPhase) || Between(GhoulLeapMotion.StartsInPhase + 0.5f), may);
            times += may ? 1 : 0;
        }

        Assert.True(times > 5, "It hardly moved: nothing was tested.");
    }

    [Fact]
    public void The_next_leap_begins_afresh_and_out_of_the_stride_it_is_in()
    {
        var (world, ghoul) = At(GhoulLeapMotion.StrikesAt);
        var leap = ghoul.Leap!;
        Assert.True(leap.HasHit);
        for (var half = 0; half < 4; half++)
        {
            // On in its crawl, by turns until just after the one hand and just after the other.
            leap.End();
            for (var i = 0; leap.WouldBeMirrored != (half % 2 != 0); i++)
            {
                Assert.True(i < 1000, "It never sets down the other hand.");
                leap.Moves(1f);
            }

            var (stride, mirrored) = (leap.Stride, leap.WouldBeMirrored);
            leap.Announce(5f, 0f);
            Assert.InRange(stride - leap.Stride, -0.0001f, 0.5f);
            Assert.Equal(mirrored, leap.IsMirrored);
            Assert.False(leap.HasHit);
            Assert.False(leap.IsFalling);
            leap.End();
        }

        Assert.True(world.Player.Health > 0);
    }

    // ---- Room above and beside it --------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0.25f, false)]
    [InlineData(0.45f, true)]
    public void It_leaps_only_under_a_ceiling_as_high_as_its_flight(float above, bool leaps)
    {
        // Low is the ceiling only between the two: the player stands upright.
        var height = Hall().Ghoul.Body.Height;
        var (world, ghoul) = Hall((_, z) => z is > Middle + 1 and < Middle + 4 ? height + above : 6f, row: 13);
        var events = new List<GameEvent>();
        for (var i = 0; i < 4 * SimulationClock.TicksPerSecond; i++)
        {
            events.AddRange(Tick(world, ghoul));
        }

        Assert.Equal(leaps, events.Any(e => e is GhoulLeapt));
    }

    [Fact]
    public void At_somebody_high_above_it_it_does_not_leap()
    {
        var (world, ghoul) = Hall();
        var start = world.Player.Position;
        for (var i = 0; i < 6 * SimulationClock.TicksPerSecond; i++)
        {
            world.Player.PlaceAt(start + new Vector3(0f, 1.5f, 0f));
            Assert.DoesNotContain(Tick(world, ghoul), e => e is GhoulLeapAnnounced);
        }
    }

    [Fact]
    public void Over_whoever_has_got_out_of_its_height_the_claw_passes()
    {
        var height = Hall().Ghoul.Body.Height;
        foreach (var (up, hit) in new[] { (0f, true), (height - 0.04f, true), (height + 0.04f, false) })
        {
            var (world, ghoul) = At(GhoulLeapMotion.StrikesAt - 1);
            world.Player.PlaceAt(world.Player.Position + new Vector3(0f, up, 0f));
            Assert.Equal(hit, Assert.Single(Tick(world, ghoul).OfType<GhoulStruck>()).Hit);
        }
    }

    // ---- Disturbed -----------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(20)]
    [InlineData(50)]
    [InlineData(75)]
    [InlineData(97)]
    public void A_push_moves_it_on_its_way_but_does_not_end_the_leap(int tick)
    {
        var (world, ghoul) = At(tick);
        var twin = At(tick);
        var push = Vector3.Normalize((ghoul.Position - world.Player.Position) with { Y = 0f });
        Assert.True(ghoul.Knockback.Start(push, 1f, 0.2f));
        var events = new List<GameEvent>();
        for (var i = 0; i < 6; i++)
        {
            events.AddRange(Tick(world, ghoul));
            Tick(twin.World, twin.Ghoul);
        }

        Assert.Equal(twin.Ghoul.Leap!.Phase, ghoul.Leap!.Phase);
        Assert.Equal(GhoulState.Leaping, ghoul.State);
        Assert.DoesNotContain(events, e => e is GhoulLeapBrokenOff);
        Assert.True(Vector3.Dot(ghoul.Position - twin.Ghoul.Position, push) > 0.3f, "The push did not move it that way.");
    }

    [Theory]
    [MemberData(nameof(OnTheFloor))]
    public void Chilled_it_gets_less_far_on_the_floor(int tick)
    {
        var (world, ghoul) = At(tick);
        var twin = At(tick);
        Assert.True(world.ApplyStatus(ghoul, StatusKind.GraveChill, world.Player));
        var (chilled, warm) = (Moved(world, ghoul), Moved(twin.World, twin.Ghoul));
        Assert.True(chilled < warm * 0.95f, $"{chilled} m chilled, {warm} m warm.");
    }

    // A stagger or a stun on the floor: it is not nailed down from one tick to the next, but does not go on with the leap either.
    [Theory]
    [MemberData(nameof(OnTheFloor))]
    public void Stopped_on_the_floor_it_comes_to_rest_within_a_few_ticks(int tick)
    {
        var (world, ghoul) = At(tick - 1);
        var last = Moved(world, ghoul);
        ghoul.Stagger.Start(Reeling, 0);
        var facing = ghoul.Facing;
        for (var i = 0; i < 4; i++)
        {
            var moved = Moved(world, ghoul);
            Assert.InRange(moved, last * 0.5f, last * 1.01f);
            Assert.Equal(facing, ghoul.Facing);
            last = moved;
        }

        RunTicks(world, PlayerInput.None, 20);
        Assert.Equal(0f, Moved(world, ghoul), 3);
    }

    // Countered while it still runs up: until the weapon arrives it runs out, too.
    [Fact]
    public void Held_on_the_floor_it_comes_to_rest_as_softly()
    {
        var (world, ghoul) = At(9);
        var last = Moved(world, ghoul);
        ((IEnemy)ghoul).BreakOffAttack([]);
        ghoul.Knockback.Hold(4);
        for (var i = 0; i < 3; i++)
        {
            var moved = Moved(world, ghoul);
            Assert.InRange(moved, last * 0.5f, last * 1.01f);
            last = moved;
        }
    }

    [Fact]
    public void It_bows_back_onto_the_way_round_a_wall()
    {
        // The player is behind a wall by now; the way to them leads round its end, back where the ghoul came from.
        var level = Arena(cell: (x, z) => x == 4 && z <= 13 ? '#' : '.').World.Level;
        var world = new GameWorld(level, 1, Leaping);
        var ghoul = world.Ghouls.Single();
        ToTick(world, ghoul, GhoulLeapMotion.EndsAt);
        world.Player.PlaceAt(ghoul.Position with { X = 5f });
        RunTo(world, ghoul, () => ghoul.State != GhoulState.Leaping);
        Assert.True(ghoul.Facing.Z > 0.7f, $"It faces the wall: {ghoul.Facing}.");
    }

    [Fact]
    public void Killed_as_it_lands_it_slides_on_and_killed_in_its_crawl_it_lies_where_it_was()
    {
        var (world, ghoul) = At(GhoulLeapMotion.LandsAt + 1);
        var last = Moved(world, ghoul);
        ghoul.TakeDamage(10_000_000, []);
        Assert.InRange(Moved(world, ghoul), last * 0.5f, last * 1.01f);

        (world, ghoul) = Hall();
        RunTicks(world, PlayerInput.None, 5);
        Assert.True(Moved(world, ghoul) > 0.01f, "It did not crawl: nothing was tested.");
        Assert.Equal(GhoulState.Chasing, ghoul.State);
        ghoul.TakeDamage(10_000_000, []);
        Assert.Equal(0f, Moved(world, ghoul), 4);
    }

    [Fact]
    public void Killed_while_it_announces_the_leap_that_is_told_once()
    {
        var (world, ghoul) = At(20);
        ghoul.TakeDamage(10_000_000, []);
        var place = ghoul.Position;
        var events = new List<GameEvent>();
        for (var i = 0; i < 30; i++)
        {
            events.AddRange(Tick(world, ghoul));
        }

        var told = Assert.Single(events.OfType<GhoulLeapBrokenOff>());
        Assert.Equal((ghoul.Id, place), (told.GhoulId, told.Place!.Value));
    }

    [Fact]
    public void If_its_prey_dies_it_does_not_take_off_but_ends_a_leap_it_has_landed_from()
    {
        var (world, ghoul) = At(20);
        world.Player.TakeDamage(10_000_000, []);
        Assert.True(world.Player.IsDead);
        var events = new List<GameEvent>();
        ghoul.Act(world.Level, world.Players, [], events);
        Assert.Single(events.OfType<GhoulLeapBrokenOff>());
        Assert.NotEqual(GhoulState.Leaping, ghoul.State);

        (world, ghoul) = At(GhoulLeapMotion.LandsAt + 1);
        world.Player.TakeDamage(10_000_000, []);
        ghoul.Act(world.Level, world.Players, [], events);
        Assert.Equal(GhoulLeapPhase.Landing, ghoul.Leap!.Phase);
        Assert.Equal(GhoulState.Leaping, ghoul.State);
    }

    // Something else kills its prey while it is in the air: it flies on, but there is nobody left to hit.
    [Fact]
    public void Its_claw_does_not_hit_a_prey_that_died_during_the_flight()
    {
        foreach (var dies in new[] { false, true })
        {
            var (world, ghoul) = At(GhoulLeapMotion.TakesOffAt + 5);
            if (dies)
            {
                world.Player.TakeDamage(10_000_000, []);
            }

            var events = new List<GameEvent>();
            for (var i = 0; i < GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt - 5; i++)
            {
                ghoul.Act(world.Level, world.Players, [], events);
            }

            Assert.Equal(!dies, Assert.Single(events.OfType<GhoulStruck>()).Hit);
            Assert.Equal(!dies, ghoul.Leap!.HasHit);
            Assert.Single(events.OfType<GhoulLeapLanded>());
        }
    }

    // ---- Somebody in its way ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(GhoulLeapMotion.TakesOffAt + 5, 0f)]
    [InlineData(GhoulLeapMotion.TakesOffAt + 5, 25f)]
    [InlineData(GhoulLeapMotion.LandsAt - 1, 0f)]
    public void In_the_air_it_drops_before_whoever_has_stepped_into_its_way(int tick, float aside)
    {
        const float Wide = 0.9f;
        var (world, ghoul) = At(tick);
        var body = ghoul.Body;
        var way = Vector3.Transform(ghoul.Facing, Matrix4x4.CreateRotationY(aside * MathF.PI / 180f));
        var blocker = new CylinderBody(body.Position + (way * (body.Radius + Wide + 0.01f)), Wide, 3f);
        var events = new List<GameEvent>();
        ghoul.Act(world.Level, world.Players, [world.Player.Body, blocker], events);
        Assert.Equal(GhoulState.Chasing, ghoul.State);
        for (var i = 0; i < 40; i++)
        {
            Assert.True(FlatDistance(ghoul.Position, blocker.Position) > body.Radius + Wide - 0.01f, "It got into them.");
            ghoul.Tick(events);
            ghoul.Act(world.Level, world.Players, [world.Player.Body, blocker], events);
        }

        Assert.Equal(tick < GhoulLeapMotion.StrikesAt ? 1 : 0, events.Count(e => e is GhoulLeapBrokenOff));   // no strike is off with it any more
        Assert.DoesNotContain(events, e => e is GhoulStruck { InLeap: true } or GhoulLeapLanded);
        Assert.Equal(FloorAt, ghoul.Position.Y, 3);
    }

    // The player steps in front of it in the air: that is no obstacle, there it strikes.
    [Fact]
    public void A_player_who_steps_into_its_way_does_not_end_the_leap()
    {
        var (world, ghoul) = At(GhoulLeapMotion.StrikesAt - 8);
        world.Player.PlaceAt((ghoul.Position + (ghoul.Facing * 0.8f)) with { Y = FloorAt });
        var events = new List<GameEvent>();
        for (var i = 0; i < 8; i++)
        {
            events.AddRange(Tick(world, ghoul));
            Assert.True(FlatDistance(ghoul.Position, world.Player.Position) > ghoul.Body.Radius + 0.2f, "It flies through the player.");
        }

        Assert.DoesNotContain(events, e => e is GhoulLeapBrokenOff);
        Assert.True(Assert.Single(events.OfType<GhoulStruck>()).InLeap);
    }

    [Fact]
    public void Only_countered_in_the_air_it_awaits_the_blow_there()
    {
        var (_, ghoul) = At(20);
        ghoul.Knockback.Hold(5);
        Assert.False(ghoul.AwaitsBlowInTheAir);
        (_, ghoul) = At(50);
        Assert.False(ghoul.AwaitsBlowInTheAir);
        ((IEnemy)ghoul).BreakOffAttack([]);
        ghoul.Knockback.Hold(5);
        Assert.True(ghoul.AwaitsBlowInTheAir);
    }
}
