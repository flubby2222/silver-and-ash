using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The silver blade's thrust with the fist (issue #977), 0.364 s, in the poses of version A (issue #1583, haltungen.json, "huefte"). The
/// thrust replaces the swing, so it follows the raw progress of <see cref="HandsMotion.Swing"/> tick by tick, as WeaponView draws it. The
/// pose is measured at the middle of the grip in the fist.
/// </summary>
public class BladeThrustTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Frame = SimulationClock.SecondsPerTick;
    private const float Tolerance = 2e-3f;

    private static readonly Vector3 Grip = new(0f, 0f, -0.042f);

    // The grip at `progress` of a thrust begun from the rest (windUp 0) or fully charged from the hip (1).
    private static Vector3 GripAt(float progress, float windUp = 0f)
    {
        var thrust = new BladeThrust();
        thrust.Step(1f, windUp);
        thrust.Begin(windUp);
        thrust.Step(progress, windUp);
        return Vector3.Transform(Grip, thrust.Pose);
    }

    private static float AtTick(float tick) => tick * Frame / BladeThrust.Seconds;

    [Fact]
    public void The_thrust_takes_0_364_seconds_whatever_the_cooldown()
    {
        // Pure display: when the hit falls is decided by the player's cooldown, not by this time (issue #977).
        Assert.Equal(0.364f, BladeThrust.Seconds);
        Assert.Equal(BladeThrust.Seconds, WeaponPose.SwingSeconds(WeaponKind.SilverBlade, Balance.Default.Melee(WeaponKind.SilverBlade).Cooldown));
        Assert.Equal(BladeThrust.Seconds, WeaponPose.SwingSeconds(WeaponKind.SilverBlade, 3f));
    }

    [Fact]
    public void Only_the_silver_blade_thrusts()
    {
        Assert.True(WeaponPose.Thrusts(WeaponKind.SilverBlade));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Club));
        Assert.False(WeaponPose.Thrusts(WeaponKind.HuntersAxe));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Whip));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Rifle));
    }

    [Fact]
    public void The_fist_holds_the_rest_position_at_both_ends_and_reaches_forward_in_between()
    {
        // The quick thrust - the golden points of the accepted picture (version A): rest, drawn back, impact, forward, on the way back.
        AssertNear(new Vector3(-0.170f, -0.125f, 0.300f), GripAt(0f));
        AssertNear(new Vector3(-0.200f, -0.140f, 0.250f), GripAt(AtTick(4.6f)));
        AssertNear(new Vector3(-0.100f, -0.119f, 0.360f), GripAt(AtTick(9.17f)));
        AssertNear(new Vector3(-0.099f, -0.118f, 0.370f), GripAt(AtTick(12f)));
        AssertNear(new Vector3(-0.160f, -0.128f, 0.308f), GripAt(AtTick(16f)));
        AssertNear(GripAt(0f), GripAt(1f));

        // Fully charged it begins at the hip and reaches further.
        AssertNear(new Vector3(-0.185f, -0.105f, 0.175f), GripAt(0f, 1f));
        AssertNear(new Vector3(-0.195f, -0.112f, 0.160f), GripAt(AtTick(3f), 1f));
        AssertNear(new Vector3(-0.080f, -0.112f, 0.420f), GripAt(AtTick(9.17f), 1f));
        AssertNear(new Vector3(-0.078f, -0.110f, 0.434f), GripAt(AtTick(12.5f), 1f));
        AssertNear(new Vector3(-0.165f, -0.135f, 0.320f), GripAt(AtTick(17f), 1f));
    }

    [Fact]
    public void A_progress_outside_zero_to_one_is_held_at_the_ends()
    {
        AssertNear(GripAt(0f), GripAt(-3f));
        AssertNear(GripAt(1f), GripAt(7f));
    }

    [Fact]
    public void Tick_by_tick_the_hands_run_the_thrust_in_0_364_seconds_and_back_to_rest()
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        var hands = new HandsMotion(world.Player.Id);
        hands.Step(Frame, world.Player);
        hands.OnEvent(new MeleeSwung(world.Player.Id, Vector3.Zero, Vector3.UnitZ));
        Assert.Equal(0f, hands.Swing);

        var seconds = 0f;
        var ticks = 0;
        var farthest = 0f;
        var farthestTick = 0;
        while (hands.Swing < 1f && ticks < 100)
        {
            var before = hands.Swing;
            hands.Step(Frame, world.Player);
            ticks++;
            seconds += Frame;

            // The raw progress, not the swing's curve: every tick advances by one frame of the thrust time.
            Assert.Equal(MathF.Min(1f, before + (Frame / BladeThrust.Seconds)), hands.Swing, 5);
            var grip = Vector3.Transform(Grip, hands.Thrust);
            AssertNear(GripAt(hands.Swing), grip);
            var reach = Vector3.Distance(grip, GripAt(0f));
            if (reach > farthest)
            {
                (farthest, farthestTick) = (reach, ticks);
            }
        }

        Assert.Equal(22, ticks); // ceil(0.364 s * 60 ticks/s)
        Assert.InRange(seconds, BladeThrust.Seconds, BladeThrust.Seconds + Frame);
        Assert.InRange(farthest, 0.098f, 0.102f); // the thrust really leaves the rest position: the forward pose of version A is 0.100 m away
        Assert.InRange(farthestTick, 8, 16);
        AssertNear(GripAt(0f), Vector3.Transform(Grip, hands.Thrust)); // and ends where it began
    }

    /// <summary>One run of the real game: the blade button pressed for the ticks <paramref name="held"/> says, the hands stepped as the game does; the grip as drawn each tick.</summary>
    private static List<(Vector3 Grip, float Swing, float WindUp)> Play(Func<int, bool> held, int ticks, out int swings)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        var hands = new HandsMotion(world.Player.Id);
        var run = new List<(Vector3, float, float)>();
        swings = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(PlayerInput.None with { Melee = held(tick) });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
                swings += gameEvent is MeleeSwung ? 1 : 0;
            }

            hands.Step(Frame, world.Player);
            run.Add((Vector3.Transform(Grip, hands.Thrust), hands.Swing, hands.WindUp));
        }

        return run;
    }

    private static float LargestStep(List<(Vector3 Grip, float Swing, float WindUp)> run) =>
        run.Zip(run.Skip(1), (a, c) => Vector3.Distance(a.Grip, c.Grip)).Max();

    [Fact]
    public void Charging_draws_the_blade_back_holds_it_trembling_and_the_release_thrusts_on_from_there_without_a_jump()
    {
        var full = new PhotoStudio(Templates, Balance.Default).Arena('D', 10).Player.MeleeCharge.FullTicks;
        var rest = GripAt(0f);
        var release = 5 + full + 25;

        var quick = Play(tick => tick == 3, 90, out var quickSwings);
        var charged = Play(tick => tick >= 5 && tick < release, release + 70, out var chargedSwings);
        Assert.Equal(1, quickSwings);
        Assert.Equal(1, chargedSwings);

        // Charging: the blade leaves the rest position at once and, fully charged, stands at the hip (version A).
        var holdTick = 5 + full + 10;
        // The way to the hip is a bow (version A), so its first two centimetres take 9 ticks.
        Assert.True(Vector3.Distance(rest, charged[13].Grip) > 0.02f, $"The charge does not draw the blade back.");
        Assert.True(Vector3.Distance(rest, charged[holdTick].Grip) > 0.10f, "Fully charged the blade is not drawn back.");
        Assert.True(Vector3.Distance(new Vector3(-0.185f, -0.105f, 0.175f), charged[holdTick].Grip) < 0.01f, "Fully charged the blade is not at the hip.");
        var xs = charged.Skip(holdTick).Take(10).Select(sample => sample.Grip.X).ToArray();
        Assert.True(xs.Max() - xs.Min() > 0.0005f, "Fully charged the blade does not tremble.");

        // Until the thrust itself goes forward (3 ticks after the release) no tick moves the blade more than the quick thrust does at its
        // fastest: the release does not jump. The charged thrust then goes further in the same time, so it is faster (version A).
        var begun = charged.Take(release + 4).ToList();
        Assert.True(LargestStep(begun) <= LargestStep(quick) * 1.05f, $"Charge and release jump: {LargestStep(begun):0.000} m in a tick against {LargestStep(quick):0.000} m of the plain thrust.");
        Assert.InRange(LargestStep(charged), LargestStep(quick), 0.09f);

        // The quick thrust runs through the poses of version A, tick for tick (the wind-up of a tap is far below the swing),
        // and on to the rest. Before the swing the tap already draws the blade back by a few millimetres.
        foreach (var sample in quick.SkipWhile(sample => sample.Swing >= 1f).Where(sample => sample.Swing > 0.3f))
        {
            AssertNear(GripAt(sample.Swing), sample.Grip);
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}.");
}
