using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The thrust of the silver blade as the hands draw it (<see cref="HandsMotion.Thrust"/>, issue #1583): the accepted poses of version A
/// (design/proben/animation/klinge-ausholen-1583/skripte/haltungen.json, "huefte"). Every run is the game's: a world, its events, its hands,
/// one frame per tick, the button pressed as a player would.
/// </summary>
public class BladeThrustPoseTests
{
    private const float Frame = SimulationClock.SecondsPerTick;
    private const int ImpactTick = 9;    // 9.17, in whole ticks after the swing

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // The accepted poses: the middle of the grip (metres before the shrinking to the eye) and where the blade points.
    private static readonly (Vector3 Place, Vector3 Blade) Rest = (new(-0.170f, -0.125f, 0.300f), new(0.12f, 0.52f, 0.85f));
    private static readonly (Vector3 Place, Vector3 Blade) Drawn = (new(-0.185f, -0.105f, 0.175f), new(0.24f, 0.06f, 0.97f));
    private static readonly (Vector3 Place, Vector3 Blade) QuickImpact = (new(-0.100f, -0.119f, 0.360f), new(0.21f, 0.28f, 0.94f));
    private static readonly (Vector3 Place, Vector3 Blade) ChargedImpact = (new(-0.080f, -0.112f, 0.420f), new(0.17f, 0.24f, 0.95f));

    private readonly record struct Sample(Vector3 Place, Vector3 Blade, bool Swung);

    private static GameWorld World() => new PhotoStudio(Templates, Balance.Default).Arena('D', 10);

    // The blade as drawn after every tick, the button held in the ticks `held` says.
    private static List<Sample> Play(Func<int, bool> held, int ticks)
    {
        var world = World();
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        var hands = new HandsMotion(world.Player.Id);
        var run = new List<Sample>();
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = held(tick) });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(Frame, world.Player);
            run.Add(new(
                Vector3.Transform(new Vector3(0f, 0f, -0.042f), hands.Thrust),
                Vector3.TransformNormal(Vector3.UnitZ, hands.Thrust),
                world.Events.Any(gameEvent => gameEvent is MeleeSwung)));
        }

        return run;
    }

    private static int FullTicks => World().Player.MeleeCharge.FullTicks;

    // Held for `more` ticks beyond the full charge, then let go; and the tick of the swing.
    private static (List<Sample> Run, int Swung) Charged(int more = 30)
    {
        var release = 5 + FullTicks + more;
        var run = Play(tick => tick >= 5 && tick < release, release + 60);
        return (run, run.FindIndex(sample => sample.Swung));
    }

    // Within `places` metres and 2 degrees.
    private static void AssertPose((Vector3 Place, Vector3 Blade) expected, Sample actual, float places)
    {
        Assert.True(Vector3.Distance(expected.Place, actual.Place) < places, $"The grip is at {actual.Place}, not at {expected.Place}.");
        var degrees = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(expected.Blade), Vector3.Normalize(actual.Blade)), -1f, 1f)) * 180f / MathF.PI;
        Assert.True(degrees < 2f, $"The blade points {degrees:0.0} degrees off.");
    }

    [Fact]
    public void Untouched_the_blade_rests_in_the_accepted_pose()
    {
        foreach (var sample in Play(_ => false, 30))
        {
            AssertPose(Rest, sample, 0.0005f);
        }
    }

    [Fact]
    public void Fully_charged_the_blade_is_drawn_back_to_the_hip_and_trembles_there()
    {
        var (run, swung) = Charged();
        var held = run.GetRange(swung - 15, 14);

        Assert.All(held, sample => AssertPose(Drawn, sample, 0.004f));
        Assert.True(held.Max(sample => sample.Place.X) - held.Min(sample => sample.Place.X) > 0.0005f, "It does not tremble.");

        // The verdict was "wind up further": the hand goes back by more than 10 cm, and the point comes down from above.
        Assert.True(run[0].Place.Z - held[0].Place.Z > 0.10f, "The hand is hardly drawn back.");
        Assert.True(run[0].Blade.Y - held[0].Blade.Y > 0.40f, "The point stays up.");
    }

    [Fact]
    public void While_charging_the_blade_goes_back_steadily_and_is_seen_to_after_a_quarter_of_the_time()
    {
        var full = FullTicks;
        var (run, _) = Charged();
        Assert.True(run[0].Place.Z - run[5 + (full / 4)].Place.Z > 0.02f, "A quarter into the charge nothing is seen yet.");
        for (var tick = 6; tick < 5 + full; tick++)
        {
            Assert.True(run[tick].Place.Z <= run[tick - 1].Place.Z + 0.0001f, $"In tick {tick} the hand comes forward again.");
        }
    }

    [Fact]
    public void At_the_impact_the_point_is_forward_quick_and_charged()
    {
        var quick = Play(tick => tick == 3, 60);
        var tap = quick.FindIndex(sample => sample.Swung);
        var (charged, release) = Charged();

        // The event of the swing and the first frame of the thrust fall in the same tick, so the picture is one frame ahead.
        AssertPose(QuickImpact, quick[tap + ImpactTick], 0.012f);
        AssertPose(ChargedImpact, charged[release + ImpactTick], 0.012f);

        // It gets hardly any further than that, and it was drawn back before.
        foreach (var (run, swung) in new[] { (quick, tap), (charged, release) })
        {
            var thrust = run.GetRange(swung, 22);
            Assert.True(thrust.Max(sample => sample.Place.Z) - run[swung + ImpactTick].Place.Z < 0.015f, "At the impact the thrust is not at its end.");
            Assert.True(run[swung + ImpactTick].Place.Z - thrust.Min(sample => sample.Place.Z) > 0.10f, "The thrust is hardly drawn back.");
        }
    }

    [Fact]
    public void The_release_goes_on_from_the_hip_without_a_jump_and_ends_at_rest()
    {
        var (run, swung) = Charged();
        for (var tick = swung; tick < swung + 3; tick++)
        {
            Assert.True(Vector3.Distance(run[tick - 1].Place, run[tick].Place) < 0.02f, $"{tick - swung} ticks after the release the hand jumps.");
        }

        AssertPose(Rest, run[swung + 55], 0.001f);
    }

    [Fact]
    public void A_quick_thrust_after_a_charged_one_looks_like_the_first_one_did()
    {
        var release = 5 + FullTicks + 30;
        var alone = Play(tick => tick == 3, 60);
        var after = Play(tick => (tick >= 5 && tick < release) || tick == release + 60, release + 120);
        var (first, second) = (alone.FindIndex(sample => sample.Swung), after.FindLastIndex(sample => sample.Swung));
        Assert.True(second > release + 50, "There was no second thrust.");
        for (var tick = 0; tick < 30; tick++)
        {
            Assert.True(Vector3.Distance(alone[first + tick].Place, after[second + tick].Place) < 0.001f, $"Tick {tick} of the second thrust differs.");
        }
    }
}
