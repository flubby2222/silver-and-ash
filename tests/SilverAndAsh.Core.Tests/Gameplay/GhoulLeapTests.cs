using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1581, the leap of the stronger ghoul: it leaps past a player at the point where they stood at the take-off, only with room for the
/// whole way, can be countered, and ends cleanly wherever it is stopped. The world runs tick by tick with the shipped values; only the health,
/// the share of stronger ghouls and the chance to leap are changed.
/// </summary>
public class GhoulLeapTests
{
    private const int PlayerCell = 8;
    private const int Cells = 17;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly GhoulLeapBalance Values = Balance.Default.GhoulLeap;
    internal static readonly StaggerStep Reeling = new() { Seconds = 0.5f, GraceSeconds = 0f };

    /// <summary>Everybody lasts, every ghoul is a stronger one and leaps whenever it may.</summary>
    internal static readonly Balance Leaping = Tough with
    {
        Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 },
        Variants = new VariantsBalance { Ghoul = Tough.Variants.Ghoul with { MinDistance = 0, Chance = 1f, MaxChance = 1f } },
        GhoulLeap = Values with { Chance = 1f },
    };

    private static readonly Balance NeverLeaping = Leaping with { GhoulLeap = Values with { Chance = 0f } };

    /// <summary>A hall of 17 x 17 cells; the player in the middle, the ghoul <paramref name="row"/> - 8 cells ahead of them. <paramref name="cell"/>: what the other cells are.</summary>
    internal static (GameWorld World, Ghoul Ghoul) Arena(Balance? balance = null, int seed = 1, int row = 12, Func<int, int, char>? cell = null)
    {
        char At(int x, int z) => (x, z) == (PlayerCell, PlayerCell) ? 'P' : cell?.Invoke(x, z) ?? '.';
        var map = string.Join('\n', Enumerable.Range(0, Cells).Select(z => string.Concat(Enumerable.Range(0, Cells).Select(x => At(x, z)))));
        var world = new GameWorld(LevelParser.Parse(map).WithEnemies([(PlayerCell, row)], [], null, []), seed, balance ?? Leaping);
        return (world, world.Ghouls.Single());
    }

    internal static List<GameEvent> Tick(GameWorld world, Ghoul ghoul, Vector2 move = default)
    {
        PhotoStudio.Face(world.Player, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
        world.Tick(PlayerInput.None with { Move = move });
        return [.. world.Events];
    }

    internal static List<GameEvent> RunTo(GameWorld world, Ghoul ghoul, Func<bool> there, Vector2 move = default)
    {
        var events = new List<GameEvent>();
        for (var i = 0; i < 20 * Second; i++)
        {
            events.AddRange(Tick(world, ghoul, move));
            if (there())
            {
                return events;
            }
        }

        throw new Xunit.Sdk.XunitException("It never came to that.");
    }

    internal static void ToTick(GameWorld world, Ghoul ghoul, int tick) => RunTo(world, ghoul, () => ghoul.State == GhoulState.Leaping && ghoul.Leap!.Ticks == tick);

    // ---- When it leaps ------------------------------------------------------------------------------------------------

    [Fact]
    public void It_announces_the_leap_flies_strikes_and_runs_as_ever_again()
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, 0);
        var distance = FlatDistance(ghoul.Position, world.Player.Position);
        Assert.InRange(distance, Values.MinDistance, Values.MaxDistance);
        Assert.Contains(world.Events, e => e is GhoulLeapAnnounced);
        Assert.True(ghoul.IsAnnouncingBlow);

        var phases = new List<GhoulLeapPhase>();
        var highest = 0f;
        var last = ghoul.Position;
        for (var i = 1; ghoul.State == GhoulState.Leaping && i < 5 * Second; i++)
        {
            var events = Tick(world, ghoul);
            phases.Add(ghoul.Leap!.Phase);
            highest = MathF.Max(highest, ghoul.Position.Y);
            Assert.True(FlatDistance(last, ghoul.Position) < 0.35f, $"It jumped from one place to another in tick {i}.");
            last = ghoul.Position;
            Assert.Equal(i == GhoulLeapMotion.TakesOffAt, events.Any(e => e is GhoulLeapt));
            Assert.Equal(i == GhoulLeapMotion.StrikesAt, events.Any(e => e is GhoulStruck));
            Assert.Equal(i == GhoulLeapMotion.LandsAt, events.Any(e => e is GhoulLeapLanded));
            Assert.DoesNotContain(events, e => e is GhoulLeapBrokenOff);
        }

        Assert.Equal(GhoulState.Chasing, ghoul.State);
        Assert.Equal(GhoulLeapMotion.Rise.Max(), highest, 3);
        Assert.Equal(0f, ghoul.Position.Y, 3);
        Assert.Equal(
            [GhoulLeapPhase.Announcing, GhoulLeapPhase.Flying, GhoulLeapPhase.Landing, GhoulLeapPhase.TurningBack, GhoulLeapPhase.None],
            phases.Where((phase, i) => i == 0 || phases[i - 1] != phase));
    }

    [Fact]
    public void Between_two_leaps_of_a_ghoul_lies_the_cooldown()
    {
        var (world, ghoul) = Arena();
        var at = new List<long>();
        for (var i = 0; i < 60 * Second; i++)
        {
            // The player keeps away from it in the middle of the hall, so that it could leap again and again.
            if (Tick(world, ghoul, KeepingAway(world, ghoul)).Any(e => e is GhoulLeapAnnounced))
            {
                at.Add(world.Ticks);
            }
        }

        Assert.True(at.Count >= 2, $"Only {at.Count} leaps.");
        Assert.All(at.Zip(at.Skip(1), (a, b) => b - a), gap => Assert.True(gap >= SimulationClock.SecondsToTicks(Values.Cooldown)));
    }

    // Away from the ghoul while it is near, and always back to the middle of the hall.
    private static Vector2 KeepingAway(GameWorld world, Ghoul ghoul)
    {
        var player = world.Player;
        var middle = (new Vector3((PlayerCell + 0.5f) * Level.CellSize, 0f, (PlayerCell + 0.5f) * Level.CellSize) - player.Position) with { Y = 0f };
        var away = (player.Position - ghoul.Position) with { Y = 0f };
        var way = (Vector3.Normalize(away) * MathF.Max(0f, 8f - away.Length())) + (middle * 0.25f);
        return way.Length() < 0.3f ? Vector2.Zero : Vector2.Normalize(new(Vector3.Dot(way, player.View.FlatRight), Vector3.Dot(way, player.View.FlatForward)));
    }

    [Fact]
    public void An_ordinary_ghoul_never_leaps_and_a_stronger_one_only_by_chance()
    {
        var ordinary = Leaping with { Variants = new VariantsBalance { Ghoul = Leaping.Variants.Ghoul with { Chance = 0f, MaxChance = 0f } } };
        var (world, ghoul) = Arena(ordinary);
        Assert.Null(ghoul.Leap);
        Assert.DoesNotContain(Run(world, PlayerInput.None, 10 * Second), e => e is GhoulLeapAnnounced);

        (world, ghoul) = Arena(NeverLeaping);
        Assert.True(ghoul.IsVariant);
        Assert.DoesNotContain(Run(world, PlayerInput.None, 10 * Second), e => e is GhoulLeapAnnounced);
    }

    [Fact]
    public void When_it_leaps_depends_on_the_seed_alone()
    {
        static long First(int seed)
        {
            var (world, ghoul) = Arena(Leaping with { GhoulLeap = Values }, seed, row: 14);
            for (var i = 0; i < 4 * Second; i++)
            {
                if (Tick(world, ghoul).Any(e => e is GhoulLeapAnnounced))
                {
                    return world.Ticks;
                }
            }

            return -1;
        }

        var ticks = Enumerable.Range(1, 30).Select(First).ToList();
        Assert.Equal(ticks, Enumerable.Range(1, 30).Select(First));
        Assert.Contains(-1, ticks);
        Assert.True(ticks.Distinct().Count() > 3, "Every seed leaps in the same tick.");
    }

    // ---- The point it leaps at ----------------------------------------------------------------------------------------

    [Fact]
    public void Who_stands_still_is_hit_for_the_damage_of_the_leap()
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var (world, ghoul) = Arena(seed: seed, row: 10 + seed % 3 + 1);
            var before = world.Player.Health;
            var events = RunTo(world, ghoul, () => world.Events.Any(e => e is GhoulStruck));
            Assert.Contains(events, e => e is GhoulLeapt);
            Assert.True(Assert.Single(events.OfType<GhoulStruck>()).Hit);
            Assert.Equal(Values.Damage, before - world.Player.Health);
        }
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Who_walks_to_the_side_from_the_take_off_on_is_missed(float side)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var (world, ghoul) = Arena(seed: seed, row: 10 + seed % 3 + 1);
            RunTo(world, ghoul, () => ghoul.Leap!.Phase == GhoulLeapPhase.Flying);
            var (aim, before) = (ghoul.Leap!.Aim, world.Player.Health);
            Assert.Equal(world.Player.Position, aim);
            RunTo(world, ghoul, () => world.Events.Any(e => e is GhoulStruck), new Vector2(side, 0f));
            Assert.Equal(aim, ghoul.Leap.Aim);
            Assert.False(world.Events.OfType<GhoulStruck>().Single().Hit);
            Assert.Equal(before, world.Player.Health);
        }
    }

    // ---- Room -----------------------------------------------------------------------------------------------------------

    /// <summary>What stands behind the player, seen from the ghoul, or beside the line: the leap would end in it.</summary>
    [Theory]
    [InlineData("wall behind", '#', 6)]
    [InlineData("pit behind", '_', 6)]
    [InlineData("step behind", '1', 6)]
    public void It_does_not_leap_where_the_way_out_is_not_free(string what, char kind, int row)
    {
        var (world, ghoul) = Arena(cell: (_, z) => z <= row ? kind : '.');
        var events = Run(world, PlayerInput.None, 6 * Second);
        Assert.False(events.Any(e => e is GhoulLeapAnnounced), what);
        Assert.Contains(events, e => e is GhoulStruck);   // it attacks as ever
        Assert.True(ghoul.IsVariant);
    }

    [Fact]
    public void Somebody_behind_the_player_keeps_it_from_leaping()
    {
        var (world, ghoul) = Arena();
        var body = ghoul.Body;
        var from = new Vector3(17f, 0f, 23f);
        var (takeOff, end) = (from - new Vector3(0f, 0f, 2f), from - new Vector3(0f, 0f, 12f));
        CylinderBody Somebody(float x, float z) => new(new Vector3(x, 0f, z), 0.4f, 1.8f);
        bool Free(params CylinderBody[] others) => LeapRoom.IsFree(world.Level, body with { Position = from }, takeOff, end, 0.4f, others);

        Assert.True(Free());
        Assert.False(Free(Somebody(17f, 12f)));
        Assert.False(Free(Somebody(17.8f, 19f)));
        Assert.True(Free(Somebody(19f, 19f)));
        Assert.True(Free(Somebody(17f, 9.5f)));
    }

    [Fact]
    public void Without_room_behind_a_player_who_has_run_to_a_wall_it_leaps_as_far_as_there_is_room_and_falls_short()
    {
        // The player runs away to the wall while it announces the leap: then there is no room behind them any more, but before them there is.
        var (world, ghoul) = Arena(cell: (_, z) => z <= 3 ? '#' : '.', row: 11);
        ToTick(world, ghoul, 1);
        RunTo(world, ghoul, () => ghoul.Leap!.Ticks == 35, new Vector2(0f, -1f));
        var events = RunTo(world, ghoul, () => ghoul.State != GhoulState.Leaping || ghoul.Leap!.Phase == GhoulLeapPhase.Flying);
        var takeOff = Assert.Single(events.OfType<GhoulLeapt>()).Place!.Value;
        var flight = ghoul.Leap!.FlightSpeed * (GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt) * SimulationClock.SecondsPerTick;
        Assert.InRange(flight, Values.MinFlight, FlatDistance(takeOff, world.Player.Position) - 1f);
        Assert.True(ghoul.Leap.FallsShort);
        events = RunTo(world, ghoul, () => ghoul.State != GhoulState.Leaping);
        Assert.False(Assert.Single(events.OfType<GhoulStruck>()).Hit);
        Assert.DoesNotContain(events, e => e is GhoulLeapBrokenOff);
    }

    [Fact]
    public void At_the_take_off_it_asks_again_whether_its_way_is_free()
    {
        // The player walks a few steps to the side while it announces the leap: the way out behind them now ends at a wall, or, without that wall, is free.
        List<GameEvent> Leap(Func<int, int, char> cell)
        {
            var (world, ghoul) = Arena(cell: cell, row: 11);
            ToTick(world, ghoul, 1);
            RunTo(world, ghoul, () => ghoul.Leap!.Ticks == 25, new Vector2(1f, 0f));
            return RunTo(world, ghoul, () => ghoul.State != GhoulState.Leaping || ghoul.Leap!.Phase == GhoulLeapPhase.Flying);
        }

        Assert.Contains(Leap((_, _) => '.'), e => e is GhoulLeapt);
        // Not even the shortest flight has room.
        var walled = Leap((x, z) => z <= 8 && (x is <= 6 or >= 10) ? '#' : '.');
        Assert.Contains(walled, e => e is GhoulLeapBrokenOff);
        Assert.DoesNotContain(walled, e => e is GhoulLeapt);
    }

    // ---- Stopped in its leap ------------------------------------------------------------------------------------------

    public static TheoryData<int> EveryPart => [1, 20, 41, 43, 56, 65, 68, 71, 85, 100];

    /// <summary>Whatever stops it: it is on the floor soon, never jumps to another place and never sinks into the floor.</summary>
    private static void ComesDown(GameWorld world, Ghoul ghoul)
    {
        var last = ghoul.Position;
        for (var i = 0; i < Second; i++)
        {
            Tick(world, ghoul);
            Assert.True(Vector3.Distance(last, ghoul.Position) < 0.35f, $"It jumped to another place, tick {i}.");
            Assert.True(ghoul.Position.Y > -0.001f, "It sank into the floor.");
            last = ghoul.Position;
            if (i > Second / 2)
            {
                Assert.Equal(0f, ghoul.Position.Y, 3);
            }
        }
    }

    [Theory]
    [MemberData(nameof(EveryPart))]
    public void Killed_in_any_part_of_it_it_falls_to_the_floor_and_strikes_no_more(int tick)
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, tick);
        var announced = ghoul.IsAnnouncingBlow;
        ghoul.TakeDamage(10_000_000, []);
        var events = Tick(world, ghoul);
        Assert.Equal(announced, events.Any(e => e is GhoulLeapBrokenOff));
        Assert.DoesNotContain(events, e => e is GhoulStruck);
        ComesDown(world, ghoul);
        Assert.Equal(Vector3.Zero, ghoul.Velocity with { Y = 0f });
    }

    [Theory]
    [MemberData(nameof(EveryPart))]
    public void Stunned_in_any_part_of_it_it_comes_down_and_the_leap_is_off(int tick)
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, tick);
        var announced = ghoul.IsAnnouncingBlow;
        Assert.True(world.ApplyStatus(ghoul, StatusKind.Stun, world.Player));
        var events = Tick(world, ghoul);
        Assert.Equal(announced, events.Any(e => e is GhoulLeapBrokenOff));
        Assert.NotEqual(GhoulState.Leaping, ghoul.State);
        ComesDown(world, ghoul);
    }

    [Theory]
    [MemberData(nameof(EveryPart))]
    public void A_stagger_ends_it_on_the_floor_and_in_the_air_it_flies_on_to_the_landing(int tick)
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, tick);
        var phase = ghoul.Leap!.Phase;
        ghoul.Stagger.Start(Reeling, 0);
        var events = Tick(world, ghoul);
        if (phase == GhoulLeapPhase.Flying)
        {
            Assert.Equal(GhoulState.Leaping, ghoul.State);
            RunTo(world, ghoul, () => ghoul.State != GhoulState.Leaping);
        }
        else
        {
            Assert.NotEqual(GhoulState.Leaping, ghoul.State);
            Assert.Equal(phase == GhoulLeapPhase.Announcing, events.Any(e => e is GhoulLeapBrokenOff));
        }

        ComesDown(world, ghoul);
    }

    public static TheoryData<int> EveryTickOfTheFlight => [.. Enumerable.Range(GhoulLeapMotion.TakesOffAt, GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt)];

    // However early in the flight the blow came, the shipped stagger is as long as one on the floor; the push before it runs out in the air.
    [Theory]
    [MemberData(nameof(EveryTickOfTheFlight))]
    public void A_stagger_from_the_flight_begins_when_it_has_landed_and_lasts_in_full(int tick)
    {
        var values = Balance.Default.Stagger.Of(WeightClass.Heavy);

        // The tick of the landing is the first of the stagger, as on the floor the tick of the blow is.
        var expected = SimulationClock.SecondsToTicks(values.Seconds) - 1;
        foreach (var slide in new[] { 0, GhoulLeapMotion.LandsAt - 1 - tick })   // no push, and one that ends just before the landing
        {
            var (world, ghoul) = Arena();
            ToTick(world, ghoul, tick);
            Assert.Equal(GhoulLeapPhase.Flying, ghoul.Leap!.Phase);
            ghoul.Stagger.Start(values, slide);
            var events = RunTo(world, ghoul, () => ghoul.Leap.Phase != GhoulLeapPhase.Flying);
            Assert.Contains(events, e => e is GhoulLeapLanded);
            Assert.Equal(tick < GhoulLeapMotion.StrikesAt, events.Any(e => e is GhoulStruck));
            Assert.Equal(expected, StandsFor(world, ghoul));
        }
    }

    // How many ticks from now on it staggers: no leap, no blow, no step beyond what is left of its speed.
    private static int StandsFor(GameWorld world, Ghoul ghoul)
    {
        var ticks = 0;
        while (ghoul.Stagger.IsActive)
        {
            Tick(world, ghoul);
            Assert.Equal(GhoulState.Chasing, ghoul.State);
            Assert.True(++ticks < 5 * Second, "It never comes out of the stagger.");
        }

        return ticks;
    }

    [Fact]
    public void Dead_in_the_air_it_does_not_wait_with_its_stagger()
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, GhoulLeapMotion.TakesOffAt + 5);
        ghoul.Stagger.Start(Balance.Default.Stagger.Of(WeightClass.Heavy), 0);
        ghoul.TakeDamage(10_000_000, []);
        Run(world, PlayerInput.None, ghoul.Stagger.Ticks);
        Assert.False(ghoul.Stagger.IsActive);
    }

    // ---- Countered -----------------------------------------------------------------------------------------------------

    /// <summary>A charged blow in tick <paramref name="at"/> of the leap; the player follows the ghoul with the eyes.</summary>
    private static (GameWorld World, Ghoul Ghoul, List<GameEvent> Events) Counter(int at, Balance? balance = null)
    {
        var (world, ghoul) = Arena(balance);
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        for (var i = 0; !(ghoul.State == GhoulState.Leaping && ghoul.Leap!.Ticks == at - 1); i++)
        {
            Assert.True(i < 20 * Second, "It never came to that.");
            Hold(world, ghoul, true);
        }

        return (world, ghoul, Hold(world, ghoul, false));
    }

    private static List<GameEvent> Hold(GameWorld world, Ghoul ghoul, bool melee)
    {
        PhotoStudio.Face(world.Player, ghoul.Body.Position + new Vector3(0f, ghoul.Body.Height / 2f, 0f));
        world.Tick(PlayerInput.None with { Melee = melee });
        return [.. world.Events];
    }

    private static int CounterTicks => SimulationClock.SecondsToTicks(Balance.Default.Counter.Window);

    [Fact]
    public void A_charged_blow_just_before_the_strike_fetches_it_out_of_the_air()
    {
        var (world, ghoul, events) = Counter(GhoulLeapMotion.StrikesAt - 3);
        Assert.Contains(events, e => e is EnemyCountered);
        Assert.Contains(events, e => e is GhoulLeapBrokenOff);
        Assert.NotEqual(GhoulState.Leaping, ghoul.State);
        var place = ghoul.Position;
        var before = world.Player.Health;
        ComesDown(world, ghoul);
        Assert.Equal(before, world.Player.Health);
        Assert.True(FlatDistance(place, world.Player.Position) < FlatDistance(ghoul.Position, world.Player.Position), "It was not thrown back.");
    }

    // The rules counter it at once, the blade arrives some ticks later: until then it hangs in its leap, only then it is torn out of the air.
    [Fact]
    public void Countered_it_drops_only_when_the_weapon_has_arrived()
    {
        var (world, ghoul, events) = Counter(GhoulLeapMotion.StrikesAt - 8);
        var height = ghoul.Position.Y;
        var waited = 0;
        Assert.True(ghoul.AwaitsBlowInTheAir);
        while (!events.Any(e => e is CounterLanded))
        {
            Assert.Equal(height, ghoul.Position.Y, 3);
            events = Hold(world, ghoul, false);
            Assert.True(++waited < Second, "The blade never arrived.");
        }

        Assert.True(waited > 2, "The blade arrived at once: nothing was tested.");
        ComesDown(world, ghoul);
        Assert.False(ghoul.AwaitsBlowInTheAir);
    }

    [Fact]
    public void Killed_by_the_counter_in_the_air_it_falls_to_the_floor_and_counts_once()
    {
        var weak = Leaping with
        {
            Ghoul = Leaping.Ghoul with { MaxHealth = 5 },
            Drops = Leaping.Drops with { GhoulChance = 1f },
            Silver = Leaping.Silver with { GhoulChance = 1f },
            Variants = new VariantsBalance { Ghoul = Leaping.Variants.Ghoul with { KeyChance = 1f } },
        };
        var (world, ghoul, events) = Counter(GhoulLeapMotion.StrikesAt - 8, weak);
        Assert.True(ghoul.IsDead);
        Assert.True(ghoul.Position.Y > 0.1f, "It was not in the air: nothing was tested.");
        for (var i = 0; i < 5 * Second; i++)
        {
            events.AddRange(Hold(world, ghoul, i % 40 < 20));   // the player goes on striking at the body
        }

        Assert.Equal(0f, ghoul.Position.Y, 3);
        Assert.Single(events.OfType<GhoulDied>());
        Assert.Single(events.OfType<ExperienceGained>());
        Assert.Single(events.OfType<PickupDropped>());
        Assert.Single(events.OfType<SilverDropped>());
        Assert.Single(events.OfType<KeyDropped>());
        Assert.DoesNotContain(events, e => e is GhoulStruck);
    }

    [Fact]
    public void Its_counter_window_is_that_of_the_blow()
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, 0);
        for (var tick = 0; tick <= GhoulLeapMotion.StrikesAt; tick++)
        {
            Assert.Equal(tick, ghoul.Leap!.Ticks);
            var left = GhoulLeapMotion.StrikesAt - tick;
            Assert.Equal(left > 0 && left <= CounterTicks, ghoul.CounterWindow.IsOpen);
            Tick(world, ghoul);
        }
    }

    // Issue #1798: the window of the leap opens once, stays until the claw, and the flash bursts in its first picture.
    [Fact]
    public void Its_flash_bursts_when_the_window_opens_and_stays_until_the_claw()
    {
        var (world, ghoul) = Arena();
        ToTick(world, ghoul, 0);
        var flashes = new List<(int Tick, float Size)>();
        while (ghoul.Leap!.Ticks <= GhoulLeapMotion.StrikesAt)
        {
            flashes.Add((ghoul.Leap.Ticks, CounterStar.Size(ghoul.CounterWindow)));
            Tick(world, ghoul);
        }

        var shown = flashes.Where(flash => flash.Size > 0f).ToList();
        Assert.Equal(
            Enumerable.Range(GhoulLeapMotion.StrikesAt - CounterTicks, CounterTicks), shown.Select(flash => flash.Tick));
        Assert.Equal([0.75f, 1f, 1f, 1f, 1f, 1f, 0.6f, 0.6f, 0.3f, 0.3f], shown.Take(10).Select(flash => flash.Size));
        Assert.All(shown.Skip(10), flash => Assert.Equal(0.08f, flash.Size));
    }

    // ---- Apart from other attacks ------------------------------------------------------------------------------------

    [Fact]
    public void The_leap_keeps_the_gap_to_the_attacks_of_others()
    {
        var gap = SimulationClock.SecondsToTicks(Balance.Default.AttackTurns.Gap);
        var leaps = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var map = string.Join('\n', Enumerable.Range(0, Cells).Select(z => string.Concat(Enumerable.Range(0, Cells).Select(x => (x, z) == (8, 8) ? 'P' : '.'))));
            var world = new GameWorld(LevelParser.Parse(map).WithEnemies([(9, 8), (6, 12), (8, 12), (11, 13)], [], null, []), seed, Leaping);
            var landed = new List<long>();
            for (var i = 0; i < 12 * Second; i++)
            {
                PhotoStudio.Face(world.Player, world.Player.Position + new Vector3(0f, 1f, 5f));   // they leap only at somebody who sees them
                world.Tick(PlayerInput.None);
                leaps += world.Events.Count(e => e is GhoulLeapt);
                landed.AddRange(world.Events.Where(e => e is GhoulStruck).Select(_ => world.Ticks));
            }

            Assert.All(landed.Zip(landed.Skip(1), (a, b) => b - a), between => Assert.True(between >= gap, $"seed {seed}: {between} ticks"));
        }

        Assert.True(leaps > 3, $"Only {leaps} leaps: nothing was tested.");
    }
}
