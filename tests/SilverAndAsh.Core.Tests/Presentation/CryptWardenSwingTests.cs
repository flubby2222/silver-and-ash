using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The crypt warden's blow as Astra drew it (issue #1026, built in by issue #1331): the film runs 60 ticks of wind-up with
/// the red eye, the blow, 84 ticks of recovery. When it lands is Core's; the picture follows it tick by tick.
/// </summary>
public class CryptWardenSwingTests
{
    private static readonly CryptWardenBalance Values = Balance.Default.CryptWarden;
    private static readonly int WindUpTicks = SimulationClock.SecondsToTicks(Values.WindUpTime);
    private static readonly int RecoverTicks = SimulationClock.SecondsToTicks(Values.RecoverTime);

    private static GameWorld Hall() =>
        new(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : "......."))).WithEnemies([], [], null, [(3, 5)]),
            0,
            Balance.Default);

    [Fact]
    public void The_film_is_as_long_as_the_wind_up_and_the_recovery_of_the_balance()
    {
        Assert.Equal((int)CryptWardenSwing.WindUpTicks, WindUpTicks);
        Assert.Equal((int)CryptWardenSwing.RecoverTicks, RecoverTicks);
        Assert.Equal(CryptWardenSwing.WindUpTicks, CryptWardenSwing.HitTick);
        Assert.Equal(CryptWardenSwing.WindUpTicks + CryptWardenSwing.RecoverTicks, CryptWardenSwing.EndTick);
    }

    [Fact]
    public void The_picture_follows_the_wind_up_the_blow_and_the_recovery_tick_by_tick()
    {
        var world = Hall();
        var warden = world.CryptWardens[0];
        var ticks = new List<(float Film, bool Announcing, bool Struck)>();
        var started = false;
        for (var tick = 0; tick < 600 && ticks.Count < WindUpTicks + RecoverTicks; tick++)
        {
            world.Tick(PlayerInput.None);
            started |= world.Events.Any(e => e is CryptWardenWindUp);
            if (started)
            {
                ticks.Add((CryptWardenSwing.TickOf(warden), warden.IsAnnouncingBlow, world.Events.Any(e => e is CryptWardenStruck)));
            }
        }

        // The blow happens at the film's tick 60 exactly, the eye is red for every tick before it and out from there on.
        var struck = ticks.FindIndex(t => t.Struck);
        Assert.Equal(WindUpTicks, struck);
        Assert.Equal(CryptWardenSwing.HitTick, ticks[struck].Film);
        Assert.All(ticks.Take(struck), t => Assert.True(t.Announcing));
        Assert.All(ticks.Skip(struck), t => Assert.False(t.Announcing));

        // The film runs forward by one tick per tick, from the start of the wind-up to the end of the recovery.
        var film = ticks.Select(t => t.Film).ToList();
        for (var i = 1; i < film.Count; i++)
        {
            Assert.Equal(1f, film[i] - film[i - 1], 0.001f);
        }

        Assert.Equal(CryptWardenSwing.EndTick - 1f, film[^1], 0.001f);
    }

    [Fact]
    public void Outside_the_blow_the_film_stands_at_the_guard()
    {
        var warden = new CryptWarden(1, Vector3.Zero, Vector3.UnitZ, Balance.Default);

        Assert.Equal(0f, CryptWardenSwing.TickOf(warden));
    }

    [Fact]
    public void The_feet_do_not_slide_at_any_tick_of_the_film()
    {
        var feet = new[] { 6, 9 };
        var rest = Frames(0f);
        foreach (var tick in CryptWardenLookTests.AllTicks())
        {
            var frames = Frames(tick);
            foreach (var foot in feet)
            {
                Assert.True(Same(rest[foot], frames[foot]), $"Foot {foot} moved at tick {tick}.");
            }
        }
    }

    [Fact]
    public void The_legs_reach_the_feet_at_every_tick_and_the_soles_never_sink_into_the_floor()
    {
        var scene = Scene();
        foreach (var tick in CryptWardenLookTests.AllTicks())
        {
            var frames = Frames(tick);
            foreach (var (shin, foot) in new[] { (5, 6), (8, 9) })
            {
                // The shin's end (the ankle) is where the foot's pivot is.
                var ankle = Vector3.Transform(scene[foot] - scene[shin], frames[shin]);
                Assert.True(Vector3.Distance(ankle, frames[foot].Translation) < 0.002f, $"The leg {shin} misses its foot at tick {tick}.");
            }

            Assert.True(CryptWardenLookTests.Corners(tick).Min(corner => corner.Y) > -0.002f, $"Something sinks into the floor at tick {tick}.");
        }
    }

    [Fact]
    public void The_lantern_sweeps_fastest_around_the_blow()
    {
        // The picture's blow is where the lantern moves fastest: its speed between two ticks is highest within a few ticks of the hit.
        var lantern = CryptWardenLook.Parts.ToList().FindIndex(part => part.Name == "lantern");
        var positions = CryptWardenLookTests.AllTicks().Select(tick => (Tick: tick, At: Frames(tick)[lantern].Translation)).ToList();
        var fastest = Enumerable.Range(1, positions.Count - 1)
            .MaxBy(i => Vector3.Distance(positions[i].At, positions[i - 1].At));

        Assert.InRange(positions[fastest].Tick, CryptWardenSwing.HitTick - 8f, CryptWardenSwing.HitTick + 8f);
    }

    [Fact]
    public void The_lantern_reaches_about_two_metres_in_front_and_the_hit_area_is_wider()
    {
        // Issue #1331, the open point: how far the lantern really reaches from the figure's middle compared with the hit area.
        var lantern = CryptWardenLook.Parts.ToList().FindIndex(part => part.Name == "lantern");
        var reach = CryptWardenLookTests.AllTicks().Max(tick =>
        {
            var at = Frames(tick)[lantern].Translation;
            return MathF.Sqrt((at.X * at.X) + (at.Z * at.Z));
        });

        Assert.InRange(reach, 1.5f, 2.6f);
        Assert.True(reach < Values.HitReach, $"The lantern ({reach:0.00} m) is expected to stay short of the hit area ({Values.HitReach} m).");
    }

    [Fact]
    public void After_the_fatal_blow_the_film_still_runs_to_the_end_of_the_recovery()
    {
        // Issue #1331 (review): when the blow kills, the picture used to jump from the blow (tick 60) to rest (tick 0).
        var world = Hall();
        var warden = world.CryptWardens[0];
        var film = new List<float>();
        var states = new List<CryptWardenState>();
        var fatal = -1;
        for (var tick = 0; tick < 3000 && (fatal < 0 || film.Count < fatal + RecoverTicks + 2); tick++)
        {
            world.Tick(PlayerInput.None);
            film.Add(CryptWardenSwing.TickOf(warden));
            states.Add(warden.State);
            if (fatal < 0 && world.Player.IsDead)
            {
                fatal = film.Count - 1;
            }
        }

        Assert.True(fatal > 0, "The standing player should have died of the blows.");
        for (var k = 0; k < RecoverTicks; k++)
        {
            Assert.Equal(CryptWardenSwing.HitTick + k, film[fatal + k], 3);
            Assert.Equal(CryptWardenState.Recovering, states[fatal + k]);
        }

        // Only then it lets go of the dead player.
        Assert.Equal(0f, film[fatal + RecoverTicks]);
    }

    [Fact]
    public void A_player_who_dies_during_the_wind_up_gets_no_blow_and_the_warden_does_not_hang()
    {
        var world = Hall();
        var warden = world.CryptWardens[0];
        for (var tick = 0; tick < 600 && !world.Events.Any(e => e is CryptWardenWindUp); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        world.Player.TakeDamage(world.Player.MaxHealth, []);
        var struck = false;
        for (var tick = 0; tick < 400; tick++)
        {
            world.Tick(PlayerInput.None);
            struck |= world.Events.Any(e => e is CryptWardenStruck);
        }

        Assert.False(struck);
        Assert.Equal(CryptWardenState.Lurking, warden.State);
        Assert.Equal(0f, CryptWardenSwing.TickOf(warden));
    }

    [Fact]
    public void The_warden_walks_up_to_its_attack_reach_and_the_blow_lands_there()
    {
        // Issue #1331: the hit area follows the picture. It must really get as close as its attack reach, whatever the ring and its body say.
        var world = new GameWorld(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 20).Select(row => row == 4 ? "...P..." : "......."))).WithEnemies([], [], null, [(3, 8)]),
            0,
            Balance.Default);
        var warden = world.CryptWardens[0];
        for (var tick = 0; tick < 3000 && !world.Events.Any(e => e is CryptWardenWindUp); tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var distance = TestKit.FlatDistance(warden.Position, world.Player.Position);
        Assert.True(world.Events.Any(e => e is CryptWardenWindUp), "It should have started its blow.");
        Assert.InRange(distance, Values.AttackReach - 0.1f, Values.AttackReach);
        Assert.True(distance < Values.HitReach);

        var hit = false;
        for (var tick = 0; tick < WindUpTicks + 2; tick++)
        {
            world.Tick(PlayerInput.None);
            hit |= world.Events.Any(e => e is CryptWardenStruck { Hit: true });
        }

        Assert.True(hit);
    }

    [Theory]
    [InlineData(40f)]
    [InlineData(59f)]
    [InlineData(67f)]
    public void The_key_poses_of_astras_curves_stay_as_drawn(float tick)
    {
        // Reference values from astra.py (the reviewer found the pose equal to it within 1e-6 m): the middle of each moving part.
        var frames = Frames(tick);
        var names = CryptWardenLook.Parts.Select(part => part.Name).ToList();
        var actual = new[] { "head", "forearm_l", "hand_r", "lantern", "shin_r" }
            .Select(name => frames[names.IndexOf(name)].Translation).ToArray();
        var expected = Reference[tick];
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.True(Vector3.Distance(expected[i], actual[i]) < 0.002f, $"Part {i} at tick {tick}: {actual[i]} instead of {expected[i]}.");
        }
    }

    private static readonly Dictionary<float, Vector3[]> Reference = new()
    {
        [40f] = [new(0.4615f, 1.7839f, 0.0076f), new(0.0225f, 1.4003f, 0.6957f), new(1.2850f, 1.3237f, -0.0871f), new(1.9111f, 1.7454f, -0.2697f), new(0.3666f, 0.4859f, 0.1151f)],
        [59f] = [new(-0.1505f, 1.7896f, 0.5204f), new(-0.8904f, 1.1921f, 0.1542f), new(0.5114f, 1.2599f, 1.1538f), new(0.4301f, 1.7286f, 1.7678f), new(0.2500f, 0.4297f, 0.2406f)],
        [67f] = [new(-0.6703f, 1.6604f, 0.3330f), new(-0.7665f, 1.1965f, -0.5724f), new(-0.5711f, 1.2599f, 1.2602f), new(-1.3426f, 1.3465f, 1.2817f), new(0.1898f, 0.3833f, 0.2821f)],
    };

    private static Dictionary<int, Vector3> Scene()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName)));
        return CryptWardenLook.Parts.Select((part, index) => (index, parts.Single(p => p.Name == part.Name).Pivot)).ToDictionary(t => t.index, t => t.Pivot);
    }

    private static Matrix4x4[] Frames(float tick)
    {
        var scene = Scene();
        var pivots = Enumerable.Range(0, scene.Count).Select(i => scene[i]).ToList();
        var frames = new Matrix4x4[pivots.Count];
        CryptWardenSwing.Pose(tick, pivots, frames);
        return frames;
    }

    private static bool Same(Matrix4x4 a, Matrix4x4 b) =>
        Math.Abs(a.M11 - b.M11) + Math.Abs(a.M12 - b.M12) + Math.Abs(a.M13 - b.M13) + Math.Abs(a.M21 - b.M21) + Math.Abs(a.M22 - b.M22) + Math.Abs(a.M23 - b.M23)
        + Math.Abs(a.M31 - b.M31) + Math.Abs(a.M32 - b.M32) + Math.Abs(a.M33 - b.M33) + Vector3.Distance(a.Translation, b.Translation) < 1e-4f;
}
