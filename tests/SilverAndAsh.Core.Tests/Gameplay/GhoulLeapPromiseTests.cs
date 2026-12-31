using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.GhoulLeapTests;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// What a stronger ghoul announces it does (issue #1581): it gathers itself for a leap only if it will be able to take off when everybody walks
/// on as they do, and at a player who has got too far away or a little too near meanwhile it leaps all the same. The players run at full speed.
/// </summary>
public class GhoulLeapPromiseTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly GhoulLeapBalance Values = Leaping.GhoulLeap;

    // As often as it may, so that there is much to count.
    private static readonly Balance Again = Leaping with { GhoulLeap = Values with { Cooldown = 1f } };

    private static float Flight(GhoulLeap leap) =>
        leap.FlightSpeed * (GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt) * SimulationClock.SecondsPerTick;

    /// <summary>How the player runs, seen from where they look at the ghoul, by the tick.</summary>
    private static Vector2 Run(string how, int seed, int tick) => how switch
    {
        "aside" => new Vector2(tick / (3 * Second) % 2 == 0 ? 1f : -1f, 0f),
        "to and fro" => new Vector2(tick / Second % 2 == 0 ? 1f : -1f, tick / (Second / 2) % 2 == 0 ? 0f : -1f),
        "anywhere" => Anywhere(new Random((seed * 1000) + (tick / (Second / 2)))),
        _ => Vector2.Zero,
    };

    private static Vector2 Anywhere(Random random) => new(random.Next(-1, 2), random.Next(-1, 2));

    [Theory]
    [InlineData("aside")]
    [InlineData("to and fro")]
    [InlineData("anywhere")]
    [InlineData("not at all")]
    public void Of_ten_leaps_it_announces_at_a_running_player_it_does_at_least_seven(string how)
    {
        var (announced, leapt) = (0, 0);
        for (var seed = 1; seed <= 12; seed++)
        {
            var (world, ghoul) = Arena(Again, seed, row: 11 + (seed % 4));
            for (var tick = 0; tick < 20 * Second; tick++)
            {
                var events = Tick(world, ghoul, Run(how, seed, tick));
                announced += events.Count(e => e is GhoulLeapAnnounced);
                leapt += events.Count(e => e is GhoulLeapt);
            }
        }

        Assert.True(announced >= 10, $"Only {announced} announced: nothing was tested.");
        Assert.True(leapt >= 0.7f * announced, $"{leapt} leaps of {announced} announced.");
    }

    [Fact]
    public void At_a_player_who_runs_towards_it_it_announces_nothing()
    {
        // When it could take off they would be past each other. A player who stands there is announced a leap.
        foreach (var (runs, announces) in new[] { (true, false), (false, true) })
        {
            var (world, ghoul) = Arena(row: 13);
            var announced = false;
            for (var tick = 0; tick < 3 * Second && FlatDistance(ghoul.Position, world.Player.Position) > Values.MinDistance; tick++)
            {
                announced |= Tick(world, ghoul, runs ? new Vector2(0f, 1f) : Vector2.Zero).Any(e => e is GhoulLeapAnnounced);
            }

            Assert.Equal(announces, announced);
        }
    }

    [Fact]
    public void At_a_player_beyond_its_longest_flight_it_leaps_as_far_as_it_can_and_hits_nobody()
    {
        // The player runs away from it and stops at the take-off.
        var (world, ghoul) = Arena(row: 11);
        ToTick(world, ghoul, 1);
        RunTo(world, ghoul, () => ghoul.Leap!.Phase == GhoulLeapPhase.Flying, new Vector2(0f, -1f));
        var (from, aim) = (ghoul.Position, ghoul.Leap!.Aim);
        Assert.Equal(world.Player.Position, aim);
        Assert.True(FlatDistance(from, aim) > Values.MaxFlight + 0.5f, "They were near enough: nothing was tested.");
        Assert.True(ghoul.Leap.FallsShort);
        Assert.Equal(Values.MaxFlight, Flight(ghoul.Leap), 0.001f);

        // Even who comes back into the circle of the claw meanwhile is not hit.
        RunTo(world, ghoul, () => ghoul.Leap.Ticks == GhoulLeapMotion.StrikesAt - 1);
        world.Player.PlaceAt(aim);
        Assert.False(Assert.Single(Tick(world, ghoul).OfType<GhoulStruck>()).Hit);
        RunTo(world, ghoul, () => ghoul.Leap.Phase == GhoulLeapPhase.Landing);
        Assert.Equal(Values.MaxFlight, FlatDistance(from, ghoul.Position), 0.05f);
        Assert.True(Vector3.Dot(aim - ghoul.Position, ghoul.Facing) > 0.3f, "It did not land before them.");
    }

    [Fact]
    public void At_a_player_who_has_come_a_little_too_near_it_leaps_its_shortest_flight_and_hits()
    {
        // The player takes a few steps towards it while it announces the leap, then stops.
        var tested = 0;
        for (var steps = 10; steps < 40; steps++)
        {
            var (world, ghoul) = Arena(Leaping with { GhoulLeap = Values with { MaxDistance = 4.6f } }, row: 11);
            ToTick(world, ghoul, 0);
            RunTo(world, ghoul, () => ghoul.Leap!.Ticks >= steps, new Vector2(0f, 1f));
            var at = Vector3.Zero;
            var events = RunTo(world, ghoul, () =>
            {
                at = ghoul.Leap!.Phase == GhoulLeapPhase.Announcing ? ghoul.Position : at;
                return ghoul.State != GhoulState.Leaping || ghoul.Leap.Phase == GhoulLeapPhase.Flying;
            });
            if (events.OfType<GhoulLeapt>().SingleOrDefault() is not { } leapt
                || GhoulLeap.LinePast(leapt.Place!.Value, leapt.Aim, false)!.Value.Length >= Values.MinFlight)
            {
                continue;
            }

            tested++;
            Assert.Equal(Values.MinFlight, Flight(ghoul.Leap!), 0.001f);
            Assert.False(ghoul.Leap!.FallsShort);
            Assert.True(Assert.Single(RunTo(world, ghoul, () => world.Events.Any(e => e is GhoulStruck)).OfType<GhoulStruck>()).Hit);
        }

        Assert.True(tested > 0, "They never came near enough: nothing was tested.");
    }

    [Fact]
    public void Between_pillars_it_can_mostly_take_off_too_if_the_player_stops_after_the_announcement()
    {
        var (announced, leapt) = (0, 0);
        for (var seed = 1; seed <= 150; seed++)
        {
            var random = new Random(seed);
            var pillars = Enumerable.Range(0, 24).Select(_ => (random.Next(1, 16), random.Next(1, 16))).ToHashSet();
            var (world, ghoul) = Arena(Again, seed, row: 11 + (seed % 4), (x, z) => pillars.Contains((x, z)) && z != 11 + (seed % 4) ? '#' : '.');
            for (var tick = 0; tick < 8 * Second; tick++)
            {
                var stops = ghoul is { State: GhoulState.Leaping, Leap.Phase: GhoulLeapPhase.Announcing };
                var events = Tick(world, ghoul, stops ? Vector2.Zero : Run("aside", seed, tick));
                announced += events.Count(e => e is GhoulLeapAnnounced);
                leapt += events.Count(e => e is GhoulLeapt);
            }
        }

        Assert.True(leapt >= 0.9f * announced, $"{leapt} leaps of {announced} announced.");
    }

    [Fact]
    public void How_far_it_flies_at_whom()
    {
        var leap = new GhoulLeap(Values, 1);
        foreach (var (level, flight) in new[]
                 {
                     (Values.MinFlight, Values.MinFlight), (3f, 3f), (Values.MaxFlight, Values.MaxFlight), (Values.MaxFlight + 3f, Values.MaxFlight),
                     (Values.MinFlight - 0.01f, Values.MinFlight), (Values.MinFlight - 0.69f, Values.MinFlight),
                 })
        {
            Assert.Equal(flight, leap.Reach(level));
            Assert.True(leap.CanFly(leap.Reach(level)));
        }

        // Nearer than that its claw would strike behind them.
        Assert.False(leap.CanFly(leap.Reach(Values.MinFlight - 0.71f)));
    }

    [Fact]
    public void Others_who_would_get_into_its_way_meanwhile_keep_it_from_announcing()
    {
        // Several run up to a player who stands still: whoever leaps must not find another one before the take-off in its way.
        var (announced, leapt) = (0, 0);
        for (var seed = 1; seed <= 40; seed++)
        {
            var random = new Random(seed);
            var level = Arena().World.Level.WithEnemies([.. Enumerable.Range(0, 5).Select(i => (4 + (2 * i), 12 + random.Next(4)))], [], null, []);
            var world = new GameWorld(level, seed, Leaping);
            for (var tick = 0; tick < 5 * Second; tick++)
            {
                var events = Tick(world, world.Ghouls[0]);
                announced += events.Count(e => e is GhoulLeapAnnounced);
                leapt += events.Count(e => e is GhoulLeapt);
            }
        }

        Assert.True(announced >= 10, $"Only {announced} announced: nothing was tested.");
        Assert.True(leapt >= 0.8f * announced, $"{leapt} leaps of {announced} announced.");
    }
}
