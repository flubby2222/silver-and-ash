using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The silver blade's thrust with the fist (issue #977): variant E1, forearm 6 cm, 0.364 s. The thrust replaces the swing, so
/// it follows the raw progress of <see cref="HandsMotion.Swing"/> tick by tick, as WeaponView draws it. The pose is measured at
/// the point where the fist holds the blade (the rest position of the grip in the model's space).
/// </summary>
public class BladeThrustTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Frame = SimulationClock.SecondsPerTick;
    private const float Tolerance = 2e-3f;

    private static readonly Vector3 Grip = new(-0.18699f, -0.14752f, 0.13271f);

    private static Vector3 GripAt(float progress) => Vector3.Transform(Grip, BladeThrust.Pose(progress));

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
        // The E1 stage: 6 cm of forearm and a quarter turn to the side - the golden points of the accepted picture.
        AssertNear(new Vector3(-0.1398f, -0.2890f, 0.4207f), GripAt(0f));
        AssertNear(new Vector3(-0.2728f, -0.3526f, 0.3793f), GripAt(0.25f));
        AssertNear(new Vector3(0.0187f, -0.2720f, 0.4798f), GripAt(0.5f));
        AssertNear(new Vector3(-0.0968f, -0.3008f, 0.4662f), GripAt(0.75f));
        AssertNear(GripAt(0f), GripAt(1f));
        Assert.Equal(170, BladeThrust.Rows);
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
            var reach = Vector3.Distance(GripAt(hands.Swing), GripAt(0f));
            if (reach > farthest)
            {
                (farthest, farthestTick) = (reach, ticks);
            }
        }

        Assert.Equal(22, ticks); // ceil(0.364 s * 60 ticks/s)
        Assert.InRange(seconds, BladeThrust.Seconds, BladeThrust.Seconds + Frame);
        Assert.InRange(farthest, 0.13f, 0.30f); // the thrust really leaves the rest position
        Assert.InRange(farthestTick, 8, 16);
        AssertNear(GripAt(0f), GripAt(hands.Swing)); // and ends where it began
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
            run.Add((Vector3.Transform(Grip, BladeThrust.Drawn(hands.Swing, hands.WindUp, hands.Tremble)), hands.Swing, hands.WindUp));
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

        // Charging: the blade leaves the rest position at once and, fully charged, stands at the pull-back of the table.
        var holdTick = 5 + full + 10;
        Assert.True(Vector3.Distance(rest, charged[10].Grip) > 0.02f, $"The charge does not draw the blade back.");
        Assert.True(Vector3.Distance(rest, charged[holdTick].Grip) > 0.10f, "Fully charged the blade is not drawn back.");
        Assert.True(Vector3.Distance(GripAt(BladeThrust.WindUpProgress), charged[holdTick].Grip) < 0.01f, "Fully charged the blade is not at the pull-back of the table.");
        var xs = charged.Skip(holdTick).Take(10).Select(sample => sample.Grip.X).ToArray();
        Assert.True(xs.Max() - xs.Min() > 0.0005f, "Fully charged the blade does not tremble.");

        // No tick moves the blade more than the plain thrust does at its fastest: the release does not jump.
        Assert.True(LargestStep(charged) <= LargestStep(quick) * 1.05f, $"Charge and release jump: {LargestStep(charged):0.000} m in a tick against {LargestStep(quick):0.000} m of the plain thrust.");

        // The quick thrust is the plain table, tick for tick (the wind-up of a tap is far below the swing).
        foreach (var sample in quick.Where(sample => sample.Swing > 0.3f))
        {
            AssertNear(GripAt(sample.Swing), sample.Grip);
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}.");

    [Fact]
    public void The_hand_is_turned_up_about_the_wrist_at_rest_and_in_the_wind_up_and_eases_out_towards_the_thrust()
    {
        Assert.Equal(1f, BladeThrust.TiltWeight(0f));
        Assert.Equal(1f, BladeThrust.TiltWeight(BladeThrust.WindUpProgress));
        Assert.Equal(1f, BladeThrust.TiltWeight(1f));
        Assert.Equal(0f, BladeThrust.TiltWeight(0.45f));
        var last = 1f;
        for (var step = 0; step <= 200; step++)
        {
            var weight = BladeThrust.TiltWeight(step / 200f);
            Assert.InRange(MathF.Abs(weight - last), 0f, 0.05f);
            last = weight;
        }

        // At rest the tip of the blade stands higher than without the turn; the wrist (cuff mouth) stays where it is.
        var rest = BladeThrust.Pose(0f);
        var tilted = BladeThrust.Tilted(rest, 0f);
        var tip = new Vector3(-0.187f, -0.148f, 0.6f);
        Assert.True(Vector3.Transform(tip, tilted).Y > Vector3.Transform(tip, rest).Y + 0.01f, "The turn does not lift the blade.");
        Assert.True(Vector3.Distance(Vector3.Transform(BladeThrust.Wrist, tilted), Vector3.Transform(BladeThrust.Wrist, rest)) < 1e-5f, "The wrist moves.");
        // In the thrust's middle the pose stays exactly as it was: the tip aims at the crosshair as before.
        var middle = BladeThrust.Pose(0.45f);
        Assert.Equal(middle, BladeThrust.Tilted(middle, 0.45f));
    }
}
